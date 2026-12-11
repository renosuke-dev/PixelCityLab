using System.Globalization;
using System.IO;
using System.Linq;
using NUnit.Framework;

namespace PixelCity.Behavior.Tests
{
    /// <summary>
    /// 2026-12-10（指示「Blenderで車を作る試し」）：Blender で作った車2種の点検（Edit Mode）。
    /// メニュー「PixelCity > 車 > Blenderで作る > 点検の書き出し」が書き出す `Assets/PixelCity/Settings/BlenderCars_Check.csv` を読む。
    /// - 物ごと（車体・ミラー・車輪4つ）：穴・3枚以上の面が付く辺・裏返り・法線と表裏が逆・内向きの形・UV の範囲の外が 0。UV の細かさの平均が 64ドット/m（±1）。
    /// - 1台の三角形の合計が 8,000 以下（スポーツ寄りは 2026-12-10 の描き込みの指示で 14,000 以下）。向きの長さが 0 の頂点が 0（2026-12-10 追加）。
    /// - 車輪：進んだ距離 ÷ 半径 だけ回る（4分の1回り＝90°、後ろへは逆）、止まれば止まる。前輪の向きは、右へ曲がれば右（＋）、左なら左、最大で止まる。回る物4・向きを変える物2。
    /// </summary>
    public class BlenderCarsTests
    {
        const string CsvPath = "Assets/PixelCity/Settings/BlenderCars_Check.csv";

        static (string car, string item, float value, float expected)[] Rows()
        {
            Assert.That(File.Exists(CsvPath), Is.True, "点検の書き出しがない（メニュー「Blenderで作る > 点検の書き出し」）");
            return File.ReadAllLines(CsvPath).Skip(1).Where(l => l.Length > 0).Select(l => l.Split(','))
                .Select(r => (r[0], r[1], float.Parse(r[2], CultureInfo.InvariantCulture), float.Parse(r[3], CultureInfo.InvariantCulture))).ToArray();
        }

        [Test]
        public void BlenderCars_MeshChecksAreZero()
        {
            var bad = Rows().Where(r => new[] { "open", "nonmanifold", "flipped", "winding_vs_normal", "inward", "uv_outside", "missing", "zero_normals" }.Contains(r.item) && r.value != 0f).ToArray();
            Assert.That(bad.Length, Is.EqualTo(0), string.Join("; ", bad.Select(b => $"{b.car} {b.item} {b.value}")));
        }

        [Test]
        public void BlenderCars_TexelDensityIs64PerMeter()
        {
            var rows = Rows().Where(r => r.item == "density_mean").ToArray();
            Assert.That(rows.Length, Is.GreaterThanOrEqualTo(12));
            foreach (var r in rows) Assert.That(r.value, Is.EqualTo(64f).Within(1f), r.car);
        }

        /// <summary>
        /// 2026-12-11（軽くする 塊0）：今の C# の車 9台（標準の街・街の暮らし・海辺の町で使う7台と、スポーツ寄り2色）に、
        /// 向きの長さが 0 の頂点がないこと（光の計算が NaN になり、ブルームで白く広がる不具合の原因だった）。ドアミラーの子も含む。
        /// </summary>
        [Test]
        public void CsCars_NoZeroLengthNormals()
        {
            var names = new[] { "Car01_C3_Red", "Car01_C3_Blue", "Car01_C3_White", "Car01_C3_Silver", "Van01_C3", "Truck01_C3", "Bus01_C3", "Sport01_C3_Blue", "Sport01_C3_White" };
            var bad = new System.Collections.Generic.List<string>();
            foreach (var n in names)
            {
                var go = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.GameObject>($"Assets/PixelCity/Prefabs/{n}.prefab");
                Assert.That(go, Is.Not.Null, n);
                int zero = 0;
                foreach (var mf in go.GetComponentsInChildren<UnityEngine.MeshFilter>(true))
                    if (mf.sharedMesh != null) zero += mf.sharedMesh.normals.Count(q => float.IsNaN(q.x) || q.sqrMagnitude < 1e-6f);
                if (zero > 0) bad.Add($"{n} {zero}");
            }
            Assert.That(bad.Count, Is.EqualTo(0), string.Join("; ", bad));
        }

        [Test]
        public void BlenderCars_TrianglesWithinBudget()
        {
            var rows = Rows().Where(r => r.item == "tris_total").ToArray();
            Assert.That(rows.Length, Is.EqualTo(2));
            foreach (var r in rows) Assert.That(r.value, Is.LessThanOrEqualTo(r.expected), r.car);
        }

        [Test]
        public void BlenderCars_WheelsRollWithoutSlippingAndSteer()
        {
            var rows = Rows().Where(r => r.item.StartsWith("spin_") || r.item.StartsWith("steer_") || r.item.StartsWith("wheels_")).ToArray();
            Assert.That(rows.Length, Is.EqualTo(16));
            foreach (var r in rows.Where(r => r.item.StartsWith("spin_") || r.item.StartsWith("wheels_"))) Assert.That(r.value, Is.EqualTo(r.expected).Within(0.05f), $"{r.car} {r.item}");
            foreach (var r in rows.Where(r => r.item == "steer_right" || r.item == "steer_left")) Assert.That(r.value, Is.EqualTo(r.expected).Within(0.5f), $"{r.car} {r.item}");
            foreach (var r in rows.Where(r => r.item == "steer_clamped")) Assert.That(r.value, Is.EqualTo(r.expected).Within(0.5f), $"{r.car} {r.item}");
            foreach (var r in rows.Where(r => r.item == "steer_right")) Assert.That(r.value, Is.GreaterThan(0f), r.car);
        }
    }
}
