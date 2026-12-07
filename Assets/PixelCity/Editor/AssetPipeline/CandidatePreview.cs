using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 素材の候補の「⑥仮の取り込み」と「⑦撮影」（2026-12-07 Phase 2 塊A。構想メモ 5-1）。
    /// 入力は Pipeline の道具（pixelpipe order 注文）が書いた Pipeline/candidates/（注文）/result.json と候補の画像。
    ///
    /// 仮の取り込み（Prepare）：本番の素材とは別の置き場に入れる。
    /// - 画像：Assets/PixelCity/Art/Textures/Candidates/（注文）/（本番の名前）__（候補）.png（読み込み設定は本番と同じものが自動で付く）
    /// - マテリアル：本番のマテリアルの複製 Assets/PixelCity/Materials/Candidates/（注文）/（本番のマテリアル）__（候補）.mat（絵とノーマルマップだけ替える）
    /// - シーン：標準のシーンの複製 Assets/PixelCity/Scenes/Candidates/Preview_（注文）.unity。対象の物（住宅01など）に候補のマテリアルを当てて保存する
    ///   （シーンの中の物にだけ当てる。Prefab と本番のマテリアルは変えない）
    ///
    /// 撮影（Capture）：複製のシーンで、L2・同じカメラ・同じ光（注文の lights）・止まった風で、今の採用品と候補を順に当てて撮る。
    /// 対象の部分の範囲（マスク）を求め、その中の明暗を数値にし、今の採用品と比べて警告を付ける（合否にはしない）。
    /// 出力：Pipeline/candidates/（注文）/captures/（光）_（候補）.png、（光）_mask.png、metrics.json。
    /// 1枚の比較画像にまとめるのは Pipeline/tools/compose_compare.ps1。全体の流れは Pipeline/tools/compare.ps1。
    /// </summary>
    public static class CandidatePreview
    {
        public const string TextureFolder = "Assets/PixelCity/Art/Textures/Candidates";
        public const string MaterialFolder = "Assets/PixelCity/Materials/Candidates";
        public const string SceneFolder = "Assets/PixelCity/Scenes/Candidates";

        // ---- 見え方の警告のしきい値（2026-12-07 決めた値。報告の「自分で決めたこと」） ----
        /// <summary>平均の明るさが、今の採用品と何割以上違えば警告するか。</summary>
        public const float MeanWarn = 0.10f;
        /// <summary>明暗の幅・細かな明暗が、今の採用品の何倍の範囲を外れたら警告するか（下限、上限）。</summary>
        public const float RatioLow = 0.75f, RatioHigh = 1.33f;

        [Serializable] public class Entry { public string id, label, file, normal; public int width, height; public bool pass; public List<string> warnings = new(), failures = new(), notes = new(); }
        [Serializable] public class Result { public string order, title, target, type, previewMaterial, previewScene, previewObject, previewRegion; public float normalStrength; public List<string> lights = new(); public List<Entry> entries = new(); }

        [Serializable] public class ShotInfo { public string id, label, file; public SceneShot.RegionStats stats; public List<string> viewWarnings = new(); public List<string> inspectWarnings = new(); public bool pass; }
        [Serializable] public class LightInfo { public string light, mask; public int cropX, cropY, cropW, cropH; public List<ShotInfo> shots = new(); }
        [Serializable] public class Metrics { public string order, title, target, region, camera, wind, thresholds; public List<LightInfo> lights = new(); }

        static string ProjectRoot => Path.GetDirectoryName(Application.dataPath);
        public static string CandidateDir(string order) => Path.Combine(ProjectRoot, "Pipeline", "candidates", order);
        public static string ScenePath(string order) => $"{SceneFolder}/Preview_{order}.unity";

        public static Result Load(string order)
        {
            string path = Path.Combine(CandidateDir(order), "result.json");
            if (!File.Exists(path)) throw new FileNotFoundException("先に Pipeline の道具で候補を作ってください（pixelpipe order " + order + "）: " + path);
            return JsonUtility.FromJson<Result>(File.ReadAllText(path));
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            EnsureFolder(Path.GetDirectoryName(path).Replace('\\', '/'));
            AssetDatabase.CreateFolder(Path.GetDirectoryName(path).Replace('\\', '/'), Path.GetFileName(path));
        }

        static string ProductionMaterialPath(Result r) => $"{PixelAssetUtil.MaterialFolder}/{r.previewMaterial}.mat";
        static string CandidateMaterialPath(Result r, string id) => $"{MaterialFolder}/{r.order}/{r.previewMaterial}__{id}.mat";

        /// <summary>⑥仮の取り込み。show に候補の名前を渡すと、複製のシーンでその候補を当てる（省略で最初の候補）。</summary>
        public static string Prepare(string order, string show = null)
        {
            var r = Load(order);
            string texDir = $"{TextureFolder}/{r.order}";
            string matDir = $"{MaterialFolder}/{r.order}";
            EnsureFolder(texDir);
            EnsureFolder(matDir);
            EnsureFolder(SceneFolder);
            var log = new List<string>();
            var prod = AssetDatabase.LoadAssetAtPath<Material>(ProductionMaterialPath(r));
            if (prod == null) throw new FileNotFoundException("本番のマテリアルがありません: " + ProductionMaterialPath(r));

            foreach (var e in r.entries.Where(e => e.id != "current"))
            {
                string texPath = $"{texDir}/{r.target}__{e.id}.png";
                File.Copy(Path.Combine(CandidateDir(r.order), e.file), Path.Combine(ProjectRoot, texPath), true);
                AssetDatabase.ImportAsset(texPath, ImportAssetOptions.ForceUpdate);
                string normalPath = null;
                if (!string.IsNullOrEmpty(e.normal))
                {
                    normalPath = $"{texDir}/{r.target}__{e.id}_n.png";
                    File.Copy(Path.Combine(CandidateDir(r.order), e.normal), Path.Combine(ProjectRoot, normalPath), true);
                    AssetDatabase.ImportAsset(normalPath, ImportAssetOptions.ForceUpdate);
                }
                string matPath = CandidateMaterialPath(r, e.id);
                if (AssetDatabase.LoadAssetAtPath<Material>(matPath) != null) AssetDatabase.DeleteAsset(matPath);
                AssetDatabase.CopyAsset(ProductionMaterialPath(r), matPath);
                var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
                mat.SetTexture("_BaseMap", tex);
                mat.SetTexture("_MainTex", tex);
                if (normalPath != null) mat.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath));
                EditorUtility.SetDirty(mat);
                log.Add($"候補 {e.id}：{texPath}（{tex.width}×{tex.height}）、{matPath}");
            }
            AssetDatabase.SaveAssets();

            // 標準のシーンの複製（毎回、元のシーンから作り直す）
            string scenePath = ScenePath(r.order);
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(scenePath) != null) AssetDatabase.DeleteAsset(scenePath);
            if (!AssetDatabase.CopyAsset(r.previewScene, scenePath)) throw new InvalidOperationException("シーンを複製できません: " + r.previewScene);
            var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            string id = show ?? r.entries.First(e => e.id != "current").id;
            var found = FindSlots(r);
            SetSlots(found, MaterialFor(r, id));
            int slots = found.Count;
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            log.Add($"複製のシーン：{scenePath}（{r.previewObject} の {r.previewMaterial} の {slots}か所に候補 {id} を当てた）");
            return string.Join("\n", log);
        }

        /// <summary>対象の物の中で、本番のマテリアルか候補のマテリアルを使っている所（Renderer と番号）。</summary>
        static List<(MeshRenderer mr, int index)> FindSlots(Result r)
        {
            var root = GameObject.Find(r.previewObject);
            if (root == null) throw new InvalidOperationException("シーンに対象の物がありません: " + r.previewObject);
            var prod = AssetDatabase.LoadAssetAtPath<Material>(ProductionMaterialPath(r));
            var candidates = new HashSet<string>(r.entries.Where(e => e.id != "current").Select(e => CandidateMaterialPath(r, e.id)));
            var slots = new List<(MeshRenderer, int)>();
            foreach (var mr in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                var mats = mr.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                    if (mats[i] != null && (mats[i] == prod || candidates.Contains(AssetDatabase.GetAssetPath(mats[i])))) slots.Add((mr, i));
            }
            return slots;
        }

        static void SetSlots(List<(MeshRenderer mr, int index)> slots, Material m)
        {
            foreach (var g in slots.GroupBy(s => s.mr))
            {
                var mats = g.Key.sharedMaterials;
                foreach (var s in g) mats[s.index] = m;
                g.Key.sharedMaterials = mats;
            }
        }

        /// <summary>候補（current なら本番）のマテリアル。</summary>
        static Material MaterialFor(Result r, string id) => AssetDatabase.LoadAssetAtPath<Material>(id == "current" ? ProductionMaterialPath(r) : CandidateMaterialPath(r, id));

        /// <summary>⑦撮影。複製のシーンを開き、光ごと・候補ごとに撮って、明暗を数値にする。</summary>
        public static string Capture(string order)
        {
            var r = Load(order);
            var scene = EditorSceneManager.OpenScene(ScenePath(r.order), OpenSceneMode.Single);
            var slots = FindSlots(r);
            if (slots.Count == 0) throw new InvalidOperationException("対象の物に、本番か候補のマテリアルが見つかりません");
            string outDir = Path.Combine(CandidateDir(r.order), "captures");
            Directory.CreateDirectory(outDir);
            var rig = UnityEngine.Object.FindFirstObjectByType<CameraRig>();
            rig.ApplyStreet();
            var cam = SceneShot.MainCamera();
            var saved = LightPresets.Save();
            var metrics = new Metrics
            {
                order = r.order, title = r.title, target = r.target, region = $"{r.previewObject} の {r.previewRegion}（マテリアル {r.previewMaterial}）",
                camera = $"L2（注視点 {rig.homeFocus}、向き {rig.homeYaw}°）、{SceneShot.Width}×{SceneShot.Height}",
                wind = "止まった状態（編集中は風の強さ0。どの撮影も同じ）",
                thresholds = $"平均の明るさの差 {MeanWarn:P0} 超、明暗の幅・細かな明暗が今の採用品の {RatioLow}〜{RatioHigh} 倍の外",
            };
            try
            {
                foreach (var light in r.lights)
                {
                    LightPresets.Apply(light, saved);
                    var mask = SceneShot.Mask(cam, m => SetSlots(slots, m != null ? m : MaterialFor(r, "current")));
                    var maskPx = mask.Select(b => b ? new Color32(255, 255, 255, 255) : new Color32(0, 0, 0, 255)).ToArray();
                    string maskFile = $"{light}_mask.png";
                    SceneShot.SavePng(maskPx, SceneShot.Width, SceneShot.Height, Path.Combine(outDir, maskFile));
                    var crop = SceneShot.BestWindow(mask, SceneShot.Width, SceneShot.Height, 320, 180);
                    var li = new LightInfo { light = light, mask = maskFile, cropX = crop.x, cropY = crop.y, cropW = crop.width, cropH = crop.height };
                    SceneShot.RegionStats baseStats = null;
                    foreach (var e in r.entries)
                    {
                        SetSlots(slots, MaterialFor(r, e.id));
                        string file = $"{light}_{e.id}.png";
                        var px = SceneShot.Shot(Path.Combine(outDir, file), cam);
                        var st = SceneShot.Stats(px, mask, SceneShot.Width, SceneShot.Height);
                        var shot = new ShotInfo { id = e.id, label = e.label, file = file, stats = st, pass = e.pass, inspectWarnings = e.warnings.Concat(e.failures.Select(f => "不合格：" + f)).ToList() };
                        if (e.id == "current") baseStats = st;
                        else if (baseStats != null) shot.viewWarnings = Compare(st, baseStats);
                        li.shots.Add(shot);
                    }
                    metrics.lights.Add(li);
                }
            }
            finally
            {
                LightPresets.Restore(saved);
                SetSlots(slots, MaterialFor(r, r.entries.First(e => e.id != "current").id));
            }
            File.WriteAllText(Path.Combine(outDir, "metrics.json"), JsonUtility.ToJson(metrics, true));
            // 撮影で変えた所（光、カメラ）はシーンに保存しない。開き直して、保存した状態に戻す
            EditorSceneManager.OpenScene(ScenePath(r.order), OpenSceneMode.Single);
            return string.Join("\n", metrics.lights.SelectMany(l => l.shots.Select(s =>
                $"{l.light} {s.id}: 画素 {s.stats.pixels}、平均 {s.stats.mean:0.0}、明暗の幅 {s.stats.range:0.0}（{s.stats.p10:0}〜{s.stats.p90:0}）、細かな明暗 {s.stats.local:0.00}" +
                (s.viewWarnings.Count > 0 ? "　警告：" + string.Join("／", s.viewWarnings) : ""))));
        }

        /// <summary>今の採用品と比べた警告（合否にはしない）。</summary>
        public static List<string> Compare(SceneShot.RegionStats c, SceneShot.RegionStats b)
        {
            var w = new List<string>();
            if (b.mean > 0 && Mathf.Abs(c.mean / b.mean - 1f) > MeanWarn)
                w.Add($"平均の明るさが今の採用品の {c.mean / b.mean:0.00} 倍（{(c.mean > b.mean ? "明るい" : "暗い")}）");
            if (b.range > 0)
            {
                float k = c.range / b.range;
                if (k < RatioLow) w.Add($"明暗の幅が今の採用品の {k:0.00} 倍（色むらが少なく、平らに見える疑い）");
                if (k > RatioHigh) w.Add($"明暗の幅が今の採用品の {k:0.00} 倍（色むらが強い疑い）");
            }
            if (b.local > 0)
            {
                float k = c.local / b.local;
                if (k < RatioLow) w.Add($"細かな明暗が今の採用品の {k:0.00} 倍（模様が見えにくくなっている疑い）");
                if (k > RatioHigh) w.Add($"細かな明暗が今の採用品の {k:0.00} 倍（ざらついて見える疑い）");
            }
            return w;
        }
    }
}
