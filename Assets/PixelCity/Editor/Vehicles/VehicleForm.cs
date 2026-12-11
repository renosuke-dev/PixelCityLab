using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-10 塊A（車の作り直し）：車を「形を正」にして作る。
    /// これまで（VehicleShell・VehicleShell2）は、Codex が描いた4つの図（上・横・前・後ろ）の輪郭から形を起こし、同じ図を面に貼っていた。
    /// 4つの図は別々に描かれた絵なので、窓の位置や車体の幅が図どうしで合わず（報告 A-1：車体の幅 前の図 124・上の図 98 など）、
    /// どれか1つの図に合わせると、ほかの向きでずれた。ここでは、形を先に数字で決め、絵をその形に合わせて作る。
    ///
    /// 形：長さの向きに断面を並べ、となりどうしを四角形でつなぐ（1つのつながった殻）。断面は、左の下 → 左の側面 → 窓の下の端 →
    ///     窓の上の端 → 屋根の縁 → 屋根の中央 → 右の側面 → 右の下、の決まった点の並び（どの断面も同じ数）。
    ///     高さは、長さの位置ごとの「肩（窓の下の線・ボンネット・トランクの高さ）」「窓の上の端」「屋根の縁」の折れ線で決める。
    ///     窓の四隅・柱・バンパーの段は、その位置に断面を置くので、必ず形の頂点に来る。
    /// 面の役割（サブメッシュ）：塗装・ガラス・黒い樹脂（柱）・ライト・グリルとバンパー・車輪・底。ドアミラーは子（"ドアミラー"）。
    /// 絵：1台に1枚の絵（アトラス）。横（左・右）・上・前・後ろ・前の窓・後ろの窓の区画を、形と同じ数字から描く
    ///     （塗装の質感を敷き、ガラスは窓の形に切って縁に黒い帯、ドアの線・取っ手・ライトなどは決めた位置に置く）。
    ///     面は、その区画を、引き伸ばさずにまっすぐ投影して貼る。素材の絵は Codex の原案から（Art/Textures/Vehicles/Form/Parts）。
    /// 細かさ：1マス 256ドット（1ドット＝約1.56cm。1m＝64ドット）。
    /// </summary>
    public static class VehicleForm
    {
        public const int Dpu = 256;
        const float D = 1f / Dpu;
        public const string FormFolder = PixelAssetUtil.TextureFolder + "/Vehicles/Form";
        public const string PartFolder = FormFolder + "/Parts";
        public const string MeshFolder = PixelAssetUtil.ModelFolder + "/Vehicles";
        public const string MirrorChild = VehicleShell2.MirrorChild;

        // ================= 折れ線 =================
        /// <summary>長さの位置 s（前の端からのドット）ごとの値。点の間は直線。段にしたい所は、s を 0.01 ずらした2点で書く。</summary>
        public sealed class Curve
        {
            readonly float[] xs, ys;
            public Curve(params float[] sv) { int n = sv.Length / 2; xs = new float[n]; ys = new float[n]; for (int i = 0; i < n; i++) { xs[i] = sv[2 * i]; ys[i] = sv[2 * i + 1]; } }
            public static Curve Const(float v) => new Curve(0f, v, 100000f, v);
            public float At(float s)
            {
                if (s <= xs[0]) return ys[0];
                if (s >= xs[^1]) return ys[^1];
                int i = 0; while (i + 1 < xs.Length && xs[i + 1] < s) i++;
                float t = (s - xs[i]) / Mathf.Max(1e-5f, xs[i + 1] - xs[i]);
                return Mathf.Lerp(ys[i], ys[i + 1], t);
            }
            public IEnumerable<float> Keys => xs;
        }

        public enum Role { Paint = 0, Glass = 1, Trim = 2, Light = 3, Bumper = 4, Wheel = 5, Under = 6 }
        static readonly string[] RoleName = { "Paint", "Glass", "Trim", "Light", "Bumper", "Wheel", "Under" };
        static readonly float[] RoleSmooth = { 0.45f, 0.72f, 0.12f, 0.6f, 0.3f, 0.2f, 0.05f };

        /// <summary>殻1つ（乗用車の車体、トラックの運転席、トラックの荷台など）。数字はドット（1マス256ドット）。</summary>
        public sealed class Body
        {
            public string region = "";          // 絵の区画の名前の頭（トラックの荷台は "BOX_"）
            public float s0, s1;                // 長さの範囲（前の端・後ろの端）
            public Curve yb;                    // 底の高さ（車輪のアーチは別に足す）
            public Curve S;                     // 肩＝窓の下の端・ボンネット・トランクの高さ
            public Curve SL, SR;                // 左右で肩が違う所（バスの扉）。null なら S
            public Curve G;                     // 窓の上の端（窓がない所は S と同じ）
            public Curve T;                     // 屋根の縁の高さ（窓の上の端より上の帯。乗用車は G と同じ）
            public Curve crown;                 // 屋根・ボンネットの中央のふくらみ
            public Curve hw;                    // 車体の半分の幅（いちばん広い所）
            public Curve rocker = Curve.Const(20f), bumperTop = Curve.Const(34f);
            public float cornerF = 10f, cornerR = 8f;   // 上から見た角の丸み（半径）
            public float shoulderIn = 3f, shoulderDrop = 3f; // 肩の内への入り、肩の下の線
            public float tumble = 0.3f;         // 窓の面の内への傾き（高さ1ドットあたり）
            public float roofCorner = 4f;       // 屋根の縁の丸み
            public Curve roofCornerAt;          // 場所ごとの屋根の縁の丸み（バンパーの段では 0。null なら roofCorner）
            public List<(float a, float b)> glassL = new(), glassR = new(), trimL = new(), trimR = new();
            public (float a, float b)? wshield, rwin;   // 屋根の帯のガラス（前の窓・後ろの窓）
            public float bumperF = -1f, bumperR = 1e9f; // この s より前・後ろの、バンパーの線より下はバンパー
            public List<float> extra = new();   // 断面を必ず置く s
            public float step = 3f;             // 断面のふだんの間隔
            public bool solidTop;               // true：上の面も塗装の区画（荷台）
            public float tileSoft;              // 2026-12-10 塊A2：荷台の質感の絵の明暗を、平均の色へ寄せる割合（0〜1）
            public Curve flare;                 // 2026-12-10 塊B：車輪のまわりの張り出し（肩の下の線より下の段だけを、外へ出す幅。null なら 0）
        }

        /// <summary>箱の部品（ライト・グリル・燃料タンクなど）。front の面に、proj の区画の絵を貼る。ほかの面は黒い樹脂の色。</summary>
        public sealed class PartBox
        {
            public Role role; public string proj; // "FRONT"・"BACK"・"SIDE"・"TOP"・"SOLID"
            public Vector3 min, max;               // (x, y, s)：s は長さの位置
            public string solid;                   // proj が SOLID のときの色の名前
        }

        public sealed class Axle { public float s, r, width; public bool dual; public bool arch = true; public float archR; }

        public sealed class MirrorDef { public float s, y, h, w, d, arm, armH; public bool hang; }

        /// <summary>車1台の決まり。</summary>
        public sealed class Def
        {
            public string name, kind, oldSide; // oldSide：車輪の絵を切り出す、これまでの横の図
            public float L, W, H;              // 長さ・幅・高さ（ドット）
            public List<Body> bodies = new();
            public List<Axle> axles = new();
            public List<PartBox> parts = new();
            public MirrorDef mirror;
            public Color32 paint = new Color32(200, 60, 50, 255);
            public Action<Composer> draw;      // 絵を描く（形と同じ数字から）
            public string label = "";
            // 2026-12-10 描き込み（塊A2）：ガラスの奥の車内、描き込みの追加、車輪の絵
            public List<VehicleFormDetail.InItem> interior = new();
            public Action<Composer> detail;    // 描き込み（draw のあと）
            public string wheelSprite, wheelSprite2, treadSprite; // 車輪の絵（前・後ろの複輪）と接地面の溝。null なら、これまでの横の図から切り出す
            public float wheelScale = 1f;      // 車輪の絵の、ホイールの大きさの合わせ（絵の円の半径 ÷ 区画の円の半径）
        }

        // ================= 形：断面 =================
        const int RowsPerSide = 10; // r0 底, r1 ロッカー, r2 バンパーの線, r3 ふくらみ, r4 肩の下, r5 窓の下, r6 窓の上, r6b 屋根の縁, r7 屋根の角, c1 屋根の半ば
        const int RingN = RowsPerSide * 2 + 1;

        internal static float ArchY(Def v, float s, float yb)
        {
            foreach (var a in v.axles)
            {
                if (!a.arch) continue;
                float R = a.archR > 0 ? a.archR : a.r + 3f, dz = s - a.s;
                if (Mathf.Abs(dz) < R) yb = Mathf.Max(yb, a.r + Mathf.Sqrt(R * R - dz * dz));
            }
            return yb;
        }

        /// <summary>断面の片側の点（x は絶対値、y）。side：-1 左、+1 右。</summary>
        static void SideRows(Def v, Body b, float s, int side, float[] x, float[] y)
        {
            float hwRaw = b.hw.At(s);
            float ds0 = s - b.s0, ds1 = b.s1 - s, hwc = hwRaw;
            if (b.cornerF > 0 && ds0 < b.cornerF) { float c = b.cornerF; hwc = Mathf.Min(hwc, hwRaw - c + Mathf.Sqrt(Mathf.Max(0f, c * c - (c - ds0) * (c - ds0)))); }
            if (b.cornerR > 0 && ds1 < b.cornerR) { float c = b.cornerR; hwc = Mathf.Min(hwc, hwRaw - c + Mathf.Sqrt(Mathf.Max(0f, c * c - (c - ds1) * (c - ds1)))); }
            float sc = hwc / Mathf.Max(1e-3f, hwRaw);
            float yb = ArchY(v, s, b.yb.At(s));
            float Sref = Mathf.Max(b.S.At(s), yb);
            var Sc = side < 0 ? (b.SL ?? b.S) : (b.SR ?? b.S);
            float S = Mathf.Max(Sc.At(s), yb);
            float G = Mathf.Max(Mathf.Max(S, Sref), b.G.At(s));
            float T = Mathf.Max(G, (b.T ?? b.G).At(s));
            float cr = b.crown.At(s), rc = b.roofCornerAt != null ? b.roofCornerAt.At(s) : b.roofCorner;
            float gw0 = hwRaw - b.shoulderIn;
            float gTop = gw0 - b.tumble * (G - Sref);
            float gB = gTop - b.tumble * 0.3f * (T - G);
            float Clamp(float d, float lo, float hi) => Mathf.Clamp(d, lo, Mathf.Max(lo, hi));
            y[0] = yb; x[0] = hwRaw - 3f;
            y[1] = Clamp(b.rocker.At(s), y[0], S); x[1] = hwRaw - 1.5f;
            y[2] = Clamp(b.bumperTop.At(s), y[1], S); x[2] = hwRaw - 0.5f;
            y[3] = Clamp((b.bumperTop.At(s) + S) * 0.5f, y[2], S); x[3] = hwRaw;
            y[4] = Clamp(S - b.shoulderDrop, y[3], S); x[4] = hwRaw - 1f;
            y[5] = S; x[5] = gw0;
            y[6] = G; x[6] = gTop;
            y[7] = T; x[7] = gB;
            y[8] = T + rc * 0.6f; x[8] = gB - rc;
            y[9] = y[8] + cr * 0.75f; x[9] = (gB - rc) * 0.5f;
            if (b.flare != null) { float fl = b.flare.At(s); for (int k = 0; k <= 4; k++) x[k] += fl * (k == 4 ? 0.5f : 1f); } // 2026-12-10 塊B：張り出し（肩の下の線の段は半分）
            for (int k = 0; k < RowsPerSide; k++) x[k] *= sc;
            // つぶれた段（同じ高さ）では、外へ出ないようにする（面が折り返さない）
            for (int k = 1; k < RowsPerSide; k++) if (y[k] - y[k - 1] < 0.01f) { y[k] = y[k - 1]; x[k] = Mathf.Min(x[k], x[k - 1]); }
        }

        static float CenterY(Body b, float s, Def v)
        {
            var x = new float[RowsPerSide]; var y = new float[RowsPerSide];
            SideRows(v, b, s, -1, x, y);
            return y[8] + b.crown.At(s);
        }

        /// <summary>断面の点（21個。左の r0〜c1、中央、右の c1〜r0）。</summary>
        static Vector3[] Ring(Def v, Body b, float s)
        {
            var r = new Vector3[RingN];
            var xl = new float[RowsPerSide]; var yl = new float[RowsPerSide]; var xr = new float[RowsPerSide]; var yr = new float[RowsPerSide];
            SideRows(v, b, s, -1, xl, yl); SideRows(v, b, s, +1, xr, yr);
            for (int k = 0; k < RowsPerSide; k++) { r[k] = P(v, -xl[k], yl[k], s); r[RingN - 1 - k] = P(v, xr[k], yr[k], s); }
            float yc = Mathf.Max(yl[8] + b.crown.At(s), Mathf.Max(yl[9], yr[9]));
            r[RowsPerSide] = P(v, 0f, yc, s);
            return r;
        }

        static Vector3 P(Def v, float x, float y, float s) => new Vector3(x * D, y * D, (v.L * 0.5f - s) * D);
        static float SOf(Def v, Vector3 p) => v.L * 0.5f - p.z / D;
        /// <summary>形の上の点を、ドットの (x, y, s) で。</summary>
        static Vector3 Dots(Def v, Vector3 p) => new Vector3(p.x / D, p.y / D, SOf(v, p));

        // ================= 絵の区画 =================
        public sealed class Region { public string name; public int w, h, x, y; public const int Pad = 4; }

        /// <summary>1台分の絵。区画ごとに、ドットの座標（左下が 0,0）で描く。</summary>
        public sealed class Composer
        {
            public readonly Dictionary<string, Region> regions = new();
            public int AW, AH;
            public Color32[] px;
            public readonly Dictionary<string, bool[]> glass = new(), trim = new(), any = new();
            public Def def;
            public Color32 paint;
            public Img paintTile, glassTile, dirt, resin, alu;

            public Region R(string n) => regions[n];
            public bool Has(string n) => regions.ContainsKey(n);
            public void Set(Region r, int x, int y, Color32 c)
            {
                if (x < -Region.Pad || y < -Region.Pad || x >= r.w + Region.Pad || y >= r.h + Region.Pad) return;
                int ax = r.x + Region.Pad + x, ay = r.y + Region.Pad + y;
                if (ax < 0 || ay < 0 || ax >= AW || ay >= AH) return;
                px[ay * AW + ax] = c;
            }
            public Color32 Get(Region r, int x, int y)
            {
                x = Mathf.Clamp(x, -Region.Pad, r.w + Region.Pad - 1); y = Mathf.Clamp(y, -Region.Pad, r.h + Region.Pad - 1);
                return px[(r.y + Region.Pad + y) * AW + r.x + Region.Pad + x];
            }
            bool[] Mask(Dictionary<string, bool[]> m, Region r) { if (!m.TryGetValue(r.name, out var a)) m[r.name] = a = new bool[(r.w + 2 * Region.Pad) * (r.h + 2 * Region.Pad)]; return a; }
            public bool IsGlass(Region r, int x, int y) { if (!glass.TryGetValue(r.name, out var a)) return false; int W = r.w + 2 * Region.Pad, H = r.h + 2 * Region.Pad; x += Region.Pad; y += Region.Pad; return x >= 0 && y >= 0 && x < W && y < H && a[y * W + x]; }
            public bool IsTrim(Region r, int x, int y) { if (!trim.TryGetValue(r.name, out var a)) return false; int W = r.w + 2 * Region.Pad, H = r.h + 2 * Region.Pad; x += Region.Pad; y += Region.Pad; return x >= 0 && y >= 0 && x < W && y < H && a[y * W + x]; }

            /// <summary>2026-12-10 塊A2：ガラスの画素の、形の上の位置（x・y・s、ドット）。車内をガラスごしに描くため。</summary>
            public readonly Dictionary<string, Vector3[]> glassPos = new();
            public bool GlassPos(Region r, int x, int y, out Vector3 p)
            {
                p = default; if (!glassPos.TryGetValue(r.name, out var a)) return false; int W = r.w + 2 * Region.Pad, H = r.h + 2 * Region.Pad; x += Region.Pad; y += Region.Pad;
                if (x < 0 || y < 0 || x >= W || y >= H) return false; p = a[y * W + x]; return !float.IsNaN(p.x);
            }
            public void MarkTriPos(Region r, Vector2 a, Vector2 b, Vector2 c, Vector3 pa, Vector3 pb, Vector3 pc)
            {
                int W = r.w + 2 * Region.Pad, H = r.h + 2 * Region.Pad;
                if (!glassPos.TryGetValue(r.name, out var m)) { glassPos[r.name] = m = new Vector3[W * H]; for (int i = 0; i < m.Length; i++) m[i] = new Vector3(float.NaN, 0, 0); }
                float area = (b.x - a.x) * (c.y - a.y) - (c.x - a.x) * (b.y - a.y);
                if (Mathf.Abs(area) < 1e-6f) return;
                float minx = Mathf.Min(a.x, Mathf.Min(b.x, c.x)), maxx = Mathf.Max(a.x, Mathf.Max(b.x, c.x)), miny = Mathf.Min(a.y, Mathf.Min(b.y, c.y)), maxy = Mathf.Max(a.y, Mathf.Max(b.y, c.y));
                for (int y = Mathf.FloorToInt(miny) - 1; y <= Mathf.CeilToInt(maxy); y++)
                    for (int x = Mathf.FloorToInt(minx) - 1; x <= Mathf.CeilToInt(maxx); x++)
                    {
                        var p = new Vector2(x + 0.5f, y + 0.5f);
                        float w0 = ((b.x - p.x) * (c.y - p.y) - (c.x - p.x) * (b.y - p.y)) / area, w1 = ((c.x - p.x) * (a.y - p.y) - (a.x - p.x) * (c.y - p.y)) / area, w2 = 1f - w0 - w1;
                        if (w0 < -0.08f || w1 < -0.08f || w2 < -0.08f) continue; // 縁の画素も、少し外まで（外へ延ばした位置）
                        int mx = x + Region.Pad, my = y + Region.Pad; if (mx < 0 || my < 0 || mx >= W || my >= H) continue;
                        if (!float.IsNaN(m[my * W + mx].x) && (w0 < 0 || w1 < 0 || w2 < 0)) continue;
                        m[my * W + mx] = pa * w0 + pb * w1 + pc * w2;
                    }
            }

            /// <summary>三角形（区画のドットの座標）を、ガラスや柱の印に塗る（画素の中心か角が入れば塗る）。</summary>
            public void MarkTri(string kind, Region r, Vector2 a, Vector2 b, Vector2 c)
            {
                var m = Mask(kind == "glass" ? glass : kind == "trim" ? trim : any, r);
                int W = r.w + 2 * Region.Pad, H = r.h + 2 * Region.Pad;
                float minx = Mathf.Min(a.x, Mathf.Min(b.x, c.x)), maxx = Mathf.Max(a.x, Mathf.Max(b.x, c.x)), miny = Mathf.Min(a.y, Mathf.Min(b.y, c.y)), maxy = Mathf.Max(a.y, Mathf.Max(b.y, c.y));
                float area = (b.x - a.x) * (c.y - a.y) - (c.x - a.x) * (b.y - a.y);
                if (Mathf.Abs(area) < 1e-6f) return;
                for (int y = Mathf.FloorToInt(miny) - 1; y <= Mathf.CeilToInt(maxy); y++)
                    for (int x = Mathf.FloorToInt(minx) - 1; x <= Mathf.CeilToInt(maxx); x++)
                    {
                        bool hit = false;
                        for (int q = 0; q < 5 && !hit; q++)
                        {
                            float ox = q == 0 ? 0.5f : (q == 1 || q == 3 ? 0.15f : 0.85f), oy = q == 0 ? 0.5f : (q < 3 ? 0.15f : 0.85f);
                            var p = new Vector2(x + ox, y + oy);
                            float w0 = (b.x - a.x) * (p.y - a.y) - (p.x - a.x) * (b.y - a.y), w1 = (c.x - b.x) * (p.y - b.y) - (p.x - b.x) * (c.y - b.y), w2 = (a.x - c.x) * (p.y - c.y) - (p.x - c.x) * (a.y - c.y);
                            hit = area > 0 ? (w0 >= 0 && w1 >= 0 && w2 >= 0) : (w0 <= 0 && w1 <= 0 && w2 <= 0);
                        }
                        if (!hit) continue;
                        int mx = x + Region.Pad, my = y + Region.Pad;
                        if (mx < 0 || my < 0 || mx >= W || my >= H) continue;
                        m[my * W + mx] = true;
                    }
            }

            // ---- 描く道具 ----
            public static Color32 Mul(Color32 c, float k) => new Color32((byte)Mathf.Clamp(c.r * k, 0, 255), (byte)Mathf.Clamp(c.g * k, 0, 255), (byte)Mathf.Clamp(c.b * k, 0, 255), 255);
            public static Color32 Lerp(Color32 a, Color32 b, float t) => new Color32((byte)Mathf.Lerp(a.r, b.r, t), (byte)Mathf.Lerp(a.g, b.g, t), (byte)Mathf.Lerp(a.b, b.b, t), 255);
            /// <summary>白に近い塗装の質感の絵を、色 c に塗り替える（明るさの比と、わずかな色のゆらぎを残す）。</summary>
            public static Color32 Tint(Color32 p, Color32 mean, Color32 c)
            {
                float lp = 0.2126f * p.r + 0.7152f * p.g + 0.0722f * p.b, lm = 0.2126f * mean.r + 0.7152f * mean.g + 0.0722f * mean.b;
                float k = lp / Mathf.Max(1f, lm);
                k = 1f + (k - 1f) * 1.3f; // 色むらを少し強める（暗い色では、むらが見えにくくなるため）
                float jr = (p.r - lp) - (mean.r - lm), jg = (p.g - lp) - (mean.g - lm), jb = (p.b - lp) - (mean.b - lm);
                return new Color32((byte)Mathf.Clamp(c.r * k + jr * 0.5f, 0, 255), (byte)Mathf.Clamp(c.g * k + jg * 0.5f, 0, 255), (byte)Mathf.Clamp(c.b * k + jb * 0.5f, 0, 255), 255);
            }
            public void FillPaint(Region r, Color32 c, int y0 = int.MinValue, int y1 = int.MaxValue, int x0 = int.MinValue, int x1 = int.MaxValue)
            {
                var mean = paintTile.Mean();
                for (int y = Math.Max(-Region.Pad, y0); y < Math.Min(r.h + Region.Pad, y1); y++)
                    for (int x = Math.Max(-Region.Pad, x0); x < Math.Min(r.w + Region.Pad, x1); x++)
                    {
                        var p = paintTile.Mirror(x + r.x * 7, y + r.y * 3);
                        Set(r, x, y, Tint(p, mean, c));
                    }
            }
            public void FillTile(Region r, Img tile, int y0 = int.MinValue, int y1 = int.MaxValue, int x0 = int.MinValue, int x1 = int.MaxValue)
            {
                for (int y = Math.Max(-Region.Pad, y0); y < Math.Min(r.h + Region.Pad, y1); y++)
                    for (int x = Math.Max(-Region.Pad, x0); x < Math.Min(r.w + Region.Pad, x1); x++)
                        Set(r, x, y, tile.Mirror(x, y));
            }
            /// <summary>汚れを、下の端（yBottom(x)）から上へ重ねる。</summary>
            public void Dirt(Region r, Func<int, int> yBottom, float strength = 0.65f)
            {
                for (int x = -Region.Pad; x < r.w + Region.Pad; x++)
                {
                    int yb = yBottom(x);
                    for (int k = 0; k < dirt.h; k++)
                    {
                        var d = dirt.Wrap(x + r.x * 5, k); // 絵の下の行が、車の下の端
                        if (d.a < 128) continue;
                        int y = yb + k; if (IsGlass(r, x, y)) continue;
                        Set(r, x, y, Lerp(Get(r, x, y), d, strength));
                    }
                }
            }
            /// <summary>パネルの継ぎ目：暗い線（1ドット）と、片側の明るい線（ドット絵の縁の線）。</summary>
            public void Seam(Region r, float x0, float y0, float x1, float y1, int lightDx = 1, int lightDy = 0)
            {
                int n = Mathf.CeilToInt(Mathf.Max(Mathf.Abs(x1 - x0), Mathf.Abs(y1 - y0))) + 1;
                var done = new HashSet<(int, int)>();
                for (int i = 0; i <= n; i++)
                {
                    float t = n == 0 ? 0 : i / (float)n;
                    int x = Mathf.FloorToInt(Mathf.Lerp(x0, x1, t)), y = Mathf.FloorToInt(Mathf.Lerp(y0, y1, t));
                    if (!done.Add((x, y))) continue;
                    var c = Get(r, x, y);
                    Set(r, x, y, Mul(c, 0.55f));
                    if (lightDx != 0 || lightDy != 0) { int lx = x + lightDx, ly = y + lightDy; if (!done.Contains((lx, ly))) Set(r, lx, ly, Mul(Get(r, lx, ly), 1.12f)); }
                }
            }
            /// <summary>部品の絵を、区画の (x, y)（左下）に置く。透明な所は描かない。</summary>
            public void Blit(Region r, Img part, int x, int y, bool flipX = false, bool flipY = false)
            {
                for (int j = 0; j < part.h; j++) for (int i = 0; i < part.w; i++)
                    {
                        var c = part.At(flipX ? part.w - 1 - i : i, flipY ? j : part.h - 1 - j);
                        if (c.a < 128) continue;
                        Set(r, x + i, y + j, c);
                    }
            }
            public void Rect(Region r, int x0, int y0, int x1, int y1, Color32 c) { for (int y = y0; y < y1; y++) for (int x = x0; x < x1; x++) Set(r, x, y, c); }
            /// <summary>ガラスと柱の印のところを塗る。ガラスの縁の 1ドットは黒い帯。</summary>
            public void PaintGlassAndTrim(Region r, Func<int, int, Color32> glassAt = null)
            {
                for (int y = -Region.Pad; y < r.h + Region.Pad; y++)
                    for (int x = -Region.Pad; x < r.w + Region.Pad; x++)
                    {
                        if (IsTrim(r, x, y)) { Set(r, x, y, resin.Mirror(x, y)); continue; }
                        if (!IsGlass(r, x, y)) continue;
                        bool edge = false;
                        for (int dy = -1; dy <= 1 && !edge; dy++) for (int dx = -1; dx <= 1; dx++) if (!IsGlass(r, x + dx, y + dy) && !IsTrim(r, x + dx, y + dy)) { edge = true; break; }
                        Set(r, x, y, edge ? new Color32(0x1A, 0x1C, 0x21, 255) : (glassAt != null ? glassAt(x, y) : glassTile.Wrap(x, y)));
                    }
            }
        }

        /// <summary>小さな画像（上の行から）。</summary>
        public sealed class Img
        {
            public int w, h; public Color32[] p; // 上の行から
            public Color32 At(int x, int y) => p[Mathf.Clamp(y, 0, h - 1) * w + Mathf.Clamp(x, 0, w - 1)];
            /// <summary>繰り返し（y は下から）。</summary>
            public Color32 Wrap(int x, int y) { x %= w; if (x < 0) x += w; y %= h; if (y < 0) y += h; return p[(h - 1 - y) * w + x]; }
            /// <summary>折り返しの繰り返し（原案の絵の端どうしがつながらない所の継ぎ目を出さない。2026-12-10）。</summary>
            public Color32 Mirror(int x, int y) { int X = ((x % (2 * w)) + 2 * w) % (2 * w), Y = ((y % (2 * h)) + 2 * h) % (2 * h); if (X >= w) X = 2 * w - 1 - X; if (Y >= h) Y = 2 * h - 1 - Y; return p[(h - 1 - Y) * w + X]; }
            Color32? _mean;
            public Color32 Mean()
            {
                if (_mean.HasValue) return _mean.Value;
                long r = 0, g = 0, b = 0, n = 0; foreach (var c in p) { if (c.a < 128) continue; r += c.r; g += c.g; b += c.b; n++; }
                n = Math.Max(1, n); _mean = new Color32((byte)(r / n), (byte)(g / n), (byte)(b / n), 255); return _mean.Value;
            }
            public static Img Load(string path)
            {
                var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                t.LoadImage(File.ReadAllBytes(path));
                var src = t.GetPixels32(); var img = new Img { w = t.width, h = t.height, p = new Color32[src.Length] };
                for (int y = 0; y < img.h; y++) Array.Copy(src, (img.h - 1 - y) * img.w, img.p, y * img.w, img.w);
                UnityEngine.Object.DestroyImmediate(t);
                return img;
            }
            public static Img Solid(int w, int h, Color32 c) { var i = new Img { w = w, h = h, p = new Color32[w * h] }; for (int k = 0; k < i.p.Length; k++) i.p[k] = c; return i; }
            public Img Crop(int x, int y, int cw, int ch) { var o = new Img { w = cw, h = ch, p = new Color32[cw * ch] }; for (int j = 0; j < ch; j++) for (int i = 0; i < cw; i++) o.p[j * cw + i] = At(x + i, y + j); return o; }
        }

        static readonly Dictionary<string, Img> s_parts = new();
        /// <summary>部品の絵（Parts/{名前}.png）。無ければ、その大きさの仮の色の板（名前を報告に書く）。</summary>
        public static Img Part(string name, int w, int h, Color32 fallback)
        {
            string path = $"{PartFolder}/{name}.png";
            if (File.Exists(path)) { if (!s_parts.TryGetValue(path, out var im)) s_parts[path] = im = Img.Load(path); return im; }
            s_missing.Add(name);
            return Img.Solid(w, h, fallback);
        }
        static readonly HashSet<string> s_missing = new();

        // ================= 組み立て =================
        sealed class Tri { public Vector3 a, b, c; public Vector2 ua, ub, uc; public Role role; public int group; public Vector3 na, nb, nc; public bool flat; }

        sealed class Ctx
        {
            public Def v; public List<Tri> tris = new(); public List<Tri> mirrorTris = new();
            public Composer comp;
            public int nextGroup = 1;
            public List<string> log = new();
            public List<(string what, Vector3[] corners)> windows = new();
        }

        /// <summary>区画の座標への投影（ドット）。</summary>
        static Vector2 Proj(Ctx c, Body b, string proj, Vector3 p)
        {
            float s = SOf(c.v, p), x = p.x / D, y = p.y / D, hwMax = c.v.W * 0.5f;
            switch (proj)
            {
                case "SIDE_L": case "SIDE_R": return new Vector2(s - b.s0, y);
                case "TOP": return new Vector2(s - b.s0, x + hwMax);
                case "FRONT": return new Vector2(hwMax - x, y);
                case "BACK": return new Vector2(hwMax + x, y);
                case "WS": case "RW":
                    {
                        var (a0, a1) = proj == "WS" ? b.wshield.Value : b.rwin.Value;
                        float sb = proj == "WS" ? a0 : a1, st = proj == "WS" ? a1 : a0; // 下の端・上の端
                        var p0 = new Vector2(sb, CenterY(b, sb, c.v)); var p1 = new Vector2(st, CenterY(b, st, c.v));
                        var dir = (p1 - p0).normalized;
                        float vv = Vector2.Dot(new Vector2(s, y) - p0, dir);
                        return new Vector2(proj == "WS" ? hwMax - x : hwMax + x, vv);
                    }
            }
            return Vector2.zero;
        }

        static string RegionName(Body b, string proj) => (proj == "WS" || proj == "RW") ? proj : b.region + proj;

        static Vector2 ToUV(Ctx c, string region, Vector2 d)
        {
            var r = c.comp.R(region);
            return new Vector2((r.x + Region.Pad + d.x) / c.comp.AW, (r.y + Region.Pad + d.y) / c.comp.AH);
        }

        /// <summary>色の板の区画（SOLID）の、名前の色の中心。</summary>
        static Vector2 SolidUV(Ctx c, string col)
        {
            int i = Array.IndexOf(SolidNames, col); if (i < 0) i = 0;
            return ToUV(c, "SOLID", new Vector2(i * 4 + 2f, 2f));
        }
        static readonly string[] SolidNames = { "trim", "under", "tread", "paint", "mirror", "chrome", "rim", "lamp" };

        /// <summary>面の向きから、塗装の区画を選ぶ。</summary>
        static string PickProj(Vector3 n)
        {
            float ax = Mathf.Abs(n.x), ay = Mathf.Abs(n.y), az = Mathf.Abs(n.z);
            if (ax >= ay * 0.95f && ax >= az * 0.95f) return n.x < 0 ? "SIDE_L" : "SIDE_R";
            if (n.y >= az * 0.95f && n.y >= ax) return "TOP";
            if (az >= ay) return n.z > 0 ? "FRONT" : "BACK";
            return n.y >= 0 ? "TOP" : (n.z > 0 ? "FRONT" : "BACK");
        }

        static bool In(List<(float a, float b)> rs, float s) { foreach (var r in rs) if (s > r.a && s < r.b) return true; return false; }

        /// <summary>殻を作る：断面を並べてつなぎ、前と後ろをふさぐ。</summary>
        static void BuildBody(Ctx c, Body b, bool layout)
        {
            var v = c.v;
            var ss = new SortedSet<float>();
            for (float s = b.s0; s < b.s1; s += b.step) ss.Add(Mathf.Round(s * 100f) / 100f);
            ss.Add(b.s0); ss.Add(b.s1);
            foreach (var k in b.S.Keys.Concat(b.G.Keys).Concat((b.T ?? b.G).Keys).Concat(b.yb.Keys).Concat(b.crown.Keys).Concat(b.hw.Keys).Concat((b.SL ?? b.S).Keys).Concat((b.SR ?? b.S).Keys)) if (k >= b.s0 && k <= b.s1) ss.Add(k);
            foreach (var lst in new[] { b.glassL, b.glassR, b.trimL, b.trimR }) foreach (var r in lst) { ss.Add(r.a); ss.Add(r.b); }
            if (b.wshield.HasValue) { ss.Add(b.wshield.Value.a); ss.Add(b.wshield.Value.b); }
            if (b.rwin.HasValue) { ss.Add(b.rwin.Value.a); ss.Add(b.rwin.Value.b); }
            if (b.bumperF > b.s0) ss.Add(b.bumperF); if (b.bumperR < b.s1) ss.Add(b.bumperR);
            foreach (var e in b.extra) ss.Add(e);
            foreach (var a in v.axles) { float R = a.archR > 0 ? a.archR : a.r + 3f; for (float s = a.s - R; s <= a.s + R + 0.01f; s += 1.5f) if (s > b.s0 && s < b.s1) ss.Add(Mathf.Round(s * 100f) / 100f); }
            for (float s = b.s0; s <= b.s0 + b.cornerF; s += 1f) ss.Add(s);
            for (float s = b.s1 - b.cornerR; s <= b.s1; s += 1f) if (s >= b.s0) ss.Add(s);
            var list = ss.Where(s => s >= b.s0 && s <= b.s1).ToList();
            // 近すぎる断面をまとめる（0.005 未満）。段のための 0.01 の組は残す
            var secS = new List<float>(); foreach (var s in list) if (secS.Count == 0 || s - secS[^1] > 0.005f) secS.Add(s);
            var rings = secS.Select(s => Ring(v, b, s)).ToList();
            if (layout) return;
            int group = c.nextGroup++;
            for (int i = 0; i + 1 < rings.Count; i++)
            {
                var A = rings[i]; var B = rings[i + 1]; float sm = (secS[i] + secS[i + 1]) * 0.5f;
                for (int e = 0; e < RingN; e++)
                {
                    int e1 = (e + 1) % RingN;
                    var a0 = A[e]; var a1 = A[e1]; var b1 = B[e1]; var b0 = B[e];
                    // 帯の番号と左右
                    int band; int side;
                    if (e == RingN - 1) { band = -1; side = 0; }
                    else if (e < RowsPerSide) { band = e; side = -1; }
                    else { band = RingN - 2 - e; side = +1; }
                    Role role = Role.Paint; string proj = null;
                    if (band < 0) role = Role.Under;
                    else if (band == 5)
                    {
                        var gl = side < 0 ? b.glassL : b.glassR; var tr = side < 0 ? b.trimL : b.trimR;
                        if (In(gl, sm)) { role = Role.Glass; proj = side < 0 ? "SIDE_L" : "SIDE_R"; }
                        else if (In(tr, sm)) role = Role.Trim;
                    }
                    else if (band >= 8)
                    {
                        if (b.wshield.HasValue && sm > b.wshield.Value.a && sm < b.wshield.Value.b) { role = Role.Glass; proj = "WS"; }
                        else if (b.rwin.HasValue && sm > b.rwin.Value.a && sm < b.rwin.Value.b) { role = Role.Glass; proj = "RW"; }
                    }
                    if (role == Role.Paint && band <= 1 && (sm < b.bumperF || sm > b.bumperR)) role = Role.Bumper;
                    AddQuad(c, b, group, role, proj, a0, a1, b1, b0);
                }
            }
            // 前と後ろのふた（左右の同じ段を結ぶはしご）
            Cap(c, b, group, rings[0], true); Cap(c, b, group, rings[^1], false);
            // 窓の四隅の記録（点検用）
            if (b.wshield.HasValue) RecordWindow(c, b, "前の窓", b.wshield.Value.a, b.wshield.Value.b, 8);
            if (b.rwin.HasValue) RecordWindow(c, b, "後ろの窓", b.rwin.Value.a, b.rwin.Value.b, 8);
            // 窓の縁の線：窓の範囲の中の断面の、縁の頂点（横の窓：r5・r6、前後の窓：r7）が、四隅を結ぶ直線から、どれだけ離れるか
            float Dev(int row, float sa, float sb)
            {
                var A = Ring(v, b, sa)[row]; var B = Ring(v, b, sb)[row]; float worst = 0f;
                for (int i = 0; i < secS.Count; i++) if (secS[i] > sa + 0.001f && secS[i] < sb - 0.001f)
                    {
                        var p = rings[i][row]; var ab = B - A; float t = Mathf.Clamp01(Vector3.Dot(p - A, ab) / Mathf.Max(1e-12f, ab.sqrMagnitude));
                        worst = Mathf.Max(worst, (A + ab * t - p).magnitude / D);
                    }
                return worst;
            }
            // 形の折れ点（折れ線の点）で区切り、区切りごとに測る（前の柱と屋根の縁の角は、決めた角）
            float DevK(int row, float sa, float sb, Curve k)
            {
                var cut = new List<float> { sa }; cut.AddRange(k.Keys.Where(x => x > sa + 0.001f && x < sb - 0.001f)); cut.Add(sb);
                float w = 0f; for (int i = 0; i + 1 < cut.Count; i++) w = Mathf.Max(w, Dev(row, cut[i], cut[i + 1])); return w;
            }
            var devs = new List<string>();
            foreach (var g in b.glassL) devs.Add($"左の横の窓 {g.a:F0}〜{g.b:F0}：下 {DevK(5, g.a, g.b, b.SL ?? b.S):F2}・上 {DevK(6, g.a, g.b, b.G):F2}");
            if (b.wshield.HasValue) devs.Add($"前の窓の左の縁 {DevK(8, b.wshield.Value.a, b.wshield.Value.b, b.T ?? b.G):F2}");
            if (b.rwin.HasValue) devs.Add($"後ろの窓の左の縁 {DevK(8, b.rwin.Value.a, b.rwin.Value.b, b.T ?? b.G):F2}");
            if (devs.Count > 0) c.log.Add("  窓の縁の線（四隅を結ぶ直線から、いちばん離れた頂点、ドット）：" + string.Join("、", devs));
            c.log.Add($"  殻（{(b.region == "" ? "車体" : b.region.TrimEnd('_'))}）：断面 {secS.Count}（{b.s0:F0}〜{b.s1:F0}）");
        }

        static void RecordWindow(Ctx c, Body b, string what, float sa, float sb, int row)
        {
            var A = Ring(c.v, b, sa); var B = Ring(c.v, b, sb);
            c.windows.Add((what, new[] { A[row], A[RingN - 1 - row], B[RingN - 1 - row], B[row] }));
        }

        /// <summary>
        /// 前と後ろのふた：断面の点を囲む多角形を、耳を切る方法で三角形に分ける（同じ直線の上に並ぶ点も、三角形の頂点として残す。
        /// 2026-12-10：はしごで結ぶと、バンパーの段の上で点が一直線に並ぶ所の三角形がつぶれ、ふたに穴が開いた）。
        /// 役割は、バンパーの範囲ならバンパー、ほかは塗装。
        /// </summary>
        static void Cap(Ctx c, Body b, int group, Vector3[] ring, bool front)
        {
            var pts = new List<Vector3>();
            foreach (var p in ring) if (pts.Count == 0 || (p - pts[^1]).sqrMagnitude > 1e-14f) pts.Add(p);
            while (pts.Count > 3 && (pts[0] - pts[^1]).sqrMagnitude < 1e-14f) pts.RemoveAt(pts.Count - 1);
            float s = SOf(c.v, ring[0]);
            Role role = (s <= b.bumperF + 0.01f || s >= b.bumperR - 0.01f) ? Role.Bumper : Role.Paint;
            var want = front ? Vector3.forward : Vector3.back;
            // 2D（x, y）。点の並びの向き（符号付きの面積）
            float Cross2(Vector3 o, Vector3 a, Vector3 q) => (a.x - o.x) * (q.y - o.y) - (a.y - o.y) * (q.x - o.x);
            float area = 0f; for (int i = 0; i < pts.Count; i++) { var p = pts[i]; var q = pts[(i + 1) % pts.Count]; area += p.x * q.y - q.x * p.y; }
            float sign = Mathf.Sign(area);
            var idx = Enumerable.Range(0, pts.Count).ToList();
            int guard = 0;
            while (idx.Count > 3 && guard++ < 2000)
            {
                bool cut = false;
                for (int k = 0; k < idx.Count && !cut; k++)
                {
                    int ia = idx[(k + idx.Count - 1) % idx.Count], ib = idx[k], ic = idx[(k + 1) % idx.Count];
                    var A = pts[ia]; var B = pts[ib]; var C = pts[ic];
                    float cr = Cross2(A, B, C) * sign;
                    if (cr <= 1e-10f) continue; // へこんだ所と、一直線の所は耳にしない
                    bool inside = false;
                    foreach (int j in idx)
                    {
                        if (j == ia || j == ib || j == ic) continue;
                        var P = pts[j];
                        if ((P - A).sqrMagnitude < 1e-14f || (P - B).sqrMagnitude < 1e-14f || (P - C).sqrMagnitude < 1e-14f) continue;
                        float w0 = Cross2(A, B, P) * sign, w1 = Cross2(B, C, P) * sign, w2 = Cross2(C, A, P) * sign;
                        if (w0 >= -1e-10f && w1 >= -1e-10f && w2 >= -1e-10f) { inside = true; break; }
                    }
                    if (inside) continue;
                    AddCapTri(c, b, group, role, A, B, C, want);
                    idx.RemoveAt(k); cut = true;
                }
                if (!cut) break;
            }
            if (idx.Count == 3) AddCapTri(c, b, group, role, pts[idx[0]], pts[idx[1]], pts[idx[2]], want);
            else if (idx.Count > 3) c.log.Add($"  ふたの三角形分けが残った（点 {idx.Count}）");
        }

        static void AddCapTri(Ctx c, Body b, int group, Role role, Vector3 a, Vector3 bb, Vector3 cc, Vector3 want)
        {
            if (Vector3.Dot(Vector3.Cross(bb - a, cc - a), want) < 0f) (bb, cc) = (cc, bb);
            AddTri(c, b, group, role, null, a, bb, cc, a, bb, cc, cc);
        }

        static void AddQuad(Ctx c, Body b, int group, Role role, string proj, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3)
        {
            AddTri(c, b, group, role, proj, p0, p1, p2, p0, p1, p2, p3);
            AddTri(c, b, group, role, proj, p0, p2, p3, p0, p1, p2, p3);
        }

        static void AddTri(Ctx c, Body b, int group, Role role, string proj, Vector3 a, Vector3 bb, Vector3 cc, Vector3 q0, Vector3 q1, Vector3 q2, Vector3 q3)
        {
            var n = Vector3.Cross(bb - a, cc - a);
            if (n.sqrMagnitude < 1e-14f) return; // つぶれた面は作らない
            // 四角形全体の向きで投影を決める（三角形ごとに区画が変わらない）
            var nq = Vector3.Cross(q2 - q0, q3 - q1); if (nq.sqrMagnitude < 1e-14f) nq = n;
            nq.Normalize();
            var t = new Tri { a = a, b = bb, c = cc, role = role, group = group };
            if (role == Role.Under) { t.ua = t.ub = t.uc = SolidUV(c, "under"); }
            else
            {
                string pj = proj ?? PickProj(nq);
                if (role == Role.Glass && proj == null) pj = PickProj(nq);
                string rn = RegionName(b, pj);
                if (!c.comp.Has(rn)) { pj = PickProj(nq); rn = RegionName(b, pj); }
                var da = Proj(c, b, pj, a); var db = Proj(c, b, pj, bb); var dc = Proj(c, b, pj, cc);
                t.ua = ToUV(c, rn, da); t.ub = ToUV(c, rn, db); t.uc = ToUV(c, rn, dc);
                var reg = c.comp.R(rn);
                if (role == Role.Glass) { c.comp.MarkTri("glass", reg, da, db, dc); c.comp.MarkTriPos(reg, da, db, dc, Dots(c.v, a), Dots(c.v, bb), Dots(c.v, cc)); }
                else if (role == Role.Trim) c.comp.MarkTri("trim", reg, da, db, dc);
            }
            c.tris.Add(t);
        }

        /// <summary>箱（部品）。front の面だけ絵の区画、ほかは色の板。</summary>
        static void AddBox(Ctx c, Body b, Role role, string proj, Vector3 mn, Vector3 mx, string solid = "trim", List<Tri> into = null, string sideSolid = "trim")
        {
            var v = c.v; int g = c.nextGroup++;
            // mn・mx は (x, y, s)。Unity の座標へ
            Vector3 W(float x, float y, float s) => P(v, x, y, s);
            float x0 = mn.x, x1 = mx.x, y0 = mn.y, y1 = mx.y, s0 = mn.z, s1 = mx.z;
            var corners = new[] { W(x0, y0, s1), W(x1, y0, s1), W(x1, y1, s1), W(x0, y1, s1), W(x0, y0, s0), W(x1, y0, s0), W(x1, y1, s0), W(x0, y1, s0) };
            // s0 が前（z が大きい）
            void Face(int i0, int i1, int i2, int i3, string fp, string col)
            {
                var a = corners[i0]; var bb = corners[i1]; var cc = corners[i2]; var dd = corners[i3];
                // 2026-12-11 軽くする 塊0：Vector3.normalized は長さ 1e-5 未満で 0 を返すので、小さい面（厚さの薄い部品の横の面）の
                // 向きが 0 になり、光の計算が NaN になっていた。自分で割る。厚さ 0 の面（面積 0。画素を作らない）は作らない。
                var nRaw = Vector3.Cross(bb - a, cc - a); float nLen = nRaw.magnitude;
                if (nLen < 1e-12f) return;
                var n = nRaw / nLen;
                foreach (var tri in new[] { (a, bb, cc), (a, cc, dd) })
                {
                    var t = new Tri { a = tri.Item1, b = tri.Item2, c = tri.Item3, role = role, group = g, flat = true, na = n, nb = n, nc = n };
                    if (fp != null && fp != "SOLID")
                    {
                        string rn = RegionName(b, fp);
                        t.ua = ToUV(c, rn, Proj(c, b, fp, t.a)); t.ub = ToUV(c, rn, Proj(c, b, fp, t.b)); t.uc = ToUV(c, rn, Proj(c, b, fp, t.c));
                    }
                    else t.ua = t.ub = t.uc = SolidUV(c, col);
                    (into ?? c.tris).Add(t);
                }
            }
            string fFront = proj == "FRONT" ? "FRONT" : null, fBack = proj == "BACK" ? "BACK" : null;
            string fL = proj == "SIDE" ? "SIDE_L" : null, fR = proj == "SIDE" ? "SIDE_R" : null, fTop = proj == "TOP" ? "TOP" : null;
            // 面の点の並び：外積が外を向く順
            Face(4, 5, 6, 7, fFront ?? (proj == "SOLID" ? "SOLID" : null), fFront != null ? null : (proj == "SOLID" ? solid : sideSolid)); // 前（s0）
            Face(0, 3, 2, 1, fBack ?? (proj == "SOLID" ? "SOLID" : null), fBack != null ? null : (proj == "SOLID" ? solid : sideSolid));   // 後ろ（s1）
            Face(0, 4, 7, 3, fL ?? (proj == "SOLID" ? "SOLID" : null), fL != null ? null : (proj == "SOLID" ? solid : sideSolid));          // 左（x0）
            Face(1, 2, 6, 5, fR ?? (proj == "SOLID" ? "SOLID" : null), fR != null ? null : (proj == "SOLID" ? solid : sideSolid));          // 右（x1）
            Face(3, 7, 6, 2, fTop ?? (proj == "SOLID" ? "SOLID" : null), fTop != null ? null : (proj == "SOLID" ? solid : sideSolid));      // 上
            Face(0, 1, 5, 4, null, proj == "SOLID" ? solid : sideSolid);                                                                 // 下
        }

        /// <summary>車輪：円柱（外の面＝ホイールの絵、接地面＝タイヤの色、内の面＝暗い色）。</summary>
        static void AddWheels(Ctx c)
        {
            var v = c.v; var main = v.bodies[0];
            foreach (var a in v.axles)
            {
                int g = c.nextGroup++;
                float hwAt = main.hw.At(a.s);
                foreach (var b in v.bodies) if (a.s >= b.s0 && a.s <= b.s1) hwAt = b.hw.At(a.s) + (b.flare != null ? b.flare.At(a.s) : 0f); // 2026-12-10 塊B：張り出しの分だけ車輪も外へ
                foreach (int sx in new[] { -1, 1 })
                {
                    float xo = sx * (hwAt - 1.5f), xi = xo - sx * a.width;
                    const int N = 20;
                    string wname = a.dual && c.comp.Has("WHEEL2") ? "WHEEL2" : "WHEEL";
                    var wreg = c.comp.R(wname);
                    bool tread = c.comp.Has("TREAD"); float circ = 2f * Mathf.PI * a.r;
                    for (int i = 0; i < N; i++)
                    {
                        float a0 = i * Mathf.PI * 2f / N, a1 = (i + 1) * Mathf.PI * 2f / N;
                        Vector3 Pt(float x, float ang) => P(v, x, a.r + Mathf.Sin(ang) * a.r, a.s - Mathf.Cos(ang) * a.r);
                        var cO = P(v, xo, a.r, a.s); var e0 = Pt(xo, a0); var e1 = Pt(xo, a1);
                        Vector2 WU(float ang, float rr) => ToUV(c, wname, new Vector2(wreg.w * 0.5f - Mathf.Cos(ang) * rr, wreg.h * 0.5f + Mathf.Sin(ang) * rr));
                        var nO = new Vector3(sx, 0, 0);
                        // 外の面（表＝外）
                        var t = new Tri { a = cO, b = sx < 0 ? e0 : e1, c = sx < 0 ? e1 : e0, role = Role.Wheel, group = g, flat = true, na = nO, nb = nO, nc = nO };
                        t.ua = WU(0, 0); t.ub = sx < 0 ? WU(a0, a.r) : WU(a1, a.r); t.uc = sx < 0 ? WU(a1, a.r) : WU(a0, a.r);
                        t.ua = ToUV(c, wname, new Vector2(wreg.w * 0.5f, wreg.h * 0.5f));
                        c.tris.Add(t);
                        // 接地面（2026-12-10 塊A2：溝の絵の区画 TREAD を、まわりの長さに沿って貼る）
                        var i0 = Pt(xi, a0); var i1 = Pt(xi, a1);
                        float am = (a0 + a1) * 0.5f; var nr = (Pt(xo, am) - P(v, xo, a.r, a.s)).normalized;
                        var tu = SolidUV(c, "tread");
                        Vector2 TU(bool inner, float ang) => tread ? ToUV(c, "TREAD", new Vector2(inner ? a.width : 0f, ang / (2f * Mathf.PI) * circ)) : tu;
                        var ue0 = TU(false, a0); var ue1 = TU(false, a1); var ui0 = TU(true, a0); var ui1 = TU(true, a1);
                        if (sx < 0)
                        {
                            c.tris.Add(new Tri { a = e0, b = i0, c = i1, role = Role.Wheel, group = g, flat = true, na = nr, nb = nr, nc = nr, ua = ue0, ub = ui0, uc = ui1 });
                            c.tris.Add(new Tri { a = e0, b = i1, c = e1, role = Role.Wheel, group = g, flat = true, na = nr, nb = nr, nc = nr, ua = ue0, ub = ui1, uc = ue1 });
                        }
                        else
                        {
                            c.tris.Add(new Tri { a = e0, b = e1, c = i1, role = Role.Wheel, group = g, flat = true, na = nr, nb = nr, nc = nr, ua = ue0, ub = ue1, uc = ui1 });
                            c.tris.Add(new Tri { a = e0, b = i1, c = i0, role = Role.Wheel, group = g, flat = true, na = nr, nb = nr, nc = nr, ua = ue0, ub = ui1, uc = ui0 });
                        }
                        // 内の面
                        var cI = P(v, xi, a.r, a.s); var nI = new Vector3(-sx, 0, 0); var du = SolidUV(c, "under");
                        c.tris.Add(new Tri { a = cI, b = sx < 0 ? i1 : i0, c = sx < 0 ? i0 : i1, role = Role.Wheel, group = g, flat = true, na = nI, nb = nI, nc = nI, ua = du, ub = du, uc = du });
                    }
                }
            }
        }

        /// <summary>ドアミラー（子のメッシュ）：腕（黒い樹脂）・箱（車体の色）・鏡（暗い空の色）。</summary>
        static void AddMirror(Ctx c)
        {
            var m = c.v.mirror; if (m == null) return; var b = c.v.bodies[0];
            foreach (int sx in new[] { -1, 1 })
            {
                float hwAt = b.hw.At(m.s) - b.shoulderIn - 1f;
                if (!m.hang)
                {
                    float xin = hwAt + m.arm, xout = xin + m.w;
                    AddBox(c, b, Role.Trim, "SOLID", new Vector3(sx < 0 ? -(xin + 0.5f) : hwAt - 2f, m.y, m.s + 1.5f), new Vector3(sx < 0 ? -(hwAt - 2f) : xin + 0.5f, m.y + m.armH, m.s + m.d - 1.5f), "trim", c.mirrorTris);
                    AddBox(c, b, Role.Paint, "SOLID", new Vector3(sx < 0 ? -xout : xin, m.y - 1f, m.s), new Vector3(sx < 0 ? -xin : xout, m.y + m.h - 1f, m.s + m.d), "paint", c.mirrorTris);
                    AddBox(c, b, Role.Glass, "SOLID", new Vector3(sx < 0 ? -(xout - 1f) : xin + 1f, m.y, m.s + m.d), new Vector3(sx < 0 ? -(xin + 1f) : xout - 1f, m.y + m.h - 2f, m.s + m.d + 0.5f), "mirror", c.mirrorTris);
                }
                else
                {
                    // バス・トラック：前の上の角から前へ出した腕の先に、縦に長い箱を下げる
                    float xc = hwAt + m.arm, sArm = m.s, yTop = m.y + m.h, xIn = hwAt - 4f, sBody = 4f;
                    Vector3 Lo(float ax0, float ax1, float y0, float y1, float s0, float s1) => new Vector3(sx < 0 ? -ax1 : ax0, y0, s0);
                    Vector3 Hi(float ax0, float ax1, float y0, float y1, float s0, float s1) => new Vector3(sx < 0 ? -ax0 : ax1, y1, s1);
                    // 腕1：車体の前の角から、鏡の位置まで前へ／腕2：そこから外へ
                    float sa0 = Mathf.Min(sArm + m.armH * 0.5f, sBody), sa1 = Mathf.Max(sArm + m.armH * 0.5f, sBody); // 腕2と少し重ね、面と辺が重ならないようにする
                    if (Mathf.Abs(sArm - sBody) > 2f * m.armH) AddBox(c, b, Role.Trim, "SOLID", Lo(xIn, xIn + m.armH, yTop, yTop + m.armH, sa0, sa1), Hi(xIn, xIn + m.armH, yTop, yTop + m.armH, sa0, sa1), "trim", c.mirrorTris);
                    AddBox(c, b, Role.Trim, "SOLID", Lo(xIn, xc + 1f, yTop, yTop + m.armH, sArm, sArm + m.armH), Hi(xIn, xc + 1f, yTop, yTop + m.armH, sArm, sArm + m.armH), "trim", c.mirrorTris);
                    AddBox(c, b, Role.Paint, "SOLID", new Vector3(sx < 0 ? -(xc + m.w * 0.5f) : xc - m.w * 0.5f, m.y, sArm - m.d * 0.5f), new Vector3(sx < 0 ? -(xc - m.w * 0.5f) : xc + m.w * 0.5f, m.y + m.h, sArm + m.d * 0.5f), "paint", c.mirrorTris);
                    AddBox(c, b, Role.Glass, "SOLID", new Vector3(sx < 0 ? -(xc + m.w * 0.5f - 1f) : xc - m.w * 0.5f + 1f, m.y + 1f, sArm + m.d * 0.5f), new Vector3(sx < 0 ? -(xc - m.w * 0.5f + 1f) : xc + m.w * 0.5f - 1f, m.y + m.h - 1f, sArm + m.d * 0.5f + 0.5f), "mirror", c.mirrorTris);
                }
            }
        }

        // ================= 法線（なめらか、折れ目は角） =================
        static void Normals(List<Tri> tris, float crease)
        {
            float cosC = Mathf.Cos(crease * Mathf.Deg2Rad);
            var map = new Dictionary<(int, Vector3Int), List<(Tri t, int k, Vector3 fn)>>();
            Vector3Int K(Vector3 p) => new Vector3Int(Mathf.RoundToInt(p.x * 100000f), Mathf.RoundToInt(p.y * 100000f), Mathf.RoundToInt(p.z * 100000f));
            foreach (var t in tris)
            {
                if (t.flat) continue;
                var fn = Vector3.Cross(t.b - t.a, t.c - t.a); float area = fn.magnitude; if (area < 1e-14f) continue;
                var fnu = fn / area;
                foreach (var (p, k) in new[] { (t.a, 0), (t.b, 1), (t.c, 2) })
                {
                    var key = (t.group, K(p));
                    if (!map.TryGetValue(key, out var l)) map[key] = l = new();
                    l.Add((t, k, fnu * area));
                }
            }
            // 2026-12-11 軽くする 塊0：小さい三角形（外積の長さ 1e-5 以下）は、Vector3.normalized が 0 を返すため、向きが 0 になっていた
            // （光の計算が NaN → ブルームで白く広がる）。小さい三角形は、まわりの面（同じ向きに近い、大きい三角形）の向きの和で埋め、
            // 和がなければ自分の面の向きにする。大きい三角形の向きの計算は、前と同じ（小さい三角形は、前も和に入っていなかった）。
            foreach (var l in map.Values)
                foreach (var (t, k, fn) in l)
                {
                    float len = fn.magnitude; var me = fn / len; bool tiny = len <= 1e-5f; var sum = Vector3.zero;
                    foreach (var o in l) { float ol = o.fn.magnitude; if (ol > 1e-5f && Vector3.Dot(o.fn / ol, me) >= cosC) sum += o.fn; }
                    Vector3 n;
                    if (!tiny) n = sum.sqrMagnitude > 1e-20f ? sum.normalized : me;
                    else { float sl = sum.magnitude; n = sl > 1e-12f ? sum / sl : me; }
                    if (k == 0) t.na = n; else if (k == 1) t.nb = n; else t.nc = n;
                }
        }

        static Mesh ToMesh(List<Tri> tris, string path, out Role[] usedRoles)
        {
            var verts = new List<Vector3>(); var nrms = new List<Vector3>(); var uvs = new List<Vector2>();
            var sub = new List<int>[7]; for (int i = 0; i < 7; i++) sub[i] = new List<int>();
            foreach (var t in tris)
            {
                int i0 = verts.Count;
                verts.Add(t.a); verts.Add(t.b); verts.Add(t.c);
                nrms.Add(t.na); nrms.Add(t.nb); nrms.Add(t.nc);
                uvs.Add(t.ua); uvs.Add(t.ub); uvs.Add(t.uc);
                // PixelMeshBuilder と同じ：外積の側が表（Unity は表から見て時計回り）
                sub[(int)t.role].Add(i0); sub[(int)t.role].Add(i0 + 1); sub[(int)t.role].Add(i0 + 2);
            }
            var used = Enumerable.Range(0, 7).Where(i => sub[i].Count > 0).ToArray();
            usedRoles = used.Select(i => (Role)i).ToArray();
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path); bool isNew = mesh == null; if (isNew) mesh = new Mesh();
            mesh.Clear(); mesh.name = Path.GetFileNameWithoutExtension(path);
            mesh.indexFormat = verts.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetVertices(verts); mesh.SetNormals(nrms); mesh.SetUVs(0, uvs);
            mesh.subMeshCount = used.Length;
            for (int k = 0; k < used.Length; k++) mesh.SetTriangles(sub[used[k]], k);
            mesh.RecalculateBounds(); mesh.RecalculateTangents();
            if (isNew) AssetDatabase.CreateAsset(mesh, path); else EditorUtility.SetDirty(mesh);
            return mesh;
        }

        // ================= 絵の区画の割り付け =================
        static void Layout(Ctx c)
        {
            var v = c.v; var comp = c.comp; int H = Mathf.CeilToInt(v.H) + 4, W = Mathf.CeilToInt(v.W) + 2;
            var regs = new List<Region>();
            foreach (var b in v.bodies)
            {
                int Lb = Mathf.CeilToInt(b.s1 - b.s0) + 1;
                regs.Add(new Region { name = b.region + "SIDE_L", w = Lb, h = H });
                regs.Add(new Region { name = b.region + "SIDE_R", w = Lb, h = H });
                regs.Add(new Region { name = b.region + "TOP", w = Lb, h = W });
                regs.Add(new Region { name = b.region + "FRONT", w = W, h = H });
                regs.Add(new Region { name = b.region + "BACK", w = W, h = H });
                if (b.wshield.HasValue) regs.Add(new Region { name = "WS", w = W, h = Mathf.CeilToInt(Len(c, b, b.wshield.Value.a, b.wshield.Value.b)) + 2 });
                if (b.rwin.HasValue) regs.Add(new Region { name = "RW", w = W, h = Mathf.CeilToInt(Len(c, b, b.rwin.Value.a, b.rwin.Value.b)) + 2 });
            }
            int wr = Mathf.CeilToInt(v.axles.Max(a => a.r)) * 2 + 2;
            regs.Add(new Region { name = "WHEEL", w = wr, h = wr });
            if (v.wheelSprite2 != null && v.axles.Any(a => a.dual)) regs.Add(new Region { name = "WHEEL2", w = wr, h = wr });
            if (v.treadSprite != null) regs.Add(new Region { name = "TREAD", w = Mathf.CeilToInt(v.axles.Max(a => a.width)) + 1, h = Mathf.CeilToInt(2f * Mathf.PI * v.axles.Max(a => a.r)) + 1 });
            regs.Add(new Region { name = "SOLID", w = SolidNames.Length * 4, h = 4 });
            // 棚に並べる（高い順）
            int AW = 512; while (regs.Max(r => r.w + 2 * Region.Pad) > AW) AW *= 2;
            int x = 0, y = 0, shelf = 0;
            foreach (var r in regs.OrderByDescending(r => r.h))
            {
                int rw = r.w + 2 * Region.Pad, rh = r.h + 2 * Region.Pad;
                if (x + rw > AW) { x = 0; y += shelf; shelf = 0; }
                r.x = x; r.y = y; x += rw; shelf = Mathf.Max(shelf, rh);
                comp.regions[r.name] = r;
            }
            int AH = y + shelf; AH = (AH + 3) / 4 * 4;
            comp.AW = AW; comp.AH = AH; comp.px = new Color32[AW * AH];
            for (int i = 0; i < comp.px.Length; i++) comp.px[i] = new Color32(0, 0, 0, 255);
        }

        static float Len(Ctx c, Body b, float sa, float sb)
        {
            var p0 = new Vector2(sa, CenterY(b, sa, c.v)); var p1 = new Vector2(sb, CenterY(b, sb, c.v));
            return (p1 - p0).magnitude + b.roofCorner + 2f;
        }

        // ================= 1台を作る =================
        public static string Build(Def v)
        {
            s_missing.Clear();
            var c = new Ctx { v = v, comp = new Composer { def = v, paint = v.paint } };
            var comp = c.comp;
            comp.paintTile = Part("mat_paint", 80, 80, new Color32(230, 230, 226, 255));
            comp.glassTile = Part("mat_glass", 80, 48, new Color32(0x3A, 0x4A, 0x5E, 255));
            comp.dirt = Part("mat_dirt", 96, 20, new Color32(0, 0, 0, 0));
            comp.resin = Part("mat_resin", 48, 48, new Color32(0x24, 0x26, 0x2A, 255));
            comp.alu = Part("tb_alu", 48, 48, new Color32(0xB8, 0xBC, 0xC0, 255));
            Layout(c);
            // 形（ガラスと柱の印もここで付く）
            foreach (var b in v.bodies) BuildBody(c, b, false);
            AddWheels(c);
            foreach (var p in v.parts) AddBox(c, v.bodies.FirstOrDefault(b => p.min.z >= b.s0 - 4 && p.max.z <= b.s1 + 4) ?? v.bodies[0], p.role, p.proj, p.min, p.max, p.solid ?? "trim", null, p.proj != "SOLID" && p.solid != null ? p.solid : "trim"); // 2026-12-10 塊A2：絵を貼る箱の、ほかの面は solid の色（無ければ黒い樹脂）
            AddMirror(c);
            Normals(c.tris, 38f);
            // 絵
            DrawBase(c);
            // ガラスを先に塗り、その上に、ワイパー・扉の枠などを描く（2026-12-10 塊A2：ガラスの奥の車内と、縁の黒い帯、映り込み）
            foreach (var r in comp.regions.Values) if (r.name != "SOLID" && !r.name.StartsWith("WHEEL") && r.name != "TREAD") VehicleFormDetail.GlassAndTrim(comp, r);
            v.draw?.Invoke(comp);
            v.detail?.Invoke(comp);
            DrawSolid(c); DrawWheel(c);
            // 保存
            if (!AssetDatabase.IsValidFolder(FormFolder)) AssetDatabase.CreateFolder(PixelAssetUtil.TextureFolder + "/Vehicles", "Form");
            string texPath = $"{FormFolder}/{v.name}_form.png";
            var tex = new Texture2D(comp.AW, comp.AH, TextureFormat.RGBA32, false); tex.SetPixels32(comp.px); File.WriteAllBytes(texPath, tex.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(texPath, ImportAssetOptions.ForceUpdate);
            var atlas = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            var ti = (TextureImporter)AssetImporter.GetAtPath(texPath);
            if (ti.wrapMode != TextureWrapMode.Clamp) { ti.wrapMode = TextureWrapMode.Clamp; ti.SaveAndReimport(); }
            PixelDensitySettings.Set(atlas, Dpu);
            string rel = texPath.Substring(PixelAssetUtil.TextureFolder.Length + 1);
            var mats = new Material[7];
            for (int i = 0; i < 7; i++) mats[i] = CornerBuilder.Lit($"M_{v.name}_Form_{RoleName[i]}", rel, Color.white, RoleSmooth[i]);
            if (!AssetDatabase.IsValidFolder(MeshFolder)) AssetDatabase.CreateFolder(PixelAssetUtil.ModelFolder, "Vehicles");
            var mesh = ToMesh(c.tris, $"{MeshFolder}/{v.name}_Form_Mesh.asset", out var used);
            Mesh mmesh = null; Role[] mused = null;
            if (c.mirrorTris.Count > 0) mmesh = ToMesh(c.mirrorTris, $"{MeshFolder}/{v.name}_Form_Mirror_Mesh.asset", out mused);
            var rootMats = used.Select(r => mats[(int)r]).ToArray();
            var mm = mmesh; var mmats = mused?.Select(r => mats[(int)r]).ToArray();
            PixelAssetUtil.SavePrefab($"{PixelAssetUtil.PrefabFolder}/{v.name}.prefab", mesh, rootMats, root =>
            {
                var child = root.transform.Find(MirrorChild);
                if (mm == null) { if (child != null) UnityEngine.Object.DestroyImmediate(child.gameObject); return; }
                if (child == null) { child = new GameObject(MirrorChild).transform; child.SetParent(root.transform, false); }
                child.localPosition = Vector3.zero; child.localRotation = Quaternion.identity; child.localScale = Vector3.one;
                var mf = child.GetComponent<MeshFilter>(); if (mf == null) mf = child.gameObject.AddComponent<MeshFilter>();
                var mr = child.GetComponent<MeshRenderer>(); if (mr == null) mr = child.gameObject.AddComponent<MeshRenderer>();
                mf.sharedMesh = mm; mr.sharedMaterials = mmats;
                if (child.GetComponent<PixelCity.VehicleMirror>() == null) child.gameObject.AddComponent<PixelCity.VehicleMirror>();
            });
            // 点検
            var chk = VehicleShell2.CheckMesh(BodyOnly(c, mesh));
            var log = new List<string> { $"{v.name}（{v.label}）：長さ {v.L / 64f:F2}m・幅 {v.W / 64f:F2}m・高さ {v.H / 64f:F2}m、三角形 {mesh.triangles.Length / 3}、絵 {comp.AW}×{comp.AH}、面の役割 {string.Join("・", used.Select(r => RoleName[(int)r]))}" };
            log.AddRange(c.log);
            log.Add("  点検（全体）：" + VehicleShell2.CheckMesh(mesh).Text);
            if (mmesh != null) log.Add("  点検（ドアミラー）：" + VehicleShell2.CheckMesh(mmesh).Text);
            log.Add("  窓の四隅（同じ平面からの離れ、ドット）：" + string.Join("、", c.windows.Select(w => $"{w.what} {Planarity(w.corners) / D:F3}")));
            log.Add("  左右の対称（頂点を左右に映して、相手がない頂点の数）：" + Symmetry(mesh));
            if (s_missing.Count > 0) log.Add("  仮の色の板（部品の絵がない）：" + string.Join("・", s_missing));
            return string.Join("\n", log);
        }

        static Mesh BodyOnly(Ctx c, Mesh m) => m;

        /// <summary>4点が同じ平面にあるか（4点目の、ほかの3点の平面からの距離）。</summary>
        public static float Planarity(Vector3[] q)
        {
            var n = Vector3.Cross(q[1] - q[0], q[2] - q[0]).normalized;
            return Mathf.Abs(Vector3.Dot(q[3] - q[0], n));
        }

        /// <summary>頂点を x で映し、相手の頂点（0.01ドット以内）がない数。</summary>
        public static int Symmetry(Mesh m)
        {
            var set = new HashSet<Vector3Int>(); Vector3Int K(Vector3 p) => new Vector3Int(Mathf.RoundToInt(p.x * Dpu * 50f), Mathf.RoundToInt(p.y * Dpu * 50f), Mathf.RoundToInt(p.z * Dpu * 50f));
            foreach (var p in m.vertices) set.Add(K(p));
            int miss = 0; foreach (var p in m.vertices) { var q = K(new Vector3(-p.x, p.y, p.z)); bool ok = false; for (int dx = -1; dx <= 1 && !ok; dx++) for (int dy = -1; dy <= 1 && !ok; dy++) for (int dz = -1; dz <= 1 && !ok; dz++) ok = set.Contains(q + new Vector3Int(dx, dy, dz)); if (!ok) miss++; }
            return miss;
        }

        // ================= 絵：共通 =================
        static void DrawBase(Ctx c)
        {
            var comp = c.comp; var v = c.v;
            foreach (var b in v.bodies)
                foreach (var pj in new[] { "SIDE_L", "SIDE_R", "TOP", "FRONT", "BACK" })
                {
                    var r = comp.R(b.region + pj);
                    if (b.region == "BOX_") { comp.FillTile(r, comp.alu); if (b.tileSoft > 0) { var am = comp.alu.Mean(); for (int yy = -Region.Pad; yy < r.h + Region.Pad; yy++) for (int xx = -Region.Pad; xx < r.w + Region.Pad; xx++) comp.Set(r, xx, yy, Composer.Lerp(comp.Get(r, xx, yy), am, b.tileSoft)); } } else { comp.FillPaint(r, v.paint); VehicleFormDetail.Shade(comp, b, pj); }
                }
            foreach (var n in new[] { "WS", "RW" }) if (comp.Has(n)) comp.FillPaint(comp.R(n), v.paint);
            // 下の汚れ（横・前・後ろ）。区画の y は高さそのもの
            foreach (var b in v.bodies)
            {
                if (b.region == "BOX_") continue;
                foreach (var pj in new[] { "SIDE_L", "SIDE_R" })
                {
                    var r = comp.R(b.region + pj);
                    comp.Dirt(r, x => Mathf.FloorToInt(ArchY(v, b.s0 + x + 0.5f, b.yb.At(b.s0 + x + 0.5f))), 0.6f);
                }
                foreach (var pj in new[] { "FRONT", "BACK" })
                {
                    var r = comp.R(b.region + pj); float sEnd = pj == "FRONT" ? b.s0 : b.s1;
                    int yb = Mathf.FloorToInt(b.yb.At(sEnd)); comp.Dirt(r, x => yb, 0.45f);
                }
            }
        }

        static void DrawSolid(Ctx c)
        {
            var comp = c.comp; var r = comp.R("SOLID");
            var cols = new Dictionary<string, Color32>
            {
                { "trim", new Color32(0x22, 0x24, 0x28, 255) }, { "under", new Color32(0x16, 0x17, 0x19, 255) }, { "tread", new Color32(0x26, 0x27, 0x2A, 255) },
                { "paint", c.v.paint }, { "mirror", new Color32(0x3A, 0x4C, 0x64, 255) }, { "chrome", new Color32(0xB8, 0xBE, 0xC4, 255) }, { "rim", new Color32(0x9A, 0xA0, 0xA6, 255) }, { "lamp", new Color32(0xD8, 0xE0, 0xE4, 255) },
            };
            for (int i = 0; i < SolidNames.Length; i++) comp.Rect(r, i * 4 - (i == 0 ? Region.Pad : 0), -Region.Pad, i * 4 + 4 + (i == SolidNames.Length - 1 ? Region.Pad : 0), 4 + Region.Pad, cols[SolidNames[i]]);
        }

        /// <summary>ホイール：これまでの横の図から、車輪の円を切り出す（Codex の原案から作った絵。前回までと同じ）。</summary>
        static void DrawWheel(Ctx c)
        {
            var comp = c.comp; var r = comp.R("WHEEL");
            comp.Rect(r, -Region.Pad, -Region.Pad, r.w + Region.Pad, r.h + Region.Pad, new Color32(0x22, 0x23, 0x26, 255));
            // 2026-12-10 塊A2：車輪の絵（Codex の原案。ホイールの形、タイヤの溝、ハブ）
            if (c.v.wheelSprite != null)
            {
                VehicleFormDetail.Wheel(comp, r, Part(c.v.wheelSprite, r.w, r.h, new Color32(0x22, 0x23, 0x26, 255)), c.v.wheelScale);
                if (comp.Has("WHEEL2")) { var r2 = comp.R("WHEEL2"); comp.Rect(r2, -Region.Pad, -Region.Pad, r2.w + Region.Pad, r2.h + Region.Pad, new Color32(0x22, 0x23, 0x26, 255)); VehicleFormDetail.Wheel(comp, r2, Part(c.v.wheelSprite2, r2.w, r2.h, new Color32(0x22, 0x23, 0x26, 255)), c.v.wheelScale); }
                if (comp.Has("TREAD")) { var rt = comp.R("TREAD"); var tr = Part(c.v.treadSprite, 12, 32, new Color32(0x26, 0x27, 0x2A, 255)); for (int y = -Region.Pad; y < rt.h + Region.Pad; y++) for (int x = -Region.Pad; x < rt.w + Region.Pad; x++) comp.Set(rt, x, y, tr.Wrap(Mathf.FloorToInt((x + 0.5f) * tr.w / (float)rt.w), y)); }
                return;
            }
            if (c.v.oldSide == null || !File.Exists(c.v.oldSide)) return;
            var side = Img.Load(c.v.oldSide);
            // 下の端が地面に届く列のまとまりの、いちばん前 → その中心と半径
            int h = side.h; var bot = new int[side.w];
            for (int x = 0; x < side.w; x++) { bot[x] = -1; for (int y = 0; y < h; y++) if (side.At(x, y).a > 128) bot[x] = y; }
            int x0 = -1, x1 = -1; for (int x = 0; x < side.w; x++) { if (bot[x] >= h - 2) { if (x0 < 0) x0 = x; x1 = x; } else if (x0 >= 0 && x1 - x0 >= 4) break; else { x0 = -1; } }
            if (x0 < 0) return;
            float cx = (x0 + x1) * 0.5f; float rr = c.v.axles[0].r; float cy = h - 1 - rr;
            float R = r.w * 0.5f - 1f;
            for (int y = -Region.Pad; y < r.h + Region.Pad; y++)
                for (int x = -Region.Pad; x < r.w + Region.Pad; x++)
                {
                    float dx = x + 0.5f - r.w * 0.5f, dy = y + 0.5f - r.h * 0.5f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy); if (d > R + 1f) continue;
                    // 絵の中の位置（絵の車輪の半径 rr ＝ 形の半径）
                    float k = rr / R; int sx = Mathf.FloorToInt(cx + dx * k), sy = Mathf.FloorToInt(cy - dy * k);
                    var col = side.At(sx, sy); if (col.a < 128) col = new Color32(0x22, 0x23, 0x26, 255);
                    comp.Set(r, x, y, col);
                }
        }
    }
}
