using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// CafeSpec（設定値）から角のカフェの形を作る（2026-12-07 Phase 2 塊B）。住宅（HouseBuilder）とは別の種類の建物。
    /// 生成したメッシュは「（設定値の名前）_Mesh.asset」、Prefab は Prefabs/（名前）.prefab に上書きする（GUIDと参照は保つ）。
    /// サブメッシュの順番：0 外壁（レンガ）、1 平らな屋根、2 縁材、3 窓、4 ドア、5 石材、6 店の窓、7 日よけ、8 看板。
    ///
    /// 作りの決まり（絵柄仕様 第5章）：直方体に絵を貼っただけにしない。窓とドアは壁から12ドットへこませ、内側に縁材の面を付ける。
    /// 接地には段差（基礎が4ドット外へ出る）。縁に厚み（屋根の縁の立ち上がり、笠木、軒の帯、日よけの垂れ、看板の小口）。
    /// </summary>
    public static class CafeBuilder
    {
        public const int SubWall = 0, SubRoof = 1, SubTrim = 2, SubWindow = 3, SubDoor = 4, SubStone = 5, SubShop = 6, SubAwning = 7, SubSign = 8;
        // 2026-12-07 建物と設備：前の床（テラス・駐車場）、駐車場の線、ベランダの手すりの壁。使わない部品（面のないサブメッシュ）は保存の前に外す
        public const int SubForecourt = 9, SubLine = 10, SubBalcony = 11;
        // 2026-12-07 建物と設備の直し：屋上の手すり、腰壁、ベランダの掃き出し窓
        public const int SubRail = 12, SubLower = 13, SubBalconyDoor = 14;
        const int SubmeshCount = 15;
        const string DefaultSpecPath = PixelAssetUtil.ModelFolder + "/Cafe01_Spec.asset";

        struct Wall
        {
            public Vector3 origin, right, normal;
            public float length, uOffset;
            public Vector3 Point(float s, float y) => origin + right * s + Vector3.up * y;
        }

        struct Rect2
        {
            public float s0, s1, y0, y1;
            public bool Contains(float s, float y) => s > s0 && s < s1 && y > y0 && y < y1;
        }

        [MenuItem("PixelCity/カフェを再生成")]
        public static void RegenerateAll()
        {
            var guids = AssetDatabase.FindAssets("t:CafeSpec", new[] { "Assets/PixelCity" });
            if (guids.Length == 0)
            {
                var created = ScriptableObject.CreateInstance<CafeSpec>();
                AssetDatabase.CreateAsset(created, DefaultSpecPath);
                guids = new[] { AssetDatabase.AssetPathToGUID(DefaultSpecPath) };
                Debug.Log($"[PixelCity] カフェの設定値を作りました: {DefaultSpecPath}");
            }
            foreach (var guid in guids)
            {
                var spec = AssetDatabase.LoadAssetAtPath<CafeSpec>(AssetDatabase.GUIDToAssetPath(guid));
                var prefab = Build(spec);
                Debug.Log($"[PixelCity] カフェを再生成しました: {AssetDatabase.GetAssetPath(prefab)}");
            }
            AssetDatabase.SaveAssets();
        }

        static void EnsureMaterials(CafeSpec s)
        {
            bool changed = false;
            Material M(Material cur, string name, string tex) { if (cur != null) return cur; changed = true; return PixelAssetUtil.EnsureLitMaterial(name, tex); }
            Material Existing(Material cur, string name) { if (cur != null) return cur; changed = true; return AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/{name}.mat"); }
            s.wallMaterial = Existing(s.wallMaterial, "M_WallBrick");
            s.trimMaterial = Existing(s.trimMaterial, "M_Trim");
            s.windowMaterial = Existing(s.windowMaterial, "M_Window");
            s.doorMaterial = Existing(s.doorMaterial, "M_Door");
            s.stoneMaterial = M(s.stoneMaterial, "M_StoneBlock", "stone_block_02_hi.png");
            s.roofMaterial = M(s.roofMaterial, "M_RoofFlat", "roof_flat_01.png");
            s.shopWindowMaterial = M(s.shopWindowMaterial, "M_ShopWindow", "window_shop_01.png");
            s.awningMaterial = M(s.awningMaterial, "M_Awning", "awning_stripe_01.png");
            s.signMaterial = M(s.signMaterial, "M_SignBoard", "sign_board_01.png");
            if (s.forecourts.Count > 0) s.forecourtMaterial = M(s.forecourtMaterial, "M_Paving", "paving_stone_01.png");
            if (s.forecourts.Any(f => f.lines.Count > 0)) s.lineMaterial = M(s.lineMaterial, "M_RoadPaint", "road_paint_01.png");
            if (s.balconies.Count > 0 && s.balconyMaterial == null) { s.balconyMaterial = s.wallMaterial; changed = true; }
            if (s.roofRailing && s.railMaterial == null) { s.railMaterial = StreetPropsBuilder.Paint("M_PaintCharcoal", new Color32(0x3A, 0x3A, 0x3C, 0xFF)); changed = true; }
            if (s.openings.Any(o => o.kind == CafeOpeningKind.BalconyDoor)) s.balconyDoorMaterial = M(s.balconyDoorMaterial, "M_DoorBalcony", "door_balcony_01.png");
            if (changed) EditorUtility.SetDirty(s);
        }

        public static GameObject Build(CafeSpec spec)
        {
            EnsureMaterials(spec);
            var b = new PixelMeshBuilder(SubmeshCount);
            // タイル素材は画素数から倍率を決め、1unit＝128ドットを保つ。窓・ドア・店の窓・看板は部品（UV 0〜1）
            b.SetUvScale(SubWall, PixelAssetUtil.UvScaleFor(spec.wallMaterial));
            b.SetUvScale(SubRoof, PixelAssetUtil.UvScaleFor(spec.roofMaterial));
            b.SetUvScale(SubTrim, PixelAssetUtil.UvScaleFor(spec.trimMaterial));
            b.SetUvScale(SubStone, PixelAssetUtil.UvScaleFor(spec.stoneMaterial));
            b.SetUvScale(SubAwning, PixelAssetUtil.UvScaleFor(spec.awningMaterial));
            if (spec.lowerWallMaterial != null) b.SetUvScale(SubLower, PixelAssetUtil.UvScaleFor(spec.lowerWallMaterial));
            if (spec.railMaterial != null) b.SetUvScale(SubRail, PixelAssetUtil.UvScaleFor(spec.railMaterial)); // 2026-12-11：日よけの腕・看板の金具にも使う

            BuildFoundation(spec, b);
            foreach (WallSide side in Enum.GetValues(typeof(WallSide))) BuildWall(spec, side, b);
            BuildPilasters(spec, b); // 2026-12-11 作り込みの見本（既定はなし）
            BuildRoof(spec, b);
            foreach (var a in spec.awnings) BuildAwning(spec, a, b);
            foreach (var sg in spec.signs) BuildSign(spec, sg, b);
            if (spec.forecourtMaterial != null) b.SetUvScale(SubForecourt, PixelAssetUtil.UvScaleFor(spec.forecourtMaterial));
            if (spec.lineMaterial != null) b.SetUvScale(SubLine, PixelAssetUtil.UvScaleFor(spec.lineMaterial));
            if (spec.balconyMaterial != null) b.SetUvScale(SubBalcony, PixelAssetUtil.UvScaleFor(spec.balconyMaterial));
            foreach (var fc in spec.forecourts) BuildForecourt(spec, fc, b);
            foreach (var bc in spec.balconies) BuildBalcony(spec, bc, b);
            if (spec.roofRailing) BuildRoofRailing(spec, b);

            string specPath = AssetDatabase.GetAssetPath(spec);
            string folder = Path.GetDirectoryName(specPath).Replace('\\', '/');
            string baseName = spec.name.EndsWith("_Spec") ? spec.name.Substring(0, spec.name.Length - 5) : spec.name;
            var materials = b.KeepUsed(new[] { spec.wallMaterial, spec.roofMaterial, spec.trimMaterial, spec.windowMaterial, spec.doorMaterial, spec.stoneMaterial,
                spec.shopWindowMaterial, spec.awningMaterial, spec.signMaterial, spec.forecourtMaterial, spec.lineMaterial, spec.balconyMaterial,
                spec.railMaterial, spec.lowerWallMaterial, spec.balconyDoorMaterial });
            var mesh = PixelAssetUtil.SaveMesh(b, $"{folder}/{baseName}_Mesh.asset");
            return PixelAssetUtil.SavePrefab($"{PixelAssetUtil.PrefabFolder}/{baseName}.prefab", mesh, materials, root => Attach(spec, root));
        }

        static Wall GetWall(CafeSpec s, WallSide side)
        {
            float hw = s.width * 0.5f, hd = s.depth * 0.5f;
            switch (side)
            {
                case WallSide.Front: return new Wall { origin = new Vector3(-hw, 0f, -hd), right = Vector3.right, normal = Vector3.back, length = s.width, uOffset = 0f };
                case WallSide.Right: return new Wall { origin = new Vector3(hw, 0f, -hd), right = Vector3.forward, normal = Vector3.right, length = s.depth, uOffset = s.width };
                case WallSide.Back: return new Wall { origin = new Vector3(hw, 0f, hd), right = Vector3.left, normal = Vector3.forward, length = s.width, uOffset = s.width + s.depth };
                default: return new Wall { origin = new Vector3(-hw, 0f, hd), right = Vector3.back, normal = Vector3.left, length = s.depth, uOffset = 2f * s.width + s.depth };
            }
        }

        static Rect2 OpeningRect(CafeSpec s, CafeOpening o)
        {
            float floorBase = s.foundationHeight + o.floor * s.floorHeight;
            Vector2 size; float y0;
            switch (o.kind)
            {
                case CafeOpeningKind.ShopWindow: size = s.shopWindowSize; y0 = floorBase + s.shopWindowSillHeight; break;
                case CafeOpeningKind.Door: size = s.doorSize; y0 = floorBase; break;
                case CafeOpeningKind.BalconyDoor: size = new Vector2(0.25f, 0.5f); y0 = floorBase; break; // 掃き出し窓（32×64ドット、床から）
                default: size = s.windowSize; y0 = floorBase + s.windowSillHeight; break;
            }
            return new Rect2 { s0 = o.center - size.x * 0.5f, s1 = o.center + size.x * 0.5f, y0 = y0, y1 = y0 + size.y };
        }

        static void BuildFoundation(CafeSpec s, PixelMeshBuilder b)
        {
            float o = s.foundationOutset;
            b.AddBox(SubStone, new Vector3(-s.width * 0.5f - o, 0f, -s.depth * 0.5f - o), new Vector3(s.width * 0.5f + o, s.foundationHeight, s.depth * 0.5f + o),
                BoxFaces.Sides | BoxFaces.Top);
        }

        /// <summary>外壁1面（基礎の上から、屋根の縁の立ち上がりの上端まで）。開口部の辺で格子に分け、穴でない所だけ面を作る。</summary>
        static void BuildWall(CafeSpec s, WallSide side, PixelMeshBuilder b)
        {
            var w = GetWall(s, side);
            float bottom = s.foundationHeight, top = s.WallTop + s.parapetHeight;
            var openings = new List<(CafeOpening o, Rect2 r)>();
            foreach (var o in s.openings.Where(o => o.wall == side))
            {
                var r = OpeningRect(s, o);
                if (r.s0 < 0f || r.s1 > w.length || r.y0 < bottom || r.y1 > s.WallTop)
                    Debug.LogWarning($"[PixelCity] カフェの開口部が壁からはみ出しています: {side} {o.floor}階 {o.kind} 中心{o.center}");
                openings.Add((o, r));
            }
            var xs = new List<float> { 0f, w.length };
            var ys = new List<float> { bottom, top };
            float lowerTop = s.lowerWallMaterial != null && s.lowerWallHeight > 0f ? bottom + s.lowerWallHeight : -1f; // 腰壁の上端（2026-12-07 建物と設備の直し）
            if (lowerTop > 0f) ys.Add(lowerTop);
            foreach (var (_, r) in openings) { xs.Add(r.s0); xs.Add(r.s1); ys.Add(r.y0); ys.Add(r.y1); }
            xs = xs.Distinct().OrderBy(v => v).ToList();
            ys = ys.Distinct().OrderBy(v => v).ToList();
            for (int i = 0; i < xs.Count - 1; i++)
                for (int j = 0; j < ys.Count - 1; j++)
                {
                    float sw = xs[i + 1] - xs[i], sh = ys[j + 1] - ys[j];
                    if (sw < 1e-5f || sh < 1e-5f) continue;
                    float cs = (xs[i] + xs[i + 1]) * 0.5f, cy = (ys[j] + ys[j + 1]) * 0.5f;
                    if (openings.Any(o => o.r.Contains(cs, cy))) continue;
                    b.AddRect(cy < lowerTop ? SubLower : SubWall, w.Point(xs[i], ys[j]), w.right * sw, Vector3.up * sh, new Vector2(w.uOffset + xs[i], ys[j]), w.normal);
                }
            foreach (var (o, r) in openings) BuildOpening(s, w, o, r, b);
            if (s.beltHeight > 0f) BuildBelt(s, side, w, openings.Select(x => x.r).ToList(), b); // 2026-12-11 作り込みの見本（既定はなし）
            if (s.plinthHeight > 0f) BuildBand(s, side, w, openings.Select(x => x.r).ToList(), s.foundationHeight, s.foundationHeight + s.plinthHeight, s.plinthProjection, SubStone, b); // 2026-12-12 腰の石の帯（既定はなし）

            // 屋根の高さの軒の帯（縁材）。表と裏は端から端まで、左右はその間（角で重ならないように）
            float p = s.corniceProjection;
            bool fullLength = side == WallSide.Front || side == WallSide.Back;
            float e0 = fullLength ? -p : 0f, e1 = fullLength ? w.length + p : w.length;
            Vector3 a = w.Point(e0, s.WallTop - s.corniceHeight);
            Vector3 c = w.Point(e1, s.WallTop) + w.normal * p;
            b.AddBox(SubTrim, Vector3.Min(a, c), Vector3.Max(a, c), BoxFaces.All & ~PixelMeshBuilder.FaceFor(-w.normal));
        }

        static void BuildOpening(CafeSpec s, Wall w, CafeOpening o, Rect2 r, PixelMeshBuilder b)
        {
            bool door = o.kind == CafeOpeningKind.Door, balconyDoor = o.kind == CafeOpeningKind.BalconyDoor;
            // 2026-12-11 作り込みの見本：入口だけ深くできる（doorRecessDepth）。内側の左右の面を外壁の素材にできる（doorRevealWall）。既定は今まで通り
            Vector3 inward = -w.normal * (door && s.doorRecessDepth > 0f ? s.doorRecessDepth : s.recessDepth);
            int revealSub = door && s.doorRevealWall ? SubWall : SubTrim;
            float width = r.s1 - r.s0, height = r.y1 - r.y0;
            if (!door) b.AddRect(SubTrim, w.Point(r.s0, r.y0), w.right * width, inward, new Vector2(r.s0, 0f), Vector3.up);
            b.AddRect(SubTrim, w.Point(r.s0, r.y1), w.right * width, inward, new Vector2(r.s0, 0f), Vector3.down);
            b.AddRect(revealSub, w.Point(r.s0, r.y0), inward, Vector3.up * height, new Vector2(0f, r.y0), w.right);
            b.AddRect(revealSub, w.Point(r.s1, r.y0), inward, Vector3.up * height, new Vector2(0f, r.y0), -w.right);

            int sub = o.kind == CafeOpeningKind.Door ? SubDoor : o.kind == CafeOpeningKind.ShopWindow ? SubShop : balconyDoor ? SubBalconyDoor : SubWindow;
            Vector3 p0 = w.Point(r.s0, r.y0) + inward;
            b.AddQuad(sub, p0, p0 + Vector3.up * height, p0 + Vector3.up * height + w.right * width, p0 + w.right * width,
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f), w.normal);

            BoxFaces exceptWall = BoxFaces.All & ~PixelMeshBuilder.FaceFor(-w.normal);
            if (o.kind == CafeOpeningKind.Window)
            {
                float e = s.sillExtension;
                Vector3 a = w.Point(r.s0 - e, r.y0 - s.sillThickness) + w.normal * s.sillProjection;
                Vector3 c = w.Point(r.s1 + e, r.y0);
                b.AddBox(SubTrim, Vector3.Min(a, c), Vector3.Max(a, c), exceptWall);
            }
            else if (balconyDoor) { } // 掃き出し窓：窓台も段も付けない（下の面は、へこみの内側の面がそのまま敷居になる）
            else if (o.kind == CafeOpeningKind.ShopWindow)
            {
                // 店の窓の細い窓台（4ドット）
                Vector3 a = w.Point(r.s0, r.y0 - s.shopSill) + w.normal * s.shopSill;
                Vector3 c = w.Point(r.s1, r.y0);
                b.AddBox(SubTrim, Vector3.Min(a, c), Vector3.Max(a, c), exceptWall);
            }
            else
            {
                // ドアの前の段（基礎の高さで1段。基礎の外側から前へ）
                float near = s.foundationOutset;
                Vector3 a = w.Point(r.s0 - s.sillExtension, 0f) + w.normal * near;
                Vector3 c = w.Point(r.s1 + s.sillExtension, s.foundationHeight) + w.normal * (near + s.doorStepDepth);
                b.AddBox(SubStone, Vector3.Min(a, c), Vector3.Max(a, c), exceptWall & ~BoxFaces.Bottom);
            }
        }

        /// <summary>平らな屋根の面、立ち上がりの内側の面、笠木、屋上の箱。</summary>
        static void BuildRoof(CafeSpec s, PixelMeshBuilder b)
        {
            float hw = s.width * 0.5f, hd = s.depth * 0.5f, t = s.parapetThickness;
            float yRoof = s.WallTop - s.roofDrop, yTop = s.WallTop + s.parapetHeight; // 2026-12-12：屋上の床を下げられる（既定 0）
            // 屋根の面
            b.AddRect(SubRoof, new Vector3(-hw + t, yRoof, -hd + t), Vector3.right * (s.width - 2f * t), Vector3.forward * (s.depth - 2f * t),
                new Vector2(-hw + t, -hd + t), Vector3.up);
            // 立ち上がりの内側の面（レンガ）。外から見たときと同じ向きに模様を付ける
            float h = s.parapetHeight + s.roofDrop;
            b.AddRect(SubWall, new Vector3(hw - t, yRoof, -hd + t), Vector3.left * (s.width - 2f * t), Vector3.up * h, new Vector2(-(hw - t), yRoof), Vector3.forward);
            b.AddRect(SubWall, new Vector3(-hw + t, yRoof, hd - t), Vector3.right * (s.width - 2f * t), Vector3.up * h, new Vector2(-hw + t, yRoof), Vector3.back);
            b.AddRect(SubWall, new Vector3(-hw + t, yRoof, -hd + t), Vector3.forward * (s.depth - 2f * t), Vector3.up * h, new Vector2(-hd + t, yRoof), Vector3.right);
            b.AddRect(SubWall, new Vector3(hw - t, yRoof, hd - t), Vector3.back * (s.depth - 2f * t), Vector3.up * h, new Vector2(-(hd - t), yRoof), Vector3.left);
            // 笠木：表と裏は全長、左右はその間
            float o = s.copingOverhang, ct = s.copingThickness;
            b.AddBox(SubTrim, new Vector3(-hw - o, yTop, -hd - o), new Vector3(hw + o, yTop + ct, -hd + t + o));
            b.AddBox(SubTrim, new Vector3(-hw - o, yTop, hd - t - o), new Vector3(hw + o, yTop + ct, hd + o));
            b.AddBox(SubTrim, new Vector3(-hw - o, yTop, -hd + t + o), new Vector3(-hw + t + o, yTop + ct, hd - t - o), BoxFaces.Left | BoxFaces.Right | BoxFaces.Top | BoxFaces.Bottom);
            b.AddBox(SubTrim, new Vector3(hw - t - o, yTop, -hd + t + o), new Vector3(hw + o, yTop + ct, hd - t - o), BoxFaces.Left | BoxFaces.Right | BoxFaces.Top | BoxFaces.Bottom);
            // 屋上の箱
            foreach (var box in s.roofBoxes)
            {
                var min = new Vector3(box.center.x - box.size.x * 0.5f, yRoof, box.center.y - box.size.z * 0.5f);
                var max = new Vector3(box.center.x + box.size.x * 0.5f, yRoof + box.size.y, box.center.y + box.size.z * 0.5f);
                if (box.hatch && s.railMaterial != null)
                {
                    // 点検の口（2026-12-12）：縁材の低い立ち上がりと、金属のふた（1ドット外へ、厚み 2ドット）
                    const float d1 = 1f / 128f;
                    b.AddBox(SubTrim, min, max, BoxFaces.Sides);
                    b.AddBox(SubRail, new Vector3(min.x - d1, max.y, min.z - d1), new Vector3(max.x + d1, max.y + 2f * d1, max.z + d1));
                    continue;
                }
                b.AddBox(box.brick ? SubWall : SubTrim, min, max, box.door ? BoxFaces.Back | BoxFaces.Left | BoxFaces.Right | BoxFaces.Top : BoxFaces.Sides | BoxFaces.Top);
                if (box.door) RoofBoxDoor(s, min, max, box.brick ? SubWall : SubTrim, b);
                if (box.brick)
                {
                    // レンガの箱には縁材のふたをのせる（笠木と同じく4ドット外へ）
                    b.AddBox(SubTrim, new Vector3(min.x - o, max.y, min.z - o), new Vector3(max.x + o, max.y + ct, max.z + o));
                }
            }
        }

        /// <summary>
        /// 日よけ（布の庇）：壁に付く上の線から、前へ出ながら下がる斜めの面（表と裏）と、前の端から垂れる布（表と裏）。
        /// 縞の絵は、壁に沿った向きに u、斜めの面に沿って v（縞は斜めの面を上から下へ流れる）。
        /// </summary>
        static void BuildAwning(CafeSpec s, CafeAwning a, PixelMeshBuilder b)
        {
            var w = GetWall(s, a.wall);
            float yTop = s.foundationHeight + s.awningTop;
            Vector3 n = w.normal;
            Vector3 A0 = w.Point(a.start, yTop), A1 = w.Point(a.end, yTop);
            Vector3 F0 = w.Point(a.start, yTop - s.awningDrop) + n * s.awningProjection;
            Vector3 F1 = w.Point(a.end, yTop - s.awningDrop) + n * s.awningProjection;
            float slope = Vector3.Distance(A0, F0);
            float u0 = w.uOffset + a.start, u1 = w.uOffset + a.end;
            Vector3 upOut = (Vector3.up + n).normalized;
            b.AddQuadFacing(SubAwning, A0, F0, F1, A1, new Vector2(u0, 0f), new Vector2(u0, -slope), new Vector2(u1, -slope), new Vector2(u1, 0f), upOut);
            if (s.awningThickness > 0f) { ThickAwning(s, a, w, A0, A1, F0, F1, slope, u0, u1, upOut, b); return; } // 2026-12-11 作り込みの見本（既定は厚みなし）
            b.AddQuadFacing(SubAwning, A0, F0, F1, A1, new Vector2(u0, 0f), new Vector2(u0, -slope), new Vector2(u1, -slope), new Vector2(u1, 0f), -upOut);
            // 垂れ（前の端）
            Vector3 down = Vector3.down * s.valanceHeight;
            b.AddQuad(SubAwning, F0 + down, F0, F1, F1 + down, new Vector2(u0, -slope - s.valanceHeight), new Vector2(u0, -slope), new Vector2(u1, -slope), new Vector2(u1, -slope - s.valanceHeight), n);
            b.AddQuad(SubAwning, F0 + down, F0, F1, F1 + down, new Vector2(u0, -slope - s.valanceHeight), new Vector2(u0, -slope), new Vector2(u1, -slope), new Vector2(u1, -slope - s.valanceHeight), -n);
        }

        /// <summary>看板の板：壁から signProjection だけ出た箱。前の面に看板の絵（UV 0〜1）、ほかの面は縁材。</summary>
        static void BuildSign(CafeSpec s, CafeSign sg, PixelMeshBuilder b)
        {
            if (sg.onParapet) { BuildParapetSign(s, sg, b); return; }
            if (s.signStandoff > 0f) { StandoffSign(s, sg, b); return; } // 2026-12-11 作り込みの見本（既定は壁に付いた板）
            var w = GetWall(s, sg.wall);
            float s0 = sg.center - sg.size.x * 0.5f, s1 = sg.center + sg.size.x * 0.5f;
            float y0 = sg.bottom, y1 = sg.bottom + sg.size.y;
            Vector3 n = w.normal * s.signProjection;
            Vector3 p0 = w.Point(s0, y0) + n;
            b.AddQuad(SubSign, p0, p0 + Vector3.up * sg.size.y, p0 + Vector3.up * sg.size.y + w.right * sg.size.x, p0 + w.right * sg.size.x,
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f), w.normal);
            Vector3 a = w.Point(s0, y0), c = w.Point(s1, y1) + n;
            var faces = BoxFaces.All & ~PixelMeshBuilder.FaceFor(-w.normal) & ~PixelMeshBuilder.FaceFor(w.normal);
            b.AddBox(SubTrim, Vector3.Min(a, c), Vector3.Max(a, c), faces);
        }

        /// <summary>
        /// 屋根の縁の上に立てる看板（2026-12-07 建物と設備）。下端は笠木の上面、表の面は外壁の面と同じ位置、厚みは立ち上がりの壁と同じ。
        /// 表の面に看板の絵（UV 0〜1）、ほかの面（裏、上、両端）は縁材。
        /// </summary>
        static void BuildParapetSign(CafeSpec s, CafeSign sg, PixelMeshBuilder b)
        {
            var w = GetWall(s, sg.wall);
            float s0 = sg.center - sg.size.x * 0.5f, s1 = sg.center + sg.size.x * 0.5f;
            float y0 = s.WallTop + s.parapetHeight + s.copingThickness, y1 = y0 + sg.size.y;
            Vector3 p0 = w.Point(s0, y0);
            b.AddQuad(SubSign, p0, p0 + Vector3.up * sg.size.y, p0 + Vector3.up * sg.size.y + w.right * sg.size.x, p0 + w.right * sg.size.x,
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f), w.normal);
            Vector3 a = w.Point(s0, y0), c = w.Point(s1, y1) - w.normal * s.parapetThickness;
            b.AddBox(SubTrim, Vector3.Min(a, c), Vector3.Max(a, c), BoxFaces.All & ~PixelMeshBuilder.FaceFor(w.normal) & ~BoxFaces.Bottom);
        }

        /// <summary>
        /// 前の床（テラス・駐車場）。壁の面から depth まで、壁に沿って extendStart・extendEnd だけ広げた、高さ height の板。
        /// 壁の側の面は基礎の中に入る。駐車場の線は、床の上に1ドット浮かせた板（壁から外へ向かう）。
        /// </summary>
        static void BuildForecourt(CafeSpec s, CafeForecourt fc, PixelMeshBuilder b)
        {
            var w = GetWall(s, fc.wall);
            float s0 = -fc.extendStart, s1 = w.length + fc.extendEnd;
            Vector3 a = w.Point(s0, 0f), c = w.Point(s1, fc.height) + w.normal * fc.depth;
            b.AddBox(SubForecourt, Vector3.Min(a, c), Vector3.Max(a, c), BoxFaces.All & ~BoxFaces.Bottom);
            float y = fc.height + 1f / PixelAssetUtil.DotsPerUnit;
            foreach (float ls in fc.lines)
            {
                Vector3 l0 = w.Point(ls - fc.lineSize.y * 0.5f, y) + w.normal * fc.lineStart;
                Vector3 l1 = w.Point(ls + fc.lineSize.y * 0.5f, y) + w.normal * (fc.lineStart + fc.lineSize.x);
                var mn = Vector3.Min(l0, l1); var mx = Vector3.Max(l0, l1);
                b.AddRect(SubLine, new Vector3(mn.x, y, mn.z), Vector3.right * (mx.x - mn.x), Vector3.forward * (mx.z - mn.z), new Vector2(mn.x, mn.z), Vector3.up);
            }
        }

        /// <summary>
        /// ベランダ（2026-12-07 建物と設備）。床の板（縁材、厚み balconySlab）を壁から balconyDepth 出し、
        /// 外の端と両わきに手すりの壁（balconyMaterial、高さ balconyWall.x、厚み balconyWall.y）、その上に縁材の笠木（4ドット）をのせる。
        /// </summary>
        static void BuildBalcony(CafeSpec s, CafeBalcony bc, PixelMeshBuilder b)
        {
            var w = GetWall(s, bc.wall);
            float yFloor = s.foundationHeight + bc.floor * s.floorHeight;
            float d = s.balconyDepth, t = s.balconyWall.y, hgt = s.balconyWall.x, cap = 0.03125f;
            BoxFaces exceptWall = BoxFaces.All & ~PixelMeshBuilder.FaceFor(-w.normal);
            void Box(int sub, float sa, float sb, float ya, float yb, float na, float nb, BoxFaces faces)
            {
                Vector3 p = w.Point(sa, ya) + w.normal * na, q = w.Point(sb, yb) + w.normal * nb;
                b.AddBox(sub, Vector3.Min(p, q), Vector3.Max(p, q), faces);
            }
            // 床の板
            Box(SubTrim, bc.start, bc.end, yFloor - s.balconySlab, yFloor, 0f, d, exceptWall);
            // 手すりの壁：外の端（全長）と両わき（外の端の手前まで）
            Box(SubBalcony, bc.start, bc.end, yFloor, yFloor + hgt, d - t, d, BoxFaces.All & ~BoxFaces.Bottom & ~BoxFaces.Top);
            Box(SubBalcony, bc.start, bc.start + t, yFloor, yFloor + hgt, 0f, d - t, exceptWall & ~BoxFaces.Bottom & ~BoxFaces.Top);
            Box(SubBalcony, bc.end - t, bc.end, yFloor, yFloor + hgt, 0f, d - t, exceptWall & ~BoxFaces.Bottom & ~BoxFaces.Top);
            // 笠木
            Box(SubTrim, bc.start, bc.end, yFloor + hgt, yFloor + hgt + cap, d - t, d, BoxFaces.All & ~BoxFaces.Bottom);
            Box(SubTrim, bc.start, bc.start + t, yFloor + hgt, yFloor + hgt + cap, 0f, d - t, exceptWall & ~BoxFaces.Bottom);
            Box(SubTrim, bc.end - t, bc.end, yFloor + hgt, yFloor + hgt + cap, 0f, d - t, exceptWall & ~BoxFaces.Bottom);
        }

        // ---- 2026-12-07 建物と設備の直し ----

        /// <summary>
        /// 屋上の箱の表（−Z）の面に、ドア（住宅と同じ 32×64ドット、door_02 など spec.doorMaterial）を、へこませて付ける。
        /// 屋上へ上がる階段の出口の小屋（屋上の客席へ出入りする所。絵柄仕様 第5章「人が使う場所には、出入り口を作る」）。
        /// </summary>
        static void RoofBoxDoor(CafeSpec s, Vector3 min, Vector3 max, int wallSub, PixelMeshBuilder b)
        {
            float dw = s.doorSize.x, dh = Mathf.Min(s.doorSize.y, max.y - min.y - 0.0625f);
            float cx = (min.x + max.x) * 0.5f, x0 = cx - dw * 0.5f, x1 = cx + dw * 0.5f, z = min.z, y0 = min.y, y1 = min.y + dh;
            // 表の面（ドアの穴を除く3つ）
            b.AddRect(wallSub, new Vector3(min.x, y0, z), Vector3.right * (x0 - min.x), Vector3.up * (max.y - y0), new Vector2(min.x, y0), Vector3.back);
            b.AddRect(wallSub, new Vector3(x1, y0, z), Vector3.right * (max.x - x1), Vector3.up * (max.y - y0), new Vector2(x1, y0), Vector3.back);
            b.AddRect(wallSub, new Vector3(x0, y1, z), Vector3.right * dw, Vector3.up * (max.y - y1), new Vector2(x0, y1), Vector3.back);
            // へこみ（8ドット）の内側と、ドア
            float d = 0.0625f; Vector3 inward = Vector3.forward * d;
            b.AddRect(SubTrim, new Vector3(x0, y1, z), Vector3.right * dw, inward, new Vector2(x0, 0f), Vector3.down);
            b.AddRect(SubTrim, new Vector3(x0, y0, z), inward, Vector3.up * dh, new Vector2(0f, y0), Vector3.right);
            b.AddRect(SubTrim, new Vector3(x1, y0, z), inward, Vector3.up * dh, new Vector2(0f, y0), Vector3.left);
            Vector3 p0 = new Vector3(x0, y0, z + d);
            b.AddQuad(SubDoor, p0, p0 + Vector3.up * dh, p0 + Vector3.up * dh + Vector3.right * dw, p0 + Vector3.right * dw,
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f), Vector3.back);
        }

        /// <summary>
        /// 屋上の手すり：屋根の縁（笠木）の上に、金属の柱（2ドット角、32ドットごと）と上の横木（4ドット×2ドット）、中の横木（2ドット）。
        /// 上端は屋根の面から roofRailingHeight。屋根の縁の上に立てた看板の範囲は、手すりを付けない（看板と重ねない）。
        /// </summary>
        static void BuildRoofRailing(CafeSpec s, PixelMeshBuilder b)
        {
            const float dot = 1f / 128f;
            float y0 = s.WallTop + s.parapetHeight + s.copingThickness, y1 = s.WallTop + s.roofRailingHeight;
            if (y1 - y0 < 4 * dot) return;
            foreach (WallSide side in Enum.GetValues(typeof(WallSide)))
            {
                var w = GetWall(s, side);
                var cuts = new List<(float a, float c)>();
                foreach (var sg in s.signs.Where(x => x.onParapet && x.wall == side)) cuts.Add((sg.center - sg.size.x * 0.5f - 2 * dot, sg.center + sg.size.x * 0.5f + 2 * dot));
                var pts = new List<float> { 0f, w.length }; foreach (var (a, c) in cuts) { pts.Add(Mathf.Clamp(a, 0f, w.length)); pts.Add(Mathf.Clamp(c, 0f, w.length)); }
                pts = pts.Distinct().OrderBy(v => v).ToList();
                float n = -s.parapetThickness * 0.5f;
                for (int i = 0; i + 1 < pts.Count; i++)
                {
                    float s0 = pts[i] + 2 * dot, s1 = pts[i + 1] - 2 * dot, m = (pts[i] + pts[i + 1]) * 0.5f;
                    if (s1 - s0 < 8 * dot || cuts.Any(cv => m > cv.a && m < cv.c)) continue;
                    int posts = Mathf.Max(1, Mathf.RoundToInt((s1 - s0) / (32 * dot)));
                    for (int k = 0; k <= posts; k++)
                    {
                        Vector3 p = w.Point(Mathf.Lerp(s0, s1, (float)k / posts), y0) + w.normal * n;
                        b.AddBox(SubRail, p - new Vector3(dot, 0f, dot), p + new Vector3(dot, y1 - y0, dot), BoxFaces.Sides);
                    }
                    foreach (var (ya, yb) in new[] { (y1 - 4 * dot, y1), ((y0 + y1) * 0.5f - dot, (y0 + y1) * 0.5f + dot) })
                    {
                        Vector3 a = w.Point(s0, ya) + w.normal * (n - dot), c = w.Point(s1, yb) + w.normal * (n + dot);
                        b.AddBox(SubRail, Vector3.Min(a, c), Vector3.Max(a, c));
                    }
                }
            }
        }

        // ---- 2026-12-11 作り込みの見本（4枚比べ）の C：大きな前後関係（どれも、設定値が 0 なら作らない） ----

        /// <summary>厚みのある日よけ：下の面を厚みだけ下げ、両端をふさぐ。垂れは厚みのある箱。支えの腕（railMaterial）を、壁から前の端の下へ。</summary>
        static void ThickAwning(CafeSpec s, CafeAwning a, Wall w, Vector3 A0, Vector3 A1, Vector3 F0, Vector3 F1, float slope, float u0, float u1, Vector3 upOut, PixelMeshBuilder b)
        {
            float t = s.awningThickness; Vector3 dn = Vector3.down * t, n = w.normal;
            Vector3 A0b = A0 + dn, A1b = A1 + dn, F0b = F0 + dn, F1b = F1 + dn;
            b.AddQuadFacing(SubAwning, A0b, F0b, F1b, A1b, new Vector2(u0, 0f), new Vector2(u0, -slope), new Vector2(u1, -slope), new Vector2(u1, 0f), -upOut);
            b.AddQuadFacing(SubAwning, A0, F0, F0b, A0b, new Vector2(0f, 0f), new Vector2(slope, 0f), new Vector2(slope, -t), new Vector2(0f, -t), -w.right);
            b.AddQuadFacing(SubAwning, A1, F1, F1b, A1b, new Vector2(0f, 0f), new Vector2(slope, 0f), new Vector2(slope, -t), new Vector2(0f, -t), w.right);
            // 垂れ：前の端から下へ、厚み t の箱（上の面は日よけの下に隠れるので作らない）
            Vector3 v0 = F0 + Vector3.down * s.valanceHeight - n * t, v1 = F1;
            b.AddBox(SubAwning, Vector3.Min(v0, v1), Vector3.Max(v0, v1), BoxFaces.All & ~BoxFaces.Top);
            if (s.awningFrame && s.railMaterial != null) AwningFrame(s, a, w, A0, F0, t, b); // 2026-12-12（既定はなし）
            // 支えの腕（2ドット角）：壁の、日よけの付け根から 0.18 下 → 前の端の下
            if (s.awningArms <= 0 || s.railMaterial == null) return;
            float yTop = A0.y, inset = 0.0625f, arm = 2f / 128f;
            for (int k = 0; k < s.awningArms; k++)
            {
                float f = s.awningArms == 1 ? 0.5f : (float)k / (s.awningArms - 1);
                float sp = Mathf.Lerp(a.start + inset, a.end - inset, f);
                float reach = s.awningProjection - t;
                Vector3 p0 = w.Point(sp, yTop - 0.18f) - n * 0.01f;
                Vector3 p1 = w.Point(sp, yTop - s.awningDrop * (reach / s.awningProjection) - t - arm * 0.5f) + n * reach;
                Beam(b, SubRail, p0, p1, arm);
            }
        }

        /// <summary>
        /// 日よけの金具（2026-12-12。腕の代わり）：①前のふちの棒（4ドット角。前の端の上の角に沿って、両端より 2ドット外まで。垂れの前の面より 1ドット出る）。
        /// ②両端の金具（壁の台 6×8ドット・厚み 2ドット と、日よけの端の面に沿って壁から前の棒まで行く平たい棒 2×3ドット。端の面より 1ドット外）。
        /// </summary>
        static void AwningFrame(CafeSpec s, CafeAwning a, Wall w, Vector3 A0, Vector3 F0, float t, PixelMeshBuilder b)
        {
            const float d = 1f / 128f;
            Vector3 n = w.normal;
            float yTop = A0.y, yF = F0.y;
            Vector3 P(float sAlong, float y, float out_) => w.Point(sAlong, y) + n * out_;
            void Box(Vector3 p, Vector3 q) => b.AddBox(SubRail, Vector3.Min(p, q), Vector3.Max(p, q));
            // ① 前のふちの棒
            Box(P(a.start - 2 * d, yF - 4 * d, s.awningProjection - 3 * d), P(a.end + 2 * d, yF + 1 * d, s.awningProjection + 1 * d));
            // ② 両端：壁の台と、端の面に沿った平たい棒
            foreach (float se in new[] { a.start, a.end })
            {
                float outSide = se == a.start ? -1f : 1f; // 端の面の外の向き（壁に沿って）
                Box(P(se - 3 * d, yTop - 6 * d, 0f), P(se + 3 * d, yTop + 2 * d, 2 * d));
                Vector3 off = w.right * (outSide * 1.5f * d);
                Vector3 p0 = P(se, yTop - t * 0.5f, 1 * d) + off, p1 = P(se, yF - t * 0.5f, s.awningProjection - 2 * d) + off;
                FlatBar(b, SubRail, p0, p1, w.right, 2 * d, 3 * d);
            }
        }

        /// <summary>平たい棒（断面 a×c。aAxis の向きに a、それと直角に c）。4つの側面と両端。</summary>
        static void FlatBar(PixelMeshBuilder b, int sub, Vector3 p0, Vector3 p1, Vector3 aAxis, float a, float c)
        {
            var dir = (p1 - p0); float len = dir.magnitude; if (len < 1e-5f) return; dir /= len;
            Vector3 ax = aAxis.normalized * (a * 0.5f), cy = Vector3.Cross(dir, aAxis).normalized * (c * 0.5f);
            Vector3[] o = { ax + cy, -ax + cy, -ax - cy, ax - cy };
            for (int i = 0; i < 4; i++)
            {
                Vector3 u = o[i], v = o[(i + 1) % 4];
                b.AddQuadFacing(sub, p0 + u, p1 + u, p1 + v, p0 + v, Vector2.zero, new Vector2(len, 0f), new Vector2(len, c), new Vector2(0f, c), (u + v).normalized);
            }
            b.AddQuadFacing(sub, p0 + o[0], p0 + o[1], p0 + o[2], p0 + o[3], Vector2.zero, new Vector2(a, 0f), new Vector2(a, c), new Vector2(0f, c), -dir);
            b.AddQuadFacing(sub, p1 + o[0], p1 + o[1], p1 + o[2], p1 + o[3], Vector2.zero, new Vector2(a, 0f), new Vector2(a, c), new Vector2(0f, c), dir);
        }

        /// <summary>四角い断面の棒（4つの側面）。UV は長さと太さ（unit）。</summary>
        static void Beam(PixelMeshBuilder b, int sub, Vector3 p0, Vector3 p1, float size)
        {
            var d = p1 - p0; float len = d.magnitude; if (len < 1e-5f) return; var dir = d / len;
            var ax = Vector3.Cross(dir, Vector3.up); if (ax.sqrMagnitude < 1e-6f) ax = Vector3.right; ax = ax.normalized * (size * 0.5f);
            var ay = Vector3.Cross(dir, ax).normalized * (size * 0.5f);
            Vector3[] o = { ax + ay, -ax + ay, -ax - ay, ax - ay };
            for (int i = 0; i < 4; i++)
            {
                Vector3 u = o[i], v = o[(i + 1) % 4];
                b.AddQuadFacing(sub, p0 + u, p1 + u, p1 + v, p0 + v, Vector2.zero, new Vector2(len, 0f), new Vector2(len, size), new Vector2(0f, size), (u + v).normalized);
            }
        }

        /// <summary>壁から離した看板：板（厚み signThickness）を壁から signStandoff だけ離し、支えの金具 2本（railMaterial、2ドット角）で留める。</summary>
        static void StandoffSign(CafeSpec s, CafeSign sg, PixelMeshBuilder b)
        {
            var w = GetWall(s, sg.wall);
            float s0 = sg.center - sg.size.x * 0.5f, s1 = sg.center + sg.size.x * 0.5f, y0 = sg.bottom, y1 = sg.bottom + sg.size.y;
            float g = s.signStandoff, t = s.signThickness;
            Vector3 p0 = w.Point(s0, y0) + w.normal * (g + t);
            b.AddQuad(SubSign, p0, p0 + Vector3.up * sg.size.y, p0 + Vector3.up * sg.size.y + w.right * sg.size.x, p0 + w.right * sg.size.x,
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f), w.normal);
            Vector3 a = w.Point(s0, y0) + w.normal * g, c = w.Point(s1, y1) + w.normal * (g + t);
            b.AddBox(SubTrim, Vector3.Min(a, c), Vector3.Max(a, c), BoxFaces.All & ~PixelMeshBuilder.FaceFor(w.normal));
            if (s.railMaterial == null) return;
            float d = 1f / 128f, ym = (y0 + y1) * 0.5f;
            foreach (float sb in new[] { Mathf.Lerp(s0, s1, 0.2f), Mathf.Lerp(s0, s1, 0.8f) })
            {
                Vector3 q0 = w.Point(sb - d, ym - d) - w.normal * 0.005f, q1 = w.Point(sb + d, ym + d) + w.normal * (g + 0.005f);
                b.AddBox(SubRail, Vector3.Min(q0, q1), Vector3.Max(q0, q1), BoxFaces.All & ~PixelMeshBuilder.FaceFor(w.normal) & ~PixelMeshBuilder.FaceFor(-w.normal));
            }
        }

        /// <summary>1階と2階の間（各階の境）に回す帯（縁材）。開口部と重なる所は切る。表と裏は角の外まで、左右はその間。</summary>
        static void BuildBelt(CafeSpec s, WallSide side, Wall w, List<Rect2> openings, PixelMeshBuilder b)
        {
            float p = s.beltProjection, d = 1f / 128f;
            bool fullLength = side == WallSide.Front || side == WallSide.Back;
            for (int f = 1; f < s.floors; f++)
            {
                float y0 = s.foundationHeight + f * s.floorHeight - s.beltHeight * 0.5f, y1 = y0 + s.beltHeight;
                var cuts = openings.Where(r => r.y1 > y0 && r.y0 < y1).Select(r => (a: r.s0 - d, c: r.s1 + d)).OrderBy(x => x.a).ToList();
                float cur = fullLength ? -p : 0f, end = fullLength ? w.length + p : w.length;
                var segs = new List<(float, float)>();
                foreach (var (ca, cc) in cuts) { if (ca > cur) segs.Add((cur, ca)); cur = Mathf.Max(cur, cc); }
                if (end > cur) segs.Add((cur, end));
                foreach (var (sa, sb) in segs)
                {
                    if (sb - sa < 2f * d) continue;
                    Vector3 a = w.Point(sa, y0), c = w.Point(sb, y1) + w.normal * p;
                    b.AddBox(SubTrim, Vector3.Min(a, c), Vector3.Max(a, c), BoxFaces.All & ~PixelMeshBuilder.FaceFor(-w.normal));
                }
            }
        }

        /// <summary>
        /// 壁に回す横の帯（2026-12-12 腰の石の帯。y0〜y1、壁から p 出る、素材 sub）。開口部と重なる所は切る。表と裏は角の外まで、左右はその間（帯と同じ決まり）。
        /// </summary>
        static void BuildBand(CafeSpec s, WallSide side, Wall w, List<Rect2> openings, float y0, float y1, float p, int sub, PixelMeshBuilder b)
        {
            float d = 1f / 128f;
            bool fullLength = side == WallSide.Front || side == WallSide.Back;
            var cuts = openings.Where(r => r.y1 > y0 && r.y0 < y1).Select(r => (a: r.s0 - d, c: r.s1 + d)).OrderBy(x => x.a).ToList();
            float cur = fullLength ? -p : 0f, end = fullLength ? w.length + p : w.length;
            var segs = new List<(float, float)>();
            foreach (var (ca, cc) in cuts) { if (ca > cur) segs.Add((cur, ca)); cur = Mathf.Max(cur, cc); }
            if (end > cur) segs.Add((cur, end));
            foreach (var (sa, sb) in segs)
            {
                if (sb - sa < 2f * d) continue;
                Vector3 a = w.Point(sa, y0), c = w.Point(sb, y1) + w.normal * p;
                b.AddBox(sub, Vector3.Min(a, c), Vector3.Max(a, c), BoxFaces.All & ~PixelMeshBuilder.FaceFor(-w.normal) & ~BoxFaces.Bottom);
            }
        }

        /// <summary>建物の4つの角の柱（縁材）。基礎の上から軒の帯の下まで。壁から pilasterProjection 出て、壁に沿って pilasterWidth。</summary>
        static void BuildPilasters(CafeSpec s, PixelMeshBuilder b)
        {
            if (s.pilasterWidth <= 0f) return;
            float hw = s.width * 0.5f, hd = s.depth * 0.5f, pw = s.pilasterWidth, pp = s.pilasterProjection;
            float y0 = s.foundationHeight + Mathf.Max(0f, s.plinthHeight), y1 = s.WallTop - s.corniceHeight; // 2026-12-12：腰の石の帯があれば、その上から
            foreach (var (sx, sz) in new[] { (-1, -1), (1, -1), (1, 1), (-1, 1) })
            {
                float x0 = sx < 0 ? -hw - pp : hw - pw, x1 = sx < 0 ? -hw + pw : hw + pp;
                float z0 = sz < 0 ? -hd - pp : hd - pw, z1 = sz < 0 ? -hd + pw : hd + pp;
                b.AddBox(SubTrim, new Vector3(x0, y0, z0), new Vector3(x1, y1, z1), BoxFaces.Sides | BoxFaces.Top);
            }
        }

        /// <summary>
        /// 付ける物（attachments）を、建物の Prefab の子「付属_（Prefab の名前）」として置き直す（前の物は消す）。
        /// 屋上の客席（テーブルと椅子、パラソル）、花屋の店先の花など。テラスや屋上と同じ Prefab を使う。
        /// </summary>
        static void Attach(CafeSpec s, GameObject root)
        {
            // 同じ名前の子（付属_番号_Prefab）があれば使い回し、位置と向きだけ入れ直す（作り直すたびに Prefab の中の番号が変わらないように）。一覧にない子は消す
            var want = new HashSet<string>();
            for (int i = 0; i < s.attachments.Count; i++)
            {
                var a = s.attachments[i];
                string name = $"付属_{i:00}_{a.prefab}";
                want.Add(name);
                var t = root.transform.Find(name);
                if (t == null)
                {
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/{a.prefab}.prefab");
                    if (prefab == null) { Debug.LogWarning("[PixelCity] 付ける物の Prefab がありません: " + a.prefab); continue; }
                    var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root.transform);
                    go.name = name;
                    t = go.transform;
                }
                t.localPosition = a.position;
                t.localRotation = Quaternion.Euler(0f, a.yaw, 0f);
            }
            for (int i = root.transform.childCount - 1; i >= 0; i--)
            {
                var ch = root.transform.GetChild(i);
                if (ch.name.StartsWith("付属_") && !want.Contains(ch.name)) UnityEngine.Object.DestroyImmediate(ch.gameObject);
            }
        }
    }
}
