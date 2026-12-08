using UnityEngine;

namespace PixelCity.LookTest
{
    /// <summary>
    /// 2026-12-09 塊F：水面の絵を、ゆっくりずらす（標準の素材のまま、マテリアルの絵の位置 _BaseMap の offset を動かすだけ。自作シェーダーは使わない）。
    /// 再生中だけ動く。撮影の道具からは SetTime で、決まった時刻の位置にできる。
    /// </summary>
    [ExecuteAlways]
    public class WaterScroll : MonoBehaviour
    {
        public Material[] materials = new Material[0];
        [Tooltip("1秒あたりにずらす量（絵の幅に対する割合）")] public Vector2 speed = new Vector2(0.012f, 0.004f);
        Vector2[] _base;

        void OnEnable() { Save(); }
        void Save() { _base = new Vector2[materials.Length]; for (int i = 0; i < materials.Length; i++) if (materials[i] != null) _base[i] = materials[i].GetTextureOffset("_BaseMap"); }
        void OnDisable() { SetTime(0f); }

        public void SetTime(float t)
        {
            if (_base == null || _base.Length != materials.Length) Save();
            for (int i = 0; i < materials.Length; i++)
                if (materials[i] != null) materials[i].SetTextureOffset("_BaseMap", _base[i] + speed * t * (i % 2 == 0 ? 1f : -0.6f));
        }

        void Update() { if (Application.isPlaying) SetTime(Time.time); }
    }
}
