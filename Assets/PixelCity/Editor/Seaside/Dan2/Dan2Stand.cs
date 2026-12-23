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
    /// 2026-12-20（指示：Phase 2 陸上競技場 その4b）：スタンドを、区画の並び（表）から作る。試しの区画（その4a）の作りを、そのまま全体に使う。
    /// - A：試しの区画（Trial）を、席の青と、スタンド用の落ち着いたコンクリートの絵（StandConcrete.png。帯ごとに UV を貼る）で作り直す。
    /// - B：全体（Full。区画 9＝ふつう 6・入口 3）。手すりを軽くし（まっすぐな所で輪を入れない・角 8/6・柱 5.5cm・足のボルトを省く）、椅子のナットを絵にする（StandBench4L）。
    ///   区画を 2つずつまとめて、1まとまりに、段と通路・椅子（近く／遠く）・手すりと屋根、の 4つの描く物。
    /// - C#（ここ）：段・通路・通り抜け・階段・端・屋根の柱の位置・梁・屋根の板・手すりの管と柱・椅子の並べ方・遠くの形・裏の道。Blender（stand_parts.py）：椅子・足・つなぎ・軒。
    /// - 描き込みの版（2026-12-23 描き込み その2。Layout.detail）：同じ数字の形に、面ごとの絵（StandDetailAtlas・StandDetailConcrete。stand_detail.py）と、形の細部（すべり止めの帯・手すりのつなぎ・柱の足と頭・梁の継ぎ目の板・入口の縁取り）を足した物。
    ///   キー「.」で、描き込み ↔ 今 を切り替える（PlaceDetail）。裏の道は、どちらの版でも同じ物（全体のほうに置く）。
    /// 長さは m。位置は走路の中心から（x 東・z 北）、高さ h は走路の面（Y0）から。
    /// </summary>
    public static class Dan2Stand
    {
        const float U = 0.25f;
        // ================= 数字（試しの区画と同じ） =================
        public const double Front = -44.88, Tread = 0.85, TierRise = 0.32, StepRise = 0.16, Going = 0.425, FrontAisleW = 1.5, BackAisleW = 1.2;
        public const int Tiers = 4, Steps = 8;
        public static double HS => Dan2WaitArea.PathLift / U;
        public static double Level(int k) => HS + TierRise * k;
        public static double TierFront(int k) => Front - Tread * (k - 1);
        public static double TierBack(int k) => Front - Tread * k;
        public static double Back => TierBack(Tiers) - BackAisleW;
        public static double AisleNorth => Front + FrontAisleW;
        public const double EndW = 0.30, Pitch = 2.0, BenchW = 1.96, StairW = 1.67, PassW = 1.5;
        public const double RoofUnderBack = 4.05, RoofUnderFront = 4.30, DeckT = 0.06, PostS = 0.20, BeamW = 0.12, BeamD0 = 0.40, BeamDFront = 0.18, BeamDBack = 0.22, EdgeBeamD = 0.20;
        public static double RoofBack => Back - 0.60;
        public static double RoofFront => Front + 0.40;
        public static double PostZ => Back - 0.32;
        public static double RoofUnder(double z) => RoofUnderBack + (RoofUnderFront - RoofUnderBack) * (z - RoofBack) / (RoofFront - RoofBack);
        public const double RailH = 1.05, RailIn = 0.08, RailR = 0.030, MidR = 0.016, MidDrop = 0.50, MaxPostGap = 1.6, FootR = 0.075, FootTop = 0.104;
        /// <summary>★手すりの柱の太さ（半径）。試しの区画 4.4cm、全体（軽い版）5.5cm（斜め上で 2画素に届かせる。その4b B-4）。</summary>
        public static double RailPostR(Layout L) => L.lite ? 0.0275 : 0.022;
        public const double BackPathZ = -52.32, BackPathHalf = 1.5, BackPathJoinX = 14.5, SouthCornerX = 16.0;

        // ================= 区画の並び =================
        public enum Seg { End, Benches, Stair, Pass }
        public enum Kind { None, Tier, Stair, Pass }
        public sealed class Piece { public Seg kind; public double x0, x1; public int n, sec; }
        public sealed class Layout
        {
            public string root, file, label; public bool lite, fullPaths, detail; public int only = -1; /* 描き込みの版：このまとまりだけを作る（−1 はぜんぶ） */ public List<Piece> pieces = new List<Piece>(); public List<int[]> groups = new List<int[]>(); public List<string> secNames = new List<string>();
            public double X0 => pieces[0].x0; public double XE => pieces[pieces.Count - 1].x1;
            public List<Piece> Passes => pieces.Where(p => p.kind == Seg.Pass).ToList();
            public double RoofX0 => X0 - 0.20; public double RoofX1 => XE + 0.20;
            public (double x0, double x1) GroupRange(int g) { var secs = groups[g]; var ps = pieces.Where(p => secs.Contains(p.sec)).ToList(); return (ps.Min(p => p.x0), ps.Max(p => p.x1)); }
        }
        /// <summary>区画の書き方：E＝端 0.30、B4・B3＝椅子 4組・3組（2.0m ごと）、S＝縦の階段 1.67、P＝通り抜け 1.50。</summary>
        static Layout Make(string root, string file, string label, double x0, bool lite, bool fullPaths, string[] secs, int[][] groups)
        {
            var L = new Layout { root = root, file = file, label = label, lite = lite, fullPaths = fullPaths }; double x = x0;
            for (int s = 0; s < secs.Length; s++)
            {
                L.secNames.Add(secs[s]);
                foreach (var tok in secs[s].Split(' '))
                {
                    var p = new Piece { sec = s };
                    if (tok == "E") { p.kind = Seg.End; p.x0 = x; x += EndW; }
                    else if (tok == "S") { p.kind = Seg.Stair; p.x0 = x; x += StairW; }
                    else if (tok == "P") { p.kind = Seg.Pass; p.x0 = x; x += PassW; }
                    else if (tok.StartsWith("B")) { p.kind = Seg.Benches; p.n = int.Parse(tok.Substring(1)); p.x0 = x; x += Pitch * p.n; }
                    else throw new ArgumentException(tok);
                    p.x1 = x; L.pieces.Add(p);
                }
            }
            L.groups = groups.ToList(); return L;
        }
        public const string TrialRoot = Dan2StandTrial.RootName;
        public const string FullRoot = "スタンド（全体。その4b。2026-12-20）";
        /// <summary>試しの区画（その4a と同じ並び：x −28.14〜−8.70）。</summary>
        public static Layout Trial => Make(TrialRoot, "Dan2_StandTrial", "試しの区画", -8.70 - (EndW + 4 * Pitch + StairW + PassW + StairW + 3 * Pitch + EndW), false, false,
            new[] { "E B4 S", "P S B3 E" }, new[] { new[] { 0 }, new[] { 1 } });
        /// <summary>
        /// ★全体（その4b B-1）：区画 9（ふつう＝椅子 4組＋階段 9.67m が 6、入口＝椅子 3組＋階段・通り抜け・階段 10.84m が 3）＋両端 0.30。長さ 91.14m。
        /// 案の x −55.0〜+36.1 のままだと、区画の幅の和で、入口の中心が −36.61・−6.43・+14.08 になり、+16（南口の門の軸）に 1.92m 足りない。
        /// 南口の門からまっすぐ入れることを優先して、全体を東へ 1.92m 寄せた（x −53.08〜+38.06。入口 −34.69・−4.51・+16.00）。東の端はフィニッシュの線（42.20）の 4.14m 手前。
        /// </summary>
        public const double FullX0 = -53.08;
        public static Layout Full => Make(FullRoot, "Dan2_Stand", "全体", FullX0, true, true,
            new[] { "E B4 S", "B3 S P S", "B4 S", "B4 S", "B3 S P S", "B4 S", "B3 S P S", "B4 S", "B4 S E" },
            new[] { new[] { 0, 1 }, new[] { 2, 3 }, new[] { 4, 5 }, new[] { 6, 7 }, new[] { 8 } });

        public const string DetailRoot = "スタンド（描き込みの版。2026-12-23）", KeyRoot = "スタンドの版（描き込み・今。キー .）";
        /// <summary>描き込みの版：全体と同じ並び。only：試しに作る、まとまりの番号（0 から。−1 はぜんぶ）。</summary>
        public static Layout FullDetail(int only = -1) { var L = Full; L.root = DetailRoot; L.file = "Dan2_StandD"; L.label = "描き込みの版"; L.fullPaths = false; L.detail = true; L.only = only; return L; }

        public static Kind KindOf(Seg s) => s == Seg.Stair ? Kind.Stair : s == Seg.Pass ? Kind.Pass : Kind.Tier;
        public static Kind KindAt(Layout L, double x)
        {
            if (x < L.X0 - 1e-9 || x > L.XE + 1e-9) return Kind.None;
            // 境の上は、階段を優先（試しの区画と同じ）
            var hits = L.pieces.Where(p => x >= p.x0 - 1e-9 && x <= p.x1 + 1e-9).ToList();
            if (hits.Any(p => p.kind == Seg.Pass && x > p.x0 + 1e-9 && x < p.x1 - 1e-9)) return Kind.Pass;
            if (hits.Any(p => p.kind == Seg.Stair)) return Kind.Stair;
            return Kind.Tier;
        }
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
        static double LevelIn(Kind k, double z) { if (k == Kind.None) return 0; foreach (var (z0, z1, h) in Profile(k)) if (z <= z0 + 1e-9 && z >= z1 - 1e-9) return h; return 0; }
        public static double Floor(Layout L, double x, double z)
        {
            if (x < L.X0 - 1e-9 || x > L.XE + 1e-9) return 0;
            if (z > Front && z <= AisleNorth + 1e-9) return HS;
            if (z > Front || z < Back - 1e-9) return 0;
            return LevelIn(KindAt(L, x), z);
        }

        // ================= 形を集める =================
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
            public bool Empty => Tris == 0;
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

        // ---- StandAtlas（stand_parts.py と同じ式） ----
        public const int SEAT = 0, STEEL = 1, MAROON = 2, IVORY = 3, BOLT = 4;
        /// <summary>いま作っているのは、描き込みの版か（Build の間だけ true。絵の大きさと区画が変わる）。</summary>
        static bool D; static float AS => D ? 512f : 256f;
        static Vector2 Cell(int f, int s) => new Vector2((4 + 14 * s + 5) / AS, (4 + 14 * f + 5) / AS);
        static int ShadeBy(int b, Vector3 nn) => Mathf.Clamp(b + (nn.y > 0.45f ? 1 : nn.y < -0.45f ? -1 : 0), 0, 3);
        static Dan2Sweep.Chart CellChart(int f, int s) => new Dan2Sweep.Chart(4 + 14 * s + 2, 4 + 14 * f + 2, 7, 7, AS, AS);
        static Func<int, Vector3, Dan2Sweep.EdgeStyle> FlatStyle(int key, int f, int b) => (e, nn) => new Dan2Sweep.EdgeStyle { key = key, chart = CellChart(f, ShadeBy(b, nn)), dotsPerM = 0.5 };
        static readonly (int x, int y, int w, int h) SeatTopZ = (70, 8, 128, 26), SeatBackZ = (70, 40, 128, 22),
            SeatRearZ = (70, 70, 128, 26), SeatFrontZ = (70, 104, 128, 4), SeatEdgeZ = (70, 114, 128, 4), RoofTopZ = (250, 4, 128, 360), RoofUnderZ = (382, 4, 128, 360), PostZn = (4, 372, 300, 13), BeamZn = (4, 390, 500, 26), EdgeZn = (4, 421, 500, 13), BottomZn = (4, 439, 500, 8), SpliceZn = (4, 452, 23, 16), TrimZn = (40, 452, 200, 8); // stand_detail.py の Z と同じ

        // ---- StandConcrete（stand_concrete.py の帯。64×176、1m＝32ドット。横は 2m でくり返す） ----
        public const int CW = 64, CH = 176, TREAD = 0, STAIR = 32, RISER = 48, AISLE = 64, VERT = 120, NOSE = 176;
        static Vector2 CUv(double uM, double row, int band) => new Vector2((float)(uM * 32.0 / (D ? 128 : CW)), (float)((band + row) / (D ? 192 : CH)));
        static Vector2 Zuv((int x, int y, int w, int h) z, double u, double v) => new Vector2((float)((z.x + u) / AS), (float)((z.y + v) / AS));

        // ---- 材質 ----
        public const string KitDirM = Dan2StandTrial.KitDirM, KitDirT = Dan2StandTrial.KitDirT, Atlas = "StandAtlas.png", KitMat = "M_Sea2_StandKit", ConcTex = "StandConcrete.png", ConcMat = "M_Sea2_StandConcrete";
        public static readonly string[] Parts = { "StandBench4", "StandBench4L", "StandRailFoot", "StandRailFootL", "StandPostBase", "StandBeamJoint", "StandEave" }, PartsD = { "StandBench4D", "StandRailFootD", "StandPostBaseD", "StandPostHeadD", "StandBeamJointD", "StandEaveD" };
        static Material kit, conc, paving, kitD, concD; static readonly Dictionary<string, Mesh> protos = new Dictionary<string, Mesh>();
        public static Mesh Proto(string s) => protos.TryGetValue(s, out var m) ? m : null;
        static Texture2D ImportTex(string tp, bool repeatU)
        {
            AssetDatabase.ImportAsset(tp, ImportAssetOptions.ForceUpdate);
            var ti = (TextureImporter)AssetImporter.GetAtPath(tp);
            ti.textureType = TextureImporterType.Default; ti.sRGBTexture = true; ti.filterMode = FilterMode.Point; ti.mipmapEnabled = true; ti.mipMapBias = -0.5f;
            ti.textureCompression = TextureImporterCompression.Uncompressed; ti.npotScale = TextureImporterNPOTScale.None; ti.alphaSource = TextureImporterAlphaSource.None;
            if (repeatU) { ti.wrapModeU = TextureWrapMode.Repeat; ti.wrapModeV = TextureWrapMode.Clamp; } else ti.wrapMode = TextureWrapMode.Clamp;
            ti.SaveAndReimport(); return AssetDatabase.LoadAssetAtPath<Texture2D>(tp);
        }
        static Material Lit(string name, Texture2D tex, float smooth)
        {
            string mp = $"{PixelAssetUtil.MaterialFolder}/{name}.mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(mp);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name }; AssetDatabase.CreateAsset(m, mp); }
            m.SetTexture("_BaseMap", tex); m.SetTexture("_MainTex", tex); m.SetColor("_BaseColor", Color.white); m.SetColor("_Color", Color.white);
            m.SetFloat("_Metallic", 0f); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Surface", 0f); m.SetFloat("_AlphaClip", 0f);
            m.SetFloat("_Cull", (float)CullMode.Back); m.SetFloat("_ReceiveShadows", 1f); m.SetFloat("_CastShadows", 1f);
            BaseShaderGUI.SetMaterialKeywords(m, UnityEditor.Rendering.Universal.ShaderGUI.LitGUI.SetMaterialKeywords); EditorUtility.SetDirty(m); return m;
        }
        public static string ImportKit()
        {
            var log = new List<string>(); protos.Clear();
            string tp = $"{KitDirT}/{Atlas}", cp = $"{KitDirT}/{ConcTex}"; if (!File.Exists(tp) || !File.Exists(cp)) return "絵がない";
            var tex = ImportTex(tp, false); PixelDensitySettings.Set(tex, 256); AssetDatabase.SaveAssetIfDirty(PixelDensitySettings.Load());
            kit = Lit(KitMat, tex, 0.2f);
            var ct = ImportTex(cp, true); conc = Lit(ConcMat, ct, 0.08f); // 1m＝32ドット（標準）。今のコンクリート（M_Sea2_Concrete）と同じ光り方
            string td = $"{KitDirT}/StandDetailAtlas.png", cd = $"{KitDirT}/StandDetailConcrete.png"; bool det = File.Exists(td) && File.Exists(cd);
            if (det) { var t2 = ImportTex(td, false); PixelDensitySettings.Set(t2, 256); AssetDatabase.SaveAssetIfDirty(PixelDensitySettings.Load()); kitD = Lit("M_Sea2_StandDetailKit", t2, 0.2f); concD = Lit("M_Sea2_StandDetailConcrete", ImportTex(cd, true), 0.08f); }
            foreach (var stem in Parts.Concat(det ? PartsD : new string[0]))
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
            paving = AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/M_C3_Paving.mat");
            AssetDatabase.SaveAssets();
            return "原型：" + string.Join("・", log) + (paving == null ? "・敷石の材質がない" : "");
        }

        // ================= 段の本体（コンクリート。帯ごとの UV） =================
        static void TopF(SB sb, int key, double x0, double x1, double zb, double zf, double h, Func<double, double, Vector2> uv)
        { if (x1 - x0 < 1e-6 || zf - zb < 1e-6) return; sb.Quad(key, W(x0, h, zb), W(x1, h, zb), W(x1, h, zf), W(x0, h, zf), Vector3.up, uv(x0, zb), uv(x1, zb), uv(x1, zf), uv(x0, zf)); }
        static void ZF(SB sb, int key, double x0, double x1, double z, double h0, double h1, float nz, Func<double, double, Vector2> uv)
        { if (h1 - h0 < 1e-6 || x1 - x0 < 1e-6) return; sb.Quad(key, W(x0, h0, z), W(x1, h0, z), W(x1, h1, z), W(x0, h1, z), new Vector3(0, 0, nz), uv(x0, h0), uv(x1, h0), uv(x1, h1), uv(x0, h1)); }
        static void XF(SB sb, int key, double x, double z0, double z1, double h0, double h1, float nx, Func<double, double, Vector2> uv)
        { if (h1 - h0 < 1e-6 || Math.Abs(z1 - z0) < 1e-6) return; sb.Quad(key, W(x, h0, z0), W(x, h0, z1), W(x, h1, z1), W(x, h1, z0), new Vector3(nx, 0, 0), uv(z0, h0), uv(z1, h0), uv(z1, h1), uv(z0, h1)); }
        static Vector2 VertUv(double u, double h) => CUv(u, h * 32, VERT);

        /// <summary>列 1つ（x0〜x1、種類 k）：踏む面・けあげ・後ろの面・両端の面（となりより高い所だけ）。</summary>
        static void Column(SB sb, int key, double x0, double x1, Kind k, Kind left, Kind right, double phase = 0)
        {
            var pr = Profile(k); double prev = HS;
            for (int i = 0; i < pr.Count; i++)
            {
                var (zf, zb, h) = pr[i]; bool backAisle = i == pr.Count - 1; double front = zf, low = prev;
                Func<double, double, Vector2> top = backAisle ? (Func<double, double, Vector2>)((x, z) => CUv(x, (z - Back) * 32, AISLE))
                    : k == Kind.Tier ? (x, z) => CUv(x - phase, (front - z) * 32, TREAD) : (x, z) => CUv(x - phase, (front - z) * 32, STAIR);
                TopF(sb, key, x0, x1, zb, zf, h, top);
                ZF(sb, key, x0, x1, zf, low, h, 1f, (x, y) => CUv(x - phase, (y - low) * 32, RISER)); if (D && !backAisle) Nose(sb, key, x0, x1, zf, h);
                prev = h;
            }
            ZF(sb, key, x0, x1, Back, 0, prev, -1f, VertUv);
            foreach (var (x, nb, sgn) in new[] { (x0, left, -1f), (x1, right, 1f) })
            {
                var zs = pr.SelectMany(p => new[] { p.z0, p.z1 }).Concat(Profile(nb).SelectMany(p => new[] { p.z0, p.z1 })).Where(z => z <= Front + 1e-9 && z >= Back - 1e-9).Distinct().OrderByDescending(z => z).ToList();
                for (int i = 0; i + 1 < zs.Count; i++)
                {
                    double za = zs[i], zb = zs[i + 1]; if (za - zb < 1e-6) continue; double zm = (za + zb) / 2;
                    double mine = LevelIn(k, zm), other = nb == Kind.None ? 0 : nb == Kind.Pass ? HS : LevelIn(nb, zm);
                    if (mine > other + 1e-6) XF(sb, key, x, zb, za, other, mine, sgn, VertUv);
                }
            }
        }

        /// <summary>すべり止めの帯（描き込みの版）：段の先から 2cm 内、幅 5cm、高さ 6mm。長さの向きの線だけの絵。</summary>
        static void Nose(SB sb, int key, double x0, double x1, double zf, double h)
        {
            const double In = 0.02, W0 = 0.05, T = 0.006; double za = zf - In - W0, zb = zf - In, a = x0 + 0.01, b = x1 - 0.01; Vector2 V(double x, double r) => CUv(x, r, NOSE);
            TopF(sb, key, a, b, za, zb, h + T, (x, z) => V(x, 0.02 + (zb - z) / W0 * 3.96)); ZF(sb, key, a, b, zb, h, h + T, 1f, (x, y) => V(x, 0.5)); ZF(sb, key, a, b, za, h, h + T, -1f, (x, y) => V(x, 3.5));
            XF(sb, key, a, za, zb, h, h + T, -1f, (z, y) => V(z, 0.5)); XF(sb, key, b, za, zb, h, h + T, 1f, (z, y) => V(z, 0.5));
        }

        // ================= 椅子 =================
        public static readonly Vector2[] Prof = Dan2StandTrial.Prof;
        public static double BenchZ(int tier) => TierBack(tier) + 0.25;
        public static List<(double x, int tier, int sec)> Benches(Layout L)
        {
            var o = new List<(double, int, int)>();
            for (int t = 1; t <= Tiers; t++) foreach (var p in L.pieces.Where(p => p.kind == Seg.Benches)) for (int i = 0; i < p.n; i++) o.Add((p.x0 + 1.0 + Pitch * i, t, p.sec));
            return o;
        }
        static void FarRow(SB sb, int key, double xa, double xb, int tier)
        {
            double z0 = BenchZ(tier), h0 = Level(tier); int m = Prof.Length; float area = 0; for (int i = 0; i < m; i++) area += Prof[i].x * Prof[(i + 1) % m].y - Prof[(i + 1) % m].x * Prof[i].y;
            Vector3 P(double x, Vector2 p) => W(x, h0 + p.y, z0 + p.x);
            var cuts = new List<double>(); for (double x = xa; x < xb - 1e-6; x += Pitch) cuts.Add(x); cuts.Add(xb);
            for (int j = 0; j < m; j++)
            {
                var a = Prof[j]; var b = Prof[(j + 1) % m]; float dy = b.x - a.x, dz = b.y - a.y;
                var nU = area > 0 ? new Vector3(0, -dy, dz) : new Vector3(0, dy, -dz); nU = new Vector3(0, nU.y, nU.z).normalized;
                for (int c = 0; c + 1 < cuts.Count; c++)
                {
                    double x0 = cuts[c], x1 = cuts[c + 1]; float u0 = 0, u1 = (float)((x1 - x0) * 64.0);
                    Vector2 ua, ub, uc, ud;
                    if (D && j != 0)
                    { // 遠くの形も、近くの形と同じ区画の絵（座面・背の前・背の裏・前の縁・背の上の縁）
                        var zz = j == 4 ? SeatTopZ : j == 3 ? SeatBackZ : j == 1 ? SeatRearZ : j == 5 ? SeatFrontZ : SeatEdgeZ; float V(Vector2 q) => zz.h * (j == 4 ? 1 - (0.23f - q.x) / 0.40f : j == 3 ? (q.y - 0.43f) / 0.34f : j == 1 ? (q.y - 0.37f) / 0.40f : j == 5 ? (q.y - 0.37f) / 0.06f : (q.x + 0.23f) / 0.06f);
                        ua = Zuv(zz, u0, V(a)); ub = Zuv(zz, u1, V(a)); uc = Zuv(zz, u1, V(b)); ud = Zuv(zz, u0, V(b));
                    }
                    else if (j == 4 || j == 3)
                    {
                        var zz = j == 4 ? SeatTopZ : SeatBackZ; float vh = zz.h;
                        float va = j == 4 ? vh * (1 - (0.23f - a.x) / 0.40f) : vh, vb = j == 4 ? vh * (1 - (0.23f - b.x) / 0.40f) : 0;
                        ua = new Vector2((zz.x + u0) / 256f, (zz.y + va) / 256f); ub = new Vector2((zz.x + u1) / 256f, (zz.y + va) / 256f); uc = new Vector2((zz.x + u1) / 256f, (zz.y + vb) / 256f); ud = new Vector2((zz.x + u0) / 256f, (zz.y + vb) / 256f);
                    }
                    else { var cc = Cell(SEAT, 1); ua = ub = uc = ud = cc; }
                    sb.Quad(key, P(x0, a), P(x1, a), P(x1, b), P(x0, b), nU, ua, ub, uc, ud);
                }
            }
            foreach (var (x, sx) in new[] { (xa, -1f), (xb, 1f) })
                for (int k2 = 0; k2 < m - 2; k2++) { var cc = Cell(SEAT, 1); sb.Tri(key, P(x, Prof[4]), P(x, Prof[(5 + k2) % m]), P(x, Prof[(6 + k2) % m]), new Vector3(sx, 0, 0), cc, cc, cc); }
        }

        // ================= 手すり =================
        public sealed class RailLine { public string name; public List<Vector2> plan; public Func<double, double, double> top; public List<Vector2> posts = new List<Vector2>(); public List<double> kinks = new List<double>(); public double xMid; }
        static double StairPitch(double z) => Math.Min(Level(Tiers), HS + StepRise + StepRise * (Front - z) / Going);
        static double TierPitch(double z) => Math.Min(Level(Tiers), Level(1) + TierRise * (Front - z) / Tread);
        /// <summary>
        /// 手すり：通り抜けで区切った 1本ずつ（通り抜けの数＋1）。西の端（段に沿って下りる）または通り抜けの東の階段の縁 → 後ろの縁 → 次の通り抜けの西の階段の縁または東の端。
        /// 同じ側は、折り返しでも切らずに 1本（試しの区画と同じ決まり）。ふつうの区画の階段（両わきが段）には、付けない。
        /// </summary>
        public static List<RailLine> Rails(Layout L)
        {
            var o = new List<RailLine>(); var passes = L.Passes; double zb = Back + RailIn, zStair = Front - 0.39, zEnd = Front - 0.42;
            var breaks = new List<(double xl, bool lEnd, double xr, bool rEnd)>();
            double curX = L.X0 + RailIn; bool curEnd = true;
            foreach (var p in passes) { breaks.Add((curX, curEnd, p.x0 - RailIn, false)); curX = p.x1 + RailIn; curEnd = false; }
            breaks.Add((curX, curEnd, L.XE - RailIn, true));
            int idx = 0;
            foreach (var (xl, lEnd, xr, rEnd) in breaks)
            {
                double zl = lEnd ? zEnd : zStair, zr = rEnd ? zEnd : zStair;
                var plan = new List<Vector2> { new Vector2((float)xl, (float)zl), new Vector2((float)xl, (float)zb), new Vector2((float)xr, (float)zb), new Vector2((float)xr, (float)zr) };
                double xlc = xl, xrc = xr; bool le = lEnd, re = rEnd;
                Func<double, double, double> top = (x, z) => Math.Abs(x - xlc) < 0.02 ? (le ? TierPitch(z) : StairPitch(z)) + RailH : Math.Abs(x - xrc) < 0.02 ? (re ? TierPitch(z) : StairPitch(z)) + RailH : Level(Tiers) + RailH;
                var rl = new RailLine { name = $"手すり {++idx}（{(lEnd ? "西の端" : "通り抜けの東の階段の縁")} → 後ろの縁 → {(rEnd ? "東の端" : "通り抜けの西の階段の縁")}）", plan = plan, top = top, xMid = (xl + xr) / 2 };
                // 勾配の折れ目（段の鼻を結ぶ線が、いちばん上の段の高さに届く所）
                rl.kinks.Add(lEnd ? Front - Tread * (Tiers - 1) : Front - Going * (Steps - 1)); rl.kinks.Add(rEnd ? Front - Tread * (Tiers - 1) : Front - Going * (Steps - 1));
                for (int i = 0; i + 1 < plan.Count; i++)
                {
                    var a = plan[i]; var b = plan[i + 1]; double Ls = (b - a).magnitude; int nseg = Math.Max(1, (int)Math.Ceiling(Ls / MaxPostGap));
                    for (int q = (i == 0 ? 0 : 1); q <= nseg; q++)
                    {
                        var p = Vector2.Lerp(a, b, q / (float)nseg); double z = p.y;
                        foreach (var zr2 in RiserLines()) if (Math.Abs(z - zr2) < 0.06 && Math.Abs(b.x - a.x) < 1e-4) { z = zr2 - 0.07; break; }
                        rl.posts.Add(new Vector2(p.x, (float)z));
                    }
                }
                o.Add(rl);
            }
            return o;
        }
        static IEnumerable<double> RiserLines() { for (int i = 0; i <= Steps; i++) yield return Front - Going * i; for (int t = 0; t <= Tiers; t++) yield return Front - Tread * t; yield return Back; }
        /// <summary>管の芯の点。lite＝まっすぐな所に点を入れない（角と、勾配の折れ目だけ）。そうでなければ 0.25m ごと（試しの区画と同じ）。</summary>
        static List<Vector3> Dense(RailLine rl, bool lite)
        {
            var dense = new List<Vector3>();
            for (int i = 0; i + 1 < rl.plan.Count; i++)
            {
                var a = rl.plan[i]; var b = rl.plan[i + 1];
                var ts = new List<double> { 0, 1 };
                if (lite) { if (Math.Abs(b.x - a.x) < 1e-4) foreach (var kz in rl.kinks) { double t = (kz - a.y) / (b.y - a.y); if (t > 1e-4 && t < 1 - 1e-4) ts.Add(t); } }
                else { int k = Math.Max(1, (int)Math.Ceiling((b - a).magnitude / 0.25)); for (int q = 1; q < k; q++) ts.Add(q / (double)k); }
                ts = ts.Distinct().OrderBy(t => t).ToList();
                foreach (var t in ts) { if (i > 0 && t == 0) continue; var p = Vector2.Lerp(a, b, (float)t); dense.Add(new Vector3(p.x, (float)rl.top(p.x, p.y), p.y)); }
            }
            return dense;
        }
        public static List<Vector3> RailPath(RailLine rl, bool lite)
        {
            var dense = Dense(rl, lite);
            Vector3 Ret(Vector3 end, Vector3 prev) { var d = end - prev; d.y = 0; d.Normalize(); return d; }
            var d0 = Ret(dense[0], dense[1]); var d1 = Ret(dense[dense.Count - 1], dense[dense.Count - 2]);
            var s0 = new List<Vector3> { dense[0] + d0 * 0.30f + Vector3.down * 0.17f, dense[0] + d0 * 0.30f };
            var e0 = new List<Vector3> { dense[dense.Count - 1] + d1 * 0.30f, dense[dense.Count - 1] + d1 * 0.30f + Vector3.down * 0.17f };
            return Dan2Sweep.RoundCorners(s0.Concat(dense).Concat(e0).ToList(), 0.09f, 3);
        }
        public static List<Vector3> RailCore(RailLine rl, bool lite) => Dan2Sweep.RoundCorners(Dense(rl, lite), 0.09f, 3);

        // ================= 屋根の柱 =================
        /// <summary>★屋根の柱の x：両端（端から 0.35）と、通り抜けの両わき（中心から ±1.95）を決め、その間を 4.25m 以下で等分（試しの区画は 6本で同じ位置）。</summary>
        public static List<double> PostXs(Layout L)
        {
            var fixedX = new List<double> { L.X0 + 0.35 }; foreach (var p in L.Passes) { double c = (p.x0 + p.x1) / 2; fixedX.Add(c - 1.95); fixedX.Add(c + 1.95); } fixedX.Add(L.XE - 0.35);
            var o = new List<double>();
            for (int i = 0; i < fixedX.Count; i++)
            {
                o.Add(fixedX[i]); if (i + 1 >= fixedX.Count) break;
                double a = fixedX[i], b = fixedX[i + 1]; if (b - a < 4.0) continue; // 通り抜けの両わきの間（3.9m）は、間に立てない
                int n = Math.Max(1, (int)Math.Ceiling((b - a) / 4.25)); for (int k = 1; k < n; k++) o.Add(a + (b - a) * k / n);
            }
            return o;
        }

        // ================= 置く =================
        public sealed class Info { public int bodyTris, seatNearTris, seatFarTris, railTris, roofTris, pathTris, benches, posts, railPosts; public float lodSwitch, lodSize, lodSwitchM; public List<string> groups = new List<string>(); }
        public static Info Last = new Info();
        static MeshRenderer Obj(Transform parent, string name, Mesh mesh, Material[] mats, bool shadows = true)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false); go.AddComponent<MeshFilter>().sharedMesh = mesh; var r = go.AddComponent<MeshRenderer>(); r.sharedMaterials = mats;
            r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off; return r;
        }
        static MeshRenderer Save(Transform parent, string name, SB sb, string file, bool shadows = true) => Obj(parent, name, sb.Save($"{SeasideBuilder.Folder}/{file}"), sb.UsedMats, shadows);
        /// <summary>★遠くの形へ：椅子の脚（5cm）が、縦 720画素・縦の画角 30°で 1画素になる距離（約 67m）。プロジェクトの LOD bias（2）を入れて、割合を決める（その4b：bias の分、割合を大きくする）。</summary>
        public const double LodLegM = 0.05, LodScreenH = 720, LodFov = 30;
        public static double LodDistance => LodLegM * LodScreenH / (2 * Math.Tan(LodFov * Math.PI / 360));

        public static string Build(Layout L, Transform parent)
        {
            var info = new Info(); Last = info; var log = new List<string>();
            if (kit == null || conc == null || paving == null || Parts.Any(p => Proto(p) == null)) return "スタンド：原型か材質が足りない（ImportKit を先に）";
            if (L.detail && (kitD == null || concD == null || PartsD.Any(p => Proto(p) == null))) return "スタンド：描き込みの版の原型か材質が足りない";
            D = L.detail; try { return BuildIn(L, parent, info, log); } finally { D = false; }
        }
        static string BuildIn(Layout L, Transform parent, Info info, List<string> log)
        {
            var kit = D ? kitD : Dan2Stand.kit; var conc = D ? concD : Dan2Stand.conc;
            foreach (var t in parent.Cast<Transform>().Where(t => t.name == L.root).ToList()) Object.DestroyImmediate(t.gameObject);
            var root = new GameObject(L.root).transform; root.SetParent(parent, false);
            var bench = Proto(D ? "StandBench4D" : L.lite ? "StandBench4L" : "StandBench4"); var foot = Proto(D ? "StandRailFootD" : L.lite ? "StandRailFootL" : "StandRailFoot");
            string sfx = D ? "D" : ""; var postBase = Proto("StandPostBase" + sfx); var joint = Proto("StandBeamJoint" + sfx); var eave = Proto("StandEave" + sfx);
            var rails = Rails(L); var postXs = PostXs(L); info.posts = postXs.Count;
            double bias = L.lite ? QualitySettings.lodBias : 1.0;
            for (int g = 0; g < L.groups.Count; g++)
            {
                if (L.only >= 0 && g != L.only) continue;
                var (gx0, gx1) = L.GroupRange(g); var secs = L.groups[g];
                string gname = string.Join("・", secs.Select(s => (s + 1).ToString()));
                var groot = new GameObject($"区画 {gname}（{string.Join("／", secs.Select(s => L.secNames[s]))}。x {gx0:F2}〜{gx1:F2}）").transform; groot.SetParent(root, false);
                string tag = L.groups.Count == 2 && !L.lite ? (g == 0 ? "A" : "B") : (g + 1).ToString();
                // ---- 段と通路 ----
                var body = new SB(); int kc = body.Key(conc);
                var mine = L.pieces.Where(p => secs.Contains(p.sec)).ToList();
                // となりの種類が同じ物を、1つの列にまとめる（段の端・椅子の区画）
                int i0 = 0;
                while (i0 < mine.Count)
                {
                    var k = KindOf(mine[i0].kind); int i1 = i0; while (i1 + 1 < mine.Count && KindOf(mine[i1 + 1].kind) == k && k != Kind.Pass) i1++;
                    double phase = D ? mine.Skip(i0).Take(i1 - i0 + 1).Where(p => p.kind == Seg.Benches).Select(p => p.x0).DefaultIfEmpty(mine[i0].x0).First() : 0; // 描き込みの版：椅子の脚の位置に、絵を合わせる
                    double x0 = mine[i0].x0, x1 = mine[i1].x1;
                    if (k == Kind.Pass) { TopF(body, kc, x0, x1, Back, Front, HS, (x, z) => CUv(z, 1 + (x - x0) * 32, AISLE)); ZF(body, kc, x0, x1, Back, 0, HS, -1f, VertUv); }
                    else Column(body, kc, x0, x1, k, KindAt(L, x0 - 1e-3) == Kind.None ? Kind.None : KindAt(L, x0 - 0.01), KindAt(L, x1 + 0.01), phase);
                    i0 = i1 + 1;
                }
                double an = AisleNorth;
                TopF(body, kc, gx0, gx1, Front, an, HS, (x, z) => CUv(x, (an - z) * 32, AISLE)); ZF(body, kc, gx0, gx1, an, 0, HS, 1f, VertUv);
                if (Math.Abs(gx0 - L.X0) < 1e-6) XF(body, kc, gx0, Front, an, 0, HS, -1f, VertUv);
                if (Math.Abs(gx1 - L.XE) < 1e-6) XF(body, kc, gx1, Front, an, 0, HS, 1f, VertUv);
                Save(groot, $"段と通路（コンクリート。区画 {gname}）", body, $"{L.file}_Body{tag}_Mesh.asset"); info.bodyTris += body.Tris;
                // ---- 椅子（近く＝1組ずつ・遠く＝1列ずつ） ----
                var near = new SB(); int kk = near.Key(kit); var far = new SB(); int kf = far.Key(kit);
                var bs = Benches(L).Where(b => secs.Contains(b.sec)).ToList();
                foreach (var b in bs) near.Proto(kk, bench, At(b.x, Level(b.tier), BenchZ(b.tier)));
                foreach (var p in mine.Where(p => p.kind == Seg.Benches)) for (int t = 1; t <= Tiers; t++) FarRow(far, kf, p.x0 + 1.0 - BenchW / 2, p.x0 + 1.0 + Pitch * (p.n - 1) + BenchW / 2, t);
                if (bs.Count > 0)
                {
                    var seats = new GameObject($"椅子（区画 {gname}。近く＝1組ずつ・遠く＝1列）").transform; seats.SetParent(groot, false);
                    var rn = Save(seats, "椅子（近くの形）", near, $"{L.file}_Seats{tag}Near_Mesh.asset"); var rf = Save(seats, "椅子（遠くの形）", far, $"{L.file}_Seats{tag}Far_Mesh.asset");
                    var lg = seats.gameObject.AddComponent<LODGroup>(); lg.fadeMode = LODFadeMode.None;
                    lg.SetLODs(new[] { new LOD(0.5f, new Renderer[] { rn }), new LOD(0.0f, new Renderer[] { rf }) }); lg.RecalculateBounds();
                    float size = lg.size; double rel = size / U / (2 * LodDistance * Math.Tan(LodFov * Math.PI / 360)) * bias;
                    lg.SetLODs(new[] { new LOD((float)rel, new Renderer[] { rn }), new LOD(0.0001f, new Renderer[] { rf }) });
                    info.lodSwitch = (float)rel; info.lodSize = size / U; info.lodSwitchM = (float)(size / U / (2 * rel * Math.Tan(LodFov * Math.PI / 360)) * QualitySettings.lodBias);
                }
                info.seatNearTris += near.Tris; info.seatFarTris += far.Tris; info.benches += bs.Count;
                // ---- 手すりと屋根（同じ材質。1つの物） ----
                var rr = new SB(); int kr = rr.Key(kit); int railBefore = 0;
                foreach (var rl in rails.Where(r => r.xMid >= gx0 - 1e-6 && r.xMid < gx1 + 1e-6))
                {
                    var path = RailPath(rl, L.lite);
                    Dan2Sweep.Sweep(rr, Dan2Sweep.Circle((float)RailR, L.lite ? 8 : 10), true, path, FlatStyle(kr, STEEL, 2), p => W(p.x, p.y, p.z), true, true, new Dan2Sweep.EdgeStyle { key = kr, chart = CellChart(STEEL, 2), dotsPerM = 0.5 });
                    var mid = RailCore(rl, L.lite).Select(p => new Vector3(p.x, p.y - (float)MidDrop, p.z)).ToList();
                    Dan2Sweep.Sweep(rr, Dan2Sweep.Circle((float)MidR, L.lite ? 6 : 8), true, mid, FlatStyle(kr, STEEL, 2), p => W(p.x, p.y, p.z), true, true, new Dan2Sweep.EdgeStyle { key = kr, chart = CellChart(STEEL, 2), dotsPerM = 0.5 });
                    foreach (var p in rl.posts)
                    {
                        double f = Floor(L, p.x, p.y), t = rl.top(p.x, p.y);
                        rr.Proto(kr, foot, At(p.x, f, p.y));
                        Dan2Sweep.Sweep(rr, Dan2Sweep.Circle((float)RailPostR(L), L.lite ? 6 : 8), true, new List<Vector3> { new Vector3(p.x, (float)(f + FootTop - 0.01), p.y), new Vector3(p.x, (float)t, p.y) }, FlatStyle(kr, STEEL, 2), q => W(q.x, q.y, q.z), false, false);
                        info.railPosts++;
                    }
                    if (D) Sleeves(rr, kr, rl);
                }
                railBefore = rr.Tris; info.railTris += railBefore;
                Roof(L, rr, kr, g, gx0, gx1, postXs, postBase, joint, eave);
                info.roofTris += rr.Tris - railBefore;
                Save(groot, $"手すりと屋根（区画 {gname}）", rr, $"{L.file}_RailRoof{tag}_Mesh.asset");
                info.groups.Add($"区画 {gname}：x {gx0:F2}〜{gx1:F2}・段と通路 {body.Tris}・椅子 近く {near.Tris}／遠く {far.Tris}・手すりと屋根 {rr.Tris}");
            }
            // ---- 裏の道 ----
            info.pathTris = D ? 0 : BuildPaths(L, root); // 裏の道は、全体（今の版）のほうにだけ置く
            log.Add($"スタンド（{L.label}）：x {L.X0:F2}〜{L.XE:F2}（{L.XE - L.X0:F2}m）・z {Back:F2}〜{AisleNorth:F2}。区画 {L.secNames.Count}（まとまり {L.groups.Count}）、通り抜け {string.Join("・", L.Passes.Select(p => ((p.x0 + p.x1) / 2).ToString("F2")))}、椅子 {info.benches} 組、屋根の柱 {info.posts}、手すりの柱 {info.railPosts}。" +
                    $"三角形：段と通路 {info.bodyTris}・椅子（近く）{info.seatNearTris}・（遠く）{info.seatFarTris}・手すり {info.railTris}・屋根 {info.roofTris}・道 {info.pathTris}。" +
                    $"遠くの形へ：割合 {info.lodSwitch:F4}（大きさ {info.lodSize:F1}m。LOD bias {QualitySettings.lodBias} を入れて {info.lodSwitchM:F1}m で切り替わる）\n  " + string.Join("\n  ", info.groups));
            return string.Join("\n", log);
        }

        /// <summary>手すりのつなぎ（描き込みの版）：柱の上で、上の管と中の管に、短い太い管（長さ 9cm）をはめる。</summary>
        static void Sleeves(SB rr, int kr, RailLine rl)
        {
            foreach (var p in rl.posts)
            {
                var d = Vector2.zero; float best = 1e9f; for (int i = 0; i + 1 < rl.plan.Count; i++) { var a = rl.plan[i]; var b = rl.plan[i + 1]; float t = Mathf.Clamp01(Vector2.Dot(p - a, b - a) / (b - a).sqrMagnitude), e = (a + (b - a) * t - p).magnitude; if (e < best - 1e-4f) { best = e; d = (b - a).normalized; } }
                if (rl.plan.Any(q => (q - p).magnitude < 0.12f)) continue; // 角と端は、管が曲がる・返しがあるので付けない
                foreach (var (drop, rad) in new[] { (0.0, RailR + 0.007), (MidDrop, MidR + 0.007) })
                {
                    Vector3 P(float o) { var q = p + d * o; return new Vector3(q.x, (float)(rl.top(q.x, q.y) - drop), q.y); }
                    Dan2Sweep.Sweep(rr, Dan2Sweep.Circle((float)rad, 6), true, new List<Vector3> { P(-0.045f), P(0.045f) }, FlatStyle(kr, STEEL, drop == 0 ? 3 : 2), q => W(q.x, q.y, q.z), true, true, new Dan2Sweep.EdgeStyle { key = kr, chart = CellChart(STEEL, 1), dotsPerM = 0.5 });
                }
            }
        }

        /// <summary>屋根（まとまり g の分）：柱・梁・柱の上の横の梁・屋根の板・軒の先。板はまとまりの境で切る。柱・梁・軒は、中心のある まとまりに入れる。</summary>
        static void Roof(Layout L, SB rf2, int kR, int g, double gx0, double gx1, List<double> postXs, Mesh postBase, Mesh joint, Mesh eave)
        {
            bool first = g == 0, last = g == L.groups.Count - 1; bool In(double x) => (x >= gx0 - 1e-6 || first) && (x < gx1 - 1e-6 || last);
            void Box(double x0, double x1, double h0, double h1, double z0, double z1, int f, int b, bool bottom = true, (int x, int y, int w, int h) strip = default)
            {
                var c = new[] { W(x0, h0, z0), W(x1, h0, z0), W(x1, h1, z0), W(x0, h1, z0), W(x0, h0, z1), W(x1, h0, z1), W(x1, h1, z1), W(x0, h1, z1) };
                void F(int a, int bb, int cc, int d, Vector3 nn)
                {
                    if (D && strip.w > 0)
                    { // 帯の絵：長い辺の向きに 1m＝64ドット、短い辺は帯の幅に合わせる
                        var q = new[] { c[a], c[bb], c[cc], c[d] }; bool vert = strip == PostZn || strip == TrimZn; float Lu(Vector3 v) => vert ? v.y : v.x; float Lv(Vector3 v) => vert ? (Mathf.Abs(nn.x) > 0.5f ? v.z : v.x) : Mathf.Abs(nn.y) > 0.5f ? v.z : v.y; float u0 = q.Min(Lu), v0 = q.Min(Lv), v1 = q.Max(Lv); var sz = !vert && nn.y < -0.5f ? BottomZn : strip;
                        if (v1 - v0 > 1e-5f && q.Max(Lu) - u0 > 1e-5f && (vert ? Mathf.Abs(nn.y) : Mathf.Abs(nn.x)) < 0.5f) { var uq = q.Select(v => Zuv(sz, Math.Min(sz.w - 0.1, (Lu(v) - u0) / U * 64 + 0.05), (Lv(v) - v0) / (v1 - v0) * sz.h)).ToArray(); rf2.Quad(kR, q[0], q[1], q[2], q[3], nn, uq[0], uq[1], uq[2], uq[3]); return; }
                    }
                    var uv = Cell(f, ShadeBy(b, nn)); rf2.Quad(kR, c[a], c[bb], c[cc], c[d], nn, uv, uv, uv, uv);
                }
                F(0, 1, 2, 3, new Vector3(0, 0, -1)); F(5, 4, 7, 6, new Vector3(0, 0, 1)); F(4, 0, 3, 7, new Vector3(-1, 0, 0)); F(1, 5, 6, 2, new Vector3(1, 0, 0)); F(3, 2, 6, 7, new Vector3(0, 1, 0)); if (bottom) F(4, 5, 1, 0, new Vector3(0, -1, 0));
            }
            void Beam(double x)
            {
                double xa = x - BeamW / 2, xb = x + BeamW / 2; var zs = new[] { RoofBack + 0.05, PostZ - PostS / 2, PostZ + PostS / 2, RoofFront - 0.05 };
                double D_(double z) => z <= PostZ - PostS / 2 ? BeamDBack + (BeamD0 - BeamDBack) * (z - zs[0]) / (zs[1] - zs[0]) : z <= PostZ + PostS / 2 ? BeamD0 : BeamD0 + (BeamDFront - BeamD0) * (z - zs[2]) / (zs[3] - zs[2]);
                for (int i = 0; i + 1 < zs.Length; i++)
                {
                    double za = zs[i], zb = zs[i + 1]; double ta = RoofUnder(za), tb = RoofUnder(zb), ba = ta - D_(za), bb = tb - D_(zb);
                    var s0 = Cell(STEEL, 2); var s1 = Cell(STEEL, 1);
                    Vector2 a0 = s0, a1 = s0, a2 = s0, a3 = s0; if (D) { a0 = Zuv(BeamZn, (za - zs[0]) * 64, 0); a1 = Zuv(BeamZn, (zb - zs[0]) * 64, 0); a2 = Zuv(BeamZn, (zb - zs[0]) * 64, BeamZn.h); a3 = Zuv(BeamZn, (za - zs[0]) * 64, BeamZn.h); }
                    rf2.Quad(kR, W(xa, ba, za), W(xa, bb, zb), W(xa, tb, zb), W(xa, ta, za), Vector3.left, a0, a1, a2, a3);
                    rf2.Quad(kR, W(xb, ba, za), W(xb, ta, za), W(xb, tb, zb), W(xb, bb, zb), Vector3.right, a0, a3, a2, a1);
                    var dn = Vector3.Cross(W(xb, bb, zb) - W(xa, ba, za), W(xa, bb, zb) - W(xa, ba, za)).normalized; if (dn.y > 0) dn = -dn;
                    if (i != 1) { if (D) { double q0 = (za - zs[0]) * 64, q1 = (zb - zs[0]) * 64; rf2.Quad(kR, W(xa, ba, za), W(xb, ba, za), W(xb, bb, zb), W(xa, bb, zb), dn, Zuv(BottomZn, q0, 0), Zuv(BottomZn, q0, 8), Zuv(BottomZn, q1, 8), Zuv(BottomZn, q1, 0)); } else rf2.Quad(kR, W(xa, ba, za), W(xb, ba, za), W(xb, bb, zb), W(xa, bb, zb), dn, s1, s1, s1, s1); }
                }
                if (D)
                    foreach (double zc in new[] { zs[2] + (zs[3] - zs[2]) * 0.36, zs[2] + (zs[3] - zs[2]) * 0.74 })
                    { // 梁の継ぎ目の板（両側。0.36m、厚さ 1.2cm。ボルトは絵）
                        double za = zc - 0.18, zb = zc + 0.18; double H0(double z) => RoofUnder(z) - D_(z) + 0.02; double H1(double z) => RoofUnder(z) - 0.03;
                        foreach (int sg in new[] { -1, 1 })
                        {
                            double xi = x + sg * BeamW / 2, xo = xi + sg * 0.012; var nn = sg < 0 ? Vector3.left : Vector3.right; var dk = Cell(STEEL, 1); var lt = Cell(STEEL, 3);
                            rf2.Quad(kR, W(xo, H0(za), za), W(xo, H0(zb), zb), W(xo, H1(zb), zb), W(xo, H1(za), za), nn, Zuv(SpliceZn, 0, 0), Zuv(SpliceZn, 23, 0), Zuv(SpliceZn, 23, 16), Zuv(SpliceZn, 0, 16));
                            rf2.Quad(kR, W(xi, H0(za), za), W(xo, H0(za), za), W(xo, H1(za), za), W(xi, H1(za), za), Vector3.back, dk, dk, dk, dk); rf2.Quad(kR, W(xi, H0(zb), zb), W(xo, H0(zb), zb), W(xo, H1(zb), zb), W(xi, H1(zb), zb), Vector3.forward, dk, dk, dk, dk);
                            rf2.Quad(kR, W(xi, H1(za), za), W(xo, H1(za), za), W(xo, H1(zb), zb), W(xi, H1(zb), zb), Vector3.up, lt, lt, lt, lt); rf2.Quad(kR, W(xi, H0(za), za), W(xo, H0(za), za), W(xo, H0(zb), zb), W(xi, H0(zb), zb), Vector3.down, dk, dk, dk, dk);
                        }
                    }
                var e0 = Cell(STEEL, 2);
                rf2.Quad(kR, W(xa, RoofUnder(zs[0]) - D_(zs[0]), zs[0]), W(xb, RoofUnder(zs[0]) - D_(zs[0]), zs[0]), W(xb, RoofUnder(zs[0]), zs[0]), W(xa, RoofUnder(zs[0]), zs[0]), Vector3.back, e0, e0, e0, e0);
                rf2.Quad(kR, W(xa, RoofUnder(zs[3]) - D_(zs[3]), zs[3]), W(xa, RoofUnder(zs[3]), zs[3]), W(xb, RoofUnder(zs[3]), zs[3]), W(xb, RoofUnder(zs[3]) - D_(zs[3]), zs[3]), Vector3.forward, e0, e0, e0, e0);
            }
            foreach (var x in postXs.Where(In))
            {
                double topAt = RoofUnder(PostZ) - BeamD0;
                Box(x - PostS / 2, x + PostS / 2, 0.025, topAt, PostZ - PostS / 2, PostZ + PostS / 2, STEEL, 2, false, PostZn); if (D) rf2.Proto(kR, Proto("StandPostHeadD"), At(x, topAt, PostZ));
                rf2.Proto(kR, postBase, At(x, 0, PostZ));
                Beam(x);
                rf2.Proto(kR, joint, At(x, RoofUnder(PostZ + PostS / 2), PostZ + PostS / 2));
            }
            if (D) foreach (var p in L.Passes.Where(p => In((p.x0 + p.x1) / 2)))
                { // 入口の縁取り：後ろの面の、通り抜けの両わき（幅 12cm、面から 3cm。通れる幅の外）
                    foreach (var (a, b) in new[] { (p.x0 - 0.12, p.x0), (p.x1, p.x1 + 0.12) }) { Box(a, b, 0, Level(Tiers), Back - 0.032, Back - 0.002, MAROON, 2, true, TrimZn); Box(a - 0.02, b + 0.02, Level(Tiers) - 0.10, Level(Tiers) - 0.02, Back - 0.045, Back - 0.032, IVORY, 2); Box(a - 0.02, b + 0.02, 0, 0.16, Back - 0.045, Back - 0.032, MAROON, 1); }
                }
            var gaps = new List<(double, double)> { (L.RoofX0 + 0.05, postXs[0] - BeamW / 2) }; for (int i = 0; i + 1 < postXs.Count; i++) gaps.Add((postXs[i] + BeamW / 2, postXs[i + 1] - BeamW / 2)); gaps.Add((postXs[postXs.Count - 1] + BeamW / 2, L.RoofX1 - 0.05));
            foreach (var (ga, gb) in gaps.Where(q => In((q.Item1 + q.Item2) / 2))) Box(ga, gb, RoofUnder(PostZ) - EdgeBeamD, RoofUnder(PostZ) - 0.004, PostZ - 0.06, PostZ + 0.06, STEEL, 2, true, EdgeZn);
            {
                double zb = RoofBack, zf = RoofFront, x0 = first ? L.RoofX0 : gx0, x1 = last ? L.RoofX1 : gx1; double ub = RoofUnder(zb), uf = RoofUnder(zf);
                var top = Cell(MAROON, 2); var under = Cell(IVORY, 2); var side = Cell(MAROON, 1);
                var up = Vector3.Cross(W(x1, uf, zf) - W(x0, ub, zb), W(x1, ub, zb) - W(x0, ub, zb)).normalized; if (up.y < 0) up = -up;
                if (D)
                { // 2m ごとに面を分けて、板の継ぎ目の絵をくり返す
                    int k0 = (int)Math.Floor((x0 - L.RoofX0) / 2 + 1e-6);
                    for (int k = k0; L.RoofX0 + 2 * k < x1 - 1e-6; k++)
                    {
                        double c0 = L.RoofX0 + 2 * k, xa = Math.Max(x0, c0), xb = Math.Min(x1, c0 + 2), ua = (xa - c0) * 64, ub2 = (xb - c0) * 64;
                        rf2.Quad(kR, W(xa, ub + DeckT, zb), W(xb, ub + DeckT, zb), W(xb, uf + DeckT, zf), W(xa, uf + DeckT, zf), up, Zuv(RoofTopZ, ua, 0), Zuv(RoofTopZ, ub2, 0), Zuv(RoofTopZ, ub2, 360), Zuv(RoofTopZ, ua, 360));
                        rf2.Quad(kR, W(xa, ub, zb), W(xa, uf, zf), W(xb, uf, zf), W(xb, ub, zb), -up, Zuv(RoofUnderZ, ua, 0), Zuv(RoofUnderZ, ua, 360), Zuv(RoofUnderZ, ub2, 360), Zuv(RoofUnderZ, ub2, 0));
                    }
                }
                else
                {
                rf2.Quad(kR, W(x0, ub + DeckT, zb), W(x1, ub + DeckT, zb), W(x1, uf + DeckT, zf), W(x0, uf + DeckT, zf), up, top, top, top, top);
                rf2.Quad(kR, W(x0, ub, zb), W(x0, uf, zf), W(x1, uf, zf), W(x1, ub, zb), -up, under, under, under, under);
                }
                if (first) rf2.Quad(kR, W(x0, ub, zb), W(x0, ub + DeckT, zb), W(x0, uf + DeckT, zf), W(x0, uf, zf), Vector3.left, side, side, side, side);
                if (last) rf2.Quad(kR, W(x1, ub, zb), W(x1, uf, zf), W(x1, uf + DeckT, zf), W(x1, ub + DeckT, zb), Vector3.right, side, side, side, side);
                // 軒の先：全長を 1m 以下で等分した部品のうち、中心がこのまとまりにある物
                double Lr = L.RoofX1 - L.RoofX0; int n = (int)Math.Ceiling(Lr / 1.0 - 1e-6); double w = Lr / n;
                for (int i = 0; i < n; i++)
                {
                    double xc = L.RoofX0 + w * (i + 0.5); if (!In(xc)) continue;
                    rf2.Proto(kR, eave, At(xc, uf + DeckT, zf, 0f, new Vector3((float)w, 1, 1)));
                    rf2.Proto(kR, eave, At(xc, ub + DeckT, zb, 180f, new Vector3((float)w, 1, 1)));
                }
            }
        }

        // ================= 裏の道（敷石の帯。地面＋6.4cm） =================
        /// <summary>★用具庫への道（その4b B-3）：裏の道の西の端（x＝スタンドの西の端）から、幅 2.0 で西へ → 用具庫の東の壁のわきを北へ → 戸の前の舗装（戸 2つの前を、東西に）。</summary>
        public const double EquipHalf = 1.0, EquipNorthX = -68.90, ApronZ0 = -48.02, ApronZ1 = -46.02, ApronX0 = -79.40;
        public static double EquipZ0 => BackPathZ - EquipHalf;
        public static double EquipZ1 => BackPathZ + EquipHalf;
        /// <summary>道の帯の四角（x0, x1, z0, z1, 名前）。平らな所だけ（柵の内は、走路の面との差 0.00m）。</summary>
        public static List<(double x0, double x1, double z0, double z1, string name)> PathRects(Layout L)
        {
            double zS = BackPathZ - BackPathHalf, zN = BackPathZ + BackPathHalf; var o = new List<(double, double, double, double, string)>();
            double west = L.fullPaths ? L.X0 : L.Passes[0].x0;
            o.Add((west, BackPathJoinX, zS, zN, "裏の道（観客の道。幅 3.0）"));
            foreach (var p in L.Passes) o.Add((p.x0, p.x1, zN, Back, $"入口への入り口（通り抜け {(p.x0 + p.x1) / 2:F2}。幅 1.5）"));
            if (L.fullPaths)
            {
                o.Add((EquipNorthX - EquipHalf, west, EquipZ0, EquipZ1, "用具庫への道（西へ。幅 2.0）"));
                o.Add((EquipNorthX - EquipHalf, EquipNorthX + EquipHalf, EquipZ1, ApronZ0, "用具庫への道（北へ。幅 2.0）"));
                o.Add((ApronX0, EquipNorthX + EquipHalf, ApronZ0, ApronZ1, "用具庫の戸の前（幅 2.0）"));
            }
            return o;
        }
        /// <summary>点検の道の線（m）：名前・点・幅。</summary>
        public static List<(string name, List<Vector2> pts, double width)> CheckLines(Layout L)
        {
            var o = new List<(string, List<Vector2>, double)>();
            double west = L.fullPaths ? L.X0 : L.Passes[0].x0;
            o.Add(("スタンドの裏の道（観客の道）", new List<Vector2> { new Vector2((float)west, (float)BackPathZ), new Vector2((float)SouthCornerX, (float)BackPathZ) }, 3.0));
            foreach (var p in L.Passes) { float c = (float)((p.x0 + p.x1) / 2); o.Add(($"スタンドの入口への入り口（{c:F2}）", new List<Vector2> { new Vector2(c, (float)(BackPathZ + BackPathHalf - 0.2)), new Vector2(c, (float)Back) }, PassW)); }
            if (L.fullPaths) o.Add(("用具庫への道", new List<Vector2> { new Vector2((float)west, (float)BackPathZ), new Vector2((float)EquipNorthX, (float)BackPathZ), new Vector2((float)EquipNorthX, (float)((ApronZ0 + ApronZ1) / 2)), new Vector2((float)(StorageDoorX(0) + 0.5), (float)((ApronZ0 + ApronZ1) / 2)) }, 2.0));
            return o;
        }
        /// <summary>道の行き先（点検の「登録した行き先」）：スタンドの通り抜け（入口）と、用具庫の戸。</summary>
        public static List<(string name, Vector2 p)> Destinations(Layout L)
        {
            var o = L.Passes.Select(p => ($"スタンドの入口（{(p.x0 + p.x1) / 2:F2}）", new Vector2((float)((p.x0 + p.x1) / 2), (float)Back))).ToList();
            if (L.fullPaths) for (int i = 0; i < 2; i++) o.Add(($"用具庫と更衣室の戸 {i + 1}", new Vector2((float)StorageDoorX(i), (float)StorageDoorZ)));
            return o;
        }
        /// <summary>道の物の名前：海辺の町の点検が「地面（人の道）」として高さを測るように、今の競技場の道と同じ「人の道」で始める。</summary>
        public const string PathObjName = "人の道（競技場の中。スタンドの裏の道〔観客〕・入口への入り口・用具庫への道。その4b）";
        static int BuildPaths(Layout L, Transform root)
        {
            var mb = new SeasideGround.MB(); double hp = HS;
            Vector3 Pp(double x, double z) => W(x, Dan2NorthLink.Nat(x, z) + hp, z);
            foreach (var (x0, x1, z0, z1, _) in PathRects(L))
            {
                double za = Math.Min(z0, z1), zb = Math.Max(z0, z1);
                for (double x = x0; x < x1 - 1e-6; x += 4.0) { double xb = Math.Min(x1, x + 4.0); mb.Quad(paving, Pp(x, za), Pp(x, zb), Pp(xb, zb), Pp(xb, za)); }
            }
            // 角の埋め（今の道の曲がりの扇〔中心 (16, −52.32)・半径 1.5・16角〕の北西の 4分の 1 と、x 14.5 の縁の間）
            double zN = BackPathZ + BackPathHalf; var cK = new Vector2((float)BackPathJoinX, (float)zN);
            for (int i = 4; i < 8; i++)
            {
                double a0 = i * Math.PI * 2 / 16, a1 = (i + 1) * Math.PI * 2 / 16;
                var q0 = new Vector2((float)(SouthCornerX + Math.Cos(a0) * BackPathHalf), (float)(BackPathZ + Math.Sin(a0) * BackPathHalf)); var q1 = new Vector2((float)(SouthCornerX + Math.Cos(a1) * BackPathHalf), (float)(BackPathZ + Math.Sin(a1) * BackPathHalf));
                mb.Quad(paving, Pp(cK.x, cK.y), Pp(q1.x, q1.y), Pp(q0.x, q0.y), Pp(q0.x, q0.y));
            }
            var pathAsset = $"{SeasideBuilder.Folder}/{L.file}_BackPath_Mesh.asset"; if (AssetDatabase.LoadAssetAtPath<Mesh>(pathAsset) != null) AssetDatabase.DeleteAsset(pathAsset);
            mb.Save(root, L.fullPaths ? PathObjName : "裏の通路（競技場の道・南の西への延長。敷石の帯）", pathAsset);
            return mb.Tris;
        }

        // ================= 動かす物（その4b B-2） =================
        /// <summary>★用具庫と更衣室の新しい原点（案2：南西の角。x −81.6〜−70.0・z −54.0〜−48.0。向き 180 のまま＝戸は北）。前の原点 (54.00, −50.68) からの形の範囲（x ±5.82、z −2.86〜+3.12）で決めた。</summary>
        public static readonly Vector2 StorageM = new Vector2(-75.80f, -51.14f);
        /// <summary>戸（2つ。北の面）の中心 x（前の原点からのずれ −2.5・+3.0 を、新しい原点に足した）と、戸の面の z。</summary>
        public static double StorageDoorX(int i) => StorageM.x + (i == 0 ? -2.5 : 3.0);
        public static double StorageDoorZ => StorageM.y + (-48.81 + 50.68);
        /// <summary>★積んだハードル 2つ：用具庫の西の戸の、さらに西（戸の前の舗装の北）。向き 90 のまま。</summary>
        public static readonly Vector2[] HurdlesM = { new Vector2(-81.00f, -45.20f), new Vector2(-81.00f, -43.90f) };
        /// <summary>★ベンチ 3つ：本部テントの東どなり（テントの東の端 51.9 から 0.8m）。向き 0 のまま（走路の側を向く）。</summary>
        public static readonly Vector2[] BenchesM = { new Vector2(53.46f, -44.00f), new Vector2(55.46f, -44.00f), new Vector2(57.46f, -44.00f) };

        // ================= 見る位置（F9 → N） =================
        static LookView Eye(string name, double ex, double eh, double ez, float yaw, float pitch, float fov = 40f)
        { var rot = Quaternion.Euler(pitch, yaw, 0); var eye = W(ex, eh, ez); return new LookView { name = name, focus = eye + rot * Vector3.forward * 1.0f, yaw = yaw, pitch = pitch, distance = 1.0f, fov = fov }; }
        public const string V1 = "（N）競技場：スタンド 斜め上（入口 −4.51 のまわり。その4b）", V2 = "（N）競技場：スタンド 西の端を真横から（目線。その4b）", V3 = "（N）競技場：スタンド 走路の側から（目線。その4b）",
            V4 = "（N）競技場：スタンド 席から走路とフィニッシュ（目線。その4b）", V5 = "（N）競技場：スタンド 裏から入口 +16（目線。その4b）",
            V6 = "（N）競技場：スタンドの全体（斜め上。その4b）", V7 = "（N）競技場：フィニッシュのまわりと本部テント（その4b）", V8 = "（N）競技場：用具庫と更衣室（南西の角。その4b）";
        public static string[] OldViewNames => new[] { Dan2StandTrial.V1, Dan2StandTrial.V2, Dan2StandTrial.V3, Dan2StandTrial.V4, Dan2StandTrial.V5 };
        public static List<LookView> Views
        {
            get
            {
                var L = Full; var p2 = L.Passes[1]; var p3 = L.Passes[2]; double c2 = (p2.x0 + p2.x1) / 2, c3 = (p3.x0 + p3.x1) / 2;
                return new List<LookView>
                {
                    new LookView { name = V1, focus = W(c2 - 4, 1.2, -47.2), yaw = 150f, pitch = 24f, distance = 8.5f, fov = 30f },
                    Eye(V2, L.X0 - 7.5, 1.5, -47.0, 90f, 4f),
                    Eye(V3, c2 - 3.0, 1.5, -40.2, 188f, 4f),
                    Eye(V4, c2 + 4.5, Level(4) + 1.2, BenchZ(4) + 0.05, 62f, -3f, 45f),
                    Eye(V5, c3, HS + 1.5, -55.0, 0f, 2f),
                    new LookView { name = V6, focus = W((L.X0 + L.XE) / 2, 1.0, -47.0), yaw = 160f, pitch = 26f, distance = 26f, fov = 30f },
                    new LookView { name = V7, focus = W(46.0, 0.8, -42.5), yaw = 140f, pitch = 22f, distance = 7.0f, fov = 30f },
                    new LookView { name = V8, focus = W(-74.0, 1.0, -48.5), yaw = 150f, pitch = 24f, distance = 6.5f, fov = 30f },
                };
            }
        }
        /// <summary>見る位置：その4a の 32〜36番目を、同じ番号のまま全体に合わせて置き換え、3つを最後に足す。フィニッシュのまわり（その1）は、本部テントの新しい場所が入る向きへ。</summary>
        public static string SetViews()
        {
            var views = Object.FindFirstObjectByType<NewTownViews>(); if (views == null) return "位置の切り替え：なし";
            var list = views.views.ToList(); var vs = Views; var changed = new List<string>();
            for (int i = 0; i < 5; i++) { int at = list.FindIndex(x => x.name == OldViewNames[i] || x.name == vs[i].name); if (at >= 0) { list[at] = vs[i]; changed.Add($"{at + 1}"); } else { list.Add(vs[i]); changed.Add($"{list.Count}（足した）"); } }
            for (int i = 5; i < vs.Count; i++) { int at = list.FindIndex(x => x.name == vs[i].name); if (at >= 0) list[at] = vs[i]; else list.Add(vs[i]); changed.Add($"{list.FindIndex(x => x.name == vs[i].name) + 1}（足した）"); }
            int fi = list.FindIndex(x => x.name == Dan2Finish.ViewName); if (fi >= 0) { list[fi] = Dan2Finish.FinishView; changed.Add($"{fi + 1}（フィニッシュのまわり：向きを直した）"); }
            views.views = list.ToArray(); Array.Resize(ref views.targets, views.views.Length);
            var dd = views.defaultDof.Take(views.views.Length).ToList(); while (dd.Count < views.views.Length) dd.Add(PersonDof.なし); views.defaultDof = dd.ToArray();
            EditorUtility.SetDirty(views);
            return "位置の切り替え：" + string.Join("・", changed) + $"（全部で {views.views.Length}）";
        }

        // ================= メニュー =================
        // その4b A で使った（試しの区画を、席の青と新しい面で作り直す）。B で全体に作り直したので、メニューは外した（実行すると、全体と重なるため）
        static void MenuA() { SeasideCompact.On = true; Debug.Log("[PixelCity] " + ApplyTrial()); }
        public static string ApplyTrial()
        {
            SeasideCompact.On = true; SeasidePlan.Prepare(); SeasideGround.BuildField();
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != SeasideBuilder.ScenePath) scene = EditorSceneManager.OpenScene(SeasideBuilder.ScenePath, OpenSceneMode.Single);
            var log = new List<string> { ImportKit() };
            var stadium = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).FirstOrDefault(t => t.name == Dan2Stadium.RootName); if (stadium == null) return "競技場がない";
            // その4a の形のファイル（区画ごとの手すり・屋根 1つ）を消す（新しい作りは、まとまりごとに「手すりと屋根」）
            foreach (var f in new[] { "Dan2_StandTrial_RailA_Mesh.asset", "Dan2_StandTrial_RailB_Mesh.asset", "Dan2_StandTrial_Roof_Mesh.asset" }) { var p = $"{SeasideBuilder.Folder}/{f}"; if (AssetDatabase.LoadAssetAtPath<Mesh>(p) != null) AssetDatabase.DeleteAsset(p); }
            log.Add(Build(Trial, stadium));
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
            return string.Join("\n", log);
        }

        // ================= その4b B：全体を置く・物を動かす =================
        public const string OldStandName = "スタンド（4段・座席・手すり・屋根）";
        [MenuItem("PixelCity/海辺の町（段2）/スタンドの全体と、本部テント・用具庫の移設（その4b B。今の SeasideTown に）")]
        static void MenuB() { SeasideCompact.On = true; Debug.Log("[PixelCity] " + ApplyFull()); }
        public static string ApplyFull()
        {
            SeasideCompact.On = true; SeasidePlan.Prepare(); SeasideGround.BuildField();
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != SeasideBuilder.ScenePath) scene = EditorSceneManager.OpenScene(SeasideBuilder.ScenePath, OpenSceneMode.Single);
            var log = new List<string> { ImportKit() };
            var all = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToList();
            var stadium = all.FirstOrDefault(t => t.name == Dan2Stadium.RootName); if (stadium == null) return "競技場がない";
            // 今のスタンド（x −8〜32）と、試しの区画を消す。その形のファイルも消す
            var gone = all.Where(t => t != null && (t.name == OldStandName || t.name == TrialRoot)).ToList(); foreach (var t in gone) Object.DestroyImmediate(t.gameObject);
            int del = 0; foreach (var guid in AssetDatabase.FindAssets("t:Mesh", new[] { SeasideBuilder.Folder })) { var p = AssetDatabase.GUIDToAssetPath(guid); var fn = Path.GetFileName(p); if (fn == "Dan2_Stand_Mesh.asset" || fn.StartsWith("Dan2_StandTrial_")) { AssetDatabase.DeleteAsset(p); del++; } }
            log.Add($"消した物：{gone.Count}（今のスタンド・試しの区画）、形のファイル {del}");
            log.Add(Build(Full, stadium));
            log.Add(MoveProps(scene));
            log.Add(SetViews());
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
            return string.Join("\n", log);
        }
        /// <summary>海辺の町を始めから作る流れ（Dan2Place）の中で：全体を置き、見る位置を直す（物の移設は Dan2Stadium・Dan2Finish が新しい位置に置く）。</summary>
        public static string PlaceInChain(UnityEngine.SceneManagement.Scene scene) => PlaceFull(scene) + "\n" + PlaceDetail(scene);
        [MenuItem("PixelCity/海辺の町（段2）/描き込み：スタンドの描き込みの版を置く（12-23。今の SeasideTown に）")] static void MenuD() => Debug.Log("[PixelCity] " + ApplyDetail());
        public static string ApplyDetail(int only = -1)
        {
            SeasideCompact.On = true; SeasidePlan.Prepare(); var scene = EditorSceneManager.GetActiveScene(); if (scene.path != SeasideBuilder.ScenePath) throw new InvalidOperationException("SeasideTown を開いてから: " + scene.path);
            string log = ImportKit() + "\n" + PlaceDetail(scene, only); EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets(); return log;
        }
        /// <summary>描き込みの版を、全体（今の版）と同じ所に置き、キー「.」で切り替える（はじめは描き込み）。試し（only）のときは、今の版の同じまとまりだけを替える。</summary>
        public static string PlaceDetail(UnityEngine.SceneManagement.Scene scene, int only = -1)
        {
            var all = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToList(); var full = all.FirstOrDefault(t => t.name == FullRoot); if (full == null) return "スタンドの描き込み：全体がない";
            foreach (var t in all.Where(t => t != null && t.name == KeyRoot).ToList()) Object.DestroyImmediate(t.gameObject);
            string log = Build(FullDetail(only), full.parent); var det = full.parent.Cast<Transform>().First(t => t.name == DetailRoot);
            var now = full.Cast<Transform>().Where(t => t.name.StartsWith("区画 ")).ToList(); foreach (var t in now) t.gameObject.SetActive(true); if (only >= 0) now = new List<Transform> { now[only] };
            var g = new GameObject(KeyRoot); g.transform.SetParent(full.parent, false); var kv = g.AddComponent<KeyVersions>(); kv.title = "スタンド"; kv.key = UnityEngine.InputSystem.Key.Period; kv.keyLabel = "."; kv.labelRow = 222;
            kv.versions = new[] { new KeyVersions.Version { label = "描き込み", show = new[] { det.gameObject } }, new KeyVersions.Version { label = "今", show = now.Select(t => t.gameObject).ToArray() } }; kv.Set(0); EditorUtility.SetDirty(kv); return log;
        }
        static string PlaceFull(UnityEngine.SceneManagement.Scene scene)
        {
            string k = ImportKit();
            var stadium = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).FirstOrDefault(t => t.name == Dan2Stadium.RootName); if (stadium == null) return "スタンド：競技場がない";
            return k + "\n" + Build(Full, stadium) + "\n" + SetViews();
        }
        /// <summary>本部テント（版の親ごと。机・椅子・テントの版 V0〜V4）・用具庫と更衣室・積んだハードル・ベンチ 3つを、新しい場所へ。2回目は動かない（今の位置との差で動かす）。</summary>
        public static string MoveProps(UnityEngine.SceneManagement.Scene scene)
        {
            var all = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToList(); var log = new List<string>();
            string Pm(Vector3 w) { var (x, z) = Dan2NorthLink.Mm(new Vector2(w.x, w.z)); return $"({x:F2},{z:F2})"; }
            // 本部テント
            var hq = all.FirstOrDefault(t => t.name == "本部席（テント・長机・椅子）"); var holder = all.FirstOrDefault(t => t.name == Dan2HqTent.HolderName);
            if (hq != null && holder != null)
            {
                var target = Dan2Finish.HqPos; var d = new Vector3(target.x - hq.position.x, SeasidePlan.Hg(target.x, target.y) - SeasidePlan.Hg(hq.position.x, hq.position.z), target.y - hq.position.z);
                string before = Pm(hq.position); holder.position += d; Undo.ClearUndo(holder);
                var tg = holder.GetComponentInParent<StadiumFinishToggle>(); if (tg != null) { tg.personOnPosition += d; tg.Apply(); EditorUtility.SetDirty(tg); }
                EditorUtility.SetDirty(holder.gameObject); log.Add($"本部テント（版の親ごと）：{before} → {Pm(hq.position)}（{d.x / U:F2}m 東。人物の出る位置も同じだけ）");
            }
            else log.Add("本部テント：見つからない");
            var house = all.FirstOrDefault(t => t.name == "用具庫と更衣室");
            if (house != null) { string b = Pm(house.position); var p = Dan2NorthLink.P2(StorageM.x, StorageM.y); house.SetPositionAndRotation(new Vector3(p.x, Dan2Stadium.Y0, p.y), Quaternion.Euler(0, 180f, 0)); EditorUtility.SetDirty(house.gameObject); log.Add($"用具庫と更衣室：{b} → {Pm(house.position)}（向き 180＝戸は北）"); }
            var hs = all.Where(t => t.name == "ハードル（積んだ物）").OrderBy(t => t.GetSiblingIndex()).ToList();
            for (int i = 0; i < hs.Count && i < HurdlesM.Length; i++) { string b = Pm(hs[i].position); var p = Dan2NorthLink.P2(HurdlesM[i].x, HurdlesM[i].y); hs[i].SetPositionAndRotation(new Vector3(p.x, Dan2Stadium.Y0, p.y), Quaternion.Euler(0, 90f, 0)); EditorUtility.SetDirty(hs[i].gameObject); log.Add($"ハードル {i + 1}：{b} → {Pm(hs[i].position)}"); }
            var bs = all.Where(t => t.name == "ベンチ（スタンドの前）" || t.name == "ベンチ（本部テントのとなり）").OrderBy(t => t.GetSiblingIndex()).ToList();
            for (int i = 0; i < bs.Count && i < BenchesM.Length; i++) { string b = Pm(bs[i].position); var p = Dan2NorthLink.P2(BenchesM[i].x, BenchesM[i].y); bs[i].SetPositionAndRotation(new Vector3(p.x, Dan2Stadium.Y0, p.y), Quaternion.Euler(0, 0f, 0)); bs[i].name = "ベンチ（本部テントのとなり）"; EditorUtility.SetDirty(bs[i].gameObject); log.Add($"ベンチ {i + 1}：{b} → {Pm(bs[i].position)}"); }
            return "動かした物：" + string.Join("、", log);
        }

        // ================= 点検（海辺の町の点検の表に足す。合格は 0） =================
        public static Layout Current(UnityEngine.SceneManagement.Scene scene)
        {
            var names = new HashSet<string>(scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).Select(t => t.name));
            return names.Contains(FullRoot) ? Full : names.Contains(TrialRoot) ? Trial : null;
        }
        /// <summary>
        /// その4a の 7行を、今あるスタンド（全体。なければ試しの区画）に当てる：①椅子のめりこみ・浮き ②どの列にも階段から行けるか ③通り抜け・階段・前の通路の通れる幅 ④頭の上の空き 2.1m
        /// ⑤屋根の柱・手すりの柱の足と面の差 ⑥走路の外の帯 1.0m ⑦裏の道の高さ。その4b：⑧動かした物の重なり ⑨用具庫と柵の間 0.5m。
        /// </summary>
        public static void StandRows(UnityEngine.SceneManagement.Scene scene, List<(string name, int n, string note)> rows)
        {
            var L = Current(scene); if (L == null) { rows.Add(("スタンド：ない", 1, "")); return; }
            StandRows(scene, rows, L, "スタンド：");
            if (!scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).Any(t => t.name == DetailRoot)) { rows.Add(("スタンドの描き込み：ない", 1, "")); return; }
            StandRows(scene, rows, FullDetail(), "スタンドの描き込み："); // 2026-12-23：描き込みの版にも、同じ行を当てる
            var kv = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<KeyVersions>(true)).FirstOrDefault(k => k.name == KeyRoot); int bad = kv == null ? 1 : kv.versions.Sum(v => v.show.Count(g => g == null)) + (kv.versions.Length == 2 && kv.versions[1].show.Length == Full.groups.Count ? 0 : 1);
            rows.Add(("スタンドの描き込み：版の切り替え（ピリオドのキー）の中身がない", bad, kv == null ? "" : "今は「" + kv.Label + "」"));
        }
        static void StandRows(UnityEngine.SceneManagement.Scene scene, List<(string name, int n, string note)> rows, Layout L, string P)
        {
            var all = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToList();
            var root = all.First(t => t.name == L.root);
            var mfs = root.GetComponentsInChildren<MeshFilter>(true).Where(m => m.sharedMesh != null).ToList();
            List<Vector3> VM(MeshFilter m) => m.sharedMesh.vertices.Select(v => m.transform.TransformPoint(v)).Select(w => { var (x, z) = Dan2NorthLink.Mm(new Vector2(w.x, w.z)); return new Vector3((float)x, (float)((w.y - Dan2NorthLink.Y0) / U), (float)z); }).ToList();
            var near = mfs.Where(m => m.name == "椅子（近くの形）").SelectMany(VM).ToList(); var far = mfs.Where(m => m.name == "椅子（遠くの形）").SelectMany(VM).ToList();
            var railRoof = mfs.Where(m => m.name.StartsWith("手すりと屋根")).SelectMany(VM).ToList();
            var path = mfs.Where(m => m.name.StartsWith("裏の") || m.name == PathObjName).SelectMany(VM).ToList(); var body = mfs.Where(m => m.name.StartsWith("段と通路")).SelectMany(VM).ToList();
            string tag = L.detail ? "描き込みの版" : L.lite ? "全体" : "試しの区画";
            // ① めりこみ・浮き
            int sink = near.Concat(far).Count(v => v.y < Floor(L, v.x, v.z) - 0.001); double worstSink = near.Concat(far).Select(v => Floor(L, v.x, v.z) - v.y).DefaultIfEmpty(0).Max();
            int floatN = 0; double worstGap = 0; var benches = Benches(L);
            var nearByCell = near.GroupBy(v => ((int)Math.Floor(v.x / 2.0), (int)Math.Floor(v.z))).ToDictionary(g => g.Key, g => g.ToList());
            foreach (var b in benches)
            {
                var cand = new List<Vector3>(); foreach (var dx in new[] { -1, 0, 1 }) foreach (var dz in new[] { -1, 0, 1 }) if (nearByCell.TryGetValue(((int)Math.Floor(b.x / 2.0) + dx, (int)Math.Floor(BenchZ(b.tier)) + dz), out var l)) cand.AddRange(l);
                var mine = cand.Where(v => Math.Abs(v.x - b.x) < 1.0 && Math.Abs(v.z - BenchZ(b.tier)) < 0.26 && v.y < Level(b.tier) + 0.9 && v.y > Level(b.tier) - 0.3).ToList();
                double gap = mine.Count == 0 ? 1 : mine.Min(v => v.y) - Level(b.tier); worstGap = Math.Max(worstGap, Math.Abs(gap)); if (Math.Abs(gap) > 0.001) floatN++;
            }
            rows.Add((P + "椅子と段の床のめりこみ（頂点が床の下）・浮き（足と床の差 1mm 超）", sink + floatN, $"{tag}：椅子 {benches.Count} 組（近くの頂点 {near.Count}・遠くの頂点 {far.Count}）、めりこみ いちばん {Math.Max(0, worstSink) * 1000:F2}mm、足と床の差 いちばん {worstGap * 1000:F2}mm"));
            // ② どの列にも、階段から行けるか（椅子の区画の、どちらかの端が階段に接し、列の前の足もとと階段の踏む面の差が 1段以内）
            int noAccess = 0, okN = 0; var bad = new List<string>();
            foreach (var p in L.pieces.Where(p => p.kind == Seg.Benches))
                for (int t = 1; t <= Tiers; t++)
                {
                    double zw = (BenchZ(t) + 0.23 + TierFront(t)) / 2; bool ok = false;
                    foreach (var xs in new[] { p.x0 - 0.05, p.x1 + 0.05 }) { if (KindAt(L, xs) != Kind.Stair) continue; if (Math.Abs(Floor(L, xs, zw) - Level(t)) <= StepRise + 1e-6) ok = true; }
                    if (ok) okN++; else { noAccess++; bad.Add($"区画 {p.sec + 1}・{t}段目"); }
                }
            rows.Add((P + "階段から行けない椅子の列", noAccess, $"{tag}：行ける列 {okN}（椅子の区画 {L.pieces.Count(p => p.kind == Seg.Benches)}×{Tiers}段）{(bad.Count > 0 ? "。行けない：" + string.Join("・", bad) : "")}"));
            // ③ 通れる幅：通り抜けごと（P0〜P1）と、そのわきの階段（列の側の縁〜手すりのいちばん内）・前の通路に、頭の高さまでで入る物
            var notes = new List<string>(); int narrow = 0, intr = 0;
            foreach (var ps in L.Passes)
            {
                var sw = L.pieces.First(q => q.kind == Seg.Stair && Math.Abs(q.x1 - ps.x0) < 1e-6); var se = L.pieces.First(q => q.kind == Seg.Stair && Math.Abs(q.x0 - ps.x1) < 1e-6);
                double passMin = PassW, s1 = sw.x1 - sw.x0, s2 = se.x1 - se.x0;
                foreach (var v in railRoof)
                {
                    if (v.z > Back - 1e-4 && v.z < Front + 1e-4 && v.x > ps.x0 + 1e-4 && v.x < ps.x1 - 1e-4 && v.y < HS + 2.1) { intr++; passMin = Math.Min(passMin, Math.Min(v.x - ps.x0, ps.x1 - v.x)); }
                    if (v.z > TierBack(Tiers) && v.z < Front && v.y < Floor(L, v.x, v.z) + 2.1 && v.y > Floor(L, v.x, v.z) - 0.01)
                    {
                        if (v.x >= (sw.x0 + sw.x1) / 2 && v.x <= sw.x1) s1 = Math.Min(s1, v.x - sw.x0);
                        if (v.x >= se.x0 && v.x <= (se.x0 + se.x1) / 2) s2 = Math.Min(s2, se.x1 - v.x);
                    }
                }
                narrow += (passMin < 1.5 - 1e-6 ? 1 : 0) + (s1 < 1.5 - 1e-6 ? 1 : 0) + (s2 < 1.5 - 1e-6 ? 1 : 0);
                notes.Add($"通り抜け {(ps.x0 + ps.x1) / 2:F2}：{passMin:F3}m・西の階段 {s1:F3}・東の階段 {s2:F3}");
            }
            int aisleIn = railRoof.Count(v => v.z > Front + 1e-4 && v.z < AisleNorth - 1e-4 && v.x > L.X0 && v.x < L.XE && v.y < HS + 2.1); intr += aisleIn;
            rows.Add((P + "通り抜け・階段・前の通路の通れる幅が 1.5m より狭い（手すりの返し・足の板を含む）", narrow + intr, $"{tag}：{string.Join("／", notes)}（列の側の縁から、手すりのいちばん内まで）、通り抜けと前の通路の頭の高さまでに入る頂点 {intr}"));
            // ④ 頭の上の空き（0.25m ごとに真上へ）
            var tmp = new List<GameObject>();
            foreach (var m in mfs.Where(m => m.name.StartsWith("手すりと屋根"))) { var go = new GameObject("tmp_stand") { hideFlags = HideFlags.HideAndDontSave }; go.transform.SetPositionAndRotation(m.transform.position, m.transform.rotation); go.transform.localScale = m.transform.lossyScale; go.AddComponent<MeshCollider>().sharedMesh = m.sharedMesh; tmp.Add(go); }
            Physics.SyncTransforms(); double headMin = 99; int lowN = 0, rays = 0; var hits = new RaycastHit[8]; var tmpSet = new HashSet<GameObject>(tmp);
            try
            {
                for (double x = L.X0 + 0.125; x < L.XE && rays < 40000; x += 0.25) for (double z = Back + 0.125; z < AisleNorth; z += 0.25)
                    {
                        double f = Floor(L, x, z); var o = W(x, f + 0.01, z); int n = Physics.RaycastNonAlloc(o, Vector3.up, hits, 3f); rays++;
                        for (int i = 0; i < n; i++)
                        {
                            if (!tmpSet.Contains(hits[i].collider.gameObject)) continue; double cl = (hits[i].point.y - o.y) / U + 0.01;
                            // 手すり（歩く面の縁。高さ 1.05＋管 3cm。人がその下を通らない）は数えない：床から 1.25m より低い当たりは手すり（屋根・梁・つなぎの板は 2m より上）
                            if (cl < 1.25) continue; headMin = Math.Min(headMin, cl); if (cl < 2.1) lowN++;
                        }
                    }
            }
            finally { foreach (var g in tmp) Object.DestroyImmediate(g); }
            rows.Add((P + "歩く面の上 2.1m までに、屋根・梁がある（0.25m ごと）", lowN, $"{tag}：光線 {rays}、いちばん低い空き {headMin:F2}m（床から 1.25m より低い当たり＝手すりは数えない）"));
            // ⑤ 足と面の差
            int feetBad = 0; double feetWorst = 0; int nf = 0;
            foreach (var x in PostXs(L)) { var vs = railRoof.Where(v => Math.Abs(v.x - x) < 0.21 && Math.Abs(v.z - PostZ) < 0.21 && v.y < 0.5).ToList(); double d = vs.Count == 0 ? 1 : Math.Abs(vs.Min(v => v.y) - Dan2NorthLink.Nat(x, PostZ)); nf++; feetWorst = Math.Max(feetWorst, d); if (d > 0.001) feetBad++; }
            foreach (var rl in Rails(L)) foreach (var pp in rl.posts) { double f = Floor(L, pp.x, pp.y); var vs = railRoof.Where(v => Math.Abs(v.x - pp.x) < 0.08 && Math.Abs(v.z - pp.y) < 0.08 && v.y < f + 0.2).ToList(); double d = vs.Count == 0 ? 1 : Math.Abs(vs.Min(v => v.y) - f); nf++; feetWorst = Math.Max(feetWorst, d); if (d > 0.001) feetBad++; }
            rows.Add((P + "屋根の柱・手すりの柱の足と、面の差が 1mm を超える", feetBad, $"{tag}：足 {nf} か所（屋根の柱 {PostXs(L).Count}）、いちばん大きい差 {feetWorst * 1000:F2}mm"));
            // ⑥ 走路の外の帯 1.0m
            double edge = -Dan2Stadium.ROut / U, band = edge - 1.0; var allV = body.Concat(near).Concat(far).Concat(railRoof).Concat(path).ToList();
            int inBand = allV.Count(v => v.z > band && v.x > -Dan2Stadium.HalfS / U - 1 && v.x < Dan2Stadium.HalfS / U + 1); double northMost = allV.Max(v => v.z);
            rows.Add((P + "走路の外の帯 1.0m に物がある", inBand, $"{tag}：いちばん北の頂点 z {northMost:F3}（帯の南の縁 {band:F2}、走路の外の縁 {edge:F2}）"));
            // ⑦ 裏の道の高さ
            int pathBad = path.Count(v => Math.Abs(v.y - (Dan2NorthLink.Nat(v.x, v.z) + HS)) > 0.001); double pathWorst = path.Select(v => Math.Abs(v.y - (Dan2NorthLink.Nat(v.x, v.z) + HS))).DefaultIfEmpty(0).Max();
            if (!L.detail) rows.Add((P + "裏の道の高さが、地面＋6.4cm（競技場の道と同じ）から 1mm を超えてずれる", pathBad, $"{tag}：頂点 {path.Count}、いちばん大きい差 {pathWorst * 1000:F2}mm（勾配 0%）"));
            if (L.lite && !L.detail) MovedRows(scene, rows, all);
        }

        /// <summary>⑧ 動かした物（本部テント・用具庫と更衣室・ハードル 2・ベンチ 3）と、柵・照明の柱・道・走路の外の帯 1.0m の重なり（平面。1cm より深い物）。⑨ 用具庫と柵の間 0.5m 以上。</summary>
        static void MovedRows(UnityEngine.SceneManagement.Scene scene, List<(string name, int n, string note)> rows, List<Transform> all)
        {
            (double x0, double z0, double x1, double z1)? Rect(Transform t)
            {
                var rs = t.GetComponentsInChildren<Renderer>(true); if (rs.Length == 0) return null; var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
                var (x0, z0) = Dan2NorthLink.Mm(new Vector2(b.min.x, b.min.z)); var (x1, z1) = Dan2NorthLink.Mm(new Vector2(b.max.x, b.max.z)); return (x0, z0, x1, z1);
            }
            var moved = new List<(string n, (double x0, double z0, double x1, double z1) r)>();
            void AddM(string label, Transform t) { var r = Rect(t); if (r.HasValue) moved.Add((label, r.Value)); }
            var holder = all.FirstOrDefault(t => t.name == Dan2HqTent.HolderName); if (holder != null) AddM("本部テント", holder);
            var house = all.FirstOrDefault(t => t.name == "用具庫と更衣室"); if (house != null) AddM("用具庫と更衣室", house);
            foreach (var t in all.Where(t => t.name == "ハードル（積んだ物）")) AddM("ハードル", t);
            foreach (var t in all.Where(t => t.name == "ベンチ（本部テントのとなり）")) AddM("ベンチ", t);
            var others = new List<(string n, (double x0, double z0, double x1, double z1) r)>();
            foreach (var t in all.Where(t => t.name == Dan2Stadium.FenceName)) { var r = Rect(t); if (r.HasValue) others.Add(("柵", r.Value)); }
            foreach (var t in all.Where(t => t.name == "照明の柱")) { var r = Rect(t); if (r.HasValue) others.Add(("照明の柱", r.Value)); }
            double Dist((double x0, double z0, double x1, double z1) a, (double x0, double z0, double x1, double z1) b) { double dx = Math.Max(0, Math.Max(a.x0 - b.x1, b.x0 - a.x1)), dz = Math.Max(0, Math.Max(a.z0 - b.z1, b.z0 - a.z1)); double ox = Math.Min(a.x1, b.x1) - Math.Max(a.x0, b.x0), oz = Math.Min(a.z1, b.z1) - Math.Max(a.z0, b.z0); return dx > 0 || dz > 0 ? Math.Sqrt(dx * dx + dz * dz) : -Math.Min(ox, oz); }
            double SegRect(Vector2 a, Vector2 b, (double x0, double z0, double x1, double z1) r)
            {
                double best = double.MaxValue; int k = Math.Max(1, (int)Math.Ceiling((b - a).magnitude / 0.05));
                for (int i = 0; i <= k; i++) { var p = Vector2.Lerp(a, b, i / (float)k); double dx = Math.Max(0, Math.Max(r.x0 - p.x, p.x - r.x1)), dz = Math.Max(0, Math.Max(r.z0 - p.y, p.y - r.z1)); double d = Math.Sqrt(dx * dx + dz * dz); if (d == 0) d = -Math.Min(Math.Min(p.x - r.x0, r.x1 - p.x), Math.Min(p.y - r.z0, r.z1 - p.y)); best = Math.Min(best, d); }
                return best;
            }
            // 走路の外の縁からの距離（直線は z＝±edge、半円は中心 (±HalfS, 0) の半径 edge）
            double edge = Dan2Stadium.ROut / U, hx = Dan2Stadium.HalfS / U;
            double TrackGap((double x0, double z0, double x1, double z1) r)
            {
                double best = double.MaxValue;
                for (double x = r.x0; x <= r.x1 + 1e-6; x += Math.Max(0.05, (r.x1 - r.x0) / 20)) for (double z = r.z0; z <= r.z1 + 1e-6; z += Math.Max(0.05, (r.z1 - r.z0) / 20))
                    { double ax = Math.Max(-hx, Math.Min(hx, x)); double d = Math.Sqrt((x - ax) * (x - ax) + z * z) - edge; best = Math.Min(best, d); }
                return best;
            }
            var lines = Dan2NorthLinkChecks.AllLines(); int hitsN = 0; var notes = new List<string>();
            foreach (var (n, r) in moved)
            {
                double fenceGap = others.Where(o => o.n == "柵").Select(o => Dist(r, o.r)).DefaultIfEmpty(99).Min(), lightGap = others.Where(o => o.n == "照明の柱").Select(o => Dist(r, o.r)).DefaultIfEmpty(99).Min();
                double pathGap = 99; string pathName = "";
                foreach (var l in lines) for (int i = 1; i < l.pts.Count; i++) { double d = SegRect(l.pts[i - 1], l.pts[i], r) - l.width / 2; if (d < pathGap) { pathGap = d; pathName = l.name; } }
                foreach (var (x0, x1, z0, z1, pn) in PathRects(Full)) { double d = Dist(r, (x0, Math.Min(z0, z1), x1, Math.Max(z0, z1))); if (d < pathGap) { pathGap = d; pathName = pn; } }
                double tg = TrackGap(r);
                int h = (fenceGap < -0.01 ? 1 : 0) + (lightGap < -0.01 ? 1 : 0) + (pathGap < -0.01 ? 1 : 0) + (tg < 1.0 - 1e-6 ? 1 : 0); hitsN += h;
                notes.Add($"{n}（x {r.x0:F2}〜{r.x1:F2}・z {r.z0:F2}〜{r.z1:F2}）：柵 {fenceGap:F2}・照明の柱 {lightGap:F2}・道 {pathGap:F2}（{pathName}）・走路の縁 {tg:F2}m");
            }
            rows.Add(("動かした物（本部テント・用具庫・ハードル・ベンチ）と、柵・照明の柱・道の重なり、走路の外の帯 1.0m に入る物", hitsN, string.Join("／", notes)));
            var hr = moved.Where(m => m.n == "用具庫と更衣室").Select(m => m.r).ToList();
            double hf = hr.Count == 0 ? -1 : others.Where(o => o.n == "柵").Select(o => Dist(hr[0], o.r)).DefaultIfEmpty(99).Min();
            rows.Add(("用具庫と更衣室と、柵の間が 0.5m より狭い", hf < 0.5 ? 1 : 0, $"いちばん近い柵まで {hf:F2}m"));
        }
    }
}
