using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// LabDecorSpec（設定値）から GraphicsLab の草の房と小花を作る。検証シーン専用。
    /// 範囲を chunkSize 四方の区画に分け、区画ごとに1つのメッシュ（サブメッシュ0＝草、1＝花）と LOD Group を作る。
    /// Prefabs/LabDecor.prefab の子「Chunk_x_z」が区画。メッシュは Art/Models/LabDecor/ に区画ごとに保存する。
    /// 置き直しは、設定値を変えてメニュー「PixelCity/草花を再配置」を1回実行する。
    ///
    /// 陰影：法線はすべて真上（地面と同じ）。下の芝生と同じ明るさになる。
    /// 影：受けるが、落とさない（LabDecorSpec.castShadows）。
    /// 遠いとき：LOD Group（LOD0＝この区画、その下は Culled）。1unitが hideBelowPixelsPerUnit 画素より小さく映ると消える。
    /// </summary>
    public static class LabDecorBuilder
    {
        public const int SubGrass = 0;
        public const int SubFlower = 1;

        const string SpecPath = PixelAssetUtil.ModelFolder + "/LabDecor_Spec.asset";
        const string OldMeshPath = PixelAssetUtil.ModelFolder + "/LabDecor_Mesh.asset";
        const string ChunkPrefix = "Chunk_";
        const string ShortChildName = "Short";
        const string TuftsChildName = "Tufts";

        /// <summary>
        /// 設定値の置き場所と名前から、区画のメッシュのフォルダとPrefabの場所を決める（住宅・樹木と同じ決め方）。
        /// 例：Art/Models/LabDecor_Spec.asset → メッシュ Art/Models/LabDecor/、Prefab Prefabs/LabDecor.prefab。
        /// </summary>
        static void OutputPaths(LabDecorSpec spec, out string meshFolder, out string baseName, out string prefabPath)
        {
            string specPath = AssetDatabase.GetAssetPath(spec);
            string folder = Path.GetDirectoryName(specPath).Replace('\\', '/');
            baseName = spec.name.EndsWith("_Spec") ? spec.name.Substring(0, spec.name.Length - 5) : spec.name;
            meshFolder = $"{folder}/{baseName}";
            prefabPath = $"{PixelAssetUtil.PrefabFolder}/{baseName}.prefab";
        }

        [MenuItem("PixelCity/草花を再配置")]
        public static void Regenerate()
        {
            var guids = AssetDatabase.FindAssets("t:LabDecorSpec", new[] { "Assets/PixelCity" });
            if (guids.Length == 0)
            {
                var created = ScriptableObject.CreateInstance<LabDecorSpec>();
                AssetDatabase.CreateAsset(created, SpecPath);
                guids = new[] { AssetDatabase.AssetPathToGUID(SpecPath) };
                Debug.Log($"[PixelCity] 草花の設定値を作りました: {SpecPath}");
            }
            foreach (var guid in guids)
            {
                var spec = AssetDatabase.LoadAssetAtPath<LabDecorSpec>(AssetDatabase.GUIDToAssetPath(guid));
                var prefab = Build(spec);
                Debug.Log($"[PixelCity] 草花を再配置しました: {AssetDatabase.GetAssetPath(prefab)}");
            }
            AssetDatabase.SaveAssets();
        }

        public static GameObject Build(LabDecorSpec spec)
        {
            EnsureMaterials(spec);
            OutputPaths(spec, out string meshFolder, out string baseName, out string prefabPath);

            // 株を区画ごとに分けて組み立てる
            var chunks = new SortedDictionary<Vector2Int, PixelMeshBuilder>(new KeyOrder());
            var shortChunks = new SortedDictionary<Vector2Int, PixelMeshBuilder>(new KeyOrder());
            var tuftBillboards = new SortedDictionary<Vector2Int, List<PixelCity.PixelBillboards.Card>>(new KeyOrder());
            var scratch = new PixelMeshBuilder(2); // place＝OFF の範囲：乱数を置いたときと同じだけ使うための捨て場所
            var rnd = new System.Random(spec.seed * 7919);
            int placed = 0, flowers = 0, skipped = 0, shortPlaced = 0, cards = 0, shortCards = 0;
            var variantCount = new int[Mathf.Max(1, spec.grassVariants)];
            foreach (var area in spec.areas)
            {
                bool isShort = area.kind == DecorKind.Short;
                bool weighted = area.variantWeights != null && area.variantWeights.Count > 0;
                for (int i = 0; i < area.bundles; i++)
                {
                    Vector2 bundleCenter = Sample(area, rnd);
                    int tufts = rnd.Next(area.tuftsPerBundle.x, Mathf.Max(area.tuftsPerBundle.x, area.tuftsPerBundle.y) + 1);
                    for (int k = 0; k < tufts; k++)
                    {
                        // 束の中心のまわりに散らす（中心寄りに多く）
                        float a = (float)rnd.NextDouble() * Mathf.PI * 2f;
                        float r = area.bundleRadius * Mathf.Sqrt((float)rnd.NextDouble());
                        Vector2 xz = bundleCenter + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
                        // 向き：全方向（十字なので 0〜180°）、または決めた向き±ばらつき
                        float yaw = area.yaw < 0f ? (float)rnd.NextDouble() * 180f : area.yaw + ((float)rnd.NextDouble() * 2f - 1f) * area.yawJitter;
                        bool flower = rnd.NextDouble() < area.flowerRatio;
                        // 大きさの倍率（範囲を決めたときだけ乱数を使う。前の作りと同じ並びを保つため）
                        float scale = area.scaleRange.x == area.scaleRange.y ? area.scaleRange.x
                            : Mathf.Lerp(area.scaleRange.x, area.scaleRange.y, (float)rnd.NextDouble());
                        // 重み付きの絵（2026-12-06 自然物の作り込み1）：1株に1つの絵。花の絵（flowerMaterial）は使わない
                        int forced = weighted ? PickWeighted(area.variantWeights, rnd) : -1;
                        if (weighted) flower = false;
                        if (Excluded(spec, xz)) { skipped++; continue; }

                        var key = new Vector2Int(Mathf.FloorToInt(xz.x / spec.chunkSize), Mathf.FloorToInt(xz.y / spec.chunkSize));
                        Vector3 origin = ChunkOrigin(spec, key);
                        if (!area.place)
                        {
                            // 置かない範囲：乱数だけを、置いたときと同じだけ使う（後ろの範囲の並びを変えないため）
                            AddCard(spec, area, scratch, xz, origin, yaw, isShort ? 0 : flower ? SubFlower : SubGrass, isShort, scale, rnd, forced);
                            if (area.cross) AddCard(spec, area, scratch, xz, origin, yaw + 90f, SubGrass, isShort, scale, rnd, forced);
                            continue;
                        }
                        if (!isShort && spec.tuftFacing == TuftFacing.VerticalBillboard)
                        {
                            // 縦軸のまわりにだけカメラを向く板1枚（区画の子「Tufts」）
                            if (!chunks.ContainsKey(key)) chunks[key] = new PixelMeshBuilder(2);
                            if (!tuftBillboards.TryGetValue(key, out var list)) tuftBillboards[key] = list = new List<PixelCity.PixelBillboards.Card>();
                            list.Add(BillboardCard(spec, area, xz, origin, flower ? SubFlower : SubGrass, scale, rnd, forced));
                            // 十字のときの2枚目の分の乱数も使う（Cross と同じ株・同じ絵の並びにして比べられるように）
                            if (area.cross) AddCard(spec, area, scratch, xz, origin, yaw + 90f, SubGrass, false, scale, rnd, forced);
                            if (forced >= 0 && forced < variantCount.Length) variantCount[forced]++;
                            cards++;
                            placed++;
                            if (flower) flowers++;
                            continue;
                        }
                        if (isShort)
                        {
                            if (!shortChunks.TryGetValue(key, out var sb)) shortChunks[key] = sb = new PixelMeshBuilder(1);
                            AddCard(spec, area, sb, xz, origin, yaw, 0, true, scale, rnd);
                            shortCards++;
                            if (area.cross) { AddCard(spec, area, sb, xz, origin, yaw + 90f, 0, true, scale, rnd); shortCards++; }
                            shortPlaced++;
                            continue;
                        }
                        if (!chunks.TryGetValue(key, out var b)) chunks[key] = b = new PixelMeshBuilder(2);
                        // 花の株は「花の板＋草の板」、草の株は「草の板2枚」。重み付きの絵なら2枚とも同じ絵
                        AddCard(spec, area, b, xz, origin, yaw, flower ? SubFlower : SubGrass, false, scale, rnd, forced);
                        cards++;
                        if (area.cross) { AddCard(spec, area, b, xz, origin, yaw + 90f, SubGrass, false, scale, rnd, forced); cards++; }
                        if (forced >= 0 && forced < variantCount.Length) variantCount[forced]++;
                        placed++;
                        if (flower) flowers++;
                    }
                }
            }
            // 短い草だけの区画にも、草の房のメッシュ（空）を用意する
            foreach (var key in shortChunks.Keys) if (!chunks.ContainsKey(key)) chunks[key] = new PixelMeshBuilder(2);

            // 区画ごとのメッシュを保存する（使わなくなった区画のメッシュは消す）
            if (!AssetDatabase.IsValidFolder(meshFolder))
                AssetDatabase.CreateFolder(Path.GetDirectoryName(meshFolder).Replace('\\', '/'), Path.GetFileName(meshFolder));
            var meshes = new Dictionary<Vector2Int, Mesh>();
            var shortMeshes = new Dictionary<Vector2Int, Mesh>();
            var keep = new HashSet<string>();
            foreach (var pair in chunks)
            {
                string path = $"{meshFolder}/{baseName}_{ChunkName(pair.Key)}.asset";
                meshes[pair.Key] = PixelAssetUtil.SaveMesh(pair.Value, path);
                keep.Add(path);
            }
            foreach (var pair in shortChunks)
            {
                string path = $"{meshFolder}/{baseName}_{ChunkName(pair.Key)}_Short.asset";
                shortMeshes[pair.Key] = PixelAssetUtil.SaveMesh(pair.Value, path);
                keep.Add(path);
            }
            // カメラを向く草の房のメッシュ（決まった向きに並べた形。再生中・編集中は PixelBillboards がカメラごとにメモリの上で書き換える）
            var tuftMeshes = new Dictionary<Vector2Int, Mesh>();
            foreach (var key in tuftBillboards.Keys)
            {
                string path = $"{meshFolder}/{baseName}_{ChunkName(key)}_Tufts.asset";
                tuftMeshes[key] = PixelAssetUtil.SaveMesh(new PixelMeshBuilder(2), path);
                keep.Add(path);
            }
            foreach (var guid in AssetDatabase.FindAssets("t:Mesh", new[] { meshFolder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!keep.Contains(path)) AssetDatabase.DeleteAsset(path);
            }

            var prefab = SavePrefab(spec, meshes, shortMeshes, tuftBillboards, tuftMeshes, prefabPath, baseName);
            if (AssetDatabase.LoadAssetAtPath<Mesh>(OldMeshPath) != null) AssetDatabase.DeleteAsset(OldMeshPath); // 区画に分ける前のメッシュ

            string shortInfo = shortPlaced > 0 ? $"、短い草 {shortPlaced}株（板 {shortCards}枚）" : "";
            string variantInfo = "";
            foreach (var n in variantCount) if (n > 0) { variantInfo = "、重み付きの絵の株数 [" + string.Join(", ", variantCount) + "]"; break; }
            Debug.Log($"[PixelCity] 草花：{placed}株（板 {cards}枚、うち花 {flowers}株、置かない範囲で除いた株 {skipped}）{shortInfo}{variantInfo}、区画 {chunks.Count}");
            return prefab;
        }

        /// <summary>ルート（描画なし）の下に、区画ごとの子（MeshFilter・MeshRenderer・LODGroup）を持つPrefabを作る。</summary>
        static GameObject SavePrefab(LabDecorSpec spec, Dictionary<Vector2Int, Mesh> meshes, Dictionary<Vector2Int, Mesh> shortMeshes,
            SortedDictionary<Vector2Int, List<PixelCity.PixelBillboards.Card>> tuftBillboards, Dictionary<Vector2Int, Mesh> tuftMeshes, string prefabPath, string rootName)
        {
            bool exists = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath) != null;
            GameObject root = exists ? PrefabUtility.LoadPrefabContents(prefabPath) : new GameObject(rootName);
            try
            {
                // 区画に分ける前はルートに描画を持っていた。今はルートには持たない
                var oldRenderer = root.GetComponent<MeshRenderer>();
                if (oldRenderer != null) Object.DestroyImmediate(oldRenderer);
                var oldFilter = root.GetComponent<MeshFilter>();
                if (oldFilter != null) Object.DestroyImmediate(oldFilter);

                // 使わなくなった区画を消す
                var names = new HashSet<string>();
                foreach (var key in meshes.Keys) names.Add(ChunkPrefix + ChunkName(key));
                for (int i = root.transform.childCount - 1; i >= 0; i--)
                {
                    var child = root.transform.GetChild(i);
                    if (child.name.StartsWith(ChunkPrefix) && !names.Contains(child.name)) Object.DestroyImmediate(child.gameObject);
                }

                float transition = spec.LodTransitionHeight(QualitySettings.lodBias);
                foreach (var pair in meshes)
                {
                    string name = ChunkPrefix + ChunkName(pair.Key);
                    var t = root.transform.Find(name);
                    if (t == null)
                    {
                        t = new GameObject(name).transform;
                        t.SetParent(root.transform, false);
                    }
                    t.localPosition = ChunkOrigin(spec, pair.Key);
                    t.localRotation = Quaternion.identity;
                    t.localScale = Vector3.one;

                    var filter = t.GetComponent<MeshFilter>();
                    if (filter == null) filter = t.gameObject.AddComponent<MeshFilter>();
                    var renderer = t.GetComponent<MeshRenderer>();
                    if (renderer == null) renderer = t.gameObject.AddComponent<MeshRenderer>();
                    filter.sharedMesh = pair.Value;
                    renderer.sharedMaterials = new[] { spec.grassMaterial, spec.flowerMaterial };
                    renderer.shadowCastingMode = spec.castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                    renderer.receiveShadows = true;
                    var lodRenderers = new List<Renderer> { renderer };

                    // 短い草：子「Short」に別の Renderer（影を落とすかを草の房と別に決めるため）
                    var shortChild = t.Find(ShortChildName);
                    if (shortMeshes.TryGetValue(pair.Key, out var shortMesh))
                    {
                        if (shortChild == null)
                        {
                            shortChild = new GameObject(ShortChildName).transform;
                            shortChild.SetParent(t, false);
                        }
                        var sf = shortChild.GetComponent<MeshFilter>();
                        if (sf == null) sf = shortChild.gameObject.AddComponent<MeshFilter>();
                        var sr = shortChild.GetComponent<MeshRenderer>();
                        if (sr == null) sr = shortChild.gameObject.AddComponent<MeshRenderer>();
                        sf.sharedMesh = shortMesh;
                        sr.sharedMaterials = new[] { spec.shortMaterial };
                        sr.shadowCastingMode = spec.shortCastShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                        sr.receiveShadows = true;
                        lodRenderers.Add(sr);
                    }
                    else if (shortChild != null) Object.DestroyImmediate(shortChild.gameObject);

                    // 縦軸のまわりにカメラを向く草の房：子「Tufts」。
                    // 2026-12-06 自然物の作り込み2：MeshRenderer で描き（メッシュは実行時に PixelBillboards が入れる。Prefab では空）、
                    // 区画の LOD Group に入れる。遠いときは、ほかの草と同じく0.5秒かけて少しずつ消える
                    var tuftChild = t.Find(TuftsChildName);
                    if (tuftBillboards.TryGetValue(pair.Key, out var tuftCards))
                    {
                        if (tuftChild == null)
                        {
                            tuftChild = new GameObject(TuftsChildName).transform;
                            tuftChild.SetParent(t, false);
                        }
                        var tf = tuftChild.GetComponent<MeshFilter>();
                        if (tf == null) tf = tuftChild.gameObject.AddComponent<MeshFilter>();
                        var tr = tuftChild.GetComponent<MeshRenderer>();
                        if (tr == null) tr = tuftChild.gameObject.AddComponent<MeshRenderer>();
                        tr.sharedMaterials = new[] { spec.grassMaterial, spec.flowerMaterial };
                        tr.shadowCastingMode = spec.castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                        tr.receiveShadows = true;
                        lodRenderers.Add(tr);
                        var bb = tuftChild.GetComponent<PixelCity.PixelBillboards>();
                        if (bb == null) bb = tuftChild.gameObject.AddComponent<PixelCity.PixelBillboards>();
                        bb.facing = PixelCity.PixelBillboards.FacingMode.VerticalAxis;
                        bb.pivot = PixelCity.PixelBillboards.PivotMode.Bottom;
                        bb.cards = tuftCards;
                        bb.materials = new[] { spec.grassMaterial, spec.flowerMaterial };
                        bb.drawWithRenderer = true;
                        bb.castShadows = spec.castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                        bb.receiveShadows = true;
                        bb.depthBulge = spec.tuftDepthBulge;
                        bb.grid = 4;
                        bb.hideBelowPixelsPerUnit = 0f; // LOD Group が決める
                        bb.windSwayDots = 0f; bb.windGroupDots = 0f;
                        bb.windAmplitudeDots = 0f; // 草の揺れはシェーダーで付ける（根元を止め、葉先ほど大きく）
                        var min = Vector3.positiveInfinity; var max = Vector3.negativeInfinity;
                        foreach (var c in tuftCards)
                        {
                            float r = c.size.x * 0.5f;
                            min = Vector3.Min(min, c.position - new Vector3(r, 0f, r));
                            max = Vector3.Max(max, c.position + new Vector3(r, c.size.y, r));
                        }
                        bb.localBounds = new Bounds((min + max) * 0.5f, max - min + Vector3.one * 0.1f);
                        var tuftMesh = tuftMeshes[pair.Key];
                        bb.BuildDefaultMesh(tuftMesh);
                        EditorUtility.SetDirty(tuftMesh);
                        tf.sharedMesh = tuftMesh;
                    }
                    else if (tuftChild != null) Object.DestroyImmediate(tuftChild.gameObject);

                    var lod = t.GetComponent<LODGroup>();
                    if (lod == null) lod = t.gameObject.AddComponent<LODGroup>();
                    lod.fadeMode = spec.crossFade ? LODFadeMode.CrossFade : LODFadeMode.None;
                    lod.animateCrossFading = spec.crossFade && spec.animateCrossFade; // OFF：映る大きさだけで決まる。ON：切り替わった瞬間から時間で消す
                    lod.SetLODs(new[] { new LOD(transition, lodRenderers.ToArray()) { fadeTransitionWidth = spec.fadeTransitionWidth } });
                    // 区画の中心（地面の少し上）を基準点にし、大きさはどの区画も同じにする
                    lod.localReferencePoint = new Vector3(spec.chunkSize * 0.5f, 0.1f, spec.chunkSize * 0.5f);
                    lod.size = spec.lodSize;
                }
                return PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            }
            finally
            {
                if (exists) PrefabUtility.UnloadPrefabContents(root);
                else Object.DestroyImmediate(root);
            }
        }

        static string ChunkName(Vector2Int key) => $"{key.x}_{key.y}";

        static Vector3 ChunkOrigin(LabDecorSpec spec, Vector2Int key) => new Vector3(key.x * spec.chunkSize, 0f, key.y * spec.chunkSize);

        class KeyOrder : IComparer<Vector2Int>
        {
            public int Compare(Vector2Int a, Vector2Int b) => a.y != b.y ? a.y.CompareTo(b.y) : a.x.CompareTo(b.x);
        }

        static void EnsureMaterials(LabDecorSpec spec)
        {
            // つやは下の芝生（M_Grass）にそろえる
            var lawn = AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/M_Grass.mat");
            float smoothness = lawn != null && lawn.HasProperty("_Smoothness") ? lawn.GetFloat("_Smoothness") : 0.1f;
            bool changed = false;
            if (spec.grassMaterial == null)
            {
                spec.grassMaterial = PixelAssetUtil.EnsureCutoutMaterial("M_GrassTuft", "grass_tuft_02.png", smoothness, PixelTextureImporter.CardAlphaCutoff);
                changed = true;
            }
            if (spec.flowerMaterial == null)
            {
                // 2026-12-07 Phase 1の締め：小花は草の房の絵（grass_tuft_02 の花入りの株）に含めたので、専用の絵はない。草の房と同じマテリアルにする
                spec.flowerMaterial = spec.grassMaterial;
                changed = true;
            }
            if (changed) EditorUtility.SetDirty(spec);
        }

        static Vector2 Sample(DecorArea area, System.Random rnd)
        {
            if (area.shape == DecorAreaShape.Ring)
            {
                // 面積が均一になるように半径を選ぶ
                float r0 = area.innerRadius, r1 = area.outerRadius;
                float r = Mathf.Sqrt(Mathf.Lerp(r0 * r0, r1 * r1, (float)rnd.NextDouble()));
                float a = (float)rnd.NextDouble() * Mathf.PI * 2f;
                return area.center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
            }
            return new Vector2(
                Mathf.Lerp(area.min.x, area.max.x, (float)rnd.NextDouble()),
                Mathf.Lerp(area.min.y, area.max.y, (float)rnd.NextDouble()));
        }

        static bool Excluded(LabDecorSpec spec, Vector2 xz)
        {
            foreach (var rect in spec.exclusions)
                if (rect.Contains(xz)) return true;
            return false;
        }

        /// <summary>
        /// 縦向きの板1枚。下端が地面。頂点は区画の原点からの位置。UVは絵の種類と左右の反転を選ぶ。
        /// isShort なら短い草の板（shortCardWidth×shortCardHeight、絵は shortVariants 種）。scale は板の大きさの倍率。
        /// 草と短い草の絵は、範囲の variantRange（最大が0以上のとき）の中から選ぶ。花は全部から選ぶ。
        /// </summary>
        /// <summary>重み（0番から順）で絵の番号を1つ選ぶ。</summary>
        static int PickWeighted(List<float> weights, System.Random rnd)
        {
            float total = 0f;
            foreach (var w in weights) total += Mathf.Max(0f, w);
            float x = (float)rnd.NextDouble() * total;
            for (int i = 0; i < weights.Count; i++)
            {
                x -= Mathf.Max(0f, weights[i]);
                if (x < 0f) return i;
            }
            return weights.Count - 1;
        }

        /// <summary>
        /// 縦軸のまわりにカメラを向く草の房の板1枚（PixelBillboards の Card）。下端の中央が根元。法線は真上（地面と同じ）。
        /// 乱数は AddCard と同じ順に使う（絵の番号、左右の反転）。
        /// </summary>
        static PixelCity.PixelBillboards.Card BillboardCard(LabDecorSpec spec, DecorArea area, Vector2 xz, Vector3 origin, int submesh, float scale, System.Random rnd, int forcedVariant)
        {
            int variants = Mathf.Max(1, submesh == SubFlower ? spec.flowerVariants : spec.grassVariants);
            int variant = forcedVariant >= 0 ? Mathf.Min(forcedVariant, variants - 1) : rnd.Next(variants);
            bool mirror = rnd.Next(2) == 1;
            float u0 = (float)variant / variants, u1 = (float)(variant + 1) / variants;
            if (mirror) (u0, u1) = (u1, u0);
            var p = new Vector3(xz.x, 0f, xz.y) - origin;
            // 揺れの位相（今は使わない）：位置から決める（乱数の並びを変えないため）
            float phase = Mathf.Repeat(xz.x * 0.37f + xz.y * 0.61f, 1f);
            return new PixelCity.PixelBillboards.Card
            {
                position = p,
                size = new Vector2(spec.cardWidth * scale, spec.cardHeight * scale),
                uvRect = new Vector4(u0, 0f, u1, 1f),
                normal = Vector3.up,
                material = submesh,
                phase = phase,
            };
        }

        static void AddCard(LabDecorSpec spec, DecorArea area, PixelMeshBuilder b, Vector2 xz, Vector3 origin, float yaw, int submesh, bool isShort, float scale, System.Random rnd, int forcedVariant = -1)
        {
            int variants = Mathf.Max(1, isShort ? spec.shortVariants : submesh == SubFlower ? spec.flowerVariants : spec.grassVariants);
            int variant;
            if (forcedVariant >= 0) variant = Mathf.Min(forcedVariant, variants - 1);
            else if (submesh == SubFlower || area.variantRange.y < 0) variant = rnd.Next(variants);
            else
            {
                int lo = Mathf.Clamp(area.variantRange.x, 0, variants - 1);
                int hi = Mathf.Clamp(area.variantRange.y, lo, variants - 1);
                variant = rnd.Next(lo, hi + 1);
            }
            bool mirror = rnd.Next(2) == 1;
            float u0 = (float)variant / variants, u1 = (float)(variant + 1) / variants;
            if (mirror) (u0, u1) = (u1, u0);

            float width = (isShort ? spec.shortCardWidth : spec.cardWidth) * scale;
            float height = (isShort ? spec.shortCardHeight : spec.cardHeight) * scale;
            Vector3 right = Quaternion.Euler(0f, yaw, 0f) * Vector3.right * (width * 0.5f);
            Vector3 up = Vector3.up * height;
            var basePoint = new Vector3(xz.x, 0f, xz.y) - origin;
            Vector3 p0 = basePoint - right, p1 = basePoint - right + up, p2 = basePoint + right + up, p3 = basePoint + right;
            Vector3 n = Vector3.up;
            b.AddQuad(submesh, p0, p1, p2, p3,
                new Vector2(u0, 0f), new Vector2(u0, 1f), new Vector2(u1, 1f), new Vector2(u1, 0f),
                n, n, n, n, Vector3.Cross(right, up));
        }
    }
}
