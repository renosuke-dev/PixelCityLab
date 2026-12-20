using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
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
    /// 2026-12-19（指示：Phase 2 陸上競技場 その3c-1 北側のつなぎ。A案寄り）：学校の南の通用門（G2）と、競技場の北の門（G3）を向かい合わせ、階段と折り返しの坂でつなぐ。
    /// 決まり：`Docs/決まり_敷地と道の作り.md`（作る順・数字・点検）、`Docs/決まり_物の作り方.md`（C# と Blender の分け方）。位置と高さの「正」は、このファイルの数字（m。走路の中心から。高さは競技場の地面から）。
    /// - C#（このファイル）：地面・舗装・階段・坂・踊り場・擁壁・土の斜面を、1つの「区切りの格子」で作る。格子の線は、全部の面の縁（門・階段の段・坂・壁）を含むので、
    ///   となりどうしの面は、同じ頂点の並びを使う（面を重ねない・浮かせない）。高さが違う所には、縦の面（壁・段の蹴上げ）を、同じ点から作る。
    ///   まわりの地形とは、地形の格子にそろえた四角の穴（HoleU。SeasideGround.InHole）をあけ、穴の縁は、地形の格子の点と同じ点・同じ高さを使う（縁の帯は、点の数の違う 2本の線を、三角形でつなぐ）。
    /// - 両方：手すり・柵・門。位置と区間は C#。柱・足の金具・継ぎ手・端の返し・柵のパネル・門の柱と扉は、Blender の原型（Pipeline/blender/north_link/north_link_parts.py）。管と棒は C# の Dan2Sweep で押し出す。
    /// - 北の階段の手すり：ChatGPT のスクリプト（stair_kit.py。変えていない）を Blender 5.2.5 で、このファイルが書き出した JSON の数字で動かした RailPair（B）。
    ///   2026-12-20（その3c-2 A。本人の決定）：B に決めた。A（C# だけ）とキー @ の切り替えはなくし、遠くの形（RailPairFar）は置かない（ファイルは残す）。
    /// - 2026-12-20（その3c-2 A）：落ちない柵（坂の間の壁の上・階段の東の土の段の縁）をなくし、坂の内の手すり 2本を、折り返しの内側を回る 1本につないだ。坂の手すりの西の端を x 42.6 にそろえた。
    /// メニュー「PixelCity > 海辺の町（段2） > 北側のつなぎを作る（その3c-1。今の SeasideTown に）」。シーンを保存する。
    /// </summary>
    public static class Dan2NorthLink
    {
        const float U = 0.25f;
        public const string RootName = "北側のつなぎ（競技場その3c-1。2026-12-19）";

        // ================= 設計の数字（m。走路の中心から。高さは競技場の地面から） =================
        public const double GX = 39.9, G3Z = 52.0, G2Z = 61.0, HU = 1.40, HT = 0.70;
        public const int Risers = 9; public const double Going = 0.35, SZ0 = 55.1, SZ1 = 57.9, SX0 = 38.2, SX1 = 41.6, StairClear = 3.0, StairSide = 0.2;
        public static double Rise => HU / Risers;
        /// <summary>連絡の区画の両側の柵の線（x）、設計した面の西の端（x）。</summary>
        public const double ZX0 = 36.9, ZX1 = 61.5, DX0 = 36.9;
        /// <summary>坂（x 42→58）、折り返し（x 58〜61.2。東の 0.2 は手すりの帯）、手すりの帯の幅、坂の通れる幅。</summary>
        public const double RX0 = 42.0, RX1 = 58.0, TX1 = 61.2, Strip = 0.2, RampClear = 2.4;
        /// <summary>下の坂（z 52.1〜54.9）、壁の上（54.9〜55.2）、土の段（55.2〜58.1）、上の坂（58.1〜60.9）。坂は、両側に手すりの帯 0.2 を含む（通れるのは 52.3〜54.7・58.3〜60.7）。</summary>
        public const double LRZ0 = 52.1, LRZ1 = 54.9, WTZ1 = 55.2, URZ0 = 58.1, URZ1 = 60.9;
        /// <summary>★学校の側の、柵に沿った平らな面の東の端（G2 の扉を東へ寄せて止める所）と、その東の土の斜面の幅（今の地面の高さへ。段にしない）。</summary>
        public const double SFX1 = 47.0, SFBlend = 2.0;
        /// <summary>地形の穴（地形の格子 2m にそろえた四角）と、縁の帯の幅（地形の格子 1つ）。</summary>
        public const double HX0 = 32.05, HX1 = 66.05, HZ0 = 41.875, HZ1 = 63.875, Ring = 2.0;
        /// <summary>競技場の中の敷石：門の前（G3 の内）、北の選手の道（南へ、東へ）、集合の場所（★x 45〜51、z 44.5〜49.5）。</summary>
        public static readonly (double x0, double z0, double x1, double z1)[] PavedStadium = { (37.9, 50.0, 41.9, 52.0), (38.4, 47.0, 41.4, 50.0), (41.4, 47.0, 45.0, 50.0), (45.0, 44.5, 51.0, 49.5), (EastX0, HZ0, EastX1, EastZ1), (51.0, EastZ0, EastX1, EastZ1) };
        /// <summary>2026-12-20（その3c-2）：東の選手の道（Dan2WaitArea の帯。東口から走路の外を北へ）が、穴の南の縁（z 41.875）から集合の場所へ入る敷石（x 62.05〜64.05 は地形の格子の線にそろえた。北の z 46.5〜48.5 を西へ、集合の場所の東の縁 x 51 まで）。</summary>
        public const double EastX0 = 62.05, EastX1 = 64.05, EastZ0 = 46.5, EastZ1 = 48.5;
        public const double GAx0 = 45.0, GAz0 = 44.5, GAx1 = 51.0, GAz1 = 49.5;
        /// <summary>門：通れる幅 4.0、柱 0.35 角（中心は門の中心から ±2.175）。</summary>
        public const double GateClear = 4.0, PillarHalf = 0.175, PillarC = GateClear / 2 + 0.22; // ★柱の笠（0.44 角）が、通れる幅に張り出さない位置（柱の内の面は、通れる幅から 4.5cm 外）
        /// <summary>手すり：坂 0.85、落ちない柵 1.10（管の中心の、歩く面からの高さ）、中の棒（坂 0.40。落ちない柵 0.75・0.40）、柱の間 1.8 まで。</summary>
        public const double RailH = 0.85, GuardH = 1.10, PostMax = 1.8;
        /// <summary>学校の柵：高さ 1.80、柱の間 2.0 まで（標準のパネル 1枚）。</summary>
        public const double SchoolPanel = 2.0;

        public static double HLow(double x) => x <= RX0 ? 0 : x >= RX1 ? HT : HT * (x - RX0) / (RX1 - RX0);
        public static double HUp(double x) => x <= RX0 ? HU : x >= RX1 ? HT : HU - HT * (x - RX0) / (RX1 - RX0);
        public static double WestProfile(double z) => z < SZ0 ? 0 : z < SZ1 ? HU * (z - SZ0) / (SZ1 - SZ0) : HU;
        const double WBX0 = 34.05; // 穴の縁の帯の内（西）

        public static Vector2 C => Dan2Stadium.C; public static float Y0 => Dan2Stadium.Y0;
        public static Vector3 W(double x, double h, double z) => new Vector3(C.x + (float)(x * U), Y0 + (float)(h * U), C.y + (float)(z * U));
        public static Vector2 P2(double x, double z) => new Vector2(C.x + (float)(x * U), C.y + (float)(z * U));
        public static (double x, double z) Mm(Vector2 u) => ((u.x - C.x) / U, (u.y - C.y) / U);
        /// <summary>今の地形の高さ（m。競技場の地面から）。</summary>
        public static double Nat(double x, double z) { var p = P2(x, z); return (SeasideGround.TerrainY(p.x, p.y) - Y0) / U; }
        static float Snap(float v) => Mathf.Round(v * 2f) / 2f;
        /// <summary>地形の穴（マス。地形の格子 0.5マスにそろえる）。</summary>
        public static Rect HoleU => Rect.MinMaxRect(Snap(C.x + (float)(HX0 * U)), Snap(C.y + (float)(HZ0 * U)), Snap(C.x + (float)(HX1 * U)), Snap(C.y + (float)(HZ1 * U)));
        /// <summary>★穴の北の、敷石にする地形の格子（m：x 38.05〜42.05、z 63.875〜65.875。地形の格子 2×1。学校の台の縁の坂の上を、校内の道の幹が通る所）。</summary>
        public const double PX0 = 38.05, PX1 = 42.05, PZ1 = 65.875;
        public static Rect PaveCellsU => Rect.MinMaxRect(Snap(C.x + (float)(PX0 * U)), Snap(C.y + (float)(HZ1 * U)), Snap(C.x + (float)(PX1 * U)), Snap(C.y + (float)(PZ1 * U)));
        public static Material PavingMat => paving != null ? paving : (paving = AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/M_C3_Paving.mat"));

        // ================= 形を組む =================
        sealed class GB : Dan2Sweep.ISink
        {
            public readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>(); public readonly List<Vector2> uv = new List<Vector2>();
            public readonly List<Material> mats = new List<Material>(); readonly List<List<int>> tris = new List<List<int>>();
            public int Key(Material m) { int i = mats.IndexOf(m); if (i < 0) { mats.Add(m); tris.Add(new List<int>()); i = mats.Count - 1; } return i; }
            public void Tri(int key, Vector3 a, Vector3 b, Vector3 c, Vector3 nn, Vector2 ua, Vector2 ub, Vector2 uc)
            {
                var cr = Vector3.Cross(b - a, c - a); if (cr.sqrMagnitude < 1e-14f) return; // つぶれた三角形は作らない
                int i0 = v.Count; v.Add(a); v.Add(b); v.Add(c); n.Add(nn); n.Add(nn); n.Add(nn); uv.Add(ua); uv.Add(ub); uv.Add(uc);
                if (Vector3.Dot(cr, nn) >= 0) tris[key].AddRange(new[] { i0, i0 + 1, i0 + 2 }); else tris[key].AddRange(new[] { i0, i0 + 2, i0 + 1 });
            }
            public void Quad(int key, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 nn, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud) { Tri(key, a, b, c, nn, ua, ub, uc); Tri(key, a, c, d, nn, ua, uc, ud); }
            public int Tris => tris.Sum(t => t.Count) / 3;
            public Mesh Save(string path)
            {
                var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path); bool isNew = mesh == null; if (isNew) mesh = new Mesh(); else mesh.Clear();
                mesh.name = Path.GetFileNameWithoutExtension(path); mesh.indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
                mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, uv);
                var used = Enumerable.Range(0, mats.Count).Where(i => tris[i].Count > 0).ToList(); mesh.subMeshCount = used.Count;
                for (int k = 0; k < used.Count; k++) mesh.SetTriangles(tris[used[k]], k);
                mesh.RecalculateBounds();
                if (isNew) AssetDatabase.CreateAsset(mesh, path); else EditorUtility.SetDirty(mesh);
                return mesh;
            }
            public Material[] UsedMats => Enumerable.Range(0, mats.Count).Where(i => tris[i].Count > 0).Select(i => mats[i]).ToArray();
            public void AddProto(int key, Mesh m, Matrix4x4 mx)
            {
                var vs = m.vertices; var ns = m.normals; var us = m.uv; var it = mx.inverse.transpose;
                for (int s = 0; s < m.subMeshCount; s++)
                {
                    var t = m.GetTriangles(s);
                    for (int i = 0; i < t.Length; i += 3)
                    {
                        var a = mx.MultiplyPoint3x4(vs[t[i]]); var b = mx.MultiplyPoint3x4(vs[t[i + 1]]); var c = mx.MultiplyPoint3x4(vs[t[i + 2]]);
                        var nn = it.MultiplyVector(ns[t[i]]).normalized;
                        Tri(key, a, b, c, nn, us[t[i]], us[t[i + 1]], us[t[i + 2]]);
                    }
                }
            }
        }

        static Material lawn, paving, stone, kit; static Vector2 scLawn, scPaving, scStone;
        static Vector2 UvW(Vector3 w, Vector2 sc) => new Vector2(w.x * sc.x, w.z * sc.y);

        // ================= 地面（区切りの格子） =================
        enum K { Natural, Earth, Paved, Stair, WallTop }
        static readonly Func<double, double, double> FNat = Nat, FWB = WestBlend, FSFB = SchoolFlatBlend, F0 = (x, z) => 0, FU = (x, z) => HU, FT = (x, z) => HT, FLow = (x, z) => HLow(x), FUp = (x, z) => HUp(x), FWest = (x, z) => WestProfile(z);
        static double SchoolFlatBlend(double x, double z) { double nn = Nat(SFX1 + SFBlend, z); double t = (x - SFX1) / SFBlend; return HU + (nn - HU) * t; }
        static double WestBlend(double x, double z) { double nn = Nat(WBX0, z); double t = (x - WBX0) / (DX0 - WBX0); return nn + (WestProfile(z) - nn) * t; }
        static bool InR(double x, double z, (double x0, double z0, double x1, double z1) r) => x >= r.x0 && x < r.x1 && z >= r.z0 && z < r.z1;

        /// <summary>格子の 1つの升（中心 x, z）の種類と、高さの式（升の角で使う。段は、升ごとの一定の高さ）。</summary>
        static (K k, Func<double, double, double> h) Classify(double x, double z)
        {
            if (z < G3Z) return PavedStadium.Any(r => InR(x, z, r)) ? (K.Paved, F0) : (K.Natural, FNat);           // 競技場の中（柵の線より南）
            if (x < DX0) return (K.Earth, FWB);                                                            // 区画の西：今の地形から、西の縁の高さへ
            if (x >= TX1) return (K.Natural, FNat);                                                               // 区画の東（折り返しの東の壁より東）
            if (z >= SZ0 && z < SZ1 && x < SX0) return (K.Earth, FWest);                                          // 階段の西の土の斜面
            if (z >= SZ0 && z < SZ1 && x < SX1) { int j = Math.Min(Risers - 2, (int)Math.Floor((z - SZ0) / Going + 1e-9)); double h = (j + 1) * Rise; return (K.Stair, (a, b) => h); } // 段
            if (x < RX0)
            {
                if (z < LRZ1) return (K.Paved, F0);                                                              // 下の平らな所（G3 の前）
                if (z < SZ0) return x < SX1 ? (K.Paved, F0) : (K.WallTop, FUp);
                if (z < SZ1) return z < WTZ1 ? (K.WallTop, FUp) : (K.Earth, FUp);                                 // 階段の東（壁の上・土の段）
                if (z < URZ0) return x < SX1 ? (K.Paved, FU) : (K.Earth, FUp);
                return (K.Paved, FU);                                                                            // 上の平らな所（G2 の前。柵の北の学校の側も）
            }
            if (x < RX1)
            {
                if (z < LRZ0) return (K.Natural, FNat);
                if (z < LRZ1) return (K.Paved, FLow);                                                            // 下の坂
                if (z < WTZ1) return (K.WallTop, FUp);                                                           // 壁の上（笠石）
                if (z < URZ0) return (K.Earth, FUp);                                                             // 坂の間の土の段
                if (z < URZ1) return (K.Paved, FUp);                                                             // 上の坂
                return x < SFX1 ? (K.Paved, FU) : x < SFX1 + SFBlend ? (K.Earth, FSFB) : (K.Natural, FNat);        // 学校の柵に沿った平らな所（扉を止める所）と、その東の土の斜面
            }
            if (z < LRZ0) return (K.Natural, FNat);
            if (z < URZ1) return (K.Paved, FT);                                                                  // 折り返し
            return (K.Natural, FNat);
        }

        static List<double> Breaks(IEnumerable<double> fixedB, double lo, double hi, Func<double, double> step)
        {
            var b = fixedB.Concat(new[] { lo, hi }).Where(v => v >= lo - 1e-9 && v <= hi + 1e-9).OrderBy(v => v).ToList();
            var d = new List<double>(); foreach (var v in b) if (d.Count == 0 || v - d[d.Count - 1] > 1e-6) d.Add(v);
            var o = new List<double>();
            for (int i = 0; i + 1 < d.Count; i++) { double a = d[i], c = d[i + 1]; int k = Math.Max(1, (int)Math.Ceiling((c - a) / step((a + c) * 0.5) - 1e-9)); for (int q = 0; q < k; q++) o.Add(a + (c - a) * q / k); }
            o.Add(d[d.Count - 1]); return o;
        }
        public static List<double> XB => Breaks(new[] { WBX0, DX0, 37.9, SX0, 38.4, 41.4, SX1, 41.9, RX0, 45.0, SFX1, SFX1 + SFBlend, 51.0, EastX0, EastX1, RX1, TX1, HX1 - Ring }, WBX0, HX1 - Ring, m => 2.0);
        public static List<double> ZB => Breaks(new[] { HZ0 + Ring, GAz0, 47.0, EastZ0, EastZ1, GAz1, 50.0, G3Z, LRZ0, LRZ1, SZ0, WTZ1 }.Concat(Enumerable.Range(1, Risers - 2).Select(j => SZ0 + j * Going)).Concat(new[] { SZ1, URZ0, URZ1, G2Z, HZ1 - Ring }), HZ0 + Ring, HZ1 - Ring, m => m > G3Z && m < HZ1 - Ring ? 1.0 : 2.0);

        /// <summary>地面の数（報告と点検に使う）。</summary>
        public sealed class GroundInfo { public int cells, walls, ringTris, tris, unified, maxCluster; public double maxUnify; public List<string> notes = new List<string>(); public Dictionary<string, int> kinds = new Dictionary<string, int>(); }

        static GB BuildGround(GroundInfo info)
        {
            var gb = new GB(); int kL = gb.Key(lawn), kP = gb.Key(paving), kS = gb.Key(stone);
            var xs = XB; var zs = ZB; int nx = xs.Count - 1, nz = zs.Count - 1;
            var kind = new K[nx, nz]; var hc = new double[nx, nz, 4]; var lawnMat = new Material[nx, nz];
            for (int i = 0; i < nx; i++) for (int j = 0; j < nz; j++)
                {
                    double cx = (xs[i] + xs[i + 1]) * 0.5, cz = (zs[j] + zs[j + 1]) * 0.5; var (k, f) = Classify(cx, cz); kind[i, j] = k;
                    hc[i, j, 0] = f(xs[i], zs[j]); hc[i, j, 1] = f(xs[i + 1], zs[j]); hc[i, j, 2] = f(xs[i + 1], zs[j + 1]); hc[i, j, 3] = f(xs[i], zs[j + 1]);
                    var pc = P2(cx, cz); var (ca, cb, share) = SeaTownBuilder.TopTwo(SeasideGround.Weights(pc.x, pc.y)); lawnMat[i, j] = SeaTownBuilder.Mat(ca);
                    if (share >= 0.1f) info.notes.Add($"網点の混ぜ（{share:F2}）を省いた升 ({cx:F1},{cz:F1})");
                    info.kinds[k.ToString()] = info.kinds.TryGetValue(k.ToString(), out var c0) ? c0 + 1 : 1;
                }
            // 頂点の高さをそろえる：同じ頂点で、升ごとの高さの差が 0.1mm より小さければ、1つの値に（設計の面の値を優先）
            int[] ci = { 0, 1, 2, 3 }; (int di, int dj)[] corner = { (0, 0), (1, 0), (1, 1), (0, 1) };
            for (int vi = 0; vi <= nx; vi++) for (int vj = 0; vj <= nz; vj++)
                {
                    var refs = new List<(int i, int j, int c)>();
                    for (int c = 0; c < 4; c++) { int i = vi - corner[c].di, j = vj - corner[c].dj; if (i >= 0 && j >= 0 && i < nx && j < nz) refs.Add((i, j, c)); }
                    refs = refs.OrderBy(r => kind[r.i, r.j] == K.Natural ? 1 : 0).ToList();
                    var done = new bool[refs.Count];
                    for (int a = 0; a < refs.Count; a++)
                    {
                        if (done[a]) continue; double va = hc[refs[a].i, refs[a].j, refs[a].c]; int cl = 1;
                        for (int b = a + 1; b < refs.Count; b++) { if (done[b]) continue; double vb = hc[refs[b].i, refs[b].j, refs[b].c]; if (Math.Abs(vb - va) < 1e-4) { if (vb != va) { info.unified++; info.maxUnify = Math.Max(info.maxUnify, Math.Abs(vb - va)); } hc[refs[b].i, refs[b].j, refs[b].c] = va; done[b] = true; cl++; } }
                        info.maxCluster = Math.Max(info.maxCluster, cl);
                    }
                }
            Vector3 V(int i, int j, double h) => W(xs[i], h, zs[j]);
            // ---- 上の面 ----
            for (int i = 0; i < nx; i++) for (int j = 0; j < nz; j++)
                {
                    var k = kind[i, j]; if (k == K.WallTop) continue; info.cells++;
                    var a = V(i, j, hc[i, j, 0]); var b = V(i + 1, j, hc[i, j, 1]); var c = V(i + 1, j + 1, hc[i, j, 2]); var d = V(i, j + 1, hc[i, j, 3]);
                    int key = k == K.Paved ? kP : k == K.Stair ? kS : gb.Key(lawnMat[i, j]); var sc = k == K.Paved ? scPaving : k == K.Stair ? scStone : scLawn;
                    // 坂の舗装は、斜めの長さで絵の座標を（x の向きに √(1+勾配²) 倍）
                    Vector2 UVp(Vector3 w)
                    {
                        if (k != K.Paved) return UvW(w, sc);
                        double xm = (w.x - C.x) / U; double g = (hc[i, j, 1] - hc[i, j, 0]) / (xs[i + 1] - xs[i]); double s = Math.Sqrt(1 + g * g);
                        double xu = xs[i] + (xm - xs[i]) * s; return new Vector2((C.x + (float)(xu * U)) * sc.x, w.z * sc.y);
                    }
                    var n1 = Vector3.Cross(c - a, b - a).normalized; if (n1.y < 0) n1 = -n1;
                    var n2 = Vector3.Cross(d - a, c - a).normalized; if (n2.y < 0) n2 = -n2;
                    gb.Tri(key, a, c, b, n1, UVp(a), UVp(c), UVp(b)); gb.Tri(key, a, d, c, n2, UVp(a), UVp(d), UVp(c));
                }
            // ---- 縦の面（升と升の境で、高さが違う所）：低い側を向く。高さの大小が途中で入れ替わる所は、そこで分ける ----
            void Wall(Vector3 p, Vector3 q, double aP, double aQ, double bP, double bQ, Vector3 towardB)
            {
                double dP = aP - bP, dQ = aQ - bQ; if (Math.Abs(dP) < 1e-6 && Math.Abs(dQ) < 1e-6) return;
                void Piece(Vector3 p0, Vector3 p1, double t0, double t1, double lo0, double hi0, double lo1, double hi1, Vector3 nrm)
                {
                    var A = new Vector3(p0.x, Y0 + (float)(lo0 * U), p0.z); var B = new Vector3(p1.x, Y0 + (float)(lo1 * U), p1.z); var Cc = new Vector3(p1.x, Y0 + (float)(hi1 * U), p1.z); var D = new Vector3(p0.x, Y0 + (float)(hi0 * U), p0.z);
                    float along0 = Mathf.Abs(towardB.x) > 0.5f ? p0.z : p0.x, along1 = Mathf.Abs(towardB.x) > 0.5f ? p1.z : p1.x;
                    Vector2 UVs(float al, Vector3 w) => new Vector2(al * scStone.x, w.y * scStone.y);
                    gb.Quad(kS, A, B, Cc, D, nrm, UVs(along0, A), UVs(along1, B), UVs(along1, Cc), UVs(along0, D)); info.walls++;
                }
                if (dP * dQ >= 0 || Math.Abs(dP) < 1e-6 || Math.Abs(dQ) < 1e-6)
                {
                    bool aHigh = (dP + dQ) > 0; var nrm = aHigh ? towardB : -towardB;
                    Piece(p, q, 0, 1, Math.Min(aP, bP), Math.Max(aP, bP), Math.Min(aQ, bQ), Math.Max(aQ, bQ), nrm);
                }
                else
                {
                    double t = dP / (dP - dQ); var x = Vector3.Lerp(p, q, (float)t); double hx = aP + (aQ - aP) * t;
                    Piece(p, x, 0, t, Math.Min(aP, bP), Math.Max(aP, bP), hx, hx, dP > 0 ? towardB : -towardB);
                    Piece(x, q, t, 1, hx, hx, Math.Min(aQ, bQ), Math.Max(aQ, bQ), dQ > 0 ? towardB : -towardB);
                }
            }
            for (int i = 1; i < nx; i++) for (int j = 0; j < nz; j++) // x の線（西の升 A、東の升 B）
                    Wall(W(xs[i], 0, zs[j]), W(xs[i], 0, zs[j + 1]), hc[i - 1, j, 1], hc[i - 1, j, 2], hc[i, j, 0], hc[i, j, 3], Vector3.right);
            for (int i = 0; i < nx; i++) for (int j = 1; j < nz; j++) // z の線（南の升 A、北の升 B）
                    Wall(W(xs[i], 0, zs[j]), W(xs[i + 1], 0, zs[j]), hc[i, j - 1, 3], hc[i, j - 1, 2], hc[i, j, 0], hc[i, j, 1], Vector3.forward);
            // ---- 縁の帯：外は地形の格子の点（地形と同じ式・同じ値）、内は格子の縁の点。2本の線を三角形でつなぐ ----
            var hole = HoleU; const float r = 0.5f;
            // 地形の格子の点：区画の原点（24 の倍数）から 0.5 ずつ（地形の作りと同じ足し算）
            float GridX(int k) { int ci0 = Mathf.FloorToInt(hole.xMin / SeasideGround.Chunk); float x0 = ci0 * SeasideGround.Chunk; int i0 = Mathf.RoundToInt((hole.xMin - x0) / r); return x0 + (i0 + k) * r; }
            float GridZ(int k) { int cj0 = Mathf.FloorToInt(hole.yMin / SeasideGround.Chunk); float z0 = cj0 * SeasideGround.Chunk; int j0 = Mathf.RoundToInt((hole.yMin - z0) / r); return z0 + (j0 + k) * r; }
            int nxo = Mathf.RoundToInt(hole.width / r), nzo = Mathf.RoundToInt(hole.height / r);
            Vector3 O(int i, int j) { float x = GridX(i), z = GridZ(j); return new Vector3(x, SeasideGround.TerrainY(x, z), z); }
            // 内の線の点（格子の縁の頂点。高さは、その点に接する升の値）
            Vector3 I(int i, int j)
            {
                int ii = Mathf.Clamp(i, 0, nx - 1), jj = Mathf.Clamp(j, 0, nz - 1); int c = (i == ii ? 0 : 1) + (j == jj ? 0 : 2); // 角：0(i,j) 1(i+1,j) 3(i,j+1) 2(i+1,j+1)
                int cc = c == 0 ? 0 : c == 1 ? 1 : c == 2 ? 3 : 2; return V(i, j, hc[ii, jj, cc]);
            }
            var outerSides = new List<Vector3>[4]; var innerSides = new List<Vector3>[4];
            outerSides[0] = Enumerable.Range(0, nxo + 1).Select(k => O(k, 0)).ToList(); innerSides[0] = Enumerable.Range(0, nx + 1).Select(k => I(k, 0)).ToList();          // 南（西→東）
            outerSides[1] = Enumerable.Range(0, nzo + 1).Select(k => O(nxo, k)).ToList(); innerSides[1] = Enumerable.Range(0, nz + 1).Select(k => I(nx, k)).ToList();      // 東（南→北）
            outerSides[2] = Enumerable.Range(0, nxo + 1).Select(k => O(nxo - k, nzo)).ToList(); innerSides[2] = Enumerable.Range(0, nx + 1).Select(k => I(nx - k, nz)).ToList(); // 北（東→西）
            outerSides[3] = Enumerable.Range(0, nzo + 1).Select(k => O(0, nzo - k)).ToList(); innerSides[3] = Enumerable.Range(0, nz + 1).Select(k => I(0, nz - k)).ToList();   // 西（北→南）
            for (int s = 0; s < 4; s++)
            {
                var o = outerSides[s]; var inn = innerSides[s];
                float T(List<Vector3> l, int k) { float tot = 0, acc = 0; for (int q = 1; q < l.Count; q++) { float d = new Vector2(l[q].x - l[q - 1].x, l[q].z - l[q - 1].z).magnitude; tot += d; if (q <= k) acc += d; } return acc / tot; }
                int a = 0, b = 0;
                while (a < o.Count - 1 || b < inn.Count - 1)
                {
                    bool advO = b >= inn.Count - 1 || (a < o.Count - 1 && T(o, a + 1) <= T(inn, b + 1));
                    Vector3 p0 = o[a], p1 = inn[b], p2 = advO ? o[a + 1] : inn[b + 1];
                    var cen = (p0 + p1 + p2) / 3f; var (cxm, czm) = Mm(new Vector2(cen.x, cen.z));
                    bool pav = (czm > HZ1 - Ring && cxm > PX0 && cxm < PX1) || (czm < HZ0 + Ring && cxm > EastX0 && cxm < EastX1); // 2026-12-20（その3c-2）：南の縁の帯の、東の選手の道の入る所も敷石
                    int key = pav ? kP : kL; var sc = pav ? scPaving : scLawn;
                    var nn = Vector3.Cross(p1 - p0, p2 - p0).normalized; if (nn.y < 0) nn = -nn;
                    gb.Tri(key, p0, p1, p2, nn, UvW(p0, sc), UvW(p1, sc), UvW(p2, sc)); info.ringTris++;
                    if (advO) a++; else b++;
                }
            }
            info.tris = gb.Tris;
            return gb;
        }

        /// <summary>壁の上の笠石（Dan2Sweep で押し出す。幅 0.36・高さ 0.08。下の面なし）。</summary>
        static int Coping(GB gb)
        {
            int kS = gb.Key(stone); double zc = (LRZ1 + WTZ1) * 0.5;
            var path = new List<Vector3> { new Vector3((float)SX1, (float)HUp(SX1), (float)zc), new Vector3((float)RX0, (float)HU, (float)zc), new Vector3((float)RX1, (float)HT, (float)zc) };
            var prof = new List<Vector2> { new Vector2(-0.18f, 0f), new Vector2(-0.18f, 0.08f), new Vector2(0.18f, 0.08f), new Vector2(0.18f, 0f) };
            var st = new Dan2Sweep.EdgeStyle { key = kS, chart = null, dotsPerM = 32, repeatW = stone.GetTexture("_BaseMap").width, repeatH = stone.GetTexture("_BaseMap").height };
            return Dan2Sweep.Sweep(gb, prof, false, path, (e, nrm) => st, p => W(p.x, p.y, p.z), true, true, st);
        }

        // ================= 原型（Blender）・絵・材質 =================
        public const string ModelDir = PixelAssetUtil.ModelFolder + "/Seaside2/NorthLink", TexDir = PixelAssetUtil.TextureFolder + "/Seaside2/NorthLink";
        public const string AtlasFile = "Steps.png", KitMat = "M_Sea2_NorthLinkKit";
        public static readonly string[] PartNames = { "RampPost", "GuardPost", "RailEndReturn", "RailSleeve", "SchoolPost", "SchoolPanel", "GatePillar", "GateDoorSchool", "GateDoorStadium", "RailPair", "RailPairFar" };
        static readonly Dictionary<string, Mesh> protos = new Dictionary<string, Mesh>();
        public static Mesh Proto(string stem) => protos.TryGetValue(stem, out var m) ? m : null;

        public static Material KitMaterial => kit;
        public static string ImportKit()
        {
            var log = new List<string>(); protos.Clear();
            string tp = $"{TexDir}/{AtlasFile}"; if (!File.Exists(tp)) return "絵がない：" + tp;
            AssetDatabase.ImportAsset(tp, ImportAssetOptions.ForceUpdate);
            var ti = (TextureImporter)AssetImporter.GetAtPath(tp);
            ti.textureType = TextureImporterType.Default; ti.sRGBTexture = true; ti.filterMode = FilterMode.Point; ti.mipmapEnabled = true; ti.mipMapBias = -0.5f;
            ti.textureCompression = TextureImporterCompression.Uncompressed; ti.wrapMode = TextureWrapMode.Clamp; ti.npotScale = TextureImporterNPOTScale.None; ti.alphaSource = TextureImporterAlphaSource.None; ti.SaveAndReimport();
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(tp); PixelDensitySettings.Set(tex, 256); AssetDatabase.SaveAssetIfDirty(PixelDensitySettings.Load());
            string mp = $"{PixelAssetUtil.MaterialFolder}/{KitMat}.mat"; var mat = AssetDatabase.LoadAssetAtPath<Material>(mp);
            if (mat == null) { mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = KitMat }; AssetDatabase.CreateAsset(mat, mp); }
            mat.SetTexture("_BaseMap", tex); mat.SetTexture("_MainTex", tex); mat.SetColor("_BaseColor", Color.white); mat.SetColor("_Color", Color.white);
            mat.SetTextureScale("_BaseMap", Vector2.one); mat.SetTextureOffset("_BaseMap", Vector2.zero);
            mat.SetFloat("_Metallic", 0f); mat.SetFloat("_Smoothness", 0.2f); mat.SetFloat("_Surface", 0f); mat.SetFloat("_AlphaClip", 0f);
            mat.SetFloat("_Cull", (float)CullMode.Back); mat.SetFloat("_ReceiveShadows", 1f); mat.SetFloat("_CastShadows", 1f);
            UnityEditor.BaseShaderGUI.SetMaterialKeywords(mat, UnityEditor.Rendering.Universal.ShaderGUI.LitGUI.SetMaterialKeywords); EditorUtility.SetDirty(mat); kit = mat;
            foreach (var stem in PartNames)
            {
                string op = $"{ModelDir}/{stem}.obj"; if (!File.Exists(op)) { log.Add($"{stem}：なし"); continue; }
                AssetDatabase.ImportAsset(op, ImportAssetOptions.ForceUpdate);
                var mi = (ModelImporter)AssetImporter.GetAtPath(op);
                mi.globalScale = U; mi.useFileScale = true; mi.importNormals = ModelImporterNormals.Import;
                mi.importAnimation = false; mi.importCameras = false; mi.importLights = false; mi.importBlendShapes = false;
                mi.isReadable = true; mi.optimizeMeshPolygons = false; mi.optimizeMeshVertices = false; mi.meshCompression = ModelImporterMeshCompression.Off;
                mi.materialImportMode = ModelImporterMaterialImportMode.None; mi.SaveAndReimport();
                var mesh = AssetDatabase.LoadAllAssetsAtPath(op).OfType<Mesh>().FirstOrDefault(); if (mesh == null) { log.Add($"{stem}：形が読めない"); continue; }
                protos[stem] = mesh; log.Add($"{stem} {mesh.triangles.Length / 3}");
            }
            return "原型：" + string.Join("・", log);
        }

        // ================= 手すり・柵・門 =================
        static readonly Dan2Sweep.Chart[] steel = new Dan2Sweep.Chart[4], paint = new Dan2Sweep.Chart[4];
        static void Charts() { for (int lv = 0; lv < 4; lv++) { steel[lv] = new Dan2Sweep.Chart(8, 274 + (0 * 4 + lv) * 20, 240, 14, 512, 512); paint[lv] = new Dan2Sweep.Chart(8, 274 + (1 * 4 + lv) * 20, 240, 14, 512, 512); } }
        static Func<int, Vector3, Dan2Sweep.EdgeStyle> TubeStyle(int key, Dan2Sweep.Chart[] ch) => (e, nrm) => new Dan2Sweep.EdgeStyle { key = key, chart = ch[nrm.y > 0.4f ? 3 : nrm.y < -0.47f ? 1 : 2], dotsPerM = 64 };
        static int Tube(GB gb, IList<Vector3> pathM, float radius, int sides, Dan2Sweep.Chart[] ch)
        {
            int key = gb.Key(kit); var st = TubeStyle(key, ch);
            return Dan2Sweep.Sweep(gb, Dan2Sweep.Circle(radius, sides), true, pathM, st, p => W(p.x, p.y, p.z), true, true, new Dan2Sweep.EdgeStyle { key = key, chart = ch[2], dotsPerM = 64 });
        }
        static Matrix4x4 At(double x, double h, double z, float yaw = 0f) => Matrix4x4.TRS(W(x, h, z), Quaternion.Euler(0, yaw, 0), Vector3.one);
        /// <summary>局所の +x が、水平の向き d（m の xz）を向く回り（度）。</summary>
        static float YawX(Vector2 d) => Mathf.Atan2(-d.y, d.x) * Mathf.Rad2Deg;

        /// <summary>手すりの線（平面の点。m）。高さ：歩く面の高さ surf(x, z) に、管の高さを足す。forced：必ず柱を置く点（m）。</summary>
        public sealed class RailLine { public string name; public List<Vector2> plan; public Func<double, double, double> surf; public double height; public double[] bars; public string post; public bool ends = true; public float cornerR = 0.25f; public List<Vector2> forced; }

        /// <summary>線の柱の位置（両端から 0.15、間は 1.8 まで、等しい間で）。forced：必ず柱を置く点（線の上へ写した長さで区切り、その間を 1.8 まで等しく）。</summary>
        static List<Vector2> PostsOn(List<Vector2> plan, IList<Vector2> forced = null, double endGap = 0.15)
        {
            var len = new List<double> { 0 }; for (int i = 1; i < plan.Count; i++) len.Add(len[i - 1] + (plan[i] - plan[i - 1]).magnitude);
            double L = len[len.Count - 1], a = endGap, b = L - endGap;
            var stops = new List<double> { a, b }; foreach (var f in forced ?? new Vector2[0]) { double s = Along(plan, f); if (s > a + 0.05 && s < b - 0.05) stops.Add(s); } stops.Sort();
            Vector2 At(double s) { int i = 1; while (i < len.Count - 1 && len[i] < s) i++; double t = (s - len[i - 1]) / Math.Max(1e-9, len[i] - len[i - 1]); return Vector2.Lerp(plan[i - 1], plan[i], (float)t); }
            var o = new List<Vector2>();
            for (int q = 0; q + 1 < stops.Count; q++) { double s0 = stops[q], s1 = stops[q + 1]; int n = Math.Max(1, (int)Math.Ceiling((s1 - s0) / PostMax - 1e-9)); for (int k = 0; k < n; k++) o.Add(At(s0 + (s1 - s0) * k / n)); }
            o.Add(At(b)); return o;
        }
        /// <summary>点 q を線の上へ写した所の、線の始まりからの長さ（m）。</summary>
        static double Along(List<Vector2> plan, Vector2 q)
        {
            double best = double.MaxValue, s = 0, acc = 0;
            for (int i = 1; i < plan.Count; i++) { var p0 = plan[i - 1]; var d = plan[i] - p0; float l = d.magnitude; if (l < 1e-6f) continue; float t = Mathf.Clamp01(Vector2.Dot(q - p0, d) / (l * l)); double dd = (p0 + d * t - q).magnitude; if (dd < best - 1e-9) { best = dd; s = acc + l * t; } acc += l; }
            return s;
        }
        /// <summary>線の上の、点 q にいちばん近い所と、そこの向き（水平。m）。</summary>
        static (Vector2 p, Vector2 dir) Nearest(List<Vector2> plan, Vector2 q)
        {
            double best = double.MaxValue; Vector2 bp = plan[0], bd = Vector2.right;
            for (int i = 1; i < plan.Count; i++) { var p0 = plan[i - 1]; var d = plan[i] - p0; float l = d.magnitude; if (l < 1e-6f) continue; float t = Mathf.Clamp01(Vector2.Dot(q - p0, d) / (l * l)); var p = p0 + d * t; double dd = (p - q).magnitude; if (dd < best) { best = dd; bp = p; bd = d / l; } }
            return (bp, bd);
        }
        static List<Vector2> Sub(List<Vector2> plan, Vector2 a, Vector2 b)
        {   // 線の a から b まで（a・b は線の上の点）
            float Pos(Vector2 q) { float best = float.MaxValue, s = 0, acc = 0; for (int i = 1; i < plan.Count; i++) { var p0 = plan[i - 1]; var p1 = plan[i]; var d = p1 - p0; float l = d.magnitude; float t = Mathf.Clamp01(Vector2.Dot(q - p0, d) / (l * l)); float dd = (p0 + d * t - q).magnitude; if (dd < best) { best = dd; s = acc + l * t; } acc += l; } return s; }
            float sa = Pos(a), sb = Pos(b); var o = new List<Vector2> { a }; float acc2 = 0;
            for (int i = 1; i < plan.Count; i++) { acc2 += (plan[i] - plan[i - 1]).magnitude; if (acc2 > sa + 1e-4f && acc2 < sb - 1e-4f) o.Add(plan[i]); }
            o.Add(b); return o;
        }

        public const string RampObj = "坂の手すり（柱・金具・端の返しは Blender の原型。管は C# で押し出し）";
        static readonly Func<double, double, double> RampSurf = (x, z) => x >= RX1 ? HT : (z < (LRZ1 + URZ0) / 2 ? HLow(x) : HUp(x));
        /// <summary>
        /// 2026-12-20（その3c-2 A。本人の指摘「手すり同士がつながっていない」）：坂の手すりは 2本。外（柵のとなり）と内（坂の間の側）を、どちらも折り返しを回るコの字の 1本にする。
        /// 内の線は、下の坂の北の帯（z 54.8）→ 東へ → 壁の東の端の手前（x 57.9。土の段の側）で北へ回る → 上の坂の南の帯（z 58.2）→ 西へ。
        /// ★回る所の線 x 57.9：柱の足の板（半径 0.081）が x 57.98 まで。折り返しの通れる所（x 58.0〜61.0。外の手すりの柱の足の板は x 61.02 から）を狭めない。
        /// </summary>
        public const double InnerTurnX = 57.9;
        /// <summary>
        /// ★坂の手すりの西の端（4つとも同じ x。線の始まり。柱はそこから 0.15 東、端の返しの先は柱から 0.375 西）。その3c-1 は外 42.4・内 42.0 で、
        /// 外の端の返しが、門（G2・G3）の東の柱に 1.0cm 入っていた（2026-12-20 に、形の頂点で測った）。柱の東の面 x 42.295 から、端の返しの先まで 8cm あける。
        /// </summary>
        public const double RampRailX0 = 42.6;
        /// <summary>内の線の、回る所の柱（m）：下の坂の北の帯の東の端の手前・土の段の上 3本・上の坂の南の帯の東の端の手前。★壁の上の笠石（z 54.87〜55.23）の上に、柱を立てない。</summary>
        public static readonly Vector2[] InnerTurnPosts = { new Vector2(57.6f, 54.8f), new Vector2((float)InnerTurnX, 55.45f), new Vector2((float)InnerTurnX, 56.5f), new Vector2((float)InnerTurnX, 57.55f), new Vector2(57.6f, 58.2f) };
        /// <summary>
        /// 内の線の管の高さの元（m）：下の坂の帯は下の坂の面（HLow）、上の坂の帯と土の段は上の坂の面（HUp）。回る所の南の端（z 54.8〜55.45。壁の上を越える所）は、2つの間を直線で（管を段にしない）。
        /// 柱は、どれも HLow か HUp の面の上（回る所の柱は z 55.45 より北）なので、柱の足と歩く面が合う。
        /// </summary>
        static double InnerSurf(double x, double z)
        {
            double zLn = LRZ1 - Strip / 2, zT = InnerTurnPosts[1].y;
            if (z <= zLn + 1e-4) return HLow(x); if (z >= zT - 1e-4) return HUp(x);
            double t = (z - zLn) / (zT - zLn); return HLow(x) + (HUp(x) - HLow(x)) * t;
        }
        /// <summary>坂の手すりの線（m）：外（下の坂の南 → 折り返しの東 → 上の坂の北）と、内（下の坂の北 → 壁の東の端を回る → 上の坂の南）。帯のまん中（0.2 の帯の中心）。</summary>
        public static List<RailLine> RampLines
        {
            get
            {
                float zLs = (float)(LRZ0 + Strip / 2), zLn = (float)(LRZ1 - Strip / 2), zUs = (float)(URZ0 + Strip / 2), zUn = (float)(URZ1 - Strip / 2), xTe = (float)(TX1 - Strip / 2), x0 = (float)RampRailX0, xt = (float)InnerTurnX;
                return new List<RailLine>
                {
                    new RailLine { name = "坂の手すり（外。下の坂の南・折り返し・上の坂の北）", plan = new List<Vector2> { new Vector2(x0, zLs), new Vector2((float)RX1, zLs), new Vector2(xTe, zLs), new Vector2(xTe, zUn), new Vector2((float)RX1, zUn), new Vector2(x0, zUn) }, surf = RampSurf, height = RailH, bars = new[] { 0.40 }, post = "RampPost" },
                    new RailLine { name = "坂の手すり（内。下の坂の北・壁の東の端を回る・上の坂の南）", plan = new List<Vector2> { new Vector2(x0, zLn), new Vector2(xt, zLn), new Vector2(xt, zUs), new Vector2(x0, zUs) }, surf = InnerSurf, height = RailH, bars = new[] { 0.40 }, post = "RampPost", forced = InnerTurnPosts.ToList() },
                };
            }
        }
        public static List<Vector2> Rounded(RailLine rl) => Dan2Sweep.RoundCorners(rl.plan.Select(p => new Vector3(p.x, 0, p.y)).ToList(), rl.cornerR).Select(v => new Vector2(v.x, v.z)).ToList();
        /// <summary>手すりの線の柱の位置（m。Rail と同じ並べ方）。</summary>
        public static List<Vector2> RailPosts(RailLine rl) => PostsOn(Rounded(rl), rl.forced);

        /// <summary>透ける柵の区間（線ごとに 16m まで。1区間＝1つの形）：学校の南の辺（G2 の西・東）と、連絡の区画の両側。forced は、区間の始まりからの、柱を必ず置く長さ（区画の柵との角）。</summary>
        public static List<(string line, string obj, Vector2 a, Vector2 b, double[] forced)> FenceSections()
        {
            // 2026-12-20（その3c-2）：P16 をなくしたので、東の端は学校の柵の南東の角（x 91.0。Dan2EastSide.SX1）まで。前は P16 の帯の 0.5m 手前（x 90.0）
            double xE = Dan2EastSide.SX1;
            var s01 = SeasidePlan.L.SiteOf("S01"); double xW = Mm(SeasidePlan.V(new Vec2(s01.pos.X - s01.sx / 2, s01.pos.Z))).x;
            double gW = GX - PillarC - PillarHalf - 0.016, gE = GX + PillarC + PillarHalf + 0.016;
            var lines = new List<(string n, Vector2 a, Vector2 b, double[] f)>
            {
                // 柱を必ず置く所：区画の柵との角、地面の折れ目（穴の縁の帯の内・西の土の斜面の端・平らな所の端・土の斜面の端・階段の土の斜面の上と下）
                ("学校の柵（G2 の西。学校の南の辺）", new Vector2((float)xW, (float)G2Z), new Vector2((float)gW, (float)G2Z), new[] { WBX0 - xW, ZX0 - xW }),
                ("学校の柵（G2 の東。学校の南の辺）", new Vector2((float)gE, (float)G2Z), new Vector2((float)xE, (float)G2Z), new[] { SFX1 - gE, SFX1 + SFBlend - gE, ZX1 - gE }),
                ("連絡の区画の柵（西）", new Vector2((float)ZX0, (float)(G3Z + 0.12)), new Vector2((float)ZX0, (float)G2Z), new[] { SZ0 - (G3Z + 0.12), SZ1 - (G3Z + 0.12) }),
                ("連絡の区画の柵（東）", new Vector2((float)ZX1, (float)(G3Z + 0.12)), new Vector2((float)ZX1, (float)G2Z), null),
            };
            var o = new List<(string, string, Vector2, Vector2, double[])>();
            foreach (var (n, a, b, f) in lines)
            {
                double L = (b - a).magnitude; var dir = (b - a) / (float)L;
                // 柱の位置は線ぜんぶで決め（角の強制の点を含む）、16m を超えない区間に分ける（区間の境は柱）
                var ss = FenceStops(L, f); var cuts = new List<double> { 0 }; double last = 0;
                for (int i = 1; i < ss.Count; i++) if (ss[i] - last > 16.0 + 1e-6) { cuts.Add(ss[i - 1]); last = ss[i - 1]; }
                cuts.Add(L); int parts = cuts.Count - 1;
                for (int k = 0; k < parts; k++)
                {
                    double s0 = cuts[k], s1 = cuts[k + 1]; var forced = ss.Where(v => v > s0 + 1e-6 && v < s1 - 1e-6).Select(v => v - s0).ToArray();
                    o.Add((n, $"{n} {k + 1}/{parts}", a + dir * (float)s0, a + dir * (float)s1, forced));
                }
            }
            return o;
        }

        /// <summary>柵・手すりの形（物の名前）の、柱の位置（m）。点検で、形の頂点から柱の足の高さを読むのに使う。</summary>
        public static List<Vector2> PostPlanFor(string name)
        {
            if (name == StairRailObj) return StairRailPosts;
            if (name == RampObj) return RampLines.SelectMany(RailPosts).ToList();
            foreach (var (line, obj, a, b, forced) in FenceSections()) if (obj == name) { double L = (b - a).magnitude; var dir = (b - a) / (float)L; return FenceStops(L, forced).Select(s => a + dir * (float)s).ToList(); }
            return new List<Vector2>();
        }

        public sealed class RailInfo { public string name; public int posts, tris; public double length; public List<(Vector3 foot, double surf)> feet = new List<(Vector3, double)>(); public List<Vector2> posts2 = new List<Vector2>(), ends2 = new List<Vector2>(), sleeves = new List<Vector2>(); }

        /// <summary>手すりの線の形の元（m）：丸めた線、柱、端の柱から端の柱までの線、上の管の中心の点（高さは歩く面＋管の高さ。0.5 ごと）。</summary>
        static (List<Vector2> plan, List<Vector2> posts, List<Vector2> run, List<Vector3> dense) RailGeom(RailLine rl)
        {
            var plan = Rounded(rl); var posts = PostsOn(plan, rl.forced);
            var run = Sub(plan, posts[0], posts[posts.Count - 1]); var dense = new List<Vector3>();
            for (int i = 1; i < run.Count; i++) { var a = run[i - 1]; var b = run[i]; int k = Math.Max(1, (int)Math.Ceiling((b - a).magnitude / 0.5)); for (int q = (i == 1 ? 0 : 1); q <= k; q++) { var p = Vector2.Lerp(a, b, q / (float)k); dense.Add(new Vector3(p.x, (float)(rl.surf(p.x, p.y) + rl.height), p.y)); } }
            return (plan, posts, run, dense);
        }
        /// <summary>点検用の形の芯（m。x 東・y 高さ・z 北）：芯の折れ線と半径。kind：管・中の棒・柱・端の返し。原型の寸法（north_link_parts.py）と同じ半径。</summary>
        public sealed class Part { public string group, kind; public List<Vector3> pts; public float r; }
        public static List<Part> RailParts(RailLine rl)
        {
            var (plan, posts, run, dense) = RailGeom(rl); var o = new List<Part>();
            o.Add(new Part { group = rl.name, kind = "管", pts = dense, r = 0.035f });
            foreach (var bh in rl.bars ?? new double[0]) o.Add(new Part { group = rl.name, kind = "中の棒", pts = dense.Select(p => new Vector3(p.x, p.y - (float)(rl.height - bh), p.z)).ToList(), r = 0.018f });
            foreach (var p in posts)
            {
                float s = (float)rl.surf(p.x, p.y), top = s + (float)rl.height;
                o.Add(new Part { group = rl.name, kind = "柱", pts = new List<Vector3> { new Vector3(p.x, s, p.y), new Vector3(p.x, s + 0.024f, p.y) }, r = 0.081f });
                o.Add(new Part { group = rl.name, kind = "柱", pts = new List<Vector3> { new Vector3(p.x, s + 0.024f, p.y), new Vector3(p.x, s + 0.115f, p.y) }, r = 0.045f });
                o.Add(new Part { group = rl.name, kind = "柱", pts = new List<Vector3> { new Vector3(p.x, s + 0.115f, p.y), new Vector3(p.x, top, p.y) }, r = 0.034f });
            }
            if (rl.ends)
                foreach (var (p, q, y) in new[] { (run[0], run[1], dense[0].y), (run[run.Count - 1], run[run.Count - 2], dense[dense.Count - 1].y) })
                {
                    var d = (p - q).normalized; var pts = new List<Vector3>();
                    // 原型 RailEndReturn：管の中心から水平に 0.34、半径 0.095 で下へ曲げ、0.17 下まで
                    foreach (var (h, v) in new[] { (0.0, 0.0), (0.245, 0.0), (0.245 + 0.095 * Math.Sin(Math.PI / 8), -0.095 * (1 - Math.Cos(Math.PI / 8))), (0.245 + 0.095 * Math.Sin(Math.PI / 4), -0.095 * (1 - Math.Cos(Math.PI / 4))), (0.245 + 0.095 * Math.Sin(3 * Math.PI / 8), -0.095 * (1 - Math.Cos(3 * Math.PI / 8))), (0.34, -0.095), (0.34, -0.17) })
                        pts.Add(new Vector3(p.x + d.x * (float)h, y + (float)v, p.y + d.y * (float)h));
                    o.Add(new Part { group = rl.name, kind = "端の返し", pts = pts, r = 0.035f });
                }
            return o;
        }
        /// <summary>階段の手すり B の形の芯（m）：stair_kit.py の build と同じ式（柱 x ±1.6・段 0・2・5・7、上の管の両端は 0.34 水平にのばして 0.17 下へ。中の棒は柱の間）。</summary>
        public static List<Part> StairRailParts()
        {
            var o = new List<Part>(); double r = Rise, t = Going, run = SZ1 - SZ0, railH = 0.9, slope = r / t; int spans = (int)Math.Ceiling(run / 1.18); int[] js = { 0, 2, 5, 7 };
            double Grade(double y) => r + slope * y;
            foreach (var sx in new[] { -1, 1 })
            {
                string g = $"北の階段の手すり B（{(sx > 0 ? "東" : "西")}）"; float x = (float)(GX + sx * (StairClear / 2 + StairSide / 2));
                Vector3 P(double y, double h) => new Vector3(x, (float)h, (float)(SZ0 + y));
                double st = Grade(0) + railH, en = Grade(run) + railH;
                var mid = new List<Vector3> { P(0, st) }; for (int i = 1; i < spans; i++) mid.Add(P(run * i / spans, Grade(run * i / spans) + railH)); mid.Add(P(run, en));
                o.Add(new Part { group = g, kind = "管", pts = mid, r = 0.035f });
                o.Add(new Part { group = g, kind = "端の返し", pts = new List<Vector3> { P(0, st), P(-0.34, st), P(-0.34, st - 0.17) }, r = 0.035f });
                o.Add(new Part { group = g, kind = "端の返し", pts = new List<Vector3> { P(run, en), P(run + 0.34, en), P(run + 0.34, en - 0.17) }, r = 0.035f });
                o.Add(new Part { group = g, kind = "中の棒", pts = js.Select(j => P((j + 0.5) * t, Grade((j + 0.5) * t) + railH * 0.47)).ToList(), r = 0.018f });
                foreach (var j in js) { double y = (j + 0.5) * t, f = (j + 1) * r; o.Add(new Part { group = g, kind = "柱", pts = new List<Vector3> { P(y, f), P(y, f + 0.024) }, r = 0.081f }); o.Add(new Part { group = g, kind = "柱", pts = new List<Vector3> { P(y, f + 0.024), P(y, Grade(y) + railH) }, r = 0.045f }); }
            }
            return o;
        }

        static RailInfo Rail(GB gb, RailLine rl)
        {
            var info = new RailInfo { name = rl.name }; int key = gb.Key(kit);
            var (plan, posts, run, dense) = RailGeom(rl); var pm = Proto(rl.post);
            foreach (var p in posts)
            {
                double s = rl.surf(p.x, p.y); if (pm != null) gb.AddProto(key, pm, At(p.x, s, p.y)); info.posts++; info.feet.Add((W(p.x, s, p.y), s));
            }
            info.length = 0; for (int i = 1; i < dense.Count; i++) info.length += Vector3.Distance(dense[i - 1], dense[i]);
            Tube(gb, dense, 0.035f, 12, paint);
            foreach (var bh in rl.bars ?? new double[0]) Tube(gb, dense.Select(p => new Vector3(p.x, p.y - (float)(rl.height - bh), p.z)).ToList(), 0.018f, 8, steel);
            // 端の返し（原型）と、向きの変わる所の継ぎ手（原型）
            var er = Proto("RailEndReturn"); var sl = Proto("RailSleeve");
            if (rl.ends && er != null)
            {
                var d0 = (run[0] - run[1]).normalized; var d1 = (run[run.Count - 1] - run[run.Count - 2]).normalized;
                gb.AddProto(key, er, At(run[0].x, dense[0].y, run[0].y, YawX(d0)));
                gb.AddProto(key, er, At(run[run.Count - 1].x, dense[dense.Count - 1].y, run[run.Count - 1].y, YawX(d1)));
            }
            // 継ぎ手：線の向きが変わる所（勾配の変わる所と、角）。2026-12-20（その3c-2）：角では、丸めた管の上（角の点にいちばん近い所）に置く（その3c-1 は角の点に置き、管から 1.2cm 離れていた）
            if (sl != null)
                for (int i = 1; i < rl.plan.Count - 1; i++)
                {
                    var (p, d) = Nearest(plan, rl.plan[i]); if (posts.Any(q => (q - p).magnitude < 0.2f)) continue;
                    gb.AddProto(key, sl, At(p.x, rl.surf(p.x, p.y) + rl.height, p.y, YawX(d))); info.sleeves.Add(p);
                }
            info.tris = gb.Tris; info.posts2 = posts; info.ends2 = rl.ends ? new List<Vector2> { run[0], run[run.Count - 1] } : new List<Vector2>(); return info;
        }

        /// <summary>北の階段の手すり（B。ChatGPT の stair_kit.py を Blender 5.2.5 で動かした RailPair）の物の名前と、柱の位置（m。stair_kit と同じ：x ±1.6、段 0・2・5・7 の踏む面のまん中）。</summary>
        public const string StairRailObj = "北の階段の手すり B（ChatGPT のスクリプト・Blender 5.2.5。RailPair）";
        public static List<Vector2> StairRailPosts { get { var l = new List<Vector2>(); foreach (var sx in new[] { -1, 1 }) foreach (var j in new[] { 0, 2, 5, 7 }) l.Add(new Vector2((float)(GX + sx * (StairClear / 2 + StairSide / 2)), (float)(SZ0 + (j + 0.5) * Going))); return l; } }

        /// <summary>透ける柵の線（柱は、両端と、2.0 まで等しい間で。強制の柱の点を含む）。地面の高さ ground(x, z)。パネルは、柱の足を結ぶ線に合わせて、縦の棒はまっすぐ上のまま、横の棒を斜めに。</summary>
        public sealed class FenceInfo { public string name; public int posts, panels; public double length, minClear = double.MaxValue, maxClear; public Vector2 minAt; public List<(Vector2 p, double ground)> feet = new List<(Vector2, double)>(); public Vector2 a, b; }
        /// <summary>柵の線の柱の位置（線の始まりからの長さ。両端と、強制の点〔ほかの柵との角〕で区切り、その間を 2.0 まで等しく）。</summary>
        static List<double> FenceStops(double L, double[] forced)
        {
            var stops = new List<double> { 0, L }; foreach (var f in forced ?? new double[0]) if (f > 0.05 && f < L - 0.05) stops.Add(f); stops.Sort();
            var ss = new List<double>();
            for (int i = 0; i + 1 < stops.Count; i++) { double s0 = stops[i], s1 = stops[i + 1]; int n = Math.Max(1, (int)Math.Ceiling((s1 - s0) / SchoolPanel - 1e-9)); for (int k = 0; k < n; k++) ss.Add(s0 + (s1 - s0) * k / n); }
            ss.Add(L); return ss;
        }
        static FenceInfo SchoolFence(GB gb, string name, Vector2 a, Vector2 b, double[] forced, Func<double, double, double> ground)
        {
            var info = new FenceInfo { name = name, a = a, b = b }; int key = gb.Key(kit); var post = Proto("SchoolPost"); var panel = Proto("SchoolPanel");
            double L = (b - a).magnitude; var dir = (b - a) / (float)L; info.length = L;
            var ss = FenceStops(L, forced);
            float yaw = YawX(dir);
            var feet = ss.Select(s => { var p = a + dir * (float)s; return (p, ground(p.x, p.y)); }).ToList();
            foreach (var (p, g) in feet) { if (post != null) gb.AddProto(key, post, At(p.x, g, p.y, yaw)); info.posts++; info.feet.Add((p, g)); }
            for (int i = 0; i + 1 < feet.Count; i++)
            {
                var (p0, g0) = feet[i]; var (p1, g1) = feet[i + 1]; double span = (p1 - p0).magnitude; float sx = (float)(span / SchoolPanel); float k = (float)((g1 - g0) / span);
                // 局所：x を sx 倍、y に k·x（m の比。単位をそろえた形の上で）を足す
                var shear = Matrix4x4.identity; shear.m10 = k; var mx = At(p0.x, g0, p0.y, yaw) * shear * Matrix4x4.Scale(new Vector3(sx, 1, 1));
                if (panel != null) gb.AddProto(key, panel, mx); info.panels++;
                // パネルの下の横の棒（下の面 0.08）と、地面の間：0.25m おき
                for (double s = 0; s <= span + 1e-9; s += Math.Max(0.05, span / Math.Ceiling(span / 0.25)))
                {
                    var p = Vector2.Lerp(p0, p1, (float)(s / span)); double bottom = g0 + (g1 - g0) * s / span + 0.08; double gr = ground(p.x, p.y); double cl = bottom - gr;
                    if (cl < info.minClear) { info.minClear = cl; info.minAt = p; }
                    info.maxClear = Math.Max(info.maxClear, cl);
                }
            }
            return info;
        }

        public sealed class GateInfo { public string name; public Vector2 c; public double h; public double clear; public double doorFrom, doorTo; public string side; }
        static GateInfo Gate(GB gb, string name, double z, double h, string door, double doorZ1, double doorZ2)
        {
            int key = gb.Key(kit); var pil = Proto("GatePillar"); var dr = Proto(door);
            foreach (var sx in new[] { -1, 1 }) if (pil != null) gb.AddProto(key, pil, At(GX + sx * PillarC, h, z));
            // 扉 2枚（幅 2.10）。開けた所：東の柱の外の面から 0.10 東に、2枚を重ねて止める（★再生の始めの状態。放課後の練習の時間）
            double x0 = GX + PillarC + PillarHalf + 0.10;
            if (dr != null) { gb.AddProto(key, dr, At(x0, h, doorZ1)); gb.AddProto(key, dr, At(x0, h, doorZ2)); }
            return new GateInfo { name = name, c = new Vector2((float)GX, (float)z), h = h, clear = (GX + PillarC - PillarHalf) - (GX - PillarC + PillarHalf), doorFrom = GX - GateClear / 2 - 0.05, doorTo = x0 + 2.10, side = doorZ1 > z ? "北（学校の側）" : "南（競技場の側）" };
        }

        // ================= 校内の道（学校の台の上。今の人の道と同じ作り：敷石、地面＋0.012マス） =================
        public sealed class NewPath { public string name, user; public double width; public List<Vector2> pts; }
        /// <summary>
        /// ★校内の道（m）：平屋 → G2（3.0）、2階建て → 平屋の道（3.0。平屋の西の角の南を回る）、体育館 → P16（2.4。平屋の東の端の東を南へ）。
        /// 今の人の道（P16）と玄関の通路は、消さない・変えない。重なる所は、新しい道の側を切り取る（同じ材質・同じ高さなので、つながって見える。2枚にしない）。
        /// </summary>
        public static List<NewPath> SchoolPaths => new List<NewPath>
        {
            new NewPath { name = "校内の道（平屋の玄関 → 通用門 G2）", user = "平屋の棟の生徒（放課後の練習）", width = 3.0, pts = new List<Vector2> { new Vector2(39.9f, 74.01f), new Vector2(39.9f, (float)PZ1) } },
            new NewPath { name = "校内の道（2階建ての校舎の玄関 → 平屋の道）", user = "2階建ての校舎の生徒", width = 3.0, pts = new List<Vector2> { new Vector2(-7.6f, 93.46f), new Vector2(-7.6f, 89.0f), new Vector2(19.4f, 71.4f), new Vector2(38.9f, 68.6f) } }, // ★平屋の道に、地面＋0.012マスまで上がりきった所（z 67.1 より北）でつなぐ
            new NewPath { name = "校内の道（体育館の玄関 → 校内の主な道）", user = "体育館の生徒", width = 2.4, pts = new List<Vector2> { new Vector2(63.51f, 100.54f), new Vector2(60.2f, 100.54f), new Vector2(60.2f, 67.4f) } },
            // 2026-12-20（その3c-2）：正門（G1）から西へ、平屋の道まで（幅 3.0）。体育館の道の南の端（60.2, 67.4）は、この道の帯の中で終わる。正門の内の 0.95m（x 90.05〜91.0）は、正門の前の地面（Dan2EastSide の穴）が作る
            new NewPath { name = "校内の主な道（正門 G1 → 西へ → 平屋の道）", user = "学校へ来る人（登校・来客）・体育館と平屋の生徒", width = 3.0, pts = new List<Vector2> { new Vector2((float)Dan2EastSide.MainInnerX, (float)Dan2EastSide.G1Z), new Vector2((float)Dan2EastSide.IBx0, (float)Dan2EastSide.G1Z), new Vector2((float)Dan2EastSide.IBx1, (float)Dan2EastSide.IBz1), new Vector2(41.4f, 68.6f) } }, // 2026-12-20（その3c-3）：折れを 2.6m 西へ（前は (88, 66)・(85.4, 68.6)）
        };
        const float PathLift = 0.012f;

        const float ClipEps = 1e-6f;
        static List<Vector2[]> ClipHalf(Vector2[] poly, Vector2 a, Vector2 b, bool keepLeft)
        {   // 線 a→b の左（keepLeft）か右の側を残す。線からの距離が ClipEps より近い点は「線の上」（両側に残す）。同じ所の点は 1つに
            var ab = b - a; float len = ab.magnitude; var o = new List<Vector2>();
            float S(Vector2 p) { float c = (ab.x * (p.y - a.y) - ab.y * (p.x - a.x)) / len; if (Mathf.Abs(c) < ClipEps) return 0f; return keepLeft ? c : -c; }
            void Add(Vector2 p) { if (o.Count == 0 || (o[o.Count - 1] - p).sqrMagnitude > 1e-12f) o.Add(p); }
            for (int i = 0; i < poly.Length; i++) { var p = poly[i]; var q = poly[(i + 1) % poly.Length]; float sp = S(p), sq = S(q); if (sp >= 0) Add(p); if ((sp > 0 && sq < 0) || (sp < 0 && sq > 0)) { float t = sp / (sp - sq); Add(Vector2.Lerp(p, q, t)); } }
            if (o.Count > 1 && (o[0] - o[o.Count - 1]).sqrMagnitude <= 1e-12f) o.RemoveAt(o.Count - 1);
            return o.Count >= 3 && Mathf.Abs(Area(o.ToArray())) > 1e-8f ? new List<Vector2[]> { o.ToArray() } : new List<Vector2[]>();
        }
        static float Area(Vector2[] p) { float s = 0; for (int i = 0; i < p.Length; i++) { var a = p[i]; var b = p[(i + 1) % p.Length]; s += a.x * b.y - b.x * a.y; } return s * 0.5f; }
        static Vector2[] Ccw(Vector2[] p) => Area(p) < 0 ? p.Reverse().ToArray() : p;
        /// <summary>凸な多角形 a から、凸な多角形 cut を引く（残りを、凸な多角形の並びで）。</summary>
        static List<Vector2[]> Subtract(Vector2[] a, Vector2[] cut)
        {
            cut = Ccw(cut); var res = new List<Vector2[]>(); var cur = a;
            if (Mathf.Abs(Area(cut)) < 1e-8f) return new List<Vector2[]> { a }; // つぶれた形は引かない
            for (int i = 0; i < cut.Length && cur != null; i++)
            {
                var p = cut[i]; var q = cut[(i + 1) % cut.Length]; if ((q - p).sqrMagnitude < 1e-10f) continue; // 長さのない辺は使わない
                foreach (var outPart in ClipHalf(cur, p, q, false)) if (Mathf.Abs(Area(outPart)) > 1e-7f) res.Add(outPart);
                var inn = ClipHalf(cur, p, q, true); cur = inn.Count > 0 ? inn[0] : null;
            }
            return res;
        }
        static Rect Bb(Vector2[] p) => Rect.MinMaxRect(p.Min(q => q.x), p.Min(q => q.y), p.Max(q => q.x), p.Max(q => q.y));

        /// <summary>今の人の道（P16 など）と玄関の通路の帯（マス。今の作りと同じ 0.5マスごとの四角）。</summary>
        public static List<Vector2[]> ExistingBands()
        {
            var o = new List<Vector2[]>();
            foreach (var p in SeasidePlan.L.Paths.Where(SeasideLayout.Stage1Path))
            {
                var pts = p.pts.Select(SeasidePlan.V).ToList(); if (!pts.Any(q => Mm(q).x > -45 && Mm(q).x < 110 && Mm(q).z > 50 && Mm(q).z < 110)) continue;
                float hw = (float)p.width * 0.5f; var poly = new ShapePoly(pts);
                for (float s = 0; s < poly.Length - 1e-3f; s += 0.5f) { float s1 = Mathf.Min(poly.Length, s + 0.5f); var c0 = poly.At(s); var c1 = poly.At(s1); var n0 = ShapePoly.Left(poly.Dir(s)); var n1 = ShapePoly.Left(poly.Dir(s1)); o.Add(new[] { c0 - n0 * hw, c1 - n1 * hw, c1 + n1 * hw, c0 + n0 * hw }); }
            }
            foreach (var b in SeasidePlan.Buildings.Where(b => b.kind == "学校"))
            {
                var fp = SeasidePlan.FrontPath(b); if (fp == null) continue;
                for (int i = 1; i < fp.Count; i++) { var a = fp[i - 1]; var c = fp[i]; var d = c - a; float L = d.magnitude; if (L < 0.05f) continue; d /= L; var nn = new Vector2(-d.y, d.x); const float hw = 0.16f; int segs = Mathf.CeilToInt(L / 0.5f); for (int k = 0; k < segs; k++) { var p0 = a + d * (L * k / segs); var p1 = a + d * (L * (k + 1) / segs); o.Add(new[] { p0 - nn * hw, p1 - nn * hw, p1 + nn * hw, p0 + nn * hw }); } }
            }
            return o;
        }

        public sealed class PathInfo { public string name; public double length, width; public int pieces, cutAway; public Vector2 from, to; }
        static GB BuildSchoolPaths(List<PathInfo> infos, List<Vector2[]> emittedOut)
        {
            var gb = new GB(); int key = gb.Key(paving); var cuts = ExistingBands().Select(Ccw).ToList(); var cutBb = cuts.Select(Bb).ToList();
            var hole = HoleU; var pcells = PaveCellsU; var emitted = new List<Vector2[]>(); var emittedBb = new List<Rect>(); var emittedOf = new List<(int path, int seg)>(); int pathIdx = -1;
            foreach (var np in SchoolPaths)
            {
                pathIdx++;
                var info = new PathInfo { name = np.name, width = np.width, from = np.pts[0], to = np.pts[np.pts.Count - 1] }; float hw = (float)(np.width * 0.5 * U);
                var pts = np.pts.Select(p => P2(p.x, p.y)).ToList();
                for (int i = 1; i < pts.Count; i++)
                {
                    var a = pts[i - 1]; var b = pts[i]; var d = (b - a); float L = d.magnitude; d /= L; var nn = new Vector2(-d.y, d.x); info.length += L / U;
                    float ext0 = i > 1 ? hw : 0f, ext1 = i < pts.Count - 1 ? hw : 0f; // 曲がり角は、四角を半分の幅だけのばして重ね、あとの方から前の方を引く
                    int segs = Mathf.CeilToInt((L + ext0 + ext1) / 0.5f);
                    for (int k = 0; k < segs; k++)
                    {
                        var p0 = a - d * ext0 + d * ((L + ext0 + ext1) * k / segs); var p1 = a - d * ext0 + d * ((L + ext0 + ext1) * (k + 1) / segs);
                        var pieces = new List<Vector2[]> { Ccw(new[] { p0 - nn * hw, p1 - nn * hw, p1 + nn * hw, p0 + nn * hw }) };
                        // 穴の中（北側のつなぎの地面が受け持つ）と、敷石にした地形の格子は作らない
                        pieces = pieces.SelectMany(pc => Subtract(pc, new[] { new Vector2(hole.xMin, hole.yMin), new Vector2(hole.xMax, hole.yMin), new Vector2(hole.xMax, hole.yMax), new Vector2(hole.xMin, hole.yMax) })).ToList();
                        pieces = pieces.SelectMany(pc => Subtract(pc, new[] { new Vector2(pcells.xMin, pcells.yMin), new Vector2(pcells.xMax, pcells.yMin), new Vector2(pcells.xMax, pcells.yMax), new Vector2(pcells.xMin, pcells.yMax) })).ToList();
                        foreach (var eh in Dan2EastSide.HolesU) pieces = pieces.SelectMany(pc => Subtract(pc, new[] { new Vector2(eh.xMin, eh.yMin), new Vector2(eh.xMax, eh.yMin), new Vector2(eh.xMax, eh.yMax), new Vector2(eh.xMin, eh.yMax) })).ToList(); /* 2026-12-20（その3c-2）：東側の穴の中（正門の前の地面が受け持つ） */
                        var bb = Bb(new[] { p0 - nn * hw, p1 - nn * hw, p1 + nn * hw, p0 + nn * hw });
                        for (int c = 0; c < cuts.Count && pieces.Count > 0; c++) if (cutBb[c].Overlaps(bb)) { int before = pieces.Count; pieces = pieces.SelectMany(pc => Subtract(pc, cuts[c])).ToList(); }
                        // 前に作った道の形を引く（ほかの道と、同じ道の前の区間〔曲がり角の重なり〕。同じ区間の、となりの四角〔辺で接するだけ〕は引かない）
                        for (int c = 0; c < emitted.Count && pieces.Count > 0; c++) if (emittedBb[c].Overlaps(bb) && !(emittedOf[c].path == pathIdx && emittedOf[c].seg == i)) pieces = pieces.SelectMany(pc => Subtract(pc, emitted[c])).ToList();
                        if (pieces.Count > 64) throw new Exception($"校内の道の形が分かれすぎ（{pieces.Count}）：{np.name}");
                        if (pieces.Count == 0) info.cutAway++;
                        foreach (var pc in pieces)
                        {
                            if (Mathf.Abs(Area(pc)) < 1e-6f) continue; info.pieces++;
                            // ★敷石にした地形の格子の北の縁（z 65.875）から 1.2m で、地面＋0.012マス（今の人の道の高さ）まで上げる（4%）
                            Vector3 Q(Vector2 q) { float lift = PathLift; float dz = q.y - pcells.yMax; if (q.x > pcells.xMin && q.x < pcells.xMax && dz >= 0 && dz < 0.3f) lift *= dz / 0.3f; foreach (var eh in Dan2EastSide.HolesU) { float dx = eh.xMin - q.x; if (q.y > eh.yMin && q.y < eh.yMax && dx >= -1e-4f && dx < 0.3f) lift *= Mathf.Clamp01(dx / 0.3f); } /* 2026-12-20（その3c-2）：東側の穴の西の縁から 1.2m で上げる */ return new Vector3(q.x, SeasideGround.TerrainY(q.x, q.y) + lift, q.y); }
                            var c0 = Q(pc[0]);
                            for (int t = 1; t + 1 < pc.Length; t++) { var c1 = Q(pc[t]); var c2 = Q(pc[t + 1]); var nrm = Vector3.Cross(c1 - c0, c2 - c0).normalized; if (nrm.y < 0) nrm = -nrm; gb.Tri(key, c0, c1, c2, nrm, UvW(c0, scPaving), UvW(c1, scPaving), UvW(c2, scPaving)); }
                        }
                        foreach (var pc in pieces) { if (Mathf.Abs(Area(pc)) < 1e-6f) continue; emitted.Add(pc); emittedBb.Add(Bb(pc)); emittedOf.Add((pathIdx, i)); }
                    }
                }
                infos.Add(info);
            }
            emittedOut?.AddRange(emitted);
            return gb;
        }

        // ================= 置く =================
        [MenuItem("PixelCity/海辺の町（段2）/北側のつなぎ：階段の数字を JSON に書き出す（その3c-1。Blender の stair_kit へ）")]
        static void MenuJson() { SeasideCompact.On = true; SeasidePlan.Prepare(); Debug.Log("[PixelCity] " + ExportStairJson()); }
        public const string StairJsonPath = "Pipeline/blender/north_link/site_from_unity.json";
        /// <summary>階段の数字（C# が正）を、stair_kit.py の入力の形（site.json と同じ項目）で書き出す。</summary>
        public static string ExportStairJson()
        {
            string Fm(double v) => v.ToString("0.0######", System.Globalization.CultureInfo.InvariantCulture);
            var sb = new StringBuilder();
            sb.Append("{\n  \"schema\": 1,\n  \"units\": \"m\",\n  \"axes\": \"X_east_Y_up_Z_north\",\n");
            sb.Append($"  \"origin\": [{Fm(GX)}, {Fm(0)}, {Fm(SZ0)}],\n  \"upper\": [{Fm(GX)}, {Fm(HU)}, {Fm(SZ1)}],\n  \"risers\": {Risers},\n");
            sb.Append($"  \"clear_width\": {Fm(StairClear)},\n  \"side_margin\": {Fm(StairSide)},\n  \"landing\": 0.75,\n  \"base_depth\": 0.18,\n  \"rail_height\": 0.9,\n  \"body_px_per_m\": 32,\n  \"rail_px_per_m\": 64,\n");
            sb.Append("  \"source\": \"Unity Dan2NorthLink（2026-12-19 その3c-1）。座標は走路の中心から（m）\"\n}\n");
            File.WriteAllText(StairJsonPath, sb.ToString(), new UTF8Encoding(false));
            return $"階段の数字を書き出した：{StairJsonPath}（原点 ({GX},0,{SZ0})、いちばん上 ({GX},{HU},{SZ1})、蹴上げ {Risers}、通れる幅 {StairClear}、側帯 {StairSide}）";
        }

        [MenuItem("PixelCity/海辺の町（段2）/北側のつなぎを作る（その3c-1。今の SeasideTown に）")]
        static void Menu() { SeasideCompact.On = true; Debug.Log("[PixelCity] " + Apply()); }

        /// <summary>結果（報告と点検に使う）。</summary>
        public static readonly StringBuilder Report = new StringBuilder();
        public static readonly List<FenceInfo> Fences = new List<FenceInfo>(); public static readonly List<RailInfo> Rails = new List<RailInfo>(); public static readonly List<GateInfo> Gates = new List<GateInfo>(); public static readonly List<PathInfo> Paths = new List<PathInfo>();
        public static GroundInfo GroundStats;

        static void Mats()
        {
            SeaTownBuilder.InitMaterials();
            lawn = SeaTownBuilder.Mat(SeaTownBuilder.TopTwo(SeasideGround.Weights(P2(50, 56).x, P2(50, 56).y)).a);
            paving = AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/M_C3_Paving.mat");
            stone = AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/M_C3_Stone.mat");
            scLawn = PixelAssetUtil.UvScaleFor(lawn); scPaving = PixelAssetUtil.UvScaleFor(paving); scStone = PixelAssetUtil.UvScaleFor(stone); Charts();
        }

        static Rect m_Bounds(MeshFilter mf) { var b = mf.GetComponent<MeshRenderer>().bounds; return Rect.MinMaxRect(b.min.x, b.min.z, b.max.x, b.max.z); }
        static MeshRenderer Obj(Transform parent, string name, Mesh mesh, Material[] mats, bool shadows = true)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false); go.AddComponent<MeshFilter>().sharedMesh = mesh; var r = go.AddComponent<MeshRenderer>(); r.sharedMaterials = mats;
            r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off; return r;
        }
        static MeshRenderer Save(Transform parent, string name, GB gb, string file, bool shadows = true) => Obj(parent, name, gb.Save($"{SeasideBuilder.Folder}/{file}"), gb.UsedMats, shadows);

        /// <summary>北側のつなぎの物を、parent の下に作る（同じ名前の物は作り直す）。地形の穴の作り直し・柵・木は、呼ぶ側（Apply）。</summary>
        public static string Place(Transform top)
        {
            Mats(); Report.Clear(); Fences.Clear(); Rails.Clear(); Gates.Clear(); Paths.Clear();
            var log = new List<string> { ImportKit() };
            var old = top.Find(RootName); if (old != null) Object.DestroyImmediate(old.gameObject);
            var root = new GameObject(RootName).transform; root.SetParent(top, false);
            // ---- 地面（区切りの格子）と笠石 ----
            var gi = new GroundInfo(); var g = BuildGround(gi); int cop = Coping(g); GroundStats = gi;
            var groundR = Save(root, "地面・舗装・階段・坂・擁壁（区切りの格子）", g, "NorthLink_Ground_Mesh.asset");
            log.Add($"地面：升 {gi.cells}（{string.Join("・", gi.kinds.Select(kv => kv.Key + " " + kv.Value))}）、縦の面 {gi.walls}、縁の帯の三角形 {gi.ringTris}、笠石の三角形 {cop}、三角形 {g.Tris}、材質 {g.UsedMats.Length}。頂点の高さをそろえた {gi.unified}（いちばん大きい差 {gi.maxUnify * 1000:F3}mm）{(gi.notes.Count > 0 ? "。" + string.Join("・", gi.notes.Take(3)) : "")}");
            // 歩く面の高さ（m）：地面の形に、上から光線を当てて測る（柱の足・柵の足を、最後の面に合わせる）
            var tmpC = new List<GameObject>();
            void Col(MeshFilter mf) { var go = new GameObject("tmp_nl") { hideFlags = HideFlags.HideAndDontSave }; go.transform.SetPositionAndRotation(mf.transform.position, mf.transform.rotation); go.transform.localScale = mf.transform.lossyScale; go.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh; tmpC.Add(go); }
            Col(groundR.GetComponent<MeshFilter>());
            var area = Rect.MinMaxRect(P2(-40, 40).x, P2(-40, 40).y, P2(100, 70).x, P2(100, 70).y);
            // 2026-12-20（その3c-2）：東側の穴の地面も
            foreach (var mf in Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None).Where(m => (m.name.StartsWith("区画 ") || m.name.StartsWith("地面・舗装（東側の穴")) && m.sharedMesh != null)) { var b = m_Bounds(mf); if (b.Overlaps(area)) Col(mf); }
            Physics.SyncTransforms(); var hits = new RaycastHit[16];
            double Ground(double x, double z)
            {
                var p = P2(x, z); int n = Physics.RaycastNonAlloc(new Vector3(p.x, 60f, p.y), Vector3.down, hits, 140f); float y = float.NaN;
                for (int i = 0; i < n; i++) if (tmpC.Contains(hits[i].collider.gameObject)) y = float.IsNaN(y) ? hits[i].point.y : Mathf.Max(y, hits[i].point.y);
                return float.IsNaN(y) ? Nat(x, z) : (y - Y0) / U;
            }
            try
            {
                // ---- 北の階段の手すり：B（RailPair）だけ（2026-12-20 本人の決定。A とキー @ の切り替え、B の遠くの形〔RailPairFar。ファイルは残す〕は置かない） ----
                var mB = Proto("RailPair");
                if (mB != null) { var rB = Obj(root, StairRailObj, mB, new[] { kit }); rB.transform.position = W(GX, 0, SZ0); }
                log.Add($"階段の手すり：B 三角形 {(mB != null ? mB.triangles.Length / 3 : 0)}");
                // ---- 坂の手すり（外・内の 2本。2026-12-20：落ちない柵〔坂の間の壁の上・階段の東の土の段の縁〕は、なくした） ----
                var rr = new GB(); foreach (var rl in RampLines) Rails.Add(Rail(rr, rl));
                Save(root, RampObj, rr, "NorthLink_RampRails_Mesh.asset");
                log.Add("坂の手すり：" + string.Join("、", Rails.Select(r => $"{r.name} 柱 {r.posts}・管の長さ {r.length:F1}m・継ぎ手 {r.sleeves.Count}")));
                // ---- 門（G2・G3） ----
                var gg = new GB();
                Gates.Add(Gate(gg, "学校の通用門（G2）", G2Z, HU, "GateDoorSchool", G2Z + 0.13, G2Z + 0.19));
                Save(root, "学校の通用門（G2。柱は石、扉は引き戸 2枚・開けた所）", gg, "NorthLink_GateG2_Mesh.asset");
                var g3 = new GB();
                Gates.Add(Gate(g3, "競技場の北の門（G3）", G3Z, 0, "GateDoorStadium", G3Z - 0.16, G3Z - 0.22));
                Save(root, "競技場の北の門（G3。柱は石、扉は引き戸 2枚・開けた所）", g3, "NorthLink_GateG3_Mesh.asset");
                // ---- 学校の柵（z 61。G2 の両側）と、連絡の区画の両側の柵 ----
                int sec = 0;
                foreach (var grp in FenceSections().GroupBy(x => x.line))
                {
                    var fs = new List<FenceInfo>();
                    foreach (var (line, obj, a, b, forced) in grp)
                    {
                        var fb = new GB(); var fi = SchoolFence(fb, obj, a, b, forced, Ground); fs.Add(fi); Fences.Add(fi);
                        Save(root, obj, fb, $"NorthLink_Fence{sec++}_Mesh.asset");
                    }
                    var a0 = grp.First().a; var b1 = grp.Last().b;
                    log.Add($"{grp.Key}：{fs.Sum(x => x.length):F1}m（{a0.x:F1},{a0.y:F1}）〜（{b1.x:F1},{b1.y:F1}）、柱 {fs.Sum(x => x.posts)}・パネル {fs.Sum(x => x.panels)}、パネルの下の横の棒と地面の間 {fs.Min(x => x.minClear) * 100:F1}〜{fs.Max(x => x.maxClear) * 100:F1}cm");
                }
                // ---- 校内の道 ----
                var emitted = new List<Vector2[]>(); var sp = BuildSchoolPaths(Paths, emitted); Save(root, "校内の道（平屋・2階建て・体育館 → G2。敷石）", sp, "NorthLink_SchoolPaths_Mesh.asset");
                log.Add("校内の道：" + string.Join("、", Paths.Select(p => $"{p.name} 幅 {p.width:F1}m 長さ {p.length:F1}m（切り取った四角 {p.cutAway}）")) + $"、三角形 {sp.Tris}");
                SchoolPathPieces.Clear(); SchoolPathPieces.AddRange(emitted);
            }
            finally { foreach (var go in tmpC) Object.DestroyImmediate(go); }
            Report.AppendLine(string.Join("\n", log));
            return string.Join("\n", log);
        }
        /// <summary>校内の道の、切り取ったあとの形（マス。点検と草を抜くのに使う）。</summary>
        public static readonly List<Vector2[]> SchoolPathPieces = new List<Vector2[]>();
        public static bool OnSchoolPath(Vector2 u) { foreach (var pc in SchoolPathPieces) { bool inside = true; for (int i = 0; i < pc.Length && inside; i++) { var a = pc[i]; var b = pc[(i + 1) % pc.Length]; if ((b.x - a.x) * (u.y - a.y) - (b.y - a.y) * (u.x - a.x) < -1e-6f) inside = false; } if (inside) return true; } return false; }

        /// <summary>★木を置かない所（その3c-1）：地形の穴の中、新しい柵（学校の柵・連絡の区画の柵）の線から 1m 以内、校内の道の上。</summary>
        public static bool TreeBlocked(Vector2 u)
        {
            if (!SeasideCompact.On) return false;
            if (SeasideGround.InHole(u.x, u.y)) return true;
            var (x, z) = Mm(u);
            if (Math.Abs(z - G2Z) < 1.0 && x > -34.0 && x < 91.0) return true;
            if ((Math.Abs(x - ZX0) < 1.0 || Math.Abs(x - ZX1) < 1.0) && z > G3Z - 1 && z < G2Z + 1) return true;
            return OnSchoolPath(u);
        }

        /// <summary>
        /// 今の SeasideTown に作る：①競技場の北の柵を z 52 へ（門 G3 の所はあける）、②地形の区画（穴）と敷地の印を作り直す、③草を抜く、④北側のつなぎ（Place）、⑤木、⑥位置の切り替え N。シーンを保存する。
        /// </summary>
        public static string Apply()
        {
            SeasideCompact.On = true; SeasidePlan.Prepare(); SeaTownBuilder.InitMaterials(); SeasideGround.BuildField();
            var log = new List<string>();
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != SeasideBuilder.ScenePath) scene = EditorSceneManager.OpenScene(SeasideBuilder.ScenePath, OpenSceneMode.Single);
            var root = scene.GetRootGameObjects().First(go => go.name == SeasideBuilder.Root);
            var top = root.transform.Find("段2の設備（2026-12-11）"); if (top == null) return "段2の設備がない";
            // ---- ① 競技場の柵（北を z 52 へ。SeasideCompact.FenceRect） ----
            var olds = top.GetComponentsInChildren<Transform>(true).Where(t => t.name == Dan2Stadium.FenceName).ToList();
            if (olds.Count == 0) return "競技場の柵がない";
            var parent = olds[0].parent; int idx = olds.Min(t => t.GetSiblingIndex()); int oldN = olds.Count;
            foreach (var t in olds) Object.DestroyImmediate(t.gameObject);
            var before = new HashSet<Transform>(parent.Cast<Transform>());
            log.Add($"競技場の柵：前 {oldN} → 後 " + Dan2Stadium.PlaceFence(parent));
            int k = 0; foreach (var t in parent.Cast<Transform>().Where(t => !before.Contains(t)).ToList()) t.SetSiblingIndex(idx + k++);
            // ---- ② 地形の区画（穴）と敷地の印 ----
            var hole = HoleU; int ci = Mathf.FloorToInt(hole.center.x / SeasideGround.Chunk), cj = Mathf.FloorToInt(hole.center.y / SeasideGround.Chunk);
            var terr = root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "地形（海抜の地面）");
            if (terr != null) log.Add("地形：" + Swap(terr, SeasideGround.ChunkName(ci, cj, 0.5f), t => SeasideGround.BuildOneChunk(t, SeasideBuilder.Folder, ci, cj)));
            var marks = root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "敷地の印（段2〜3）と、競技場の走路の線（下書き）");
            if (marks != null) log.Add("敷地の印：" + Swap(marks.parent, marks.name, t => SeasidePlace.SiteMarksPublic(t, SeasideBuilder.Folder)));
            // ---- ④ 北側のつなぎ ----
            log.Add(Place(top));
            // ---- ③ 草（穴の中と、校内の道の上）を抜く ----
            log.Add(Grass(scene));
            // ---- ⑤ 木 ----
            log.Add(Dan2Stadium3b.RemoveTrees(scene));
            // ---- ⑥ 位置の切り替え ----
            log.Add(AddViews());
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
            return string.Join("\n", log);
        }

        /// <summary>1つの形だけを作り直して入れ替える（一時の親の下に作り、今のシーンの同じ名前の物の形と材質を、作った物に替える）。</summary>
        public static string Swap(Transform scope, string objName, Func<Transform, string> build)
        {
            var dst = scope.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == objName);
            int before = 0; if (dst != null) { var mf0 = dst.GetComponent<MeshFilter>(); if (mf0 != null && mf0.sharedMesh != null) before = mf0.sharedMesh.triangles.Length / 3; }
            var tmp = new GameObject("一時（作り直し）");
            try
            {
                string msg = build(tmp.transform);
                var src = tmp.transform.Cast<Transform>().FirstOrDefault(t => t.name == objName);
                if (dst == null || src == null) return msg + $"（入れ替える物がない：{objName}）";
                var mesh = src.GetComponent<MeshFilter>().sharedMesh; dst.GetComponent<MeshFilter>().sharedMesh = mesh; dst.GetComponent<MeshRenderer>().sharedMaterials = src.GetComponent<MeshRenderer>().sharedMaterials;
                return $"{msg}。{objName}：三角形 {before}→{mesh.triangles.Length / 3}";
            }
            finally { Object.DestroyImmediate(tmp); }
        }

        /// <summary>草（穴の中・校内の道の上・extra の上）を抜く。2026-12-20（その3c-2）：穴は 3つ（SeasideGround.Holes）、extra は東側の道（競技場の中の帯など）。</summary>
        public static string Grass(UnityEngine.SceneManagement.Scene scene, Func<Vector2, bool> extra = null)
        {
            var g = scene.GetRootGameObjects().FirstOrDefault(go => go.name == SeasideGrass.RootName); if (g == null) return "草：なし";
            int removed = 0, chunks = 0;
            foreach (var pb in g.GetComponentsInChildren<PixelBillboards>(true))
            {
                int n0 = pb.cards.Count; var area = Rect.MinMaxRect(P2(-40, 60).x, P2(-40, 60).y, P2(95, 110).x, P2(95, 110).y);
                var keep = pb.cards.Where(cd => { var w = pb.transform.TransformPoint(cd.position); var q = new Vector2(w.x, w.z); return !(SeasideGround.InHole(q.x, q.y) || (area.Contains(q) && OnSchoolPath(q)) || (extra != null && extra(q))); }).ToList();
                if (keep.Count != n0) { pb.cards = keep; removed += n0 - keep.Count; chunks++; EditorUtility.SetDirty(pb); }
            }
            return $"草：抜いた板 {removed}（区画 {chunks}）";
        }

        public const string ViewNear = "（N）北側のつなぎ：斜め上（その3c-1）", ViewStair = "（N）北側のつなぎ：北の階段の近景（その3c-1）", ViewEyeSchool = "（N）北側のつなぎ：平屋の玄関から南（目線。その3c-1）", ViewEyeG3 = "（N）北側のつなぎ：北の門の内から集合の場所（目線。その3c-1）";
        public static LookView NearView => new LookView { name = ViewNear, focus = W(48, 0.7, 52.5), yaw = -15f, pitch = 35f, distance = 9.5f, fov = 30f };
        public static LookView StairView => new LookView { name = ViewStair, focus = W(GX, 0.75, 56.4), yaw = -38f, pitch = 23f, distance = 2.6f, fov = 30f };
        public static string AddViews()
        {
            var views = Object.FindFirstObjectByType<NewTownViews>(); if (views == null) return "位置の切り替え：なし";
            var names = new[] { ViewNear, ViewStair, ViewEyeSchool, ViewEyeG3 };
            var list = views.views.Where(x => !names.Contains(x.name)).ToList();
            list.Add(NearView); list.Add(StairView);
            // 目線（1.5m）：focus を目の高さの先に置き、距離を短く
            list.Add(new LookView { name = ViewEyeSchool, focus = W(GX, HU + 1.5 - 0.6, 66.0), yaw = 180f, pitch = 8f, distance = 7.4f * U, fov = 40f });
            list.Add(new LookView { name = ViewEyeG3, focus = W(44.5, 1.5 - 0.5, 47.0), yaw = 150f, pitch = 6f, distance = 4.5f * U, fov = 40f });
            views.views = list.ToArray(); Array.Resize(ref views.targets, views.views.Length);
            var dd = views.defaultDof.Take(views.views.Length).ToList(); while (dd.Count < views.views.Length) dd.Add(PersonDof.なし); views.defaultDof = dd.ToArray();
            EditorUtility.SetDirty(views);
            return "位置の切り替え：" + string.Join("・", names.Select(n => $"{n}（{Array.FindIndex(views.views, v => v.name == n)}番目）"));
        }
    }
}
