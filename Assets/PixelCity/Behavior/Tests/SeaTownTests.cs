using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using PixelCity.Behavior;

namespace PixelCity.Behavior.Tests
{
    /// <summary>
    /// 2026-12-10（指示：海抜から作る地形 塊F）：海抜から作る地形の候補（NewTown_Sea）の、自然の決まりの点検（Edit Mode）。
    /// - 関数だけで確かめられる物（水は低い所へ流れる・川は海へ着く・道の坂）は、ここで計算する。
    /// - シーンを数える物（橋・木の根元・道・地面の穴）は、メニュー「PixelCity > 海抜の地形 > 自然の決まりの点検」が書き出す
    ///   `Assets/PixelCity/Settings/SeaTown_Check.csv` を読む（どの行も 0 が合格）。
    /// </summary>
    public class SeaTownTests
    {
        const string CsvPath = "Assets/PixelCity/Settings/SeaTown_Check.csv";

        [Test]
        public void SeaTown_WaterFlowsDownhill_AndReachesTheSea()
        {
            var E = new SeaElevation(); double prev = double.MaxValue; int up = 0;
            for (double s = 0; s <= E.MouthS + 6; s += 0.25) { double w = E.At(s).water; if (w > prev + 1e-9) up++; prev = w; }
            Assert.That(up, Is.EqualTo(0), "水面が上る所");
            var end = E.Line[E.Line.Count - 1];
            Assert.That(E.CoastDistance(end.x, end.z), Is.LessThan(0), "川の線の終わりが海の中");
            Assert.That(E.At(E.MouthS).water, Is.EqualTo(0).Within(1e-6), "河口の水面 0m");
        }

        [Test]
        public void SeaTown_TownIsNearlyFlat()
        {
            var E = new SeaElevation(); double mx = 0;
            for (double x = -2; x <= 39; x += 0.5) for (double z = -2; z <= 38; z += 0.5)
                {
                    double gx = (E.RoadLand(x + 0.25, z) - E.RoadLand(x - 0.25, z)) / 2.0, gz = (E.RoadLand(x, z + 0.25) - E.RoadLand(x, z - 0.25)) / 2.0;
                    mx = Math.Max(mx, Math.Sqrt(gx * gx + gz * gz) * 100);
                }
            TestContext.WriteLine($"街の道の坂の最大 {mx:F2}%、土地 {E.RoadLand(0, 0):F2}〜{E.RoadLand(37, 36):F2}m");
            Assert.That(mx, Is.LessThanOrEqualTo(2.0));
            Assert.That(E.RoadLand(0, 0), Is.InRange(3.0, 6.5)); Assert.That(E.RoadLand(37, 36), Is.InRange(3.0, 6.5));
        }

        [Test]
        public void SeaTown_SceneChecksAreZero()
        {
            Assert.That(File.Exists(CsvPath), Is.True, "点検の書き出しがない（メニュー「PixelCity > 海抜の地形（2026-12-10） > 自然の決まりの点検」）");
            var rows = File.ReadAllLines(CsvPath).Skip(1).Where(l => l.Length > 0).Select(l => l.Split(',')).ToArray();
            Assert.That(rows.Length, Is.GreaterThanOrEqualTo(12));
            foreach (var r in rows) { TestContext.WriteLine($"{r[0]}：{r[1]}"); Assert.That(int.Parse(r[1]), Is.EqualTo(0), r[0]); }
        }
    }
}
