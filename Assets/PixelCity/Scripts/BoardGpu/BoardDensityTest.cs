using System;
using System.Globalization;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PixelCity.BoardGpu
{
    /// <summary>
    /// 2026-12-10 塊C（軽くなった分の使い道。測るだけ）：起動の引数 -boardMul 1.5／2 で、板を使う物（樹木の葉の房・作物の列・生け垣と植え込み・草）を、
    /// 数がその倍率になるように複製する（★元の物のまわり 0.6〜1.4 マスの、決まった乱数の位置。建物や道と重なることがある）。引数がないときは何もしない（標準の見た目は変わらない）。
    /// GPU の計算のときは、複製にも PixelBillboardsGpu が付いていて、複製ごとに板のメッシュを作る。
    /// </summary>
    public static class BoardDensityTest
    {
        public static int Made { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            var args = Environment.GetCommandLineArgs(); int i = Array.IndexOf(args, "-boardMul");
            if (i < 0 || i + 1 >= args.Length) return;
            if (!float.TryParse(args[i + 1], NumberStyles.Float, CultureInfo.InvariantCulture, out float mul) || mul <= 1f) return;
            Multiply(mul);
        }

        public static int Multiply(float mul)
        {
            var boards = Object.FindObjectsByType<PixelBillboards>(FindObjectsInactive.Exclude, FindObjectsSortMode.InstanceID);
            // 複製する単位：板の物を含む、シーンの親のすぐ下の物（樹木なら幹ごと。親がなければ板の物そのもの）
            var units = new System.Collections.Generic.List<GameObject>(); var seen = new System.Collections.Generic.HashSet<GameObject>();
            foreach (var pb in boards) { var t = pb.transform; while (t.parent != null && t.parent.parent != null) t = t.parent; if (seen.Add(t.gameObject)) units.Add(t.gameObject); }
            var src = units;
            var rnd = new System.Random(1234); float extra = mul - 1f; int made = 0;
            foreach (var go in src)
            {
                int copies = Mathf.FloorToInt(extra) + (rnd.NextDouble() < extra - Mathf.Floor(extra) ? 1 : 0);
                if (copies == 0) continue;
                go.SetActive(false); // 複製の OnEnable を、複製の準備のあとにする（GPU の板の子を写さないため）
                for (int k = 0; k < copies; k++)
                {
                    float ang = (float)rnd.NextDouble() * Mathf.PI * 2f, dist = 0.6f + (float)rnd.NextDouble() * 0.8f;
                    var pos = go.transform.position + new Vector3(Mathf.Cos(ang) * dist, 0f, Mathf.Sin(ang) * dist);
                    var c = Object.Instantiate(go, pos, go.transform.rotation, go.transform.parent);
                    foreach (var t in c.GetComponentsInChildren<Transform>(true)) if (t != null && t.name == "板（GPU）") Object.DestroyImmediate(t.gameObject);
                    c.name = go.name + "（複製）";
                    c.SetActive(true); made++;
                }
                go.SetActive(true);
            }
            Made = made;
            Debug.Log($"[PixelCity] -boardMul {mul}：板の物 {boards.Length}（複製の単位 {src.Count}）→ 複製 {made}");
            return made;
        }
    }
}
