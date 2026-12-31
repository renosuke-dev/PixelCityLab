using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using PixelCity.Cape;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using P = PixelCity.EditorTools.CapePlan;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-31（指示：Phase 4 段2 その3 港の物）：岬の、木の桟橋、石の防波堤2本、階段の両側の石の低い壁、柵4か所。
    /// - 場所・大きさ・向きは、割り付けの箱の表（Cape_Layout.txt の「港」の行。桟橋と防波堤は「イ」）。箱にない数字（板の幅、杭の太さ、壁の厚みなど）は、このファイルだけに書く。
    /// - 長さはドット（1P＝54ドット）。箱の中の座標：x＝箱の横、z＝奥、y＝海の面からの高さ。階段の壁は、階段の座標（CapePlan.Low・High）。
    /// - 石は、岸壁と同じ絵（cape_quaywall）・同じ段の高さ（12ドット）。木とロープの絵は Pipeline/phase4_d3/make_textures.py（Cape1/cape_har_*）。
    /// - 海との合わせ：防波堤と足もとの石は、CapeSea が、岸の線に数える（名前で見分ける）。杭・桟橋の下の暗さ・港の中の波を弱める所は、下の「海」の節。
    /// - 歩く：桟橋の床は、歩ける所の表（CapeWalk）に、平らな面として足す。壁・柱・杭・柵は、歩けない所（Solid）。
    /// メニュー「2」で岬に入る。港の物のない岬は「2m」。
    /// </summary>
    public static class CapeHarbor
    {
        const float D = P.D, Per = P.Person; public const string Root = "港の物", Mole = "防波堤", Rubble = "防波堤の足もとの石", Fences = "港の柵";
        /// <summary>港の物を入れるか（メニュー「2m」と、前の形の岬では、false）。</summary>
        public static bool On = true;
        public static bool Here => GameObject.Find(Root) != null;

        // ================= 箱の表 =================
        public sealed class Box
        {
            public string name; public Vector2 c; public float y, w, d, h, ang; Vector2 A => new Vector2(Mathf.Cos(ang * Mathf.Deg2Rad), Mathf.Sin(ang * Mathf.Deg2Rad));
            /// <summary>箱の座標（ドット）→ 割り付けの場所（P）。</summary>
            public Vector2 At(float x, float z) { var a = A; return c + (a * x + new Vector2(-a.y, a.x) * z) / Per; }
            /// <summary>割り付けの場所 → 箱の座標（ドット）。</summary>
            public Vector2 In(Vector2 q) { var a = A; var e = (q - c) * Per; return new Vector2(Vector2.Dot(e, a), Vector2.Dot(e, new Vector2(-a.y, a.x))); }
            public Matrix4x4 Frame => Matrix4x4.TRS(P.W(c), Quaternion.Euler(0f, P.Yaw - ang, 0f), Vector3.one);
        }
        static Dictionary<string, Box> _rows;
        public static Dictionary<string, Box> Rows { get { if (_rows != null) return _rows; float F(string v) => float.Parse(v, CultureInfo.InvariantCulture); return _rows = File.ReadAllLines(CapeBuilder.Folder + "/Cape_Layout.txt").Select(l => l.Split('\t')).Where(c => c.Length > 9 && (c[0] == "共" || c[0] == "イ") && c[1] == "港").ToDictionary(c => c[2], c => new Box { name = c[2], c = new Vector2(F(c[3]), F(c[4])), y = F(c[5]), w = F(c[6]) * Per, d = F(c[7]) * Per, h = F(c[8]) * Per, ang = F(c[9]) }); } }
        public static Box Pier => Rows["桟橋"]; public static Box[] Moles => new[] { Rows["防波堤1"], Rows["防波堤2"] };

        // ================= 桟橋の数字 =================
        /// <summary>床の上の高さ（岸壁の敷石は 38、縁の石は 39.5）、板の厚み、杭の太さ（半径）、杭のまん中の、床の縁からの出。</summary>
        public const float DeckTop = 38.2f, Plank = 4.9f, PileR = 5.5f, PileOut = 3.3f; const int Bays = 8;
        /// <summary>岸壁の右の縁の線から、海の側へ、どれだけ出ているか（P。中は負）。</summary>
        public static float Off(Vector2 q) { Vector2 a = P.QuayP[4], t = (P.QuayP[5] - a).normalized; return Vector2.Dot(q - a, new Vector2(t.y, -t.x)); }
        /// <summary>桟橋の、z の線が、岸壁の縁から off（ドット）出る所の x。</summary>
        static float Meet(float z, float off) { float a = Off(Pier.At(0, z)), b = Off(Pier.At(1, z)) - a; return (off / Per - a) / b; }
        public sealed class Pile { public float x, z, r, top; public bool rope; public Vector2 q; }
        static List<Pile> _piles;
        public static List<Pile> Piles
        {
            get
            {
                if (_piles != null) return _piles; var g = new System.Random(20261231); float R(float a, float b) => a + (float)g.NextDouble() * (b - a); var b = Pier; var o = new List<Pile>(); float half = b.w * 0.5f, zp = b.d * 0.5f + PileOut;
                for (int i = 0; i <= Bays; i++) foreach (int s in new[] { -1, 1 }) { var p = new Pile { x = (i / (float)Bays - 0.5f) * (b.w - 11f), z = s * zp, r = R(5.2f, 5.9f), top = DeckTop + R(17f, 23f), rope = s < 0 ? i == 0 || i == 4 || i == Bays : i == 6 }; p.q = b.At(p.x, p.z); if (p.rope) p.top = DeckTop + 26f; if (Off(p.q) * Per > 8f) o.Add(p); } return _piles = o;
            }
        }
        /// <summary>係船の柱（先の端の、奥の側）。</summary>
        static Vector2 Bollard => new Vector2(Pier.w * 0.5f - 12f, 15f);
        /// <summary>桟橋の床の上か。</summary>
        public static bool OnDeck(Vector2 q) { var l = Pier.In(q); return l.x < Pier.w * 0.5f && Mathf.Abs(l.y) < Pier.d * 0.5f && Off(q) * Per > 1.5f && l.x > -Pier.w; }

        // ================= 階段の壁の数字 =================
        /// <summary>壁の高さ（段のまん中を通る坂から。0.3P）、笠の石の厚みと幅（見下ろし 30°で 3画素になる太さ）、壁の厚み、端の柱の太さ。</summary>
        public const float WallH = 0.3f * Per, CapT = 5.8f, CapW = 10.5f, WallW = 7.6f, Post = 14f;
        public sealed class Stair { public string name; public Func<float, float, Vector2> at; public float y0, y1, run; public float Y(float x) => y0 + P.Riser * (x / P.Tread + 0.5f); }
        public static readonly Stair[] Stairs = { new Stair { name = "下", at = P.Low, y0 = P.Quay, y1 = P.Mid, run = ((P.Mid - P.Quay) / P.Riser - 1) * P.Tread + 4f }, new Stair { name = "上", at = P.High, y0 = P.Mid, y1 = P.Up, run = ((P.Up - P.Mid) / P.Riser - 1) * P.Tread + 4f } };
        /// <summary>壁のまん中の z：手前（縁の石の上）、奥。</summary>
        static readonly float[] WallZ = { -3.5f, P.StairW + 3.5f };
        /// <summary>端の柱（ランタンを置く台）：階段、まん中の x・z、下の地面、柱のいちばん上。</summary>
        public static IEnumerable<(Stair s, string name, float x, float z, float ground, float top)> Posts() { foreach (var s in Stairs) foreach (float z in WallZ) { yield return (s, $"{s.name}の階段の下の端・{(z < 0 ? "手前" : "奥")}", 6f, z, s.y0, s.y0 + 27f); yield return (s, $"{s.name}の階段の上の端・{(z < 0 ? "手前" : "奥")}", s.run - 5f, z, s.y1, s.y1 + 23f); } }

        // ================= 柵 =================
        /// <summary>柵の線（x・y＝割り付け、z＝高さ）。作りは、CapeBuilder の今の柵と同じ。</summary>
        public static Vector3[][] FenceLines => new[] { "家の柵1", "家の柵2", "家の柵3", "岸壁の柵" }.Select(n => { var b = Rows[n]; bool deep = b.d > b.w; float h = (deep ? b.d : b.w) * 0.5f; Vector2 p = deep ? b.At(0, -h) : b.At(-h, 0), q = deep ? b.At(0, h) : b.At(h, 0); return new[] { new Vector3(p.x, p.y, b.y), new Vector3(q.x, q.y, b.y) }; }).ToArray();

        // ================= 歩けない所 =================
        public static bool Solid(Vector2 q, float ground)
        {
            foreach (var (s, _, x, z, gy, top) in Posts()) if (ground < top && ground > gy - 170f) { var c = s.at(x, z); var u = (s.at(x + 10f, z) - c).normalized; var e = (q - c) * Per; if (Mathf.Abs(Vector2.Dot(e, u)) < Post * 0.5f + 0.8f && Mathf.Abs(e.x * u.y - e.y * u.x) < Post * 0.5f + 0.8f && Mathf.Abs(ground - gy) < 14f) return true; }
            foreach (var l in FenceLines) if (Mathf.Abs(ground - l[0].z) < 6f && P.SegDist(l[0], l[1], q) * Per < 3f) return true;
            if (Mathf.Abs(ground - P.Quay) > 6f) return false; foreach (var p in Piles) if ((p.q - q).magnitude * Per < p.r + 0.5f) return true; var bo = Pier.In(q) - Bollard; if (new Vector2(bo.x, Mathf.Max(0f, Mathf.Abs(bo.y) - 4f)).magnitude < 7f) return true;
            { var a = P.LowStair; var u = (P.Low(10, 0) - a).normalized; var e = (q - a) * Per; float x = Vector2.Dot(e, u), z = -(e.x * u.y - e.y * u.x); if (x > 0f && x < 60f && z > -3.5f - CapW * 0.5f - 0.5f && z < 0f) return true; } return false; // 下の階段の、手前の壁の下の端（笠の石の出まで）
        }

        // ================= 形 =================
        const int Wood = 0, Log = 1, End = 2, Rope = 3, Stone = 4, Rock = 5, Cap = 6, Subs = 7;
        static Material Lit(string name, string tex, float r = 1f, float g = 1f, float b = 1f) => CornerBuilder.Lit("Cape1/M_Cape_" + name, tex, new Color(r, g, b), 0.1f);
        static Material[] Mats() => new[] { Lit("Har_Plank", "Cape1/cape_har_plank.png"), Lit("Har_Pile", "Cape1/cape_har_pile.png"), Lit("Har_End", "Cape1/cape_har_end.png"), Lit("Har_Rope", "Cape1/cape_har_rope.png"), Lit("Har_Stone", "Cape1/cape_quaywall.png", 1f, 0.97f, 0.92f), Lit("Har_Rubble", "Cape1/cape_rock.png", 1.0f, 0.97f, 0.93f), Lit("Har_Cap", "Cape1/cape_quaywall.png", 1.34f, 1.27f, 1.18f) }; // Cap：笠の石。段と同じ明るさだと、固定アングルで、壁と段が見分けられないので、明るくした

        /// <summary>組み立ての道具。点も UV もドット。</summary>
        sealed class Maker
        {
            public readonly PixelMeshBuilder m = new PixelMeshBuilder(Subs); public readonly System.Random g; int _k; public Maker(Material[] mats, int seed) { g = new System.Random(seed); for (int i = 0; i < Subs; i++) m.SetUvScale(i, PixelAssetUtil.UvScaleFor(mats[i])); }
            public float R(float a, float b) => a + (float)g.NextDouble() * (b - a);
            public void Q(int sub, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud, Vector3 n) => m.AddQuadFacing(sub, a * D, b * D, c * D, d * D, ua * D, ub * D, uc * D, ud * D, n);
            public void T(int sub, Vector3 a, Vector3 b, Vector3 c, Vector2 ua, Vector2 ub, Vector2 uc, Vector3 n) { var f = Vector3.Cross(b - a, c - a).normalized; if (Vector3.Dot(f, n) < 0f) f = -f; m.AddTriangle(sub, a * D, b * D, c * D, ua * D, ub * D, uc * D, f); }
            /// <summary>岸壁の石の絵の、上から course 段目の、上の端から d ドットの所。</summary>
            public static Vector2 Co(float u, int course, float d) => new Vector2(u, 96f - course * 12f - d);
            /// <summary>板・角材：axis＝長い向き（0 x、1 y、2 z）。床の板の絵の、1枚ぶん（9ドット）を、長い向きに木目が通るように貼る。</summary>
            public void Bar(Vector3 lo, Vector3 hi, int axis)
            {
                float k = 10f * (_k++ * 5 % 12), sh = g.Next(120); var c = (lo + hi) * 0.5f; var h = (hi - lo) * 0.5f; for (int f = 0; f < 3; f++) foreach (int s in new[] { -1, 1 })
                {
                    int a = f == axis ? (axis + 1) % 3 : axis, b = 3 - f - a; Vector3 n = Vector3.zero, A = Vector3.zero, B = Vector3.zero; n[f] = s; A[a] = h[a]; B[b] = h[b]; var o = c + n * h[f]; float wide = Mathf.Min(2f * h[b], 8.8f), along = f == axis ? 3f : h[a]; Vector2 U(float i, float j) => new Vector2(k + 0.1f + wide * (j + 1f) * 0.5f, sh + along * i); Q(Wood, o - A - B, o - A + B, o + A + B, o + A - B, U(-1, -1), U(-1, 1), U(1, 1), U(1, -1), n);
                }
            }
            /// <summary>板1枚（上から見た多角形 x・z、厚み y0〜y1）。長い向きは z。</summary>
            public void Slab(List<Vector2> p, float y0, float y1)
            {
                float k = 10f * (_k++ * 7 % 12), sh = g.Next(120), x0 = p.Min(q => q.x); Vector3 V(Vector2 q, float y) => new Vector3(q.x, y, q.y); Vector2 U(Vector2 q) => new Vector2(k + 0.1f + Mathf.Min(q.x - x0, 8.8f), q.y + sh); for (int i = 1; i + 1 < p.Count; i++) { T(Wood, V(p[0], y1), V(p[i], y1), V(p[i + 1], y1), U(p[0]), U(p[i]), U(p[i + 1]), Vector3.up); T(Wood, V(p[0], y0), V(p[i], y0), V(p[i + 1], y0), U(p[0]), U(p[i]), U(p[i + 1]), Vector3.down); }
                var mid = p.Aggregate(Vector2.zero, (a, b) => a + b) / p.Count; for (int i = 0; i < p.Count; i++) { Vector2 a = p[i], b = p[(i + 1) % p.Count], o = (a + b) * 0.5f - mid; if ((b - a).sqrMagnitude < 1e-4f) continue; bool end = Mathf.Abs(b.x - a.x) > Mathf.Abs(b.y - a.y); Vector2 S(Vector2 q, float y) => end ? new Vector2(k + 0.1f + Mathf.Min(q.x - x0, 8.8f), sh + y - y0) : new Vector2(k + 0.1f + y - y0, q.y + sh); var t = b - a; var n = new Vector3(t.y, 0, -t.x); if (n.x * o.x + n.z * o.y < 0f) n = -n; Q(Wood, V(a, y0), V(a, y1), V(b, y1), V(b, y0), S(a, y0), S(a, y1), S(b, y1), S(b, y0), n); }
            }
            /// <summary>丸太（8角）。lean＝上の端のずれ。cap＝上の面を張る。</summary>
            public void Cyl(int sub, Vector3 at, float r0, float r1, float y0, float y1, Vector2 lean, bool cap, float turn = 0f, float dv = 0f)
            {
                const int N = 8; float u0 = g.Next(64), len = y1 - y0; Vector3 V(int i, float r, float y) { float a = (i + 0.5f) * Mathf.PI * 2f / N + turn, k = (y - y0) / len; return new Vector3(at.x + Mathf.Cos(a) * r + lean.x * k, y, at.z + Mathf.Sin(a) * r + lean.y * k); } float s = 2f * r0 * Mathf.Sin(Mathf.PI / N), top = cap ? y1 - 1.4f : y1;
                for (int i = 0; i < N; i++) { float am = (i + 1f) * Mathf.PI * 2f / N + turn; var n = new Vector3(Mathf.Cos(am), 0, Mathf.Sin(am)); float ua = u0 + i * s, ub = ua + s; float rt = Mathf.Lerp(r0, r1, (top - y0) / len); Q(sub, V(i, r0, y0), V(i, rt, top), V(i + 1, rt, top), V(i + 1, r0, y0), new Vector2(ua, y0 + dv), new Vector2(ua, top + dv), new Vector2(ub, top + dv), new Vector2(ub, y0 + dv), n); if (!cap) continue; Q(sub, V(i, rt, top), V(i, r1 - 1.2f, y1), V(i + 1, r1 - 1.2f, y1), V(i + 1, rt, top), new Vector2(ua, top + dv), new Vector2(ua, y1 + dv), new Vector2(ub, y1 + dv), new Vector2(ub, top + dv), n + Vector3.up * 0.7f); Vector3 c = new Vector3(at.x + lean.x, y1, at.z + lean.y), a = V(i, r1 - 1.2f, y1), b = V(i + 1, r1 - 1.2f, y1); Vector2 E(Vector3 q) => new Vector2(8f + q.x - c.x, 8f + q.z - c.z); T(End, c, a, b, E(c), E(a), E(b), Vector3.up); }
            }
            /// <summary>杭に巻いたロープ（1本 4ドット）。</summary>
            public void Wind(Vector3 at, float r, float y0, int turns)
            {
                const int N = 8; float y1 = y0 + turns * 4f, ro = r + 1.9f, s = 2f * ro * Mathf.Sin(Mathf.PI / N), v0 = g.Next(8) * 4f; Vector3 V(int i, float q, float y) { float a = (i + 0.5f) * Mathf.PI * 2f / N; return new Vector3(at.x + Mathf.Cos(a) * q, y, at.z + Mathf.Sin(a) * q); }
                for (int i = 0; i < N; i++) { float am = (i + 1f) * Mathf.PI * 2f / N; var n = new Vector3(Mathf.Cos(am), 0, Mathf.Sin(am)); float ua = i * s, ub = ua + s; Q(Rope, V(i, ro, y0), V(i, ro, y1), V(i + 1, ro, y1), V(i + 1, ro, y0), new Vector2(ua, v0), new Vector2(ua, v0 + turns * 4f), new Vector2(ub, v0 + turns * 4f), new Vector2(ub, v0), n); foreach (var (y, d) in new[] { (y0, -1f), (y1, 1f) }) Q(Rope, V(i, r - 1f, y), V(i, ro, y), V(i + 1, ro, y), V(i + 1, r - 1f, y), new Vector2(ua, v0 + 0.5f), new Vector2(ua, v0 + 3.4f), new Vector2(ub, v0 + 3.4f), new Vector2(ub, v0 + 0.5f), Vector3.up * d); }
            }
            /// <summary>石の箱（岸壁の石の絵）。横の面は、上の端が course 段目の上。</summary>
            public void Block(float x0, float x1, float z0, float z1, float y0, float y1, int course, float u0, bool bottom = false, int sub = Stone)
            {
                Vector3 V(float x, float y, float z) => new Vector3(x, y, z); void S(Vector3 a, Vector3 b, float w, float u, Vector3 n) => Q(sub, a, a + Vector3.up * (y1 - y0), b + Vector3.up * (y1 - y0), b, Co(u, course, y1 - y0), Co(u, course, 0), Co(u + w, course, 0), Co(u + w, course, y1 - y0), n);
                S(V(x0, y0, z0), V(x1, y0, z0), x1 - x0, u0, Vector3.back); S(V(x1, y0, z1), V(x0, y0, z1), x1 - x0, u0 + 31f, Vector3.forward); S(V(x0, y0, z1), V(x0, y0, z0), z1 - z0, u0 + 17f, Vector3.left); S(V(x1, y0, z0), V(x1, y0, z1), z1 - z0, u0 + 53f, Vector3.right); foreach (bool up in bottom ? new[] { true, false } : new[] { true }) { float y = up ? y1 : y0; Q(sub, V(x0, y, z0), V(x0, y, z1), V(x1, y, z1), V(x1, y, z0), Co(u0, course + 1, 11.5f), Co(u0, course + 1, 0), Co(u0 + x1 - x0, course + 1, 0), Co(u0 + x1 - x0, course + 1, 11.5f), up ? Vector3.up : Vector3.down); }
            }
        }

        static string BuildPier(Maker k, Maker sea)
        {
            var b = Pier; float half = b.w * 0.5f, hw = b.d * 0.5f; k.m.SetTransform(b.Frame); int planks = 0;
            // 床の板：桟橋を横切る向き。1枚ずつ、幅・長さ・高さを、少しずつ変える。岸壁の側は、縁の石の線で切る
            for (float x = Meet(-hw, 2.3f) - 2f; x < half - 3f;) { float w = Mathf.Min(k.R(8.6f, 9.6f), half - x), z0 = -hw + k.R(-1.8f, 0.8f), z1 = hw + k.R(-0.8f, 1.8f), t = k.R(-0.35f, 0.35f), y = DeckTop + k.R(-0.45f, 0.45f); var p = new List<Vector2> { new Vector2(x - t, z0), new Vector2(x + t, z1), new Vector2(x + w + t, z1), new Vector2(x + w - t, z0) }; var o = new List<Vector2>(); for (int i = 0; i < 4; i++) { Vector2 q = p[i], r = p[(i + 1) % 4]; float fq = Off(b.At(q.x, q.y)) * Per - 2.3f, fr = Off(b.At(r.x, r.y)) * Per - 2.3f; if (fq >= 0f) o.Add(q); if (fq >= 0f != fr >= 0f) o.Add(Vector2.Lerp(q, r, fq / (fq - fr))); } if (o.Count > 2) { k.Slab(o, y - Plank, y); planks++; } x += w + 0.9f; }
            // 床の下：長い梁 3本、杭の間の横の梁、先の端の板
            float under = DeckTop - Plank - 0.4f; foreach (float z in new[] { -hw + 5f, 0f, hw - 5f }) k.Bar(new Vector3(Meet(z, 0.4f) + 4f, under - 7f, z - 3.4f), new Vector3(half - 1f, under, z + 3.4f), 0);
            foreach (float x in Piles.Select(p => p.x).Distinct()) { float z1 = hw + PileOut + 2f; while (z1 > -hw && Off(b.At(x, z1)) * Per < 1f) z1 -= 1f; k.Bar(new Vector3(x - 3.4f, under - 14f, -hw - PileOut - 2f), new Vector3(x + 3.4f, under - 7f, z1), 2); } k.Bar(new Vector3(half - 0.4f, under - 1.5f, -hw - 0.5f), new Vector3(half + 2.8f, DeckTop - 0.6f, hw + 0.5f), 2);
            // 杭：床より 0.3〜0.5P 高く、海の底の下まで。水の中の所は、水の色が付く材質の写しを、0.2ドット外にかぶせる
            foreach (var p in Piles) { var lean = new Vector2(k.R(-1f, 1f), k.R(-1f, 1f)); var at = new Vector3(p.x, 0, p.z); float turn = k.R(0f, 0.7f); k.Cyl(Log, at, p.r, p.r * 0.93f, -34f, p.top, lean, true, turn); sea.m.SetTransform(b.Frame); sea.Cyl(Log, at, p.r + 0.2f, p.r * 0.93f + 0.2f, -34f, p.top, lean, false, turn); if (p.rope) k.Wind(at + new Vector3(lean.x, 0, lean.y) * 0.9f, p.r, p.top - 14.5f, 3); }
            // 係船の柱：短い太い柱と、横に通した棒、根元のロープ
            { var at = new Vector3(Bollard.x, 0, Bollard.y); k.Cyl(Log, at, 5.6f, 5.4f, DeckTop - 1f, DeckTop + 19f, Vector2.zero, true, 0.2f); k.Bar(new Vector3(at.x - 2.7f, DeckTop + 10.5f, at.z - 10.5f), new Vector3(at.x + 2.7f, DeckTop + 16.2f, at.z + 10.5f), 2); k.Wind(at, 5.6f, DeckTop + 1f, 2); } k.m.SetTransform(null); sea.m.SetTransform(null); return $"桟橋：板 {planks}枚、杭 {Piles.Count}本（ロープ {Piles.Count(p => p.rope)}）";
        }

        static void BuildMole(Maker k, Box b)
        {
            // 岸壁の縁と同じ作り：石積みの壁（下ほど、少し広い）、上に厚み 6 の縁の石。上の面は平ら（石 3列）
            k.m.SetTransform(b.Frame); float hx = b.w * 0.5f, hz = b.d * 0.5f, top = b.y + b.h, y0 = top - 6f, yb = -8f; Vector3 V(float x, float y, float z) => new Vector3(x, y, z); void Side(Vector2 a, Vector2 c, Vector2 o, float u) { float l = (c - a).magnitude; Vector3 W(Vector2 q, float y) { float e = y >= y0 - 0.01f ? -1.6f : 1.4f; return V(q.x + (Mathf.Sign(q.x)) * e, y, q.y + Mathf.Sign(q.y) * e); } k.Q(Stone, W(a, yb), W(a, y0), W(c, y0), W(c, yb), new Vector2(u, yb), new Vector2(u, y0), new Vector2(u + l, y0), new Vector2(u + l, yb), V(o.x, 0.05f, o.y)); k.Q(Stone, V(a.x, y0, a.y), V(a.x, top, a.y), V(c.x, top, c.y), V(c.x, y0, c.y), Maker.Co(u, 2, 7), Maker.Co(u, 2, 0), Maker.Co(u + l, 2, 0), Maker.Co(u + l, 2, 7), V(o.x, 0, o.y)); Vector2 i = (a + c) * 0.5f; k.Q(Stone, V(a.x, y0, a.y), V(a.x - Mathf.Sign(a.x) * 2f, y0, a.y - Mathf.Sign(a.y) * 2f), V(c.x - Mathf.Sign(c.x) * 2f, y0, c.y - Mathf.Sign(c.y) * 2f), V(c.x, y0, c.y), Maker.Co(u, 4, 2), Maker.Co(u, 4, 0), Maker.Co(u + l, 4, 0), Maker.Co(u + l, 4, 2), Vector3.down); }
            Vector2 A = new Vector2(-hx, -hz), B = new Vector2(hx, -hz), C = new Vector2(hx, hz), E = new Vector2(-hx, hz); Side(A, B, Vector2.down, 0f); Side(B, C, Vector2.right, 37f); Side(C, E, Vector2.up, 11f); Side(E, A, Vector2.left, 61f);
            float w = b.d / 3f; for (int r = 0; r < 3; r++) { float z = -hz + r * w; int c = new[] { 2, 5, 3 }[r]; float u = r * 23f; k.Q(Stone, V(-hx, top, z), V(-hx, top, z + w), V(hx, top, z + w), V(hx, top, z), Maker.Co(u, c, 11.9f), Maker.Co(u, c, 0.1f), Maker.Co(u + b.w, c, 0.1f), Maker.Co(u + b.w, c, 11.9f), Vector3.up); }
            float e = Head(b); k.Block(e - 8.5f, e + 8.5f, -8.5f, 8.5f, top, top + 7f, 1, 9f); k.Block(e - 10f, e + 10f, -10f, 10f, top + 7f, top + 12.8f, 6, 40f, true); k.m.SetTransform(null);
        }
        /// <summary>防波堤の先の端（2本の間の、港の口の側）の、ランタンを置く台の x（箱の座標）。</summary>
        public static float Head(Box b) => (b.name.EndsWith("1") ? 1f : -1f) * (b.w * 0.5f - 13f);

        /// <summary>防波堤の足もとの石：沖（奥）の側と、両方の端に、大きさの違う石を並べる。港の口の角だけ、手前にも少し。台の縁から出ない所だけ。</summary>
        static int BuildRubble(Maker k)
        {
            int n = 0; foreach (var b in Moles)
            {
                float hx = b.w * 0.5f, hz = b.d * 0.5f, mouth = Mathf.Sign(Head(b)); void Put(float x, float z, float rad)
                {
                    var q = b.At(x, z); if (!P.Inside(P.Base, q) || P.EdgeDist(P.Base, q) * Per < rad * 1.2f + 2.5f) return; n++; const int N = 7; float a0 = k.R(0, 6.28f), top = rad * k.R(0.65f, 1.05f), u0 = k.g.Next(90), v0 = k.g.Next(90); float[] rr = { 1.16f, 1.02f, 0.70f }, yy = { -13f, top * 0.35f, top * 0.86f }; var v = new Vector3[3, N]; var o = P.W(q) / D; for (int j = 0; j < 3; j++) for (int i = 0; i < N; i++) { float a = a0 + (i + k.R(-0.24f, 0.24f)) * Mathf.PI * 2f / N, r = rad * rr[j] * k.R(0.86f, 1.1f); v[j, i] = new Vector3(o.x + Mathf.Cos(a) * r, yy[j] * (j > 0 ? k.R(0.85f, 1.1f) : 1f), o.z + Mathf.Sin(a) * r); }
                    Vector2 U(Vector3 p, bool flat, bool alongX) => flat ? new Vector2(p.x + u0, p.z + v0) : new Vector2((alongX ? p.x : p.z) + u0, p.y + v0); for (int j = 0; j < 2; j++) for (int i = 0; i < N; i++) { Vector3 a = v[j, i], c = v[j + 1, i], d = v[j + 1, (i + 1) % N], e = v[j, (i + 1) % N], f = (a + d) * 0.5f - new Vector3(o.x, 0, o.z); f.y = 0.5f; bool ax = Mathf.Abs(f.z) > Mathf.Abs(f.x); k.T(Rock, a, c, d, U(a, false, ax), U(c, false, ax), U(d, false, ax), f); k.T(Rock, a, d, e, U(a, false, ax), U(d, false, ax), U(e, false, ax), f); }
                    var pk = new Vector3(o.x + k.R(-1f, 1f), top, o.z + k.R(-1f, 1f)); for (int i = 0; i < N; i++) k.T(Rock, v[2, i], v[2, (i + 1) % N], pk, U(v[2, i], true, true), U(v[2, (i + 1) % N], true, true), U(pk, true, true), Vector3.up);
                }
                for (float x = -hx + 4f; x < hx; x += k.R(8f, 14f)) { float rad = k.R(5.5f, 9.5f); Put(x, hz + rad * 0.55f + k.R(0f, 2f), rad); if (k.R(0, 1) < 0.6f) { rad = k.R(4f, 6.5f); Put(x + 5f, hz + 13f + k.R(0f, 5f), rad); } }
                foreach (float s in new[] { -1f, 1f }) { for (float z = -hz; z < hz + 6f; z += k.R(8f, 12f)) { float rad = k.R(5.5f, 9.5f); Put(s * (hx + rad * 0.6f + k.R(0f, 2f)), z, rad); if (k.R(0, 1) < 0.55f) { rad = k.R(4f, 6f); Put(s * (hx + 14f + k.R(0f, 5f)), z + 4f, rad); } } }
                for (float x = 0f; x < 30f; x += k.R(8f, 12f)) { float rad = k.R(4.5f, 7.5f); Put(mouth * (hx - x), -hz - rad * 0.55f, rad); }
            } return n;
        }

        static void BuildWall(Maker k, Stair s)
        {
            Vector3 V(float x, float z, float y) { var w = P.W(s.at(x, z)) / D; w.y = y; return w; } Vector3 ox = (V(1, 0, 0) - V(0, 0, 0)).normalized, oz = (V(0, 1, 0) - V(0, 0, 0)).normalized; float slope = P.Riser / P.Tread, len = Mathf.Sqrt(1f + slope * slope), x0 = 11f, x1 = s.run - 10f; int side = 0; foreach (float zc in WallZ)
            {
                float u = 40f * side++; float T(float x) => s.Y(x) + WallH; float za = zc - WallW * 0.5f, zb = zc + WallW * 0.5f, ca = zc - CapW * 0.5f, cb = zc + CapW * 0.5f; Vector2 F(float x, float y) => new Vector2(x + u, y);
                // 壁：石積みの段は、下の階段の横の壁と、続けて見えるように、水平。笠の石：坂に沿った、平たい石
                foreach (var (z, d) in new[] { (za, -1f), (zb, 1f) }) { float lo0 = T(x0) - WallH - 7f, lo1 = T(x1) - WallH - 7f, hi0 = T(x0) - CapT + 0.3f, hi1 = T(x1) - CapT + 0.3f; k.Q(Stone, V(x0, z, lo0), V(x0, z, hi0), V(x1, z, hi1), V(x1, z, lo1), F(x0, lo0), F(x0, hi0), F(x1, hi1), F(x1, lo1), oz * d); }
                float L0 = x0 * len + u, L1 = x1 * len + u; var up = (Vector3.up - ox * slope).normalized; k.Q(Cap, V(x0, ca, T(x0)), V(x0, cb, T(x0)), V(x1, cb, T(x1)), V(x1, ca, T(x1)), Maker.Co(L0, 2, CapW + 0.6f), Maker.Co(L0, 2, 0.1f), Maker.Co(L1, 2, 0.1f), Maker.Co(L1, 2, CapW + 0.6f), up);
                foreach (var (z, d) in new[] { (ca, -1f), (cb, 1f) }) { k.Q(Cap, V(x0, z, T(x0) - CapT), V(x0, z, T(x0)), V(x1, z, T(x1)), V(x1, z, T(x1) - CapT), Maker.Co(L0, 2, 6f), Maker.Co(L0, 2, 0f), Maker.Co(L1, 2, 0f), Maker.Co(L1, 2, 6f), oz * d); float zi = d < 0 ? za : zb; k.Q(Cap, V(x0, z, T(x0) - CapT), V(x0, zi, T(x0) - CapT), V(x1, zi, T(x1) - CapT), V(x1, z, T(x1) - CapT), Maker.Co(L0, 4, 2f), Maker.Co(L0, 4, 0f), Maker.Co(L1, 4, 0f), Maker.Co(L1, 4, 2f), -up); }
            }
            foreach (var p in Posts()) { if (p.s != s) continue; var at = s.at(p.x, p.z); var e = s.at(p.x + 10f, p.z) - at; float ang = Mathf.Atan2(e.y, e.x) * Mathf.Rad2Deg; k.m.SetTransform(Matrix4x4.TRS(P.W(at), Quaternion.Euler(0f, P.Yaw - ang, 0f), Vector3.one)); float h = Post * 0.5f, c = h + 1.8f, low = Mathf.Min(p.ground, s.Y(p.x)) - 10f; k.Block(-h, h, -h, h, low, p.top - CapT, 1 + k.g.Next(3), k.g.Next(60)); k.Block(-c, c, -c, c, p.top - CapT, p.top, 5 + k.g.Next(2), k.g.Next(60), true, Cap); k.m.SetTransform(null); }
        }

        // ================= 岬に置く =================
        public static string Put(Func<string, Transform> root, Action<string, int> count)
        {
            _rows = null; _piles = null; var mats = Mats(); string log = "\n港の物："; int tri = 0; void Add(string name, Maker k, Material[] ms, bool shadow = true) { var used = k.m.KeepUsed(ms); var g = new GameObject(name); g.transform.SetParent(root(Root), false); var mesh = PixelAssetUtil.SaveMesh(k.m, $"{CapeBuilder.Folder}/港_{name}_Mesh.asset"); g.AddComponent<MeshFilter>().sharedMesh = mesh; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterials = used; r.shadowCastingMode = shadow ? ShadowCastingMode.On : ShadowCastingMode.Off; tri += mesh.triangles.Length / 3; log += $"{name} 三角形 {mesh.triangles.Length / 3}・"; count("港の物", 1); }
            var pier = new Maker(mats, 301); var wet = new Maker(mats, 302); string p = BuildPier(pier, wet); Add("桟橋", pier, mats); AddWet(root, wet, ref log); var mole = new Maker(mats, 303); foreach (var b in Moles) BuildMole(mole, b); Add(Mole, mole, mats); var rub = new Maker(mats, 304); int stones = BuildRubble(rub); Add(Rubble, rub, mats);
            foreach (var s in Stairs) { var k = new Maker(mats, 305); BuildWall(k, s); Add($"階段の壁（{s.name}）", k, mats); } return log + $"合計 {tri}。{p}、足もとの石 {stones}個";
        }
        /// <summary>杭の、水の中の所：海の材質（CapeSea。海の面より上は、シェーダーが切る）。絵は、杭の木。</summary>
        static void AddWet(Func<string, Transform> root, Maker k, ref string log)
        {
            var src = new Mesh(); k.m.WriteTo(src); var m2 = new Mesh { name = "港_杭の水の中" }; var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector4>(); var t = src.triangles; var sv = src.vertices; var sn = src.normals; var su = src.uv; var id = new List<int>(); foreach (int i in t) { id.Add(v.Count); v.Add(sv[i]); n.Add(sn[i]); uv.Add(new Vector4(su[i].x * 0.5f, su[i].y * 0.5f, 1f, -1f)); } /* UV は、絵 64ドットに対する割合 → マス（128ドット） */
            string path = $"{CapeBuilder.Folder}/港_杭の水の中_Mesh.asset"; var a = AssetDatabase.LoadAssetAtPath<Mesh>(path); bool fresh = a == null; if (fresh) a = m2; a.Clear(); a.name = "港_杭の水の中_Mesh"; a.SetVertices(v); a.SetNormals(n); a.SetUVs(0, uv); a.SetTriangles(id, 0); a.RecalculateBounds(); if (fresh) AssetDatabase.CreateAsset(a, path); else EditorUtility.SetDirty(a); UnityEngine.Object.DestroyImmediate(src); var g = new GameObject(PilesWet); g.transform.SetParent(root(Root), false); g.AddComponent<MeshFilter>().sharedMesh = a; var r = g.AddComponent<MeshRenderer>(); r.shadowCastingMode = ShadowCastingMode.Off; log += $"{PilesWet} 三角形 {id.Count / 3}・";
        }
        public const string PilesWet = "杭（水の中）", PierTex = "Cape1/cape_har_pile.png";

        /// <summary>試し用：開いている岬のシーン（再生していないとき）の、港の物と海だけを作り直す。保存はしない。</summary>
        public static string Try() { Transform Of(string n) { var o = UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects().FirstOrDefault(q => q.name == n); return (o != null ? o : new GameObject(n)).transform; } var old = GameObject.Find(Root); if (old != null) UnityEngine.Object.DestroyImmediate(old); return Put(Of, (a, n) => { }) + "\n" + CapeSea.Put(Of) + "\n" + CapeSea.Use(CapeSea.Saved); }

        // ================= 海 =================
        /// <summary>防波堤の中か（水を動かすます目で、岩と同じにする）。</summary>
        public static bool InMole(Vector2 q) { foreach (var b in Moles) { var l = b.In(q); if (Mathf.Abs(l.x) < b.w * 0.5f && Mathf.Abs(l.y) < b.d * 0.5f) return true; } return false; }
        public static bool InPile(Vector2 q) { foreach (var p in Piles) if ((p.q - q).sqrMagnitude * Per * Per < p.r * p.r) return true; return false; }
        /// <summary>海の底の石を置かない所か（杭のまわり、防波堤のまわり）。</summary>
        public static bool Near(Vector2 q, float rad) { foreach (var p in Piles) if ((p.q - q).magnitude < rad + p.r / Per) return true; foreach (var b in Moles) { var l = b.In(q); if (Mathf.Abs(l.x) < b.w * 0.5f + 10f + rad * Per && Mathf.Abs(l.y) < b.d * 0.5f + 10f + rad * Per) return true; } return false; }
        /// <summary>桟橋の下の暗さ（0〜1。海の絵の「屋根の下の暗さ」に入れる）。</summary>
        public static float Shade(Vector2 q) { var l = Pier.In(q); float x = Mathf.Min(Pier.w * 0.5f - l.x, Off(q) * Per + 8f), z = Pier.d * 0.5f - Mathf.Abs(l.y); return l.x < -Pier.w ? 0f : 0.80f * Mathf.Clamp01((Mathf.Min(x, z) + 4f) / 7f); }
        /// <summary>
        /// 港の中（桟橋より奥、2本の防波堤より手前、右は桟橋の先と防波堤2 の右の端を結ぶ線まで）の、波を弱める強さ（1刻みあたり。0 なら、何もしない）。
        /// 足した理由：うねりは、手前の沖から奥へ進むので、奥の縁にある防波堤だけでは、内側の波が小さくならない（測った値は、報告に）。まわりの 1.6P で、なめらかに 0 へ。
        /// </summary>
        public const float CalmMost = 0.006f;
        public static float Calm(Vector2 q)
        {
            float a = Pier.In(q).y / Per - 0.2f; Vector2 t = Pier.At(Pier.w * 0.5f, 0), m = Moles[1].At(Moles[1].w * 0.5f, 0), u = (m - t).normalized; float c = u.y * (t.x - q.x) + u.x * (q.y - t.y); /* 右の線の、内側が正 */ float d = Mathf.Min(a, c, Off(q) + 1.6f); return CalmMost * Mathf.SmoothStep(0f, 1f, d / 1.6f);
        }
    }
}
