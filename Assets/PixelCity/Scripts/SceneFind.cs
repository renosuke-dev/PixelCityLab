using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PixelCity
{
    /// <summary>
    /// 2026-12-11（海辺の町を軽くする 塊B）：Object.FindFirstObjectByType の答えを、再生中だけ覚えておく。
    /// 調べたこと：海辺の町の再生中、校舎の時計・かすみ・設備の光・街灯の光が、毎フレーム（カメラごとにも）FindFirstObjectByType を
    /// 十数回呼び、1回あたり約1.5ms（物が多いため）、合わせてメインスレッドの 10ms 以上を使っていた。
    /// - 見つけた物は、生きていて有効（activeInHierarchy）なうちは、探し直さない（FindFirstObjectByType は、有効な物だけを返すので、同じ答え）。
    /// - 見つからなかったときは、30フレームごとに探し直す（これらの物は、どれもシーンに初めから置かれ、再生中に作られることはない）。
    /// - シーンを読み直すたびに、覚えた答えを捨てる。編集中（撮影など）は、いつも FindFirstObjectByType を呼ぶ（前と同じ）。
    /// </summary>
    public static class SceneFind
    {
        sealed class Entry { public Object obj; public int frame = int.MinValue; }

        public const int NullRetryFrames = 30;
        static readonly Dictionary<System.Type, Entry> s_cache = new Dictionary<System.Type, Entry>();
        static bool s_hooked;

        public static T First<T>() where T : Component
        {
            if (!Application.isPlaying) return Object.FindFirstObjectByType<T>();
            if (!s_hooked) { s_hooked = true; SceneManager.sceneLoaded += (_, __) => s_cache.Clear(); SceneManager.sceneUnloaded += _ => s_cache.Clear(); }
            if (!s_cache.TryGetValue(typeof(T), out var e)) { e = new Entry(); s_cache[typeof(T)] = e; }
            if ((object)e.obj != null)
            {
                var c = e.obj as T;
                if (c != null && c.gameObject.activeInHierarchy) return c; // 覚えた物が、まだ有効
            }
            else if (e.frame != int.MinValue && Time.frameCount - e.frame < NullRetryFrames) return null; // 見つからなかった（少し待ってから探し直す）
            e.frame = Time.frameCount;
            var f = Object.FindFirstObjectByType<T>();
            e.obj = f;
            return f;
        }
    }
}
