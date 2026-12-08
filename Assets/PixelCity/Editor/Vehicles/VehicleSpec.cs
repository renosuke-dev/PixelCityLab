using UnityEngine;

namespace PixelCity.EditorTools
{
    public enum VehicleKind { Sedan, Van, Truck, Bus }

    /// <summary>
    /// 車の設定値（2026-12-08 まとめ作業 塊C）。VehicleBuilder がこの値から形を作る。原点は車の中心の地面、前は +Z（向き yaw が進む向き）。
    /// 寸法はマス（1マス＝4m＝128ドット）。4ドットの倍数を基本にする（タイヤの半径などは、見た目に合わせた2ドット単位を許す）。
    /// 形：車体（下の箱）、客室（窓のある上の部分。前と後ろは斜め）、窓（客室の面の中に、柱を残してガラス）、タイヤとホイール、
    /// 前のライト・後ろのライト・格子（前の面の部品）、ナンバーの板、バンパー、ドアの継ぎ目の線、ミラー。
    /// 2026-12-08 塊C：車体の四隅と上の縁、屋根と窓のつなぎ目を丸め、屋根にわずかな丸みを付けた（VehicleShapes）。タイヤは16角。
    /// </summary>
    [CreateAssetMenu(menuName = "PixelCity/Vehicle Spec", fileName = "Vehicle_Spec")]
    public class VehicleSpec : ScriptableObject
    {
        public VehicleKind kind = VehicleKind.Sedan;
        [Tooltip("幅（X）・高さ（Y）・長さ（Z）")] public Vector3 size = new Vector3(0.4375f, 0.375f, 1.125f);
        [Tooltip("車体（下の箱）の下端と上端の高さ")] public Vector2 body = new Vector2(0.046875f, 0.1875f);
        [Tooltip("客室の下の面の前後の端（Z）。前の端は窓の下（ボンネットの終わり）")] public Vector2 cabinBottom = new Vector2(-0.34375f, 0.21875f);
        [Tooltip("客室の屋根の前後の端（Z）")] public Vector2 cabinTop = new Vector2(-0.25f, 0.0625f);
        [Tooltip("客室の幅（下、屋根）の半分")] public Vector2 cabinHalfWidth = new Vector2(0.203125f, 0.1796875f);
        [Tooltip("タイヤの半径・幅、前後のタイヤの間（軸距）")] public Vector3 wheel = new Vector3(0.078125f, 0.046875f, 0.6875f);
        [Tooltip("窓の上と下の縁の太さ（客室の面の上端・下端から）、柱の太さ")] public Vector3 windowFrame = new Vector3(0.015625f, 0.0234375f, 0.0234375f);
        [Tooltip("横の窓を分ける柱の位置（客室の中での前後の割合 0〜1。空なら分けない）")] public float[] sidePillars = { 0.45f };
        [Tooltip("バン・バス：横の窓を前のドアだけにする（後ろは窓のない板）")] public bool panelSides;
        [Tooltip("トラック：荷台の箱（Z の後ろの端・前の端、上の高さ）")] public Vector3 cargo = Vector3.zero;
        [Tooltip("車体の色、帯の色（バン・バス）、客室の色（2色の車。空なら車体の色）")] public Color bodyColor = new Color32(0xB8, 0x3A, 0x32, 0xFF);
        public Color stripeColor = new Color32(0x4A, 0x7A, 0x5A, 0xFF);
        public bool stripe;
        public Color cabinColor = Color.clear;
        public Color cargoColor = new Color32(0xC4, 0xC6, 0xC8, 0xFF);
        [Tooltip("バス：左の横（−X）の前の乗り口（Z の中心、幅）")] public Vector2 door = Vector2.zero;

        // 2026-12-08 重さの対策と作り込みの見本 塊C：形をなめらかにする値（マス）
        [Tooltip("上から見た車体の四隅の丸みの半径")] public float cornerRadius = 6f / 128f;
        [Tooltip("車体の上の縁（ボンネットの先、フェンダーの上）の丸みの半径")] public float edgeRadius = 4f / 128f;
        [Tooltip("屋根のまん中を持ち上げる量（屋根のわずかな丸み）。屋根と窓のつなぎ目の丸みの半径は windowFrame.x（窓の上の縁の太さ）")] public float roofCrown = 2f / 128f;
        [Tooltip("タイヤの角の数")] public int tireSides = 16;
        // 2026-12-08 見た目の上限テスト2 A-4：丸めの段の数（既定は塊C の形と同じ。ドット絵の車 Car01_Pixel だけ減らす）
        [Tooltip("上から見た四隅の丸みを、いくつの面に分けるか")] public int cornerSteps = 3;
        [Tooltip("上の縁の丸み（ボンネットの先、フェンダーの上、屋根と窓のつなぎ目）を、いくつの面に分けるか")] public int edgeSteps = 2;

        // 2026-12-08 塊D：作り込みの見本（Car01_Detail だけ ON）
        [Tooltip("ON：塗装・ガラス・タイヤ・ホイール・ライト・格子・ナンバーに作り込んだ絵を使い、タイヤまわりの暗い縁、窓のゴムの縁、ドアの取っ手、ボンネットとトランクの継ぎ目、横の線を足す")] public bool detail;
    }
}
