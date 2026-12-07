using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// ModernHouseSpec から、モダンな家（H4）を作る（2026-12-07 建物と設備 塊B）。
    /// メッシュは（設定値の名前）_Mesh.asset、Prefab は Prefabs/（名前）.prefab。作り直しはメニュー「PixelCity > 建物を再生成」。
    /// サブメッシュ：0 塗り壁、1 板張り、2 縁材、3 平らな屋根、4 コンクリート、5 大きな窓、6 横長の窓、7 窓、8 ドア、9 庇。
    /// </summary>
    public static class ModernHouseBuilder
    {
        const int SubRender = 0, SubWood = 1, SubTrim = 2, SubRoof = 3, SubConcrete = 4, SubLarge = 5, SubStrip = 6, SubWindow = 7, SubDoor = 8, SubCanopy = 9;
        const float Dot = 1f / PixelAssetUtil.DotsPerUnit;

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
            var mats = new[] { s.renderMaterial, s.woodMaterial, s.trimMaterial, s.roofMaterial, s.concreteMaterial, s.largeWindowMaterial, s.stripWindowMaterial, s.windowMaterial, s.doorMaterial, s.canopyMaterial };
            var b = new PixelMeshBuilder(mats.Length);
            foreach (int i in new[] { SubRender, SubWood, SubTrim, SubRoof, SubConcrete, SubCanopy }) b.SetUvScale(i, PixelAssetUtil.UvScaleFor(mats[i]));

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
            float hw = box.size.x * 0.5f, hd = box.size.z * 0.5f; var c = box.bottomCenter; c.y = 0f; // 高さは Point の y で渡す（箱の高さを二重に足さない）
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
            ModernOpeningKind.Strip => (new Vector2(96, 24) * Dot, 48 * Dot, SubStrip),
            ModernOpeningKind.Door => (new Vector2(32, 64) * Dot, 0f, SubDoor),
            _ => (new Vector2(32, 48) * Dot, 24 * Dot, SubWindow),
        };

        /// <summary>箱1つ：基礎（いちばん下の箱だけ）、4つの壁（開口部で分ける）、屋根。</summary>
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
            int wallSub = box.wood ? SubWood : SubRender;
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
                float wallTop = top + (box.slabRoof ? 0f : s.parapet.x);
                var xs = new List<float> { 0f, w.length }; var ys = new List<float> { floorY, wallTop };
                foreach (var h in holes) { xs.Add(h.r.s0); xs.Add(h.r.s1); ys.Add(h.r.y0); ys.Add(h.r.y1); }
                xs = xs.Distinct().OrderBy(v => v).ToList(); ys = ys.Distinct().OrderBy(v => v).ToList();
                for (int i = 0; i + 1 < xs.Count; i++)
                    for (int j = 0; j + 1 < ys.Count; j++)
                    {
                        float sw = xs[i + 1] - xs[i], sh = ys[j + 1] - ys[j];
                        if (sw < 1e-5f || sh < 1e-5f) continue;
                        float cs = (xs[i] + xs[i + 1]) * 0.5f, cy = (ys[j] + ys[j + 1]) * 0.5f;
                        if (holes.Any(h => h.r.Contains(cs, cy))) continue;
                        b.AddRect(wallSub, w.Point(xs[i], ys[j]), w.right * sw, Vector3.up * sh, new Vector2(w.uOffset + xs[i], ys[j]), w.normal);
                    }
                foreach (var h in holes) BuildOpening(s, w, h.o, h.r, h.sub, ground, b);
            }
            if (box.slabRoof) BuildSlab(s, box, b); else BuildParapetRoof(s, box, wallSub, b);
        }

        static void BuildOpening(ModernHouseSpec s, Wall w, ModernOpening o, R r, int sub, bool ground, PixelMeshBuilder b)
        {
            Vector3 inward = -w.normal * s.recessDepth;
            float width = r.s1 - r.s0, height = r.y1 - r.y0;
            bool door = o.kind == ModernOpeningKind.Door;
            if (!door) b.AddRect(SubTrim, w.Point(r.s0, r.y0), w.right * width, inward, new Vector2(r.s0, 0f), Vector3.up);
            b.AddRect(SubTrim, w.Point(r.s0, r.y1), w.right * width, inward, new Vector2(r.s0, 0f), Vector3.down);
            b.AddRect(SubTrim, w.Point(r.s0, r.y0), inward, Vector3.up * height, new Vector2(0f, r.y0), w.right);
            b.AddRect(SubTrim, w.Point(r.s1, r.y0), inward, Vector3.up * height, new Vector2(0f, r.y0), -w.right);
            Vector3 p0 = w.Point(r.s0, r.y0) + inward;
            b.AddQuad(sub, p0, p0 + Vector3.up * height, p0 + Vector3.up * height + w.right * width, p0 + w.right * width,
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f), w.normal);
            if (door && ground)
            {
                // ドアの前の段（コンクリート1段。基礎の外面から前へ）
                float near = s.plinth.y, e = 4 * Dot;
                Vector3 a = w.Point(r.s0 - e, r.y0 - s.plinth.x) + w.normal * near;
                Vector3 c = w.Point(r.s1 + e, r.y0) + w.normal * (near + s.doorStepDepth);
                b.AddBox(SubConcrete, Vector3.Min(a, c), Vector3.Max(a, c), BoxFaces.All & ~BoxFaces.Bottom & ~PixelMeshBuilder.FaceFor(-w.normal));
            }
        }

        /// <summary>平らな屋根の面、縁の立ち上がりの内側、笠木（四方）。</summary>
        static void BuildParapetRoof(ModernHouseSpec s, ModernBox box, int wallSub, PixelMeshBuilder b)
        {
            var c = box.bottomCenter; float hw = box.size.x * 0.5f, hd = box.size.z * 0.5f, t = s.parapet.y;
            float y = c.y + box.size.y, yTop = y + s.parapet.x, o = s.coping.y, ct = s.coping.x;
            b.AddRect(SubRoof, new Vector3(c.x - hw + t, y, c.z - hd + t), Vector3.right * (box.size.x - 2f * t), Vector3.forward * (box.size.z - 2f * t), new Vector2(c.x - hw + t, c.z - hd + t), Vector3.up);
            float h = s.parapet.x;
            b.AddRect(wallSub, new Vector3(c.x + hw - t, y, c.z - hd + t), Vector3.left * (box.size.x - 2f * t), Vector3.up * h, new Vector2(0f, y), Vector3.forward);
            b.AddRect(wallSub, new Vector3(c.x - hw + t, y, c.z + hd - t), Vector3.right * (box.size.x - 2f * t), Vector3.up * h, new Vector2(0f, y), Vector3.back);
            b.AddRect(wallSub, new Vector3(c.x - hw + t, y, c.z - hd + t), Vector3.forward * (box.size.z - 2f * t), Vector3.up * h, new Vector2(0f, y), Vector3.right);
            b.AddRect(wallSub, new Vector3(c.x + hw - t, y, c.z + hd - t), Vector3.back * (box.size.z - 2f * t), Vector3.up * h, new Vector2(0f, y), Vector3.left);
            b.AddBox(SubTrim, new Vector3(c.x - hw - o, yTop, c.z - hd - o), new Vector3(c.x + hw + o, yTop + ct, c.z - hd + t + o));
            b.AddBox(SubTrim, new Vector3(c.x - hw - o, yTop, c.z + hd - t - o), new Vector3(c.x + hw + o, yTop + ct, c.z + hd + o));
            b.AddBox(SubTrim, new Vector3(c.x - hw - o, yTop, c.z - hd + t + o), new Vector3(c.x - hw + t + o, yTop + ct, c.z + hd - t - o), BoxFaces.Left | BoxFaces.Right | BoxFaces.Top | BoxFaces.Bottom);
            b.AddBox(SubTrim, new Vector3(c.x + hw - t - o, yTop, c.z - hd + t + o), new Vector3(c.x + hw + o, yTop + ct, c.z + hd - t - o), BoxFaces.Left | BoxFaces.Right | BoxFaces.Top | BoxFaces.Bottom);
        }

        /// <summary>薄い屋根の板：四方へ s.slab.y 出し、厚み s.slab.x。上面は平らな屋根の絵、小口と下面は縁材。</summary>
        static void BuildSlab(ModernHouseSpec s, ModernBox box, PixelMeshBuilder b)
        {
            var c = box.bottomCenter; float hw = box.size.x * 0.5f + s.slab.y, hd = box.size.z * 0.5f + s.slab.y;
            float y = c.y + box.size.y;
            var min = new Vector3(c.x - hw, y, c.z - hd); var max = new Vector3(c.x + hw, y + s.slab.x, c.z + hd);
            b.AddBox(SubTrim, min, max, BoxFaces.Sides | BoxFaces.Bottom);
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
        }
    }
}
