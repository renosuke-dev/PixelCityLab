using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-26（指示：Phase 4 段1 その1 土台）：場面「灯台の岬と、小さな港」の割り付け。段1 その1c で、岸壁と中の段を広げた（その前の数字は、コミット c9e107f8）。その1d で、左手前に入り江（滝の崖、洞窟・アーチの岩・岩場の場所、砂浜）を作った（前の数字は、コミット 75733cea）。数字は、このファイルだけに書く（決まりの数字 BuildingRules・海辺の町は変えない）。
    /// - 長さの単位は「P」。1P＝54ドット＝0.421875マス（2026-12-28 まで「人の背丈＝1」と書いていた長さと同じ。ほかのファイルと表の「人の背丈＝1」「人の背丈の何倍」は、P と読む）。人の背丈は、別の数字（Human）で持つ。
    /// - 座標は、固定アングルの画面の右（r）と奥（f）。W() で、マス（1マス＝128ドット）の世界の座標にする。原点は、見る点の真下の海面。
    /// - 高さはドット。段の高さの差は、階段の1段（8ドット）の倍数にしてある。
    /// </summary>
    public static class CapePlan
    {
        /// <summary>D＝1ドット（マス）、Person＝1P（ドット。54）、S＝1P（マス）。</summary>
        public const float D = BuildingRules.Dot, Person = ScaleSample.Person, S = Person * D;
        /// <summary>人の背丈（P）。0.7P＝約38ドット（2026-12-28 に、試し8 の比3 に決めた。その前は 1）。人の大きさは、この数字だけを変える（建物・木・崖・階段・道・カメラは、変わらない）。</summary>
        public const float Human = 0.7f;
        /// <summary>全周の確かめのカメラの距離（固定アングルの何倍か）。90° と 270° は、台の奥行きの向きに長く見えるので、引く。</summary>
        public static float Back(int k) => k == 0 ? 1f : k == 2 ? 1.15f : 1.45f;
        public const float Yaw = ScaleSample.Yaw, Pitch = ScaleSample.Pitch, Fov = ScaleSample.Fov;
        /// <summary>高さ（ドット）：岸壁 0.70、中の段 3.67、上の段 6.93、台の底 −0.74（P）。</summary>
        public const float Sea = 0f, Quay = 38f, Mid = 198f, Up = 374f, Bottom = -40f, Cut = 6f;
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
        /// <summary>台とカメラの版（段2 その1b。2026-12-31 に本人が案イに決めた）。true＝案イ：台を右へ広げ（幅 32.9P）、カメラを引く。false＝前の台とカメラ（案ア。幅 26.6P）。前の版は、メニュー「2k」で作り直すときだけ使う。</summary>
        public static bool WideSea = true;
        /// <summary>台の外形：前（A）と、広げた形（I）。左の縁・左手前・奥の縁は同じ。右の縁を 12.9 → 19.2 へ。</summary>
        public static readonly Vector2[] BaseA = P(-13.7f, -4.6f, -13.0f, -7.0f, -9.6f, -8.75f, -4.6f, -9.3f, 8.1f, -9.3f, 12.9f, -5.4f, 12.9f, 7.7f, -13.7f, 7.7f), BaseI = P(-13.7f, -4.6f, -13.0f, -7.0f, -9.6f, -8.75f, -4.6f, -9.3f, 14.2f, -9.3f, 19.2f, -5.2f, 19.2f, 7.7f, -13.7f, 7.7f);
        public static Vector2[] Base => WideSea ? BaseI : BaseA;
        /// <summary>前の台の右の縁から、外へ出た長さ（P）。前の台の中と、左・奥では 0。広げた分の、海の底を決めるのに使う。</summary>
        public static float Beyond(Vector2 q) { Vector2 a = BaseA[4], d = (BaseA[5] - a).normalized; return WideSea ? Mathf.Max(0f, Mathf.Max(q.x - BaseA[5].x, Vector2.Dot(q - a, new Vector2(d.y, -d.x)))) : 0f; }
        /// <summary>砂浜：波打ちぎわの線（岸壁の左の壁の中から、手前の壁の中まで）と、岸壁の下に隠れる線。高さは、波打ちぎわからの距離で、BeachRun までに BeachTop（ドット）へ上がり、そこから平ら。</summary>
        static readonly Vector2[] Shore = P(-2.4f, -2.95f, -3.7f, -3.45f, -4.9f, -4.2f, -5.75f, -5.1f, -5.75f, -6.3f, -4.8f, -7.6f, -3.6f, -7.5f, -2.7f, -7.9f, -1.7f, -8.65f, -0.3f, -8.75f, 0.6f, -8.1f, 0.85f, -7.1f, 0.6f, -5.6f);
        public static readonly Vector2[] BeachBack = P(-0.6f, -5.3f, -2.0f, -4.8f, -2.2f, -4.0f);
        public const float BeachTop = 14f, BeachRun = 1.7f;
        /// <summary>岸壁。辺 0〜QuayEdges−1 に、石の縁と壁を作る（残りの辺は、崖の中）。辺 1 に、砂浜へ下りる階段。辺 2 が手前の縁。辺 4 が、右の端のまっすぐな縁（段2で、桟橋をつなぐ所）。</summary>
        public static readonly Vector2[] QuayP = P(-3.05f, -1.2f, -2.62f, -5.0f, 0.5f, -6.0f, 7.2f, -6.15f, 9.95f, -4.7f, 10.45f, -0.7f, 9.6f, 0.35f, 7.2f, 0.9f, -2.9f, -1.0f);
        public const int QuayEdges = 7, QuayFront = 2;
        /// <summary>中の段。辺 0 が、入り江の奥の、滝の崖（海に直接面する）。辺 2 が、洞窟の場所。辺 3〜4 の下が、岸壁。</summary>
        public static readonly Vector2[] MidP = P(-7.2f, -1.42f, -4.78f, -1.32f, -4.6f, -1.62f, -3.05f, -1.42f, 2.25f, -0.716f, 6.4f, -0.21f, 7.4f, 0.8f, 7.7f, 2.6f, 7.2f, 4.4f, 6.0f, 5.5f, 3.0f, 5.8f, -3.2f, 6.0f, -5.4f, 4.4f, -5.5f, 1.4f, -6.9f, 0.4f);
        public static readonly Vector2[] UpP = P(-13.02f, -2.5f, -11.5f, -4.38f, -8.6f, -4.45f, -7.25f, -3.3f, -6.98f, -1.3f, -6.5f, 0.3f, -4.85f, 1.5f, -4.85f, 3.6f, -2.69f, 4.0f, -2.69f, 5.77f, 1.6f, 5.5f, 3.42f, 5.5f, 3.62f, 4.85f, 5.5f, 5.05f, 6.5f, 5.6f, 6.4f, 6.95f, -11.6f, 6.65f, -13.02f, 5.0f);
        /// <summary>上の段の、岩を並べない辺（階段の上り口）。</summary>
        public const int UpOpenEdge = 8;
        /// <summary>岩の出っぱりの上限（ドット。辺の番号ごと）：階段のうしろ、空けておく所のうしろ、台のうしろと左の縁の近く（台から、はみ出さないように）。</summary>
        public static readonly Dictionary<int, float> UpLimit = new Dictionary<int, float> { { 0, 18f }, { 1, 28f }, { 2, 28f }, { 3, 6f }, { 4, 6f }, { 5, 13f }, { 6, 13f }, { 7, 16f }, { 9, 20f }, { 10, 8f }, { 11, 8f }, { 12, 8f }, { 13, 26f }, { 15, 28f }, { 16, 30f }, { 17, 11f } }, MidLimit = new Dictionary<int, float> { { 0, 13f }, { 1, 8f }, { 2, 8f }, { 3, 13f }, { 4, 13f } };

        /// <summary>下の階段（岸壁 → 中の段。画面の右へ上る）：上り始めの角（r、f の手前の端）。踊り場。</summary>
        public static readonly Vector2 LowStair = new Vector2(0.41f, -2.33f), HighStair = new Vector2(1.2f, 3.69f);
        /// <summary>階段の向き：上るほど奥へ寄る角度（度）。段の面が、固定アングルから見えるように。</summary>
        public const float LowAng = 8f, HighAng = 8f;
        static Vector2 Turn(Vector2 at, float dir, float ang, float x, float z) { float c = Mathf.Cos(ang * Mathf.Deg2Rad), s = Mathf.Sin(ang * Mathf.Deg2Rad); return at + new Vector2(dir * (c * x - s * z), s * x + c * z) / Person; }
        /// <summary>階段の座標（ドット。x＝上る向き、z＝手前の端から奥へ）→ 割り付けの場所。</summary>
        public static Vector2 Low(float x, float z) => Turn(LowStair, 1f, LowAng, x, z);
        public static Vector2 High(float x, float z) => Turn(HighStair, -1f, HighAng, x, z);
        public const float LandL = 66f, LandDepth = 82f;
        /// <summary>石の面と、土の道・草地との境を、しめる縁の石（段2 その5）：幅（ドット。見下ろし 30°の固定アングルで 3画素より太い）と、地面からの高さ（土の道の面は、地面の 0.4〜0.8 上。それより上）。</summary>
        public const float RimW = 10f, RimH = 1f;
        /// <summary>上の階段の、いちばん上の段の、上る向きの長さ。</summary>
        public const float TopStep = 20f;
        /// <summary>石の面（縁の石まで。反時計回り）：踊り場、上の階段の上の端。土の道は、この中へ入らない（段2 その5。その前は、道の始まりの 20ドットほどが、石の上にかぶっていた）。</summary>
        public static Vector2[][] Paved { get { Vector2[] B(System.Func<float, float, Vector2> g, float x0, float x1, float z0, float z1) { var b = new[] { g(x0, z0), g(x1, z0), g(x1, z1), g(x0, z1) }; if (Area(b) < 0f) System.Array.Reverse(b); return b; } float xl = ((Mid - Quay) / Riser - 1) * Tread + 4f, xh = ((Up - Mid) / Riser - 1) * Tread; return new[] { B(Low, xl - 20f, xl + LandL + 7f, -7f, LandDepth + RimW), B(High, xh - 20f, xh + TopStep + RimW, -7f, StairW + 24f) }; } }
        /// <summary>凸の多角形 s から、凸の多角形 hole（反時計回り）の中を、切り落とした残り（いくつかの凸の多角形）。重ならなければ null。</summary>
        public static List<List<Vector2>> Cutout(List<Vector2> s, Vector2[] hole)
        {
            List<Vector2> Half(List<Vector2> p, Vector2 o, Vector2 n) { var r = new List<Vector2>(); for (int i = 0; i < p.Count; i++) { Vector2 a = p[i], b = p[(i + 1) % p.Count]; float fa = Vector2.Dot(a - o, n), fb = Vector2.Dot(b - o, n); if (fa >= 0f) r.Add(a); if (fa >= 0f != fb >= 0f) r.Add(Vector2.Lerp(a, b, fa / (fa - fb))); } return r; }
            const float Small = 1e-7f; var o2 = new List<List<Vector2>>(); var rest = s; for (int i = 0; i < hole.Length && rest.Count > 2; i++) { Vector2 a = hole[i], e = (hole[(i + 1) % hole.Length] - a).normalized, n = new Vector2(e.y, -e.x); var outer = Half(rest, a, n); if (outer.Count > 2 && Mathf.Abs(Area(outer)) > Small) o2.Add(outer); rest = Half(rest, a, -n); } return rest.Count > 2 && Mathf.Abs(Area(rest)) > Small ? o2 : null;
        }

        public static readonly Vector2 Lighthouse = new Vector2(-10.01f, -1.35f), Annex = new Vector2(-8.47f, 2.51f), AnnexDoor = new Vector2(-8.34f, 1.66f);
        /// <summary>人：岸壁の広場に1人、灯台のそばに1人。人の大きさを合わせる所（踊り場の手前の端）。</summary>
        public static readonly Vector2 PersonQuay = new Vector2(2.5f, -4.2f), PersonUp = new Vector2(-8.35f, -1.85f), PersonRef = new Vector2(4.43f, -1.61f);
        /// <summary>固定アングル：見る点（海面からの高さ。P）と、合わせる所での 1P の、画面での長さ（画素。人は、この Human 倍に写る）。</summary>
        public static readonly Vector3 LookA = new Vector3(-0.38f, 2.048f, -0.72f); public const float RefPx = 40.1f;
        /// <summary>案イ（段2 その1b）：見る点と、カメラの距離（マス）。向き・見下ろし・画角は、前と同じ。画面の余りは、左右 約20画素、下 約25画素、残りを全部、上（空）へ。</summary>
        public static readonly Vector3 LookI = new Vector3(2.72f, 3.65f, -0.72f); public const float DistI = 15.9f;
        public static Vector3 Look => WideSea ? LookI : LookA;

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
            K("岸壁：倉庫の場所", Quay, 7.68f, -2.43f, 4.0f, 3.5f, 7f),
            K("岸壁：広場", Quay, 3.18f, -4.12f, 5.0f, 3.0f, 1f),
            K("岸壁：階段の下り口の前", Quay, -1.05f, -3.02f, 3.0f, 3.0f, 8f),
            K("中の段：家の場所 1", Mid, -3.06f, 1.75f, 2.5f, 2.5f, 7f),
            K("中の段：家の場所 2", Mid, -0.50f, 2.06f, 2.5f, 2.5f, 7f),
            K("中の段：家の場所 3", Mid, 5.10f, 3.22f, 2.5f, 2.5f, 7f),
            K("中の段：道", Mid, 0.83f, 0.19f, 11.0f, 1.5f, 7f),
            K("中の段：下の階段の上り口の前", Mid, 4.70f, 0.85f, 2.0f, 2.0f, 7f),
            K("中の段：上の階段の上り口の前", Mid, 2.24f, 3.66f, 2.0f, 2.0f, -8f),
            K("中の段：滝の口", Mid, -5.75f, -0.61f, 1.0f, 1.5f, 2.3f),
            K("上の段：上の階段の下り口の前", Up, -3.91f, 5.36f, 2.0f, 2.0f, -8f)
        };
        /// <summary>海に、何も置かない所（段1 その1d で足した。滝・岩は、あとの順で作る）。</summary>
        public static readonly Keep[] SeaKeeps =
        {
            K("海：滝つぼ", Sea, -5.80f, -2.75f, 2.0f, 2.0f, 2.3f),
            K("海：アーチの岩の場所", Sea, -11.15f, -6.12f, 3.0f, 2.0f, -12f),
            K("海：岩場の場所", Sea, -7.75f, -6.85f, 3.0f, 2.0f, -10f)
        };
        /// <summary>崖の面（段の縁の線の、左の端と右の端）：滝の崖（海面から中の段まで）、洞窟の場所（海面から CaveH まで。P）。</summary>
        public static readonly Vector2[] FallFace = P(-6.88f, -1.407f, -4.8f, -1.321f), CaveFace = P(-4.58f, -1.617f, -3.08f, -1.424f);
        public const float CaveH = 1.5f;
        /// <summary>灯台と付属の建物のまわりの、歩ける幅。</summary>
        public const float Ring = 2f;

        /// <summary>砂浜へ下りる階段：岸壁の辺 BeachStairEdge の、BeachStairAt（0〜1）の所から、縁と直角に、外へ下りる。最後の1段は、砂の上（BeachTop）。</summary>
        public const int BeachStairEdge = 1; public const float BeachStairAt = 0.42f, BeachStairW = 60f;

        /// <summary>砂浜への階段の座標（ドット。x＝縁に沿って、まん中から右へ。z＝縁から外へ）→ 割り付けの場所。段の数は、BeachStepN（最後は砂）。</summary>
        public static Vector2 BeachStep(float x, float z) { Vector2 a = QuayP[BeachStairEdge], b = QuayP[BeachStairEdge + 1], t = (b - a).normalized; return Vector2.Lerp(a, b, BeachStairAt) + (t * x + new Vector2(t.y, -t.x) * z) / Person; }
        public static int BeachStepN => Mathf.RoundToInt((Quay - BeachTop) / Riser);

        /// <summary>踏み分け道（中の段、上の段）。中の段の1本目は、家の前の道（幅の半分 MainPath ドット）。ほかは 13ドット。</summary>
        public const float MainPath = 24f;
        public static readonly Vector2[][] MidPaths = { P(-4.7f, -0.5f, -2.0f, -0.17f, 1.0f, 0.2f, 4.0f, 0.55f, 6.2f, 0.95f, 7.0f, 2.0f), P(4.5f, -0.6f, 4.6f, 0.0f, 4.7f, 0.5f), P(1.7f, 0.4f, 2.1f, 1.6f, 2.35f, 3.0f, 2.1f, 4.0f, 1.25f, 4.2f) };
        public static readonly Vector2[][] UpPaths = { P(-2.65f, 4.75f, -3.9f, 4.85f, -5.4f, 4.3f, -6.2f, 2.6f, -7.0f, 0.9f, -7.7f, -0.4f, -8.9f, -1.4f), P(-6.9f, 1.4f, -7.4f, 1.15f, -7.9f, 1.15f, -8.15f, 1.7f), P(-7.7f, -0.2f, -8.7f, 0.5f, -10.3f, 0.6f, -11.8f, -0.4f) };

        /// <summary>木（種類 0 広葉樹・1 花の咲く木・2 針葉樹、横、奥、高さ）と、低木（横、奥、高さ）。</summary>
        public static readonly (int k, float r, float f, float h)[] UpTrees =
        {
            (2, -12.4f, 1.0f, 1.8f), (2, -12.4f, 1.9f, 2.0f), (1, -12.35f, 3.05f, 1.6f), (2, -12.35f, 4.2f, 1.7f), (2, -11.75f, 5.3f, 1.6f), (2, -10.8f, 5.95f, 1.3f), (1, -9.8f, 6.0f, 1.35f), (2, -8.8f, 6.05f, 1.35f), (2, -7.8f, 6.05f, 1.35f), (0, -6.75f, 5.9f, 1.4f), (2, -5.7f, 6.0f, 1.4f),
            (2, -2.0f, 6.35f, 1.3f), (1, 0.3f, 6.2f, 1.3f), (2, 2.4f, 6.25f, 1.35f), (0, 4.3f, 5.6f, 1.35f), (2, 5.4f, 5.65f, 1.4f), (2, 3.5f, 6.25f, 1.35f), (1, 5.6f, 6.3f, 1.3f)
        };
        public static readonly (int k, float r, float f, float h)[] MidTrees = { (1, 7.05f, 3.0f, 1.4f), (2, 6.75f, 4.0f, 1.6f) };
        public static readonly Vector3[] UpShrubs = { new Vector3(-12.55f, 0.4f, .4f), new Vector3(-11.3f, 6.2f, .5f), new Vector3(-5.35f, 5.4f, .45f), new Vector3(-1.0f, 5.95f, .45f), new Vector3(1.2f, 5.85f, .5f), new Vector3(3.0f, 5.75f, .45f), new Vector3(3.95f, 5.2f, .45f), new Vector3(4.95f, 5.35f, .5f), new Vector3(6.05f, 5.9f, .45f), new Vector3(-6.2f, 5.75f, .4f) };
        public static readonly Vector3[] MidShrubs = { new Vector3(-6.6f, -0.75f, .4f), new Vector3(-5.05f, 0.75f, .4f), new Vector3(-2.5f, 3.62f, .4f), new Vector3(3.55f, 2.1f, .4f), new Vector3(7.0f, 2.3f, .4f), new Vector3(7.25f, 1.9f, .45f), new Vector3(7.0f, 0.75f, .4f) };
        public static readonly Vector3[] QuayShrubs = { new Vector3(7.8f, 0.25f, .45f), new Vector3(8.5f, 0.3f, .4f) };

        // ================= 形の計算 =================
        public static float Area(IList<Vector2> p) { float a = 0; for (int i = 0; i < p.Count; i++) { var q = p[(i + 1) % p.Count]; a += p[i].x * q.y - q.x * p[i].y; } return a * 0.5f; }
        public static bool Inside(IList<Vector2> p, Vector2 q) { bool c = false; for (int i = 0, j = p.Count - 1; i < p.Count; j = i++) if ((p[i].y > q.y) != (p[j].y > q.y) && q.x < (p[j].x - p[i].x) * (q.y - p[i].y) / (p[j].y - p[i].y) + p[i].x) c = !c; return c; }
        public static float SegDist(Vector2 a, Vector2 b, Vector2 q) { var ab = b - a; return (q - a - ab * Mathf.Clamp01(Vector2.Dot(q - a, ab) / ab.sqrMagnitude)).magnitude; }
        public static float EdgeDist(IList<Vector2> p, Vector2 q) { float b = 1e9f; for (int i = 0; i < p.Count; i++) b = Mathf.Min(b, SegDist(p[i], p[(i + 1) % p.Count], q)); return b; }
        public static float LineDist(IList<Vector2> p, Vector2 q) { float b = 1e9f; for (int i = 0; i + 1 < p.Count; i++) b = Mathf.Min(b, SegDist(p[i], p[i + 1], q)); return b; }
        /// <summary>多角形（反時計回り）の点 i を、内側へ d 寄せた点。柵を、縁に沿わせるときに使う。</summary>
        public static Vector2 Inset(IList<Vector2> p, int i, float d) { int n = p.Count; Vector2 a = p[(i + n - 1) % n], b = p[i % n], c = p[(i + 1) % n], t = (b - a).normalized, u = (c - b).normalized, m = new Vector2(-t.y - u.y, t.x + u.x).normalized; return b + m * (d / Mathf.Max(0.4f, Vector2.Dot(m, new Vector2(-t.y, t.x)))); }
        /// <summary>耳切り（返り値は、点の番号の組）。</summary>
        public static List<(int a, int b, int c)> Tris(IList<Vector2> p)
        {
            var id = Enumerable.Range(0, p.Count).ToList(); if (Area(p) < 0) id.Reverse(); var o = new List<(int, int, int)>(); float Cr(int a, int b, int c) => (p[b].x - p[a].x) * (p[c].y - p[a].y) - (p[b].y - p[a].y) * (p[c].x - p[a].x); int guard = 0;
            while (id.Count > 3 && guard++ < 999) for (int k = 0; k < id.Count; k++) { int a = id[(k + id.Count - 1) % id.Count], b = id[k], c = id[(k + 1) % id.Count]; if (Cr(a, b, c) <= 1e-7f || id.Any(q => q != a && q != b && q != c && Cr(a, b, q) >= 0 && Cr(b, c, q) >= 0 && Cr(c, a, q) >= 0)) continue; o.Add((a, b, c)); id.RemoveAt(k); break; }
            o.Add((id[0], id[1], id[2])); return o;
        }
        public static readonly Vector2[] ShoreLine = Smooth(Shore, 0.15f).ToArray();
        /// <summary>砂浜の輪（波打ちぎわ＋岸壁の下の線。反時計回り）。</summary>
        public static readonly Vector2[] Beach = ShoreLine.Concat(BeachBack).ToArray();
        /// <summary>砂の高さ（ドット）。</summary>
        public static float SandY(Vector2 q) => Mathf.Min(BeachTop, -2f + (BeachTop + 2f) * LineDist(ShoreLine, q) / BeachRun);
        /// <summary>角を2回まるめた線を、step（P）ごとの点にする。</summary>
        public static List<Vector2> Smooth(Vector2[] c, float step)
        {
            var p = c.ToList(); for (int k = 0; k < 3; k++) { var q = new List<Vector2> { p[0] }; for (int i = 0; i + 1 < p.Count; i++) { q.Add(Vector2.Lerp(p[i], p[i + 1], 0.25f)); q.Add(Vector2.Lerp(p[i], p[i + 1], 0.75f)); } q.Add(p[p.Count - 1]); p = q; }
            var o = new List<Vector2> { p[0] }; float rest = step; for (int i = 0; i + 1 < p.Count; i++) { float l = (p[i + 1] - p[i]).magnitude, at = 0; while (l - at >= rest) { at += rest; o.Add(Vector2.Lerp(p[i], p[i + 1], at / l)); rest = step; } rest -= l - at; } return o;
        }
    }
}
