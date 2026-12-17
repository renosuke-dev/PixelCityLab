using UnityEngine;

namespace PixelCity.LookTest
{
    /// <summary>
    /// 2026-12-17 AIの形の試し：試験用のシーン（Sample4_Town）だけで使う。止まっている車の車輪を、その場で回す。
    /// 回すのは、今ある部品 VehicleWheels（車が動いた分から回す。標準の街の車と同じ物。変えていない）。ここでは、決めた速さで進んだ距離だけを渡す。車の位置は動かさない。
    /// ★速さは時速20km。車輪の半径 0.37m なら、1秒に約2.4回転（毎秒60コマで、1コマに約14°）。
    /// </summary>
    [RequireComponent(typeof(VehicleWheels))]
    public class Sample4WheelSpin : MonoBehaviour
    {
        [Tooltip("時速（km）。0 で止まる、負で逆")] public float kmPerHour = 20f;
        /// <summary>1m ＝ 0.25 単位（1マス＝4m）。</summary>
        public const float UnitsPerMeter = 0.25f;

        VehicleWheels _wheels;

        void Awake() { _wheels = GetComponent<VehicleWheels>(); }

        void Update() { _wheels.Advance(kmPerHour / 3.6f * UnitsPerMeter * Time.deltaTime, 0f, Time.deltaTime); }
    }
}
