using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;

namespace PixelCity.EditorTools
{
    /// <summary>決まりの文書（Docs/決まり_建物の作り.md）の、どの行の数字か。section：「2-1」など。1つの数字が、建物の種類ごとに別の行に出るときは、複数付ける。文書にない数字は section を「なし」にする。</summary>
    [AttributeUsage(AttributeTargets.Field, AllowMultiple = true)]
    public sealed class RuleRowAttribute : Attribute
    {
        public readonly string section, row, item;
        public RuleRowAttribute(string section, string row, string item) { this.section = section; this.row = row; this.item = item; }
    }

    /// <summary>
    /// 2026-12-18 建物の作りの仕組み：決まりの数字。ここが、コードの中の、ただ1つの置き場所（正は Docs/決まり_建物の作り.md。本人の決定が変わったら、文書とここを直す）。
    /// - 単位はドット（1ドット＝1/128マス＝3.125cm）。「出」は、壁の面から前へ出る長さ。
    /// - 既定の値＝共通（文書の 2-1）。建物の種類ごとの組（BrickShop＝2-2、WoodHouse＝2-3）は、その種類の数字だけを足す。新しい種類は、組を1つ足す。
    /// - 建物1棟だけの例外は、With で写しを作って変える（組は変えない）。
    /// - 部品そのものの大きさ（軒どい 8×7、室外機の配管 24 など）は、部品の辞書（BuildingParts）にある。
    /// </summary>
    public sealed class BuildingRules
    {
        public const float Dot = 1f / PixelAssetUtil.DotsPerUnit;

        public string kind, section;

        // ---- 2-1 共通 ----
        [RuleRow("2-1", "窓（W4）", "ガラスの面（壁から奥へ）")] public float glassRecess = 6;
        [RuleRow("2-1", "窓（W4）", "枠の前の面（壁から奥へ）")] public float frameFront = 1;
        [RuleRow("2-1", "窓（W4）", "枠の厚み")] public float frameThickness = 3;
        [RuleRow("2-1", "窓（W4）", "ガラスの絵の平均の明るさ（145〜150）")] public float glassLum = 147;
        [RuleRow("2-1", "明るい縁", "見せたい明るい縁は、面からこの値以内（点検に使う）")] public float brightEdge = 1;
        // 2026-12-18 帯 B2：階の境の帯の高さは、共通の行から、種類ごとの数字へ（レンガの店 10、今の見た目の家 6、モダンな家は付けない）。出は共通の 4
        [RuleRow("2-1", "階の境の帯", "高さ（種類ごと。レンガの店 10、今の見た目の家 6、モダンな家 0）"), RuleRow("2-3", "帯（B2）", "階の境の帯の高さ")] public float beltH;
        [RuleRow("2-1", "階の境の帯", "出"), RuleRow("2-3", "帯（B2）", "階の境の帯の出")] public float beltP = 4;
        [RuleRow("2-1", "足元", "基礎の出"), RuleRow("2-5", "足元", "石の基礎の出")] public float foundationP = 6;
        [RuleRow("2-1", "足元", "腰の石の帯の高さ")] public float plinthH = 12;
        [RuleRow("2-1", "足元", "腰の石の帯の出")] public float plinthP = 4;
        [RuleRow("2-1", "部品", "雨水の管（角から）")] public float rainFromCorner = 25;
        [RuleRow("2-1", "部品", "入口の灯り（扉の上の端より、少し上）")] public float lampAboveDoor = 2.25f;
        [RuleRow("2-1", "絵", "1個1色の、色の段の数")] public int tones = 4;
        [RuleRow("2-1", "絵", "継ぎ目・くぼみの線（いちばん暗い色×）")] public float jointDark = 0.7f;
        [RuleRow("2-1", "絵", "上の明るい列（何個に1個）")] public int hiEvery = 3;
        [RuleRow("2-1", "絵", "上の明るい列の強さ")] public float hiMix = 0.5f;

        // ---- 角・入口（種類ごとに違う） ----
        [RuleRow("2-2", "角", "石の柱の幅"), RuleRow("2-3", "角（K1）", "板の幅")] public float cornerW;
        [RuleRow("2-2", "角", "石の柱の出"), RuleRow("2-3", "角（K1）", "板の出")] public float cornerP;
        [RuleRow("2-2", "入口", "へこみ"), RuleRow("2-3", "玄関（G2）", "へこみ"), RuleRow("2-5", "窓・玄関", "玄関（G2）のへこみ")] public float doorRecess;
        [RuleRow("2-3", "玄関（G2）", "扉の枠の幅（前の面・厚み・色は、窓の枠と同じ。0 なら、枠を付けない）"), RuleRow("2-5", "窓・玄関", "玄関（G2）の扉の枠の幅")] public float doorFrameW;

        // ---- 2-2 レンガの店（陸屋根） ----
        [RuleRow("2-2", "屋根の縁（陸屋根）", "軒の帯の出")] public float corniceP;
        [RuleRow("2-2", "屋根の縁（陸屋根）", "軒の帯の高さ")] public float corniceH;
        [RuleRow("2-2", "屋根の縁（陸屋根）", "笠木の出")] public float copingP;
        [RuleRow("2-2", "屋根の縁（陸屋根）", "笠木の厚み")] public float copingH;
        [RuleRow("2-2", "屋根の上", "立ち上がりの高さ")] public float parapetH;
        [RuleRow("2-2", "屋根の上", "立ち上がりの厚み")] public float parapetT;
        [RuleRow("2-2", "屋根の上", "屋上の床を下げる（屋上に置く物も、同じだけ下げる）")] public float roofDrop;
        [RuleRow("2-2", "屋根の上", "屋上の箱の空き（笠木の内側の端から）")] public float roofBoxGap;
        [RuleRow("2-2", "布の日よけ", "厚み")] public float awningT;
        [RuleRow("2-2", "布の日よけ", "端（壁の端から）")] public float awningEnd;
        [RuleRow("2-2", "布の日よけ", "端（同じ面のその側に、雨水の管を通すとき）")] public float awningEndPipe;
        [RuleRow("2-2", "看板", "壁から離す長さ")] public float signOff;
        [RuleRow("2-2", "そのほか", "テラスの端（基礎の出より内へ）")] public float terraceInset;

        // ---- 2-3 住宅（切妻） ----
        [RuleRow("2-3", "屋根の縁（切妻）", "軒の出"), RuleRow("2-5", "屋根の縁", "軒の出")] public float eaveOut;
        [RuleRow("2-3", "屋根の縁（切妻）", "鼻隠しの高さ"), RuleRow("2-5", "屋根の縁", "鼻隠しの高さ")] public float fasciaH;
        [RuleRow("2-3", "屋根の縁（切妻）", "鼻隠しの厚み"), RuleRow("2-5", "屋根の縁", "鼻隠しの厚み")] public float fasciaT;
        [RuleRow("2-3", "屋根の縁（切妻）", "けらばの出"), RuleRow("2-5", "屋根の縁", "けらばの出")] public float vergeOut;
        [RuleRow("2-3", "屋根の縁（切妻）", "破風の板の幅（屋根の面に直角）"), RuleRow("2-5", "屋根の縁", "破風の板の幅（屋根の面に直角）")] public float bargeW;
        [RuleRow("2-3", "屋根の縁（切妻）", "破風の板の厚み"), RuleRow("2-5", "屋根の縁", "破風の板の厚み")] public float bargeT;
        [RuleRow("2-3", "帯（B2）", "妻の三角の下の帯の高さ")] public float gableBandH;
        [RuleRow("2-3", "帯（B2）", "妻の三角の下の帯の出")] public float gableBandP;
        [RuleRow("2-3", "屋根の上", "煙突の笠石の出"), RuleRow("2-5", "屋根の上", "石の煙突の笠の出")] public float chimneyCapP;
        [RuleRow("2-3", "屋根の上", "煙突の笠石の厚み"), RuleRow("2-5", "屋根の上", "石の煙突の笠の厚み")] public float chimneyCapH;
        [RuleRow("2-3", "角（K1）", "色（縁材と同じ1色）"), RuleRow("2-3", "壁", "縁材の色"), RuleRow("2-5", "色", "軒の板の色")] public uint trimRgb;
        [RuleRow("2-3", "玄関（G2）", "扉の枠の色（窓の枠と同じ）"), RuleRow("2-5", "色", "窓・扉の枠の色")] public uint frameRgb;

        // ---- 文書にない数字（★ Claude Code が決めた物。3棟で使っている） ----
        [RuleRow("なし", "看板", "板の厚み")] public float signT;
        [RuleRow("なし", "軒どい", "下の端（鼻隠しの上の端から下へ）")] public float gutterBelowFascia;
        [RuleRow("なし", "軒どい", "雨水の集水器の上の端（軒どいの下の端から下へ）")] public float rainBelowGutter;

        // ---- 2-4 モダンな家（M2。2026-12-18 本人が選んだ。文書の 2-4 の表） ----
        [RuleRow("2-4", "屋根の縁", "高さ")] public float edgeH;
        [RuleRow("2-4", "屋根の縁", "屋上の床から上へ出る分")] public float edgeAbove;
        [RuleRow("2-4", "屋根の縁", "上の面の幅（外の端から内へ）")] public float edgeW;
        [RuleRow("2-4", "屋根の縁", "出（人が出る屋上）")] public float edgeOut;
        [RuleRow("2-4", "屋根の縁", "出（いちばん上の屋根）")] public float topOut;
        [RuleRow("2-4", "玄関", "庇の出（屋根の縁を前へ延ばす）")] public float canopyOut;
        [RuleRow("2-4", "屋根の上", "手すりの高さ（屋上の床から）")] public float railH;
        [RuleRow("2-4", "足元", "基礎の高さ")] public float footH;

        // ---- 2-5 ログハウス（L1。2026-12-18 本人が選んだ。文書の 2-5 の表。数字は、Meshy の見本を測った物★） ----
        [RuleRow("2-5", "丸太（L1）", "1段の高さ（丸太の太さ）")] public float logCourse;
        [RuleRow("2-5", "丸太（L1）", "谷の深さ（山の面から奥へ）")] public float logRelief;
        [RuleRow("2-5", "角", "丸太の突き出し（となりの壁の面から）")] public float logEnd;
        [RuleRow("2-5", "丸太（L1）", "妻の壁の段のずれ（側面の段から上へ。半段）")] public float logPhase;
        [RuleRow("2-5", "ポーチ", "奥行き（壁の面から床の前の端まで）")] public float porchDepth;
        [RuleRow("2-5", "ポーチ", "床の高さ")] public float porchFloorH;
        [RuleRow("2-5", "ポーチ", "片流れの屋根の出（壁の面から）")] public float porchRoofOut;
        // 2026-12-18（陸上競技場その1 の小さい作業）：屋根の板の色 R2（本人が選んだ。今の色と見本の色の、中ほど）。1枚1色・4段の4色（ポーチの屋根も同じ）
        [RuleRow("2-5", "屋根の上", "屋根の板の色 1（R2。中心の色）")] public uint roofRgb;
        [RuleRow("2-5", "屋根の上", "屋根の板の色 2（R2。×0.91）")] public uint roofRgb2;
        [RuleRow("2-5", "屋根の上", "屋根の板の色 3（R2。×1.08）")] public uint roofRgb3;
        [RuleRow("2-5", "屋根の上", "屋根の板の色 4（R2。×0.87）")] public uint roofRgb4;

        /// <summary>レンガの店（商店・カフェ。陸屋根）。文書の 2-2。</summary>
        public static readonly BuildingRules BrickShop = new BuildingRules
        {
            kind = "レンガの店", section = "2-2", beltH = 10,
            cornerW = 12, cornerP = 3, doorRecess = 24,
            corniceP = 12, corniceH = 12, copingP = 6, copingH = 8, parapetH = 20, parapetT = 12, roofDrop = 8, roofBoxGap = 4,
            awningT = 3, awningEnd = 16, awningEndPipe = 40, signOff = 4, signT = 3, terraceInset = 1,
        };

        /// <summary>住宅（今の見た目の家。板張り・切妻）。文書の 2-3。角の板は K1、玄関は G2（2026-12-17 本人の決定）。帯は B2（高さ 6。2026-12-18 本人の決定）。</summary>
        public static readonly BuildingRules WoodHouse = new BuildingRules
        {
            kind = "住宅（今の見た目の家）", section = "2-3", beltH = 6,
            cornerW = 6, cornerP = 2, doorRecess = 8, doorFrameW = 2, trimRgb = 0xE0CEAE, frameRgb = 0xE5DBC4,
            eaveOut = 16, fasciaH = 12, fasciaT = 3, vergeOut = 16, bargeW = 12, bargeT = 4, gableBandH = 6, gableBandP = 4, chimneyCapP = 6, chimneyCapH = 8,
            gutterBelowFascia = 10, rainBelowGutter = 8,
        };

        /// <summary>
        /// モダンな家（M2。白と黒・平らな屋根・大きな窓。2026-12-18 本人が選んだ）。文書の 2-4。窓（W4）の数字は共通のまま。
        /// 共通から変えた所：階の境の帯なし、石の帯なし、基礎の出 6→3。絵の段は共通の 4。frameRgb は窓・扉の枠と屋根の縁の黒、trimRgb は使わない。
        /// </summary>
        public static readonly BuildingRules ModernHouse = new BuildingRules
        {
            kind = "モダンな家（M2）", section = "2-4",
            beltH = 0, beltP = 0, plinthH = 0, plinthP = 0, foundationP = 3, footH = 8, doorRecess = 8, doorFrameW = 2, frameRgb = 0x2E3135,
            edgeH = 6, edgeAbove = 4, edgeW = 8, edgeOut = 6, topOut = 12, canopyOut = 28, railH = 36,
        };

        /// <summary>
        /// ログハウス（L1。山や森の近く。2026-12-18 本人が選んだ。文書の 2-5）。数字は、Meshy の見本を、扉の高さを住宅の扉（64）にそろえて測った物（報告の表）。屋根の色は R2（2026-12-18 本人が選んだ。roofRgb〜roofRgb4。決定版 LogHouse_Kit と比べる版 LogHouse_R2 が使う）。
        /// 共通から変えた所：階の境の帯・石の帯・角の板なし（角は丸太の突き出しが受け持つ）、基礎の出 6→2（見本は 1〜2）。窓（W4）と玄関（G2）の数字は、そのまま。
        /// 「壁の面」は、丸太の山の面（いちばん外）。窓の枠の前の面・ガラス・扉のへこみ・部品は、この面から測る。
        /// </summary>
        public static readonly BuildingRules LogHouse = new BuildingRules
        {
            kind = "ログハウス（L1）", section = "2-5",
            beltH = 0, beltP = 0, plinthH = 0, plinthP = 0, foundationP = 2, doorRecess = 8, doorFrameW = 2, frameRgb = 0x453221, trimRgb = 0x4A3628,
            eaveOut = 20, fasciaH = 8, fasciaT = 3, vergeOut = 22, bargeW = 10, bargeT = 3, chimneyCapP = 2, chimneyCapH = 6,
            logCourse = 8, logRelief = 2, logEnd = 9, logPhase = 4, porchDepth = 58, porchFloorH = 14, porchRoofOut = 76,
            roofRgb = 0x44372E, roofRgb2 = 0x3E322A, roofRgb3 = 0x493B32, roofRgb4 = 0x3B3028,
        };

        public static readonly BuildingRules[] Kinds = { BrickShop, WoodHouse, ModernHouse, LogHouse };

        /// <summary>1棟だけの例外：写しを作って、数字を変える（元の組は変わらない）。</summary>
        public BuildingRules With(Action<BuildingRules> change) { var r = (BuildingRules)MemberwiseClone(); change(r); return r; }

        /// <summary>文書の行と、コードの数字の対応表（Markdown）。</summary>
        public static string Table()
        {
            var rows = new List<string> { "| 文書の行 | 中身 | コードの名前 | 数字 |", "| --- | --- | --- | --- |" };
            var fields = typeof(BuildingRules).GetFields(BindingFlags.Public | BindingFlags.Instance).SelectMany(f => f.GetCustomAttributes<RuleRowAttribute>().Select(a => (f, a))).ToList();
            foreach (var sec in new[] { "2-1", "2-2", "2-3", "2-4", "2-5", "なし" })
                foreach (var (f, a) in fields.Where(x => x.a.section == sec))
                {
                    var r = Kinds.FirstOrDefault(k => k.section == sec) ?? Kinds.FirstOrDefault(k => Convert.ToDouble(f.GetValue(k)) != 0) ?? BrickShop;
                    object v = f.GetValue(r);
                    rows.Add($"| {sec} {a.row} | {a.item} | `{f.Name}` | {(v is uint c ? "#" + c.ToString("X6") : Convert.ToString(v, CultureInfo.InvariantCulture))} |");
                }
            return string.Join("\n", rows);
        }
    }
}
