using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-10 Blenderで車を作る試し：Blender（画面なし）で形と絵を作り、FBX と PNG を読み込んで Prefab にする。
    /// 流れ：Pipeline/blender/*.py を blender.exe --background --factory-startup --python で動かす（アドオンを足さない。Blender の設定を読まない・変えない）
    ///   → FBX（Art/Models/Vehicles/Blender）と絵（Art/Textures/Vehicles/Blender）と記録（Pipeline/blender/out）
    ///   → Unity の標準の読み込み（BlenderModelImport が設定を付ける）→ Prefab（面の役割ごとの URP Lit）→ 点検。
    /// 大きさ：Blender の 1m ＝ Unity の 0.25（1マス＝4m）。向き：Blender の +Y（前）→ Unity の +Z、+Z（上）→ +Y、+X（右）→ +X。
    /// </summary>
    public static class BlenderCars
    {
        public const string BlenderDefault = @"C:\Program Files\Blender Foundation\Blender 5.2\blender.exe";
        public const string ScriptDir = "Pipeline/blender";
        public const string OutDir = "Pipeline/blender/out";
        public const string ModelDir = PixelAssetUtil.ModelFolder + "/Vehicles/Blender";
        public const string TexDir = PixelAssetUtil.TextureFolder + "/Vehicles/Blender";
        public const float UnitsPerMeter = 0.25f;
        public const int DotsPerUnit = 256; // 1m＝64ドット

        public sealed class CarDef
        {
            public string key, script, name, label;
            public string[] colors;     // 色違い（絵の名前の後ろ）。箱は空の1つ
            public float[] smooth;      // 面の役割ごとのつや（役割の名前の順）
        }

        /// <summary>面の役割（Blender のマテリアルの名前＝役割の名前）。つやは今の車（VehicleForm）と同じ。</summary>
        public static readonly string[] Roles = { "Paint", "Glass", "Trim", "Light", "Bumper", "Wheel", "Under", "Chrome", "Rim", "Brake" };
        static readonly float[] RoleSmooth = { 0.45f, 0.72f, 0.12f, 0.6f, 0.3f, 0.2f, 0.05f, 0.55f, 0.5f, 0.35f }; // Rim（ホイールの金属）・Brake（ブレーキ）は 2026-12-10 スポーツ寄りの描き込みで足した

        public static readonly CarDef Box = new CarDef { key = "box", script = "box_test.py", name = "BoxTest_B", label = "流れの確認の箱", colors = new[] { "" } };
        public static readonly CarDef Sedan = new CarDef { key = "sedan", script = "car_sedan.py", name = "Car01_B", label = "乗用車（Blender）", colors = new[] { "Red", "Blue" } };
        public static readonly CarDef Sport = new CarDef { key = "sport", script = "car_sport.py", name = "Sport01_B", label = "スポーツ寄りの乗用車（Blender）", colors = new[] { "Blue", "White" } };

        static string ProjectRoot => Path.GetDirectoryName(Application.dataPath);
        static string Abs(string rel) => Path.Combine(ProjectRoot, rel).Replace('\\', '/');

        public static string BlenderExe()
        {
            if (File.Exists(BlenderDefault)) return BlenderDefault;
            var root = @"C:\Program Files\Blender Foundation";
            if (Directory.Exists(root))
                foreach (var d in Directory.GetDirectories(root).OrderByDescending(x => x))
                    if (File.Exists(Path.Combine(d, "blender.exe"))) return Path.Combine(d, "blender.exe");
            throw new FileNotFoundException("blender.exe が見つかりません（" + BlenderDefault + "）");
        }

        [MenuItem("PixelCity/車/Blenderで作る/箱（2026-12-10 塊A。流れの確認）")]
        public static void MenuBox() => Debug.Log("[PixelCity] " + Build(Box));
        [MenuItem("PixelCity/車/Blenderで作る/乗用車（2026-12-10 塊B。Car01_B）")]
        public static void MenuSedan() => Debug.Log("[PixelCity] " + Build(Sedan));
        [MenuItem("PixelCity/車/Blenderで作る/スポーツ寄りの乗用車（2026-12-10 塊C。Sport01_B）")]
        public static void MenuSport() => Debug.Log("[PixelCity] " + Build(Sport));

        /// <summary>Blender を動かす（終わるまで待つ）。出力は Pipeline/blender/out/{name}_blender.log。</summary>
        public static (int code, double sec, string logPath) RunBlender(CarDef d, string extra = "")
        {
            Directory.CreateDirectory(Abs(OutDir)); Directory.CreateDirectory(Abs(ModelDir)); Directory.CreateDirectory(Abs(TexDir));
            string args = $"--background --factory-startup --python \"{Abs(ScriptDir + "/" + d.script)}\" -- " +
                          $"--fbx \"{Abs(ModelDir + "/" + d.name + ".fbx")}\" --texdir \"{Abs(TexDir)}\" --name {d.name} " +
                          $"--report \"{Abs(OutDir + "/" + d.name + "_report.json")}\" --stagedir \"{Abs(OutDir)}\" {extra}";
            var psi = new ProcessStartInfo(BlenderExe(), args)
            {
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true,
                WorkingDirectory = ProjectRoot,
                StandardOutputEncoding = System.Text.Encoding.UTF8, StandardErrorEncoding = System.Text.Encoding.UTF8,
            };
            var sw = Stopwatch.StartNew();
            using var p = Process.Start(psi);
            var outTask = p.StandardOutput.ReadToEndAsync(); var errTask = p.StandardError.ReadToEndAsync();
            p.WaitForExit();
            string logPath = Abs(OutDir + "/" + d.name + "_blender.log");
            File.WriteAllText(logPath, "> blender " + args + "\n\n" + outTask.Result + "\n--- stderr ---\n" + errTask.Result);
            return (p.ExitCode, sw.Elapsed.TotalSeconds, logPath);
        }

        /// <summary>1台（または箱）を、Blender から Prefab まで作り直す。</summary>
        public static string Build(CarDef d, string extra = "")
        {
            var log = new List<string>();
            var (code, sec, logPath) = RunBlender(d, extra);
            string fbx = ModelDir + "/" + d.name + ".fbx";
            string blenderLog = File.ReadAllText(logPath);
            bool failed = code != 0 || blenderLog.Contains("Traceback") || !File.Exists(Abs(fbx));
            log.Add($"{d.name}（{d.label}）：Blender {sec:F1} 秒、終了コード {code}{(failed ? "（失敗。記録：" + logPath + "）" : "")}");
            if (failed)
            {
                int k = blenderLog.IndexOf("Traceback", StringComparison.Ordinal);
                if (k >= 0) log.Add(blenderLog.Substring(k, Math.Min(1500, blenderLog.Length - k)));
                return string.Join("\n", log);
            }
            foreach (var line in blenderLog.Split('\n')) if (line.StartsWith("[pcl] ")) log.Add("  Blender：" + line.Substring(6).TrimEnd());
            return ImportAndPrefab(d, log);
        }

        /// <summary>
        /// 2026-12-10 スポーツ寄りの描き込み：前回の Blender のスポーツ寄り（16:47 の形と、塊E の描き込み直しの絵）を、別の名前 Sport01_B1 で残す。
        /// FBX と絵を写して（まだ無いときだけ）、Prefab（Sport01_B1_Blue・_White）を作る。Blender は動かさない（前回のスクリプトは、コミット 1206ec7 にある）。
        /// </summary>
        public static readonly CarDef SportPrev = new CarDef { key = "sport_b1", script = null, name = "Sport01_B1", label = "スポーツ寄りの乗用車（前回の Blender。2026-12-10 塊C・E の版）", colors = new[] { "Blue", "White" } };

        [MenuItem("PixelCity/車/Blenderで作る/前回のスポーツ寄りを別の名前で残す（Sport01_B1。一度だけ）")]
        public static void MenuKeepPrev() => Debug.Log("[PixelCity] " + KeepPrevSport());

        public static string KeepPrevSport()
        {
            var log = new List<string>();
            void Copy(string from, string to)
            {
                if (File.Exists(Abs(to))) { log.Add("  もうある：" + to); return; }
                File.Copy(Abs(from), Abs(to)); log.Add("  写した：" + from + " → " + to);
            }
            Copy(ModelDir + "/Sport01_B.fbx", ModelDir + "/Sport01_B1.fbx");
            foreach (var c in SportPrev.colors) Copy(TexDir + "/Sport01_B_" + c + ".png", TexDir + "/Sport01_B1_" + c + ".png");
            AssetDatabase.Refresh();
            return ImportAndPrefab(SportPrev, log);
        }

        /// <summary>FBX と絵を読み込み、色ごとの Prefab を作り、点検する（Blender を動かした後、または写した後）。</summary>
        public static string ImportAndPrefab(CarDef d, List<string> log)
        {
            string fbx = ModelDir + "/" + d.name + ".fbx";
            var sw = Stopwatch.StartNew();
            AssetDatabase.Refresh();
            AssetDatabase.ImportAsset(fbx, ImportAssetOptions.ForceUpdate);
            var texNames = d.colors.Select(c => d.name + (c.Length > 0 ? "_" + c : "") + ".png").ToArray();
            foreach (var t in texNames)
            {
                string tp = TexDir + "/" + t;
                AssetDatabase.ImportAsset(tp, ImportAssetOptions.ForceUpdate);
                var ti = (TextureImporter)AssetImporter.GetAtPath(tp);
                if (ti != null && ti.wrapMode != TextureWrapMode.Clamp) { ti.wrapMode = TextureWrapMode.Clamp; ti.SaveAndReimport(); }
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(tp);
                if (tex == null) { log.Add("  絵がありません：" + tp); continue; }
                PixelDensitySettings.Set(tex, DotsPerUnit);
            }
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
            if (model == null) { log.Add("  FBX を読み込めません"); return string.Join("\n", log); }

            for (int ci = 0; ci < d.colors.Length; ci++)
            {
                string suffix = d.colors[ci].Length > 0 ? "_" + d.colors[ci] : "";
                string prefabName = d.name + suffix;
                string rel = "Vehicles/Blender/" + texNames[ci];
                var mats = new Dictionary<string, Material>();
                for (int r = 0; r < Roles.Length; r++)
                    mats[Roles[r]] = CornerBuilder.Lit($"M_{prefabName}_{Roles[r]}", rel, Color.white, RoleSmooth[r]);
                BuildPrefab(model, PixelAssetUtil.PrefabFolder + "/" + prefabName + ".prefab", mats, d);
                log.Add($"  Prefab：{prefabName}（絵 {texNames[ci]}）");
            }
            log.AddRange(CheckModel(model, d));
            log.Add($"  Unity の読み込みと Prefab：{sw.Elapsed.TotalSeconds:F1} 秒");
            AssetDatabase.SaveAssets();
            string summary = string.Join("\n", log);
            File.WriteAllText(Abs(OutDir + "/" + d.name + "_unity.txt"), summary);
            return summary;
        }

        /// <summary>
        /// Prefab：根＝車体（FBX の "Body"）。車輪は「車輪_FL」などの軸の位置の子（前輪は、その下で向きを変える）、
        /// その下に回る物（FBX の "Wheel_FL" など）。ドアミラーは子 "ドアミラー"（M キーの切り替え）。
        /// メッシュは FBX の中の物をそのまま使う（作り直すと、同じ名前のメッシュが新しい形になる）。
        /// </summary>
        static void BuildPrefab(GameObject model, string path, Dictionary<string, Material> mats, CarDef d)
        {
            bool exists = AssetDatabase.LoadAssetAtPath<GameObject>(path) != null;
            var root = exists ? PrefabUtility.LoadPrefabContents(path) : new GameObject(Path.GetFileNameWithoutExtension(path));
            try
            {
                var body = Child(model.transform, "Body"); if (body == null) body = Child(model.transform, "Box"); if (body == null && model.GetComponent<MeshFilter>() != null) body = model.transform; // 根が1つの FBX は、Unity が根にまとめる
                SetMesh(root, body, mats);
                var keep = new HashSet<string>();
                foreach (Transform src in model.transform)
                {
                    if (src == body) continue;
                    // 物の名前：Wheel_FL → 軸の子「車輪_FL」、その下に「Wheel_FL」
                    if (src.name.StartsWith("Wheel_"))
                    {
                        string pivotName = "車輪_" + src.name.Substring(6);
                        keep.Add(pivotName);
                        var pivot = ChildOrNew(root.transform, pivotName);
                        pivot.SetParent(root.transform, false);
                        pivot.localPosition = src.localPosition; pivot.localRotation = Quaternion.identity; pivot.localScale = Vector3.one;
                        var spin = ChildOrNew(pivot, src.name);
                        spin.SetParent(pivot, false);
                        spin.localPosition = Vector3.zero; spin.localRotation = src.localRotation; spin.localScale = src.localScale;
                        SetMesh(spin.gameObject, src, mats);
                    }
                    else if (src.name.StartsWith("Brake_"))
                    {
                        // 2026-12-10 スポーツ寄りの描き込み：ブレーキの円盤と色の付いた部品は、軸の子（回らない。前輪は、軸と一緒に向きを変える）
                        string pivotName = "車輪_" + src.name.Substring(6);
                        keep.Add(pivotName);
                        var pivot = ChildOrNew(root.transform, pivotName);
                        pivot.SetParent(root.transform, false);
                        pivot.localPosition = src.localPosition; pivot.localRotation = Quaternion.identity; pivot.localScale = Vector3.one;
                        var br = ChildOrNew(pivot, src.name);
                        br.SetParent(pivot, false);
                        br.localPosition = Vector3.zero; br.localRotation = src.localRotation; br.localScale = src.localScale;
                        SetMesh(br.gameObject, src, mats);
                    }
                    else
                    {
                        string n = src.name == "Mirror" ? VehicleForm.MirrorChild : src.name;
                        keep.Add(n);
                        var t = ChildOrNew(root.transform, n);
                        t.SetParent(root.transform, false);
                        t.localPosition = src.localPosition; t.localRotation = src.localRotation; t.localScale = src.localScale;
                        SetMesh(t.gameObject, src, mats);
                        if (n == VehicleForm.MirrorChild && t.GetComponent<VehicleMirror>() == null) t.gameObject.AddComponent<VehicleMirror>();
                    }
                }
                // 箱の子（Box の下の Wheel_FL）
                if (body != model.transform) foreach (Transform src in body)
                {
                    keep.Add(src.name);
                    var t = ChildOrNew(root.transform, src.name);
                    t.SetParent(root.transform, false);
                    t.localPosition = src.localPosition; t.localRotation = src.localRotation; t.localScale = src.localScale;
                    SetMesh(t.gameObject, src, mats);
                }
                foreach (Transform c in root.transform.Cast<Transform>().ToArray())
                    if (!keep.Contains(c.name)) UnityEngine.Object.DestroyImmediate(c.gameObject);
                if (d != Box)
                {
                    var w = Comp<VehicleWheels>(root);
                    w.Collect();
                }
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                if (exists) PrefabUtility.UnloadPrefabContents(root); else UnityEngine.Object.DestroyImmediate(root);
            }
        }

        // Unity の物に ?? を使わない（見かけの null で効かないことがある）
        static Transform Child(Transform p, string n) { var t = p.Find(n); return t != null ? t : null; }
        static Transform ChildOrNew(Transform p, string n) { var t = p.Find(n); if (t == null) { t = new GameObject(n).transform; t.SetParent(p, false); } return t; }
        static T Comp<T>(GameObject go) where T : Component { var c = go.GetComponent<T>(); if (c == null) c = go.AddComponent<T>(); return c; }

        static void SetMesh(GameObject go, Transform src, Dictionary<string, Material> mats)
        {
            var smf = src.GetComponent<MeshFilter>(); var smr = src.GetComponent<MeshRenderer>();
            if (smf == null) return;
            var mf = Comp<MeshFilter>(go);
            var mr = Comp<MeshRenderer>(go);
            mf.sharedMesh = smf.sharedMesh;
            mr.sharedMaterials = smr.sharedMaterials.Select(m => RoleOf(m) is string r && mats.TryGetValue(r, out var mm) ? mm : mats["Paint"]).ToArray();
        }

        /// <summary>FBX の中のマテリアルの名前（Blender のマテリアルの名前）から、面の役割。箱は Box_A → Paint、Box_B → Trim。</summary>
        static string RoleOf(Material m)
        {
            if (m == null) return null;
            string n = m.name;
            if (n == "Box_A") return "Paint";
            if (n == "Box_B") return "Trim";
            return Roles.FirstOrDefault(r => n == r || n.StartsWith(r + ".") || n.StartsWith(r + "_"));
        }

        public const string CheckCsv = "Assets/PixelCity/Settings/BlenderCars_Check.csv";

        [MenuItem("PixelCity/車/Blenderで作る/点検の書き出し（2026-12-10。テストが読む）")]
        public static void MenuCheck() => Debug.Log("[PixelCity] " + WriteCheck());

        /// <summary>
        /// 点検を CSV に書く（Edit Mode のテスト BlenderCarsTests が読む）：
        /// 物ごとのメッシュの点検（穴・3枚以上の面・裏返り・法線と表裏・内向き・UV の範囲の外・細かさ）と、1台の三角形の合計、
        /// 車輪の回り方（VehicleWheels に、決めた距離と向きの変化を入れた結果）。
        /// </summary>
        public static string WriteCheck()
        {
            var rows = new List<string> { "car,item,value,expected" };
            foreach (var d in new[] { Sedan, Sport })
            {
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelDir + "/" + d.name + ".fbx");
                if (model == null) { rows.Add($"{d.name},missing,1,0"); continue; }
                int total = 0;
                foreach (var mf in model.GetComponentsInChildren<MeshFilter>())
                {
                    var m = mf.sharedMesh; var c = VehicleShell2.CheckMesh(m); total += c.triangles;
                    string n = d.name + "/" + mf.name;
                    rows.Add($"{n},open,{c.openEdges},0"); rows.Add($"{n},nonmanifold,{c.nonManifoldEdges},0"); rows.Add($"{n},flipped,{c.flippedEdges},0");
                    rows.Add($"{n},winding_vs_normal,{c.windingVsNormal},0"); rows.Add($"{n},inward,{c.inwardShells},0");
                    rows.Add($"{n},zero_normals,{m.normals.Count(q => float.IsNaN(q.x) || q.sqrMagnitude < 1e-6f)},0"); // 2026-12-10：向きの長さ 0 の頂点（光の計算が NaN になる。塊A の原因）
                    var uv = m.uv; rows.Add($"{n},uv_outside,{uv.Count(p => p.x < -1e-4f || p.y < -1e-4f || p.x > 1.0001f || p.y > 1.0001f)},0");
                    rows.Add($"{n},density_mean,{DensityMean(m, d):F3},64");
                }
                rows.Add($"{d.name},tris_total,{total},{(d == Sport ? 14000 : 8000)}"); // スポーツ寄りは 2026-12-10 の描き込みの指示で 14,000 まで
                // 車輪の回り方
                var pf = AssetDatabase.LoadAssetAtPath<GameObject>(PixelAssetUtil.PrefabFolder + "/" + d.name + "_" + d.colors[0] + ".prefab");
                var g = (GameObject)PrefabUtility.InstantiatePrefab(pf); g.hideFlags = HideFlags.DontSave;
                try
                {
                    var w = g.GetComponent<VehicleWheels>(); float r = w.radius;
                    w.Set(0f, 0f); w.Advance(Mathf.PI * r / 2f, 0f, 0.1f); rows.Add($"{d.name},spin_quarter_forward,{w.SpinAngle:F2},90");
                    w.Set(0f, 0f); w.Advance(-Mathf.PI * r / 2f, 0f, 0.1f); rows.Add($"{d.name},spin_quarter_back,{w.SpinAngle:F2},270");
                    w.Set(45f, 0f); w.Advance(0f, 0f, 0.1f); rows.Add($"{d.name},spin_stopped,{w.SpinAngle:F2},45");
                    w.Set(0f, 0f); for (int i = 0; i < 60; i++) w.Advance(0.05f, 1.0f, 0.1f); rows.Add($"{d.name},steer_right,{w.SteerAngle:F2},{Mathf.Clamp(Mathf.Atan(w.wheelbase * Mathf.Deg2Rad / 0.05f) * Mathf.Rad2Deg, -w.maxSteer, w.maxSteer):F2}");
                    w.Set(0f, 0f); for (int i = 0; i < 60; i++) w.Advance(0.05f, -1.0f, 0.1f); rows.Add($"{d.name},steer_left,{w.SteerAngle:F2},{-Mathf.Clamp(Mathf.Atan(w.wheelbase * Mathf.Deg2Rad / 0.05f) * Mathf.Rad2Deg, -w.maxSteer, w.maxSteer):F2}");
                    w.Set(0f, 0f); for (int i = 0; i < 60; i++) w.Advance(0.05f, 20f, 0.1f); rows.Add($"{d.name},steer_clamped,{w.SteerAngle:F2},{w.maxSteer:F2}");
                    rows.Add($"{d.name},wheels_spin,{w.spin.Length},4"); rows.Add($"{d.name},wheels_steer,{w.steer.Length},2");
                    w.Set(0f, 0f);
                }
                finally { UnityEngine.Object.DestroyImmediate(g); }
            }
            File.WriteAllText(Abs(CheckCsv), string.Join("\n", rows) + "\n");
            AssetDatabase.ImportAsset(CheckCsv);
            return string.Join("\n", rows);
        }

        static float DensityMean(Mesh m, CarDef d)
        {
            var uv = m.uv; var v = m.vertices; var tris = m.triangles;
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir + "/" + d.name + "_" + d.colors[0] + ".png");
            double sw = 0, s = 0;
            for (int i = 0; i < tris.Length; i += 3)
            {
                Vector3 a = v[tris[i]], b = v[tris[i + 1]], c = v[tris[i + 2]];
                float area = Vector3.Cross(b - a, c - a).magnitude * 0.5f / (UnitsPerMeter * UnitsPerMeter); if (area < 1e-6f) continue;
                Vector2 p = uv[tris[i]], q = uv[tris[i + 1]], r = uv[tris[i + 2]];
                float ua = Mathf.Abs((q.x - p.x) * (r.y - p.y) - (r.x - p.x) * (q.y - p.y)) * 0.5f * tex.width * tex.height;
                s += Mathf.Sqrt(ua / area) * area; sw += area;
            }
            return (float)(s / System.Math.Max(1e-9, sw));
        }

        /// <summary>Unity の側の点検：変換（回転・大きさ）、外枠、メッシュ（穴・裏返り・法線）、左右の対称、UV の範囲と密度、マテリアルの分かれ方。</summary>
        public static List<string> CheckModel(GameObject model, CarDef d)
        {
            var log = new List<string>();
            foreach (var t in model.GetComponentsInChildren<Transform>())
            {
                if (t == model.transform && t.GetComponent<MeshFilter>() == null) continue;
                bool rotOk = Quaternion.Angle(t.localRotation, Quaternion.identity) < 0.01f, scOk = (t.localScale - Vector3.one).sqrMagnitude < 1e-8f;
                var mf = t.GetComponent<MeshFilter>(); var mr = t.GetComponent<MeshRenderer>();
                string line = $"  {t.name}：位置 ({t.localPosition.x:F4}, {t.localPosition.y:F4}, {t.localPosition.z:F4})、回転 {(rotOk ? "なし" : t.localRotation.eulerAngles.ToString("F2"))}、大きさ {(scOk ? "1" : t.localScale.ToString("F4"))}";
                if (mf != null && mf.sharedMesh != null)
                {
                    var m = mf.sharedMesh; var b = m.bounds;
                    line += $"、外枠 x {b.min.x:F4}〜{b.max.x:F4} y {b.min.y:F4}〜{b.max.y:F4} z {b.min.z:F4}〜{b.max.z:F4}（m で {b.size.x / UnitsPerMeter:F3}×{b.size.y / UnitsPerMeter:F3}×{b.size.z / UnitsPerMeter:F3}）";
                    line += $"\n    点検：{VehicleShell2.CheckMesh(m).Text}、左右の対称（相手がない頂点）{VehicleForm.Symmetry(m)}";
                    line += $"\n    マテリアル（サブメッシュの順、三角形）：{string.Join("・", mr.sharedMaterials.Select((x, k) => (x == null ? "なし" : x.name + "→" + (RoleOf(x) ?? "?")) + " " + (k < m.subMeshCount ? m.GetTriangles(k).Length / 3 : 0)))}";
                    line += "\n    UV：" + UvCheck(m, d);
                }
                log.Add(line);
            }
            return log;
        }

        /// <summary>UV の範囲（0〜1 の外の頂点の数）と、三角形ごとの細かさ（1m あたりのドット。面積の重みの平均、5%・95%）。</summary>
        static string UvCheck(Mesh m, CarDef d)
        {
            var uv = m.uv; var v = m.vertices; if (uv == null || uv.Length == 0) return "なし";
            int outside = uv.Count(p => p.x < -1e-4f || p.y < -1e-4f || p.x > 1.0001f || p.y > 1.0001f);
            string tp = TexDir + "/" + d.name + (d.colors[0].Length > 0 ? "_" + d.colors[0] : "") + ".png";
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(tp);
            if (tex == null) return $"範囲の外 {outside}、絵なし";
            var dens = new List<(float d, float a)>();
            var tris = m.triangles;
            for (int i = 0; i < tris.Length; i += 3)
            {
                Vector3 a = v[tris[i]], b = v[tris[i + 1]], c = v[tris[i + 2]];
                float area = Vector3.Cross(b - a, c - a).magnitude * 0.5f / (UnitsPerMeter * UnitsPerMeter); // m²
                if (area < 1e-6f) continue;
                Vector2 p = uv[tris[i]], q = uv[tris[i + 1]], r = uv[tris[i + 2]];
                float ua = Mathf.Abs((q.x - p.x) * (r.y - p.y) - (r.x - p.x) * (q.y - p.y)) * 0.5f * tex.width * tex.height;
                dens.Add((Mathf.Sqrt(ua / area), area));
            }
            if (dens.Count == 0) return $"範囲の外 {outside}";
            var sorted = dens.Select(x => x.d).OrderBy(x => x).ToList();
            float mean = dens.Sum(x => x.d * x.a) / dens.Sum(x => x.a);
            return $"範囲の外 {outside}、細かさ（1m あたりのドット）平均 {mean:F2}・5% {sorted[(int)(sorted.Count * 0.05f)]:F2}・95% {sorted[(int)(sorted.Count * 0.95f)]:F2}、絵 {tex.width}×{tex.height}";
        }
    }

    /// <summary>Blender から書き出した FBX の読み込みの設定（Art/Models/Vehicles/Blender と、2026-12-17 から設備の Art/Models/Props/Blender の下だけ）。</summary>
    public class BlenderModelImport : AssetPostprocessor
    {
        void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(BlenderCars.ModelDir + "/") && !assetPath.StartsWith(Sample4Vending.ModelDir + "/")) return;
            var mi = (ModelImporter)assetImporter;
            mi.globalScale = 1f;
            mi.useFileScale = true;
            mi.bakeAxisConversion = false;
            mi.importNormals = ModelImporterNormals.Import;
            mi.importTangents = ModelImporterTangents.CalculateMikk;
            mi.importBlendShapes = false;
            mi.importCameras = false;
            mi.importLights = false;
            mi.importVisibility = false;
            mi.animationType = ModelImporterAnimationType.None;
            mi.importAnimation = false;
            mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            mi.meshCompression = ModelImporterMeshCompression.Off;
            mi.isReadable = true; // 点検で頂点を読むため
            mi.optimizeMeshPolygons = false; mi.optimizeMeshVertices = false; // 頂点の順を Blender と同じに（点検の数を比べやすく）
            mi.weldVertices = false;
            mi.addCollider = false;
        }
    }
}
