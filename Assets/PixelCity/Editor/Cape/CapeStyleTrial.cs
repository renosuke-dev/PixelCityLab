using System.Linq;
using PixelCity.Cape;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2027-01-02（指示：Phase 4 試し9 絵の作り方）：岬のシーンの写しに、陸の描き方を切り替えるキー（CapeStyleSwitch）を足した、試し用のシーンを作る。
    /// 岬のシーン（Cape_Phase4）、岬の材質、保存した値は、変えない。形・絵・材質は、岬と同じファイルを使う（岬を作り直したら、これも作り直す）。
    /// 調整の画面（CapeTuning）は、保存した値を読むためだけに残す（止めてあるので、T では開かない。ここから保存はできない）。
    /// メニュー「PixelCity > 灯台の岬（Phase 4 段1） > 試し9 …」。
    /// </summary>
    public static class CapeStyleTrial
    {
        public const string ScenePath = "Assets/PixelCity/Scenes/Candidates/Cape_T10_Style.unity", RootName = "陸の描き方（0・1・2・3 で切り替え）", LutPath = "Assets/PixelCity/Shaders/CapeStyle/CapeStyle_Lut.bytes";

        [MenuItem("PixelCity/灯台の岬（Phase 4 段1）/試し9 陸の描き方を、4通りで比べるシーンを作る")]
        static void M() { if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) Debug.Log("[PixelCity] " + Build()); }

        public static string Build() { string s; using (new CapeSaveGuard()) s = Scene(); return s + "\n" + CapeSaveGuard.Last; }

        static string Scene()
        {
            if (Application.isPlaying) return "再生中は使えない"; EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); TownLabBuilder.CopySceneKeepGuid(CapeBuilder.ScenePath, ScenePath); var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var tune = Object.FindFirstObjectByType<CapeTuning>(); if (tune != null) tune.enabled = false; var s = new GameObject(RootName).AddComponent<CapeStyleSwitch>(); s.walker = Object.FindFirstObjectByType<CapeWalker>();
            Shader F(string n) => AssetDatabase.LoadAssetAtPath<Shader>($"Assets/PixelCity/Shaders/CapeStyle/{n}.shader"); s.lit = F("CapeStyleLit"); s.plant = F("CapeStylePlant"); s.lamp = F("CapeStyleLamp"); s.lut = AssetDatabase.LoadAssetAtPath<TextAsset>(LutPath);
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); return $"試し9 のシーン：{ScenePath}（人物 {s.walker != null}、調整の値 {tune != null}、シェーダー {new[] { s.lit, s.plant, s.lamp }.Count(x => x != null)}／3、色の表 {s.lut != null}）";
        }
    }
}
