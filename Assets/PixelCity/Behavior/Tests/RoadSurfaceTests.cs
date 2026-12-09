using System.IO;
using System.Linq;
using NUnit.Framework;

namespace PixelCity.Behavior.Tests
{
    /// <summary>
    /// 2026-12-10 塊E：道・歩道・縁石の高さの点検（Edit Mode）。メニュー「PixelCity > 道と歩道の高さの点検」（RoadSurfaceCheck）が書き出す
    /// `Assets/PixelCity/Settings/RoadSurfaceCheck.csv` を読む。標準の街・NewTown_F2（平ら）・NewTown_G・NewTownLife_G（高低差）の4つ。
    /// - 埋まる 0：車道・縁石・歩道の位置で、いちばん上の面が芝や土でない。
    /// - すき間 0：車道・縁石・歩道の位置に、面がある（水が見えない）。
    /// - 段の差 0：歩道と車道の高さの差が、どこでも同じ（縁石の高さ ±0.006）。橋の上と両端も。
    /// - つなぎ目 0：車道の中央に、0.012 より大きい段がない（橋の床と手前の道のつなぎ目を含む）。
    /// </summary>
    public class RoadSurfaceTests
    {
        const string CsvPath = "Assets/PixelCity/Settings/RoadSurfaceCheck.csv";

        [Test]
        public void Roads_NotBuried_NoGaps_SameCurbHeight_NoSteps()
        {
            Assert.That(File.Exists(CsvPath), Is.True, "点検の書き出しがない（メニュー「PixelCity > 道と歩道の高さの点検」）");
            var rows = File.ReadAllLines(CsvPath).Skip(1).Where(l => l.Length > 0).Select(l => l.Split(',')).ToArray();
            Assert.That(rows.Length, Is.GreaterThanOrEqualTo(4));
            foreach (var r in rows)
            {
                TestContext.WriteLine($"{r[0]}：点 {r[1]}（橋の上 {r[2]}）、埋まる {r[3]}、すき間 {r[4]}、段の差 {r[5]}、つなぎ目 {r[6]}");
                Assert.That(int.Parse(r[1]), Is.GreaterThan(1000), r[0]);
                Assert.That(int.Parse(r[3]) + int.Parse(r[4]) + int.Parse(r[5]) + int.Parse(r[6]), Is.EqualTo(0), r[0]);
            }
        }
    }
}
