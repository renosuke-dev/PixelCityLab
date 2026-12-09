using UnityEngine;

namespace PixelCity
{
    /// <summary>
    /// 2026-12-09 人物と車の直し 塊G：高低差のある街の候補のシーンに置く印。これがあるシーンでは、街の暮らしの住民と車を、道の高さ（Behavior/Core/TownHeights.Road）に置き、
    /// 車は坂の傾きに合わせて傾ける（TownLifeDriver が使う）。置いていないシーン（標準の街など）は、高さ 0 のまま。
    /// </summary>
    [ExecuteAlways]
    public class TownHeightField : MonoBehaviour
    {
        static PixelCity.Behavior.TownHeights s_h;
        [Tooltip("交差点（x, z, 半径）。高さの決まりで、交差点の中の坂をゆるめるのに使う（HeightsG が書く）")] public Vector3[] junctions = new Vector3[0];

        void OnEnable()
        {
            s_h = new PixelCity.Behavior.TownHeights();
            foreach (var j in junctions) s_h.Junctions.Add((new PixelCity.Behavior.Vec2(j.x, j.y), j.z));
        }
        void OnDisable() { s_h = null; }

        /// <summary>道の高さ（印がなければ 0）。</summary>
        public static float Road(double x, double z) => s_h == null ? 0f : (float)s_h.Road(x, z);

        /// <summary>車の向き：進む向き forward のまま、坂の前後の傾き（ピッチ）と左右の傾き（ロール）を付ける。印がなければ水平。</summary>
        public static Quaternion CarRotation(Vector3 pos, Vector3 forward)
        {
            forward.y = 0f; if (forward.sqrMagnitude < 1e-8f) forward = Vector3.forward; forward.Normalize();
            var look = Quaternion.LookRotation(forward, Vector3.up);
            if (s_h == null) return look;
            var right = Vector3.Cross(Vector3.up, forward);
            float pitch = Mathf.Atan2(Road(pos.x + forward.x * 0.5f, pos.z + forward.z * 0.5f) - Road(pos.x - forward.x * 0.5f, pos.z - forward.z * 0.5f), 1f) * Mathf.Rad2Deg;
            float roll = Mathf.Atan2(Road(pos.x + right.x * 0.2f, pos.z + right.z * 0.2f) - Road(pos.x - right.x * 0.2f, pos.z - right.z * 0.2f), 0.4f) * Mathf.Rad2Deg;
            return look * Quaternion.Euler(-pitch, 0f, roll);
        }
    }
}
