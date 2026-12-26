using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-26（指示：Phase 4 段1 その1 土台）：場面「灯台の岬と、小さな港」の割り付け。数字は、このファイルだけに書く（決まりの数字 BuildingRules・海辺の町は変えない）。
    /// - 単位：人の背丈（54ドット）＝1。座標は、固定アングルの画面の右（r）と奥（f）。W() で、マス（1マス＝128ドット）の世界の座標にする。原点は、見る点の真下の海面。
    /// - 高さはドット。段の高さの差は、階段の1段（8ドット）の倍数にしてある。
    /// </summary>
    public static class CapePlan
    {
        public const float D = BuildingRules.Dot, Person = ScaleSample.Person, S = Person * D;
        /// <summary>全周の確かめのカメラの距離（固定アングルの何倍か）。90° と 270° は、台の奥行きの向きに長く見えるので、引く。</summary>
        public static float Back(int k) => k == 0 ? 1f : k == 2 ? 1.12f : 1.55f;
        public const float Yaw = ScaleSample.Yaw, Pitch = ScaleSample.Pitch, Fov = ScaleSample.Fov;
        /// <summary>高さ（ドット）：岸壁 0.70、中の段 3.67、上の段 6.93、台の底 −0.74（人の背丈＝1）。</summary>
        public const float Quay = 38f, Mid = 198f, Up = 374f, Bottom = -40f, Cut = 6f;
        /// <summary>階段：1段の高さ、踏み面、幅（ドット）。</summary>
        public const float Riser = 8f, Tread = 10f, StairW = 60f;

        public static readonly Vector3 R = new Vector3(Mathf.Cos(Yaw * Mathf.Deg2Rad), 0, -Mathf.Sin(Yaw * Mathf.Deg2Rad)), F = new Vector3(Mathf.Sin(Yaw * Mathf.Deg2Rad), 0, Mathf.Cos(Yaw * Mathf.Deg2Rad));
        public static Vector3 W(Vector2 p, float yDots = 0f) => (R * p.x + F * p.y) * S + Vector3.up * (yDots * D);
        public static Vector3 W(float r, float f, float yDots = 0f) => W(new Vector2(r, f), yDots);
        public static Vector3 Dir(Vector2 d) => R * d.x + F * d.y;
        /// <summary>物の表（−Z）を、割り付けの向き d へ向ける角度。</summary>
        public static float YawTo(float r, float f) { var d = Dir(new Vector2(r, f)).normalized; return Mathf.Atan2(-d.x, -d.z) * Mathf.Rad2Deg; }

        static Vector2[] P(params float[] v) { var o = new Vector2[v.Length / 2]; for (int i = 0; i < o.Length; i++) o[i] = new Vector2(v[2 * i], v[2 * i + 1]); return o; }
        public static readonly Vector2[] Base = P(-11.9f, -2.6f, -3.6f, -6.4f, 5.6f, -6.4f, 11.9f, -3.0f, 11.9f, 6.2f, -11.9f, 6.2f);
        public static readonly Vector2[] Beach = Round(P(-7.2f, -2.5f, -6.6f, -3.9f, -5.0f, -5.0f, -2.5f, -5.65f, -1.4f, -4.7f, -4.0f, -2.2f), 3);
        public static readonly Vector2[] QuayP = P(-4.9f, -2.5f, -4.75f, -3.95f, -2.6f, -4.5f, 1.7f, -5.9f, 6.4f, -1.3f, 5.5f, 0.5f, 0f, -1f, -4.0f, -1.6f);
        public static readonly Vector2[] MidP = P(-4.9f, -1.8f, -4.2f, -2.4f, -3.75f, -2.65f, 1.26f, -1.86f, 1.9f, -1.5f, 4.4f, -0.7f, 6.0f, 0.8f, 6.3f, 2.6f, 5.6f, 4.3f, 3.6f, 3.6f, 0f, 3f, -4.8f, 1.2f);
        public static readonly Vector2[] UpP = P(-10.8f, -1.4f, -10.0f, -2.3f, -8.0f, -2.9f, -5.5f, -3.0f, -4.5f, -2.3f, -4.0f, -0.15f, -2.55f, -0.15f, -2.55f, 1.55f, 1.5f, 1.55f, 3.4f, 2.1f, 4.9f, 3.4f, 5.7f, 5.3f, -10.8f, 5.3f);
        /// <summary>上の段の、岩を並べない辺（階段の上り口）。</summary>
        public const int UpOpenEdge = 6;
        /// <summary>岩の出っぱりの上限（ドット。辺の番号ごと）：階段のうしろと、家を置く所のうしろ。岩が、階段と空き地に食いこまないように。</summary>
        public static readonly Dictionary<int, float> UpLimit = new Dictionary<int, float> { { 3, 34f }, { 4, 20f }, { 5, 22f }, { 7, 21f }, { 8, 30f }, { 9, 30f } }, MidLimit = new Dictionary<int, float> { { 0, 16f }, { 1, 9f }, { 2, 11f } };

        /// <summary>下の階段（岸壁 → 中の段。画面の右へ上る）：上り始めの角（r、f の手前の端）。踊り場。</summary>
        public static readonly Vector2 LowStair = new Vector2(-3.55f, -3.95f), HighStair = new Vector2(1.34f, -0.55f);
        /// <summary>階段の向き：上るほど奥へ寄る角度（度）。段の面が、固定アングルから見えるように。</summary>
        public const float LowAng = 9f, HighAng = 8f;
        static Vector2 Turn(Vector2 at, float dir, float ang, float x, float z) { float c = Mathf.Cos(ang * Mathf.Deg2Rad), s = Mathf.Sin(ang * Mathf.Deg2Rad); return at + new Vector2(dir * (c * x - s * z), s * x + c * z) / Person; }
        /// <summary>階段の座標（ドット。x＝上る向き、z＝手前の端から奥へ）→ 割り付けの場所。</summary>
        public static Vector2 Low(float x, float z) => Turn(LowStair, 1f, LowAng, x, z);
        public static Vector2 High(float x, float z) => Turn(HighStair, -1f, HighAng, x, z);
        public const float LandL = 80f, LandDepth = 82f;

        public static readonly Vector2 Lighthouse = new Vector2(-5.5f, -1.9f), Annex = new Vector2(-3.7f, 2.3f), AnnexDoor = new Vector2(-3.57f, 1.45f);
        /// <summary>人：岸壁に1人、灯台の横に1人。人の大きさを合わせる所（中の段の、踊り場の手前の端）。</summary>
        public static readonly Vector2 PersonQuay = new Vector2(-0.55f, -4.75f), PersonUp = new Vector2(-4.65f, -0.65f), PersonRef = new Vector2(0.6f, -2.9f);
        /// <summary>固定アングル：見る点（海面からの高さ。人の背丈＝1）と、合わせる所の人の画面での背丈（画素）。</summary>
        public static readonly Vector3 Look = new Vector3(0f, 2.75f, 0f); public const float RefPx = 44f;

        /// <summary>あとで物を置く所（空けておく）：中の段の家 3軒分、岸壁。中心と半径。</summary>
        public static readonly Vector3[] KeepMid = { new Vector3(-2.9f, -1.35f, 0.8f), new Vector3(-0.6f, -1.27f, 0.74f), new Vector3(4.25f, 0.7f, 0.92f) };
        public static readonly Vector3 KeepQuay = new Vector3(3.3f, -2.9f, 1.0f);

        /// <summary>踏み分け道（中の段、上の段）。</summary>
        public static readonly Vector2[][] MidPaths = { P(0.45f, -1.95f, 0.95f, -1.35f, 1.8f, -0.9f, 2.05f, -0.2f, 1.4f, -0.02f), P(0.45f, -1.6f, -0.6f, -1.75f, -2.2f, -1.95f, -3.6f, -2.05f), P(1.7f, -0.7f, 2.6f, -0.3f, 4.2f, 0f, 5.4f, 1.3f) };
        public static readonly Vector2[][] UpPaths = { P(-2.5f, 0.55f, -3.2f, 0.55f, -4.0f, 0.4f, -4.6f, -1.1f, -4.8f, -1.9f), P(-3.0f, 0.55f, -3.2f, 0.95f, -3.5f, 1.4f), P(-4.5f, -0.4f, -5.8f, -0.3f, -7.6f, -0.8f, -9.2f, -0.9f) };

        // ================= 形の計算 =================
        public static float Area(IList<Vector2> p) { float a = 0; for (int i = 0; i < p.Count; i++) { var q = p[(i + 1) % p.Count]; a += p[i].x * q.y - q.x * p[i].y; } return a * 0.5f; }
        public static bool Inside(IList<Vector2> p, Vector2 q) { bool c = false; for (int i = 0, j = p.Count - 1; i < p.Count; j = i++) if ((p[i].y > q.y) != (p[j].y > q.y) && q.x < (p[j].x - p[i].x) * (q.y - p[i].y) / (p[j].y - p[i].y) + p[i].x) c = !c; return c; }
        public static float SegDist(Vector2 a, Vector2 b, Vector2 q) { var ab = b - a; return (q - a - ab * Mathf.Clamp01(Vector2.Dot(q - a, ab) / ab.sqrMagnitude)).magnitude; }
        public static float EdgeDist(IList<Vector2> p, Vector2 q) { float b = 1e9f; for (int i = 0; i < p.Count; i++) b = Mathf.Min(b, SegDist(p[i], p[(i + 1) % p.Count], q)); return b; }
        public static float LineDist(IList<Vector2> p, Vector2 q) { float b = 1e9f; for (int i = 0; i + 1 < p.Count; i++) b = Mathf.Min(b, SegDist(p[i], p[i + 1], q)); return b; }
        /// <summary>輪の角を、n 回まるめる。</summary>
        static Vector2[] Round(Vector2[] p, int n) { for (; n > 0; n--) { var q = new List<Vector2>(); for (int i = 0; i < p.Length; i++) { var a = p[i]; var b = p[(i + 1) % p.Length]; q.Add(Vector2.Lerp(a, b, 0.25f)); q.Add(Vector2.Lerp(a, b, 0.75f)); } p = q.ToArray(); } return p; }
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
