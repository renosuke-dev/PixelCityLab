using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using PixelCity.Behavior;
using PixelCity.LookTest;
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
        public static string ScenePath => Checking ? CheckScene : SeasideCompact.On ? "Assets/PixelCity/Scenes/Candidates/SeasideTown.unity" : "Assets/PixelCity/Scenes/Candidates/SeasideTown_Dan1.unity";
        public static string Folder => PixelAssetUtil.ModelFolder + (Checking ? CheckFolder : SeasideCompact.On ? "/Seaside" : "/Seaside_Dan1");
        /// <summary>2026-12-24：作り直しの確かめ（SeasideRebuildCheck）の間だけ true。確かめ用のシーンとフォルダに作り、今の町のファイルを書き換えない（終わったら消す）。</summary>
        internal static bool Checking; public const string CheckScene = "Assets/PixelCity/Scenes/Candidates/SeasideTown_RebuildCheck.unity", CheckFolder = "/Seaside_RebuildCheck";
        public static string Root => SeasideCompact.On ? "海辺の町（段1b。2026-12-11）" : "海辺の町（段1。2026-12-10）";
        static readonly string[] RemoveRoots = { "T2c_Ground", "T2c_RoadLines", "建物", "設備", "自然物", "車", "人物", "玄関の通路", "T2cDecor", "煙突の煙", "窓の明かり", "人物を写す位置（C1〜C3）" };

        [MenuItem("PixelCity/海辺の町（段1b）/候補のシーンを作る（SeasideTown。つめた形）")]
        public static void Menu() { SeasideCompact.On = true; Debug.Log("[PixelCity] " + Build()); }
        [MenuItem("PixelCity/海辺の町（段1）/段1の形を作り直す（SeasideTown_Dan1）")]
        public static void MenuDan1() { SeasideCompact.On = false; try { Debug.Log("[PixelCity] " + Build()); } finally { SeasideCompact.On = true; } }

        public static readonly Dictionary<string, double> Seconds = new Dictionary<string, double>();
        /// <summary>2026-12-11 軽くする 塊B：木の房の板が、1マスあたりこの画素より小さく映るときは、ふくらみの格子のない形で描く（L1 では、どの木もこれより小さい）。</summary>
        public const float LowBoardPixelsPerUnit = 10f;

        // ================= 呼ぶ順番の表（2026-12-24。町を作り直すときの順番は、ここだけに書く） =================
        /// <summary>作る途中の、町の親たち。</summary>
        sealed class Ctx
        {
            public UnityEngine.SceneManagement.Scene scene; public Transform root;
            public Transform At(string n) => root.Find(n);
            public Transform ground => At("地面"); public Transform water => At("水"); public Transform nature => At("森と山並み"); public Transform net => At("道と橋"); public Transform top => At(Dan2Place.TopName);
        }
        sealed class Row
        {
            public string group, name, why; public bool compact; public Func<Ctx, string> run;
            public Row(string group, string name, string why, Func<Ctx, string> run, bool compact = false) { this.group = group; this.name = name; this.why = why; this.run = run; this.compact = compact; }
        }
        public const string Detail = "描き込み", Gates = "門と橋";
        const string G1 = "地面と水", G2 = "道と橋", G3 = "建物と物", G4 = "段2と競技場", G5 = "草・光・見る位置", G6 = "決まった作り";
        /// <summary>組・名前・この順番にする理由・呼ぶ処理。上から順に、1回ずつ呼ぶ。compact は、つめた形（SeasideTown）だけ。</summary>
        static readonly Row[] Order =
        {
            new Row(G1, "地形", "いちばん下の地面", c => SeasideGround.BuildTerrain(c.ground, Folder)),
            new Row(G1, "山道の地面", "地形にあけた穴を埋める", c => SeasideTrail.BuildGround(c.ground, Folder), true),
            new Row(G1, "地図の端", "地形の縁から下", c => SeasideGround.BuildSkirt(c.ground, Folder) + "、" + SeasideGround.BuildTable(c.ground, Folder)),
            new Row(G1, "砂浜", "海岸の帯", c => SeasideGround.BuildBeach(c.ground, Folder)),
            new Row(G1, "川の溝と、河口の浜", "砂浜の帯の次に（河口で切り合う）", c => SeasideGround.BuildRiverBed(c.ground, Folder) + "、" + (SeasideElevation.Mouth ? SeasideMouth.Build(c.ground, Folder) : SeasideGround.BuildSandBar(c.ground, Folder))),
            new Row(G1, "畑", "", c => SeasideGround.BuildFields(c.ground, Folder)),
            new Row(G1, "海", "", c => SeasideWater.BuildSea(c.water, Folder)),
            new Row(G1, "川の水面", "", c => SeasideWater.BuildRiver(c.water, Folder)),
            new Row(G1, "地図の四角で切る", "地面と水が、すべてそろった後", c => SeasideGround.ClampToMap(c.ground, c.water), true),
            new Row(G1, "森", "", c => SeasideNature.BuildForest(c.nature, Folder)),
            new Row(G1, "山並み", "", c => SeasideNature.BuildRidges(c.nature, Folder)),
            new Row(G2, "道の網", "", c => SeasideRoads.Build(c.net, Folder)),
            new Row(G2, "人の道と駐車場", "", c => SeasideRoads.BuildPaths(c.net, Folder) + "、" + SeasideRoads.BuildParking(c.net, Folder)),
            new Row(G2, "橋", "", c => SeasideBridges.Build(c.net, Folder)),
            new Row(G3, "設備（街灯・信号・ベンチ）", "道と橋の後（道から位置を決める）", c => SeasideProps.Build(c.scene, Folder)),
            new Row(G3, "建物と物（木・小物・車・人物）", "3種類の木と、小物は、ファイルの位置（SeasidePlaced）", c => SeasidePlace.Build(c.scene, c.root, Folder)),
            new Row(G4, "段2の設備", "料金所・駐車場・森の小屋・畑・庭・競技場の土台。このあとの競技場の段の親を作る", c => Dan2Place.Build(c.scene, c.root), true),
            new Row(G4, "見る位置：競技場の 4つ", "★ほかの見る位置を足す前に、1回だけ（前に足した競技場の位置を、すべて外すため）", c => Dan2Place.Views(c.scene), true),
            new Row(G4, "確かめ用の人物", "練習の風景が、この 4人を動かして使う", c => Dan2Place.People(c.top), true),
            new Row(G4, "フィニッシュ一式と本部テント", "", c => Dan2Finish.Place(c.top), true),
            new Row(G4, "高跳びの一式", "", c => Dan2HighJump.Place(c.top), true),
            new Row(G4, "見る位置：走幅跳・1500m", "", c => Dan2Stadium.AddViews2c(), true),
            new Row(G4, "競技場の中の道と待機所", "", c => Dan2WaitArea.Place(c.top), true),
            new Row(G4, "東口の案内の板", "★東側より先に（門 C2 は、この板の親に置く）", c => "東口の案内の板：" + Dan2EastSide.PlaceG4Board(c.top.Find(Dan2Stadium.RootName)).position.ToString("F2"), true),
            new Row(G4, "東側（学校の柵・東口の前庭・門 C2）", "北側のつなぎより先に（柵の端が、東側の地面に立つ）", c => Dan2EastSide.Place(c.top), true),
            new Row(G4, "北側のつなぎ", "", c => Dan2NorthLink.Place(c.top), true),
            new Row(G4, "見る位置：北側・東側", "", c => Dan2NorthLink.AddViews() + "、" + Dan2EastSide.AddViews() + "、" + Dan2EastSide.AddViews3c3(), true),
            new Row(G4, "スタンド（描き込みの版まで）", "", c => Dan2Stand.PlaceInChain(c.scene), true),
            new Row(G4, "芝と走路と内側の縁", "", c => Dan2Ground5.PlaceInChain(c.scene), true),
            new Row(G4, "芝の草の板", "", c => Dan2TurfBlades.PlaceInChain(c.scene), true),
            new Row(G4, "放課後の練習の風景", "走路・芝・スタンドの後（足もとの面を測って置く）", c => Dan2Practice.PlaceInChain(c.scene), true),
            new Row(G4, "画面の陰影の効果 S1", "", c => SeasideAoSetup.Attach(c.scene), true),
            new Row(G4, "段2の設備と重なる小物を外す", "段2の物が、すべてそろった後", c => Dan2Place.ClearS2(c.scene, c.top), true),
            new Row(G5, "草と低木", "ファイルの位置（SeasidePlaced）", c => SeasideGrass.Build(c.scene, Folder)),
            new Row(G5, "設備の光", "光る物が、すべてそろった後", c => PropGlowsC3.Build(c.scene, true)),
            new Row(G5, "カメラ", "", c => SetupCamera(c.scene)),
            new Row(G5, "人物の目線", "競技場の 1つは、人物の目線を作った後", c => SeasidePersonEye.Setup(c.scene) + "、" + Dan2Place.EyeView(), true),
            new Row(G5, "見る位置：斜め上 6つと、人の目線 4つ", "★いちばん後（N の 45〜50番目、I の 11番目から後）", c => Dan2Remains.AddViews(), true),
            new Row(G6, "決まった作りの建物 29棟", "設備の光の後（夜の光を引きつぐ）。小物の、ずらした写しも作る", c => SeasideKitBlock.PlaceInChain(c.scene), true),
            new Row(Detail, "人の橋（描き込みの版 PB）", "橋の後", c => DetailTrial.BridgeInChain(c.scene), true),
            new Row(Detail, "東口の門 G2", "門 C2 の後（C2 を物差しにして、描かない状態にする）", c => DetailTrial.GateInChain(c.scene), true),
            new Row(Detail, "山道の部品", "森・草の後", c => SeasideTrail.InChain(c.scene), true),
            new Row(Gates, "学校と競技場の門 4つ", "前の門と替える", c => StadiumSet.GatesInChain(c.scene), true),
            new Row(Gates, "森の門 N1", "", c => StadiumSet.ForestInChain(c.scene), true),
            new Row(Gates, "競技場の柵 F2", "門の後（門の柱へ、柵の端を合わせる）", c => StadiumSet.FenceInChain(c.scene), true),
            new Row(Gates, "ナイターの照明塔", "", c => StadiumSet.LightsInChain(c.scene), true),
            new Row(Gates, "車道の橋：描き込みの版（床・歩道）", "橋の後", c => StadiumSet.BridgeInChain(c.scene), true),
            new Row(Gates, "車道の橋 B2（桁橋）", "描き込みの版の後（それを桁橋に替える）", c => StadiumSet.BridgeB2InChain(c.scene), true),
            new Row(Gates, "古い校門を外す", "", c => StadiumSet.RemoveOldSchoolGate(c.scene), true),
        };
        /// <summary>表を、文字にして返す（報告に写すため）。</summary>
        public static string OrderText() => string.Join("\n", Order.Select((r, i) => $"| {i + 1} | {r.group} | {r.name} | {r.why} |"));
        static string RunRows(Ctx c, IEnumerable<Row> rows)
        {
            var log = new List<string>();
            foreach (var r in rows) { if (r.compact && !(SeasideCompact.On && Dan2Place.Ready)) continue; var sw = Stopwatch.StartNew(); var s = r.run(c); Seconds[r.name] = sw.Elapsed.TotalSeconds; log.Add($"【{r.name}】{s}（{sw.Elapsed.TotalSeconds:F1}秒）"); }
            return string.Join("\n", log);
        }
        /// <summary>表のうち、ある組だけを、今の町に当てる（決まった作りの建物・競技場の門などを、置き直すメニューが使う）。</summary>
        public static string RunGroups(UnityEngine.SceneManagement.Scene scene, params string[] groups) => RunRows(new Ctx { scene = scene, root = scene.GetRootGameObjects().First(g => g.name == Root).transform }, Order.Where(r => groups.Contains(r.group)));

        public static string Build()
        {
            var log = new List<string>(); var total = Stopwatch.StartNew(); Seconds.Clear();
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
            foreach (var n in new[] { "地面", "水", "森と山並み", "道と橋" }) new GameObject(n).transform.SetParent(root.transform, false);
            // ---- 街の物：順番は、上の表（Order） ----
            log.Add(RunRows(new Ctx { scene = scene, root = root.transform }, Order));
            // ---- 保存と、板の計算（GPU） ----
            DrawState(); SceneFog(); EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
            // 木と草の板を、標準と同じ GPU の計算に（シーンを保存する）。★軽くする：小さく映る木の板は、遠く用の形で。決まった作りの建物に付く花の板は、今の町と同じ、元の計算のまま
            SceneFog(); log.Add(BoardGpuStandard.Apply(ScenePath, true, SeasideCompact.On ? LowBoardPixelsPerUnit : 0f, pb => pb.transform.root.name == SeasideKitBlock.RootName));
            Seconds["全体"] = total.Elapsed.TotalSeconds;
            log.Add($"保存：{ScenePath}（作り直しの時間 {total.Elapsed.TotalSeconds:F0}秒）");
            return string.Join("\n", log);
        }
        /// <summary>描くたびに変わる物（街灯と設備の光の点灯、光の輪の向き）を、シーンのカメラで描いた状態にそろえる。作った直後は、まだ一度も描いていないので。</summary>
        internal static void DrawState()
        {
            var cam = Camera.main; if (cam == null) return; foreach (var l in Object.FindObjectsByType<LampLights>(FindObjectsSortMode.None)) { l.Apply(cam); foreach (var h in l.halos) if (h != null) h.transform.rotation = cam.transform.rotation; } foreach (var g in Object.FindObjectsByType<PropGlows>(FindObjectsSortMode.None)) g.Apply(cam);
        }
        /// <summary>シーンに保存するフォグの値（今の町と同じ）。画面の値は、空気感の部品（AirFog）が、描くたびに決める。保存する値は、ビルドに入れるフォグの種類（まっすぐ）を決めるのに使われる。</summary>
        static void SceneFog()
        {
            if (!SeasideCompact.On) return; RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear; RenderSettings.fogColor = new Color(0.745f, 0.829f, 0.826f, 1f); RenderSettings.fogStartDistance = 21.703226f; RenderSettings.fogEndDistance = 171.70323f;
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
