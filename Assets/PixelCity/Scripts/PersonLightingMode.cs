using UnityEngine;

namespace PixelCity
{
    /// <summary>
    /// シーンの人物の光の受け方（2026-12-09 塊A）。このシーンが開いている間、PersonBillboard.Mode をこの値にする（無効にすると「今まで」に戻す）。
    /// 置いていないシーン（GraphicsLab、前の標準の街など）は「今まで」のまま。
    /// p3From・p3To：P3 の素材（発光を足した複製。アセット M_Person_*_P3）。シーンから参照しておくと、ビルドにも入る（実行中に作る複製は、ビルドで発光と切り抜きの組み合わせが抜けるため）。
    /// </summary>
    [ExecuteAlways]
    [DefaultExecutionOrder(-100)]
    public class PersonLightingMode : MonoBehaviour
    {
        public PersonLighting mode = PersonLighting.今まで;
        [Tooltip("P3 の下限の強さ（絵の色×地平の環境光×この値を、発光で足す）")] public float floor = 0.6f;
        public Material[] p3From = new Material[0], p3To = new Material[0];

        void OnEnable() => Apply();
        void OnValidate() { if (isActiveAndEnabled) Apply(); }
        void OnDisable() { PersonBillboard.Mode = PersonLighting.今まで; }

        public void Apply()
        {
            PersonBillboard.Mode = mode; PersonBillboard.Floor = floor;
            for (int i = 0; i < p3From.Length && i < p3To.Length; i++) PersonBillboard.Register(p3From[i], PersonLighting.P3_カメラ側と下限, p3To[i]);
        }

        public void Set(PersonLighting m) { mode = m; Apply(); }
    }
}
