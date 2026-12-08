using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// ModernHouseSpec から、モダンな家（H4）を作る（2026-12-07 建物と設備 塊B。同日の直しで作り直した）。
    /// メッシュは（設定値の名前）_Mesh.asset、Prefab は Prefabs/（名前）.prefab。作り直しはメニュー「PixelCity > 建物を再生成」。
    /// サブメッシュ：0 塗り壁、1 板張り、2 縁材、3 平らな屋根、4 コンクリート、5 大きな窓、6 横長の窓、7 窓、8 ドア、9 庇・帯・手すり（濃い色）。
    /// 直し（絵柄仕様 第5章の「上の階を、下の階にただ乗せた形にしない」「人が使う場所には出入り口」）：
    /// - 上の箱の壁が、下の箱の壁と同じ面にある辺では、下の箱の縁の立ち上がりを作らず、壁を上の箱へそのままつなぐ（面をそろえる）。
    /// - 下の箱の壁の上端に、濃い色の帯を回す（上下の箱をつなぐ帯。band）。
    /// - 上の箱がない部分の屋根の縁には、立ち上がりの上に金属の手すりを付ける（railing。バルコニー）。出入りは上の箱の掃き出し窓（Sliding）。
    /// - 壁の一部を板張りにする（woodZones。白い面を広くしない）。
    /// </summary>
    public static class ModernHouseBuilder
    {
        const int SubRender = 0, SubWood = 1, SubTrim = 2, SubRoof = 3, SubConcrete = 4, SubLarge = 5, SubStrip = 6, SubWindow = 7, SubDoor = 8, SubCanopy = 9;
        const int SubMetal = 10, SubLight = 11; // 2026-12-08 塊D：作り込み（detail）の部品だけが使う
        const float Dot = 1f / PixelAssetUtil.DotsPerUnit;
        const float Eps = 1e-4f;

        struct Wall { public Vector3 origin, right, normal; public float length, uOffset; public Vector3 Point(float s, float y) => origin + right * s + Vector3.up * y; }
        struct R { public float s0, s1, y0, y1; public bool Contains(float s, float y) => s > s0 && s < s1 && y > y0 && y < y1; }

        static void EnsureMaterials(ModernHouseSpec s)
        {
            Material M(Material cur, string name, string tex) => cur != null ? cur : PixelAssetUtil.EnsureLitMaterial(name, tex);
            s.renderMaterial = M(s.renderMaterial, "M_WallRender", "wall_render_01.png");
            s.woodMaterial = M(s.woodMaterial, "M_WallWood", "wall_wood_01.png");
            s.trimMaterial = s.trimMaterial != null ? s.trimMaterial : AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/M_Trim.mat");
            s.roofMaterial = M(s.roofMaterial, "M_RoofFlat", "roof_flat_01.png");
            s.concreteMaterial = M(s.concreteMaterial, "M_Concrete", "concrete_01.png");
            s.largeWindowMaterial = M(s.largeWindowMaterial, "M_WindowModernLarge", "window_modern_01.png");
            s.stripWindowMaterial = M(s.stripWindowMaterial, "M_WindowModernStrip", "window_modern_02.png");
            s.windowMaterial = M(s.windowMaterial, "M_WindowModern", "window_modern_03.png");
            s.doorMaterial = M(s.doorMaterial, "M_DoorModern", "door_modern_01.png");
            s.canopyMaterial = s.canopyMaterial != null ? s.canopyMaterial : StreetPropsBuilder.Paint("M_PaintCharcoal", new Color32(0x3A, 0x3A, 0x3C, 0xFF));
            EditorUtility.SetDirty(s);
        }

        public static GameObject Build(ModernHouseSpec s)
        {
            EnsureMaterials(s);
            var mats = new[] { s.renderMaterial, s.woodMaterial, s.trimMaterial, s.roofMaterial, s.concreteMaterial, s.largeWindowMaterial, s.stripWindowMaterial, s.windowMaterial, s.doorMaterial, s.canopyMaterial,
                s.detailMetalMaterial != null ? s.detailMetalMaterial : s.canopyMaterial, s.detailLightMaterial != null ? s.detailLightMaterial : s.trimMaterial };
            var b = new PixelMeshBuilder(mats.Length);
            foreach (int i in new[] { SubRender, SubWood, SubTrim, SubRoof, SubConcrete, SubCanopy, SubMetal, SubLight }) b.SetUvScale(i, PixelAssetUtil.UvScaleFor(mats[i]));

            for (int i = 0; i < s.boxes.Count; i++) BuildBox(s, s.boxes[i], i == 0, b);
            foreach (var c in s.canopies) BuildCanopy(s, c, b);

            string folder = Path.GetDirectoryName(AssetDatabase.GetAssetPath(s)).Replace('\\', '/');
            string baseName = s.name.EndsWith("_Spec") ? s.name.Substring(0, s.name.Length - 5) : s.name;
            mats = b.KeepUsed(mats);
            var mesh = PixelAssetUtil.SaveMesh(b, $"{folder}/{baseName}_Mesh.asset");
            return PixelAssetUtil.SavePrefab($"{PixelAssetUtil.PrefabFolder}/{baseName}.prefab", mesh, mats);
        }

        static Wall GetWall(ModernBox box, WallSide side)
        {
            float hw = box.size.x * 0.5f, hd = box.size.z * 0.5f; var c = box.bottomCenter; c.y = 0f; // 高さは Point の y で渡す
            switch (side)
            {
                case WallSide.Front: return new Wall { origin = c + new Vector3(-hw, 0f, -hd), right = Vector3.right, normal = Vector3.back, length = box.size.x, uOffset = 0f };
                case WallSide.Right: return new Wall { origin = c + new Vector3(hw, 0f, -hd), right = Vector3.forward, normal = Vector3.right, length = box.size.z, uOffset = box.size.x };
                case WallSide.Back: return new Wall { origin = c + new Vector3(hw, 0f, hd), right = Vector3.left, normal = Vector3.forward, length = box.size.x, uOffset = box.size.x + box.size.z };
                default: return new Wall { origin = c + new Vector3(-hw, 0f, hd), right = Vector3.back, normal = Vector3.left, length = box.size.z, uOffset = 2f * box.size.x + box.size.z };
            }
        }

        static (Vector2 size, float sill, int sub) Kind(ModernOpeningKind k) => k switch
        {
            ModernOpeningKind.Large => (new Vector2(64, 64) * Dot, 16 * Dot, SubLarge),
            ModernOpeningKind.Sliding => (new Vector2(64, 64) * Dot, 0f, SubLarge),
            ModernOpeningKind.Strip => (new Vector2(96, 24) * Dot, 48 * Dot, SubStrip),
            ModernOpeningKind.Door => (new Vector2(32, 64) * Dot, 0f, SubDoor),
            _ => (new Vector2(32, 48) * Dot, 24 * Dot, SubWindow),
        };

        /// <summary>
        /// この箱の壁（side）の上に、別の箱が同じ壁の面でのっている範囲（壁に沿った s の区間）。
        /// そこでは縁の立ち上がり・笠木・手すりを作らず、上の箱の壁へそのままつなぐ。
        /// </summary>
        static List<(float s0, float s1)> Covered(ModernHouseSpec s, ModernBox box, WallSide side)
        {
            var list = new List<(float, float)>();
            float top = box.bottomCenter.y + box.size.y;
            var w = GetWall(box, side);
            foreach (var u in s.boxes)
            {
                if (u == box || Mathf.Abs(u.bottomCenter.y - top) > Eps) continue;
                var uw = GetWall(u, side);
                // 同じ面か（法線の向きの位置が同じ）
                if (Mathf.Abs(Vector3.Dot(uw.origin - w.origin, w.normal)) > Eps) continue;
                float a = Vector3.Dot(uw.origin - w.origin, w.right), c = a + uw.length;
                list.Add((Mathf.Max(0f, Mathf.Min(a, c)), Mathf.Min(w.length, Mathf.Max(a, c))));
            }
            return list;
        }

        /// <summary>区間 [0, len] から covered を除いた区間。</summary>
        static List<(float s0, float s1)> Free(float len, List<(float s0, float s1)> covered)
        {
            var cuts = new List<float> { 0f, len };
            foreach (var (a, c) in covered) { cuts.Add(a); cuts.Add(c); }
            cuts = cuts.Distinct().OrderBy(v => v).ToList();
            var free = new List<(float, float)>();
            for (int i = 0; i + 1 < cuts.Count; i++)
            {
                float m = (cuts[i] + cuts[i + 1]) * 0.5f;
                if (cuts[i + 1] - cuts[i] > Eps && !covered.Any(cv => m > cv.s0 && m < cv.s1)) free.Add((cuts[i], cuts[i + 1]));
            }
            return free;
        }

        /// <summary>箱1つ：基礎（いちばん下の箱だけ）、4つの壁（開口部と板張りの範囲で分ける）、縁の立ち上がり（上の箱がのる範囲を除く）、屋根、帯、手すり。</summary>
        static void BuildBox(ModernHouseSpec s, ModernBox box, bool ground, PixelMeshBuilder b)
        {
            var c = box.bottomCenter;
            float hw = box.size.x * 0.5f, hd = box.size.z * 0.5f;
            float floorY = c.y + (ground ? s.plinth.x : 0f);
            float top = c.y + box.size.y;
            if (ground)
            {
                float o = s.plinth.y;
                b.AddBox(SubConcrete, new Vector3(c.x - hw - o, c.y, c.z - hd - o), new Vector3(c.x + hw + o, floorY, c.z + hd + o), BoxFaces.Sides | BoxFaces.Top);
            }
            int baseSub = box.wood ? SubWood : SubRender;
            foreach (WallSide side in System.Enum.GetValues(typeof(WallSide)))
            {
                var w = GetWall(box, side);
                var holes = new List<(ModernOpening o, R r, int sub)>();
                foreach (var op in box.openings.Where(o => o.wall == side))
                {
                    var (size, sill, sub) = Kind(op.kind);
                    var r = new R { s0 = op.center - size.x * 0.5f, s1 = op.center + size.x * 0.5f, y0 = floorY + sill, y1 = floorY + sill + size.y };
                    if (r.s0 < 0f || r.s1 > w.length || r.y1 > top) Debug.LogWarning($"[PixelCity] モダンな家の開口部が壁からはみ出しています: {side} {op.kind} {op.center}");
                    holes.Add((op, r, sub));
                }
                var zones = box.wood ? new List<ModernZone>() : box.woodZones.Where(z => z.wall == side).ToList();
                var xs = new List<float> { 0f, w.length }; var ys = new List<float> { floorY, top };
                foreach (var h in holes) { xs.Add(h.r.s0); xs.Add(h.r.s1); ys.Add(h.r.y0); ys.Add(h.r.y1); }
                foreach (var z in zones) { xs.Add(Mathf.Clamp(z.s0, 0f, w.length)); xs.Add(Mathf.Clamp(z.s1, 0f, w.length)); }
                xs = xs.Distinct().OrderBy(v => v).ToList(); ys = ys.Distinct().OrderBy(v => v).ToList();
                for (int i = 0; i + 1 < xs.Count; i++)
                    for (int j = 0; j + 1 < ys.Count; j++)
                    {
                        float sw = xs[i + 1] - xs[i], sh = ys[j + 1] - ys[j];
                        if (sw < 1e-5f || sh < 1e-5f) continue;
                        float cs = (xs[i] + xs[i + 1]) * 0.5f, cy = (ys[j] + ys[j + 1]) * 0.5f;
                        if (holes.Any(h => h.r.Contains(cs, cy))) continue;
                        int sub = zones.Any(z => cs > z.s0 && cs < z.s1) ? SubWood : baseSub;
                        b.AddRect(sub, w.Point(xs[i], ys[j]), w.right * sw, Vector3.up * sh, new Vector2(w.uOffset + xs[i], ys[j]), w.normal);
                    }
                foreach (var h in holes) BuildOpening(s, w, h.o, h.r, h.sub, ground, b);
                // 縁の立ち上がりの外の面（上の箱がのらない範囲だけ）
                if (!box.slabRoof)
                    foreach (var (s0, s1) in Free(w.length, Covered(s, box, side)))
                        b.AddRect(baseSub, w.Point(s0, top), w.right * (s1 - s0), Vector3.up * s.parapet.x, new Vector2(w.uOffset + s0, top), w.normal);
            }
            if (s.detail && ground) DetailBase(s, box, floorY, b);
            if (box.band) BuildBand(box, b, s.detail);
            if (box.slabRoof) BuildSlab(s, box, b); else BuildParapetRoof(s, box, baseSub, b);
        }

        static void BuildOpening(ModernHouseSpec s, Wall w, ModernOpening o, R r, int sub, bool ground, PixelMeshBuilder b)
        {
            Vector3 inward = -w.normal * s.recessDepth;
            float width = r.s1 - r.s0, height = r.y1 - r.y0;
            bool floorLevel = o.kind == ModernOpeningKind.Door || o.kind == ModernOpeningKind.Sliding;
            if (!floorLevel) b.AddRect(SubTrim, w.Point(r.s0, r.y0), w.right * width, inward, new Vector2(r.s0, 0f), Vector3.up);
            b.AddRect(SubTrim, w.Point(r.s0, r.y1), w.right * width, inward, new Vector2(r.s0, 0f), Vector3.down);
            b.AddRect(SubTrim, w.Point(r.s0, r.y0), inward, Vector3.up * height, new Vector2(0f, r.y0), w.right);
            b.AddRect(SubTrim, w.Point(r.s1, r.y0), inward, Vector3.up * height, new Vector2(0f, r.y0), -w.right);
            if (floorLevel && !ground) b.AddRect(SubTrim, w.Point(r.s0, r.y0), w.right * width, inward, new Vector2(r.s0, 0f), Vector3.up); // 掃き出し窓の敷居
            Vector3 p0 = w.Point(r.s0, r.y0) + inward;
            b.AddQuad(sub, p0, p0 + Vector3.up * height, p0 + Vector3.up * height + w.right * width, p0 + w.right * width,
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f), w.normal);
            if (s.detail) DetailOpening(s, w, o, r, b);
            if (o.kind == ModernOpeningKind.Door && ground)
            {
                // ドアの前の段（コンクリート1段。基礎の外面から前へ）
                float near = s.plinth.y, e = 4 * Dot;
                Vector3 a = w.Point(r.s0 - e, r.y0 - s.plinth.x) + w.normal * near;
                Vector3 c = w.Point(r.s1 + e, r.y0) + w.normal * (near + s.doorStepDepth);
                b.AddBox(SubConcrete, Vector3.Min(a, c), Vector3.Max(a, c), BoxFaces.All & ~BoxFaces.Bottom & ~PixelMeshBuilder.FaceFor(-w.normal));
            }
        }

        /// <summary>壁の上端の帯（濃い色。高さ8ドット、4ドット外へ出す）。上の箱との境目に回し、上下の箱をつなぐ。</summary>
        static void BuildBand(ModernBox box, PixelMeshBuilder b, bool detail = false)
        {
            var c = box.bottomCenter; float hw = box.size.x * 0.5f, hd = box.size.z * 0.5f, top = c.y + box.size.y, h = 8 * Dot, p = 4 * Dot;
            float y0 = top - h;
            if (detail)
            {
                // 水切り：帯の下の縁に、1ドット外へ出た2ドットの薄い板（帯の下に細い影の線ができ、帯が厚い板に見える）
                float q = p + Dot;
                b.AddBox(SubMetal, new Vector3(c.x - hw - q, y0 - Dot, c.z - hd - q), new Vector3(c.x + hw + q, y0 + Dot, c.z + hd + q), BoxFaces.All);
            }
            b.AddBox(SubCanopy, new Vector3(c.x - hw - p, y0, c.z - hd - p), new Vector3(c.x + hw + p, top, c.z - hd), BoxFaces.All & ~BoxFaces.Back);
            b.AddBox(SubCanopy, new Vector3(c.x - hw - p, y0, c.z + hd), new Vector3(c.x + hw + p, top, c.z + hd + p), BoxFaces.All & ~BoxFaces.Front);
            b.AddBox(SubCanopy, new Vector3(c.x - hw - p, y0, c.z - hd), new Vector3(c.x - hw, top, c.z + hd), BoxFaces.Left | BoxFaces.Top | BoxFaces.Bottom);
            b.AddBox(SubCanopy, new Vector3(c.x + hw, y0, c.z - hd), new Vector3(c.x + hw + p, top, c.z + hd), BoxFaces.Right | BoxFaces.Top | BoxFaces.Bottom);
        }

        /// <summary>平らな屋根の面、縁の立ち上がりの内側の面と笠木（上の箱がのる範囲を除く）、手すり。</summary>
        static void BuildParapetRoof(ModernHouseSpec s, ModernBox box, int wallSub, PixelMeshBuilder b)
        {
            var c = box.bottomCenter; float hw = box.size.x * 0.5f, hd = box.size.z * 0.5f, t = s.parapet.y;
            float y = c.y + box.size.y, yTop = y + s.parapet.x, o = s.coping.y, ct = s.coping.x;
            b.AddRect(SubRoof, new Vector3(c.x - hw + t, y, c.z - hd + t), Vector3.right * (box.size.x - 2f * t), Vector3.forward * (box.size.z - 2f * t), new Vector2(c.x - hw + t, c.z - hd + t), Vector3.up);
            foreach (WallSide side in System.Enum.GetValues(typeof(WallSide)))
            {
                var w = GetWall(box, side);
                foreach (var (s0, s1) in Free(w.length, Covered(s, box, side)))
                {
                    // 内側の面（壁の面から t だけ内側。角では内側の範囲に切る）
                    float a = Mathf.Max(s0, t), e = Mathf.Min(s1, w.length - t);
                    if (e - a > Eps)
                    {
                        Vector3 p0 = w.Point(e, y) - w.normal * t;
                        b.AddRect(wallSub, p0, -w.right * (e - a), Vector3.up * s.parapet.x, new Vector2(0f, y), -w.normal);
                    }
                    // 笠木（立ち上がりの上。内外へ o だけ出す。角は箱の外まで延ばす）
                    float ca = s0 <= Eps ? -o : s0, ce = s1 >= w.length - Eps ? w.length + o : s1;
                    Vector3 q0 = w.Point(ca, yTop) + w.normal * o, q1 = w.Point(ce, yTop + ct) - w.normal * (t + o);
                    b.AddBox(SubTrim, Vector3.Min(q0, q1), Vector3.Max(q0, q1));
                    if (box.railing) Railing(b, w, ca + 2 * Dot, ce - 2 * Dot, yTop + ct, y + 36 * Dot, -t * 0.5f, s.detail);
                }
            }
        }

        /// <summary>金属の手すり：柱（2ドット角、32ドットごと）、上の横木（4ドット×2ドット）、中の横木（2ドット）。n＝壁の面からの位置（内側が負）。</summary>
        static void Railing(PixelMeshBuilder b, Wall w, float s0, float s1, float y0, float y1, float n, bool detail = false)
        {
            int posts = Mathf.Max(1, Mathf.RoundToInt((s1 - s0) / (32 * Dot)));
            if (detail)
            {
                // 柱の台座（4ドット角、1ドット）、下の横木（2ドット）、上の横木の笠（6ドット幅）
                for (int i = 0; i <= posts; i++)
                {
                    float sp = Mathf.Lerp(s0, s1, (float)i / posts);
                    Vector3 p = w.Point(sp, y0) + w.normal * n;
                    b.AddBox(SubMetal, p - new Vector3(2 * Dot, 0f, 2 * Dot), p + new Vector3(2 * Dot, Dot, 2 * Dot), BoxFaces.Sides | BoxFaces.Top);
                }
                Vector3 la = w.Point(s0, y0 + 4 * Dot) + w.normal * (n - Dot), lc = w.Point(s1, y0 + 6 * Dot) + w.normal * (n + Dot);
                b.AddBox(SubMetal, Vector3.Min(la, lc), Vector3.Max(la, lc));
                Vector3 ta = w.Point(s0 - Dot, y1) + w.normal * (n - 3 * Dot), tc = w.Point(s1 + Dot, y1 + Dot) + w.normal * (n + 3 * Dot);
                b.AddBox(SubMetal, Vector3.Min(ta, tc), Vector3.Max(ta, tc));
            }
            for (int i = 0; i <= posts; i++)
            {
                float sp = Mathf.Lerp(s0, s1, (float)i / posts);
                Vector3 p = w.Point(sp, y0) + w.normal * n;
                b.AddBox(SubCanopy, p - new Vector3(Dot, 0f, Dot), p + new Vector3(Dot, y1 - y0, Dot), BoxFaces.Sides);
            }
            foreach (var (ya, yb) in new[] { (y1 - 4 * Dot, y1), ((y0 + y1) * 0.5f - Dot, (y0 + y1) * 0.5f + Dot) })
            {
                Vector3 a = w.Point(s0, ya) + w.normal * (n - Dot), c = w.Point(s1, yb) + w.normal * (n + Dot);
                b.AddBox(SubCanopy, Vector3.Min(a, c), Vector3.Max(a, c));
            }
        }

        /// <summary>薄い屋根の板：四方へ s.slab.y 出し、厚み s.slab.x。上面は平らな屋根の絵、小口と下面は濃い色。</summary>
        static void BuildSlab(ModernHouseSpec s, ModernBox box, PixelMeshBuilder b)
        {
            var c = box.bottomCenter; float hw = box.size.x * 0.5f + s.slab.y, hd = box.size.z * 0.5f + s.slab.y;
            float y = c.y + box.size.y;
            var min = new Vector3(c.x - hw, y, c.z - hd); var max = new Vector3(c.x + hw, y + s.slab.x, c.z + hd);
            b.AddBox(SubCanopy, min, max, BoxFaces.Sides | BoxFaces.Bottom);
            b.AddRect(SubRoof, new Vector3(min.x, max.y, min.z), Vector3.right * (max.x - min.x), Vector3.forward * (max.z - min.z), new Vector2(min.x, min.z), Vector3.up);
        }

        /// <summary>玄関の上の薄い庇（板。壁から前へ出す）。</summary>
        static void BuildCanopy(ModernHouseSpec s, ModernCanopy cn, PixelMeshBuilder b)
        {
            var box = s.boxes[cn.box];
            var w = GetWall(box, cn.wall);
            float y = box.bottomCenter.y + (cn.box == 0 ? s.plinth.x : 0f) + cn.height;
            Vector3 a = w.Point(cn.center - cn.size.x * 0.5f, y), c = w.Point(cn.center + cn.size.x * 0.5f, y + cn.size.z) + w.normal * cn.size.y;
            b.AddBox(SubCanopy, Vector3.Min(a, c), Vector3.Max(a, c), BoxFaces.All & ~PixelMeshBuilder.FaceFor(-w.normal));
            if (s.detail)
            {
                // 庇の鼻先：前の縁の下に、2ドット下がった金属の縁（庇が厚く見える）と、左右の端の小さな受け
                Vector3 fa = w.Point(cn.center - cn.size.x * 0.5f, y - 2 * Dot) + w.normal * (cn.size.y - Dot), fc = w.Point(cn.center + cn.size.x * 0.5f, y) + w.normal * cn.size.y;
                b.AddBox(SubMetal, Vector3.Min(fa, fc), Vector3.Max(fa, fc));
                foreach (float e in new[] { -1f, 1f })
                {
                    float sp = cn.center + e * (cn.size.x * 0.5f - Dot);
                    Vector3 ba = w.Point(sp - Dot, y - 6 * Dot), bc = w.Point(sp + Dot, y) + w.normal * (4 * Dot);
                    b.AddBox(SubMetal, Vector3.Min(ba, bc), Vector3.Max(ba, bc), BoxFaces.All & ~PixelMeshBuilder.FaceFor(-w.normal));
                }
            }
        }

        // ---- 作り込み（2026-12-08 重さの対策と作り込みの見本 塊D。detail が ON のときだけ） ----

        /// <summary>
        /// 窓とドアのまわり：外の面に1ドット出た2ドットの枠（上と左右。ドアと掃き出し窓は下を作らない）、窓の下に窓台（3ドット出す、左右へ3ドット長い、2ドット厚）。
        /// ドア：右に表札（6×4ドット、明るい）と、灯り（3×5ドット、明るいかさ。光らせない）、左に郵便受け（6×8ドット、金属）。
        /// </summary>
        static void DetailOpening(ModernHouseSpec s, Wall w, ModernOpening o, R r, PixelMeshBuilder b)
        {
            bool floorLevel = o.kind == ModernOpeningKind.Door || o.kind == ModernOpeningKind.Sliding;
            float f = 2 * Dot, out1 = Dot;
            void Bar(float sa, float ya, float sb, float yb, float depth, int sub)
            {
                Vector3 a = w.Point(sa, ya), c = w.Point(sb, yb) + w.normal * depth;
                b.AddBox(sub, Vector3.Min(a, c), Vector3.Max(a, c), BoxFaces.All & ~PixelMeshBuilder.FaceFor(-w.normal));
            }
            Bar(r.s0 - f, r.y1, r.s1 + f, r.y1 + f, out1, SubMetal);           // 上
            Bar(r.s0 - f, r.y0, r.s0, r.y1, out1, SubMetal);                   // 左
            Bar(r.s1, r.y0, r.s1 + f, r.y1, out1, SubMetal);                   // 右
            if (!floorLevel) Bar(r.s0 - 3 * Dot, r.y0 - f, r.s1 + 3 * Dot, r.y0, 3 * Dot, SubMetal); // 窓台
            if (o.kind == ModernOpeningKind.Door)
            {
                Bar(r.s1 + 6 * Dot, r.y0 + 40 * Dot, r.s1 + 12 * Dot, r.y0 + 44 * Dot, 0.5f * Dot, SubLight);   // 表札
                Bar(r.s1 + 7 * Dot, r.y0 + 50 * Dot, r.s1 + 10 * Dot, r.y0 + 55 * Dot, 3 * Dot, SubLight);       // 灯りのかさ
                Bar(r.s1 + 8 * Dot, r.y0 + 55 * Dot, r.s1 + 9 * Dot, r.y0 + 57 * Dot, 1.5f * Dot, SubMetal);     // 灯りの台
                Bar(r.s0 - 12 * Dot, r.y0 + 28 * Dot, r.s0 - 6 * Dot, r.y0 + 36 * Dot, 3 * Dot, SubMetal);       // 郵便受け
                Bar(r.s0 - 11 * Dot, r.y0 + 34 * Dot, r.s0 - 7 * Dot, r.y0 + 35 * Dot, 3.5f * Dot, SubLight);    // 郵便受けの口
            }
        }

        /// <summary>
        /// 1階の箱の足もと：壁の下端に、1ドット出た2ドットの金属の水切り（基礎と壁の境目の線）。
        /// 雨どい：表から見て右の前の角に、縦の管（2ドット角）を、帯の下から基礎まで。上に受け口、下に曲がり。
        /// </summary>
        static void DetailBase(ModernHouseSpec s, ModernBox box, float floorY, PixelMeshBuilder b)
        {
            var c = box.bottomCenter; float hw = box.size.x * 0.5f, hd = box.size.z * 0.5f, q = Dot;
            b.AddBox(SubMetal, new Vector3(c.x - hw - q, floorY, c.z - hd - q), new Vector3(c.x + hw + q, floorY + 2 * Dot, c.z + hd + q), BoxFaces.Sides | BoxFaces.Top);
            float top = c.y + box.size.y - 8 * Dot; // 帯の下
            float x = c.x + hw - 4 * Dot, z = c.z - hd - 3 * Dot;
            b.AddBox(SubMetal, new Vector3(x - Dot, floorY + 4 * Dot, z - Dot), new Vector3(x + Dot, top, z + Dot), BoxFaces.Sides);
            b.AddBox(SubMetal, new Vector3(x - 2 * Dot, top - 3 * Dot, z - 2 * Dot), new Vector3(x + 2 * Dot, top, z + 2 * Dot), BoxFaces.All);     // 受け口
            b.AddBox(SubMetal, new Vector3(x - Dot, floorY, z - 4 * Dot), new Vector3(x + Dot, floorY + 4 * Dot, z + Dot), BoxFaces.All);         // 下の曲がり
        }
    }
}
