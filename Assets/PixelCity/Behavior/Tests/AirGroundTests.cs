using System;
using System.IO;
using System.Linq;
using NUnit.Framework;

namespace PixelCity.Behavior.Tests
{
    /// <summary>
    /// 2026-12-09 空気感と地面 塊B：地面の足し物の点検（Edit Mode）。試験用のシーン AirGround_Town を作るときに書き出す
    /// `Assets/PixelCity/Settings/AirGround_GroundCheck.csv`（物ごとの種類・位置・高さ・地面の高さ・中心と4隅の地面の種類）を読む。
    /// - 横断歩道と停止線（道の塗装）の上とそのまわりに、物がない（paintNear＝0、地面の種類に 6＝塗装がない）。
    /// - すき間の草（weed・weed2）が、車道（1）にはみ出していない。
    /// - 車道の物（ふた・排水のふた・補修の跡・ひび）は、中心と4隅がすべて車道（1）の上。
    /// - 寝かせた板は、中心と4隅の地面のいちばん高い所より 0.001 以上上（地面と同じ高さでちらつかない）、いちばん低い所から 0.012 以内（浮きすぎない）。草は、地面の高い所から 0.03 以内（浮かない）。
    /// </summary>
    public class AirGroundTests
    {
        const string CheckPath = "Assets/PixelCity/Settings/AirGround_GroundCheck.csv";

        static string[][] Rows()
        {
            Assert.That(File.Exists(CheckPath), Is.True, "点検の書き出しがない（メニュー「PixelCity > 空気感と地面 > 試験用のシーンを作る」）");
            return File.ReadAllLines(CheckPath).Skip(1).Where(l => l.Length > 0).Select(l => l.Split(',')).ToArray();
        }

        [Test]
        public void Air_Ground_NothingOnCrosswalksOrStopLines()
        {
            var rows = Rows(); int bad = rows.Count(r => r[9] == "1" || r[8].Split('|').Contains("6"));
            TestContext.WriteLine($"物 {rows.Length}、塗装の上・近く {bad}");
            Assert.That(rows.Length, Is.GreaterThan(0));
            Assert.That(bad, Is.EqualTo(0));
        }

        [Test]
        public void Air_Ground_WeedsDoNotStickOutOntoTheRoad()
        {
            var rows = Rows().Where(r => r[0].StartsWith("weed")).ToArray(); int bad = rows.Count(r => r[8].Split('|').Contains("1"));
            TestContext.WriteLine($"すき間の草 {rows.Length}、車道にかかる物 {bad}");
            Assert.That(bad, Is.EqualTo(0));
        }

        [Test]
        public void Air_Ground_RoadItemsAreOnTheRoad_AndDecalsDoNotFlickerOrFloat()
        {
            var rows = Rows(); string[] road = { "manhole", "grate", "patch", "crack" };
            int off = rows.Where(r => road.Contains(r[0])).Count(r => r[8].Split('|').Any(c => c != "1"));
            int gap = 0;
            foreach (var r in rows)
            {
                double y = double.Parse(r[3]), gMax = double.Parse(r[4]), gMin = double.Parse(r[10]); bool upright = r[6] == "1";
                if (upright ? (y - gMin > 0.03) : (y - gMax < 0.001 || y - gMin > 0.012)) gap++;
            }
            TestContext.WriteLine($"車道の物で車道の外にかかる物 {off}、地面とのすき間・重なりの決まりに合わない物 {gap}");
            Assert.That(off, Is.EqualTo(0));
            Assert.That(gap, Is.EqualTo(0));
        }
    }
}
