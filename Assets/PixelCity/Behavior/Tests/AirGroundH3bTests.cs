using System.IO;
using System.Linq;
using NUnit.Framework;

namespace PixelCity.Behavior.Tests
{
    /// <summary>
    /// 2026-12-10 塊D（指示「車の描き込みと板の計算の標準入れと地面」）：地面 H3b の、寝かせた物の点検（Edit Mode）。メニュー「地面の足し物の候補 H3b を作る」が書き出す
    /// `Assets/PixelCity/Settings/AirGround_GroundCheckH3b.csv` を読む。H1 のテスト（AirGroundHTests）と同じ決まり（道路の標示に、ひし形とバスの文字を足した）。
    /// - 横断歩道と停止線（道の塗装）の上とそのまわりに、物がない。ただし「白線のかすれ」は、白線そのものの傷みなので、塗装の上に置く（★）。
    /// - 車道の物（前回のふた・排水のふた・補修の跡・ひびと、道路の標示・帯・水たまりの跡）は、中心と4隅がすべて車道の上。白線のかすれは、塗装か車道の上。
    /// - 寝かせた板は、中心と4隅の地面のいちばん高い所より 0.001 以上上、いちばん低い所から 0.012 以内。
    /// </summary>
    public class AirGroundH3bTests
    {
        const string CheckPath = "Assets/PixelCity/Settings/AirGround_GroundCheckH3b.csv";
        static readonly string[] Road = { "manhole", "grate", "patch", "crack", "矢印", "止まれ", "速度の数字", "自転車の印", "緑の帯（交差点の手前）", "赤い帯（バス停）", "ひし形（横断歩道の手前）", "バスの文字" };
        const string Wear = "白線のかすれ";

        static string[][] Rows()
        {
            Assert.That(File.Exists(CheckPath), Is.True, "点検の書き出しがない（メニュー「地面の足し物の候補 H3b を作る」）");
            return File.ReadAllLines(CheckPath).Skip(1).Where(l => l.Length > 0).Select(l => l.Split(',')).ToArray();
        }

        [Test]
        public void AirGroundH3b_NothingOnCrosswalksOrStopLines_ExceptLineWear()
        {
            var rows = Rows().Where(r => r[0] != Wear).ToArray();
            int bad = rows.Count(r => r[7] == "1" || r[6].Split('|').Contains("6"));
            TestContext.WriteLine($"物 {rows.Length}（白線のかすれを除く）、塗装の上・近く {bad}");
            Assert.That(rows.Length, Is.GreaterThan(0));
            Assert.That(bad, Is.EqualTo(0));
        }

        [Test]
        public void AirGroundH3b_RoadItemsAreOnTheRoad()
        {
            var rows = Rows();
            int off = rows.Where(r => Road.Contains(r[0])).Count(r => r[6].Split('|').Any(c => c != "1"));
            int wearOff = rows.Where(r => r[0] == Wear).Count(r => r[6].Split('|').Any(c => c != "1" && c != "6"));
            TestContext.WriteLine($"車道の物 {rows.Count(r => Road.Contains(r[0]))}、車道の外にかかる物 {off}、白線のかすれで車道と塗装の外にかかる物 {wearOff}");
            Assert.That(off, Is.EqualTo(0));
            Assert.That(wearOff, Is.EqualTo(0));
        }

        [Test]
        public void AirGroundH3b_DecalsDoNotFlickerOrFloat()
        {
            var rows = Rows();
            int gap = rows.Count(r => { double y = double.Parse(r[3]), gMax = double.Parse(r[4]), gMin = double.Parse(r[5]); return y - gMax < 0.001 || y - gMin > 0.012; });
            TestContext.WriteLine($"物 {rows.Length}、地面とのすき間・重なりの決まりに合わない物 {gap}");
            Assert.That(gap, Is.EqualTo(0));
        }
    }
}
