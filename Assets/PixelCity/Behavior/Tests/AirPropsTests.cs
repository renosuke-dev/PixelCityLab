using System.IO;
using System.Linq;
using NUnit.Framework;

namespace PixelCity.Behavior.Tests
{
    /// <summary>
    /// 2026-12-09 空気感と地面 塊C：建物の足元の小物の点検（Edit Mode）。試験用のシーン AirGround_Town を作るとき（足元の小物を置くとき）に書き出す
    /// `Assets/PixelCity/Settings/AirGround_PropsCheck.csv`（S2 の全部の小物。置いた後の形の外枠で調べた結果）を読む。
    /// - ほかの物（設備・生け垣・柵・ベンチなど。建物の本体は除く）と重ならない。小物どうしも重ならない。
    /// - 扉の前（壁に沿って ±0.45 マス）にない。
    /// - 小物の外の縁から 0.3 マス（約1.2m）は、車道・縁石・道の塗装でない（人が通る幅をふさがない、車道に出ない）。
    /// </summary>
    public class AirPropsTests
    {
        const string CheckPath = "Assets/PixelCity/Settings/AirGround_PropsCheck.csv";

        [Test]
        public void Air_Props_NoOverlap_NotInFrontOfDoors_WalkwayKept()
        {
            Assert.That(File.Exists(CheckPath), Is.True, "点検の書き出しがない（メニュー「PixelCity > 空気感と地面 > 足元の小物だけを置き直す」）");
            var rows = File.ReadAllLines(CheckPath).Skip(1).Where(l => l.Length > 0).Select(l => l.Split(',')).ToArray();
            int ob = rows.Count(r => r[5] == "1"), dr = rows.Count(r => r[6] == "1"), wk = rows.Count(r => r[7] == "1"), ov = rows.Count(r => r[8] == "1");
            TestContext.WriteLine($"小物 {rows.Length}：ほかの物と重なる {ob}、扉の前 {dr}、人が通る幅にかかる {wk}、小物どうしで重なる {ov}");
            Assert.That(rows.Length, Is.GreaterThan(0));
            Assert.That(ob + dr + wk + ov, Is.EqualTo(0));
        }
    }
}
