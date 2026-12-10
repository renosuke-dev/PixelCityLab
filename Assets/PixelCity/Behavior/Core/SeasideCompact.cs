using System;
using System.Collections.Generic;
using System.Linq;

namespace PixelCity.Behavior
{
    /// <summary>
    /// 2026-12-11（指示：海辺の町 段1b 塊A）：地図をつめる（区間ごとの縮め方）。もとの座標のデータ（JSON）と段1の設計の数字は書き換えず、
    /// この縮め方を、読むときに当てる（On のとき）。On でないときは、何もしない（段1のまま）。
    /// - 東西 x・南北 z を、それぞれ区間ごとに縮める（相談役の案の表のまま）。南の端を 70m 切り上げる（つめた地図は 620m × 510m）。
    /// - 車道の橋より南の川は、もとの線を使わず、ゆるい弓なりで南西へ曲げ、灯台の東で海に出す（EditRiver）。
    /// - 川が西へ動くので、海へ下りる道・海辺の駐車場・灯台・河口への道・灯台への道を、決め直す（★）。
    /// 位置だけを動かす。道・歩道・橋の幅、建物・設備・車・人物の大きさは、縮めない。純粋な C#。
    /// </summary>
    public static class SeasideCompact
    {
        public static bool On;
        public const double CutM = 70, Wm = 620, Hm = 510;
        // ★相談役の表（もとの m → つめた m）。南北は、このあと CutM を引く
        static readonly double[] XA = { 0, 25, 225, 255, 410, 470, 540, 565, 695, 800 }, XB = { 0, 10, 200, 215, 340, 385, 445, 460, 565, 620 };
        static readonly double[] YA = { 0, 260, 400, 560, 650, 900 }, YB = { 0, 170, 280, 410, 470, 580 };

        static double Pw(double v, double[] a, double[] b)
        {
            int n = a.Length;
            if (v <= a[0]) return b[0] + (v - a[0]) * (b[1] - b[0]) / (a[1] - a[0]);
            for (int i = 1; i < n; i++) if (v <= a[i]) return b[i - 1] + (v - a[i - 1]) * (b[i] - b[i - 1]) / (a[i] - a[i - 1]);
            return b[n - 1] + (v - a[n - 1]) * (b[n - 1] - b[n - 2]) / (a[n - 1] - a[n - 2]);
        }
        /// <summary>もとの x（m）→ つめた x（m）。</summary>
        public static double Xm(double xm) => On ? Pw(xm, XA, XB) : xm;
        /// <summary>もとの z（m）→ つめた z（m。南の端を切り上げた後）。</summary>
        public static double Ym(double zm) => On ? Pw(zm, YA, YB) - CutM : zm;
        public static double XmInv(double x) => On ? Pw(x, XB, XA) : x;
        public static double YmInv(double z) => On ? Pw(z + CutM, YB, YA) : z;
        /// <summary>もとの m の点 → つめた m の点。</summary>
        public static Vec2 Mm(Vec2 pm) => new Vec2(Xm(pm.X), Ym(pm.Z));
        /// <summary>もとのマスの点 → つめたマスの点。</summary>
        public static Vec2 Mu(Vec2 pu) => new Vec2(Xm(pu.X * 4) / 4, Ym(pu.Z * 4) / 4);
        /// <summary>もとの z（m）を、つめたマスで（海抜の区切りなどに使う）。</summary>
        public static double Zu(double zm) => Ym(zm) / 4;
        public static double Xu(double xm) => Xm(xm) / 4;
        /// <summary>つめたマスの点の、もとの m での位置（海抜の上がり方を、もとの距離で決めるため）。</summary>
        public static double ZmOrig(double zu) => YmInv(zu * 4);
        public static double XmOrig(double xu) => XmInv(xu * 4);

        // ================= 川を西へ曲げる、河口・灯台・海辺の駐車場（★。数字はマス） =================
        /// <summary>河口の位置の目安（海岸の線の上の x。マス）、灯台（海岸の線の上の x と、陸へ入る距離）、海辺の駐車場（海岸の線の上の x と、陸へ入る距離）。</summary>
        public const double MouthX = 54.0, LightX = 47.0, LightIn = 2.6, ParkX = 39.0, ParkIn = 11.5;
        /// <summary>車道の橋の南、川の元の線を残す長さ（橋の中心から南へ。マス）。ここから弓なりに曲げる。</summary>
        public const double KeepSouth = 5.0;

        public static Vec2 Mouth, Lighthouse, ParkC; public static readonly List<Vec2> SeaRoadU = new List<Vec2>();

        static (Vec2 p, Vec2 inland) CoastNearX(List<Vec2> coast, double x)
        {
            int bi = 0; double bd = 1e18;
            for (int i = 0; i < coast.Count; i++) { double d = Math.Abs(coast[i].X - x); if (d < bd) { bd = d; bi = i; } }
            var a = coast[Math.Max(0, bi - 2)]; var b = coast[Math.Min(coast.Count - 1, bi + 2)]; var d1 = b - a; d1 = d1 * (1 / d1.Length);
            return (coast[bi], new Vec2(-d1.Z, d1.X)); // JSON の海岸は 西 → 南東。左（北東）が陸
        }
        static Vec2 Bez(Vec2 p0, Vec2 p1, Vec2 p2, Vec2 p3, double t) { double u = 1 - t; return p0 * (u * u * u) + p1 * (3 * u * u * t) + p2 * (3 * u * t * t) + p3 * (t * t * t); }

        /// <summary>読んだ後（点はつめた後）に、川の南の部分・人の道・敷地を直す。</summary>
        public static void Edit(SeasideLayout L)
        {
            if (!On) return;
            var coast = L.Coast;
            // ---- 河口・灯台・海辺の駐車場 ----
            var (m, mIn) = CoastNearX(coast, MouthX); Mouth = m;
            var (lq, lIn) = CoastNearX(coast, LightX); Lighthouse = lq + lIn * LightIn;
            var (pq, pIn) = CoastNearX(coast, ParkX); ParkC = pq + pIn * ParkIn;
            // ---- 川：車道の橋の中心から南へ KeepSouth まで、もとの線（つめた後）を残し、そこから河口へ弓なり ----
            var br = L.Bridges.First(b => !b.foot); var bc = (br.a + br.b) * 0.5;
            var ax = L.RiverAxis; var wb = L.WestBank; var eb = L.EastBank; // 河口 → 源の順
            int keep = 0; while (keep < ax.Count && ax[keep].Z < bc.Z - KeepSouth) keep++;
            var p0 = ax[keep]; var d0 = ax[Math.Max(0, keep - 3)] - ax[Math.Min(ax.Count - 1, keep + 3)]; d0 = d0 * (1 / d0.Length); // 下流の向き
            double half0 = Vec2.Distance(wb[keep], eb[keep]) * 0.5;
            var dm = mIn * -1.0; // 海へ向かう向き
            double chord = Vec2.Distance(p0, m);
            var p1 = p0 + d0 * (chord * 0.42); var p2 = m - dm * (chord * 0.38);
            var nAx = new List<Vec2>(); var nW = new List<Vec2>(); var nE = new List<Vec2>();
            int N = Math.Max(8, (int)Math.Ceiling(chord / 0.5));
            var curve = new List<Vec2>(); for (int i = 0; i <= N; i++) curve.Add(Bez(p0, p1, p2, m, (double)i / N));
            for (int k = 1; k <= 16; k++) curve.Add(m + dm * (0.5 * k)); // 海の中へ 8 マス
            // 幅：残した所の幅 → 河口で 22m（★街のそばで 12m 以上、河口で 20m 以上）
            for (int i = curve.Count - 1; i >= 1; i--)
            {
                var p = curve[i]; var d = curve[Math.Min(curve.Count - 1, i + 1)] - curve[Math.Max(0, i - 1)]; d = d * (1 / d.Length); var nrm = new Vec2(-d.Z, d.X);
                double t = Math.Min(1.0, (double)i / N); double half = half0 + (11.0 / 4 - half0) * t * t + (i > N ? 0.25 : 0);
                nAx.Add(p); nW.Add(p - nrm * half); nE.Add(p + nrm * half);
            }
            // 河口 → 源の順に並べ直す（新しい部分は河口から）
            var rA = new List<Vec2>(nAx); var rW = new List<Vec2>(nW); var rE = new List<Vec2>(nE);
            rA.AddRange(ax.Skip(keep)); rW.AddRange(wb.Skip(keep)); rE.AddRange(eb.Skip(keep));
            ax.Clear(); ax.AddRange(rA); wb.Clear(); wb.AddRange(rW); eb.Clear(); eb.AddRange(rE);

            // ---- 海へ下りる道（R5）：信号の十字路 J2 から、南西へ、海辺の駐車場の北の縁まで（ゆるい弓なり） ----
            var j2 = Mu(SeasideLayout.NodesD1[2].p); // NodesD1 はマス
            var top = new Vec2(ParkC.X, ParkC.Z + SeasideLayout.SeaParkingD1.sz / 8);
            var q1 = j2 + new Vec2(0, -1) * (Vec2.Distance(j2, top) * 0.35); var q2 = top + new Vec2(0, 1) * (Vec2.Distance(j2, top) * 0.35);
            SeaRoadU.Clear(); int nr = Math.Max(6, (int)Math.Ceiling(Vec2.Distance(j2, top) / 1.0));
            for (int i = 0; i <= nr; i++) SeaRoadU.Add(Bez(j2, q1, q2, top, (double)i / nr));

            // ---- 人の道 ----
            var rv = new SeasideCompactRiverOffset(ax);
            // P07 河口への道：車道の橋の西の端から、川の西の岸に沿って（中心から 26m）、海岸の手前まで
            var p07 = L.Path("P07"); p07.pts.Clear(); p07.pts.Add(br.a);
            foreach (var q in rv.Offset(-26.0 / 4, bc.Z - 3.0, Mouth.Z + 9.0)) p07.pts.Add(q);
            // P05 灯台への道：海辺の駐車場の東の縁から、灯台まで
            var p05 = L.Path("P05"); p05.pts.Clear();
            var pe = new Vec2(ParkC.X + SeasideLayout.SeaParkingD1.sx / 8 + 0.6, ParkC.Z); p05.pts.Add(pe); p05.pts.Add((pe + Lighthouse) * 0.5 + new Vec2(0.5, 0.5)); p05.pts.Add(Lighthouse);
            // P19 農道・西：つめると畑の真ん中を斜めに横切るので、外す（★）
            L.Paths.RemoveAll(p => p.id == "P19");

            // ---- 敷地 ----
            L.SiteOf("S20").pos = Lighthouse;
            var s07 = L.SiteOf("S07"); s07.sx *= 0.75; s07.sz *= 0.75;          // ★噴水広場は、まわりの店の間口に合わせて小さく
            var s18 = L.SiteOf("S18"); s18.sx *= 0.8; s18.sz *= 0.8;            // ★共同畑は、東岸の輪が 8割になるので、8割に
            s18c = s18.pos; s18x = s18.sx; s18z = s18.sz;
            var s03 = L.SiteOf("S03"); s03.sx = 186.0 / 4; s03.sz = 114.0 / 4;    // ★競技場：走路（168m × 84m）とまわりの余白（東西 9m・南北 15m）
            var s04 = L.SiteOf("S04"); s04.pos = s03.pos;
            // ★学校：校舎・平屋の棟・体育館（つめた後の位置）が入る大きさにし、競技場のすぐ北に
            var sch = SeasideLayout.SchoolD1.Select(s => Mu(s.cM * 0.25)).ToList();
            double sx0 = sch.Min(p => p.X) - 26.0 / 4, sx1 = sch.Max(p => p.X) + 24.0 / 4, sz0 = s03.pos.Z + s03.sz * 0.5 + 1.0, sz1 = sch.Max(p => p.Z) + 22.0 / 4;
            var s01 = L.SiteOf("S01"); s01.pos = new Vec2((sx0 + sx1) * 0.5, (sz0 + sz1) * 0.5); s01.sx = sx1 - sx0; s01.sz = sz1 - sz0;
        }

        static Vec2 s18c; static double s18x, s18z;
        /// <summary>つめた地図の畑（共同畑は、S18 の敷地の中に、まわり 2m をあけて）。</summary>
        public static (string name, string kind, double x0, double z0, double x1, double z1)[] CompactFields()
        {
            var a = Fields.ToArray();
            a[0] = ("共同畑（S18）", "soil", (s18c.X - s18x * 0.5) * 4 + 2, (s18c.Z - s18z * 0.5) * 4 + 2, (s18c.X + s18x * 0.5) * 4 - 2, (s18c.Z + s18z * 0.5) * 4 - 2);
            return a;
        }

        /// <summary>★つめた地図の畑（m。左下と右上）：海岸通りのすぐ南に、畑 3枚と、果樹の列 2つ（農道の南北 P18・中央 P21 と、東西 P20 の間）。</summary>
        public static readonly (string name, string kind, double x0, double z0, double x1, double z1)[] Fields =
        {
            ("共同畑（S18）", "soil", 0, 0, 0, 0),   // S18 の敷地の中（読んだ後に決める）
            ("畑（西）", "soil", 400, 30, 434, 70),
            ("畑（中）", "soil", 450, 30, 517, 70),
            ("畑（東）", "soil", 533, 30, 600, 70),
            ("果樹の列（中）", "orchard", 450, 78, 517, 88),
            ("果樹の列（東）", "orchard", 533, 78, 600, 88),
        };
    }

    /// <summary>川の中心の線から横へずらした線（人の道を、川に合わせて動かすため）。</summary>
    public sealed class SeasideCompactRiverOffset
    {
        readonly List<Vec2> ax; // 河口 → 源
        public SeasideCompactRiverOffset(List<Vec2> axis) { ax = axis; }
        /// <summary>z が zFrom から zTo（南へ）の間の点を、中心の線から side（マス。下流へ向いて右が負＝西）だけ横へ。1 マスおき。</summary>
        public IEnumerable<Vec2> Offset(double side, double zFrom, double zTo)
        {
            var res = new List<Vec2>(); Vec2? last = null;
            for (int i = ax.Count - 1; i >= 1; i--)
            {
                var p = ax[i]; if (p.Z > zFrom || p.Z < zTo) continue;
                var d = ax[i - 1] - ax[Math.Min(ax.Count - 1, i + 1)]; if (d.Length < 1e-9) continue; d = d * (1 / d.Length); // 下流の向き
                var nrm = new Vec2(-d.Z, d.X); // 下流へ向いて左（東）
                var q = p + nrm * side; // side が負＝下流へ向いて右（西）
                if (last == null || Vec2.Distance(last.Value, q) >= 1.0) { res.Add(q); last = q; }
            }
            return res;
        }
    }
}
