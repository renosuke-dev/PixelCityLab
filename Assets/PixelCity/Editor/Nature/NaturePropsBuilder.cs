using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// NaturePropsSpec（設定値）から、形を C# で作る自然物を作る（2026-12-07 Phase 2 塊C）。
    /// 作る Prefab：RockSet01（庭石3個組）、Stump01（切り株）、Log01（倒木）、Pot01（鉢）、Ivy01（ツタ）、FlowerBed01（花壇の枠）。
    /// メッシュは Art/Models/Nature/（名前）_Mesh.asset。作り直しはメニュー「PixelCity > 岩・切り株・倒木・鉢・ツタ・花壇を再生成」。
    /// 岩・切り株・倒木・鉢は動かない。ツタは草と同じ風のシェーダー（SG_PixelWindLit）で、板の上側ほど少し揺れる。
    /// </summary>
    public static class NaturePropsBuilder
    {
        const string SpecPath = PixelAssetUtil.ModelFolder + "/NatureProps_Spec.asset";
        const string MeshFolder = PixelAssetUtil.ModelFolder + "/Nature";
        const float Dot = 1f / PixelAssetUtil.DotsPerUnit;

        [MenuItem("PixelCity/岩・切り株・倒木・鉢・ツタ・花壇を再生成")]
        public static void Menu() => Debug.Log("[PixelCity] " + BuildAll());

        public static NaturePropsSpec LoadOrCreate()
        {
            var spec = AssetDatabase.LoadAssetAtPath<NaturePropsSpec>(SpecPath);
            if (spec != null) return spec;
            spec = ScriptableObject.CreateInstance<NaturePropsSpec>();
            AssetDatabase.CreateAsset(spec, SpecPath);
            return spec;
        }

        public static string BuildAll()
        {
            var s = LoadOrCreate();
            EnsureMaterials(s);
            if (!AssetDatabase.IsValidFolder(MeshFolder)) AssetDatabase.CreateFolder(PixelAssetUtil.ModelFolder, "Nature");
            var log = new List<string>
            {
                Save("RockSet01", BuildRocks(s), s.stoneMaterial),
                Save("Stump01", BuildStump(s), s.barkMaterial, s.ringsMaterial),
                Save("Log01", BuildLog(s), s.barkMaterial, s.ringsMaterial),
                Save("Pot01", BuildPot(s), s.potMaterial, s.soilMaterial),
                Save("Ivy01", BuildIvy(s), s.ivyMaterial),
                Save("FlowerBed01", BuildBed(s), s.bedRimMaterial, s.soilMaterial),
            };
            AssetDatabase.SaveAssets();
            return string.Join("\n", log);
        }

        static void EnsureMaterials(NaturePropsSpec s)
        {
            bool c = false;
            if (s.stoneMaterial == null) { s.stoneMaterial = PixelAssetUtil.EnsureLitMaterial("M_GardenStone", "stone_garden_01.png"); c = true; }
            if (s.barkMaterial == null) { s.barkMaterial = PixelAssetUtil.EnsureLitMaterial("M_TreeBark02", "tree_bark_02.png"); c = true; }
            if (s.ringsMaterial == null) { s.ringsMaterial = PixelAssetUtil.EnsureLitMaterial("M_TreeRings", "tree_rings_01.png"); c = true; }
            if (s.potMaterial == null) { s.potMaterial = PixelAssetUtil.EnsureLitMaterial("M_Terracotta", "terracotta_01.png"); c = true; }
            // 土：車道の絵（細かな粒）に茶色を掛けて使う（新しい絵は作らない）
            if (s.soilMaterial == null) { s.soilMaterial = PixelAssetUtil.EnsureLitMaterial("M_Soil", "ground_road_02_fine.png", new Color(0.8f, 0.64f, 0.5f)); c = true; }
            if (s.ivyMaterial == null) { s.ivyMaterial = NatureTreeSetup.CopyMaterial("M_GrassTuft", "M_Ivy", "ivy_patch_01.png", m => m.SetFloat("_WindAmplitudeDots", 1f)); c = true; }
            if (s.bedRimMaterial == null) { s.bedRimMaterial = AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/M_StoneBlock.mat"); c = true; }
            if (c) EditorUtility.SetDirty(s);
        }

        static string Save(string name, PixelMeshBuilder b, params Material[] materials)
        {
            var mesh = PixelAssetUtil.SaveMesh(b, $"{MeshFolder}/{name}_Mesh.asset");
            var prefab = PixelAssetUtil.SavePrefab($"{PixelAssetUtil.PrefabFolder}/{name}.prefab", mesh, materials);
            return $"{AssetDatabase.GetAssetPath(prefab)}（三角形 {mesh.triangles.Length / 3}）";
        }

        // ---- 庭石・岩 ----

        static PixelMeshBuilder BuildRocks(NaturePropsSpec s)
        {
            var b = new PixelMeshBuilder(1);
            b.SetUvScale(0, PixelAssetUtil.UvScaleFor(s.stoneMaterial));
            var (verts, faces) = Icosphere();
            foreach (var r in s.rocks)
            {
                var rnd = new System.Random(r.seed * 7919 + 17);
                var rot = Quaternion.Euler(0f, r.yaw, 0f);
                var off = new Vector3(r.offset.x, 0f, r.offset.y);
                var p = new Vector3[verts.Count];
                for (int i = 0; i < verts.Count; i++)
                {
                    float d = 1f + s.rockRoughness * ((float)rnd.NextDouble() * 2f - 1f);
                    var v = Vector3.Scale(verts[i] * d, r.size * 0.5f);
                    v.y += r.size.y * (0.5f - s.rockSink);
                    v.y = Mathf.Max(v.y, -r.size.y * 0.1f); // 下は平らに（地面の中）
                    p[i] = off + rot * v;
                }
                Vector3 center = off + Vector3.up * r.size.y * 0.3f;
                foreach (var f in faces)
                {
                    Vector3 a = p[f.x], c = p[f.y], d = p[f.z];
                    var n = Vector3.Cross(c - a, d - a).normalized;
                    if (Vector3.Dot(n, (a + c + d) / 3f - center) < 0f) n = -n;
                    b.AddTriangle(0, a, c, d, FaceUV(a, n, center), FaceUV(c, n, center), FaceUV(d, n, center), n);
                }
            }
            return b;
        }

        /// <summary>面の向き n の平面に位置を写した UV（1unit＝1.0）。絵の縦は真上を面に写した向き。</summary>
        static Vector2 FaceUV(Vector3 p, Vector3 n, Vector3 origin)
        {
            Vector3 up = Vector3.ProjectOnPlane(Vector3.up, n);
            if (up.sqrMagnitude < 0.01f) up = Vector3.ProjectOnPlane(Vector3.forward, n);
            up.Normalize();
            Vector3 right = Vector3.Cross(n, up).normalized;
            Vector3 d = p - origin;
            return new Vector2(Vector3.Dot(d, right), Vector3.Dot(d, up));
        }

        /// <summary>正二十面体を1回分けた球（頂点42、面80）。</summary>
        static (List<Vector3>, List<Vector3Int>) Icosphere()
        {
            float t = (1f + Mathf.Sqrt(5f)) / 2f;
            var v = new List<Vector3>
            {
                new(-1, t, 0), new(1, t, 0), new(-1, -t, 0), new(1, -t, 0), new(0, -1, t), new(0, 1, t),
                new(0, -1, -t), new(0, 1, -t), new(t, 0, -1), new(t, 0, 1), new(-t, 0, -1), new(-t, 0, 1),
            };
            for (int i = 0; i < v.Count; i++) v[i] = v[i].normalized;
            var f = new List<Vector3Int>
            {
                new(0, 11, 5), new(0, 5, 1), new(0, 1, 7), new(0, 7, 10), new(0, 10, 11), new(1, 5, 9), new(5, 11, 4), new(11, 10, 2), new(10, 7, 6), new(7, 1, 8),
                new(3, 9, 4), new(3, 4, 2), new(3, 2, 6), new(3, 6, 8), new(3, 8, 9), new(4, 9, 5), new(2, 4, 11), new(6, 2, 10), new(8, 6, 7), new(9, 8, 1),
            };
            var mid = new Dictionary<long, int>();
            int Mid(int a, int c)
            {
                long key = a < c ? ((long)a << 32) | (uint)c : ((long)c << 32) | (uint)a;
                if (mid.TryGetValue(key, out int i)) return i;
                v.Add(((v[a] + v[c]) * 0.5f).normalized);
                mid[key] = v.Count - 1;
                return v.Count - 1;
            }
            var f2 = new List<Vector3Int>();
            foreach (var tri in f)
            {
                int a = Mid(tri.x, tri.y), c = Mid(tri.y, tri.z), d = Mid(tri.z, tri.x);
                f2.Add(new(tri.x, a, d)); f2.Add(new(tri.y, c, a)); f2.Add(new(tri.z, d, c)); f2.Add(new(a, c, d));
            }
            return (v, f2);
        }

        // ---- 切り株・倒木 ----

        /// <summary>年輪の絵（4種、横に並ぶ）の中の、断面の円の UV。</summary>
        static Vector2 RingUV(NaturePropsSpec s, int variant, float angle)
        {
            float r = s.ringRadiusInCell;
            return new Vector2((variant + 0.5f + Mathf.Cos(angle) * r) / 4f, 0.5f + Mathf.Sin(angle) * r);
        }

        static PixelMeshBuilder BuildStump(NaturePropsSpec s)
        {
            var b = new PixelMeshBuilder(2);
            b.SetUvScale(0, PixelAssetUtil.UvScaleFor(s.barkMaterial));
            int n = s.barkSides;
            float r = s.stumpRadius, h = s.stumpHeight;
            // 輪：根元（張り出し、少し地面の中）→ 張り出しの上 → 上の端
            var rings = new[] { (y: -0.01f, rad: r + s.stumpFlare), (y: 0.03125f, rad: r + s.stumpFlare * 0.35f), (y: h, rad: r) };
            float v = 0f;
            for (int k = 0; k + 1 < rings.Length; k++)
            {
                var (y0, r0) = rings[k]; var (y1, r1) = rings[k + 1];
                float len = Vector2.Distance(new Vector2(r0, y0), new Vector2(r1, y1));
                for (int i = 0; i < n; i++)
                {
                    float a0 = 2f * Mathf.PI * i / n, a1 = 2f * Mathf.PI * (i + 1) / n;
                    Vector3 d0 = new(Mathf.Cos(a0), 0f, Mathf.Sin(a0)), d1 = new(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
                    float s0 = a0 * r, s1 = a1 * r;
                    b.AddQuad(0, d0 * r0 + Vector3.up * y0, d0 * r1 + Vector3.up * y1, d1 * r1 + Vector3.up * y1, d1 * r0 + Vector3.up * y0,
                        new Vector2(s0, v), new Vector2(s0, v + len), new Vector2(s1, v + len), new Vector2(s1, v),
                        d0, d0, d1, d1, (d0 + d1).normalized);
                }
                v += len;
            }
            // 上の面（年輪）
            for (int i = 0; i < n; i++)
            {
                float a0 = 2f * Mathf.PI * i / n, a1 = 2f * Mathf.PI * (i + 1) / n;
                b.AddTriangle(1, Vector3.up * h, new Vector3(Mathf.Cos(a0) * r, h, Mathf.Sin(a0) * r), new Vector3(Mathf.Cos(a1) * r, h, Mathf.Sin(a1) * r),
                    new Vector2((0 + 0.5f) / 4f, 0.5f), RingUV(s, 0, a0), RingUV(s, 0, a1), Vector3.up);
            }
            return b;
        }

        static PixelMeshBuilder BuildLog(NaturePropsSpec s)
        {
            var b = new PixelMeshBuilder(2);
            b.SetUvScale(0, PixelAssetUtil.UvScaleFor(s.barkMaterial));
            int n = s.barkSides;
            float r = s.logRadius, half = s.logLength * 0.5f, cy = r * 0.92f; // 少し地面に沈める
            Vector3 P(float x, float a, float rad) => new Vector3(x, cy + Mathf.Sin(a) * rad, Mathf.Cos(a) * rad);
            for (int i = 0; i < n; i++)
            {
                float a0 = 2f * Mathf.PI * i / n, a1 = 2f * Mathf.PI * (i + 1) / n;
                Vector3 n0 = new(0f, Mathf.Sin(a0), Mathf.Cos(a0)), n1 = new(0f, Mathf.Sin(a1), Mathf.Cos(a1));
                float s0 = a0 * r, s1 = a1 * r;
                // 樹皮の筋が丸太の長さの向きに通るよう、v を長さに沿わせる
                b.AddQuad(0, P(-half, a0, r), P(half, a0, r * 0.94f), P(half, a1, r * 0.94f), P(-half, a1, r),
                    new Vector2(s0, -half), new Vector2(s0, half), new Vector2(s1, half), new Vector2(s1, -half),
                    n0, n0, n1, n1, (n0 + n1).normalized);
                // 両端の断面
                b.AddTriangle(1, new Vector3(-half, cy, 0f), P(-half, a0, r), P(-half, a1, r),
                    new Vector2(1.5f / 4f, 0.5f), RingUV(s, 1, a0), RingUV(s, 1, a1), Vector3.left);
                b.AddTriangle(1, new Vector3(half, cy, 0f), P(half, a1, r * 0.94f), P(half, a0, r * 0.94f),
                    new Vector2(2.5f / 4f, 0.5f), RingUV(s, 2, a1), RingUV(s, 2, a0), Vector3.right);
            }
            return b;
        }

        // ---- 鉢 ----

        static PixelMeshBuilder BuildPot(NaturePropsSpec s)
        {
            var b = new PixelMeshBuilder(2);
            b.SetUvScale(0, PixelAssetUtil.UvScaleFor(s.potMaterial));
            b.SetUvScale(1, PixelAssetUtil.UvScaleFor(s.soilMaterial));
            int n = s.potSides;
            float rb = s.potBottomRadius, rt = s.potTopRadius, h = s.potHeight, rimH = s.potRimHeight, ro = rt + s.potRimOut;
            float bodyTop = h - rimH, inner = rt - 2f * Dot, soil = h - s.potSoilDepth;
            void Band(float y0, float r0, float y1, float r1, float v0, bool inward = false)
            {
                float len = Vector2.Distance(new Vector2(r0, y0), new Vector2(r1, y1));
                for (int i = 0; i < n; i++)
                {
                    float a0 = 2f * Mathf.PI * i / n, a1 = 2f * Mathf.PI * (i + 1) / n;
                    Vector3 d0 = new(Mathf.Cos(a0), 0f, Mathf.Sin(a0)), d1 = new(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
                    float sg = inward ? -1f : 1f;
                    float u0 = a0 * Mathf.Max(r0, r1), u1 = a1 * Mathf.Max(r0, r1);
                    b.AddQuad(0, d0 * r0 + Vector3.up * y0, d0 * r1 + Vector3.up * y1, d1 * r1 + Vector3.up * y1, d1 * r0 + Vector3.up * y0,
                        new Vector2(u0, v0), new Vector2(u0, v0 + len), new Vector2(u1, v0 + len), new Vector2(u1, v0),
                        d0 * sg, d0 * sg, d1 * sg, d1 * sg, (d0 + d1).normalized * sg);
                }
            }
            Band(0f, rb, bodyTop, rt, 0f);            // 胴
            Band(bodyTop, ro, h, ro, bodyTop);         // 縁の帯
            Band(soil, inner, h, inner, 0f, true);     // 縁の内側
            for (int i = 0; i < n; i++)
            {
                float a0 = 2f * Mathf.PI * i / n, a1 = 2f * Mathf.PI * (i + 1) / n;
                Vector3 d0 = new(Mathf.Cos(a0), 0f, Mathf.Sin(a0)), d1 = new(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
                // 縁の帯の下の面（胴とのあいだ）と、上の面
                b.AddQuad(0, d0 * rt + Vector3.up * bodyTop, d0 * ro + Vector3.up * bodyTop, d1 * ro + Vector3.up * bodyTop, d1 * rt + Vector3.up * bodyTop,
                    new Vector2(d0.x * rt, d0.z * rt), new Vector2(d0.x * ro, d0.z * ro), new Vector2(d1.x * ro, d1.z * ro), new Vector2(d1.x * rt, d1.z * rt), Vector3.down);
                b.AddQuad(0, d0 * inner + Vector3.up * h, d0 * ro + Vector3.up * h, d1 * ro + Vector3.up * h, d1 * inner + Vector3.up * h,
                    new Vector2(d0.x * inner, d0.z * inner), new Vector2(d0.x * ro, d0.z * ro), new Vector2(d1.x * ro, d1.z * ro), new Vector2(d1.x * inner, d1.z * inner), Vector3.up);
                // 土の面
                b.AddTriangle(1, Vector3.up * soil, d0 * inner + Vector3.up * soil, d1 * inner + Vector3.up * soil,
                    Vector2.zero, new Vector2(d0.x * inner, d0.z * inner), new Vector2(d1.x * inner, d1.z * inner), Vector3.up);
            }
            return b;
        }

        // ---- ツタ ----

        /// <summary>
        /// 壁に沿わせたツタの板。原点は壁の面の上で、壁を外から見て右が +X、上が +Y、壁の外が −Z（置くときに回して壁に合わせる）。
        /// 板は壁から offsetDots ドット離し、板どうしで離す距離を変えて重ねる（同じ面に重なってちらつかないように）。
        /// 陰影の法線は壁と同じ向き。
        /// </summary>
        static PixelMeshBuilder BuildIvy(NaturePropsSpec s)
        {
            var b = new PixelMeshBuilder(1);
            float h = s.ivyCard * 0.5f;
            foreach (var p in s.ivy)
            {
                float z = -Mathf.Max(1, p.offsetDots) * Dot;
                float u0 = p.variant / 4f, u1 = (p.variant + 1) / 4f;
                if (p.mirror) (u0, u1) = (u1, u0);
                Vector3 c = new(p.position.x, p.position.y, z);
                b.AddQuad(0, c + new Vector3(-h, -h, 0f), c + new Vector3(-h, h, 0f), c + new Vector3(h, h, 0f), c + new Vector3(h, -h, 0f),
                    new Vector2(u0, 0f), new Vector2(u0, 1f), new Vector2(u1, 1f), new Vector2(u1, 0f), Vector3.back);
            }
            return b;
        }

        // ---- 花壇の枠 ----

        /// <summary>石積みの縁（4つの箱）と、内側の土の面。原点は花壇の中央の地面。X が長さ、Z が奥行き。</summary>
        static PixelMeshBuilder BuildBed(NaturePropsSpec s)
        {
            var b = new PixelMeshBuilder(2);
            b.SetUvScale(0, PixelAssetUtil.UvScaleFor(s.bedRimMaterial));
            b.SetUvScale(1, PixelAssetUtil.UvScaleFor(s.soilMaterial));
            float hx = s.bedSize.x * 0.5f, hz = s.bedSize.z * 0.5f, y = s.bedSize.y, t = s.bedRim;
            var faces = BoxFaces.Sides | BoxFaces.Top;
            b.AddBox(0, new Vector3(-hx, 0f, -hz), new Vector3(hx, y, -hz + t), faces);
            b.AddBox(0, new Vector3(-hx, 0f, hz - t), new Vector3(hx, y, hz), faces);
            b.AddBox(0, new Vector3(-hx, 0f, -hz + t), new Vector3(-hx + t, y, hz - t), BoxFaces.Left | BoxFaces.Right | BoxFaces.Top);
            b.AddBox(0, new Vector3(hx - t, 0f, -hz + t), new Vector3(hx, y, hz - t), BoxFaces.Left | BoxFaces.Right | BoxFaces.Top);
            float soilY = y - Dot;
            b.AddRect(1, new Vector3(-hx + t, soilY, -hz + t), Vector3.right * (2f * hx - 2f * t), Vector3.forward * (2f * hz - 2f * t), new Vector2(-hx + t, -hz + t), Vector3.up);
            return b;
        }
    }
}
