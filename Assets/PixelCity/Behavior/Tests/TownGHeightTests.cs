using System;
using System.IO;
using System.Linq;
using NUnit.Framework;

namespace PixelCity.Behavior.Tests
{
    /// <summary>
    /// 2026-12-09 人物と車の直し 塊G：高低差のある街の候補の、高さの点検（Edit Mode）。
    /// - 住民と車が、地面より下にもぐらない・浮かない：地面のメッシュは、道の高さ（TownHeights.Road）を 1マスの格子の点で取り、その間をまっすぐつないだ形（HeightsG。川の土手と学校の台地の縁は、もっと細かく切る）。
    ///   住民の歩く網の点と線、車の経路の上を 0.25マスおきに調べ、道の高さと、格子の点からつないだ地面の高さの差が、1ドット（1/128マス）より小さいこと。
    /// - 坂の傾き：車の経路と歩く網の上で、100m 進んで 8m 上る（8%）より急な所がないこと。
    /// - 道が川を渡る所には、すべて橋：道の線分・車の経路・歩く網の線が、川の溝を通る所を数え、橋の上でない所が 0 件。
    /// </summary>
    public partial class TownGTests
    {
        static TownHeights Heights()
        {
            return TownHeights.ForTown(Spec());
        }

        /// <summary>格子（1）の4つの点の高さから、三角形2つでつないだ面の高さ（HeightMesh と同じく、格子の線で切った面）。</summary>
        static double Mesh(TownHeights h, double x, double z, double g = 1.0)
        {
            double x0 = Math.Floor(x / g) * g, z0 = Math.Floor(z / g) * g, u = (x - x0) / g, v = (z - z0) / g;
            double a = h.Road(x0, z0), b = h.Road(x0 + g, z0), c = h.Road(x0, z0 + g), d = h.Road(x0 + g, z0 + g);
            return (1 - u) * (1 - v) * a + u * (1 - v) * b + (1 - u) * v * c + u * v * d;
        }

        static System.Collections.Generic.IEnumerable<Vec2> Along(Vec2 a, Vec2 b, double step = 0.25)
        {
            double len = Vec2.Distance(a, b); int n = Math.Max(1, (int)Math.Ceiling(len / step));
            for (int i = 0; i <= n; i++) yield return Vec2.Lerp(a, b, (double)i / n);
        }

        [Test]
        public void G_Heights_ResidentsAndCars_NeitherSinkNorFloat()
        {
            var spec = Spec(); var h = Heights(); double worst = 0; int n = 0;
            foreach (var (a, b, _) in spec.WalkEdges) foreach (var p in Along(spec.WalkNodes[a], spec.WalkNodes[b])) { worst = Math.Max(worst, Math.Abs(h.Road(p.X, p.Z) - Mesh(h, p.X, p.Z))); n++; }
            foreach (var (_, loop, pts) in spec.Routes) for (int i = 1; i < pts.Count; i++) foreach (var p in Along(pts[i - 1], pts[i])) { worst = Math.Max(worst, Math.Abs(h.Road(p.X, p.Z) - Mesh(h, p.X, p.Z))); n++; }
            TestContext.WriteLine($"調べた点 {n}、道の高さと地面の高さの差の最大 {worst * 128:F3} ドット");
            Assert.That(worst, Is.LessThan(1.0 / 128.0));
        }

        [Test]
        public void G_Heights_SlopesAlongRoutesAndWalks_AreAtMost8Percent()
        {
            var spec = Spec(); var h = Heights(); double worst = 0;
            void Check(Vec2 a, Vec2 b) { var pts = Along(a, b, 0.5).ToList(); for (int i = 1; i < pts.Count; i++) { double d = Vec2.Distance(pts[i - 1], pts[i]); if (d < 1e-6) continue; worst = Math.Max(worst, Math.Abs(h.Road(pts[i].X, pts[i].Z) - h.Road(pts[i - 1].X, pts[i - 1].Z)) / d); } }
            foreach (var (a, b, _) in spec.WalkEdges) Check(spec.WalkNodes[a], spec.WalkNodes[b]);
            foreach (var (_, loop, pts) in spec.Routes) for (int i = 1; i < pts.Count; i++) Check(pts[i - 1], pts[i]);
            TestContext.WriteLine($"いちばん急な傾き {worst * 100:F1}%");
            Assert.That(worst, Is.LessThanOrEqualTo(0.08));
        }

        [Test]
        public void G_River_EveryCrossingHasABridge()
        {
            var spec = Spec(); var h = Heights(); int crossings = 0, missing = 0;
            void Check(Vec2 a, Vec2 b)
            {
                bool crossed = false;
                foreach (var p in Along(a, b, 0.1)) if (h.InRiverCorridor(p.X)) { crossed = true; if (!h.OnBridge(p, 0.05)) { missing++; if (missing <= 12) TestContext.WriteLine($"橋の上でない所：({p.X:F2}, {p.Z:F2})　線分 ({a.X:F1},{a.Z:F1})〜({b.X:F1},{b.Z:F1})"); break; } }
                if (crossed) crossings++;
            }
            foreach (var (a, b, _) in spec.RoadSegs) Check(a, b);
            foreach (var (_, loop, pts) in spec.Routes) for (int i = 1; i < pts.Count; i++) Check(pts[i - 1], pts[i]);
            foreach (var (a, b, _) in spec.WalkEdges) Check(spec.WalkNodes[a], spec.WalkNodes[b]);
            TestContext.WriteLine($"川の溝を通る線分 {crossings}、橋の上でない所 {missing}、橋 {h.Bridges.Count}");
            Assert.That(h.Bridges.Count, Is.GreaterThan(0));
            Assert.That(missing, Is.EqualTo(0));
        }
    }
}
