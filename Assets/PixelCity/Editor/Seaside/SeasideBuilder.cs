using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using PixelCity.Behavior;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-10（指示：海辺の町 段1）：海辺の町の候補のシーン（★`Scenes/Candidates/SeasideTown.unity`。静止の街だけ）を作る。
    /// 土台：標準の静止の街（StandardTown）を写し、光・画面効果・カメラ・風・空気感（かすみ F1・色調整 T3）・板の計算（GPU）・人物の光の受け方は、そのまま使う。
    /// 街の物（地面・道・建物・設備・自然物・車・人物・足元の小物・街灯の光源）は外し、海辺の町の物を作る。標準、NewTown_Sea、ほかの候補は変えない。
    /// メニュー「PixelCity > 海辺の町（段1） > 候補のシーンを作る」。毎回、写しから作り直す。
    /// </summary>
    public static class SeasideBuilder
    {
        // 2026-12-11 段1b：つめた形（SeasideCompact.On）が SeasideTown。段1の形は SeasideTown_Dan1（シーンと、作った形のフォルダを、名前を変えて残した。★）
        public static string ScenePath => SeasideCompact.On ? "Assets/PixelCity/Scenes/Candidates/SeasideTown.unity" : "Assets/PixelCity/Scenes/Candidates/SeasideTown_Dan1.unity";
        public static string Folder => PixelAssetUtil.ModelFolder + (SeasideCompact.On ? "/Seaside" : "/Seaside_Dan1");
        public static string Root => SeasideCompact.On ? "海辺の町（段1b。2026-12-11）" : "海辺の町（段1。2026-12-10）";
        static readonly string[] RemoveRoots = { "T2c_Ground", "T2c_RoadLines", "建物", "設備", "自然物", "車", "人物", "玄関の通路", "T2cDecor", "煙突の煙", "窓の明かり", "人物を写す位置（C1〜C3）" };

        [MenuItem("PixelCity/海辺の町（段1b）/候補のシーンを作る（SeasideTown。つめた形）")]
        public static void Menu() { SeasideCompact.On = true; Debug.Log("[PixelCity] " + Build()); }
        [MenuItem("PixelCity/海辺の町（段1）/段1の形を作り直す（SeasideTown_Dan1）")]
        public static void MenuDan1() { SeasideCompact.On = false; try { Debug.Log("[PixelCity] " + Build()); } finally { SeasideCompact.On = true; } }

        public static readonly Dictionary<string, double> Seconds = new Dictionary<string, double>();
        /// <summary>2026-12-11 軽くする 塊B：木の房の板が、1マスあたりこの画素より小さく映るときは、ふくらみの格子のない形で描く（L1 では、どの木もこれより小さい）。</summary>
        public const float LowBoardPixelsPerUnit = 10f;

        public static string Build()
        {
            var log = new List<string>(); var total = Stopwatch.StartNew(); Seconds.Clear();
            string Step(string name, Func<string> f) { var sw = Stopwatch.StartNew(); var r = f(); Seconds[name] = sw.Elapsed.TotalSeconds; log.Add($"{r}（{sw.Elapsed.TotalSeconds:F0}秒）"); return r; }
            if (SeasideCompact.On && !Dan2Place.Ready) log.Add(Dan2Buildings.BuildAll()); // 2026-12-11 段2：新しい建物のプレハブ（無ければ作る）
            SeasidePlan.Prepare(); SeaTownBuilder.InitMaterials(); SeasideGround.BuildField();
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder(PixelAssetUtil.ModelFolder, Folder.Substring(PixelAssetUtil.ModelFolder.Length + 1));
            // 前に作ったメッシュは消してから作る（読み込み済みのメッシュへの上書きは、画面のデータが前のまま残ることがある）
            foreach (var g in AssetDatabase.FindAssets("t:Mesh", new[] { Folder })) AssetDatabase.DeleteAsset(AssetDatabase.GUIDToAssetPath(g));
            // ---- 土台：標準の静止の街の写し。今のシーンの変更は保存しないで閉じる（★作り直しの前に、開いているシーンは保存しない） ----
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            TownLabBuilder.CopySceneKeepGuid(StandardTownC3.ScenePath, ScenePath);
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            int removed = 0;
            foreach (var g in scene.GetRootGameObjects()) if (RemoveRoots.Contains(g.name)) { Object.DestroyImmediate(g); removed++; }
            foreach (var name in new[] { "街灯の光", "設備の光" })
            {
                var r = scene.GetRootGameObjects().FirstOrDefault(g => g.name == name); if (r == null) continue;
                foreach (Transform t in r.transform.Cast<Transform>().ToList()) Object.DestroyImmediate(t.gameObject);
            }
            var air = scene.GetRootGameObjects().FirstOrDefault(g => g.name.StartsWith("空気感"));
            if (air != null) foreach (Transform t in air.transform.Cast<Transform>().ToList()) if (t.name.StartsWith("足元の小物")) Object.DestroyImmediate(t.gameObject);
            log.Add($"土台：標準の静止の街の写し。街の物を外した（ルート {removed}、街灯の光源・設備の光・足元の小物）");

            var root = new GameObject(Root); UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, scene);
            var ground = new GameObject("地面"); ground.transform.SetParent(root.transform, false);
            var water = new GameObject("水"); water.transform.SetParent(root.transform, false);
            var nature = new GameObject("森と山並み"); nature.transform.SetParent(root.transform, false);
            Step("地形", () => SeasideGround.BuildTerrain(ground.transform, Folder));
            if (SeasideCompact.On) Step("山道の地面", () => SeasideTrail.BuildGround(ground.transform, Folder)); // 2026-12-24 森の入口：山道（P10・P11・P13）の切り込みと階段
            Step("地図の端", () => SeasideGround.BuildSkirt(ground.transform, Folder) + "、" + SeasideGround.BuildTable(ground.transform, Folder));
            Step("砂浜", () => SeasideGround.BuildBeach(ground.transform, Folder));
            Step("川の溝", () => SeasideGround.BuildRiverBed(ground.transform, Folder) + "、" + (SeasideElevation.Mouth ? SeasideMouth.Build(ground.transform, Folder) : SeasideGround.BuildSandBar(ground.transform, Folder))); // 2026-12-22：河口の浜（砂の州は、なくした）
            Step("畑", () => SeasideGround.BuildFields(ground.transform, Folder));
            Step("海", () => SeasideWater.BuildSea(water.transform, Folder));
            Step("川の水面", () => SeasideWater.BuildRiver(water.transform, Folder));
            if (SeasideCompact.On) Step("地図の四角で切る", () => SeasideGround.ClampToMap(ground.transform, water.transform)); // ★段1b 塊D：河口の先・砂浜の帯が、地図の台の外へ出ない
            Step("森", () => SeasideNature.BuildForest(nature.transform, Folder));
            Step("山並み", () => SeasideNature.BuildRidges(nature.transform, Folder));
            // ---- 塊C：道の網、人の道、駐車場、広場の敷石、橋、設備 ----
            var net = new GameObject("道と橋"); net.transform.SetParent(root.transform, false);
            Step("道の網", () => SeasideRoads.Build(net.transform, Folder));
            Step("人の道", () => SeasideRoads.BuildPaths(net.transform, Folder) + "、" + SeasideRoads.BuildParking(net.transform, Folder));
            Step("橋", () => SeasideBridges.Build(net.transform, Folder));
            Step("設備", () => SeasideProps.Build(scene, Folder));
            // ---- 塊D：今ある建物と物、敷地の印、果樹・庭木・木立、足元の小物、車、人物、位置の切り替え ----
            Step("建物と物", () => SeasidePlace.Build(scene, root.transform, Folder));
            if (SeasideCompact.On && Dan2Place.Ready) Step("段2の設備", () => Dan2Place.Build(scene, root.transform)); // 2026-12-11 段2：競技場・料金所と駐車場・森の小屋・畑・灯台・庭・位置の切り替え
            Step("草", () => SeasideGrass.Build(scene, Folder)); // 段1b 塊C：Phase 1 のやり方の草（つめた形だけ）
            Step("設備の光", () => PropGlowsC3.Build(scene, true));
            log.Add(SetupCamera(scene));
            if (SeasideCompact.On) log.Add(SeasidePersonEye.Setup(scene)); // 段1b 塊D：人物の目線
            if (SeasideCompact.On && Dan2Place.Ready) log.Add(Dan2Place.Views(scene)); // 2026-12-11 段2：人物の目線にも競技場を足す（人物の目線を作った後で）
            if (SeasideCompact.On && Dan2Place.Ready) Step("広場の区画（決まった作り）", () => SeasideKitBlock.PlaceInChain(scene)); // 2026-12-23 街へ広げる その1（設備の光を作った後で）
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
            Step("板の計算", () => BoardGpuStandard.Apply(ScenePath, true, SeasideCompact.On ? LowBoardPixelsPerUnit : 0f)); // 木と草の板を、標準と同じ GPU の計算に（シーンを保存する）。★軽くする：小さく映る木の板は、遠く用の形で
            Seconds["全体"] = total.Elapsed.TotalSeconds;
            log.Add($"保存：{ScenePath}（作り直しの時間 {total.Elapsed.TotalSeconds:F0}秒）");
            return string.Join("\n", log);
        }

        /// <summary>カメラ：L2（街角）＝噴水広場から東（人の橋と東岸）を見る。L1（俯瞰）＝地図の全体。遠くまで写すため、カメラの描く距離を 1500 に（★このシーンだけ）。</summary>
        public static string SetupCamera(UnityEngine.SceneManagement.Scene scene)
        {
            var rig = Object.FindFirstObjectByType<CameraRig>(); if (rig == null) return "CameraRig がない";
            var plaza = SeasidePlan.V(SeasidePlan.L.SiteOf("S07").pos);
            var f = new Vector2(plaza.x + (float)SeasidePlan.L.SiteOf("S07").sx * 0.5f + 2.0f, plaza.y); rig.homeFocus = new Vector3(f.x, SeasidePlan.Hr(f.x, f.y) + 0.6f, f.y); rig.homeYaw = 90f; // 噴水広場の東の横断歩道から、人の橋と東岸の向き
            rig.overview.distance = SeasideCompact.On ? 400f : 470f; rig.overview.fieldOfView = 24f; rig.overview.pitch = 45f; // ★かすみ F1 の「見ている地面の点」は 500 までなので、距離は 490 より近く。★段1b：つめた地図に合わせて 400
            var fog = Object.FindFirstObjectByType<PixelCity.Air.AirFog>();
            if (fog != null && SeasideCompact.On) { fog.overviewFrom = 60f; fog.overviewPerUnit = new Vector2(0.35f, 0.7f); EditorUtility.SetDirty(fog); } // ★段1b 塊D：俯瞰のときだけ、かすみの始まりを遠く（見ている地面の点が 60 マスより遠い分の 0.35倍・終わりは 0.7倍を足す）
            var center = new Vector3((float)SeasideLayout.W * 0.5f, 0f, (float)SeasideLayout.H * 0.5f - 6f);
            rig.overviewFocusOffset = center - rig.homeFocus;
            rig.ApplyStreet(); EditorUtility.SetDirty(rig);
            var cam = rig.TargetCamera != null ? rig.TargetCamera : Camera.main; if (cam != null) { cam.farClipPlane = 1500f; EditorUtility.SetDirty(cam); }
            BlenderCarScene.StopNaN(); // 2026-12-11 軽くする 塊0：念のための守り（車の形の傷は、VehicleForm で直した）
            return $"カメラ：Stop NaN、L2 噴水広場の東（{f.x:F1}, {f.y:F1}）から東へ、L1 地図の全体（距離 {rig.overview.distance:F0}、画角 24°）、描く距離 1500" + (fog != null && SeasideCompact.On ? $"、俯瞰のかすみ（{fog.overviewFrom:F0}マスより遠い分の {fog.overviewPerUnit.x}・{fog.overviewPerUnit.y}倍を足す）" : "");
        }
    }
}
