using System.IO;
using System.Linq;
using PixelCity.Cape;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-30（指示：Phase 4 段1 その4b）：岬のシーン（Cape_Phase4）に、調整の画面（CapeTuning）を置く。数字の表は CapeTuning.Table、画面は CapeTuningPanel。
    /// 土台を作り直すと（メニュー 2）、続けて、これも足す。保存してある値のファイル（CapeTuning.FilePath）は、作り直しても、そのまま残る。
    /// </summary>
    public static class CapeTune
    {
        public const string RootName = "調整の画面";
        [MenuItem("PixelCity/灯台の岬（Phase 4 段1）/5 調整の画面を足す")]
        static void Menu() { if (EditorSceneManager.GetActiveScene().path != CapeBuilder.ScenePath) { if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return; EditorSceneManager.OpenScene(CapeBuilder.ScenePath); } Debug.Log("[PixelCity] " + Add()); }
        public static string Add() { string log; using (new CapeSaveGuard()) log = AddToScene(); return log + "\n" + CapeSaveGuard.Last; }

        internal static string AddToScene()
        {
            var scene = EditorSceneManager.GetActiveScene(); if (scene.path != CapeBuilder.ScenePath) return "岬のシーンが開いていない：" + scene.path; if (Application.isPlaying) return "再生中は使えない"; foreach (var g in scene.GetRootGameObjects().Where(g => g.name == RootName)) Object.DestroyImmediate(g);
            Material M(string n) => AssetDatabase.LoadAssetAtPath<Material>($"{CapeBuilder.MatFolder}/M_Cape_{n}.mat"); var dusk = CapeLight.Find(); var water = Object.FindFirstObjectByType<CapeWater>(FindObjectsInactive.Include); var mist = Object.FindFirstObjectByType<CapeMist>(FindObjectsInactive.Include); if (dusk == null || water == null || mist == null) return "調整の画面：日没直後の光・動く水・水けむりが、そろっていないので、足さない";
            var t = new GameObject(RootName).AddComponent<CapeTuning>(); t.dusk = dusk; t.water = water; t.mist = mist; t.wind = Object.FindFirstObjectByType<PixelWind>(); t.walker = Object.FindFirstObjectByType<CapeWalker>(); t.lamps = Object.FindFirstObjectByType<CapeLamps>(FindObjectsInactive.Include); t.smoke = Object.FindObjectsByType<CapeSmoke>(FindObjectsInactive.Include, FindObjectsSortMode.None).OrderBy(s => s.name).ToArray(); t.sky = M("DuskSky"); t.beam = M("DuskBeam"); t.fall = M("SeaFall"); t.plant = M("Plant"); t.sea = new[] { "SeaMove", "SeaTop", "SeaQuay", "SeaBed", "SeaFall" }.Select(M).ToArray();
            if (!File.Exists(CapeTuning.FilePath)) { File.WriteAllText(CapeTuning.FilePath, "# 岬（Cape_Phase4）の調整の画面で、保存した値。まだ保存していない（全部、はじめの値）\n", new System.Text.UTF8Encoding(false)); AssetDatabase.ImportAsset(CapeTuning.FilePath); } t.file = AssetDatabase.LoadAssetAtPath<TextAsset>(CapeTuning.FilePath);
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); return $"調整の画面：足した（風 {t.wind != null}、人物 {t.walker != null}、材質 {new[] { t.sky, t.beam, t.fall, t.plant }.Concat(t.sea).Count(m => m != null)}／9、ファイル {t.file != null}、明かり {t.lamps != null}、煙 {t.smoke.Length}）";
        }
    }
}
