using System;
using System.Linq;
using NUnit.Framework;

namespace PixelCity.Behavior.Tests
{
    /// <summary>
    /// 2026-12-18 建物の作りの仕組み（Editor/BuildingKit）の点検（Edit Mode）。中身は BuildingKitCheck。
    /// テストのアセンブリからは、エディタのコード（Assembly-CSharp-Editor）を直接参照できないので、名前で呼ぶ。
    /// </summary>
    public class BuildingKitTests
    {
        static string[] Run(string method)
        {
            var type = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("PixelCity.EditorTools.BuildingKitCheck")).FirstOrDefault(t => t != null);
            Assert.That(type, Is.Not.Null, "BuildingKitCheck が見つからない");
            var m = type.GetMethod(method); Assert.That(m, Is.Not.Null, "BuildingKitCheck." + method + " が見つからない");
            return (string[])m.Invoke(null, null);
        }

        static void Expect(string[] problems) => Assert.That(problems, Is.Empty, string.Join("\n", problems));

        /// <summary>決定版（商店・カフェ・住宅・モダンな家。2026-12-18 にモダンな家 M2 を足した）の、保存してある形が、今の仕組みと決まりの数字で作り直した形と同じ。</summary>
        [Test] public void DecidedBuildings_SavedShapesMatchRules() => Expect(Run("Shapes"));

        /// <summary>決定版の部品は、人が決めた位置でも、自動で選んだ位置でも、取り付けの点検にかからない。</summary>
        [Test] public void DecidedBuildings_PartsPassPlacementCheck() => Expect(Run("Parts"));

        /// <summary>決まりの数字は、全部、決まりの文書の行とつながっている。</summary>
        [Test] public void BuildingRules_EveryNumberHasDocumentRow() => Expect(Run("Rows"));

        /// <summary>2026-12-23（街へ広げる その2）：部品をまとめた版の三角形（位置・向き・色・つや・影）が、まとめる前の建物と同じ。</summary>
        [Test] public void MergedBuildings_MatchSource() => Expect(Run("Merged"));
    }
}
