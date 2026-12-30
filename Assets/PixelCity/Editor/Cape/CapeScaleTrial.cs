using System.Linq;
using PixelCity.Cape;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-28（指示：Phase 4 段1 その1f B 試し8 人と物の大きさの比を、歩いて比べる）：岬のシーンの写しに、人の大きさを切り替えるキー（CapeScaleSwitch）を足した、試し用のシーンを作る。
    /// 2026-12-28 に、岬の人は比3（0.7倍）になった（段1 その1g）。このシーンでは、今も 1・2・3 で切り替わる（1＝前の大きさ、3＝今の岬と同じ）。
    /// 岬のシーン（Cape_Phase4）は、変えない。形・絵・材質は、岬と同じファイルを使う（岬を作り直したら、これも作り直す）。
    /// メニュー「PixelCity > 灯台の岬（Phase 4 段1） > 試し8 …」。
    /// </summary>
    public static class CapeScaleTrial
    {
        public const string ScenePath = "Assets/PixelCity/Scenes/Candidates/Cape_T8_Scale.unity", RootName = "人と物の大きさの比（1・2・3 で切り替え）";

        [MenuItem("PixelCity/灯台の岬（Phase 4 段1）/試し8 人と物の大きさの比を、歩いて比べるシーンを作る")]
        static void M() { if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) Debug.Log("[PixelCity] " + Build()); }

        public static string Build() { string s; using (new CapeSaveGuard()) s = Scene(); return s + "\n" + CapeSaveGuard.Last; }

        static string Scene()
        {
            if (Application.isPlaying) return "再生中は使えない"; EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); TownLabBuilder.CopySceneKeepGuid(CapeBuilder.ScenePath, ScenePath);
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single); foreach (var t in scene.GetRootGameObjects().Where(o => o.name == CapeTune.RootName)) Object.DestroyImmediate(t); /* 調整の画面は、岬のシーンだけに置く（段1 その4b） */ var w = Object.FindFirstObjectByType<CapeWalker>(); var g = new GameObject(RootName); g.transform.SetParent(w.transform.parent, false);
            var s = g.AddComponent<CapeScaleSwitch>(); s.walker = w; s.others = GameObject.Find("人物").GetComponentsInChildren<PersonBillboard>().Select(p => p.transform).ToArray();
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); return $"試し8 のシーン：{ScenePath}。大きさを変える人：操作する人物と、{string.Join("、", s.others.Select(t => t.name))}。倍率 {string.Join("・", s.scales)}";
        }
    }
}
