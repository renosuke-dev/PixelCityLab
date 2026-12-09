using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using T = PixelCity.EditorTools.TownLayoutBase;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 標準の街のシーンを作る（2026-12-07 街への配置。2026-12-08 まとめ作業 塊B で、街ごとの配置 TownLayoutBase を受け取るようにした）。
    /// - 32棟の標準の街（2026-12-09 塊D で前の標準になった）：StandardTownLayout → Scenes/StandardTown_20261208.unity（メニュー「PixelCity > 前の標準（2026-12-08） > 標準の街を作り直す」）
    /// - 前回の13棟の街：StandardTown13Layout → Scenes/StandardTown13.unity（メニュー「PixelCity > 13棟の街（前回の標準の街）を作り直す」。重さを比べるために残した）
    /// TownLab と同じく、標準のシーン GraphicsLab の複製から始める（光、画面効果、カメラ、風は同じ設定）。GraphicsLab の庭の物（地面、草花、樹木、植え込み、住宅01）は外す。
    /// 配置は設定値（Art/Models の（頭）Buildings_Spec・（頭）Props_Spec：TownPlacementSpec、（頭）Nature_Spec：TownNatureSpec）から置く。
    /// 設定値が無ければ、配置のクラスの値から作る。配置のクラスを変えたら、メニュー「…の配置を、コードの値で入れ直す」で入れ直す。
    /// 芝生の短い草（（頭）Decor_Spec。草花の配置の仕組み）は、GraphicsLab の LabDecor_Spec と同じ板・密度で、置く範囲だけをこの街に合わせる（種は固定）。
    /// </summary>
    public static class StandardTownBuilder
    {
        const string SourceScene = "Assets/PixelCity/Scenes/GraphicsLab.unity";
        const string M = PixelAssetUtil.ModelFolder;
        static readonly string[] RemoveRoots = { "LabGround", "LabDecor", "Tree01", "植え込み", "House01" };

        public static readonly StandardTownLayout Town = new StandardTownLayout();
        public static readonly StandardTown13Layout Town13 = new StandardTown13Layout();
        public static string ScenePath => Town.ScenePath;

        public static string BuildingsSpecPath(T L) => $"{M}/{L.Prefix}Buildings_Spec.asset";
        public static string PropsSpecPath(T L) => $"{M}/{L.Prefix}Props_Spec.asset";
        public static string NatureSpecPath(T L) => $"{M}/{L.Prefix}Nature_Spec.asset";
        public static string DecorSpecPath(T L) => $"{M}/{L.Prefix}Decor_Spec.asset";
        public static string VehiclesSpecPath(T L) => $"{M}/{L.Prefix}Vehicles_Spec.asset";
        public static string PeopleSpecPath(T L) => $"{M}/{L.Prefix}People_Spec.asset";

        [MenuItem("PixelCity/前の標準（2026-12-08）/標準の街を作り直す")]
        public static void RebuildMenu() => RebuildMenuFor(Town);
        [MenuItem("PixelCity/13棟の街（前回の標準の街）を作り直す")]
        public static void Rebuild13Menu() => RebuildMenuFor(Town13);

        static void RebuildMenuFor(T L)
        {
            if (!EditorUtility.DisplayDialog(L.Title + "を作り直す", L.ScenePath + " を、GraphicsLab の複製から作り直します（手で加えた変更は消えます）。建物・設備・自然物の形も作り直します。", "作り直す", "やめる")) return;
            Debug.Log("[PixelCity] " + Rebuild(L, true));
        }

        [MenuItem("PixelCity/前の標準（2026-12-08）/標準の街の配置を、コードの値で入れ直す")]
        public static void ResetMenu() => Debug.Log("[PixelCity] " + ResetSpecs(Town));
        [MenuItem("PixelCity/13棟の街の配置を、コードの値で入れ直す")]
        public static void Reset13Menu() => Debug.Log("[PixelCity] " + ResetSpecs(Town13));

        public static string ResetSpecs(T L)
        {
            var b = LoadOrCreate<TownPlacementSpec>(BuildingsSpecPath(L)); b.rootName = "建物"; b.placements = L.Buildings(); EditorUtility.SetDirty(b);
            var p = LoadOrCreate<TownPlacementSpec>(PropsSpecPath(L)); p.rootName = "設備"; p.placements = L.Props(); EditorUtility.SetDirty(p);
            var n = LoadOrCreate<TownNatureSpec>(NatureSpecPath(L)); n.placements = L.NaturePlacements(); n.patches = L.NaturePatches(); EditorUtility.SetDirty(n);
            // 2026-12-08 塊C：車と人物（無い街では設定値を作らない）
            int cars = 0, people = 0;
            if (L.Vehicles().Count > 0) { var v = LoadOrCreate<TownPlacementSpec>(VehiclesSpecPath(L)); v.rootName = "車"; v.placements = L.Vehicles(); cars = v.placements.Count; EditorUtility.SetDirty(v); }
            if (L.People().Count > 0) { var h = LoadOrCreate<TownPlacementSpec>(PeopleSpecPath(L)); h.rootName = "人物"; h.placements = L.People(); people = h.placements.Count; EditorUtility.SetDirty(h); }
            AssetDatabase.SaveAssets();
            return $"{L.Title}：配置の設定値を入れ直した：建物 {b.placements.Count}、設備 {p.placements.Count}、自然物 {n.placements.Count}・草花のまとまり {n.patches.Count}、車 {cars}、人物 {people}";
        }

        static TS LoadOrCreate<TS>(string path) where TS : ScriptableObject
        {
            var a = AssetDatabase.LoadAssetAtPath<TS>(path);
            if (a != null) return a;
            a = ScriptableObject.CreateInstance<TS>();
            AssetDatabase.CreateAsset(a, path);
            return a;
        }

        /// <summary>32棟の標準の街を作り直す（前の名前のまま残した入口）。</summary>
        public static string Rebuild(bool rebuildAssets) => Rebuild(Town, rebuildAssets);

        /// <summary>シーンを作り直す。rebuildAssets：建物・設備・自然物の形も作り直す（TownLab の作り直しと同じ一式）。</summary>
        public static string Rebuild(T L, bool rebuildAssets)
        {
            var log = new List<string>();
            if (rebuildAssets)
            {
                BuildingSetup.BuildAll();
                StreetPropsBuilder.BuildAll();
                log.Add(TownNatureBuilder.BuildAssets().Split('\n').Length + " 個の自然物の形を作り直した");
            }
            if (AssetDatabase.LoadAssetAtPath<TownPlacementSpec>(BuildingsSpecPath(L)) == null) log.Add(ResetSpecs(L));
            StandardTownGround.Build(L);
            StandardTownGround.BuildRoadLines(L);
            var decor = EnsureDecorSpec(L);
            LabDecorBuilder.Build(decor);
            AssetDatabase.SaveAssets();

            TownLabBuilder.CopySceneKeepGuid(SourceScene, L.ScenePath);
            var scene = EditorSceneManager.OpenScene(L.ScenePath, OpenSceneMode.Single);
            foreach (var go in scene.GetRootGameObjects())
                if (RemoveRoots.Contains(go.name)) { log.Add("外した：" + go.name); Object.DestroyImmediate(go); }
            Place(StandardTownGround.GroundPrefab(L));
            Place($"{PixelAssetUtil.PrefabFolder}/{L.Prefix}Decor.prefab");
            log.Add(PlaceInOpenScene(L));
            if (L.HasEffects) log.Add(TownEffectsBuilder.BuildAll(L));
            if (L.UsesTownSun) log.Add(LightPresets.SetupTownScene()); // 2026-12-08 光の反映 塊A：太陽を時刻から計算する街の光（夕方 16:30）

            var rig = Object.FindFirstObjectByType<CameraRig>();
            rig.homeFocus = L.HomeFocus;
            rig.homeYaw = L.HomeYaw;
            rig.overview.distance = L.OverviewDistance;
            rig.overviewFocusOffset = L.OverviewFocusOffset;
            rig.ApplyStreet();
            EditorUtility.SetDirty(rig);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            log.Add("保存：" + L.ScenePath);
            return string.Join("\n", log);
        }

        static void Place(string path)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, EditorSceneManager.GetActiveScene());
            go.transform.position = Vector3.zero;
        }

        /// <summary>開いているシーンの子「建物」「設備」「自然物」を作り直す。</summary>
        public static string PlaceInOpenScene(T L)
        {
            var scene = EditorSceneManager.GetActiveScene();
            var log = new List<string>();
            foreach (var spec in new[] { BuildingsSpecPath(L), PropsSpecPath(L), VehiclesSpecPath(L), PeopleSpecPath(L) }.Select(AssetDatabase.LoadAssetAtPath<TownPlacementSpec>).Where(s => s != null))
            {
                var root = NewRoot(scene, spec.rootName);
                int n = spec.placements.Count(p => TownNatureBuilder.PlacePrefab(p, root.transform) != null);
                log.Add($"{spec.rootName}：Prefab {n}個");
            }
            var nature = AssetDatabase.LoadAssetAtPath<TownNatureSpec>(NatureSpecPath(L));
            TownNatureBuilder.EnsureMaterials(nature);
            var nroot = NewRoot(scene, TownNatureBuilder.RootName);
            int prefabs = nature.placements.Count(p => TownNatureBuilder.PlacePrefab(p, nroot.transform) != null), cards = 0;
            foreach (var patch in nature.patches) cards += TownNatureBuilder.PlacePatch(nature, patch, nroot.transform).cards.Count;
            log.Add($"自然物：Prefab {prefabs}個、草・花の板のまとまり {nature.patches.Count}（板 {cards}枚）");
            return string.Join("、", log);
        }

        static GameObject NewRoot(UnityEngine.SceneManagement.Scene scene, string name)
        {
            foreach (var old in scene.GetRootGameObjects().Where(g => g.name == name).ToList()) Object.DestroyImmediate(old);
            var root = new GameObject(name);
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, scene);
            return root;
        }

        // ---- 芝生の短い草 ----
        /// <summary>短い草を敷く範囲：マップと、そのまわり2マス（L2 で見える所。L1 では草は出さない）。</summary>
        const float DecorMargin = 2f;

        public static LabDecorSpec EnsureDecorSpec(T L)
        {
            var lab = AssetDatabase.LoadAssetAtPath<LabDecorSpec>(M + "/LabDecor_Spec.asset");
            string path = DecorSpecPath(L);
            var spec = AssetDatabase.LoadAssetAtPath<LabDecorSpec>(path);
            bool isNew = spec == null;
            if (isNew) spec = ScriptableObject.CreateInstance<LabDecorSpec>();
            EditorUtility.CopySerialized(lab, spec);
            spec.name = L.Prefix + "Decor_Spec";
            spec.seed = L.DecorSeed;
            spec.areas = DecorAreas(L);
            spec.exclusions = DecorExclusions(L);
            if (isNew) AssetDatabase.CreateAsset(spec, path);
            else EditorUtility.SetDirty(spec);
            return spec;
        }

        static DecorArea Lawn(string label, float x0, float z0, float x1, float z1) => new DecorArea
        {
            label = label, shape = DecorAreaShape.Band, min = new Vector2(x0, z0), max = new Vector2(x1, z1),
            bundles = Mathf.RoundToInt((x1 - x0) * (z1 - z0) * 40f), tuftsPerBundle = new Vector2Int(1, 1), bundleRadius = 0f, flowerRatio = 0f,
            kind = DecorKind.Short, scaleRange = Vector2.one, yaw = -1f, variantRange = new Vector2Int(0, 1), cross = false, place = true,
        };

        static DecorArea Edge(string label, float x0, float z0, float x1, float z1, float yaw) => new DecorArea
        {
            label = label, shape = DecorAreaShape.Band, min = new Vector2(x0, z0), max = new Vector2(x1, z1),
            bundles = Mathf.RoundToInt(Mathf.Max(x1 - x0, z1 - z0) * 30f), tuftsPerBundle = new Vector2Int(1, 1), bundleRadius = 0f, flowerRatio = 0f,
            kind = DecorKind.Short, scaleRange = Vector2.one, yaw = yaw, yawJitter = 25f, variantRange = new Vector2Int(2, 3), cross = false, place = true,
        };

        /// <summary>升ごとの芝生（短い草1マス40本）と、歩道との境目（1unitあたり30本）。TownLab と同じ密度。</summary>
        static List<DecorArea> DecorAreas(T L)
        {
            var list = new List<DecorArea>();
            var xs = new List<float> { -DecorMargin }; foreach (var x in L.RoadX) { xs.Add(x - T.HalfLane - T.Side); xs.Add(x + T.HalfLane + T.Side); } xs.Add(L.Width + DecorMargin);
            var zs = new List<float> { -DecorMargin }; foreach (var z in L.RoadZ) { zs.Add(z - T.HalfLane - T.Side); zs.Add(z + T.HalfLane + T.Side); } zs.Add(L.Depth + DecorMargin);
            for (int i = 0; i + 1 < xs.Count; i += 2)
                for (int j = 0; j + 1 < zs.Count; j += 2)
                {
                    float x0 = xs[i], x1 = xs[i + 1], z0 = zs[j], z1 = zs[j + 1];
                    string n = $"升{i / 2}{j / 2}";
                    list.Add(Lawn($"芝生（{n}）", x0, z0, x1, z1));
                    if (j > 0) list.Add(Edge($"歩道との境（{n}・南）", x0, z0 - 0.005f, x1, z0 + 0.03f, 0f));
                    if (j + 2 < zs.Count) list.Add(Edge($"歩道との境（{n}・北）", x0, z1 - 0.03f, x1, z1 + 0.005f, 0f));
                    if (i > 0) list.Add(Edge($"歩道との境（{n}・西）", x0 - 0.005f, z0, x0 + 0.03f, z1, 90f));
                    if (i + 2 < xs.Count) list.Add(Edge($"歩道との境（{n}・東）", x1 - 0.03f, z0, x1 + 0.005f, z1, 90f));
                }
            return list;
        }

        /// <summary>短い草を置かない範囲：舗装、建物（Prefab のメッシュの範囲を向きに合わせて回し、まわり4ドット）。</summary>
        static List<Rect> DecorExclusions(T L)
        {
            var list = new List<Rect>();
            foreach (var p in L.Paves()) list.Add(new Rect(p.rect.x - 0.01f, p.rect.y - 0.01f, p.rect.width + 0.02f, p.rect.height + 0.02f));
            foreach (var p in L.Buildings()) list.Add(Footprint(p, 0.03f));
            return list;
        }

        /// <summary>置いた Prefab の、上から見た範囲（子のメッシュを含む）。</summary>
        public static Rect Footprint(NaturePlacement p, float margin)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/{p.prefab}.prefab");
            var r = LocalFootprint(prefab, p.yaw, p.scale);
            return Rect.MinMaxRect(p.position.x + r.xMin - margin, p.position.z + r.yMin - margin, p.position.x + r.xMax + margin, p.position.z + r.yMax + margin);
        }

        /// <summary>Prefab を原点に、向き yaw・倍率 scale で置いたときの、上から見た範囲（x、z）。</summary>
        public static Rect LocalFootprint(GameObject prefab, float yaw, float scale = 1f)
        {
            var min = Vector3.positiveInfinity; var max = Vector3.negativeInfinity;
            var rot = Quaternion.Euler(0f, yaw, 0f);
            foreach (var mf in prefab.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                var bb = mf.sharedMesh.bounds; var m = mf.transform.localToWorldMatrix;
                foreach (var sx in new[] { -1f, 1f }) foreach (var sz in new[] { -1f, 1f })
                {
                    var local = m.MultiplyPoint(bb.center + Vector3.Scale(bb.extents, new Vector3(sx, 0f, sz)));
                    var w = rot * local * scale;
                    min = Vector3.Min(min, w); max = Vector3.Max(max, w);
                }
            }
            return Rect.MinMaxRect(min.x, min.z, max.x, max.z);
        }
    }
}
