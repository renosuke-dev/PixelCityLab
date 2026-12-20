using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using PixelCity.Behavior;
using PixelCity.LookTest;
using Object = UnityEngine.Object;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-20（指示：Phase 2 陸上競技場 その4a）：スタンドの「試しの区画」（今のスタンドの西のとなり。今のスタンドは変えない）。
    /// - C#（ここ）：段の床・前の横の通路・後ろの横の通路・通り抜け（段の床を欠く）・縦の階段・端・屋根の柱の位置・梁・屋根の板の勾配と面・手すりの管と柱の棒・椅子の並べ方・遠くの形・裏の通路。
    /// - Blender（Pipeline/blender/stand/stand_parts.py。5.2.5 を画面なしで）：4人掛けの椅子 1組・手すりの柱の足・屋根の柱の足・梁と柱のつなぎ・軒の先（1m）。絵 StandAtlas（1m＝64ドット）。
    /// - 段の床と通路はコンクリート（今のスタンドと同じ M_Sea2_Concrete。1m＝32ドット）。裏の通路は、競技場の道と同じ敷石（M_C3_Paving）の帯（地面＋6.4cm）。
    /// 長さは m。位置は走路の中心から（x 東・z 北）、高さ h は走路の面（Y0）から。
    /// </summary>
    public static class Dan2StandTrial
    {
        const float U = 0.25f;
        public const string RootName = "スタンドの試しの区画（その4a。2026-12-20）";
        public const string KitDirM = PixelAssetUtil.ModelFolder + "/Seaside2/Stand", KitDirT = PixelAssetUtil.TextureFolder + "/Seaside2/Stand", Atlas = "StandAtlas.png", KitMat = "M_Sea2_StandKit";
        public static readonly string[] Parts = { "StandBench4", "StandRailFoot", "StandPostBase", "StandBeamJoint", "StandEave" };

        // ================= 数字 =================
        /// <summary>★段の前の線（1段目の前の面）：今のスタンドの前の面（走路の外の縁 −41.88 から 3.0m）と同じ。前の横の通路は、その前（北）に 1.5m（走路の外の縁から 1.5m 空く。物を置かない帯 1.0m は空く）。</summary>
        public const double Front = -44.88;
        public const double Tread = 0.85, TierRise = 0.32, StepRise = 0.16, Going = 0.425, FrontAisleW = 1.5, BackAisleW = 1.2;
        public const int Tiers = 4, Steps = 8;
        /// <summary>★地面の階（前の通路・通り抜けの床）：競技場の道の帯と同じ、地面＋6.4cm（裏の通路から、段差なしで入る）。段の床は、ここから 0.32 ごと。</summary>
        public static double HS => Dan2WaitArea.PathLift / U;
        public static double Level(int k) => HS + TierRise * k;
        public static double TierFront(int k) => Front - Tread * (k - 1);
        public static double TierBack(int k) => Front - Tread * k;
        public static double Back => TierBack(Tiers) - BackAisleW;
        public static double AisleNorth => Front + FrontAisleW;
        /// <summary>★東の端：今のスタンドの屋根の西の端（x −8.40）から 0.30m 西（となりに並べて、くっつけない）。</summary>
        public const double XE = -8.70, EndW = 0.30, Pitch = 2.0, BenchW = 1.96, StairW = 1.67, PassW = 1.5;
        public const int BenchesA = 4, BenchesB = 3;
        public static double X0 => XE - (EndW + BenchesA * Pitch + StairW + PassW + StairW + BenchesB * Pitch + EndW);
        public static double A0 => X0 + EndW;
        public static double S1a => A0 + BenchesA * Pitch;
        public static double P0 => S1a + StairW;
        public static double P1 => P0 + PassW;
        public static double S2b => P1 + StairW;
        public static double B0 => S2b;
        public static double PC => (P0 + P1) / 2;
        // 屋根
        public const double RoofUnderBack = 4.05, RoofUnderFront = 4.30, DeckT = 0.06, PostS = 0.20, BeamW = 0.12, BeamD0 = 0.40, BeamDFront = 0.18, BeamDBack = 0.22, EdgeBeamD = 0.20;
        public static double RoofBack => Back - 0.60;
        public static double RoofFront => Front + 0.40;
        public static double RoofX0 => X0 - 0.20;
        public static double RoofX1 => XE + 0.20;
        /// <summary>★屋根の柱の芯：段の後ろの面から 0.32m 後ろ（足の板 0.40 角が段に触れない。梁と柱のつなぎの三角の板の下が、後ろの通路の上 2.1m 以上）。</summary>
        public static double PostZ => Back - 0.32;
        public static double RoofUnder(double z) => RoofUnderBack + (RoofUnderFront - RoofUnderBack) * (z - RoofBack) / (RoofFront - RoofBack);
        /// <summary>★屋根の柱（後ろ、地面に立てる。通り抜けの前を空ける）：西の端・通り抜けの両わき（±1.95）・東の端と、その間。</summary>
        public static double[] PostXs { get { double w = X0 + 0.35, e = XE - 0.35, pl = PC - 1.95, pr = PC + 1.95; return new[] { w, (w + pl) / 2, pl, pr, (pr + e) / 2, e }; } }
        // 手すり
        public const double RailH = 1.05, RailIn = 0.08, RailR = 0.030, MidR = 0.016, MidDrop = 0.50, RailPostR = 0.022, MaxPostGap = 1.6, FootR = 0.075, FootTop = 0.104;
        // 裏の通路（競技場の道・南の西への延長）
        public const double BackPathZ = -52.32, BackPathHalf = 1.5, BackPathJoinX = 14.5, SouthCornerX = 16.0;

        // ================= 段の形（列ごとの断面） =================
        public enum Kind { None, Tier, Stair, Pass }
        public static Kind KindAt(double x)
        {
            if (x < X0 - 1e-9 || x > XE + 1e-9) return Kind.None;
            if (x > P0 + 1e-9 && x < P1 - 1e-9) return Kind.Pass;
            if ((x >= S1a - 1e-9 && x <= P0 + 1e-9) || (x >= P1 - 1e-9 && x <= S2b + 1e-9)) return Kind.Stair;
            return Kind.Tier;
        }
        /// <summary>断面：前から後ろへ (z の前, z の後ろ, 床の高さ)。</summary>
        public static List<(double z0, double z1, double h)> Profile(Kind k)
        {
            var o = new List<(double, double, double)>();
            if (k == Kind.Tier) for (int t = 1; t <= Tiers; t++) o.Add((TierFront(t), TierBack(t), Level(t)));
            else if (k == Kind.Stair) for (int i = 1; i <= Steps; i++) o.Add((Front - Going * (i - 1), Front - Going * i, HS + StepRise * i));
            else if (k == Kind.Pass) { o.Add((Front, Back, HS)); return o; }
            else return o;
            o.Add((TierBack(Tiers), Back, Level(Tiers)));
            return o;
        }
        static double LevelIn(Kind k, double z)
        {
            if (k == Kind.None) return 0; foreach (var (z0, z1, h) in Profile(k)) if (z <= z0 + 1e-9 && z >= z1 - 1e-9) return h; return 0;
        }
        /// <summary>歩く面（床）の高さ（m）。区画の外は地面（0）。</summary>
        public static double Floor(double x, double z)
        {
            if (x < X0 - 1e-9 || x > XE + 1e-9) return 0;
            if (z > Front && z <= AisleNorth + 1e-9) return HS;
            if (z > Front || z < Back - 1e-9) return 0;
            return LevelIn(KindAt(x), z);
        }

        // ================= 形を集める（法線の向きで表を決める） =================
        sealed class SB : Dan2Sweep.ISink
        {
            public readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>(); public readonly List<Vector2> uv = new List<Vector2>();
            public readonly List<Material> mats = new List<Material>(); readonly List<List<int>> tris = new List<List<int>>();
            public int Key(Material m) { int i = mats.IndexOf(m); if (i < 0) { mats.Add(m); tris.Add(new List<int>()); i = mats.Count - 1; } return i; }
            public void Tri(int key, Vector3 a, Vector3 b, Vector3 c, Vector3 nn, Vector2 ua, Vector2 ub, Vector2 uc)
            {
                var cr = Vector3.Cross(b - a, c - a); if (cr.sqrMagnitude < 1e-14f) return;
                int i0 = v.Count; v.Add(a); v.Add(b); v.Add(c); n.Add(nn); n.Add(nn); n.Add(nn); uv.Add(ua); uv.Add(ub); uv.Add(uc);
                if (Vector3.Dot(cr, nn) >= 0) tris[key].AddRange(new[] { i0, i0 + 1, i0 + 2 }); else tris[key].AddRange(new[] { i0, i0 + 2, i0 + 1 });
            }
            public void Quad(int key, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 nn, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud) { Tri(key, a, b, c, nn, ua, ub, uc); Tri(key, a, c, d, nn, ua, uc, ud); }
            public void Proto(int key, Mesh m, Matrix4x4 mx)
            {
                var vs = m.vertices; var ns = m.normals; var us = m.uv; var it = mx.inverse.transpose;
                for (int s = 0; s < m.subMeshCount; s++) { var t = m.GetTriangles(s); for (int i = 0; i < t.Length; i += 3) Tri(key, mx.MultiplyPoint3x4(vs[t[i]]), mx.MultiplyPoint3x4(vs[t[i + 1]]), mx.MultiplyPoint3x4(vs[t[i + 2]]), it.MultiplyVector(ns[t[i]]).normalized, us[t[i]], us[t[i + 1]], us[t[i + 2]]); }
            }
            public int Tris => tris.Sum(t => t.Count) / 3;
            public List<(Vector3 a, Vector3 b, Vector3 c)> AllTris() { var o = new List<(Vector3, Vector3, Vector3)>(); foreach (var t in tris) for (int i = 0; i < t.Count; i += 3) o.Add((v[t[i]], v[t[i + 1]], v[t[i + 2]])); return o; }
            public Material[] UsedMats => Enumerable.Range(0, mats.Count).Where(i => tris[i].Count > 0).Select(i => mats[i]).ToArray();
            public Mesh Save(string path)
            {
                var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path); bool isNew = mesh == null; if (isNew) mesh = new Mesh(); else mesh.Clear();
                mesh.name = Path.GetFileNameWithoutExtension(path); mesh.indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
                mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, uv);
                var used = Enumerable.Range(0, mats.Count).Where(i => tris[i].Count > 0).ToList(); mesh.subMeshCount = used.Count;
                for (int k = 0; k < used.Count; k++) mesh.SetTriangles(tris[used[k]], k);
                mesh.RecalculateBounds(); if (isNew) AssetDatabase.CreateAsset(mesh, path); else EditorUtility.SetDirty(mesh); return mesh;
            }
        }
        static Vector3 W(double x, double h, double z) => Dan2NorthLink.W(x, h, z);
        static Matrix4x4 At(double x, double h, double z, float yaw = 0f, Vector3? scale = null) => Matrix4x4.TRS(W(x, h, z), Quaternion.Euler(0, yaw, 0), scale ?? Vector3.one);

        // ---- 絵：StandAtlas の 1色の区画（stand_parts.py の cell と同じ式）と、椅子の面の区画 ----
        public const int SEAT = 0, STEEL = 1, MAROON = 2, IVORY = 3, BOLT = 4;
        static Vector2 Cell(int f, int s) => new Vector2((4 + 14 * s + 5) / 256f, (4 + 14 * f + 5) / 256f);
        static int ShadeBy(int b, Vector3 nn) => Mathf.Clamp(b + (nn.y > 0.45f ? 1 : nn.y < -0.45f ? -1 : 0), 0, 3);
        static Dan2Sweep.Chart CellChart(int f, int s) => new Dan2Sweep.Chart(4 + 14 * s + 2, 4 + 14 * f + 2, 7, 7, 256, 256);
        static Func<int, Vector3, Dan2Sweep.EdgeStyle> FlatStyle(int key, int f, int b) => (e, nn) => new Dan2Sweep.EdgeStyle { key = key, chart = CellChart(f, ShadeBy(b, nn)), dotsPerM = 0.5 };
        // 椅子の面（座面の上・背の前）：1組 2.0m＝128ドット
        static readonly (int x, int y, int w, int h) SeatTopZ = (70, 8, 128, 26), SeatBackZ = (70, 40, 128, 22);

        // ---- 材質 ----
        static Material kit, concrete, paving; static readonly Dictionary<string, Mesh> protos = new Dictionary<string, Mesh>();
        public static Mesh Proto(string s) => protos.TryGetValue(s, out var m) ? m : null;
        public static string ImportKit()
        {
            var log = new List<string>(); protos.Clear();
            string tp = $"{KitDirT}/{Atlas}"; if (!File.Exists(tp)) return "絵がない " + tp;
            AssetDatabase.ImportAsset(tp, ImportAssetOptions.ForceUpdate);
            var ti = (TextureImporter)AssetImporter.GetAtPath(tp);
            ti.textureType = TextureImporterType.Default; ti.sRGBTexture = true; ti.filterMode = FilterMode.Point; ti.mipmapEnabled = true; ti.mipMapBias = -0.5f;
            ti.textureCompression = TextureImporterCompression.Uncompressed; ti.wrapMode = TextureWrapMode.Clamp; ti.npotScale = TextureImporterNPOTScale.None; ti.alphaSource = TextureImporterAlphaSource.None; ti.SaveAndReimport();
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(tp); PixelDensitySettings.Set(tex, 256); AssetDatabase.SaveAssetIfDirty(PixelDensitySettings.Load());
            string mp = $"{PixelAssetUtil.MaterialFolder}/{KitMat}.mat"; kit = AssetDatabase.LoadAssetAtPath<Material>(mp);
            if (kit == null) { kit = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = KitMat }; AssetDatabase.CreateAsset(kit, mp); }
            kit.SetTexture("_BaseMap", tex); kit.SetTexture("_MainTex", tex); kit.SetColor("_BaseColor", Color.white); kit.SetColor("_Color", Color.white);
            kit.SetFloat("_Metallic", 0f); kit.SetFloat("_Smoothness", 0.2f); kit.SetFloat("_Surface", 0f); kit.SetFloat("_AlphaClip", 0f);
            kit.SetFloat("_Cull", (float)CullMode.Back); kit.SetFloat("_ReceiveShadows", 1f); kit.SetFloat("_CastShadows", 1f);
            BaseShaderGUI.SetMaterialKeywords(kit, UnityEditor.Rendering.Universal.ShaderGUI.LitGUI.SetMaterialKeywords); EditorUtility.SetDirty(kit);
            foreach (var stem in Parts)
            {
                string op = $"{KitDirM}/{stem}.obj"; if (!File.Exists(op)) { log.Add($"{stem}：なし"); continue; }
                AssetDatabase.ImportAsset(op, ImportAssetOptions.ForceUpdate);
                var mi = (ModelImporter)AssetImporter.GetAtPath(op);
                mi.globalScale = U; mi.useFileScale = true; mi.importNormals = ModelImporterNormals.Import;
                mi.importAnimation = false; mi.importCameras = false; mi.importLights = false; mi.importBlendShapes = false;
                mi.isReadable = true; mi.optimizeMeshPolygons = false; mi.optimizeMeshVertices = false; mi.meshCompression = ModelImporterMeshCompression.Off;
                mi.materialImportMode = ModelImporterMaterialImportMode.None; mi.SaveAndReimport();
                var mesh = AssetDatabase.LoadAllAssetsAtPath(op).OfType<Mesh>().FirstOrDefault(); if (mesh == null) { log.Add($"{stem}：形が読めない"); continue; }
                protos[stem] = mesh; log.Add($"{stem} {mesh.triangles.Length / 3}");
            }
            concrete = AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/M_Sea2_Concrete.mat");
            paving = AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/M_C3_Paving.mat");
            AssetDatabase.SaveAssets();
            return "原型：" + string.Join("・", log) + (concrete == null ? "・コンクリートの材質がない" : "") + (paving == null ? "・敷石の材質がない" : "");
        }

        // ================= 段の本体（コンクリート） =================
        static Vector2 UvC(double a, double b) => new Vector2((float)(a / 2.0), (float)(b / 2.0)); // 64ドット＝2m（1m＝32ドット）
        static void QuadTop(SB sb, int key, double x0, double x1, double z0, double z1, double h)
        { sb.Quad(key, W(x0, h, z0), W(x1, h, z0), W(x1, h, z1), W(x0, h, z1), Vector3.up, UvC(x0, z0), UvC(x1, z0), UvC(x1, z1), UvC(x0, z1)); }
        static void QuadZ(SB sb, int key, double x0, double x1, double z, double h0, double h1, float nz)
        { if (h1 - h0 < 1e-6) return; sb.Quad(key, W(x0, h0, z), W(x1, h0, z), W(x1, h1, z), W(x0, h1, z), new Vector3(0, 0, nz), UvC(x0, h0), UvC(x1, h0), UvC(x1, h1), UvC(x0, h1)); }
        static void QuadX(SB sb, int key, double x, double z0, double z1, double h0, double h1, float nx)
        { if (h1 - h0 < 1e-6 || Math.Abs(z1 - z0) < 1e-6) return; sb.Quad(key, W(x, h0, z0), W(x, h0, z1), W(x, h1, z1), W(x, h1, z0), new Vector3(nx, 0, 0), UvC(z0, h0), UvC(z1, h0), UvC(z1, h1), UvC(z0, h1)); }

        /// <summary>列 1つ（x0〜x1、種類 k）：踏む面・前の面（けあげ）・後ろの面・両端の面（となりより高い所だけ）。</summary>
        static void Column(SB sb, int key, double x0, double x1, Kind k, Kind left, Kind right)
        {
            var pr = Profile(k); double prev = HS;
            foreach (var (z0, z1, h) in pr) { QuadTop(sb, key, x0, x1, z1, z0, h); QuadZ(sb, key, x0, x1, z0, prev, h, 1f); prev = h; }
            QuadZ(sb, key, x0, x1, Back, 0, prev, -1f);
            foreach (var (x, nb, sgn) in new[] { (x0, left, -1f), (x1, right, 1f) })
            {
                var zs = pr.SelectMany(p => new[] { p.z0, p.z1 }).Concat(Profile(nb).SelectMany(p => new[] { p.z0, p.z1 })).Where(z => z <= Front + 1e-9 && z >= Back - 1e-9).Distinct().OrderByDescending(z => z).ToList();
                for (int i = 0; i + 1 < zs.Count; i++)
                {
                    double za = zs[i], zb = zs[i + 1]; if (za - zb < 1e-6) continue; double zm = (za + zb) / 2;
                    double mine = LevelIn(k, zm), other = nb == Kind.None ? 0 : nb == Kind.Pass ? HS : LevelIn(nb, zm);
                    if (mine > other + 1e-6) QuadX(sb, key, x, zb, za, other, mine, sgn);
                }
            }
        }

        // ================= 椅子 =================
        public static readonly Vector2[] Prof = { new Vector2(0.23f, 0.37f), new Vector2(-0.17f, 0.37f), new Vector2(-0.23f, 0.77f), new Vector2(-0.17f, 0.77f), new Vector2(-0.12f, 0.43f), new Vector2(0.23f, 0.43f) };
        /// <summary>椅子 1組の原点（接地面のまん中）：背の上の端が、次の段の前の面から 2cm 前。前の縁から段の前の縁まで 0.37m（足もと）。</summary>
        public static double BenchZ(int tier) => TierBack(tier) + 0.25;
        public static List<(double x, int tier, char sec)> Benches()
        {
            var o = new List<(double, int, char)>();
            for (int t = 1; t <= Tiers; t++) { for (int i = 0; i < BenchesA; i++) o.Add((A0 + 1.0 + Pitch * i, t, 'A')); for (int i = 0; i < BenchesB; i++) o.Add((B0 + 1.0 + Pitch * i, t, 'B')); }
            return o;
        }
        /// <summary>遠くの形：1列を、L字の断面で 1本につなぐ（座面と背。脚なし）。2.0m ごとに面を分けて、絵の 1組の区画（各人の境・組の間の暗い 2ドット）を貼る。</summary>
        static void FarRow(SB sb, int key, double xa, double xb, int tier)
        {
            double z0 = BenchZ(tier), h0 = Level(tier); int m = Prof.Length; float area = 0; for (int i = 0; i < m; i++) area += Prof[i].x * Prof[(i + 1) % m].y - Prof[(i + 1) % m].x * Prof[i].y;
            Vector3 P(double x, Vector2 p) => W(x, h0 + p.y, z0 + p.x);
            var cuts = new List<double>(); for (double x = xa; x < xb - 1e-6; x += Pitch) cuts.Add(x); cuts.Add(xb);
            for (int j = 0; j < m; j++)
            {
                var a = Prof[j]; var b = Prof[(j + 1) % m]; float dy = b.x - a.x, dz = b.y - a.y; var nn = area > 0 ? new Vector3(0, -dy, dz) : new Vector3(0, dy, -dz); nn = new Vector3(0, nn.y, nn.z).normalized;
                // 断面の y-z（y＝北）での外向き：(0, dz, −dy)（左回り）。Unity の向き（x 東・y 上・z 北）へ：法線 (0, 上, 北)
                var nU = area > 0 ? new Vector3(0, -dy, dz) : new Vector3(0, dy, -dz); nU = new Vector3(0, nU.y, nU.z).normalized;
                for (int c = 0; c + 1 < cuts.Count; c++)
                {
                    double x0 = cuts[c], x1 = cuts[c + 1]; float u0 = 0, u1 = (float)((x1 - x0) * 64.0);
                    Vector2 ua, ub, uc, ud;
                    if (j == 4 || j == 3)
                    {
                        var z = j == 4 ? SeatTopZ : SeatBackZ; float v0 = j == 4 ? 0 : 0, vh = z.h;
                        float va = j == 4 ? vh * (1 - (0.23f - a.x) / 0.40f) : 0, vb = j == 4 ? vh * (1 - (0.23f - b.x) / 0.40f) : vh; // 座面：前の縁が上の行。背：下の端（4番）が 0
                        if (j == 3) { va = vh; vb = 0; }
                        ua = new Vector2((z.x + u0) / 256f, (z.y + va) / 256f); ub = new Vector2((z.x + u1) / 256f, (z.y + va) / 256f); uc = new Vector2((z.x + u1) / 256f, (z.y + vb) / 256f); ud = new Vector2((z.x + u0) / 256f, (z.y + vb) / 256f);
                    }
                    else { var cc = Cell(SEAT, 1); ua = ub = uc = ud = cc; }
                    sb.Quad(key, P(x0, a), P(x1, a), P(x1, b), P(x0, b), nU, ua, ub, uc, ud);
                }
            }
            foreach (var (x, sx) in new[] { (xa, -1f), (xb, 1f) })   // ふた：へこんだ角（4番）から扇
                for (int k2 = 0; k2 < m - 2; k2++) { var cc = Cell(SEAT, 1); sb.Tri(key, P(x, Prof[4]), P(x, Prof[(5 + k2) % m]), P(x, Prof[(6 + k2) % m]), new Vector3(sx, 0, 0), cc, cc, cc); }
        }

        // ================= 手すり =================
        public sealed class RailLine { public string name; public List<Vector2> plan; public Func<double, double, double> top; public List<Vector2> posts = new List<Vector2>(); }
        /// <summary>階段の縁の手すりの高さ（段の鼻を結ぶ線＋1.05）。</summary>
        static double StairPitch(double z) => Math.Min(Level(Tiers), HS + StepRise + StepRise * (Front - z) / Going);
        /// <summary>端の手すりの高さ（段の鼻を結ぶ線＋1.05）。</summary>
        static double TierPitch(double z) => Math.Min(Level(Tiers), Level(1) + TierRise * (Front - z) / Tread);
        /// <summary>手すり 2本（西の半分・東の半分）：通り抜けのわきの階段の縁 → 後ろの縁 → 端 → 1段目の前。同じ側は、折り返しでも切らずに 1本。</summary>
        public static List<RailLine> Rails()
        {
            var o = new List<RailLine>();
            foreach (var side in new[] { -1, 1 })
            {
                double xs = side < 0 ? P0 - RailIn : P1 + RailIn, xe = side < 0 ? X0 + RailIn : XE - RailIn, zb = Back + RailIn, zBot = Front - 0.39, zEnd = Front - 0.42;
                var plan = new List<Vector2> { new Vector2((float)xs, (float)zBot), new Vector2((float)xs, (float)zb), new Vector2((float)xe, (float)zb), new Vector2((float)xe, (float)zEnd) };
                Func<double, double, double> top = (x, z) => Math.Abs(x - xs) < 0.02 ? StairPitch(z) + RailH : Math.Abs(x - xe) < 0.02 ? TierPitch(z) + RailH : Level(Tiers) + RailH;
                var rl = new RailLine { name = side < 0 ? "手すり（西の半分：通り抜けの西の階段の縁・後ろの縁・西の端）" : "手すり（東の半分：通り抜けの東の階段の縁・後ろの縁・東の端）", plan = plan, top = top };
                // 柱：角と、間を 1.6m 以下で等分。段の鼻（けあげの線）から 6cm 以内に来たら、後ろへずらす
                for (int i = 0; i + 1 < plan.Count; i++)
                {
                    var a = plan[i]; var b = plan[i + 1]; double L = (b - a).magnitude; int nseg = Math.Max(1, (int)Math.Ceiling(L / MaxPostGap));
                    for (int q = (i == 0 ? 0 : 1); q <= nseg; q++)
                    {
                        var p = Vector2.Lerp(a, b, q / (float)nseg); double z = p.y;
                        foreach (var zr in RiserLines()) if (Math.Abs(z - zr) < 0.06 && Math.Abs(b.x - a.x) < 1e-4) { z = zr - 0.07; break; }
                        rl.posts.Add(new Vector2(p.x, (float)z));
                    }
                }
                o.Add(rl);
            }
            return o;
        }
        static IEnumerable<double> RiserLines() { for (int i = 0; i <= Steps; i++) yield return Front - Going * i; yield return Back; }
        /// <summary>手すりの管の芯の線（m。x・h・z）：角は 0.15 で丸め、両端に、水平 0.30・下へ 0.17 の返し。</summary>
        public static List<Vector3> RailPath(RailLine rl)
        {
            var dense = new List<Vector3>();
            for (int i = 0; i + 1 < rl.plan.Count; i++)
            {
                var a = rl.plan[i]; var b = rl.plan[i + 1]; int k = Math.Max(1, (int)Math.Ceiling((b - a).magnitude / 0.25));
                for (int q = (i == 0 ? 0 : 1); q <= k; q++) { var p = Vector2.Lerp(a, b, q / (float)k); dense.Add(new Vector3(p.x, (float)rl.top(p.x, p.y), p.y)); }
            }
            // 返し
            Vector3 Ret(Vector3 end, Vector3 prev) { var d = end - prev; d.y = 0; d.Normalize(); return d; }
            var d0 = Ret(dense[0], dense[1]); var d1 = Ret(dense[dense.Count - 1], dense[dense.Count - 2]);
            var s0 = new List<Vector3> { dense[0] + d0 * 0.30f + Vector3.down * 0.17f, dense[0] + d0 * 0.30f };
            var e0 = new List<Vector3> { dense[dense.Count - 1] + d1 * 0.30f, dense[dense.Count - 1] + d1 * 0.30f + Vector3.down * 0.17f };
            var all = s0.Concat(dense).Concat(e0).ToList();
            return Dan2Sweep.RoundCorners(all, 0.09f, 3);
        }
        /// <summary>手すりの管の芯のうち、両端の柱の間（返しを除く。中の横の棒に使う）。</summary>
        public static List<Vector3> RailCore(RailLine rl)
        {
            var dense = new List<Vector3>();
            for (int i = 0; i + 1 < rl.plan.Count; i++)
            {
                var a = rl.plan[i]; var b = rl.plan[i + 1]; int k = Math.Max(1, (int)Math.Ceiling((b - a).magnitude / 0.25));
                for (int q = (i == 0 ? 0 : 1); q <= k; q++) { var p = Vector2.Lerp(a, b, q / (float)k); dense.Add(new Vector3(p.x, (float)rl.top(p.x, p.y), p.y)); }
            }
            return Dan2Sweep.RoundCorners(dense, 0.09f, 3);
        }

        // ================= 置く =================
        public sealed class Info { public int bodyTris, seatNearTris, seatFarTris, railTris, roofTris, pathTris, benches; public List<string> notes = new List<string>(); public float lodSwitch, lodSize; }
        public static Info Last = new Info();
        static MeshRenderer Obj(Transform parent, string name, Mesh mesh, Material[] mats, bool shadows = true)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false); go.AddComponent<MeshFilter>().sharedMesh = mesh; var r = go.AddComponent<MeshRenderer>(); r.sharedMaterials = mats;
            r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off; return r;
        }
        static MeshRenderer Save(Transform parent, string name, SB sb, string file, bool shadows = true) => Obj(parent, name, sb.Save($"{SeasideBuilder.Folder}/{file}"), sb.UsedMats, shadows);

        /// <summary>★遠くの形へ切り替える大きさ：椅子の脚（5cm）が、縦 720画素・縦の画角 30°の画面で 1画素になる距離（約 67m）。LODGroup の画面の高さの割合で渡す。</summary>
        public const double LodLegM = 0.05, LodScreenH = 720, LodFov = 30;
        public static double LodDistance => LodLegM * LodScreenH / (2 * Math.Tan(LodFov * Math.PI / 360)); // 脚 1画素の距離（m）

        public static string Build(Transform parent)
        {
            var info = new Info(); Last = info; var log = new List<string>();
            if (kit == null || concrete == null || paving == null || Parts.Any(p => Proto(p) == null)) return "スタンドの試しの区画：原型か材質が足りない（ImportKit を先に）";
            var old = parent.Cast<Transform>().Where(t => t.name == RootName).ToList(); foreach (var t in old) Object.DestroyImmediate(t.gameObject);
            var root = new GameObject(RootName).transform; root.SetParent(parent, false);
            // ---- 区画 A（西の端・ふつうの区画）・区画 B（通り抜け・階段・東の端） ----
            var secs = new[] { ('A', X0, P0), ('B', P0, XE) };
            int kc = 0, kk = 0;
            foreach (var (sec, sx0, sx1) in secs)
            {
                var sroot = new GameObject(sec == 'A' ? "区画 A（ふつうの区画。西の端・椅子 4組×4列・西の階段）" : "区画 B（入口のある区画。通り抜け・東の階段・椅子 3組×4列・東の端）").transform; sroot.SetParent(root, false);
                // 本体
                var body = new SB(); kc = body.Key(concrete);
                if (sec == 'A') { Column(body, kc, X0, S1a, Kind.Tier, Kind.None, Kind.Stair); Column(body, kc, S1a, P0, Kind.Stair, Kind.Tier, Kind.Pass); }
                else
                {
                    Column(body, kc, P1, S2b, Kind.Stair, Kind.Pass, Kind.Tier); Column(body, kc, S2b, XE, Kind.Tier, Kind.Stair, Kind.None);
                    // 通り抜けの床（地面の階）。前の通路と同じ高さ
                    QuadTop(body, kc, P0, P1, Back, Front, HS); QuadZ(body, kc, P0, P1, Back, 0, HS, -1f);
                }
                // 前の横の通路（区画の幅だけ）
                QuadTop(body, kc, sx0, sx1, Front, AisleNorth, HS); QuadZ(body, kc, sx0, sx1, AisleNorth, 0, HS, 1f);
                if (sec == 'A') QuadX(body, kc, X0, Front, AisleNorth, 0, HS, -1f); else QuadX(body, kc, XE, Front, AisleNorth, 0, HS, 1f);
                Save(sroot, $"段と通路（コンクリート。区画 {sec}）", body, $"Dan2_StandTrial_Body{sec}_Mesh.asset"); info.bodyTris += body.Tris;
                // 椅子（近くの形 1組ずつ・遠くの形 1列ずつ）
                var near = new SB(); kk = near.Key(kit); var far = new SB(); int kf = far.Key(kit); var bench = Proto("StandBench4");
                var mine = Benches().Where(b => b.sec == sec).ToList();
                foreach (var b in mine) near.Proto(kk, bench, At(b.x, Level(b.tier), BenchZ(b.tier)));
                for (int t = 1; t <= Tiers; t++) { var row = mine.Where(b => b.tier == t).Select(b => b.x).ToList(); if (row.Count > 0) FarRow(far, kf, row.Min() - BenchW / 2, row.Max() + BenchW / 2, t); }
                var seats = new GameObject($"椅子（区画 {sec}。近く＝1組ずつ・遠く＝1列）").transform; seats.SetParent(sroot, false);
                var rn = Save(seats, "椅子（近くの形）", near, $"Dan2_StandTrial_Seats{sec}Near_Mesh.asset"); var rf = Save(seats, "椅子（遠くの形）", far, $"Dan2_StandTrial_Seats{sec}Far_Mesh.asset");
                var lg = seats.gameObject.AddComponent<LODGroup>(); lg.fadeMode = LODFadeMode.None;
                lg.SetLODs(new[] { new LOD(0.5f, new Renderer[] { rn }), new LOD(0.0f, new Renderer[] { rf }) }); lg.RecalculateBounds();
                // 切り替え：脚 1画素の距離 d で、LODGroup の大きさ size が占める画面の高さの割合（縦の画角 30°）
                float size = lg.size; double rel = size / U / (2 * LodDistance * Math.Tan(LodFov * Math.PI / 360)); // size はマス（1マス＝4m）→ m に直す
                lg.SetLODs(new[] { new LOD((float)rel, new Renderer[] { rn }), new LOD(0.0001f, new Renderer[] { rf }) });
                info.lodSwitch = (float)rel; info.lodSize = size / U;
                info.seatNearTris += near.Tris; info.seatFarTris += far.Tris; info.benches += mine.Count;
                // 手すり（この区画の半分）
                var rs = new SB(); int kr = rs.Key(kit); var rl = Rails()[sec == 'A' ? 0 : 1]; var foot = Proto("StandRailFoot");
                var path = RailPath(rl);
                Dan2Sweep.Sweep(rs, Dan2Sweep.Circle((float)RailR, 10), true, path, FlatStyle(kr, STEEL, 2), p => W(p.x, p.y, p.z), true, true, new Dan2Sweep.EdgeStyle { key = kr, chart = CellChart(STEEL, 2), dotsPerM = 0.5 });
                var mid = RailCore(rl).Select(p => new Vector3(p.x, p.y - (float)MidDrop, p.z)).ToList();
                Dan2Sweep.Sweep(rs, Dan2Sweep.Circle((float)MidR, 8), true, mid, FlatStyle(kr, STEEL, 2), p => W(p.x, p.y, p.z), true, true, new Dan2Sweep.EdgeStyle { key = kr, chart = CellChart(STEEL, 2), dotsPerM = 0.5 });
                foreach (var p in rl.posts)
                {
                    double f = Floor(p.x, p.y), t = rl.top(p.x, p.y);
                    rs.Proto(kr, foot, At(p.x, f, p.y));
                    Dan2Sweep.Sweep(rs, Dan2Sweep.Circle((float)RailPostR, 8), true, new List<Vector3> { new Vector3(p.x, (float)(f + FootTop - 0.01), p.y), new Vector3(p.x, (float)t, p.y) }, FlatStyle(kr, STEEL, 2), q => W(q.x, q.y, q.z), false, false);
                }
                Save(sroot, $"手すり（区画 {sec}）", rs, $"Dan2_StandTrial_Rail{sec}_Mesh.asset"); info.railTris += rs.Tris;
            }
            // ---- 屋根（柱・梁・屋根の板・軒の先。1つの物） ----
            var rf2 = new SB(); int kR = rf2.Key(kit);
            Vector3 N(float x, float y, float z) => new Vector3(x, y, z);
            void Box(double x0, double x1, double h0, double h1, double z0, double z1, int f, int b, bool bottom = true)
            {
                var c = new[] { W(x0, h0, z0), W(x1, h0, z0), W(x1, h1, z0), W(x0, h1, z0), W(x0, h0, z1), W(x1, h0, z1), W(x1, h1, z1), W(x0, h1, z1) };
                void F(int a, int bb, int cc, int d, Vector3 nn) { var uv = Cell(f, ShadeBy(b, nn)); rf2.Quad(kR, c[a], c[bb], c[cc], c[d], nn, uv, uv, uv, uv); }
                F(0, 1, 2, 3, N(0, 0, -1)); F(5, 4, 7, 6, N(0, 0, 1)); F(4, 0, 3, 7, N(-1, 0, 0)); F(1, 5, 6, 2, N(1, 0, 0)); F(3, 2, 6, 7, N(0, 1, 0)); if (bottom) F(4, 5, 1, 0, N(0, -1, 0));
            }
            // 梁（柱の芯の上を、後ろの軒から前の軒まで。上の端は屋根の板の下の面、深さは柱の所 0.40 → 前 0.18・後ろ 0.22）
            void Beam(double x)
            {
                double xa = x - BeamW / 2, xb = x + BeamW / 2; var zs = new[] { RoofBack + 0.05, PostZ - PostS / 2, PostZ + PostS / 2, RoofFront - 0.05 };
                double D(double z) => z <= PostZ - PostS / 2 ? BeamDBack + (BeamD0 - BeamDBack) * (z - zs[0]) / (zs[1] - zs[0]) : z <= PostZ + PostS / 2 ? BeamD0 : BeamD0 + (BeamDFront - BeamD0) * (z - zs[2]) / (zs[3] - zs[2]);
                for (int i = 0; i + 1 < zs.Length; i++)
                {
                    double za = zs[i], zb = zs[i + 1]; double ta = RoofUnder(za), tb = RoofUnder(zb), ba = ta - D(za), bb = tb - D(zb);
                    var s0 = Cell(STEEL, 2); var s1 = Cell(STEEL, 1);
                    rf2.Quad(kR, W(xa, ba, za), W(xa, bb, zb), W(xa, tb, zb), W(xa, ta, za), Vector3.left, s0, s0, s0, s0);
                    rf2.Quad(kR, W(xb, ba, za), W(xb, ta, za), W(xb, tb, zb), W(xb, bb, zb), Vector3.right, s0, s0, s0, s0);
                    var dn = Vector3.Cross(W(xb, bb, zb) - W(xa, ba, za), W(xa, bb, zb) - W(xa, ba, za)).normalized; if (dn.y > 0) dn = -dn;
                    if (i != 1) rf2.Quad(kR, W(xa, ba, za), W(xb, ba, za), W(xb, bb, zb), W(xa, bb, zb), dn, s1, s1, s1, s1);
                }
                var e0 = Cell(STEEL, 2);
                rf2.Quad(kR, W(xa, RoofUnder(zs[0]) - D(zs[0]), zs[0]), W(xb, RoofUnder(zs[0]) - D(zs[0]), zs[0]), W(xb, RoofUnder(zs[0]), zs[0]), W(xa, RoofUnder(zs[0]), zs[0]), Vector3.back, e0, e0, e0, e0);
                rf2.Quad(kR, W(xa, RoofUnder(zs[3]) - D(zs[3]), zs[3]), W(xa, RoofUnder(zs[3]), zs[3]), W(xb, RoofUnder(zs[3]), zs[3]), W(xb, RoofUnder(zs[3]) - D(zs[3]), zs[3]), Vector3.forward, e0, e0, e0, e0);
            }
            var postBase = Proto("StandPostBase"); var joint = Proto("StandBeamJoint");
            foreach (var x in PostXs)
            {
                double topAt = RoofUnder(PostZ) - BeamD0; // 柱の上の端＝梁の下の端
                Box(x - PostS / 2, x + PostS / 2, 0.025, topAt, PostZ - PostS / 2, PostZ + PostS / 2, STEEL, 2, false);
                rf2.Proto(kR, postBase, At(x, 0, PostZ));
                Beam(x);
                rf2.Proto(kR, joint, At(x, RoofUnder(PostZ + PostS / 2), PostZ + PostS / 2));
            }
            // 柱の上をつなぐ横の梁（梁と梁の間）
            var px = PostXs; var gaps = new List<(double, double)> { (RoofX0 + 0.05, px[0] - BeamW / 2) }; for (int i = 0; i + 1 < px.Length; i++) gaps.Add((px[i] + BeamW / 2, px[i + 1] - BeamW / 2)); gaps.Add((px[px.Length - 1] + BeamW / 2, RoofX1 - 0.05));
            foreach (var (ga, gb) in gaps) Box(ga, gb, RoofUnder(PostZ) - EdgeBeamD, RoofUnder(PostZ) - 0.004, PostZ - 0.06, PostZ + 0.06, STEEL, 2);
            // 屋根の板（上の面はえんじ、下の面は明るい象牙色、縁は軒の先の部品）
            {
                double zb = RoofBack, zf = RoofFront, x0 = RoofX0, x1 = RoofX1; double ub = RoofUnder(zb), uf = RoofUnder(zf);
                var top = Cell(MAROON, 2); var under = Cell(IVORY, 2); var side = Cell(MAROON, 1);
                var up = Vector3.Cross(W(x1, uf, zf) - W(x0, ub, zb), W(x1, ub, zb) - W(x0, ub, zb)).normalized; if (up.y < 0) up = -up;
                rf2.Quad(kR, W(x0, ub + DeckT, zb), W(x1, ub + DeckT, zb), W(x1, uf + DeckT, zf), W(x0, uf + DeckT, zf), up, top, top, top, top);
                rf2.Quad(kR, W(x0, ub, zb), W(x0, uf, zf), W(x1, uf, zf), W(x1, ub, zb), -up, under, under, under, under);
                rf2.Quad(kR, W(x0, ub, zb), W(x0, ub + DeckT, zb), W(x0, uf + DeckT, zf), W(x0, uf, zf), Vector3.left, side, side, side, side);
                rf2.Quad(kR, W(x1, ub, zb), W(x1, uf, zf), W(x1, uf + DeckT, zf), W(x1, ub + DeckT, zb), Vector3.right, side, side, side, side);
                // 軒の先（前・後ろ）：1m の部品を、長さに合わせて等分（x だけ伸ばす。絵は 1色の区画なので、細かさは変わらない）
                var eave = Proto("StandEave"); double L = x1 - x0; int n = (int)Math.Ceiling(L / 1.0 - 1e-6); double w = L / n;
                for (int i = 0; i < n; i++)
                {
                    double xc = x0 + w * (i + 0.5);
                    rf2.Proto(kR, eave, At(xc, uf + DeckT, zf, 0f, new Vector3((float)w, 1, 1)));
                    rf2.Proto(kR, eave, At(xc, ub + DeckT, zb, 180f, new Vector3((float)w, 1, 1)));
                }
            }
            Save(root, "屋根（柱 6・梁・屋根の板・軒の先）", rf2, "Dan2_StandTrial_Roof_Mesh.asset"); info.roofTris = rf2.Tris;
            // ---- 裏の通路（競技場の道・南を、西へ。通り抜けまで） ----
            var mb = new SeasideGround.MB(); double hp = HS;
            Vector3 Pp(double x, double z) => W(x, hp, z);
            double zS = BackPathZ - BackPathHalf, zN = BackPathZ + BackPathHalf;
            for (double x = P0; x < BackPathJoinX - 1e-6; x += 4.0) { double xb = Math.Min(BackPathJoinX, x + 4.0); mb.Quad(paving, Pp(x, zS), Pp(x, zN), Pp(xb, zN), Pp(xb, zS)); }
            mb.Quad(paving, Pp(P0, zN), Pp(P0, Back), Pp(P1, Back), Pp(P1, zN));
            // 角の埋め（今の道の曲がりの扇〔中心 (16, −52.32)・半径 1.5・16角〕の北西の 4分の 1 と、x 14.5 の縁の間）：扇の点を共有
            var cK = new Vector2((float)BackPathJoinX, (float)zN);
            for (int i = 4; i < 8; i++)
            {
                double a0 = i * Math.PI * 2 / 16, a1 = (i + 1) * Math.PI * 2 / 16;
                var q0 = new Vector2((float)(SouthCornerX + Math.Cos(a0) * BackPathHalf), (float)(BackPathZ + Math.Sin(a0) * BackPathHalf)); var q1 = new Vector2((float)(SouthCornerX + Math.Cos(a1) * BackPathHalf), (float)(BackPathZ + Math.Sin(a1) * BackPathHalf));
                mb.Quad(paving, Pp(cK.x, cK.y), Pp(q1.x, q1.y), Pp(q0.x, q0.y), Pp(q0.x, q0.y));
            }
            info.pathTris = mb.Tris;
            var pathAsset = $"{SeasideBuilder.Folder}/Dan2_StandTrial_BackPath_Mesh.asset"; if (AssetDatabase.LoadAssetAtPath<Mesh>(pathAsset) != null) AssetDatabase.DeleteAsset(pathAsset);
            mb.Save(root, "裏の通路（競技場の道・南の西への延長。敷石の帯）", pathAsset);
            log.Add($"スタンドの試しの区画：x {X0:F2}〜{XE:F2}（{XE - X0:F2}m）・z {Back:F2}〜{AisleNorth:F2}。段 {Tiers}（床 {string.Join("・", Enumerable.Range(1, Tiers).Select(k => Level(k).ToString("F3")))}）、" +
                    $"通り抜け x {P0:F2}〜{P1:F2}、階段 x {S1a:F2}〜{P0:F2}・{P1:F2}〜{S2b:F2}、椅子 {info.benches} 組。三角形：段と通路 {info.bodyTris}・椅子（近く）{info.seatNearTris}・（遠く）{info.seatFarTris}・手すり {info.railTris}・屋根 {info.roofTris}・裏の通路 {info.pathTris}。" +
                    $"遠くの形へ：LODGroup の大きさ {info.lodSize:F2}m・切り替えの割合 {info.lodSwitch:F4}（脚 5cm が 1画素：{LodDistance:F1}m・縦の画角 {LodFov}°）");
            return string.Join("\n", log);
        }

        // ================= 点検（海辺の町の点検の表に足す。合格は 0） =================
        /// <summary>
        /// ①椅子と段の床のめりこみ・浮き ②どの列にも通路（階段）から行けるか ③通り抜け・階段・前の通路の通れる幅（手すりの端の返し・足の板まで） ④歩く面の頭の上の空き（2.1m）
        /// ⑤屋根の柱・手すりの柱の足と面の差 ⑥走路の外の帯 1.0m に物 ⑦裏の通路の高さ（地面＋6.4cm）。
        /// </summary>
        public static void StandRows(UnityEngine.SceneManagement.Scene scene, List<(string name, int n, string note)> rows)
        {
            const string P = "スタンドの試しの区画：";
            var all = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToList();
            var root = all.FirstOrDefault(t => t.name == RootName); if (root == null) { rows.Add((P + "ない", 1, "")); return; }
            var mfs = root.GetComponentsInChildren<MeshFilter>(true).Where(m => m.sharedMesh != null).ToList();
            List<Vector3> VM(MeshFilter m) => m.sharedMesh.vertices.Select(v => m.transform.TransformPoint(v)).Select(w => { var (x, z) = Dan2NorthLink.Mm(new Vector2(w.x, w.z)); return new Vector3((float)x, (float)((w.y - Dan2NorthLink.Y0) / U), (float)z); }).ToList();
            var near = mfs.Where(m => m.name == "椅子（近くの形）").SelectMany(VM).ToList(); var far = mfs.Where(m => m.name == "椅子（遠くの形）").SelectMany(VM).ToList();
            var rails = mfs.Where(m => m.name.StartsWith("手すり（区画")).SelectMany(VM).ToList(); var roof = mfs.Where(m => m.name.StartsWith("屋根")).SelectMany(VM).ToList();
            var path = mfs.Where(m => m.name.StartsWith("裏の通路")).SelectMany(VM).ToList(); var body = mfs.Where(m => m.name.StartsWith("段と通路")).SelectMany(VM).ToList();
            // ① めりこみ（椅子の頂点が、その所の床より下）と、浮き（椅子ごとの足の板の下の面と床の差）
            int sink = near.Concat(far).Count(v => v.y < Floor(v.x, v.z) - 0.001); double worstSink = near.Concat(far).Select(v => Floor(v.x, v.z) - v.y).DefaultIfEmpty(0).Max();
            int floatN = 0; double worstGap = 0;
            foreach (var b in Benches())
            {
                var mine = near.Where(v => Math.Abs(v.x - b.x) < 1.0 && Math.Abs(v.z - BenchZ(b.tier)) < 0.26 && v.y < Level(b.tier) + 0.9 && v.y > Level(b.tier) - 0.3).ToList();
                double gap = mine.Count == 0 ? 1 : mine.Min(v => v.y) - Level(b.tier); worstGap = Math.Max(worstGap, Math.Abs(gap)); if (Math.Abs(gap) > 0.001) floatN++;
            }
            rows.Add((P + "椅子と段の床のめりこみ（頂点が床の下）・浮き（足と床の差 1mm 超）", sink + floatN, $"椅子 {Benches().Count} 組（近くの頂点 {near.Count}・遠くの頂点 {far.Count}）、めりこみ いちばん {Math.Max(0, worstSink) * 1000:F2}mm、足と床の差 いちばん {worstGap * 1000:F2}mm"));
            // ② どの列にも、階段から行けるか（列の端が階段に接し、列の前の足もと〔段の前の半分〕と階段の踏む面の差が 1段〔0.16〕以内）
            int noAccess = 0; var acc = new List<string>();
            foreach (var sec in new[] { 'A', 'B' })
                for (int t = 1; t <= Tiers; t++)
                {
                    var row = Benches().Where(b => b.sec == sec && b.tier == t).ToList(); double xa = row.Min(b => b.x) - BenchW / 2, xb = row.Max(b => b.x) + BenchW / 2, zw = (BenchZ(t) + 0.23 + TierFront(t)) / 2;
                    bool ok = false;
                    foreach (var xs in new[] { xa - 0.05, xb + 0.05 }) { if (KindAt(xs) != Kind.Stair) continue; double d = Math.Abs(Floor(xs, zw) - Level(t)); if (d <= StepRise + 1e-6) ok = true; }
                    if (!ok) noAccess++; acc.Add($"{sec}{t}{(ok ? "○" : "×")}");
                }
            rows.Add((P + "階段から行けない椅子の列", noAccess, string.Join(" ", acc) + $"（列の前の足もと 0.37m）"));
            // ③ 通れる幅：通り抜け（P0〜P1）・階段（列の側の縁〜手すりのいちばん内）・前の通路（Front〜AisleNorth）に、頭の高さまでで入る物（手すり・屋根の頂点）
            var others = rails.Concat(roof).ToList();
            double passMin = PassW, s1 = P0 - S1a, s2 = S2b - P1; int intr = 0;
            foreach (var v in others)
            {
                if (v.z > Back - 1e-4 && v.z < Front + 1e-4 && v.x > P0 + 1e-4 && v.x < P1 - 1e-4 && v.y < HS + 2.1) { intr++; passMin = Math.Min(passMin, Math.Min(v.x - P0, P1 - v.x)); }
                if (v.z > TierBack(Tiers) && v.z < Front && v.y < Floor(v.x, v.z) + 2.1 && v.y > Floor(v.x, v.z) - 0.01) // 階段の踏む面の所だけ（後ろの通路の手すりは、階段の外）
                {
                    if (v.x >= (S1a + P0) / 2 && v.x <= P0) s1 = Math.Min(s1, v.x - S1a);   // 手すりは、通り抜けの側の縁
                    if (v.x >= P1 && v.x <= (P1 + S2b) / 2) s2 = Math.Min(s2, S2b - v.x);
                }
                if (v.z > Front + 1e-4 && v.z < AisleNorth - 1e-4 && v.x > X0 && v.x < XE && v.y < HS + 2.1) intr++;
            }
            int narrow = (passMin < 1.5 - 1e-6 ? 1 : 0) + (s1 < 1.5 - 1e-6 ? 1 : 0) + (s2 < 1.5 - 1e-6 ? 1 : 0);
            rows.Add((P + "通り抜け・階段・前の通路の通れる幅が 1.5m より狭い（手すりの返し・足の板を含む）", narrow + intr, $"通り抜け {passMin:F3}m・西の階段 {s1:F3}m・東の階段 {s2:F3}m（列の側の縁から、手すりのいちばん内まで）、通り抜けと前の通路の頭の高さまでに入る頂点 {intr}"));
            // ④ 頭の上の空き：歩く面（通り抜け・前の通路・階段・後ろの通路・列の足もと）の上 2.1m までに、屋根・梁の三角形がない（0.25m ごとに真上へ光線）
            var tmp = new List<GameObject>();
            foreach (var m in mfs.Where(m => m.name.StartsWith("屋根"))) { var go = new GameObject("tmp_stand") { hideFlags = HideFlags.HideAndDontSave }; go.transform.SetPositionAndRotation(m.transform.position, m.transform.rotation); go.transform.localScale = m.transform.lossyScale; go.AddComponent<MeshCollider>().sharedMesh = m.sharedMesh; tmp.Add(go); }
            Physics.SyncTransforms(); double headMin = 99; int lowN = 0; var hits = new RaycastHit[8];
            try
            {
                for (double x = X0 + 0.125; x < XE; x += 0.25) for (double z = Back + 0.125; z < AisleNorth; z += 0.25)
                    {
                        double f = Floor(x, z); var o = W(x, f + 0.01, z); int n = Physics.RaycastNonAlloc(o, Vector3.up, hits, 3f);
                        for (int i = 0; i < n; i++) { if (!tmp.Contains(hits[i].collider.gameObject)) continue; double cl = (hits[i].point.y - o.y) / U + 0.01; headMin = Math.Min(headMin, cl); if (cl < 2.1) lowN++; } // 手すりは歩く面の縁にあり、人がその下を通らないので、数えない
                    }
            }
            finally { foreach (var g in tmp) Object.DestroyImmediate(g); }
            rows.Add((P + "歩く面の上 2.1m までに、屋根・梁がある（0.25m ごと）", lowN, $"いちばん低い空き {headMin:F2}m（通り抜けの床の上は {RoofUnderBack - HS:F2}m 以上）"));
            // ⑤ 足と面の差：屋根の柱の足の板の下（地面）、手すりの柱の足の板の下（床）
            int feetBad = 0; double feetWorst = 0; int nf = 0;
            foreach (var x in PostXs) { var vs = roof.Where(v => Math.Abs(v.x - x) < 0.21 && Math.Abs(v.z - PostZ) < 0.21 && v.y < 0.5).ToList(); double d = vs.Count == 0 ? 1 : Math.Abs(vs.Min(v => v.y) - Dan2NorthLink.Nat(x, PostZ)); nf++; feetWorst = Math.Max(feetWorst, d); if (d > 0.001) feetBad++; }
            foreach (var rl in Rails()) foreach (var pp in rl.posts) { double f = Floor(pp.x, pp.y); var vs = rails.Where(v => Math.Abs(v.x - pp.x) < 0.08 && Math.Abs(v.z - pp.y) < 0.08 && v.y < f + 0.2).ToList(); double d = vs.Count == 0 ? 1 : Math.Abs(vs.Min(v => v.y) - f); nf++; feetWorst = Math.Max(feetWorst, d); if (d > 0.001) feetBad++; }
            rows.Add((P + "屋根の柱・手すりの柱の足と、面の差が 1mm を超える", feetBad, $"足 {nf} か所（屋根の柱 {PostXs.Length}）、いちばん大きい差 {feetWorst * 1000:F2}mm"));
            // ⑥ 走路の外の帯 1.0m（走路の外の縁 z −41.88 から南へ 1.0m）に、物の頂点
            double edge = -Dan2Stadium.ROut / U, band = edge - 1.0; var allV = body.Concat(near).Concat(far).Concat(rails).Concat(roof).Concat(path).ToList();
            int inBand = allV.Count(v => v.z > band); double northMost = allV.Max(v => v.z);
            rows.Add((P + "走路の外の帯 1.0m に物がある", inBand, $"いちばん北の頂点 z {northMost:F3}（帯の南の縁 {band:F2}、走路の外の縁 {edge:F2}）"));
            // ⑦ 裏の通路：地面（地形の式）＋6.4cm との差 1mm 超
            int pathBad = path.Count(v => Math.Abs(v.y - (Dan2NorthLink.Nat(v.x, v.z) + HS)) > 0.001); double pathWorst = path.Select(v => Math.Abs(v.y - (Dan2NorthLink.Nat(v.x, v.z) + HS))).DefaultIfEmpty(0).Max();
            rows.Add((P + "裏の通路の高さが、地面＋6.4cm（競技場の道と同じ）から 1mm を超えてずれる", pathBad, $"頂点 {path.Count}、いちばん大きい差 {pathWorst * 1000:F2}mm（勾配 0%）"));
        }

        // ================= 見る位置（F9 → N） =================
        public const string V1 = "（N）競技場：スタンド 今と試しの区画（斜め上。その4a）", V2 = "（N）競技場：スタンド 試しの区画を真横から（目線。その4a）", V3 = "（N）競技場：スタンド 走路の側から（目線。その4a）",
            V4 = "（N）競技場：スタンド 席から走路とフィニッシュ（目線。その4a）", V5 = "（N）競技場：スタンド 裏から通り抜け（目線。その4a）";
        static LookView Eye(string name, double ex, double eh, double ez, float yaw, float pitch, float fov = 40f)
        { var rot = Quaternion.Euler(pitch, yaw, 0); var eye = W(ex, eh, ez); return new LookView { name = name, focus = eye + rot * Vector3.forward * 1.0f, yaw = yaw, pitch = pitch, distance = 1.0f, fov = fov }; }
        public static List<LookView> Views => new List<LookView>
        {
            new LookView { name = V1, focus = W(-10, 1.2, -47.2), yaw = 150f, pitch = 24f, distance = 8.5f, fov = 30f },
            Eye(V2, X0 - 7.5, 1.5, -47.0, 90f, 4f),
            Eye(V3, PC - 3.0, 1.5, -40.2, 188f, 4f),
            Eye(V4, A0 + 3.0, Level(4) + 1.2, BenchZ(4) + 0.05, 62f, -3f, 45f),
            Eye(V5, PC, HS + 1.5, -55.0, 0f, 2f),
        };
        public static string AddViews()
        {
            var views = Object.FindFirstObjectByType<NewTownViews>(); if (views == null) return "位置の切り替え：なし";
            var list = views.views.ToList(); foreach (var v in Views) { int i = list.FindIndex(x => x.name == v.name); if (i >= 0) list[i] = v; else list.Add(v); }
            views.views = list.ToArray(); Array.Resize(ref views.targets, views.views.Length);
            var dd = views.defaultDof.Take(views.views.Length).ToList(); while (dd.Count < views.views.Length) dd.Add(PersonDof.なし); views.defaultDof = dd.ToArray();
            EditorUtility.SetDirty(views);
            return "位置の切り替え：" + string.Join("・", Views.Select(v => $"{Array.FindIndex(views.views, x => x.name == v.name) + 1}番目"));
        }

        // ================= メニュー =================
        // 2026-12-20（その4b）：試しの区画は消して、全体（Dan2Stand.Full）に作り直した。メニューは外した（実行すると、全体と重なるため）。処理は、その4a の記録として残す
        static void Menu() { SeasideCompact.On = true; Debug.Log("[PixelCity] " + Apply()); }
        public static string Apply()
        {
            SeasideCompact.On = true; SeasidePlan.Prepare();
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != SeasideBuilder.ScenePath) scene = EditorSceneManager.OpenScene(SeasideBuilder.ScenePath, OpenSceneMode.Single);
            var log = new List<string> { ImportKit() };
            var all = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToList();
            var stadium = all.FirstOrDefault(t => t.name == Dan2Stadium.RootName); if (stadium == null) return "競技場がない";
            log.Add(Build(stadium)); log.Add(AddViews());
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
            return string.Join("\n", log);
        }
    }
}
