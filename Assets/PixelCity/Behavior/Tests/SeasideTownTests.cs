using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using PixelCity.Behavior;

namespace PixelCity.Behavior.Tests
{
    /// <summary>
    /// 2026-12-10（指示：海辺の町 段1）：海辺の町の候補（SeasideTown）の点検（Edit Mode）。
    /// - 関数だけで確かめられる物（JSON を読める、水は低い所へ流れて海へ着く、道の坂、海抜の目安）は、ここで計算する。
    /// - シーンを数える物（道・橋・網・地面の穴・木の根元）は、メニュー「PixelCity > 海辺の町（段1） > 点検」が書き出す
    ///   `Assets/PixelCity/Settings/SeasideTown_Check.csv` を読む（どの行も 0 が合格）。
    /// </summary>
    public class SeasideTownTests
    {
        const string CsvPath = "Assets/PixelCity/Settings/SeasideTown_Check.csv";
        // 2026-12-11 段1b：つめる設定（SeasideCompact.On）は、エディタの作り方が切り替える。段1のテストは、つめない設定で動かす
        bool _saved;
        [SetUp] public void SetUp() { _saved = SeasideCompact.On; SeasideCompact.On = false; }
        [TearDown] public void TearDown() { SeasideCompact.On = _saved; }
        static SeasideElevation MakeCompact() { SeasideCompact.On = true; return new SeasideElevation(SeasideLayout.Parse(File.ReadAllText(SeasideLayout.JsonPath))); }

        [Test]
        public void Seaside1b_MapIsCompact_AndTheTrackFits()
        {
            var E = MakeCompact(); var L = E.L;
            Assert.That(SeasideLayout.W * 4, Is.EqualTo(620).Within(1e-6)); Assert.That(SeasideLayout.H * 4, Is.EqualTo(510).Within(1e-6));
            var s03 = L.SiteOf("S03"); Assert.That(s03.sx * 4, Is.GreaterThanOrEqualTo(168 + 10)); Assert.That(s03.sz * 4, Is.GreaterThanOrEqualTo(84 + 20));
            Assert.That(s03.pos.X - s03.sx / 2, Is.GreaterThanOrEqualTo(0)); var s01 = L.SiteOf("S01");
            Assert.That(s01.pos.Z - s01.sz / 2, Is.GreaterThanOrEqualTo(s03.pos.Z + s03.sz / 2 - 1e-6), "学校の敷地と競技場の敷地が重ならない");
            Assert.That(L.Road("R2").width * 4, Is.EqualTo(6).Within(1e-6), "道の幅は縮めない");
        }

        [Test]
        public void Seaside1b_RiverFlowsDown_BendsWest_AndIsWideEnough()
        {
            var E = MakeCompact(); double prev = double.MaxValue; int up = 0;
            for (double s = 0; s <= E.MouthS + 6; s += 0.25) { double w = E.At(s).water; if (w > prev + 1e-9) up++; prev = w; }
            Assert.That(up, Is.EqualTo(0), "水面が上る所");
            var end = E.Line[E.Line.Count - 1]; Assert.That(E.CoastDistance(end.x, end.z), Is.LessThan(0), "川の線の終わりが海の中");
            var (mx, mz) = E.PointAt(E.MouthS); Assert.That(mx * 4, Is.LessThan(SeasideElevation.BridgeX * 4 - 80), "河口は車道の橋より西");
            Assert.That(mz, Is.GreaterThan(0), "河口は地図の中");
            Assert.That(E.HalfAt(E.SAtZ(SeasideCompact.Zu(474))) * 8, Is.GreaterThanOrEqualTo(12), "街のそばの川の幅");
            Assert.That(E.HalfAt(E.MouthS) * 8, Is.GreaterThanOrEqualTo(20), "河口の川の幅");
        }

        [Test]
        public void Seaside1b_BridgeCamber_AndWoodenFootBridgeArch()
        {
            // 2026-12-11 段1b 塊B：車道の橋の床の反りと、人の橋の反り（太鼓橋のゆるい形）は、海抜の関数にある（人物・車が同じ高さを通る）
            var E = MakeCompact(); var L = E.L;
            var rb = L.Bridges.First(b => !b.foot); var rc = (rb.a + rb.b) * 0.5; var rd = rb.b - rb.a; double rlen = rd.Length * 4;
            Assert.That(E.BridgeCamber(rc.X, rc.Z), Is.EqualTo(SeasideElevation.RoadCamberM).Within(1e-9), "車道の橋の中央の反り");
            Assert.That(E.BridgeCamber(rb.a.X, rb.a.Z), Is.EqualTo(0).Within(1e-9), "車道の橋の端は反りなし");
            Assert.That(E.BridgeCamber(rc.X + 20, rc.Z), Is.EqualTo(0), "橋の外は反りなし");
            double mx = 0; for (int i = 1; i <= 200; i++) { var p0 = rb.a + rd * ((i - 1) / 200.0); var p1 = rb.a + rd * (i / 200.0); mx = Math.Max(mx, Math.Abs(E.RoadLand(p1.X, p1.Z) - E.RoadLand(p0.X, p0.Z)) / (rlen / 200) * 100); }
            TestContext.WriteLine($"車道の橋：長さ {rlen:F0}m、床の坂の最大 {mx:F2}%");
            Assert.That(mx, Is.LessThanOrEqualTo(4.0), "車道の橋の床の坂");
            var fb = L.Bridges.First(b => b.foot); var fc = (fb.a + fb.b) * 0.5; var fd = fb.b - fb.a; double flen = fd.Length * 4;
            double ends = (E.FootDeck(fb.a.X, fb.a.Z) + E.FootDeck(fb.b.X, fb.b.Z)) * 0.5;
            Assert.That(E.FootDeck(fc.X, fc.Z) - ends, Is.EqualTo(SeasideElevation.FootArchM).Within(1e-6), "人の橋の中央の反り");
            Assert.That(E.FootDeck(fb.a.X, fb.a.Z) - E.Land(fb.a.X, fb.a.Z), Is.EqualTo(0.30).Within(1e-6), "人の橋の端は、土地より 30cm 高い（段 2）");
            Assert.That(double.IsNaN(E.FootDeck(fc.X + 20, fc.Z)), Is.True, "人の橋の外");
            double fm = 0; for (int i = 1; i <= 200; i++) { var p0 = fb.a + fd * ((i - 1) / 200.0); var p1 = fb.a + fd * (i / 200.0); fm = Math.Max(fm, Math.Abs(E.FootDeck(p1.X, p1.Z) - E.FootDeck(p0.X, p0.Z)) / (flen / 200) * 100); }
            TestContext.WriteLine($"人の橋：長さ {flen:F0}m、床の坂の最大 {fm:F2}%");
            Assert.That(fm, Is.LessThanOrEqualTo(6.5), "人の橋の床の坂");
            SeasideCompact.On = false; var E1 = new SeasideElevation(SeasideLayout.Parse(File.ReadAllText(SeasideLayout.JsonPath)));
            var rb1 = E1.L.Bridges.First(b => !b.foot); var rc1 = (rb1.a + rb1.b) * 0.5; Assert.That(E1.BridgeCamber(rc1.X, rc1.Z), Is.EqualTo(0), "段1の形は反りなし");
        }

        [Test]
        public void Seaside1b_RoadSlopes_AndHeights()
        {
            var E = MakeCompact(); var L = E.L;
            foreach (var r in L.Roads.Concat(new[] { new SeasideLayout.Line { id = "R5", pts = SeasideLayout.SeaRoadM.Select(q => q * 0.25).ToList() } }))
            {
                double mx = 0;
                for (int i = 1; i < r.pts.Count; i++) { var a = r.pts[i - 1]; var b = r.pts[i]; double d = Vec2.Distance(a, b) * 4; if (d < 0.5) continue; mx = Math.Max(mx, Math.Abs(E.RoadLand(b.X, b.Z) - E.RoadLand(a.X, a.Z)) / d * 100); }
                TestContext.WriteLine($"{r.id}：坂の最大 {mx:F2}%");
                Assert.That(mx, Is.LessThanOrEqualTo(r.id == "R4" ? 8.0 : 3.0), r.id);
            }
            var pl = L.SiteOf("S07").pos; Assert.That(E.Land(pl.X, pl.Z), Is.InRange(4.0, 7.0), "噴水広場（街 4〜7m）");
            Assert.That(E.RoadLand(SeasideCompact.Xu(200), SeasideCompact.Zu(330)), Is.InRange(3.0, 4.3), "海岸通り");
            var s01 = L.SiteOf("S01").pos; Assert.That(E.Land(s01.X, s01.Z), Is.EqualTo(6.0).Within(0.01), "学校の敷地（水平）");
            var pk = L.SiteOf("S11").pos; Assert.That(E.Land(pk.X, pk.Z), Is.InRange(9.0, 12.5), "登山口の駐車場");
            double top = 0; for (double x = 2; x < SeasideLayout.W - 2; x += 2) top = Math.Max(top, E.Ground(x, SeasideLayout.H - 1));
            Assert.That(top, Is.InRange(22, 31), "北の端の森の丘（25〜30m を目安。いちばん高い所）");
        }
        static SeasideElevation Make() => new SeasideElevation(SeasideLayout.Parse(File.ReadAllText(SeasideLayout.JsonPath)));

        [Test]
        public void Seaside_LayoutJsonIsRead()
        {
            var L = SeasideLayout.Parse(File.ReadAllText(SeasideLayout.JsonPath));
            Assert.That(L.Roads.Count, Is.EqualTo(4)); Assert.That(L.Paths.Count, Is.EqualTo(21)); Assert.That(L.Bridges.Count, Is.EqualTo(2));
            Assert.That(L.Houses.Count, Is.EqualTo(26)); Assert.That(L.Lots.Count, Is.EqualTo(4)); Assert.That(L.Sites.Count, Is.EqualTo(24));
            Assert.That(L.Road("R1").Length * 4, Is.InRange(800, 830));
        }

        [Test]
        public void Seaside_WaterFlowsDownhill_AndReachesTheSea()
        {
            var E = Make(); double prev = double.MaxValue; int up = 0;
            for (double s = 0; s <= E.MouthS + 6; s += 0.25) { double w = E.At(s).water; if (w > prev + 1e-9) up++; prev = w; }
            Assert.That(up, Is.EqualTo(0), "水面が上る所");
            var end = E.Line[E.Line.Count - 1];
            Assert.That(E.CoastDistance(end.x, end.z), Is.LessThan(0), "川の線の終わりが海の中");
            Assert.That(E.At(E.MouthS).water, Is.EqualTo(0).Within(1e-6), "河口の水面 0m");
            Assert.That(E.Steps.Count, Is.EqualTo(1), "滝の段（段3で作る）");
        }

        [Test]
        public void Seaside_RoadSlopes()
        {
            var E = Make(); var L = E.L;
            foreach (var r in L.Roads.Concat(new[] { new SeasideLayout.Line { id = "R5", pts = SeasideLayout.SeaRoadM.Select(q => q * 0.25).ToList() } }))
            {
                double mx = 0;
                for (int i = 1; i < r.pts.Count; i++) { var a = r.pts[i - 1]; var b = r.pts[i]; double d = Vec2.Distance(a, b) * 4; if (d < 0.5) continue; mx = Math.Max(mx, Math.Abs(E.RoadLand(b.X, b.Z) - E.RoadLand(a.X, a.Z)) / d * 100); }
                TestContext.WriteLine($"{r.id}：坂の最大 {mx:F2}%");
                Assert.That(mx, Is.LessThanOrEqualTo(r.id == "R4" ? 8.0 : 3.0), r.id);
            }
        }

        [Test]
        public void Seaside_HeightsFollowTheDesign()
        {
            var E = Make(); double M(double xm, double zm) => E.Land(xm / 4, zm / 4);
            Assert.That(M(376, 474), Is.InRange(4.5, 5.5), "噴水広場");
            Assert.That(E.RoadLand(200 / 4.0, 330 / 4.0), Is.InRange(3.0, 4.3), "海岸通り");
            Assert.That(M(126, 583), Is.EqualTo(6.0).Within(0.01), "学校の敷地（水平）");
            Assert.That(M(126, 474), Is.EqualTo(4.6).Within(0.01), "競技場の敷地（水平）");
            Assert.That(M(304, 580), Is.InRange(6.5, 9.0), "山の手");
            Assert.That(M(647, 505), Is.InRange(3.5, 6.0), "東岸");
            Assert.That(E.Ground(400 / 4.0, 899 / 4.0), Is.InRange(25, 50), "北の端の森の丘");
        }

        [Test]
        public void Seaside_SceneChecksAreZero()
        {
            Assert.That(File.Exists(CsvPath), Is.True, "点検の書き出しがない（メニュー「PixelCity > 海辺の町（段1） > 点検」）");
            var rows = File.ReadAllLines(CsvPath).Skip(1).Where(l => l.Length > 0).Select(l => l.Split(',')).ToArray();
            Assert.That(rows.Length, Is.GreaterThanOrEqualTo(12));
            foreach (var r in rows) { TestContext.WriteLine($"{r[0]}：{r[1]}（{r[2]}）"); Assert.That(int.Parse(r[1]), Is.EqualTo(0), r[0]); }
        }
    }
}
