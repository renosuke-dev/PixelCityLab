using UnityEngine;

namespace PixelCity.LookTest
{
    /// <summary>
    /// 2026-12-12 AIの形の試し（キャラ1人）：3D から撮った走りのコマを、今の人物の板（PersonBillboard）で送る。比べるためだけ（試験用のシーン Sample4_Town だけで使う）。
    /// - 絵：4つの向き×frames コマを横1列に並べた1枚（前 0〜9・後ろ 10〜19・左向き 20〜29・右向き 30〜39。1コマ 128ドット）。
    /// - 板の仕組みは変えない：コマごとに、PersonBillboard の cellIndex（前・後ろ・左向き・右向きのマスの番号）を書き換えるだけ。
    /// - 再生中：1回り cycleSeconds（Running の 0.633秒）を frames に等しく分けて送る。編集中：editFrame のコマを見せる（撮影のスクリプトが使う）。
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(PersonBillboard))]
    public class RunFramesBoard : MonoBehaviour
    {
        [Min(1)] public int frames = 10;
        [Tooltip("1回りの長さ（秒）")] public float cycleSeconds = 0.6333f;
        [Tooltip("編集中に見せるコマ（0から）")] public int editFrame;

        public int CurrentFrame { get; private set; }
        PersonBillboard _pb;

        void OnEnable() { if (!Application.isPlaying) SetFrame(editFrame); }
        void OnValidate() { if (!Application.isPlaying && isActiveAndEnabled) SetFrame(editFrame); }

        void Update()
        {
            if (!Application.isPlaying) return;
            int f = Mathf.FloorToInt(Time.time / (cycleSeconds / frames)) % frames;
            if (f != CurrentFrame) SetFrame(f);
        }

        public void SetFrame(int f)
        {
            if (_pb == null) _pb = GetComponent<PersonBillboard>();
            if (_pb == null) return;
            f = ((f % frames) + frames) % frames;
            CurrentFrame = f;
            _pb.cells = frames * 4;
            var idx = new Vector4(f, frames + f, 2 * frames + f, 3 * frames + f);
            if (_pb.cellIndex != idx) _pb.cellIndex = idx;
        }
    }
}
