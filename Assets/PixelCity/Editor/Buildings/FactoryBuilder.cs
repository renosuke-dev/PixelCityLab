using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 工場（F1、FactorySpec）と倉庫（F2、WarehouseSpec）の形を作る（2026-12-07 建物と設備 塊D）。
    /// メッシュは（設定値の名前）_Mesh.asset、Prefab は Prefabs/（名前）.prefab。作り直しはメニュー「PixelCity > 建物を再生成」。
    /// 作りの決まり（絵柄仕様 第5章）：窓とドアは12ドットへこませる（倉庫の引き戸は壁の外に付ける）、基礎の段差4ドット、縁に厚み（帯、屋根の板の小口）。
    /// </summary>
    public static class FactoryBuilder
    {
        const float Dot = 1f / PixelAssetUtil.DotsPerUnit;

        struct Wall { public Vector3 origin, right, normal; public float length, uOffset; public Vector3 Point(float s, float y) => origin + right * s + Vector3.up * y; }
        struct R { public float s0, s1, y0, y1; public bool Contains(float s, float y) => s > s0 && s < s1 && y > y0 && y < y1; }

        static Wall GetWall(float w, float d, WallSide side)
        {
            float hw = w * 0.5f, hd = d * 0.5f;
            switch (side)
            {
                case WallSide.Front: return new Wall { origin = new Vector3(-hw, 0f, -hd), right = Vector3.right, normal = Vector3.back, length = w, uOffset = 0f };
                case WallSide.Right: return new Wall { origin = new Vector3(hw, 0f, -hd), right = Vector3.forward, normal = Vector3.right, length = d, uOffset = w };
                case WallSide.Back: return new Wall { origin = new Vector3(hw, 0f, hd), right = Vector3.left, normal = Vector3.forward, length = w, uOffset = w + d };
                default: return new Wall { origin = new Vector3(-hw, 0f, hd), right = Vector3.back, normal = Vector3.left, length = d, uOffset = 2f * w + d };
            }
        }

        /// <summary>壁の長方形（bottom〜top）を、穴（holes）の辺で格子に分け、穴でない所だけ面を作る。</summary>
        static void WallPanel(PixelMeshBuilder b, int sub, Wall w, float bottom, float top, List<R> holes)
        {
            var xs = new List<float> { 0f, w.length }; var ys = new List<float> { bottom, top };
            foreach (var h in holes) { xs.Add(h.s0); xs.Add(h.s1); ys.Add(h.y0); ys.Add(h.y1); }
            xs = xs.Distinct().OrderBy(v => v).ToList(); ys = ys.Distinct().OrderBy(v => v).ToList();
            for (int i = 0; i + 1 < xs.Count; i++)
                for (int j = 0; j + 1 < ys.Count; j++)
                {
                    float sw = xs[i + 1] - xs[i], sh = ys[j + 1] - ys[j];
                    if (sw < 1e-5f || sh < 1e-5f) continue;
                    float cs = (xs[i] + xs[i + 1]) * 0.5f, cy = (ys[j] + ys[j + 1]) * 0.5f;
                    if (holes.Any(h => h.Contains(cs, cy))) continue;
                    b.AddRect(sub, w.Point(xs[i], ys[j]), w.right * sw, Vector3.up * sh, new Vector2(w.uOffset + xs[i], ys[j]), w.normal);
                }
        }

        /// <summary>へこませた開口部：内側の4面（縁材。下の面は sill＝true のときだけ）と、奥の部品の絵（UV 0〜1）。</summary>
        static void Recess(PixelMeshBuilder b, int trimSub, int sub, Wall w, R r, float depth, bool sill)
        {
            Vector3 inward = -w.normal * depth; float width = r.s1 - r.s0, height = r.y1 - r.y0;
            if (sill) b.AddRect(trimSub, w.Point(r.s0, r.y0), w.right * width, inward, new Vector2(r.s0, 0f), Vector3.up);
            b.AddRect(trimSub, w.Point(r.s0, r.y1), w.right * width, inward, new Vector2(r.s0, 0f), Vector3.down);
            b.AddRect(trimSub, w.Point(r.s0, r.y0), inward, Vector3.up * height, new Vector2(0f, r.y0), w.right);
            b.AddRect(trimSub, w.Point(r.s1, r.y0), inward, Vector3.up * height, new Vector2(0f, r.y0), -w.right);
            Vector3 p0 = w.Point(r.s0, r.y0) + inward;
            b.AddQuad(sub, p0, p0 + Vector3.up * height, p0 + Vector3.up * height + w.right * width, p0 + w.right * width,
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f), w.normal);
        }

        static void BoxOnWall(PixelMeshBuilder b, int sub, Wall w, float s0, float s1, float y0, float y1, float n0, float n1)
        {
            Vector3 p = w.Point(s0, y0) + w.normal * n0, q = w.Point(s1, y1) + w.normal * n1;
            b.AddBox(sub, Vector3.Min(p, q), Vector3.Max(p, q), BoxFaces.All & ~PixelMeshBuilder.FaceFor(-w.normal));
        }

        static string Save(ScriptableObject spec, PixelMeshBuilder b, Material[] mats)
        {
            string folder = Path.GetDirectoryName(AssetDatabase.GetAssetPath(spec)).Replace('\\', '/');
            string baseName = spec.name.EndsWith("_Spec") ? spec.name.Substring(0, spec.name.Length - 5) : spec.name;
            mats = b.KeepUsed(mats);
            var mesh = PixelAssetUtil.SaveMesh(b, $"{folder}/{baseName}_Mesh.asset");
            var prefab = PixelAssetUtil.SavePrefab($"{PixelAssetUtil.PrefabFolder}/{baseName}.prefab", mesh, mats);
            return $"{AssetDatabase.GetAssetPath(prefab)}（三角形 {mesh.triangles.Length / 3}）";
        }

        /// <summary>波板のマテリアル（波板の絵とノーマルマップに、色を掛ける）。無ければ作る。</summary>
        public static Material Corrugated(string name, Color color)
        {
            string path = $"{PixelAssetUtil.MaterialFolder}/{name}.mat";
            bool isNew = AssetDatabase.LoadAssetAtPath<Material>(path) == null;
            var m = PixelAssetUtil.EnsureLitMaterial(name, "corrugated_01.png", color);
            if (isNew)
            {
                var n = AssetDatabase.LoadAssetAtPath<Texture2D>($"{PixelAssetUtil.TextureFolder}/corrugated_01_n.png");
                m.SetTexture("_BumpMap", n); m.SetFloat("_BumpScale", 1f); m.EnableKeyword("_NORMALMAP");
                m.SetFloat("_Smoothness", 0.25f);
                EditorUtility.SetDirty(m);
            }
            return m;
        }

        // ---- F1 工場 ----

        const int FWall = 0, FRoof = 1, FGlazing = 2, FWindow = 3, FShutter = 4, FDoor = 5, FTrim = 6, FConcrete = 7, FFlue = 8;

        static void Ensure(FactorySpec s)
        {
            Material Get(string n) => AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/{n}.mat");
            if (s.wallMaterial == null) s.wallMaterial = Get("M_WallBrick"); // Unity の null 判定（設定値を上書きしたあとの空の参照は、?? では null と見なされない）
            if (s.roofMaterial == null) s.roofMaterial = Corrugated("M_CorrugatedRoofDark", new Color(0.55f, 0.57f, 0.60f)); // Unity の null 判定（設定値を上書きしたあとの空の参照は、?? では null と見なされない）
            if (s.glazingMaterial == null) s.glazingMaterial = PixelAssetUtil.EnsureLitMaterial("M_GlazingFactory", "glazing_factory_01.png"); // Unity の null 判定（設定値を上書きしたあとの空の参照は、?? では null と見なされない）
            if (s.windowMaterial == null) s.windowMaterial = PixelAssetUtil.EnsureLitMaterial("M_WindowFactory", "window_factory_01.png"); // Unity の null 判定（設定値を上書きしたあとの空の参照は、?? では null と見なされない）
            if (s.shutterMaterial == null) s.shutterMaterial = PixelAssetUtil.EnsureLitMaterial("M_DoorShutter", "door_shutter_01.png"); // Unity の null 判定（設定値を上書きしたあとの空の参照は、?? では null と見なされない）
            if (s.doorMaterial == null) s.doorMaterial = Get("M_Door"); // Unity の null 判定（設定値を上書きしたあとの空の参照は、?? では null と見なされない）
            if (s.trimMaterial == null) s.trimMaterial = Get("M_Trim"); // Unity の null 判定（設定値を上書きしたあとの空の参照は、?? では null と見なされない）
            if (s.concreteMaterial == null) s.concreteMaterial = PixelAssetUtil.EnsureLitMaterial("M_Concrete", "concrete_01.png"); // Unity の null 判定（設定値を上書きしたあとの空の参照は、?? では null と見なされない）
            if (s.flueMaterial == null) s.flueMaterial = Get("M_ChimneyFlueDeep"); // Unity の null 判定（設定値を上書きしたあとの空の参照は、?? では null と見なされない）
            EditorUtility.SetDirty(s);
        }

        public static string BuildFactory(FactorySpec s)
        {
            Ensure(s);
            var mats = new[] { s.wallMaterial, s.roofMaterial, s.glazingMaterial, s.windowMaterial, s.shutterMaterial, s.doorMaterial, s.trimMaterial, s.concreteMaterial, s.flueMaterial };
            var b = new PixelMeshBuilder(mats.Length);
            foreach (int i in new[] { FWall, FRoof, FGlazing, FTrim, FConcrete, FFlue }) b.SetUvScale(i, PixelAssetUtil.UvScaleFor(mats[i]));
            float hw = s.width * 0.5f, hd = s.depth * 0.5f, floorY = s.plinth.x, H = floorY + s.wallHeight, t = s.depth / s.teeth, h = s.toothHeight;
            // 基礎
            float o = s.plinth.y;
            b.AddBox(FConcrete, new Vector3(-hw - o, 0f, -hd - o), new Vector3(hw + o, floorY, hd + o), BoxFaces.Sides | BoxFaces.Top);
            // 壁と開口部
            foreach (WallSide side in System.Enum.GetValues(typeof(WallSide)))
            {
                var w = GetWall(s.width, s.depth, side);
                var holes = new List<(FactoryOpening op, R r)>();
                foreach (var op in s.openings.Where(x => x.wall == side))
                {
                    Vector2 size; float y0;
                    switch (op.kind)
                    {
                        case FactoryOpeningKind.Shutter: size = new Vector2(1f, 1f); y0 = floorY; break;
                        case FactoryOpeningKind.Door: size = new Vector2(0.25f, 0.5f); y0 = floorY; break;
                        default: size = new Vector2(0.375f, 0.25f); y0 = floorY + s.highWindowSill; break;
                    }
                    holes.Add((op, new R { s0 = op.center - size.x * 0.5f, s1 = op.center + size.x * 0.5f, y0 = y0, y1 = y0 + size.y }));
                }
                WallPanel(b, FWall, w, floorY, H, holes.Select(x => x.r).ToList());
                foreach (var (op, r) in holes)
                {
                    int sub = op.kind == FactoryOpeningKind.Shutter ? FShutter : op.kind == FactoryOpeningKind.Door ? FDoor : FWindow;
                    Recess(b, FTrim, sub, w, r, s.recessDepth, op.kind == FactoryOpeningKind.HighWindow);
                    if (op.kind == FactoryOpeningKind.HighWindow)
                        BoxOnWall(b, FTrim, w, r.s0 - 4 * Dot, r.s1 + 4 * Dot, r.y0 - 4 * Dot, r.y0, 0f, 4 * Dot); // 細い窓台
                    else if (op.kind == FactoryOpeningKind.Shutter)
                    {
                        BoxOnWall(b, FTrim, w, r.s0 - 8 * Dot, r.s1 + 8 * Dot, r.y1, r.y1 + 8 * Dot, 0f, 4 * Dot); // まぐさ
                        BoxOnWall(b, FConcrete, w, r.s0 - 8 * Dot, r.s1 + 8 * Dot, 0f, floorY, o, o + 0.25f); // 搬入口の前の土間（基礎の高さ）
                    }
                    else BoxOnWall(b, FConcrete, w, r.s0 - 4 * Dot, r.s1 + 4 * Dot, 0f, floorY, o, o + 0.125f); // ドアの前の段
                }
                // 妻側（左右）の、のこぎりの形の立ち上がり
                if (side == WallSide.Left || side == WallSide.Right)
                {
                    for (int k = 0; k < s.teeth; k++)
                    {
                        float z0 = -hd + k * t, z1 = z0 + t;
                        float s0 = side == WallSide.Right ? z0 + hd : hd - z0, s1 = side == WallSide.Right ? z1 + hd : hd - z1;
                        b.AddTriangle(FWall, w.Point(s0, H), w.Point(s1, H), w.Point(s1, H + h),
                            new Vector2(w.uOffset + s0, H), new Vector2(w.uOffset + s1, H), new Vector2(w.uOffset + s1, H + h), w.normal);
                    }
                }
            }
            // 表と裏の壁の上端の帯
            float eb = s.eaveBand.x, ep = s.eaveBand.y;
            b.AddBox(FTrim, new Vector3(-hw - ep, H - eb, -hd - ep), new Vector3(hw + ep, H, -hd));
            b.AddBox(FTrim, new Vector3(-hw - ep, H - eb, hd), new Vector3(hw + ep, H, hd + ep));
            // のこぎり屋根：歯ごとに、表へ下がる斜面（波板。妻側へ verge だけ出す）と、裏を向く明かり取り
            float xa = -hw - s.verge, xb = hw + s.verge, rt = 4 * Dot;
            for (int k = 0; k < s.teeth; k++)
            {
                float z0 = -hd + k * t, z1 = z0 + t;
                Vector3 a0 = new Vector3(xa, H, z0), a1 = new Vector3(xa, H + h, z1), b1 = new Vector3(xb, H + h, z1), b0 = new Vector3(xb, H, z0);
                float slope = Mathf.Sqrt(t * t + h * h);
                Vector3 up = new Vector3(0f, t, -h).normalized;
                Vector3 lift = up * rt;
                b.AddQuad(FRoof, a0 + lift, a1 + lift, b1 + lift, b0 + lift, new Vector2(xa, 0f), new Vector2(xa, slope), new Vector2(xb, slope), new Vector2(xb, 0f), up);
                // 斜面の小口（妻側の2辺と、下の端）
                b.AddQuadFacing(FTrim, a0, a0 + lift, a1 + lift, a1, Vector2.zero, new Vector2(0f, rt), new Vector2(slope, rt), new Vector2(slope, 0f), Vector3.left);
                b.AddQuadFacing(FTrim, b0, b0 + lift, b1 + lift, b1, Vector2.zero, new Vector2(0f, rt), new Vector2(slope, rt), new Vector2(slope, 0f), Vector3.right);
                b.AddQuadFacing(FTrim, a0, a0 + lift, b0 + lift, b0, Vector2.zero, new Vector2(0f, rt), new Vector2(xb - xa, rt), new Vector2(xb - xa, 0f), Vector3.back);
                // 明かり取り（z1 の面、H〜H+h、+Z を向く）と、その上の縁
                b.AddRect(FGlazing, new Vector3(hw, H, z1), Vector3.left * s.width, Vector3.up * h, new Vector2(0f, 0f), Vector3.forward);
                b.AddBox(FTrim, new Vector3(xa, H + h, z1), new Vector3(xb, H + h + rt, z1 + 4 * Dot));
            }
            // ボイラー室（2026-12-07 まとめ作業 A-3）と煙突
            foreach (var a in s.annexes) Annex(b, s, a);
            foreach (var c in s.chimneys) Chimney(b, s, c);
            return Save(s, b, mats);
        }

        /// <summary>
        /// ボイラー室：本体の裏の壁（+Z）に付く平屋のレンガの棟。本体に接する面（−Z）は作らない。
        /// 基礎（本体と同じ段差）、レンガの壁、裏の人のドアと右の格子窓（へこませる）、平らな屋根（コンクリートの上面）と縁材の立ち上がり（8ドット）。
        /// 太い管：棟の左の壁から出て、本体の裏の壁に沿って −X へ伸び、曲がって本体の壁に入る（管は縁材の色、継ぎ目の輪と、壁に留める金具）。
        /// </summary>
        static void Annex(PixelMeshBuilder b, FactorySpec s, FactoryAnnex a)
        {
            float floorY = s.plinth.x, o = s.plinth.y, top = floorY + a.height;
            float hw = a.size.x * 0.5f, hd = a.size.y * 0.5f;
            var c = new Vector3(a.center.x, 0f, a.center.y);
            float backZ = s.depth * 0.5f; // 本体の裏の壁の面
            // 基礎（本体の側は、本体の基礎に重ねる）
            b.AddBox(FConcrete, new Vector3(c.x - hw - o, 0f, backZ), new Vector3(c.x + hw + o, floorY, c.z + hd + o), BoxFaces.Sides | BoxFaces.Top);
            foreach (WallSide side in new[] { WallSide.Right, WallSide.Back, WallSide.Left })
            {
                var w = GetWall(a.size.x, a.size.y, side);
                w.origin += c;
                var holes = new List<(FactoryOpeningKind kind, R r)>();
                if (side == WallSide.Back) holes.Add((FactoryOpeningKind.Door, new R { s0 = 0.5f - 0.125f, s1 = 0.5f + 0.125f, y0 = floorY, y1 = floorY + 0.5f }));
                if (side == WallSide.Right) holes.Add((FactoryOpeningKind.HighWindow, new R { s0 = hd - 0.1875f, s1 = hd + 0.1875f, y0 = floorY + 0.5f, y1 = floorY + 0.75f }));
                WallPanel(b, FWall, w, floorY, top, holes.Select(x => x.r).ToList());
                foreach (var (kind, r) in holes)
                {
                    Recess(b, FTrim, kind == FactoryOpeningKind.Door ? FDoor : FWindow, w, r, s.recessDepth, kind == FactoryOpeningKind.HighWindow);
                    if (kind == FactoryOpeningKind.HighWindow) BoxOnWall(b, FTrim, w, r.s0 - 4 * Dot, r.s1 + 4 * Dot, r.y0 - 4 * Dot, r.y0, 0f, 4 * Dot);
                    else BoxOnWall(b, FConcrete, w, r.s0 - 4 * Dot, r.s1 + 4 * Dot, 0f, floorY, o, o + 0.125f); // ドアの前の段
                }
            }
            // 平らな屋根：上面（コンクリート）と、縁材の立ち上がり（壁から4ドット外へ、高さ8ドット）
            b.AddRect(FConcrete, new Vector3(c.x - hw, top, backZ), Vector3.right * a.size.x, Vector3.forward * (c.z + hd - backZ), new Vector2(c.x - hw, backZ), Vector3.up);
            float e = 4 * Dot, ph = 8 * Dot;
            b.AddBox(FTrim, new Vector3(c.x - hw - e, top - 4 * Dot, c.z + hd - e), new Vector3(c.x + hw + e, top + ph, c.z + hd + e));
            b.AddBox(FTrim, new Vector3(c.x - hw - e, top - 4 * Dot, backZ), new Vector3(c.x - hw + e, top + ph, c.z + hd - e));
            b.AddBox(FTrim, new Vector3(c.x + hw - e, top - 4 * Dot, backZ), new Vector3(c.x + hw + e, top + ph, c.z + hd - e));
            // 太い管（X に沿う）：棟の左の壁から、本体の裏の壁に沿って pipeEndX まで。曲がって本体の壁へ（Z に沿う短い管）
            float py = floorY + a.pipe.x, pr = a.pipe.y, pz = backZ + pr + 6 * Dot, x0 = c.x - hw, x1 = a.pipeEndX;
            PipeX(b, FTrim, new Vector3(x1 - pr, py, pz), new Vector3(x0, py, pz), pr);
            PipeZ(b, FTrim, new Vector3(x1, py, backZ), new Vector3(x1, py, pz + pr), pr);
            // 継ぎ目の輪（管より2ドット太い）と、壁に留める金具
            foreach (float x in new[] { x0 - 4 * Dot, (x0 + x1) * 0.5f, x1 + pr + 4 * Dot })
                PipeX(b, FTrim, new Vector3(x - 2 * Dot, py, pz), new Vector3(x + 2 * Dot, py, pz), pr + 2 * Dot);
            foreach (float x in new[] { (x0 + x1) * 0.5f - 0.25f, (x0 + x1) * 0.5f + 0.25f })
                b.AddBox(FTrim, new Vector3(x - 2 * Dot, py - pr - 4 * Dot, backZ), new Vector3(x + 2 * Dot, py - pr, pz + 2 * Dot));
        }

        /// <summary>X に沿う丸い管（8角）。両端にふた。</summary>
        static void PipeX(PixelMeshBuilder b, int sub, Vector3 from, Vector3 to, float r) => Pipe(b, sub, from, to, r, Vector3.up, Vector3.forward);
        static void PipeZ(PixelMeshBuilder b, int sub, Vector3 from, Vector3 to, float r) => Pipe(b, sub, from, to, r, Vector3.up, Vector3.right);

        static void Pipe(PixelMeshBuilder b, int sub, Vector3 from, Vector3 to, float r, Vector3 u, Vector3 v)
        {
            const int n = 8;
            var axis = (to - from).normalized; float len = (to - from).magnitude;
            for (int i = 0; i < n; i++)
            {
                float a0 = 2f * Mathf.PI * (i + 0.5f) / n, a1 = 2f * Mathf.PI * (i + 1.5f) / n;
                Vector3 d0 = u * Mathf.Cos(a0) + v * Mathf.Sin(a0), d1 = u * Mathf.Cos(a1) + v * Mathf.Sin(a1);
                b.AddQuadFacing(sub, from + d0 * r, to + d0 * r, to + d1 * r, from + d1 * r,
                    new Vector2(0f, 0f), new Vector2(len, 0f), new Vector2(len, r), new Vector2(0f, r), (d0 + d1).normalized);
            }
            foreach (var (p, dir) in new[] { (from, -axis), (to, axis) })
                for (int i = 0; i < n; i++)
                {
                    float a0 = 2f * Mathf.PI * (i + 0.5f) / n, a1 = 2f * Mathf.PI * (i + 1.5f) / n;
                    Vector3 d0 = u * Mathf.Cos(a0) + v * Mathf.Sin(a0), d1 = u * Mathf.Cos(a1) + v * Mathf.Sin(a1);
                    b.AddTriangle(sub, p, p + d0 * r, p + d1 * r, Vector2.zero, new Vector2(r, 0f), new Vector2(0f, r), dir);
                }
        }

        /// <summary>丸い煙突：下の台（レンガの箱、32ドット）、少し細くなる筒、上の方の縁材の帯、てっぺんの縁と暗い穴。</summary>
        static void Chimney(PixelMeshBuilder b, FactorySpec s, FactoryChimney c)
        {
            var p = new Vector3(c.position.x, 0f, c.position.y);
            float baseW = c.radius.x * 2f + 0.125f, baseH = c.baseHeight;
            b.AddBox(FConcrete, p - new Vector3(baseW * 0.5f + 4 * Dot, 0f, baseW * 0.5f + 4 * Dot), p + new Vector3(baseW * 0.5f + 4 * Dot, s.plinth.x, baseW * 0.5f + 4 * Dot), BoxFaces.Sides | BoxFaces.Top);
            b.AddBox(FWall, p - new Vector3(baseW * 0.5f, -s.plinth.x, baseW * 0.5f), p + new Vector3(baseW * 0.5f, baseH, baseW * 0.5f), BoxFaces.Sides);
            b.AddBox(FTrim, p - new Vector3(baseW * 0.5f + 4 * Dot, -baseH, baseW * 0.5f + 4 * Dot), p + new Vector3(baseW * 0.5f + 4 * Dot, baseH + 8 * Dot, baseW * 0.5f + 4 * Dot), BoxFaces.Sides | BoxFaces.Top);
            float y0 = baseH + 8 * Dot, top = c.height;
            PropMesh.Cylinder(b, FWall, p + Vector3.up * y0, c.radius.x, c.radius.y, top - y0, 16, false);
            float bandY = top - 0.5f, rBand = Mathf.Lerp(c.radius.x, c.radius.y, (bandY - y0) / (top - y0)) + 4 * Dot;
            PropMesh.Cylinder(b, FTrim, p + Vector3.up * bandY, rBand, rBand, 8 * Dot, 16, true, true);
            PropMesh.Cylinder(b, FTrim, p + Vector3.up * (top - 8 * Dot), c.radius.y + 4 * Dot, c.radius.y + 4 * Dot, 8 * Dot, 16, false, true);
            // てっぺん：縁材の輪（上面）と、暗い穴
            float rOut = c.radius.y + 4 * Dot, rIn = c.radius.y - 4 * Dot;
            for (int i = 0; i < 16; i++)
            {
                float a0 = 2f * Mathf.PI * i / 16, a1 = 2f * Mathf.PI * (i + 1) / 16;
                Vector3 d0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)), d1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
                Vector3 T = p + Vector3.up * top;
                b.AddQuad(FTrim, T + d0 * rIn, T + d0 * rOut, T + d1 * rOut, T + d1 * rIn, new Vector2(d0.x, d0.z) * rIn, new Vector2(d0.x, d0.z) * rOut, new Vector2(d1.x, d1.z) * rOut, new Vector2(d1.x, d1.z) * rIn, Vector3.up);
            }
            PropMesh.Disc(b, FFlue, p + Vector3.up * (top - 0.25f), rIn, Vector3.right, Vector3.forward, Vector3.up, 16);
            // 穴の内側の筒（内向きの面）
            for (int i = 0; i < 16; i++)
            {
                float a0 = 2f * Mathf.PI * i / 16, a1 = 2f * Mathf.PI * (i + 1) / 16;
                Vector3 d0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)), d1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
                Vector3 lo = p + Vector3.up * (top - 0.25f), hi = p + Vector3.up * top;
                b.AddQuad(FFlue, lo + d0 * rIn, hi + d0 * rIn, hi + d1 * rIn, lo + d1 * rIn, Vector2.zero, Vector2.up, Vector2.one, Vector2.right, -(d0 + d1).normalized);
            }
        }

        // ---- F2 倉庫 ----

        const int WWall = 0, WRoof = 1, WDoor = 2, WWindow = 3, WTrim = 4, WConcrete = 5;

        static void Ensure(WarehouseSpec s)
        {
            Material Get(string n) => AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/{n}.mat");
            if (s.wallMaterial == null) s.wallMaterial = Corrugated("M_CorrugatedWall", new Color(0.86f, 0.90f, 0.88f)); // Unity の null 判定（設定値を上書きしたあとの空の参照は、?? では null と見なされない）
            if (s.roofMaterial == null) s.roofMaterial = Corrugated("M_CorrugatedRoof", new Color(0.66f, 0.70f, 0.76f)); // Unity の null 判定（設定値を上書きしたあとの空の参照は、?? では null と見なされない）
            if (s.doorMaterial == null) s.doorMaterial = PixelAssetUtil.EnsureLitMaterial("M_DoorSliding", "door_sliding_01.png"); // Unity の null 判定（設定値を上書きしたあとの空の参照は、?? では null と見なされない）
            if (s.windowMaterial == null) s.windowMaterial = PixelAssetUtil.EnsureLitMaterial("M_WindowFactory", "window_factory_01.png"); // Unity の null 判定（設定値を上書きしたあとの空の参照は、?? では null と見なされない）
            if (s.trimMaterial == null) s.trimMaterial = Get("M_Trim"); // Unity の null 判定（設定値を上書きしたあとの空の参照は、?? では null と見なされない）
            if (s.concreteMaterial == null) s.concreteMaterial = PixelAssetUtil.EnsureLitMaterial("M_Concrete", "concrete_01.png"); // Unity の null 判定（設定値を上書きしたあとの空の参照は、?? では null と見なされない）
            EditorUtility.SetDirty(s);
        }

        public static string BuildWarehouse(WarehouseSpec s)
        {
            Ensure(s);
            var mats = new[] { s.wallMaterial, s.roofMaterial, s.doorMaterial, s.windowMaterial, s.trimMaterial, s.concreteMaterial };
            var b = new PixelMeshBuilder(mats.Length);
            foreach (int i in new[] { WWall, WRoof, WTrim, WConcrete }) b.SetUvScale(i, PixelAssetUtil.UvScaleFor(mats[i]));
            float hw = s.width * 0.5f, hl = s.length * 0.5f, floorY = s.plinth.x, E = floorY + s.eaveHeight, ridge = E + s.roofRise, o = s.plinth.y;
            float pitch = s.roofRise / hw;
            b.AddBox(WConcrete, new Vector3(-hw - o, 0f, -hl - o), new Vector3(hw + o, floorY, hl + o), BoxFaces.Sides | BoxFaces.Top);
            foreach (WallSide side in System.Enum.GetValues(typeof(WallSide)))
            {
                var w = GetWall(s.width, s.length, side);
                var holes = new List<R>();
                if (side == WallSide.Left || side == WallSide.Right)
                    foreach (float c in s.sideWindows) holes.Add(new R { s0 = c - 0.1875f, s1 = c + 0.1875f, y0 = floorY + s.windowSill, y1 = floorY + s.windowSill + 0.25f });
                WallPanel(b, WWall, w, floorY, E, holes);
                foreach (var r in holes)
                {
                    Recess(b, WTrim, WWindow, w, r, 0.09375f, true);
                    BoxOnWall(b, WTrim, w, r.s0 - 4 * Dot, r.s1 + 4 * Dot, r.y0 - 4 * Dot, r.y0, 0f, 4 * Dot);
                }
                if (side == WallSide.Front || side == WallSide.Back)
                {
                    // 妻面の三角形
                    b.AddTriangle(WWall, w.Point(0f, E), w.Point(hw, ridge), w.Point(s.width, E),
                        new Vector2(w.uOffset, E), new Vector2(w.uOffset + hw, ridge), new Vector2(w.uOffset + s.width, E), w.normal);
                }
                if (side == WallSide.Front)
                {
                    // 引き戸（壁の外に doorOffset だけ出した板）と、上の戸車のレール（縁材。戸の幅の2倍、引き込む側へ延ばす）、下の土間
                    float d0 = s.doorCenter - s.doorSize.x * 0.5f, d1 = s.doorCenter + s.doorSize.x * 0.5f, dy1 = floorY + s.doorSize.y;
                    Vector3 p0 = w.Point(d0, floorY) + w.normal * s.doorOffset;
                    b.AddQuad(WDoor, p0, p0 + Vector3.up * s.doorSize.y, p0 + Vector3.up * s.doorSize.y + w.right * s.doorSize.x, p0 + w.right * s.doorSize.x,
                        new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f), w.normal);
                    BoxOnWall(b, WTrim, w, d0, d0 + 4 * Dot, floorY, dy1, 0f, s.doorOffset);
                    BoxOnWall(b, WTrim, w, d1 - 4 * Dot, d1, floorY, dy1, 0f, s.doorOffset);
                    BoxOnWall(b, WTrim, w, d0 - 4 * Dot, d1 + s.doorSize.x * 0.75f, dy1, dy1 + 8 * Dot, 0f, s.doorOffset + 4 * Dot);
                    BoxOnWall(b, WConcrete, w, d0 - 8 * Dot, d1 + 8 * Dot, 0f, floorY, o, o + 0.25f);
                }
            }
            // 屋根：2つの斜面（波板。上面は板の厚みだけ持ち上げる）、軒裏、小口、棟の押さえ
            float ov = s.overhang, th = s.roofThickness;
            float xE = hw + ov, yE = E - ov * pitch, z0 = -hl - ov, z1 = hl + ov;
            float slope = Mathf.Sqrt(xE * xE + (ridge - yE) * (ridge - yE));
            foreach (int sg in new[] { -1, 1 })
            {
                Vector3 n = new Vector3(sg * pitch, 1f, 0f).normalized;
                Vector3 eA = new Vector3(sg * xE, yE, z0), eB = new Vector3(sg * xE, yE, z1), rA = new Vector3(0f, ridge, z0), rB = new Vector3(0f, ridge, z1);
                Vector3 lift = Vector3.up * th;
                b.AddQuadFacing(WRoof, eA + lift, rA + lift, rB + lift, eB + lift, new Vector2(z0, 0f), new Vector2(z0, slope), new Vector2(z1, slope), new Vector2(z1, 0f), n);
                b.AddQuadFacing(WTrim, eA, rA, rB, eB, new Vector2(z0, 0f), new Vector2(z0, slope), new Vector2(z1, slope), new Vector2(z1, 0f), -n);
                b.AddQuadFacing(WTrim, eA, eA + lift, eB + lift, eB, new Vector2(z0, 0f), new Vector2(z0, th), new Vector2(z1, th), new Vector2(z1, 0f), new Vector3(sg, 0f, 0f));
                foreach (var (z, dir) in new[] { (z0, -1f), (z1, 1f) })
                    b.AddQuadFacing(WTrim, new Vector3(sg * xE, yE, z), new Vector3(sg * xE, yE + th, z), new Vector3(0f, ridge + th, z), new Vector3(0f, ridge, z),
                        Vector2.zero, new Vector2(0f, th), new Vector2(slope, th), new Vector2(slope, 0f), new Vector3(0f, 0f, dir));
            }
            b.AddBox(WTrim, new Vector3(-6 * Dot, ridge + th - 2 * Dot, z0), new Vector3(6 * Dot, ridge + th + 4 * Dot, z1));
            return Save(s, b, mats);
        }
    }
}
