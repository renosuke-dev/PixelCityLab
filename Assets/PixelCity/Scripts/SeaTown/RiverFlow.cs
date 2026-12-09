using UnityEngine;

namespace PixelCity
{
    /// <summary>
    /// 2026-12-10（指示：海抜から作る地形 塊C）：川の水面の絵を、下流へ送る。標準の素材（URP Lit）の `_BaseMap_ST` の位置を、
    /// 水面の区間ごとの物（Renderer）に MaterialPropertyBlock で入れる（素材のアセットは書き換えない）。自作シェーダーは使わない。
    /// - 水面のメッシュは、UV の v が「川に沿った距離」（絵の繰り返しの単位）。v が増える向きが下流なので、位置を減らすと、絵が下流へ動く。
    /// - 区間ごとに速さが違う（細い所と段の前後は速く、広い所は遅く）。区間のつなぎ目は、段の白い水と、橋の下に置く。
    /// - ドットがにじまないよう、送る量は、絵の1ドット（1/dots）の倍数に丸める（時間は小数で数え、使う時に丸める）。
    /// - 流れていく落ち葉：小さな板を、川の中心の線に沿った道筋の上で動かす（数は少なく）。
    /// - 編集中（再生していない時）は動かさない。撮影の6コマは Step で進める。
    /// </summary>
    [ExecuteAlways]
    public class RiverFlow : MonoBehaviour
    {
        [System.Serializable] public struct Part { public Renderer renderer; [Tooltip("流れの速さ（絵の繰り返し／秒）")] public float speed; }
        public Part[] parts = new Part[0];
        [Tooltip("絵の1繰り返しのドット数（送る量を、この1ドットの倍数に丸める）")] public int dots = 128;
        public float time;
        [Header("流れていく落ち葉")]
        public Transform[] leaves = new Transform[0];
        public Vector3[] path = new Vector3[0];   // 川の中心の線の点（下流へ）
        public float[] pathS = new float[0];      // その点までの距離（マス）
        public float[] leafSide = new float[0];   // 中心からの横のずれ（マス。下流へ向いて左が正）
        public float[] leafStart = new float[0];  // 始めの距離（マス）
        public float leafSpeed = 0.25f;           // マス／秒

        static readonly int ST = Shader.PropertyToID("_BaseMap_ST");
        MaterialPropertyBlock _mpb;

        void OnEnable() => Apply();
        void Update() { if (Application.isPlaying) { time += Time.deltaTime; Apply(); } }

        /// <summary>撮影用：dt 秒だけ進めて、すぐ反映する。</summary>
        public void Step(float dt) { time += dt; Apply(); }

        public void Apply()
        {
            _mpb ??= new MaterialPropertyBlock();
            foreach (var p in parts)
            {
                if (p.renderer == null) continue;
                float v = -time * p.speed; v = Mathf.Round(v * dots) / dots; v -= Mathf.Floor(v);
                p.renderer.GetPropertyBlock(_mpb);
                _mpb.SetVector(ST, new Vector4(1f, 1f, 0f, v));
                p.renderer.SetPropertyBlock(_mpb);
            }
            if (path.Length < 2 || leaves.Length == 0) return;
            float L = pathS[pathS.Length - 1];
            for (int i = 0; i < leaves.Length && i < leafStart.Length; i++)
            {
                if (leaves[i] == null) continue;
                float s = Mathf.Repeat(leafStart[i] + time * leafSpeed, L);
                int k = 1; while (k < path.Length - 1 && pathS[k] < s) k++;
                float t = Mathf.InverseLerp(pathS[k - 1], pathS[k], s);
                var a = path[k - 1]; var b = path[k]; var d = (b - a); d.y = 0; d.Normalize();
                var left = new Vector3(-d.z, 0f, d.x);
                var pos = Vector3.Lerp(a, b, t) + left * (i < leafSide.Length ? leafSide[i] : 0f);
                // 位置も、絵の1ドット（1/128 マス）にそろえる
                pos.x = Mathf.Round(pos.x * 128f) / 128f; pos.z = Mathf.Round(pos.z * 128f) / 128f;
                leaves[i].position = pos;
                leaves[i].rotation = Quaternion.Euler(0f, i * 47f + time * 8f * ((i & 1) == 0 ? 1 : -1), 0f);
            }
        }
    }
}
