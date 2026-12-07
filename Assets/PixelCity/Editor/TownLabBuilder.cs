using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// Phase 2 用のシーン TownLab（2026-12-07 Phase 2 塊B）を、標準のシーン GraphicsLab の複製から作る。
    /// 光、画面効果（Volume）、カメラ（CameraRig の L1・L2）、風（PixelWind）は GraphicsLab と同じ設定のまま引き継ぐ。
    /// 変える所：地面を交差点（TownGround）にし、GraphicsLab の庭の物（地面、草花、樹木、植え込み）を外し、
    /// 角の区画にカフェ（Cafe01）、となりの区画に住宅01（既存の Prefab）を置き、芝生に短い草（TownDecor。草花の配置の仕組み）を敷く。
    /// 自然物（塊C）は TownNatureBuilder が子「自然物」に置く（このメニューからも呼ぶ）。
    /// GraphicsLab のシーンとアセットは変えない。
    /// </summary>
    public static class TownLabBuilder
    {
        public const string ScenePath = "Assets/PixelCity/Scenes/TownLab.unity";
        const string SourceScene = "Assets/PixelCity/Scenes/GraphicsLab.unity";
        const string DecorSpecPath = PixelAssetUtil.ModelFolder + "/TownDecor_Spec.asset";

        /// <summary>
        /// カフェの中心。横（−X）は外壁が歩道の端（x＝−0.9375）から基礎の出（4ドット）だけ奥。
        /// 表（−Z）は 2026-12-07 建物と設備で、道路から0.5（64ドット＝2m）離した（外壁の面 z＝0.59375）。あいだはカフェの前の床（敷石のテラス、CafeSpec の forecourts）。
        /// </summary>
        public static readonly Vector3 CafePosition = new Vector3(0.34375f, 0f, 1.71875f);
        /// <summary>住宅01の中心。GraphicsLab と同じ奥行きの位置（z＝1.5）で、カフェの右に約1マスあけた区画。</summary>
        public static readonly Vector3 HousePosition = new Vector3(3.75f, 0f, 1.5f);
        /// <summary>L2 の基準の注視点と向き（カフェと住宅01が両方入る街角）。</summary>
        public static readonly Vector3 HomeFocus = new Vector3(1.75f, 0.75f, 1.0f);
        public const float HomeYaw = 30f;

        static readonly string[] RemoveRoots = { "LabGround", "LabDecor", "Tree01", "植え込み" };

        [MenuItem("PixelCity/TownLab（Phase 2）を作り直す")]
        public static void RebuildMenu()
        {
            if (!EditorUtility.DisplayDialog("TownLab を作り直す", "Assets/PixelCity/Scenes/TownLab.unity を、GraphicsLab の複製から作り直します（手で加えた変更は消えます）。", "作り直す", "やめる")) return;
            Debug.Log("[PixelCity] " + Rebuild());
        }

        /// <summary>シーンを作り直す。地面・カフェ・草花のアセットも作り直す。</summary>
        public static string Rebuild()
        {
            var log = new List<string>();
            TownGroundBuilder.Regenerate();
            TownGroundBuilder.RegenerateRoadLines(); // 2026-12-07 建物と設備
            BuildingSetup.BuildAll();                // 2026-12-07 建物と設備：新しい建物（配置と、芝生の短い草をよける範囲に使う）
            CafeBuilder.RegenerateAll();
            StreetPropsBuilder.BuildAll(); // 2026-12-07 建物と設備
            var decorSpec = EnsureDecorSpec();
            LabDecorBuilder.Build(decorSpec);
            AssetDatabase.SaveAssets();

            CopySceneKeepGuid(SourceScene, ScenePath); // 2026-12-07 建物と設備：作り直してもシーンの GUID が変わらないように、中身だけを写す
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            foreach (var go in scene.GetRootGameObjects())
                if (RemoveRoots.Contains(go.name)) { log.Add("外した：" + go.name); Object.DestroyImmediate(go); }

            Place("Assets/PixelCity/Prefabs/TownGround.prefab", Vector3.zero, scene);
            Place("Assets/PixelCity/Prefabs/Cafe01.prefab", CafePosition, scene);
            Place("Assets/PixelCity/Prefabs/TownDecor.prefab", Vector3.zero, scene);
            var house = scene.GetRootGameObjects().First(g => g.name == "House01");
            house.transform.position = HousePosition;

            var rig = Object.FindFirstObjectByType<CameraRig>();
            rig.homeFocus = HomeFocus;
            rig.homeYaw = HomeYaw;
            rig.ApplyStreet();
            EditorUtility.SetDirty(rig);

            if (TownNatureBuilder.HasSpecs()) log.Add(TownNatureBuilder.PlaceInOpenScene());
            log.Add(TownPlacementBuilder.PlaceInOpenScene()); // 2026-12-07 建物と設備：設備と新しい建物
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            log.Add("保存：" + ScenePath);
            return string.Join("\n", log);
        }

        /// <summary>
        /// シーンの複製（2026-12-07 建物と設備）。写し先が既にあれば、ファイルの中身だけを上書きする（.meta と GUID は変えない）。
        /// それまでは消してから複製していたので、作り直すたびにシーンの GUID が変わっていた。
        /// </summary>
        public static void CopySceneKeepGuid(string from, string to)
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(to) == null) { AssetDatabase.CopyAsset(from, to); return; }
            // 写し先を開いていると、外から書き換えたときに確かめの画面が出ることがあるので、空のシーンに替えておく
            if (EditorSceneManager.GetActiveScene().path == to) EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            System.IO.File.Copy(from, to, true);
            AssetDatabase.ImportAsset(to, ImportAssetOptions.ForceUpdate);
        }

        static GameObject Place(string prefabPath, Vector3 position, UnityEngine.SceneManagement.Scene scene)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            go.transform.position = position;
            return go;
        }

        /// <summary>
        /// TownLab の芝生の短い草と、住宅01のまわりの草の房（草花の配置の仕組み LabDecorSpec）。
        /// 板の大きさ・絵・遠いときの消し方は GraphicsLab の LabDecor_Spec と同じ値を写し、置く範囲だけを TownLab に合わせる。
        /// 短い草は1マス40本、歩道・基礎との境目は1unitあたり30本（GraphicsLab と同じ密度）。
        /// </summary>
        public static LabDecorSpec EnsureDecorSpec()
        {
            var lab = AssetDatabase.LoadAssetAtPath<LabDecorSpec>(PixelAssetUtil.ModelFolder + "/LabDecor_Spec.asset");
            var spec = AssetDatabase.LoadAssetAtPath<LabDecorSpec>(DecorSpecPath);
            bool isNew = spec == null;
            if (isNew) spec = ScriptableObject.CreateInstance<LabDecorSpec>();
            EditorUtility.CopySerialized(lab, spec);
            spec.name = "TownDecor_Spec";
            spec.seed = 2;
            spec.areas = TownDecorAreas();
            spec.exclusions = TownDecorExclusions();
            if (isNew) AssetDatabase.CreateAsset(spec, DecorSpecPath);
            else EditorUtility.SetDirty(spec);
            return spec;
        }

        // 芝生の範囲（区画ごと）。歩道の芝生の側の端：X 方向の道路 z＝0.0625（北）、−3.0625（南）。Z 方向の道路 x＝−0.9375（東）、−4.0625（西）
        const float LawnN = 0.0625f, LawnS = -3.0625f, LawnE = -0.9375f, LawnW = -4.0625f;
        const float FarX0 = -8f, FarX1 = 12f, FarZ0 = -10f, FarZ1 = 12f;

        static DecorArea Lawn(string label, float x0, float z0, float x1, float z1) => new DecorArea
        {
            label = label, shape = DecorAreaShape.Band, min = new Vector2(x0, z0), max = new Vector2(x1, z1),
            bundles = Mathf.RoundToInt((x1 - x0) * (z1 - z0) * 40f), tuftsPerBundle = new Vector2Int(1, 1), bundleRadius = 0f, flowerRatio = 0f,
            kind = DecorKind.Short, scaleRange = Vector2.one, yaw = -1f, variantRange = new Vector2Int(0, 1), cross = false, place = true,
        };

        static DecorArea Edge(string label, float x0, float z0, float x1, float z1, float yaw, float jitter) => new DecorArea
        {
            label = label, shape = DecorAreaShape.Band, min = new Vector2(x0, z0), max = new Vector2(x1, z1),
            bundles = Mathf.RoundToInt(Mathf.Max(x1 - x0, z1 - z0) * 30f), tuftsPerBundle = new Vector2Int(1, 1), bundleRadius = 0f, flowerRatio = 0f,
            kind = DecorKind.Short, scaleRange = Vector2.one, yaw = yaw, yawJitter = jitter, variantRange = new Vector2Int(2, 3), cross = false, place = true,
        };

        static DecorArea Tufts(string label, Vector2 center, float radius, int bundles) => new DecorArea
        {
            label = label, shape = DecorAreaShape.Ring, center = center, innerRadius = 0f, outerRadius = radius,
            bundles = bundles, tuftsPerBundle = new Vector2Int(1, 2), bundleRadius = 0.08f, flowerRatio = 0f,
            kind = DecorKind.Tuft, scaleRange = Vector2.one, yaw = -1f, variantRange = new Vector2Int(0, -1), cross = true, place = true,
        };

        static List<DecorArea> TownDecorAreas()
        {
            var h = HousePosition; float hx0 = h.x - 1.03125f, hx1 = h.x + 1.03125f, hz0 = h.z - 1.03125f, hz1 = h.z + 1.03125f; // 住宅01の基礎の外面
            return new List<DecorArea>
            {
                Lawn("芝生（北東：カフェと住宅01の区画）", LawnE, LawnN, FarX1, FarZ1),
                Lawn("芝生（北西）", FarX0, LawnN, LawnW, FarZ1),
                Lawn("芝生（南東）", LawnE, FarZ0, FarX1, LawnS),
                Lawn("芝生（南西）", FarX0, FarZ0, LawnW, LawnS),
                Edge("歩道との境（北東・X方向の道路）", LawnE, LawnN - 0.005f, FarX1, LawnN + 0.03f, 0f, 25f),
                Edge("歩道との境（北東・Z方向の道路）", LawnE - 0.005f, LawnN, LawnE + 0.03f, FarZ1, 90f, 25f),
                Edge("歩道との境（北西・X方向の道路）", FarX0, LawnN - 0.005f, LawnW, LawnN + 0.03f, 0f, 25f),
                Edge("歩道との境（北西・Z方向の道路）", LawnW - 0.03f, LawnN, LawnW + 0.005f, FarZ1, 90f, 25f),
                Edge("歩道との境（南東・X方向の道路）", LawnE, LawnS - 0.03f, FarX1, LawnS + 0.005f, 0f, 25f),
                Edge("歩道との境（南東・Z方向の道路）", LawnE - 0.005f, FarZ0, LawnE + 0.03f, LawnS, 90f, 25f),
                Edge("歩道との境（南西・X方向の道路）", FarX0, LawnS - 0.03f, LawnW, LawnS + 0.005f, 0f, 25f),
                Edge("歩道との境（南西・Z方向の道路）", LawnW - 0.03f, FarZ0, LawnW + 0.005f, LawnS, 90f, 25f),
                Edge("住宅01の基礎との境（表）", hx0, hz0 - 0.03f, hx1, hz0, 0f, 20f),
                Edge("住宅01の基礎との境（裏）", hx0, hz1, hx1, hz1 + 0.03f, 0f, 20f),
                Edge("住宅01の基礎との境（左）", hx0 - 0.03f, hz0, hx0, hz1, 90f, 20f),
                Edge("住宅01の基礎との境（右）", hx1, hz0, hx1 + 0.03f, hz1, 90f, 20f),
                Tufts("住宅01の基礎の角（表・右）", new Vector2(hx1 + 0.1f, hz0 - 0.1f), 0.08f, 2),
                Tufts("住宅01の基礎の角（裏・左）", new Vector2(hx0 - 0.1f, hz1 + 0.1f), 0.08f, 1),
            };
        }

        static List<Rect> TownDecorExclusions()
        {
            var c = CafePosition; var h = HousePosition;
            var list = new List<Rect>
            {
                // カフェ（基礎の外面。間口2.5、奥行き2.25、基礎の出4ドット）と、そのまわり2ドット。2026-12-07 からは表の前のテラス（x −0.9375〜2.0、z 0.0625〜）も
                new Rect(c.x - 1.25f - 0.05f, c.z - 1.125f - 0.05f, 2.5f + 0.1f, 2.25f + 0.1f),
                new Rect(-0.9375f - 0.05f, LawnN - 0.01f, 2.0f + 0.9375f + 0.1f, (c.z - 1.125f) - LawnN + 0.02f),
                // 住宅01の中
                new Rect(h.x - 1.08f, h.z - 1.08f, 2.16f, 2.16f),
                // 住宅01の玄関の前（ドアの段から歩道まで）
                new Rect(h.x - 0.95f, LawnN - 0.01f, 0.9f, h.z - 1.0f - LawnN),
            };
            // 2026-12-07 建物と設備：新しい建物（TownBuildings_Spec）の床の範囲（Prefab のメッシュの範囲を向きに合わせて回し、まわり4ドット）。駐車場も含む
            foreach (var p in TownPlacementBuilder.Buildings().placements)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/{p.prefab}.prefab");
                var mf = prefab != null ? prefab.GetComponent<MeshFilter>() : null;
                if (mf == null || mf.sharedMesh == null) continue;
                var bb = mf.sharedMesh.bounds; var rot = Quaternion.Euler(0f, p.yaw, 0f);
                var min = Vector3.positiveInfinity; var max = Vector3.negativeInfinity;
                foreach (var sx in new[] { -1f, 1f }) foreach (var sz in new[] { -1f, 1f })
                {
                    var corner = p.position + rot * (bb.center + Vector3.Scale(bb.extents, new Vector3(sx, 0f, sz))) * p.scale;
                    min = Vector3.Min(min, corner); max = Vector3.Max(max, corner);
                }
                list.Add(new Rect(min.x - 0.03f, min.z - 0.03f, max.x - min.x + 0.06f, max.z - min.z + 0.06f));
            }
            return list;
        }
    }
}
