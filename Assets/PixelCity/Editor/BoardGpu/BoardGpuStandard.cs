using System.Collections.Generic;
using System.Linq;
using PixelCity.BoardGpu;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-10 塊C：板の計算（GPU）を、標準の静止の街（StandardTown）と街の暮らし（TownLife）へ入れる。GraphicsLab には入れない（CPU の計算のまま）。
    /// - 板を使う物（PixelBillboards）すべてに PixelBillboardsGpu を足し、板の素材を、板の計算のシェーダー（PixelCity/BoardGpuLit）の素材にした写しへ替える
    ///   （素材は Materials/BoardGpu。2026-12-09 の試作と同じ物を使い回す）。元の PixelBillboards は消さない（CPU に戻せる）。
    /// - 親「板の計算（GPU。2026-12-10 標準）」に BoardGpuSwitch（9 キーで GPU ⇔ CPU、起動の引数 -boardGpu on／off）。始めの状態は startOn。
    /// - 人物の板（PersonBillboard）は別の仕組みなので、対象外（今のまま）。
    /// - 「CPU だけの標準に戻す」：PixelBillboardsGpu と親を取り除いて保存する（元の PixelBillboards が、ふだんどおり描く）。
    /// </summary>
    public static class BoardGpuStandard
    {
        public const string Root = "板の計算（GPU。2026-12-10 標準）";
        public static readonly string[] Scenes = { StandardTownC3.ScenePath, "Assets/PixelCity/Scenes/TownLife.unity" };

        [MenuItem("PixelCity/板の計算（GPU）/標準の静止の街と街の暮らしに入れる（始めは GPU）（2026-12-10 塊C）")]
        public static void MenuApplyOn() => Debug.Log("[PixelCity] " + ApplyAll(true));

        [MenuItem("PixelCity/板の計算（GPU）/標準の静止の街と街の暮らしに入れる（始めは CPU。9 キーで GPU）（2026-12-10 塊C）")]
        public static void MenuApplyOff() => Debug.Log("[PixelCity] " + ApplyAll(false));

        [MenuItem("PixelCity/板の計算（GPU）/CPU だけの標準に戻す（GPU の部品を取り除く）（2026-12-10 塊C）")]
        public static void MenuRevert() => Debug.Log("[PixelCity] " + RevertAll());

        public static string ApplyAll(bool startOn)
        {
            var log = new List<string>();
            foreach (var p in Scenes) log.Add(Apply(p, startOn));
            AssetDatabase.SaveAssets();
            return string.Join("\n", log);
        }

        public static string RevertAll()
        {
            var log = new List<string>();
            foreach (var p in Scenes) log.Add(Revert(p));
            return string.Join("\n", log);
        }

        static UnityEngine.SceneManagement.Scene Open(string path)
        {
            var active = EditorSceneManager.GetActiveScene();
            if (active.isDirty) EditorSceneManager.SaveScene(active); // 確認の窓を出さない
            return EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
        }

        public static string Apply(string scenePath, bool startOn, float lowBelowPixelsPerUnit = 0f, System.Func<PixelBillboards, bool> skip = null) // 2026-12-11 軽くする：遠く用の形を使う画素の境（0 なら使わない。標準ほかは 0）
        {
            var scene = Open(scenePath);
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(BoardGpuBuilder.ShaderPath);
            if (shader == null) return "板の計算のシェーダーがない：" + BoardGpuBuilder.ShaderPath;
            if (!AssetDatabase.IsValidFolder(BoardGpuBuilder.MatFolder)) AssetDatabase.CreateFolder("Assets/PixelCity/Materials", "BoardGpu");
            var cache = new Dictionary<Material, Material>(); int boards = 0, cards = 0, lows = 0;
            foreach (var pb in Object.FindObjectsByType<PixelBillboards>(FindObjectsInactive.Include, FindObjectsSortMode.InstanceID))
            {
                if (pb.gameObject.scene != scene || (skip != null && skip(pb))) continue;
                var g = pb.GetComponent<PixelBillboardsGpu>(); if (g == null) g = pb.gameObject.AddComponent<PixelBillboardsGpu>();
                int n = pb.materials.Length;
                g.gpuMaterials = new Material[n]; g.sgWind = new bool[n]; g.sgWindParams = new Vector3[n];
                for (int i = 0; i < n; i++)
                {
                    var src = pb.materials[i]; if (src == null) continue;
                    bool sg = src.shader != null && src.shader.name.Contains("SG_PixelWindLit");
                    g.sgWind[i] = sg;
                    if (sg) g.sgWindParams[i] = new Vector3(src.GetFloat("_WindAmplitudeDots"), src.GetFloat("_WindDotsPerUnit"), src.GetFloat("_WindFrequency"));
                    if (!cache.TryGetValue(src, out var gm)) { gm = BoardGpuBuilder.GpuMaterial(src, shader, sg); cache[src] = gm; }
                    g.gpuMaterials[i] = gm;
                }
                g.lowBelowPixelsPerUnit = pb.depthBulge > 0f && pb.grid > 1 && lowBelowPixelsPerUnit > pb.hideBelowPixelsPerUnit ? lowBelowPixelsPerUnit : 0f; int lowN = g.lowBelowPixelsPerUnit > 0f ? 1 : 0; lows += lowN; // 描かない境より小さいときだけ意味がある（草は 32 で隠れる）
                EditorUtility.SetDirty(g); boards++; cards += pb.cards.Count;
            }
            foreach (var old in scene.GetRootGameObjects().Where(x => x.name == Root).ToList()) Object.DestroyImmediate(old);
            var root = new GameObject(Root); UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, scene);
            var sw = root.AddComponent<BoardGpuSwitch>(); sw.startOn = startOn;
            // 編集中の表示も、始めの状態にそろえる（PixelBillboardsGpu は編集中も動く）
            PixelBillboardsGpu.SetOn(startOn);
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            return $"{scenePath}：板の物 {boards}（板 {cards}）に PixelBillboardsGpu、素材 {cache.Count}、始めは {(startOn ? "GPU" : "CPU")}" + (lows > 0 ? $"、遠く用の形（1マス {lowBelowPixelsPerUnit} 画素より小さく映るとき）{lows}" : "");
        }

        public static string Revert(string scenePath)
        {
            var scene = Open(scenePath);
            int n = 0;
            PixelBillboardsGpu.SetOn(false); // 元の PixelBillboards を有効に戻してから外す
            foreach (var g in Object.FindObjectsByType<PixelBillboardsGpu>(FindObjectsInactive.Include, FindObjectsSortMode.InstanceID))
            {
                if (g.gameObject.scene != scene) continue;
                var pb = g.GetComponent<PixelBillboards>(); if (pb != null) { pb.enabled = true; EditorUtility.SetDirty(pb); }
                Object.DestroyImmediate(g); n++;
            }
            foreach (var old in scene.GetRootGameObjects().Where(x => x.name == Root).ToList()) Object.DestroyImmediate(old);
            PixelBillboardsGpu.SetOn(true); // 静的な状態を元に戻す（ほかの試験用のシーンのため）
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            return $"{scenePath}：PixelBillboardsGpu を {n} 個取り除いた（CPU だけ）";
        }
    }
}
