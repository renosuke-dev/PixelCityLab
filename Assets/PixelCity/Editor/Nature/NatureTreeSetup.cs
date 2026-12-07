using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 新しい樹木（街路樹・針葉樹・花の咲く木）と生け垣の設定値を作る（2026-12-07 Phase 2 塊C）。
    /// どれも、今の樹木（Tree01）か植え込み（Shrub01）の設定値を写して、値を変えたもの。形は今の樹木を作る処理（TreeBuilder）で作る。
    /// 設定値のアセットが既にあれば作り直さない（Inspector で変えた値を消さないため）。作り直すときはアセットを消してから実行する。
    /// 形の作り直しは、メニュー「PixelCity > 樹木を再生成」（樹木・生け垣の TreeSpec をすべて）と「PixelCity > 生け垣を再生成」。
    /// 新しい樹木の幹には、1マス128ドットの樹皮 tree_bark_02 を使う（Tree01 は tree_bark_01 のまま）。
    /// </summary>
    public static class NatureTreeSetup
    {
        const string Models = PixelAssetUtil.ModelFolder;
        const string Mats = PixelAssetUtil.MaterialFolder;

        [MenuItem("PixelCity/新しい樹木と生け垣の設定値を作る")]
        public static void Menu() => Debug.Log("[PixelCity] " + EnsureAll());

        public static string EnsureAll()
        {
            var log = new List<string>();
            var bark = PixelAssetUtil.EnsureLitMaterial("M_TreeBark02", "tree_bark_02.png");
            var coniferBright = CopyMaterial("M_TreeClumpBright", "M_TreeClumpConiferBright", "tree_clump_conifer_bright_01.png");
            var coniferDark = CopyMaterial("M_TreeClumpDark", "M_TreeClumpConiferDark", "tree_clump_conifer_dark_01.png");
            var blossom = CopyMaterial("M_TreeClumpBright", "M_TreeClumpBlossom", "tree_clump_blossom_01.png");

            log.Add(MakeTree("StreetTree01_Spec", s =>
            {
                // 小さい広葉樹（街路樹）：Tree01（高さ約7.3m）を0.55倍（約4m）。房の大きさは変えず、数を減らす
                ScaleTree(s, 0.55f, 1.15f);
                s.clumpOuterCount = 26; s.clumpInnerCount = 6;
                s.clumpWindSwayDots = 1.6f; s.seed = 3;
                s.barkMaterial = bark;
            }));
            log.Add(MakeTree("BlossomTree01_Spec", s =>
            {
                // 花の咲く木：Tree01 を0.68倍（約5m）。外側と上側に花の付いた房、内側と下側は今の暗い房（葉）
                ScaleTree(s, 0.68f, 1.1f);
                s.clumpOuterCount = 38; s.clumpInnerCount = 9;
                s.clumpWindSwayDots = 1.8f; s.seed = 4;
                s.barkMaterial = bark;
                s.clumpBrightMaterial = blossom;
            }));
            log.Add(MakeTree("Conifer01_Spec", s =>
            {
                // 針葉樹：高さ約9m（2.25）、円すい形。まっすぐな幹、枝は作らない（房に隠れるため）。
                // 影の芯（clusters）を下から上へ小さくなる5段に重ね、房はその外接する楕円体の上に、上ほど細く（clumpTopWidth 0.15）並べる
                s.trunk = new List<TrunkRing>
                {
                    new TrunkRing(0f, 0.08f), new TrunkRing(0.06f, 0.06f), new TrunkRing(0.6f, 0.05f),
                    new TrunkRing(1.2f, 0.038f), new TrunkRing(1.8f, 0.024f), new TrunkRing(2.15f, 0.012f),
                };
                s.branches = new List<BranchSpec>();
                s.clusters = new List<LeafClusterSpec>
                {
                    new LeafClusterSpec(new Vector3(0f, 0.55f, 0f), new Vector3(0.55f, 0.3f, 0.55f), 0f),
                    new LeafClusterSpec(new Vector3(0f, 0.95f, 0f), new Vector3(0.45f, 0.3f, 0.45f), 20f),
                    new LeafClusterSpec(new Vector3(0f, 1.35f, 0f), new Vector3(0.33f, 0.28f, 0.33f), 40f),
                    new LeafClusterSpec(new Vector3(0f, 1.7f, 0f), new Vector3(0.22f, 0.25f, 0.22f), 60f),
                    new LeafClusterSpec(new Vector3(0f, 2.0f, 0f), new Vector3(0.12f, 0.2f, 0.12f), 80f),
                };
                s.clumpOuterCount = 64; s.clumpInnerCount = 16;
                s.clumpTopWidth = 0.15f; s.clumpOpenBottom = -1f;
                s.clumpCrownScale = Vector3.one; s.clumpCrownOffset = Vector3.zero;
                s.clumpDarkBelow = -0.35f; s.clumpDarkInside = 0.5f;
                s.clumpWindSwayDots = 2f; s.seed = 5;
                s.barkMaterial = bark;
                s.clumpBrightMaterial = coniferBright; s.clumpDarkMaterial = coniferDark;
            }));

            // 生け垣の設定値
            string hedgePath = $"{Models}/Hedge01_Hedge.asset";
            if (AssetDatabase.LoadAssetAtPath<HedgeSpec>(hedgePath) == null)
            {
                AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<HedgeSpec>(), hedgePath);
                log.Add("作った：" + hedgePath);
            }
            AssetDatabase.SaveAssets();
            return string.Join("\n", log);
        }

        /// <summary>今のマテリアルを複製して、絵だけを替える。既にあれば変えない。</summary>
        public static Material CopyMaterial(string from, string to, string texture, Action<Material> tweak = null)
        {
            string path = $"{Mats}/{to}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m != null) return m;
            AssetDatabase.CopyAsset($"{Mats}/{from}.mat", path);
            m = AssetDatabase.LoadAssetAtPath<Material>(path);
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{PixelAssetUtil.TextureFolder}/{texture}");
            if (tex == null) Debug.LogWarning("[PixelCity] テクスチャがありません: " + texture);
            m.SetTexture("_BaseMap", tex);
            m.SetTexture("_MainTex", tex);
            tweak?.Invoke(m);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>Tree01 の設定値を写して作る。既にあれば変えない。</summary>
        static string MakeTree(string name, Action<TreeSpec> configure)
        {
            string path = $"{Models}/{name}.asset";
            if (AssetDatabase.LoadAssetAtPath<TreeSpec>(path) != null) return "そのまま：" + path;
            var src = AssetDatabase.LoadAssetAtPath<TreeSpec>($"{Models}/Tree01_Spec.asset");
            var spec = ScriptableObject.CreateInstance<TreeSpec>();
            EditorUtility.CopySerialized(src, spec);
            configure(spec);
            AssetDatabase.CreateAsset(spec, path);
            return "作った：" + path;
        }

        /// <summary>幹・枝・房の芯の位置と大きさを k 倍にする。幹と枝の太さは k×thick 倍。</summary>
        static void ScaleTree(TreeSpec s, float k, float thick)
        {
            var trunk = new List<TrunkRing>();
            foreach (var r in s.trunk) trunk.Add(new TrunkRing(r.height * k, r.radius * k * thick, r.offset.x * k, r.offset.y * k));
            s.trunk = trunk;
            var branches = new List<BranchSpec>();
            foreach (var b in s.branches) branches.Add(new BranchSpec(b.startHeight * k, b.tip * k, b.baseRadius * k * thick, b.tipRadius * k * thick));
            s.branches = branches;
            var clusters = new List<LeafClusterSpec>();
            foreach (var c in s.clusters) clusters.Add(new LeafClusterSpec(c.center * k, c.radii * k, c.yaw) { cardCount = c.cardCount, extraCards = new List<Vector2>(c.extraCards) });
            s.clusters = clusters;
        }

        // ---- 生け垣 ----

        [MenuItem("PixelCity/生け垣を再生成")]
        public static void HedgeMenu()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:HedgeSpec", new[] { "Assets/PixelCity" }))
                Debug.Log("[PixelCity] " + BuildHedge(AssetDatabase.LoadAssetAtPath<HedgeSpec>(AssetDatabase.GUIDToAssetPath(guid))));
            AssetDatabase.SaveAssets();
        }

        /// <summary>
        /// 生け垣：植え込み（Shrub01_Spec）を写し、小さな房の塊（芯）を X 方向に直線に並べた TreeSpec を作って、樹木を作る処理で形にする。
        /// 芯ごとに房を並べる（PerCore）。芯の位置と大きさは、乱数で少しだけずらす（均等に見えすぎないように）。
        /// </summary>
        public static string BuildHedge(HedgeSpec h)
        {
            string hp = AssetDatabase.GetAssetPath(h);
            string baseName = h.name.EndsWith("_Hedge") ? h.name.Substring(0, h.name.Length - 6) : h.name;
            string path = $"{System.IO.Path.GetDirectoryName(hp).Replace('\\', '/')}/{baseName}_Spec.asset";
            var spec = AssetDatabase.LoadAssetAtPath<TreeSpec>(path);
            bool isNew = spec == null;
            if (isNew) spec = ScriptableObject.CreateInstance<TreeSpec>();
            EditorUtility.CopySerialized(AssetDatabase.LoadAssetAtPath<TreeSpec>($"{Models}/Shrub01_Spec.asset"), spec);
            spec.name = baseName + "_Spec";
            int n = Mathf.Max(1, Mathf.CeilToInt(h.length / Mathf.Max(0.05f, h.spacing)));
            float step = n > 1 ? (h.length - 2f * h.segmentRadii.x) / (n - 1) : 0f;
            var rnd = new System.Random(h.seed * 31 + 5);
            float J() => (float)rnd.NextDouble() * 2f - 1f;
            spec.clusters = new List<LeafClusterSpec>();
            for (int i = 0; i < n; i++)
            {
                float x = -h.length * 0.5f + h.segmentRadii.x + i * step + J() * 0.03f;
                var radii = Vector3.Scale(h.segmentRadii, new Vector3(1f + J() * 0.1f, 1f + J() * 0.1f, 1f + J() * 0.1f));
                spec.clusters.Add(new LeafClusterSpec(new Vector3(x, h.centerHeight + J() * 0.01f, J() * 0.015f), radii, J() * 30f));
            }
            float rAvg = (h.segmentRadii.x + h.segmentRadii.y + h.segmentRadii.z) / 3f;
            spec.clumpLayout = ClumpLayout.PerCore;
            spec.clumpsPerCore = h.clumpsPerSegment / ((rAvg / 0.27f) * (rAvg / 0.27f)); // TreeBuilder の数え方（平均の半径0.27の芯でこの数）に合わせる
            spec.clumpShell = 0.7f;
            spec.clumpAtCoreCenter = true;
            spec.clumpCrownScale = Vector3.one;
            spec.clumpCrownOffset = Vector3.zero;
            spec.clumpGroups = Mathf.Clamp(Mathf.RoundToInt(h.length / 0.6f), 1, 8);
            spec.seed = h.seed;
            if (isNew) AssetDatabase.CreateAsset(spec, path); else EditorUtility.SetDirty(spec);
            var prefab = TreeBuilder.Build(spec);
            return $"生け垣：{AssetDatabase.GetAssetPath(prefab)}（長さ {h.length}、芯 {n}、芯1つあたりの房 {h.clumpsPerSegment}＋中心1）";
        }
    }
}
