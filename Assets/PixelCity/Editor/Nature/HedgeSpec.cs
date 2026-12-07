using UnityEngine;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 生け垣の設定値（2026-12-07 Phase 2 塊C）。HedgeBuilder（NatureTreeSetup.BuildHedge）が、植え込み（Shrub01_Spec）の値を写し、
    /// 小さな房の塊（芯）を長さの方向（X）へ直線に並べた樹木の設定値（TreeSpec、名前は「（この設定値の名前の前半）_Spec」）を作り、樹木を作る処理で形にする。
    /// 房は芯ごとに並べる（ClumpLayout.PerCore）。房の板は1枚0.375（48ドット、1マス128ドット）のまま。生け垣は X 方向に伸びる（置くときに回す）。
    /// 2026-12-07：はじめは1つの細長い楕円体の表面に房を散らしたが、上から見ると房が縁に集まって輪のように見えたため、この作りにした。
    /// </summary>
    [CreateAssetMenu(menuName = "PixelCity/Hedge Spec", fileName = "Hedge_Hedge")]
    public class HedgeSpec : ScriptableObject
    {
        [Tooltip("長さ（unit）。2.25＝9m。芯の数は 長さ÷間隔 を切り上げた数")] public float length = 2.25f;
        [Tooltip("芯（房の塊）の間隔（unit）")] public float spacing = 0.28f;
        [Tooltip("芯の半径（長さの方向, 高さ, 奥行き）。房の中心はこの楕円体の内側に並ぶ")] public Vector3 segmentRadii = new Vector3(0.22f, 0.09f, 0.12f);
        [Tooltip("芯の中心の高さ。房の上の端は、ここから房の大きさの約0.4倍上（0.13で見た目の高さ約1.2〜1.4m）")] public float centerHeight = 0.13f;
        [Tooltip("芯1つあたりの房の数（中心の1つを除く）")] [Min(2)] public int clumpsPerSegment = 4;
        [Tooltip("並べ方の乱数の種（芯の位置と大きさのばらつきにも使う）")] public int seed = 11;
    }
}
