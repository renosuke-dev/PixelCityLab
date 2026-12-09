using UnityEngine;

namespace PixelCity
{
    /// <summary>
    /// 2026-12-10（指示：海抜から作る地形 塊D）：寄せて返す波の白い帯。海岸線に沿った細い板（帯）を、沖の向きに前後させ、
    /// 岸へ寄せるほど濃く、返すほどうすくする（`_BaseColor` のアルファを MaterialPropertyBlock で）。帯の絵は、岸に沿って、ゆっくり送る。
    /// 位置は、絵の1ドット（1/128 マス）にそろえる。編集中（再生していない時）は動かさない。撮影の6コマは Step で進める。
    /// </summary>
    [ExecuteAlways]
    public class SeaWaves : MonoBehaviour
    {
        [System.Serializable] public struct Band { public Renderer renderer; public float phase; public float reach; }
        public Band[] bands = new Band[0];
        public Vector3 offshore = new Vector3(-0.7071f, 0f, -0.7071f); // 沖の向き
        public float period = 6f;
        public float time;
        static readonly int Color_ = Shader.PropertyToID("_BaseColor"), ST = Shader.PropertyToID("_BaseMap_ST");
        MaterialPropertyBlock _mpb;

        void OnEnable() => Apply();
        void Update() { if (Application.isPlaying) { time += Time.deltaTime; Apply(); } }
        public void Step(float dt) { time += dt; Apply(); }

        public void Apply()
        {
            _mpb ??= new MaterialPropertyBlock();
            foreach (var b in bands)
            {
                if (b.renderer == null) continue;
                // 0 → 1：沖から岸へ寄せる（ゆっくり）、1 → 0：返す（速く）
                float ph = Mathf.Repeat(time / period + b.phase, 1f);
                float k = ph < 0.65f ? Mathf.SmoothStep(0f, 1f, ph / 0.65f) : Mathf.SmoothStep(1f, 0f, (ph - 0.65f) / 0.35f);
                var pos = -offshore * (b.reach * k);
                pos.x = Mathf.Round(pos.x * 128f) / 128f; pos.z = Mathf.Round(pos.z * 128f) / 128f;
                b.renderer.transform.localPosition = pos;
                float a = Mathf.Lerp(0.25f, 0.95f, k) * (ph < 0.65f ? 1f : Mathf.Lerp(1f, 0.4f, (ph - 0.65f) / 0.35f));
                b.renderer.GetPropertyBlock(_mpb);
                _mpb.SetColor(Color_, new Color(1f, 1f, 1f, a));
                float u = Mathf.Round(time * 0.05f * 128f) / 128f;
                _mpb.SetVector(ST, new Vector4(1f, 1f, u, 0f));
                b.renderer.SetPropertyBlock(_mpb);
            }
        }
    }
}
