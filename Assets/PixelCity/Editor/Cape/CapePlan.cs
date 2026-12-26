using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-26（指示：Phase 4 段1 その1 土台）：場面「灯台の岬と、小さな港」の割り付け。段1 その1c で、岸壁と中の段を広げた（前の数字は、コミット c9e107f8）。数字は、このファイルだけに書く（決まりの数字 BuildingRules・海辺の町は変えない）。
    /// - 単位：人の背丈（54ドット）＝1。座標は、固定アングルの画面の右（r）と奥（f）。W() で、マス（1マス＝128ドット）の世界の座標にする。原点は、見る点の真下の海面。
    /// - 高さはドット。段の高さの差は、階段の1段（8ドット）の倍数にしてある。
    /// </summary>
    public static class CapePlan
    {
        public const float D = BuildingRules.Dot, Person = ScaleSample.Person, S = Person * D;
        /// <summary>全周の確かめのカメラの距離（固定アングルの何倍か）。90° と 270° は、台の奥行きの向きに長く見えるので、引く。</summary>
        public static float Back(int k) => k == 0 ? 1f : k == 2 ? 1.15f : 1.45f;
        public const float Yaw = ScaleSample.Yaw, Pitch = ScaleSample.Pitch, Fov = ScaleSample.Fov;
        /// <summary>高さ（ドット）：岸壁 0.70、中の段 3.67、上の段 6.93、台の底 −0.74（人の背丈＝1）。</summary>
        public const float Quay = 38f, Mid = 198f, Up = 374f, Bottom = -40f, Cut = 6f;
        /// <summary>海に接する岩の下の端（ドット）。海面の少し下で切る。台の断面（−6 から下）より上なので、台の下と横へは出ない。</summary>
        public const float RockFoot = -4f;
        /// <summary>階段：1段の高さ、踏み面、幅（ドット）。</summary>
        public const float Riser = 8f, Tread = 10f, StairW = 60f;

        public static readonly Vector3 R = new Vector3(Mathf.Cos(Yaw * Mathf.Deg2Rad), 0, -Mathf.Sin(Yaw * Mathf.Deg2Rad)), F = new Vector3(Mathf.Sin(Yaw * Mathf.Deg2Rad), 0, Mathf.Cos(Yaw * Mathf.Deg2Rad));
        public static Vector3 W(Vector2 p, float yDots = 0f) => (R * p.x + F * p.y) * S + Vector3.up * (yDots * D);
        public static Vector3 W(float r, float f, float yDots = 0f) => W(new Vector2(r, f), yDots);
        public static Vector3 Dir(Vector2 d) => R * d.x + F * d.y;
        /// <summary>物の表（−Z）を、割り付けの向き d へ向ける角度。</summary>
        public static float YawTo(float r, float f) { var d = Dir(new Vector2(r, f)).normalized; return Mathf.Atan2(-d.x, -d.z) * Mathf.Rad2Deg; }

        static Vector2[] P(params float[] v) { var o = new Vector2[v.Length / 2]; for (int i = 0; i < o.Length; i++) o[i] = new Vector2(v[2 * i], v[2 * i + 1]); return o; }
        public static readonly Vector2[] Base = P(-13.8f, -5.2f, -9.6f, -8.2f, -4.6f, -9.45f, 5.3f, -9.45f, 12.0f, -4.8f, 12.0f, 7.7f, -13.8f, 7.7f);
        public static readonly Vector2[] Beach = Round(P(-8.6f, -5.7f, -8.3f, -6.8f, -6.9f, -7.5f, -4.3f, -7.6f, -3.4f, -6.8f, -6.2f, -4.6f), 3);
        /// <summary>岸壁。辺 0〜QuayEdges−1 に、石の縁と壁を作る（残りの辺は、崖の中）。辺 4 が、右の端のまっすぐな縁（段2で、桟橋をつなぐ所）。</summary>
        public static readonly Vector2[] QuayP = P(-6.8f, -1.9f, -6.6f, -4.7f, -5.6f, -6.05f, 4.6f, -6.5f, 7.35f, -5.05f, 8.0f, -0.9f, 7.2f, 0.9f, -6.0f, -1.5f);
        public const int QuayEdges = 6;
        public static readonly Vector2[] MidP = P(-6.95f, -1.84f, -2.9f, -1.345f, 2.25f, -0.716f, 6.4f, -0.21f, 7.4f, 0.8f, 7.7f, 2.6f, 7.2f, 4.4f, 6.0f, 5.5f, 3.0f, 5.8f, -3.2f, 6.0f, -5.4f, 4.4f, -5.6f, 1.0f, -7.1f, -1.2f);
        public static readonly Vector2[] UpP = P(-12.75f, -3.4f, -11.2f, -5.2f, -8.4f, -5.35f, -6.83f, -3.98f, -6.74f, -1.65f, -5.0f, 0.4f, -4.85f, 3.6f, -2.69f, 4.0f, -2.69f, 5.77f, 1.6f, 5.5f, 3.42f, 5.5f, 3.62f, 4.4f, 5.4f, 4.6f, 6.5f, 5.4f, 6.4f, 6.95f, -11.6f, 6.65f, -12.85f, 5.0f);
        /// <summary>上の段の、岩を並べない辺（階段の上り口）。</summary>
        public const int UpOpenEdge = 7;
        /// <summary>岩の出っぱりの上限（ドット。辺の番号ごと）：階段のうしろ、空けておく所のうしろ、台のうしろと左の縁の近く（台から、はみ出さないように）。</summary>
        public static readonly Dictionary<int, float> UpLimit = new Dictionary<int, float> { { 0, 36f }, { 1, 60f }, { 2, 60f }, { 3, 9f }, { 4, 13f }, { 5, 13f }, { 6, 16f }, { 8, 20f }, { 9, 8f }, { 10, 8f }, { 11, 8f }, { 12, 26f }, { 14, 28f }, { 15, 30f }, { 16, 36f } }, MidLimit = new Dictionary<int, float> { { 0, 13f }, { 1, 7f }, { 2, 14f } };

        /// <summary>下の階段（岸壁 → 中の段。画面の右へ上る）：上り始めの角（r、f の手前の端）。踊り場。</summary>
        public static readonly Vector2 LowStair = new Vector2(-2.77f, -2.72f), HighStair = new Vector2(1.2f, 3.69f);
        /// <summary>階段の向き：上るほど奥へ寄る角度（度）。段の面が、固定アングルから見えるように。</summary>
        public const float LowAng = 8f, HighAng = 8f;
        static Vector2 Turn(Vector2 at, float dir, float ang, float x, float z) { float c = Mathf.Cos(ang * Mathf.Deg2Rad), s = Mathf.Sin(ang * Mathf.Deg2Rad); return at + new Vector2(dir * (c * x - s * z), s * x + c * z) / Person; }
        /// <summary>階段の座標（ドット。x＝上る向き、z＝手前の端から奥へ）→ 割り付けの場所。</summary>
        public static Vector2 Low(float x, float z) => Turn(LowStair, 1f, LowAng, x, z);
        public static Vector2 High(float x, float z) => Turn(HighStair, -1f, HighAng, x, z);
        public const float LandL = 66f, LandDepth = 82f;

        public static readonly Vector2 Lighthouse = new Vector2(-9.75f, -2.25f), Annex = new Vector2(-8.4f, 2.05f), AnnexDoor = new Vector2(-8.27f, 1.2f);
        /// <summary>人：岸壁の広場に1人、灯台のそばに1人。人の大きさを合わせる所（踊り場の手前の端）。</summary>
        public static readonly Vector2 PersonQuay = new Vector2(-0.7f, -4.6f), PersonUp = new Vector2(-8.15f, -3.0f), PersonRef = new Vector2(1.25f, -2.0f);
        /// <summary>固定アングル：見る点（海面からの高さ。人の背丈＝1）と、合わせる所の人の画面での背丈（画素）。</summary>
        public static readonly Vector3 Look = new Vector3(-0.976f, 2.048f, -1.0f); public const float RefPx = 40.1f;

        /// <summary>空けておく所（何も置かない、平らな長方形）：中心、横、奥行き、向き（度。右の端が奥へ寄る角度）。階段の下り口・上り口の長方形は、階段の向きに合わせてある。</summary>
        public sealed class Keep
        {
            public string name; public float y, ang; public Vector2 c, size;
            public Vector2 Local(Vector2 q) { float a = ang * Mathf.Deg2Rad; var d = q - c; return new Vector2(d.x * Mathf.Cos(a) + d.y * Mathf.Sin(a), -d.x * Mathf.Sin(a) + d.y * Mathf.Cos(a)); }
            public Vector2 At(float i, float j) { float a = ang * Mathf.Deg2Rad; return c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (i * size.x) + new Vector2(-Mathf.Sin(a), Mathf.Cos(a)) * (j * size.y); }
            public bool In(Vector2 q, float margin) { var d = Local(q); return Mathf.Abs(d.x) < size.x * 0.5f + margin && Mathf.Abs(d.y) < size.y * 0.5f + margin; }
        }
        static Keep K(string n, float y, float r, float f, float w, float d, float a) => new Keep { name = n, y = y, c = new Vector2(r, f), size = new Vector2(w, d), ang = a };
        public static readonly Keep[] Keeps =
        {
            K("岸壁：倉庫の場所", Quay, 4.65f, -2.62f, 4.0f, 3.5f, 7f),
            K("岸壁：広場", Quay, 0.00f, -4.51f, 5.0f, 3.0f, 1f),
            K("岸壁：階段の下り口の前", Quay, -4.23f, -3.41f, 3.0f, 3.0f, 8f),
            K("中の段：家の場所 1", Mid, -3.06f, 1.75f, 2.5f, 2.5f, 7f),
            K("中の段：家の場所 2", Mid, -0.50f, 2.06f, 2.5f, 2.5f, 7f),
            K("中の段：家の場所 3", Mid, 4.58f, 2.69f, 2.5f, 2.5f, 7f),
            K("中の段：道", Mid, 0.83f, 0.19f, 11.0f, 1.5f, 7f),
            K("中の段：下の階段の上り口の前", Mid, 1.64f, 0.56f, 2.0f, 2.0f, 7f),
            K("中の段：上の階段の上り口の前", Mid, 2.24f, 3.66f, 2.0f, 2.0f, -8f),
            K("上の段：上の階段の下り口の前", Up, -3.91f, 5.36f, 2.0f, 2.0f, -8f)
        };
        /// <summary>灯台と付属の建物のまわりの、歩ける幅。</summary>
        public const float Ring = 2f;

        /// <summary>踏み分け道（中の段、上の段）。中の段の1本目は、家の前の道（幅の半分 MainPath ドット）。ほかは 13ドット。</summary>
        public const float MainPath = 24f;
        public static readonly Vector2[][] MidPaths = { P(-6.2f, -1.0f, -4.9f, -0.55f, -2.0f, -0.17f, 1.0f, 0.2f, 4.0f, 0.55f, 6.2f, 0.95f, 7.0f, 2.0f), P(1.35f, -0.95f, 1.45f, -0.4f, 1.55f, 0.3f), P(1.7f, 0.4f, 2.1f, 1.6f, 2.35f, 3.0f, 2.1f, 4.0f, 1.25f, 4.2f) };
        public static readonly Vector2[][] UpPaths = { P(-2.65f, 4.75f, -3.9f, 4.85f, -5.4f, 4.3f, -6.2f, 2.0f, -6.6f, 0f, -7.6f, -1.6f, -8.9f, -2.55f), P(-6.3f, 1.4f, -7.0f, 0.7f, -7.9f, 0.6f, -8.2f, 1.15f), P(-7.4f, -1.2f, -8.6f, -0.3f, -10.2f, -0.3f, -11.7f, -1.4f) };

        /// <summary>木（種類 0 広葉樹・1 花の咲く木・2 針葉樹、横、奥、高さ）と、低木（横、奥、高さ）。</summary>
        public static readonly (int k, float r, float f, float h)[] UpTrees =
        {
            (2, -12.45f, 0.75f, 1.8f), (2, -12.4f, 1.9f, 2.0f), (1, -12.35f, 3.05f, 1.6f), (2, -12.35f, 4.2f, 1.7f), (2, -11.75f, 5.3f, 1.6f), (2, -10.8f, 5.95f, 1.3f), (1, -9.8f, 5.95f, 1.35f), (2, -8.8f, 5.95f, 1.35f), (2, -7.8f, 5.9f, 1.4f), (0, -6.75f, 5.9f, 1.4f), (2, -5.7f, 6.0f, 1.4f),
            (2, -2.0f, 6.35f, 1.3f), (1, 0.3f, 6.2f, 1.3f), (2, 2.4f, 6.25f, 1.35f), (0, 4.2f, 5.45f, 1.35f), (2, 5.35f, 5.35f, 1.4f), (2, 3.5f, 6.25f, 1.35f), (1, 5.6f, 6.3f, 1.3f)
        };
        public static readonly (int k, float r, float f, float h)[] MidTrees = { (1, 7.05f, 3.0f, 1.4f), (2, 6.75f, 4.0f, 1.6f) };
        public static readonly Vector3[] UpShrubs = { new Vector3(-12.45f, -0.3f, .45f), new Vector3(-11.3f, 6.2f, .5f), new Vector3(-5.35f, 5.4f, .45f), new Vector3(-1.0f, 5.95f, .45f), new Vector3(1.2f, 5.85f, .5f), new Vector3(3.0f, 5.75f, .45f), new Vector3(3.95f, 4.85f, .45f), new Vector3(5.0f, 4.95f, .5f), new Vector3(6.05f, 5.9f, .45f), new Vector3(-6.2f, 5.75f, .4f) };
        public static readonly Vector3[] MidShrubs = { new Vector3(-6.2f, -1.4f, .4f), new Vector3(-5.22f, -0.13f, .4f), new Vector3(-2.5f, 3.62f, .4f), new Vector3(6.15f, 3.75f, .4f), new Vector3(6.35f, 2.9f, .45f), new Vector3(7.25f, 1.9f, .45f), new Vector3(7.0f, 0.75f, .4f), new Vector3(6.2f, 4.55f, .45f) };
        public static readonly Vector3[] QuayShrubs = { new Vector3(7.15f, -0.55f, .5f), new Vector3(7.45f, 0.0f, .45f), new Vector3(-6.2f, -5.0f, .4f) };

        // ================= 形の計算 =================
        public static float Area(IList<Vector2> p) { float a = 0; for (int i = 0; i < p.Count; i++) { var q = p[(i + 1) % p.Count]; a += p[i].x * q.y - q.x * p[i].y; } return a * 0.5f; }
        public static bool Inside(IList<Vector2> p, Vector2 q) { bool c = false; for (int i = 0, j = p.Count - 1; i < p.Count; j = i++) if ((p[i].y > q.y) != (p[j].y > q.y) && q.x < (p[j].x - p[i].x) * (q.y - p[i].y) / (p[j].y - p[i].y) + p[i].x) c = !c; return c; }
        public static float SegDist(Vector2 a, Vector2 b, Vector2 q) { var ab = b - a; return (q - a - ab * Mathf.Clamp01(Vector2.Dot(q - a, ab) / ab.sqrMagnitude)).magnitude; }
        public static float EdgeDist(IList<Vector2> p, Vector2 q) { float b = 1e9f; for (int i = 0; i < p.Count; i++) b = Mathf.Min(b, SegDist(p[i], p[(i + 1) % p.Count], q)); return b; }
        public static float LineDist(IList<Vector2> p, Vector2 q) { float b = 1e9f; for (int i = 0; i + 1 < p.Count; i++) b = Mathf.Min(b, SegDist(p[i], p[i + 1], q)); return b; }
        /// <summary>輪の角を、n 回まるめる。</summary>
        static Vector2[] Round(Vector2[] p, int n) { for (; n > 0; n--) { var q = new List<Vector2>(); for (int i = 0; i < p.Length; i++) { var a = p[i]; var b = p[(i + 1) % p.Length]; q.Add(Vector2.Lerp(a, b, 0.25f)); q.Add(Vector2.Lerp(a, b, 0.75f)); } p = q.ToArray(); } return p; }
        /// <summary>多角形（反時計回り）の点 i を、内側へ d 寄せた点。柵を、縁に沿わせるときに使う。</summary>
        public static Vector2 Inset(IList<Vector2> p, int i, float d) { int n = p.Count; Vector2 a = p[(i + n - 1) % n], b = p[i % n], c = p[(i + 1) % n], t = (b - a).normalized, u = (c - b).normalized, m = new Vector2(-t.y - u.y, t.x + u.x).normalized; return b + m * (d / Mathf.Max(0.4f, Vector2.Dot(m, new Vector2(-t.y, t.x)))); }
        /// <summary>耳切り（返り値は、点の番号の組）。</summary>
        public static List<(int a, int b, int c)> Tris(IList<Vector2> p)
        {
            var id = Enumerable.Range(0, p.Count).ToList(); if (Area(p) < 0) id.Reverse(); var o = new List<(int, int, int)>(); float Cr(int a, int b, int c) => (p[b].x - p[a].x) * (p[c].y - p[a].y) - (p[b].y - p[a].y) * (p[c].x - p[a].x); int guard = 0;
            while (id.Count > 3 && guard++ < 999) for (int k = 0; k < id.Count; k++) { int a = id[(k + id.Count - 1) % id.Count], b = id[k], c = id[(k + 1) % id.Count]; if (Cr(a, b, c) <= 1e-7f || id.Any(q => q != a && q != b && q != c && Cr(a, b, q) >= 0 && Cr(b, c, q) >= 0 && Cr(c, a, q) >= 0)) continue; o.Add((a, b, c)); id.RemoveAt(k); break; }
            o.Add((id[0], id[1], id[2])); return o;
        }
        /// <summary>角を2回まるめた線を、step（人の背丈＝1）ごとの点にする。</summary>
        public static List<Vector2> Smooth(Vector2[] c, float step)
        {
            var p = c.ToList(); for (int k = 0; k < 3; k++) { var q = new List<Vector2> { p[0] }; for (int i = 0; i + 1 < p.Count; i++) { q.Add(Vector2.Lerp(p[i], p[i + 1], 0.25f)); q.Add(Vector2.Lerp(p[i], p[i + 1], 0.75f)); } q.Add(p[p.Count - 1]); p = q; }
            var o = new List<Vector2> { p[0] }; float rest = step; for (int i = 0; i + 1 < p.Count; i++) { float l = (p[i + 1] - p[i]).magnitude, at = 0; while (l - at >= rest) { at += rest; o.Add(Vector2.Lerp(p[i], p[i + 1], at / l)); rest = step; } rest -= l - at; } return o;
        }
    }
}
