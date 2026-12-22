using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-22（指示：Phase 2 陸上競技場 その8）：海辺の町のシーンを保存するとき、フォグを「あり」にしてから保存する。
    /// 「なし」で保存されると、ビルドでフォグの変形が外され、遠くのかすみが出ない（その7）。空気感の部品（AirFog）は、止まるとき（再コンパイルのときも）フォグを「なし」にし、
    /// 次に画面を描くまで戻さないので、保存の時によって 0 と 1 を行き来していた。保存する所は 30か所あるので、保存の知らせの 1か所で直す。
    /// 点検の行は SeasideChecks（シーンに保存されたフォグが、ありになっていない）。
    /// </summary>
    [InitializeOnLoad]
    static class SeasideFogOnSave
    {
        public const string Town = "Assets/PixelCity/Scenes/Candidates/SeasideTown.unity";
        static SeasideFogOnSave() { EditorSceneManager.sceneSaving -= OnSaving; EditorSceneManager.sceneSaving += OnSaving; }
        static void OnSaving(Scene scene, string path)
        {
            if (path != Town || scene != SceneManager.GetActiveScene() || RenderSettings.fog) return; // フォグの設定は、いま使っているシーンの物
            RenderSettings.fog = true;
        }
    }
}
