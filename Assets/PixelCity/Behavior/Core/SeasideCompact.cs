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

        /// <summary>2026-12-22：灯台の中心（マス）＝岬の印 S20 から陸へ寄せた所（1.46, 7.02）から、さらに東へ 1.0マス（4m。★道 P05 と土台の間が 1.8m）。土台の半径 0.85マス。</summary>
        public const double LightShiftX = 1.46 + 1.0, LightShiftZ = 7.02, LightBaseR = 0.85; public static Vec2 LighthouseC;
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
            var pe = new Vec2(ParkC.X + SeasideLayout.SeaParkingD1.sx / 8 + 0.6, ParkC.Z); p05.pts.Add(pe); var pm = (pe + Lighthouse) * 0.5 + new Vec2(0.5, 0.5); p05.pts.Add(pm);
            // 2026-12-22（段2の感想の残り ⑥）：灯台を東へずらし、道が灯台を突き抜けないように。P05 は、駐車場から灯台の前を通って、海辺の遊歩道まで（前は、堤防を越えて砂浜の上の印 S20 まで）。
            // 灯台へは、P05 の東の縁から、土台の縁（扉の前）で終わる枝の道 P22（幅 2m）
            p05.pts.Add(pm + (Lighthouse - pm) * 0.39); LighthouseC = Lighthouse + new Vec2(LightShiftX, LightShiftZ);
            double lt = (LighthouseC.Z - pe.Z) / (pm.Z - pe.Z), px = pe.X + (pm.X - pe.X) * lt;
            var p22 = new SeasideLayout.Line { id = "P22", name = "灯台の入口への枝", type = p05.type, width = 2.0 / 4 }; p22.pts.Add(new Vec2(px + p05.width * 0.5 - 0.01, LighthouseC.Z)); p22.pts.Add(new Vec2(LighthouseC.X - LightBaseR, LighthouseC.Z)); L.Paths.Add(p22);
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
            StadiumFencePaths(L, s03);
        }

        /// <summary>
        /// 2026-12-19（陸上競技場その3。12-11 の感想「道路にかかっている所」の、競技場の分）：競技場の柵と重なる人の道を、引き直す（柵と門は動かさない）。
        /// 柵の線・門の位置は Dan2Stadium.BuildRest と同じ式（敷地 S03 の縁から 0.3マス内。南口は中心から東へ 4マス、学校との共用の入口は北へ 6マス）。
        /// - P17 競技場南口：もとは南口の門の 2.65マス東で、南の柵を突き抜けていた → 門の中の、通れる所（SouthGatePassage）のまん中の x を、北へまっすぐ（道の始まり〔西岸の生活道路の中心〕から、
        ///   柵の線の 0.42マス手前〔南の台の縁の印の手前〕まで）。その先（印の上・門・柵の中）は、競技場の道（Dan2WaitArea）が続ける。
        ///   2026-12-19（その3b）：柵の板が門に入らなくなったので、通れる所＝門の柱の内の間（門のまん中）。幅は 3m（0.75マス。町の人の道と同じ。前は 2m）。
        /// - P16 校舎への道：もとは、学校と競技場の共用の入口（校門と柵の切れ目）から、競技場の北東の角の中を斜めに通り、北の柵（切れ目なし）を突き抜けていた →
        ///   柵の外を回す：校門の内（P15 の終わり）から、東の柵の外を北へ（柵の線から 0.44マス外。校門の北の柱との間を通る）、北東の角の外で北西へ上り、学校の敷地の中を西へ、もとの道の終わりの 3点へ。
        ///   ★学校の建物の玄関の通路（いちばん近い P16 の点へ）が変わらないように、学校の敷地の中の新しい点は、体育館の入口から、もとのいちばん近い点より遠くに置く（西へ向かう所は点のない直線）。
        /// </summary>
        /// <summary>
        /// 南口の道の幅（マス）と、P17 の終わりを柵の線から手前へ引く量（マス。そこから先は競技場の道。台の縁の印〔柵の線の 0.24〜0.34マス外〕を、競技場の道が覆う）。
        /// 2026-12-19（その3b）：門の柱の内の間が、ぜんぶ通れるようになったので、2m → 3m（町の人の道と同じ）。
        /// </summary>
        public const double SouthPathWidth = 0.75, SouthPathOverlap = 0.42;

        // ================= 競技場の柵と門（2026-12-19 その3b。Dan2Stadium・Dan2WaitArea・点検が、ここを読む） =================
        /// <summary>
        /// 柵の部品（Fence01_*_C3）の作り：置いた点（ローカルの x＝0）に柱、+x へ長さ L、0.5マスおきと終わり（x＝L）にも柱。柱は 0.032マス角（中心は線の上）、
        /// 板（縦の細い板）は線の外の側（ローカルの z −0.016〜0）、横木は内の側（z 0.016〜0.031）。
        /// 門（Sea2_ForestGate）：中心から ±0.95マスが外の端（丸太の柱の外の面）、±0.69マスが柱の内の面。
        /// </summary>
        public const double PostHalf = 0.016, GateOuterHalf = 0.95, GateInnerHalf = 0.69;
        /// <summary>★柵を門の柱の外の面で止めるときの、すき間（マス。0.004＝1.6cm）。柵の端の柱と門の丸太が重ならないように。</summary>
        public const double GateGap = 0.004;
        /// <summary>★角：前の辺の終わりの柱が、角の柱になる。次の辺の始まりの柱は、同じ所に重なるので、面がちらつかないよう、内の側と辺の向きへ 0.004マス（1.6cm）ずらす。</summary>
        public const double CornerShift = 0.004;
        /// <summary>2026-12-20（その3c-2）：東口（G4）の中心の z（走路の中心から m。広場からの道 P01 の正面）。前の「学校との共用の入口」（z 24m）と、その北の柵も門もない切れ目（8.3m）は、なくした。</summary>
        public const double EastGateZM = 0.0;
        /// <summary>2026-12-20（その3c-2）：P01（広場と人道橋）の西の端（走路の中心から m）：西岸の生活道路の、西の歩道の外の縁（Unity の道の帯で測った値）。そこから西（東口の前庭まで）は、東側の地面（Dan2EastSide）が作る。</summary>
        public const double P01WestEndM = 105.15;

        /// <summary>門。inner・outer：門の中心から、柱の内の面・外の面まで（マス）。forest：今の木の門（Sea2_ForestGate）か。2026-12-19（その3c-1）：北口（G3。北側のつなぎの門。Dan2NorthLink が作る）を足した。</summary>
        public sealed class FenceGate { public string label; public Vec2 p; public double yaw; public int side; public double along; public double inner = GateInnerHalf, outer = GateOuterHalf; public bool forest = true; }
        public sealed class FencePiece { public string prefab; public double len, scale; public Vec2 start, dir; public double yaw; public int side; public double s0, s1; public bool cornerShift; }

        /// <summary>2026-12-19（その3c-1）：北の柵の線（走路の中心から北へ m）。前は敷地の縁から 0.3マス内（55.8m。学校へ上る坂の上で、地面に 16〜51cm 埋まっていた）→ 平らな台の中（台の北の端 53m の 1m 内）へ。</summary>
        public const double NorthFenceM = 52.0;
        /// <summary>北口（G3）：門の中心の x（走路の中心から m）、通れる幅の半分・柱の外の面までの半分（m）。</summary>
        public const double NorthGateXM = 39.9, NorthGateInnerM = 2.0, NorthGateOuterM = 2.395;
        /// <summary>柵の線（敷地 S03 の縁から 0.3マス内。北だけ NorthFenceM）の x・z。</summary>
        public static (double x0, double x1, double z0, double z1) FenceRect(SeasideLayout.Site s03)
            => (s03.pos.X - s03.sx * 0.5 + 0.3, s03.pos.X + s03.sx * 0.5 - 0.3, s03.pos.Z - s03.sz * 0.5 + 0.3, s03.pos.Z + NorthFenceM / 4);

        /// <summary>柵の 4つの辺（0 南：西→東、1 東：南→北、2 北：東→西、3 西：北→南）の始まりと終わり。</summary>
        public static (Vec2 a, Vec2 b)[] FenceSides(SeasideLayout.Site s03)
        {
            var (x0, x1, z0, z1) = FenceRect(s03);
            return new[] { (new Vec2(x0, z0), new Vec2(x1, z0)), (new Vec2(x1, z0), new Vec2(x1, z1)), (new Vec2(x1, z1), new Vec2(x0, z1)), (new Vec2(x0, z1), new Vec2(x0, z0)) };
        }

        /// <summary>
        /// 門（Dan2Stadium.BuildRest の位置と同じ。南口：中心から東へ 4マス）。along は辺の始まりからの長さ。
        /// 2026-12-20（その3c-2）：東の門を、学校との共用の入口（北へ 6マス＝z 24m）から、広場からの道（P01）の正面の東口（G4。z 0）へ動かした（同じ門の型。通れる幅 5.5m）。
        /// </summary>
        public static List<FenceGate> FenceGates(SeasideLayout.Site s03)
        {
            var (x0, x1, z0, z1) = FenceRect(s03);
            var south = new Vec2(s03.pos.X + 4.0, z0); var east = new Vec2(x1, s03.pos.Z + EastGateZM / 4);
            return new List<FenceGate>
            {
                new FenceGate { label = "南口", p = south, yaw = 0, side = 0, along = south.X - x0 },
                // 2026-12-20（その4a）：東口は C2（Dan2EastSide が作る。丸太の門ではない）。通れる幅の半分は C2 の笠の内の面 2.75m
                new FenceGate { label = "東口（G4）", p = east, yaw = 90, side = 1, along = east.Z - z0, inner = 2.75 / 4, forest = false },
                new FenceGate { label = "北口（G3）", p = new Vec2(s03.pos.X + NorthGateXM / 4, z1), yaw = 0, side = 2, along = x1 - (s03.pos.X + NorthGateXM / 4), inner = NorthGateInnerM / 4, outer = NorthGateOuterM / 4, forest = false },
            };
        }

        /// <summary>
        /// 柵の並べ方（2026-12-19 その3b）：辺ごとに、門（と学校との共用の入口の北の切れ目）を除いた区間を、部品の実際の長さ（柱の中心から柱の中心まで）で埋める。
        /// - 区間の端は、角の点か、門の柱の外の面（＋柱の半分＋すき間）。部品の両端の柱が、区間の両端に来る。
        /// - 部品は 2マス（Fence01_200）を基本に、端数は 1マス・0.75マス（Fence01_100・075）を 0〜2本足し、区間の長さとの差が最も小さい組を選んで、全部の部品を同じ倍率で x にのばす（★1〜2% 以内）。短い部品は区間の終わりの側。
        /// </summary>
        public static List<FencePiece> StadiumFence(SeasideLayout.Site s03)
        {
            var sides = FenceSides(s03); var gates = FenceGates(s03); var res = new List<FencePiece>();
            for (int k = 0; k < 4; k++)
            {
                var (a, b) = sides[k]; double len = Vec2.Distance(a, b); var dir = (b - a) * (1.0 / len); double yaw = Math.Atan2(dir.X, dir.Z) * 180.0 / Math.PI - 90.0;
                var cuts = new List<(double c0, double c1)>();
                foreach (var g in gates.Where(g => g.side == k))
                {
                    double c0 = g.along - g.outer - PostHalf - GateGap, c1 = g.along + g.outer + PostHalf + GateGap;
                    cuts.Add((c0, c1));
                }
                cuts.Sort((p, q) => p.c0.CompareTo(q.c0));
                var spans = new List<(double s0, double s1, bool startsAtCorner)>(); double cur = 0; bool atCorner = true;
                foreach (var (c0, c1) in cuts) { spans.Add((cur, c0, atCorner)); cur = c1; atCorner = false; }
                spans.Add((cur, len, atCorner));
                foreach (var (s0, s1, startsAtCorner) in spans)
                {
                    double L = s1 - s0; if (L < 0.3) continue;
                    var (n2, n1, n075, scale) = FillFence(L);
                    var lens = Enumerable.Repeat(2.0, n2).Concat(Enumerable.Repeat(1.0, n1)).Concat(Enumerable.Repeat(0.75, n075)).ToList();
                    double s = s0; bool first = true;
                    foreach (var pl in lens)
                    {
                        string pf = pl == 2.0 ? "Fence01_200_C3" : pl == 1.0 ? "Fence01_100_C3" : "Fence01_075_C3";
                        var p0 = a + dir * s; bool shift = first && startsAtCorner;
                        if (shift) p0 = p0 + dir * CornerShift + new Vec2(-dir.Z, dir.X) * CornerShift; // 内の側＝進む向きの左（南の辺は北、東の辺は西…）
                        res.Add(new FencePiece { prefab = pf, len = pl, scale = scale, start = p0, dir = dir, yaw = yaw, side = k, s0 = s, s1 = s + pl * scale, cornerShift = shift });
                        s += pl * scale; first = false;
                    }
                }
            }
            return res;
        }

        /// <summary>長さ L（マス）を埋める部品の数（2・1・0.75マス）と、x の倍率。</summary>
        public static (int n2, int n1, int n075, double scale) FillFence(double L)
        {
            (int, int, int, double) best = (1, 0, 0, L / 2.0); double bestCost = double.MaxValue;
            int b2 = (int)Math.Floor(L / 2.0);
            for (int n2 = Math.Max(0, b2 - 1); n2 <= b2 + 1; n2++)
                for (int n1 = 0; n1 <= 1; n1++)
                    for (int n075 = 0; n075 <= 2; n075++)
                    {
                        double tot = 2.0 * n2 + n1 + 0.75 * n075; if (tot <= 0) continue;
                        double cost = Math.Abs(Math.Log(L / tot)) + 0.0005 * (n1 + n075);
                        if (cost < bestCost) { bestCost = cost; best = (n2, n1, n075, L / tot); }
                    }
            return best;
        }

        /// <summary>南口の門の中で、通れる所（x の範囲。マス）：門の柱の内の面の間（2026-12-19 その3b から、柵の板は入らない）。</summary>
        public static (double x0, double x1) SouthGatePassage(SeasideLayout.Site s03)
        {
            var g = FenceGates(s03).First(x => x.label == "南口");
            return (g.p.X - GateInnerHalf, g.p.X + GateInnerHalf);
        }

        static void StadiumFencePaths(SeasideLayout L, SeasideLayout.Site s03)
        {
            double fx1 = s03.pos.X + s03.sx * 0.5 - 0.3, fz0 = s03.pos.Z - s03.sz * 0.5 + 0.3, fz1 = s03.pos.Z + s03.sz * 0.5 - 0.3;
            // ---- P17：南口の門の中の、通れる所のまん中を通す ----
            var p17 = L.Path("P17"); var (pa, pb) = SouthGatePassage(s03); double gx = (pa + pb) * 0.5, z0 = p17.pts[0].Z, zEnd = fz0 - SouthPathOverlap;
            p17.pts.Clear(); p17.width = SouthPathWidth; int n17 = Math.Max(2, (int)Math.Ceiling((zEnd - z0) / 0.76));
            for (int i = 0; i <= n17; i++) p17.pts.Add(new Vec2(gx, z0 + (zEnd - z0) * i / n17));
            // ---- 2026-12-20（その3c-2）：P15（校門への道）・P16（柵の外を回る校舎への道）をなくす。学校へは、東の辺の正門（G1）と、南の通用門（G2。北側のつなぎ）から ----
            L.Paths.RemoveAll(p => p.id == "P15" || p.id == "P16");
            // ---- P01：西の端（東の柵の 2.8m 外で、門なしで終わっていた）を、西の歩道の外の縁まで短くする。その先の、東口の前庭までは、東側の地面が作る ----
            var p01 = L.Path("P01"); double xw = s03.pos.X + P01WestEndM / 4; double zw = p01.pts[0].Z;
            p01.pts.RemoveAll(q => q.X < xw - 1e-6); p01.pts.Insert(0, new Vec2(xw, zw));
            _ = fx1; _ = fz1;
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
