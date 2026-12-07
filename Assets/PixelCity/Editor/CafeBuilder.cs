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
        const int SubmeshCount = 12;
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

            BuildFoundation(spec, b);
            foreach (WallSide side in Enum.GetValues(typeof(WallSide))) BuildWall(spec, side, b);
            BuildRoof(spec, b);
            foreach (var a in spec.awnings) BuildAwning(spec, a, b);
            foreach (var sg in spec.signs) BuildSign(spec, sg, b);
            if (spec.forecourtMaterial != null) b.SetUvScale(SubForecourt, PixelAssetUtil.UvScaleFor(spec.forecourtMaterial));
            if (spec.lineMaterial != null) b.SetUvScale(SubLine, PixelAssetUtil.UvScaleFor(spec.lineMaterial));
            if (spec.balconyMaterial != null) b.SetUvScale(SubBalcony, PixelAssetUtil.UvScaleFor(spec.balconyMaterial));
            foreach (var fc in spec.forecourts) BuildForecourt(spec, fc, b);
            foreach (var bc in spec.balconies) BuildBalcony(spec, bc, b);

            string specPath = AssetDatabase.GetAssetPath(spec);
            string folder = Path.GetDirectoryName(specPath).Replace('\\', '/');
            string baseName = spec.name.EndsWith("_Spec") ? spec.name.Substring(0, spec.name.Length - 5) : spec.name;
            var materials = b.KeepUsed(new[] { spec.wallMaterial, spec.roofMaterial, spec.trimMaterial, spec.windowMaterial, spec.doorMaterial, spec.stoneMaterial,
                spec.shopWindowMaterial, spec.awningMaterial, spec.signMaterial, spec.forecourtMaterial, spec.lineMaterial, spec.balconyMaterial });
            var mesh = PixelAssetUtil.SaveMesh(b, $"{folder}/{baseName}_Mesh.asset");
            return PixelAssetUtil.SavePrefab($"{PixelAssetUtil.PrefabFolder}/{baseName}.prefab", mesh, materials);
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
                    b.AddRect(SubWall, w.Point(xs[i], ys[j]), w.right * sw, Vector3.up * sh, new Vector2(w.uOffset + xs[i], ys[j]), w.normal);
                }
            foreach (var (o, r) in openings) BuildOpening(s, w, o, r, b);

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
            Vector3 inward = -w.normal * s.recessDepth;
            float width = r.s1 - r.s0, height = r.y1 - r.y0;
            bool door = o.kind == CafeOpeningKind.Door;
            if (!door) b.AddRect(SubTrim, w.Point(r.s0, r.y0), w.right * width, inward, new Vector2(r.s0, 0f), Vector3.up);
            b.AddRect(SubTrim, w.Point(r.s0, r.y1), w.right * width, inward, new Vector2(r.s0, 0f), Vector3.down);
            b.AddRect(SubTrim, w.Point(r.s0, r.y0), inward, Vector3.up * height, new Vector2(0f, r.y0), w.right);
            b.AddRect(SubTrim, w.Point(r.s1, r.y0), inward, Vector3.up * height, new Vector2(0f, r.y0), -w.right);

            int sub = o.kind == CafeOpeningKind.Door ? SubDoor : o.kind == CafeOpeningKind.ShopWindow ? SubShop : SubWindow;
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
            float yRoof = s.WallTop, yTop = s.WallTop + s.parapetHeight;
            // 屋根の面
            b.AddRect(SubRoof, new Vector3(-hw + t, yRoof, -hd + t), Vector3.right * (s.width - 2f * t), Vector3.forward * (s.depth - 2f * t),
                new Vector2(-hw + t, -hd + t), Vector3.up);
            // 立ち上がりの内側の面（レンガ）。外から見たときと同じ向きに模様を付ける
            float h = s.parapetHeight;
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
                b.AddBox(box.brick ? SubWall : SubTrim, min, max, BoxFaces.Sides | BoxFaces.Top);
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
    }
}
