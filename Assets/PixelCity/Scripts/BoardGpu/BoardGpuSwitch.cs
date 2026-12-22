using UnityEngine;
using UnityEngine.InputSystem;

namespace PixelCity.BoardGpu
{
    /// <summary>試作の切り替え（9キー。起動の引数 -boardGpu on／off）。左下に今の状態を出す。</summary>
    public class BoardGpuSwitch : MonoBehaviour
    {
        public bool startOn = true;
        public bool showLabel = true;

        void Start()
        {
            bool on = startOn;
            var args = System.Environment.GetCommandLineArgs(); int i = System.Array.IndexOf(args, "-boardGpu");
            if (i >= 0 && i + 1 < args.Length) on = args[i + 1] == "on";
            PixelBillboardsGpu.SetOn(on);
        }

        void Update()
        {
            var kb = Keyboard.current; if (kb == null) return;
            if (kb.digit9Key.wasPressedThisFrame) PixelBillboardsGpu.SetOn(!PixelBillboardsGpu.On);
        }

        void OnGUI()
        {
            if (!showLabel || !Application.isPlaying) return;
            ScreenLabel.Bottom("板の計算", ScreenLabel.BoardGpu, 900, $"板の計算：{(PixelBillboardsGpu.On ? "GPU" : "CPU")}（9）");
        }
    }
}
