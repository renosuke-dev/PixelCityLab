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
    /// 2026-12-31（指示：Phase 4 段2 その3 港の物）：岬の、木の桟橋、石の防波堤、階段の両側の石の低い壁、柵4か所。
    /// 2027-01-01（指示：段2 その3b 直し）：防波堤を、うねりの来る側（手前〜右）へ移した。主の防波堤は、岸壁の右手前の角につながり、弧を描いて奥へ折れる（上を歩ける）。副の防波堤は、崖の根元から。沖の側に、波を消す石を積む。階段の壁と柱は、段の幅の外側へ出した。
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
        public static Box Pier => Rows["桟橋"];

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
        /// <summary>段の両わきの、縁の石の幅（CapeBuilder の Stair と同じ）。壁は、その外側に立てる（その3b。段と縁の石に、壁も柱もかからないように）。</summary>
        const float Curb = 7f;
        /// <summary>壁のまん中の z：手前（階段の横の面の外）、奥（崖との間の石の上）。</summary>
        static readonly float[] WallZ = { -Curb - WallW * 0.5f, P.StairW + CapW * 0.5f + 0.3f }; /* 奥の柱は太いので、さらに外へ（PostZ） */ static float PostZ(float z) => z < 0f ? z : P.StairW + Post * 0.5f + 1.8f + 0.3f;
        /// <summary>端の柱（ランタンを置く台）：階段、まん中の x・z、下の地面、柱のいちばん上。上の石の出（8.8）まで入れて、上り口・踊り場の石畳と、段に、かからない所。</summary>
        public static IEnumerable<(Stair s, string name, float x, float z, float ground, float top)> Posts() { foreach (var s in Stairs) foreach (float z in WallZ) { yield return (s, $"{s.name}の階段の下の端・{(z < 0 ? "手前" : "奥")}", 9f, PostZ(z), s.y0, s.y0 + 27f); yield return (s, $"{s.name}の階段の上の端・{(z < 0 ? "手前" : "奥")}", s.run - 9f, PostZ(z), s.y1, s.y1 + 23f); } }

        // ================= 柵 =================
        /// <summary>柵の線（x・y＝割り付け、z＝高さ）。作りは、CapeBuilder の今の柵と同じ。</summary>
        public static Vector3[][] FenceLines => new[] { "家の柵1", "家の柵2", "家の柵3", "岸壁の柵" }.Select(n => { var b = Rows[n]; bool deep = b.d > b.w; float h = (deep ? b.d : b.w) * 0.5f; Vector2 p = deep ? b.At(0, -h) : b.At(-h, 0), q = deep ? b.At(0, h) : b.At(h, 0); return new[] { new Vector3(p.x, p.y, b.y), new Vector3(q.x, q.y, b.y) }; }).ToArray();

        // ================= 歩けない所 =================
        public static bool Solid(Vector2 q, float ground)
        {
            foreach (var (s, _, x, z, gy, top) in Posts()) if (ground < top && ground > gy - 170f) { var c = s.at(x, z); var u = (s.at(x + 10f, z) - c).normalized; var e = (q - c) * Per; if (Mathf.Abs(Vector2.Dot(e, u)) < Post * 0.5f + 2.3f && Mathf.Abs(e.x * u.y - e.y * u.x) < Post * 0.5f + 2.3f && Mathf.Abs(ground - gy) < 14f) return true; }
            foreach (var l in FenceLines) if (Mathf.Abs(ground - l[0].z) < 6f && P.SegDist(l[0], l[1], q) * Per < 5f) return true;
            if (Mathf.Abs(ground - P.Quay) > 6f) return false; foreach (var m in Moles) if (m.walk) { var l = m.Local(q) - new Vector2(Head(m), -HeadOut(m) / Per); if (Mathf.Max(Mathf.Abs(l.x), Mathf.Abs(l.y)) * Per < 10.5f) return true; } foreach (var p in Piles) if ((p.q - q).magnitude * Per < p.r + 0.5f) return true; var bo = Pier.In(q) - Bollard; if (new Vector2(bo.x, Mathf.Max(0f, Mathf.Abs(bo.y) - 4f)).magnitude < 7f) return true;
            { var a = P.LowStair; var u = (P.Low(10, 0) - a).normalized; var e = (q - a) * Per; float x = Vector2.Dot(e, u), z = -(e.x * u.y - e.y * u.x); if (x > 0f && x < 60f && z > WallZ[0] - CapW * 0.5f - 0.5f && z < 0f) return true; } return false; // 下の階段の、手前の壁の下の端（笠の石の出まで）
        }

        // ================= 形 =================
        const int Wood = 0, Log = 1, End = 2, Rope = 3, Stone = 4, Rock = 5, Cap = 6, Iron = 7, Subs = 8;
        static Material Lit(string name, string tex, float r = 1f, float g = 1f, float b = 1f) => CornerBuilder.Lit("Cape1/M_Cape_" + name, tex, new Color(r, g, b), 0.1f);
        static Material[] Mats() => new[] { Lit("Har_Plank", "Cape1/cape_har_plank.png"), Lit("Har_Pile", "Cape1/cape_har_pile.png"), Lit("Har_End", "Cape1/cape_har_end.png"), Lit("Har_Rope", "Cape1/cape_har_rope.png"), Lit("Har_Stone", "Cape1/cape_quaywall.png", 1f, 0.97f, 0.92f), Lit("Har_Rubble", "Cape1/cape_rock.png", 1.38f, 1.28f, 1.20f), Lit("Har_Cap", "Cape1/cape_quaywall.png", 1.34f, 1.27f, 1.18f), Lit("Har_Iron", "Cape1/cape_har_pile.png", 0.30f, 0.30f, 0.36f) }; // Cap：笠の石。段と同じ明るさだと、固定アングルで、壁と段が見分けられないので、明るくした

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

        // ================= 防波堤（その3b） =================
        /// <summary>防波堤1本：まん中の線（割り付けの場所）と、幅の半分（P）。left＝港の側が、進む向きの左か。</summary>
        public sealed class Mole1
        {
            public string name; public List<Vector2> c = new List<Vector2>(); public List<float> half = new List<float>(), s = new List<float>(); public float top; public bool left, walk; public float Len => s[s.Count - 1];
            public Vector2 T(int i) => (c[Mathf.Min(i + 1, c.Count - 1)] - c[Mathf.Max(i - 1, 0)]).normalized;
            /// <summary>港の側へ向く、横の向き。</summary>
            public Vector2 In(int i) { var t = T(i); return left ? new Vector2(-t.y, t.x) : new Vector2(t.y, -t.x); }
            public (Vector2 q, Vector2 t, Vector2 inn, float half) At(float d) { int i = 0; while (i < c.Count - 2 && s[i + 1] < d) i++; float k = (d - s[i]) / (s[i + 1] - s[i]); var t = Vector2.Lerp(T(i), T(i + 1), k).normalized; return (Vector2.LerpUnclamped(c[i], c[i + 1], k), t, left ? new Vector2(-t.y, t.x) : new Vector2(t.y, -t.x), Mathf.Lerp(half[i], half[i + 1], k)); }
            /// <summary>まん中の線の、どこか（道のり。始めの前は負、先の先は Len より大きい）と、横の離れ（港の側が正。P）。</summary>
            public Vector2 Local(Vector2 q) { float best = 1e9f; var o = Vector2.zero; for (int i = 0; i + 1 < c.Count; i++) { Vector2 e = c[i + 1] - c[i]; float l = e.magnitude, u = Vector2.Dot(q - c[i], e) / l, w = i == 0 ? u : Mathf.Max(u, 0f); w = i == c.Count - 2 ? w : Mathf.Min(w, l); var n = left ? new Vector2(-e.y, e.x) / l : new Vector2(e.y, -e.x) / l; float d = (q - c[i] - e / l * Mathf.Clamp(u, 0f, l)).sqrMagnitude; if (d < best) { best = d; o = new Vector2(s[i] + w, Vector2.Dot(q - c[i], n)); } } return o; }
            /// <summary>上の面の中か（more＝外へ広げる量。P）。</summary>
            public bool On(Vector2 q, float more = 0f) { if (q.x < _lo.x - more || q.x > _hi.x + more || q.y < _lo.y - more || q.y > _hi.y + more) return false; var l = Local(q); if (l.x < -more || l.x > Len + more) return false; return Mathf.Abs(l.y) < At(Mathf.Clamp(l.x, 0f, Len)).half + more; }
            Vector2 _lo, _hi; public Mole1 Done() { s.Clear(); s.Add(0f); for (int i = 1; i < c.Count; i++) s.Add(s[i - 1] + (c[i] - c[i - 1]).magnitude); float m = half.Max(); _lo = new Vector2(c.Min(q => q.x) - m, c.Min(q => q.y) - m); _hi = new Vector2(c.Max(q => q.x) + m, c.Max(q => q.y) + m); return this; }
        }
        static Mole1[] _moles;
        /// <summary>主（根元の箱と、先の箱を、中心線の交わる所へ向かう弧でつなぐ）と、副（箱1つ）。箱の w が、長さ。</summary>
        public static Mole1[] Moles
        {
            get
            {
                if (_moles != null) return _moles; const float Step = 0.2f; Box a = Rows["防波堤（主）の根元"], b = Rows["防波堤（主）の先"], e = Rows["防波堤（副）"]; Vector2 E(Box x, float s) => x.At(s * x.w * 0.5f, 0f); var m = new Mole1 { name = "主", top = a.y + a.h, left = true, walk = true }; void Line(Mole1 o, Vector2 p, Vector2 q, float h0, float h1, bool last) { int n = Mathf.Max(1, Mathf.RoundToInt((q - p).magnitude / Step)); for (int i = 0; i < n + (last ? 1 : 0); i++) { o.c.Add(Vector2.Lerp(p, q, i / (float)n)); o.half.Add(Mathf.Lerp(h0, h1, i / (float)n)); } }
                Vector2 a0 = E(a, -1f), a1 = E(a, 1f), b0 = E(b, -1f), b1 = E(b, 1f), u = (a1 - a0).normalized, v = (b1 - b0).normalized; float k = ((b0.x - a1.x) * v.y - (b0.y - a1.y) * v.x) / (u.x * v.y - u.y * v.x); var x = a1 + u * k; float ha = a.d * 0.5f / Per, hb = b.d * 0.5f / Per; Line(m, a0, a1, ha, ha, false); const int N = 28; for (int i = 0; i < N; i++) { float t = i / (float)N; m.c.Add((1 - t) * (1 - t) * a1 + 2f * t * (1 - t) * x + t * t * b0); m.half.Add(Mathf.Lerp(ha, hb, t)); } Line(m, b0, b1, hb, hb, true); m.Done();
                var s2 = new Mole1 { name = "副", top = e.y + e.h, left = false }; Line(s2, E(e, -1f), E(e, 1f), e.d * 0.5f / Per, e.d * 0.5f / Per, true); return _moles = new[] { m, s2.Done() };
            }
        }
        /// <summary>陸（岸壁）の中に、かくれる所か。</summary>
        static bool Buried(Vector2 q, float deep) => P.Inside(P.QuayP, q) && P.EdgeDist(P.QuayP, q) > deep;
        /// <summary>先の端の、ランタンを置く台のまん中（道のり）。</summary>
        public static float Head(Mole1 m) => m.Len - 13f / Per;
        /// <summary>台を、沖の側へ寄せる量（ドット）。主の防波堤だけ（港の側を、人が通って、先の端まで行けるように）。</summary>
        static float HeadOut(Mole1 m) => m.walk ? 7f : 0f;
        /// <summary>台の上の面のまん中（場所と、高さ〔ドット〕）。ランタンを置く。</summary>
        public static (Vector2 at, float y) HeadTop(Mole1 m) { var h = m.At(Head(m)); return (h.q - h.inn * (HeadOut(m) / Per), m.top + 12.8f); }
        /// <summary>防波堤のまわりの線：沖の側を、根元から先へ、先の端を回って、港の側を、根元へ。p＝場所、m＝外への向き（角では、2つの面の和）。</summary>
        static List<(Vector2 p, Vector2 m)> Around(Mole1 m)
        {
            var o = new List<(Vector2, Vector2)>(); int n = m.c.Count; for (int i = 0; i < n; i++) { var d = -m.In(i); o.Add((m.c[i] + d * m.half[i], i == n - 1 ? d + m.T(i) : d)); } for (int i = n - 1; i >= 0; i--) { var d = m.In(i); o.Add((m.c[i] + d * m.half[i], i == n - 1 ? d + m.T(i) : d)); } return o;
        }
        /// <summary>港の側の小さい階段：始めの道のり（P）、段の数、段の長さ・出・高さ（ドット）。</summary>
        const float StepAt = 4.6f, StepLen = 11f, StepOut = 18f; const int StepN = 4;
        static bool OnSteps(Mole1 m, Vector2 q) { if (!m.walk) return false; var l = m.Local(q); float h = m.At(StepAt).half; return l.x > StepAt && l.x < StepAt + StepN * StepLen / Per && l.y > h - 0.02f && l.y < h + StepOut / Per; }

        static void BuildMole(Maker k, Mole1 m)
        {
            // 岸壁の縁と同じ作り：石積みの壁（下ほど、少し広い）、上に厚み 6 の縁の石。上の面は平ら（石 5列）
            float top = m.top, y0 = top - 6f, yb = -8f; Vector3 W(Vector2 q, Vector2 o, float e, float y) { var w = P.W(q + o * (e / Per)) / D; w.y = y; return w; } var c = Around(m); int cap = c.Count - 1; if (!m.walk) c.Add(c[0]); /* 副の根元の端：崖の裏（奥）から見えるので、ふさぐ */ float u = 0f; for (int i = 0; i + 1 < c.Count; i++)
            {
                var (a, ma) = c[i]; var (b, mb) = c[i + 1]; float l = (b - a).magnitude * Per; if (l < 0.01f) continue; if (Buried(a, 0.1f) && Buried(b, 0.1f)) { u += l; continue; } var f = P.Dir(new Vector2(ma.x + mb.x, ma.y + mb.y)).normalized; if (i == m.c.Count - 1) f = P.Dir(m.T(m.c.Count - 1)); else if (i == cap) f = -P.Dir(m.T(0)); float v = u + l;
                k.Q(Stone, W(a, ma, 1.4f, yb), W(a, ma, -1.6f, y0), W(b, mb, -1.6f, y0), W(b, mb, 1.4f, yb), new Vector2(u, yb), new Vector2(u, y0), new Vector2(v, y0), new Vector2(v, yb), f + Vector3.up * 0.05f); k.Q(Stone, W(a, ma, 0f, y0), W(a, ma, 0f, top), W(b, mb, 0f, top), W(b, mb, 0f, y0), Maker.Co(u, 2, 7), Maker.Co(u, 2, 0), Maker.Co(v, 2, 0), Maker.Co(v, 2, 7), f); k.Q(Stone, W(a, ma, 0f, y0), W(a, ma, -2f, y0), W(b, mb, -2f, y0), W(b, mb, 0f, y0), Maker.Co(u, 4, 2), Maker.Co(u, 4, 0), Maker.Co(v, 4, 0), Maker.Co(v, 4, 2), Vector3.down); u = v;
            }
            const int Rows5 = 5; int[] course = { 6, 3, 5, 2, 6 }; for (int i = 0; i + 1 < m.c.Count; i++) for (int r = 0; r < Rows5; r++) { Vector3 G(int j, float t) { var q = m.c[j] + m.In(j) * (m.half[j] * (2f * t - 1f)); return W(q, Vector2.zero, 0f, P.Inside(P.QuayP, q) ? top - 0.6f : top); } /* 岸壁の敷石の下では、少し下げる */ float ua = m.s[i] * Per + r * 23f, ub = m.s[i + 1] * Per + r * 23f, t0 = r / (float)Rows5, t1 = (r + 1f) / Rows5; if (Buried(m.c[i], 0.6f) && Buried(m.c[i + 1], 0.6f)) continue; k.Q(Stone, G(i, t0), G(i, t1), G(i + 1, t1), G(i + 1, t0), Maker.Co(ua, course[r], 11.9f), Maker.Co(ua, course[r], 0.1f), Maker.Co(ub, course[r], 0.1f), Maker.Co(ub, course[r], 11.9f), Vector3.up); }
            // 先の端の、ランタンを置く台
            Matrix4x4 Frame(float at) { var (q, t, _, _) = m.At(at); return Matrix4x4.TRS(P.W(q), Quaternion.Euler(0f, P.Yaw - Mathf.Atan2(t.y, t.x) * Mathf.Rad2Deg, 0f), Vector3.one); } float hz = -HeadOut(m); k.m.SetTransform(Frame(Head(m))); k.Block(-8.5f, 8.5f, hz - 8.5f, hz + 8.5f, top, top + 7f, 1, 9f); k.Block(-10f, 10f, hz - 10f, hz + 10f, top + 7f, top + 12.8f, 6, 40f, true);
            // 港の側：水ぎわへ下りる小さい階段と、船をつなぐ輪 2つ
            if (m.walk) { k.m.SetTransform(Frame(StepAt)); float h = m.At(StepAt).half * Per; for (int i = 0; i < StepN; i++) k.Block(i * StepLen, (i + 1) * StepLen, h - 1.6f, h + StepOut, -8f, top - (i + 1) * 8f, 1 + i % 3, 13f * i); foreach (float at in new[] { StepAt - 1.1f, StepAt + 2.4f }) { k.m.SetTransform(Frame(at)); Ring(k, new Vector3(0f, 21f, m.At(at).half * Per + 1.2f), 6.5f, 1.7f); } } k.m.SetTransform(null);
        }
        /// <summary>壁に掛かる輪（8角。太さは、横の面から見て w×2）。</summary>
        static void Ring(Maker k, Vector3 at, float r, float w)
        {
            const int N = 8; Vector3 V(int i, float q, float z) { float a = (i + 0.5f) * Mathf.PI * 2f / N; return at + new Vector3(Mathf.Cos(a) * q, Mathf.Sin(a) * q, z); } for (int i = 0; i < N; i++) { float a = (i + 1f) * Mathf.PI * 2f / N; var o = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f); foreach (var (p, q, z0, z1, n) in new[] { (r - w, r + w, w * 2f, w * 2f, Vector3.forward), (r + w, r + w, 0f, w * 2f, o), (r - w, r - w, 0f, w * 2f, -o) }) k.Q(Iron, V(i, p, z0), V(i, q, z1), V(i + 1, q, z1), V(i + 1, p, z0), new Vector2(0, 0), new Vector2(0, 3), new Vector2(5, 3), new Vector2(5, 0), n); }
        }

        /// <summary>波を消す石の列：沖の面からの離れ、まん中の高さ、大きさ（半分）の小さい方・大きい方、となりとの間（大きさの何倍）。上の列は、堤の肩の近くまで。下の2列は、水の中。</summary>
        static readonly (float d, float y, float r0, float r1, float gap)[] Armor = { (3f, 18f, 14f, 19f, 1.35f), (21f, 8f, 15f, 21f, 1.3f), (39f, -5f, 14f, 20f, 1.4f), (54f, -15f, 11f, 15f, 1.9f) };
        /// <summary>波を消す石を積む、沖の側の長さ（ドット。水ぎわまで）と、しぶきの上がる所。</summary>
        static readonly List<(Vector2 q, Vector2 o)> _front = new List<(Vector2, Vector2)>();
        static int BuildRubble(Maker k)
        {
            int n = 0; _front.Clear(); foreach (var m in Moles)
            {
                // 石を並べる線：沖の側の全部、先の端、港の側は、先から 0.5P だけ
                var line = Around(m); int c = m.c.Count; var use = new List<(Vector2 p, Vector2 m)>(); for (int i = 0; i < c; i++) if (!P.Inside(P.QuayP, line[i].p)) use.Add((line[i].p, -m.In(i))); { var e = line[c - 1].p; var t = m.T(c - 1); for (int j = 1; j < 4; j++) use.Add((e, Vector2.Lerp(-m.In(c - 1), t, j / 3f).normalized)); e = line[c].p; for (int j = 0; j < 4; j++) use.Add((e, Vector2.Lerp(t, m.In(c - 1), j / 3f).normalized)); } for (int i = c + 1; i < c + 3; i++) use.Add((line[i].p, m.In(c - 1)));
                var room = use.Select(e => { float x = 0f; while (x < 60f && P.Inside(P.Base, e.p + e.m * (x / Per)) && P.EdgeDist(P.Base, e.p + e.m * (x / Per)) * Per > 14f) x += 1f; return x; }).ToList(); int endAt = use.Count - 10; bool main = m.walk; for (int row = 0; row < Armor.Length; row++)
                {
                    var w = Armor[row]; if (!main && row == 3) continue; float next = k.R(0f, 8f), at = 0f; for (int i = 0; i + 1 < use.Count; i++)
                    {
                        // 石の間は、石を置く線（面から d 離れた線）の上で測る
                        float K(int j) => Mathf.Min(1f, room[j] / 54f) * (j > endAt ? 0.40f : 1f); Vector2 a = use[i].p + use[i].m * (w.d * K(i) / Per), b = use[i + 1].p + use[i + 1].m * (w.d * K(i + 1) / Per); float l = (b - a).magnitude * Per; if (l < 1e-3f) continue; if (row > 1 && i >= endAt) break; /* 先の端は、港の口がせまくならないように、2列だけ、堤に寄せて積む */ while (next < at + l) { float t = (next - at) / l, kk = Mathf.Lerp(K(i), K(i + 1), t), rad = k.R(w.r0, w.r1) * Mathf.Lerp(0.82f, 1f, kk); var q = Vector2.Lerp(a, b, t); if (P.Inside(P.Base, q)) rad = Mathf.Min(rad, (P.EdgeDist(P.Base, q) * Per - 1.5f) / 1.16f); /* 台の縁の近くでは、縁から出ない大きさに */ if (rad > 6f && P.Inside(P.Base, q) && !(P.Inside(P.QuayP, q) || CapePlan.EdgeDist(P.QuayP, q) * Per < rad * 0.4f && row > 1)) { Boulder(k, q, w.y * (row < 2 ? 1f : Mathf.Lerp(0.6f, 1f, kk)) + k.R(-2f, 2f), rad, m.top - 3f); n++; } next += Mathf.Max(rad, 6f) * w.gap * k.R(0.9f, 1.15f); } at += l;
                    }
                }
                for (int i = 0; i < use.Count - 6; i++) if (main) _front.Add((use[i].p + use[i].m * (Mathf.Min(room[i], 54f) * 0.80f / Per), use[i].m));
            } return n;
        }
        /// <summary>波が砕けて、泡になる所か：主の防波堤の、沖の側（上の面の縁から 1.5P まで）。</summary>
        public static bool Breaks(Vector2 q) { var m = Moles[0]; if (!m.On(q, 1.5f)) return false; var l = m.Local(q); return l.y < 0f || l.x > m.Len; }
        public const string SprayName = "防波堤のしぶき"; const int SprayEach = 16;
        /// <summary>石に当たって上がるしぶきの粒（1粒＝四角1枚。動きは、CapeSea のシェーダーが、水位と時刻から計算する。uv.x 20＝しぶき）。材質は、滝と同じ作り（別の写し）。海を作ったあとに呼ぶ。</summary>
        public static string PutSpray(Transform home)
        {
            var old = home.Find(SprayName); if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject); var g = new System.Random(77); float R(float a, float b) => a + (float)g.NextDouble() * (b - a); var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector4>(); var t = new List<int>(); int no = 0; for (int i = 0; i + 1 < _front.Count; i++) for (int j = 0; j < SprayEach; j++) { var q = Vector2.Lerp(_front[i].q, _front[i + 1].q, R(0f, 1f)); var o = P.Dir(_front[i].o).normalized; int a = v.Count; no++; foreach (var (x, y) in new[] { (-0.5f, -0.5f), (0.5f, -0.5f), (0.5f, 0.5f), (-0.5f, 0.5f) }) { v.Add(P.W(q)); n.Add(o); uv.Add(new Vector4(20f, no, x, y)); } t.AddRange(new[] { a, a + 2, a + 1, a, a + 3, a + 2 }); }
            string path = $"{CapeBuilder.Folder}/港_{SprayName}_Mesh.asset"; var m = AssetDatabase.LoadAssetAtPath<Mesh>(path); bool fresh = m == null; if (fresh) m = new Mesh(); m.Clear(); m.name = $"港_{SprayName}_Mesh"; m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(t, 0); m.RecalculateBounds(); var bo = m.bounds; bo.Expand(new Vector3(1f, 1f, 1f)); m.bounds = bo; if (fresh) AssetDatabase.CreateAsset(m, path); else EditorUtility.SetDirty(m);
            var go = new GameObject(SprayName); go.transform.SetParent(home, false); go.AddComponent<MeshFilter>().sharedMesh = m; var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = CapeFall.Mat("M_Cape_SeaSpray", CapeSea.Mat("M_Cape_SeaTop"), true); r.shadowCastingMode = ShadowCastingMode.Off; r.sortingOrder = 1; return $"\nしぶき：粒 {no}、三角形 {t.Count / 3}";
        }
        /// <summary>大きい石1つ：まん中の高さ y、大きさ（半分）r。4段の輪（7角）を、ずらして、少し傾ける。平らな面ばかりの、角ばった形。</summary>
        static void Boulder(Maker k, Vector2 q, float y, float r, float most)
        {
            const int N = 7; float a0 = k.R(0f, 6.28f), flat = k.R(0.72f, 1f), turn = k.R(0f, 6.28f), tx = k.R(-0.2f, 0.2f), tz = k.R(-0.2f, 0.2f), u0 = k.g.Next(90), v0 = k.g.Next(90); float[] rr = { 1.06f, 1.04f, 0.92f, 0.55f } /* 下ほど広い：水ぎわで、石が水の上へ張り出さないように */, yy = { -0.85f, -0.25f, 0.34f, 0.80f }; var o = P.W(q) / D; o.y = 0f; var v = new Vector3[4, N]; float ct = Mathf.Cos(turn), st = Mathf.Sin(turn);
            Vector3 At(float x, float h, float z) { z *= flat; float X = x * ct - z * st, Z = x * st + z * ct; return new Vector3(o.x + X, Mathf.Min(most, y + h + X * tx + Z * tz), o.z + Z); } for (int j = 0; j < 4; j++) for (int i = 0; i < N; i++) { float a = a0 + (i + (j & 1) * 0.35f + k.R(-0.2f, 0.2f)) * Mathf.PI * 2f / N, s = r * rr[j] * k.R(0.86f, 1.12f); v[j, i] = At(Mathf.Cos(a) * s, r * yy[j] * k.R(0.88f, 1.1f), Mathf.Sin(a) * s); }
            var mid = At(0f, 0f, 0f); void Tri(Vector3 a, Vector3 b, Vector3 c) { var f = (a + b + c) / 3f - mid; var nn = Vector3.Cross(b - a, c - a).normalized; if (Vector3.Dot(nn, f) < 0f) nn = -nn; Vector2 U(Vector3 p) => Mathf.Abs(nn.y) > 0.7f ? new Vector2(p.x + u0, p.z + v0) : new Vector2((Mathf.Abs(nn.z) > Mathf.Abs(nn.x) ? p.x : p.z) + u0, p.y + v0); k.T(Rock, a, b, c, U(a), U(b), U(c), f); }
            for (int j = 0; j < 3; j++) for (int i = 0; i < N; i++) { int e = (i + 1) % N; Tri(v[j, i], v[j + 1, i], v[j + 1, e]); Tri(v[j, i], v[j + 1, e], v[j, e]); } var pk = At(k.R(-0.1f, 0.1f) * r, r * 0.92f, k.R(-0.1f, 0.1f) * r); for (int i = 0; i < N; i++) Tri(v[3, i], v[3, (i + 1) % N], pk);
        }

        static void BuildWall(Maker k, Stair s)
        {
            Vector3 V(float x, float z, float y) { var w = P.W(s.at(x, z)) / D; w.y = y; return w; } Vector3 ox = (V(1, 0, 0) - V(0, 0, 0)).normalized, oz = (V(0, 1, 0) - V(0, 0, 0)).normalized; float slope = P.Riser / P.Tread, len = Mathf.Sqrt(1f + slope * slope), x0 = 11f, x1 = s.run - 10f; int side = 0; foreach (float zc in WallZ)
            {
                float u = 40f * side++; float T(float x) => s.Y(x) + WallH; float za = zc - WallW * 0.5f, zb = zc + WallW * 0.5f, ca = zc - CapW * 0.5f, cb = zc + CapW * 0.5f; Vector2 F(float x, float y) => new Vector2(x + u, y);
                // 壁：石積みの段は、下の階段の横の壁と、続けて見えるように、水平。笠の石：坂に沿った、平たい石
                foreach (var (z, d) in new[] { (za, -1f), (zb, 1f) }) { float lo0 = T(x0) - WallH - 7f, lo1 = T(x1) - WallH - 7f, hi0 = T(x0) - CapT + 0.3f, hi1 = T(x1) - CapT + 0.3f; k.Q(Stone, V(x0, z, lo0), V(x0, z, hi0), V(x1, z, hi1), V(x1, z, lo1), F(x0, lo0), F(x0, hi0), F(x1, hi1), F(x1, lo1), oz * d); }
                if (zc < 0f) { /* 手前の壁は、階段の横の面から外へ出るので、下を、ななめの持ち送りで受ける */ float a0 = T(x0) - WallH - 7f, a1 = T(x1) - WallH - 7f, down = WallW + 3f; k.Q(Stone, V(x0, -Curb, a0 - down), V(x0, za, a0), V(x1, za, a1), V(x1, -Curb, a1 - down), F(x0, a0 - down), F(x0, a0), F(x1, a1), F(x1, a1 - down), -oz - Vector3.up); }
                float L0 = x0 * len + u, L1 = x1 * len + u; var up = (Vector3.up - ox * slope).normalized; k.Q(Cap, V(x0, ca, T(x0)), V(x0, cb, T(x0)), V(x1, cb, T(x1)), V(x1, ca, T(x1)), Maker.Co(L0, 2, CapW + 0.6f), Maker.Co(L0, 2, 0.1f), Maker.Co(L1, 2, 0.1f), Maker.Co(L1, 2, CapW + 0.6f), up);
                foreach (var (z, d) in new[] { (ca, -1f), (cb, 1f) }) { k.Q(Cap, V(x0, z, T(x0) - CapT), V(x0, z, T(x0)), V(x1, z, T(x1)), V(x1, z, T(x1) - CapT), Maker.Co(L0, 2, 6f), Maker.Co(L0, 2, 0f), Maker.Co(L1, 2, 0f), Maker.Co(L1, 2, 6f), oz * d); float zi = d < 0 ? za : zb; k.Q(Cap, V(x0, z, T(x0) - CapT), V(x0, zi, T(x0) - CapT), V(x1, zi, T(x1) - CapT), V(x1, z, T(x1) - CapT), Maker.Co(L0, 4, 2f), Maker.Co(L0, 4, 0f), Maker.Co(L1, 4, 0f), Maker.Co(L1, 4, 2f), -up); }
            }
            foreach (var p in Posts()) { if (p.s != s) continue; var at = s.at(p.x, p.z); var e = s.at(p.x + 10f, p.z) - at; float ang = Mathf.Atan2(e.y, e.x) * Mathf.Rad2Deg; k.m.SetTransform(Matrix4x4.TRS(P.W(at), Quaternion.Euler(0f, P.Yaw - ang, 0f), Vector3.one)); float h = Post * 0.5f, c = h + 1.8f, low = Mathf.Min(p.ground, s.Y(p.x)) - 10f; k.Block(-h, h, -h, h, low, p.top - CapT, 1 + k.g.Next(3), k.g.Next(60)); k.Block(-c, c, -c, c, p.top - CapT, p.top, 5 + k.g.Next(2), k.g.Next(60), true, Cap); if (p.z < 0f && p.x > 60f) { /* 上の端の、手前の柱：階段の横の面から受ける、2段の持ち送り */ k.Block(-h, h, -h + 3.5f, h, low - 7f, low, 4, 11f, true); k.Block(-h, h, -h + 7f, h, low - 14f, low - 7f, 3, 29f, true); } k.m.SetTransform(null); }
        }

        // ================= 岬に置く =================
        public static string Put(Func<string, Transform> root, Action<string, int> count)
        {
            _rows = null; _piles = null; _moles = null; var mats = Mats(); string log = "\n港の物："; int tri = 0; void Add(string name, Maker k, Material[] ms, bool shadow = true) { var used = k.m.KeepUsed(ms); var g = new GameObject(name); g.transform.SetParent(root(Root), false); var mesh = PixelAssetUtil.SaveMesh(k.m, $"{CapeBuilder.Folder}/港_{name}_Mesh.asset"); g.AddComponent<MeshFilter>().sharedMesh = mesh; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterials = used; r.shadowCastingMode = shadow ? ShadowCastingMode.On : ShadowCastingMode.Off; tri += mesh.triangles.Length / 3; log += $"{name} 三角形 {mesh.triangles.Length / 3}・"; count("港の物", 1); }
            var pier = new Maker(mats, 301); var wet = new Maker(mats, 302); string p = BuildPier(pier, wet); Add("桟橋", pier, mats); AddWet(root, wet, ref log); var mole = new Maker(mats, 303); foreach (var b in Moles) BuildMole(mole, b); Add(Mole, mole, mats); var rub = new Maker(mats, 304); int stones = BuildRubble(rub); Add(Rubble, rub, mats);
            foreach (var s in Stairs) { var k = new Maker(mats, 305); BuildWall(k, s); Add($"階段の壁（{s.name}）", k, mats); } return log + $"合計 {tri}。{p}、波を消す石 {stones}個、防波堤の長さ {string.Join("・", Moles.Select(m => $"{m.name} {m.Len:F1}P"))}";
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
        /// <summary>防波堤（港の側の小さい階段も）の中か（水を動かすます目で、岩と同じにする）。</summary>
        public static bool InMole(Vector2 q) => Moles.Any(m => m.On(q) || OnSteps(m, q));
        /// <summary>歩ける防波堤の、上の面か（高さも返す）。</summary>
        public static bool OnMole(Vector2 q, out float y) { foreach (var m in Moles) if (m.walk && m.On(q)) { y = m.top; return true; } y = 0f; return false; }
        public static bool InPile(Vector2 q) { foreach (var p in Piles) if ((p.q - q).sqrMagnitude * Per * Per < p.r * p.r) return true; return false; }
        /// <summary>海の底の石を置かない所か（杭のまわり、防波堤のまわり）。</summary>
        public static bool Near(Vector2 q, float rad) { foreach (var p in Piles) if ((p.q - q).magnitude < rad + p.r / Per) return true; return Moles.Any(m => m.On(q, rad + 0.9f)); }
        /// <summary>桟橋の下の暗さ（0〜1。海の絵の「屋根の下の暗さ」に入れる）。</summary>
        public static float Shade(Vector2 q) { var l = Pier.In(q); float x = Mathf.Min(Pier.w * 0.5f - l.x, Off(q) * Per + 8f), z = Pier.d * 0.5f - Mathf.Abs(l.y); return l.x < -Pier.w ? 0f : 0.80f * Mathf.Clamp01((Mathf.Min(x, z) + 4f) / 7f); }
    }
}
