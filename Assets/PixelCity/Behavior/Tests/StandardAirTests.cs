using System.IO;
using System.Linq;
using NUnit.Framework;

namespace PixelCity.Behavior.Tests
{
    /// <summary>
    /// 2026-12-10 塊B（空気感の標準入れ）：標準の静止の街に入れた足元の小物（S2 の全部）の点検（Edit Mode）。
    /// 標準の街に空気感を入れるとき（AirStandard）に書き出す `Assets/PixelCity/Settings/StandardAir_PropsCheck.csv` を読む。
    /// - 試験用のシーンと同じ点検：ほかの物と重ならない、扉の前でない、人が通る幅を残す、小物どうしで重ならない。
    /// - 街の暮らしの決まり：住民の歩く道（街の定義の歩く網の線）、建物の入口（扉のまわりと、扉から歩く網への線）、止めた車と重ならない。
    /// </summary>
    public class StandardAirTests
    {
        const string CheckPath = "Assets/PixelCity/Settings/StandardAir_PropsCheck.csv";

        [Test]
        public void StandardAir_Props_NotOnWalkPathsDoorsOrParkedCars()
        {
            Assert.That(File.Exists(CheckPath), Is.True, "点検の書き出しがない（メニュー「PixelCity > 空気感（標準） > 標準の静止の街に入れ直す」）");
            var rows = File.ReadAllLines(CheckPath).Skip(1).Where(l => l.Length > 0).Select(l => l.Split(',')).ToArray();
            int[] n = Enumerable.Range(5, 7).Select(c => rows.Count(r => r[c] == "1")).ToArray();
            TestContext.WriteLine($"小物 {rows.Length}：ほかの物 {n[0]}、扉の前 {n[1]}、人が通る幅 {n[2]}、小物どうし {n[3]}、住民の歩く道 {n[4]}、入口 {n[5]}、止めた車 {n[6]}");
            Assert.That(rows.Length, Is.GreaterThan(0));
            Assert.That(n.Sum(), Is.EqualTo(0));
        }
    }
}
