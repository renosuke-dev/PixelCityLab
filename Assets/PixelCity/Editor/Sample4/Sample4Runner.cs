using System.Collections.Generic;
using System.Linq;
using PixelCity.LookTest;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-12 AIの形の試し（キャラ1人）塊C：3D から撮った走りのコマ（Pipeline/blender/char_run.py の person_runner3d_pix・_raw）を、
    /// 今の人物の板（PersonBillboard、光は P3）で、試験用のシーン Sample4_Town の道の上に、今の人物と並べて置く。比べるためだけ。
    /// - 板：Person_Runner3D_Pix（3Dドット絵）・Person_Runner3D_Raw（3Dそのまま）。1コマ 128ドット・板 0.5マス・足元が原点（今の人物の 2倍の細かさと同じ）。
    ///   RunFramesBoard がコマを送る（1回り 0.633秒、10コマ）。絵は横1列に 40コマ（5120ドット）なので、読み込みの最大の大きさを 8192 にする（この2枚だけ）。
    /// - 置き場所：見本の車の後ろ 2.2マス（同じ道の路面）。走る向き＝車の前（道の向き）。左から 今の人物（1倍）・今の人物（2倍の細かさ）・走りの板。
    /// - Sample4Switcher の 4つ目の物「走り」：X で選ぶ。Z で 3Dドット絵 ↔ 3Dそのまま。C でカメラ（ふつうの距離の真横・人物の目線の真横・近景の真横・ふつうの距離の斜め前）。
    /// 標準の街・街の暮らし・海辺の町・ビルドには入れない。メニュー「PixelCity > 作り込みの見本（4枚比べ） > 走りの板を作って試験用のシーンに足す」。
    /// 2026-12-13 キャラ2人目（アニメ調）：板を3つ足す（2人目ドット絵 Running・2人目そのまま Running・2人目ドット絵 Run_03〔1回り 0.8秒〕）。
    /// Z の並び：1人目ドット絵 → 1人目そのまま → 2人目ドット絵（Running）→ 2人目そのまま（Running）→ 2人目ドット絵（Run_03）
    /// → 並べて走る（1人目ドット絵と 2人目ドット絵〔Running〕を、走る向きに 0.45マスずらして同時に）。今の人物（1倍・2倍の細かさ）は、どの版でも後ろに立つ。
    /// </summary>
    public static class Sample4Runner
    {
        public const string ItemName = "走り（3Dから撮ったコマ）";
        public static readonly (string prefab, string tex, string label, float cycle)[] Boards =
        {
            ("Person_Runner3D_Pix", "person_runner3d_pix", "1人目ドット絵", 0.6333f),
            ("Person_Runner3D_Raw", "person_runner3d_raw", "1人目そのまま", 0.6333f),
            ("Person_Runner3D_Anime_Pix", "person_runner3d_anime_pix", "2人目ドット絵（Running）", 0.6333f),
            ("Person_Runner3D_Anime_Raw", "person_runner3d_anime_raw", "2人目そのまま（Running）", 0.6333f),
            ("Person_Runner3D_Anime_Run03_Pix", "person_runner3d_anime_run03_pix", "2人目ドット絵（Run_03）", 0.8f),
        };
        public const string PairLabel = "並べて走る（1人目ドット絵・2人目ドット絵 Running）";
        /// <summary>並べて走る版の板（Boards の番号）と、走る向きのずらし（マス）。</summary>
        static readonly (int board, float z)[] Pair = { (0, 0f), (2, 0.45f) };
        public static string[] Labels => Boards.Select(b => b.label).Append(PairLabel).ToArray();
        const int Frames = 10;
        const float Behind = 2.2f;        // 車の後ろ（マス）
        const float Gap = 0.45f;          // 人物の間（マス）

        [MenuItem("PixelCity/作り込みの見本（4枚比べ）/走りの板を作って試験用のシーンに足す")]
        static void Menu() => Debug.Log("[PixelCity] " + BuildAll() + "\n" + AddToScene());

        /// <summary>絵の読み込みの設定、材質（と P3 の材質）、Prefab。</summary>
        public static string BuildAll()
        {
            var log = new List<string>();
            foreach (var b in Boards)
            {
                string tp = $"{PixelAssetUtil.TextureFolder}/{b.tex}.png";
                AssetDatabase.ImportAsset(tp);
                var ti = AssetImporter.GetAtPath(tp) as TextureImporter;
                if (ti == null) { log.Add("絵が無い：" + tp); continue; }
                if (ti.maxTextureSize < 8192) { ti.maxTextureSize = 8192; ti.SaveAndReimport(); }
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(tp);
                log.Add($"{b.tex}：{tex.width}×{tex.height}、{ti.filterMode}、ミップ {ti.mipmapEnabled}（Bias {ti.mipMapBias}）、圧縮 {ti.textureCompression}、最大 {ti.maxTextureSize}");
                var mat = PixelAssetUtil.EnsureCutoutMaterial($"M_{b.prefab}", b.tex + ".png", 0.1f, PixelTextureImporter.CardAlphaCutoff);
                P3Material(mat);
                log.Add(SavePrefab(b.prefab, mat, b.cycle));
            }
            AssetDatabase.SaveAssets();
            return string.Join("\n", log);
        }

        /// <summary>P3 の材質（PersonLightingSetup.BuildMaterials と同じ作り。ほかの人物の材質は触らない）。</summary>
        static Material P3Material(Material src)
        {
            string path = $"{PixelAssetUtil.MaterialFolder}/{src.name}{PersonLightingSetup.Suffix}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(src); AssetDatabase.CreateAsset(m, path); }
            else m.CopyPropertiesFromMaterial(src);
            m.name = src.name + PersonLightingSetup.Suffix;
            m.shaderKeywords = src.shaderKeywords;
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            m.SetTexture("_EmissionMap", src.GetTexture("_BaseMap"));
            m.SetColor("_EmissionColor", Color.black);
            EditorUtility.SetDirty(m);
            return m;
        }

        static string SavePrefab(string name, Material mat, float cycle)
        {
            string path = $"{PixelAssetUtil.PrefabFolder}/{name}.prefab";
            bool exists = AssetDatabase.LoadAssetAtPath<GameObject>(path) != null;
            var root = exists ? PrefabUtility.LoadPrefabContents(path) : new GameObject(name);
            try
            {
                var pb = root.GetComponent<PersonBillboard>(); if (pb == null) pb = root.AddComponent<PersonBillboard>();
                pb.material = mat; pb.cells = Frames * 4; pb.cellSize = 0.5f; pb.cellIndex = new Vector4(0, Frames, 2 * Frames, 3 * Frames); pb.sitting = false;
                var rf = root.GetComponent<RunFramesBoard>(); if (rf == null) rf = root.AddComponent<RunFramesBoard>();
                rf.frames = Frames; rf.cycleSeconds = cycle; rf.editFrame = 0;
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { if (exists) PrefabUtility.UnloadPrefabContents(root); else Object.DestroyImmediate(root); }
            return path;
        }

        /// <summary>試験用のシーンを開き、「走り」の物を足して（前に足した物は作り直して）、保存する。</summary>
        public static string AddToScene()
        {
            AssetDatabase.Refresh();
            var scene = EditorSceneManager.OpenScene(Sample4Scene.ScenePath, OpenSceneMode.Single);
            var sw = Object.FindFirstObjectByType<Sample4Switcher>();
            if (sw == null) return "Sample4Switcher が無い";
            string r = AddItem(scene, sw);
            sw.item = 0; sw.version = 0; sw.view = 0; sw.Apply(true);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            return r;
        }

        /// <summary>開いている試験用のシーンに「走り」を足す（Sample4Scene.Build からも呼ぶ）。保存は呼ぶ側。</summary>
        public static string AddItem(Scene scene, Sample4Switcher sw)
        {
            var log = new List<string>();
            // 前に足した物を外す
            var items = sw.items.Where(it => it != null && it.name != ItemName).ToList();
            foreach (var t in sw.GetComponentsInChildren<Transform>(true).Where(t => t != null && t.name == ItemName).ToList()) Object.DestroyImmediate(t.gameObject);
            var carItem = items.FirstOrDefault(it => it.name == Sample4Scene.Items[1].label);
            var car = carItem?.versions.FirstOrDefault(g => g != null);
            if (car == null) return "見本の車が無い";
            var carHolder = car.transform.parent;
            // 置き場所：車の後ろ（同じ道）。路面の高さは、そこの地面の形から読む
            var spot = carHolder.position - carHolder.forward * Behind;
            float y = GroundY(spot, out string ground);
            spot.y = y;
            var holder = new GameObject(ItemName);
            holder.transform.SetParent(sw.transform, false);
            holder.transform.SetPositionAndRotation(spot, carHolder.rotation);
            log.Add($"走り：位置 ({spot.x:F2}, {spot.y:F3}, {spot.z:F2})、向き {carHolder.eulerAngles.y:F1}°（車の前と同じ）、地面 {ground}");
            // 近くの物（重なりの確かめ）
            var near = Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None)
                .Where(rd => rd.bounds.max.y > y + 0.02f && rd.bounds.min.y < y + 0.5f && !rd.transform.IsChildOf(sw.transform)
                    && rd.bounds.SqrDistance(spot + Vector3.up * 0.2f) < 0.36f * 0.36f)
                .Select(rd => rd.name).Distinct().Take(8).ToList();
            log.Add("まわり 0.36マス以内の物：" + (near.Count == 0 ? "なし" : string.Join("、", near)));

            var it = new Sample4Item { name = ItemName, versions = new GameObject[Boards.Length + 1], labels = Labels, onlyWhenSelected = true };
            for (int v = 0; v < Boards.Length; v++)
            {
                var go = Board(v, holder.transform, $"走りの板 {Boards[v].label}", 0f, log);
                if (go != null) it.versions[v] = go;
            }
            // 並べて走る（1人目ドット絵・2人目ドット絵 Running）
            var pair = new GameObject($"走りの板 {PairLabel}"); pair.transform.SetParent(holder.transform, false);
            foreach (var (b, z) in Pair) Board(b, pair.transform, Boards[b].label, z, log);
            it.versions[Boards.Length] = pair;
            // 今の人物（動きの絵は無い。立った姿）：走りの板の後ろ（画面の左）に、2倍の細かさ・1倍
            var people = new GameObject("今の人物（立った姿）"); people.transform.SetParent(holder.transform, false);
            foreach (var (pn, z) in new[] { ("Person_Man_2x", -Gap), ("Person_Man_A", -2f * Gap) })
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/{pn}.prefab");
                if (prefab == null) { log.Add(pn + " が無い"); continue; }
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, people.transform);
                go.name = pn == "Person_Man_2x" ? "今の人物（2倍の細かさ）" : "今の人物（1倍）";
                go.transform.localPosition = new Vector3(0f, 0f, z); go.transform.localRotation = Quaternion.identity;
            }
            it.person = people;
            it.views = Views(holder.transform);
            it.lightYaw = holder.transform.eulerAngles.y + 180f + 60f;
            items.Add(it);
            sw.items = items.ToArray();
            EditorUtility.SetDirty(sw);
            // 人物の光 P3：走りの板の材質を足す
            var plm = Object.FindFirstObjectByType<PersonLightingMode>();
            if (plm != null)
            {
                var from = plm.p3From.ToList(); var to = plm.p3To.ToList();
                foreach (var b in Boards)
                {
                    var src = AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/M_{b.prefab}.mat");
                    var p3 = AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/M_{b.prefab}{PersonLightingSetup.Suffix}.mat");
                    if (src == null || p3 == null || from.Contains(src)) continue;
                    from.Add(src); to.Add(p3);
                }
                plm.p3From = from.ToArray(); plm.p3To = to.ToArray(); EditorUtility.SetDirty(plm); plm.Apply();
                log.Add($"人物の光：{plm.mode}（下限 {plm.floor}）、P3 の材質 {plm.p3To.Length}");
            }
            else log.Add("人物の光の設定（PersonLightingMode）が無い");
            log.Add($"物の数 {sw.items.Length}（走りは {sw.items.Length} 番目。X で選ぶ）");
            return string.Join("\n", log);
        }

        static GameObject Board(int b, Transform parent, string name, float z, List<string> log)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/{Boards[b].prefab}.prefab");
            if (prefab == null) { log.Add(Boards[b].prefab + " が無い"); return null; }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.name = name;
            go.transform.localPosition = new Vector3(0f, 0f, z); go.transform.localRotation = Quaternion.identity;
            return go;
        }

        /// <summary>
        /// カメラ（★）：①ふつうの距離の真横（L2と同じ 俯角25°・距離10マス・画角30°。人物の右手の側から＝右向きの絵）
        /// ②人物の目線の真横（地面から1.5m、画角50°、2026-12-13：並べて走る版の4人〔今の人物2・1人目・2人目〕が画面の横に収まる距離 1.15マス。中心は4人の真ん中）③近景の真横（上へ10°、走りの板の背丈が画面の約6割）
        /// ④ふつうの距離の斜め前（正面から左へ35°＝前の絵）。
        /// </summary>
        static Sample4View[] Views(Transform holder)
        {
            float yaw = holder.eulerAngles.y;
            float side = yaw - 90f;   // 人物の右手の側から見る向き
            var groupC = holder.TransformPoint(new Vector3(0f, 0.22f, -0.5f * Gap));
            var runC = holder.TransformPoint(new Vector3(0f, 0.22f, 0f));
            const float eye = 0.375f, hd = 1.15f;
            float dy = eye - 0.22f;
            var list = new List<Sample4View>
            {
                new Sample4View { name = "ふつうの距離の真横（L2と同じ：俯角25°・距離10マス・画角30°、人物の右手の側から）", focus = groupC, yaw = side, pitch = 25f, distance = 10f, fov = 30f },
                new Sample4View { name = $"人物の目線の真横（地面から1.5m、画角50°、水平の距離 {hd}マス）", focus = groupC, yaw = side, pitch = Mathf.Atan2(dy, hd) * Mathf.Rad2Deg, distance = Mathf.Sqrt(hd * hd + dy * dy), fov = 50f },
                new Sample4View { name = "近景の真横（上へ10°、走りの板の背丈が画面の約6割）", focus = runC, yaw = side, pitch = 10f, distance = 0.4375f / (0.6f * 2f * Mathf.Tan(15f * Mathf.Deg2Rad)), fov = 30f },
                new Sample4View { name = "ふつうの距離の斜め前（正面から左へ35°・俯角25°・距離10マス）", focus = groupC, yaw = yaw + 180f + 35f, pitch = 25f, distance = 10f, fov = 30f },
            };
            return list.ToArray();
        }

        /// <summary>点 p の真下の、地面の形（高さ 0.3 より低い物）のいちばん上の高さ。</summary>
        static float GroundY(Vector3 p, out string name)
        {
            float best = float.NegativeInfinity; name = "不明";
            foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                var b = r.bounds; if (p.x < b.min.x || p.x > b.max.x || p.z < b.min.z || p.z > b.max.z || b.max.y > 0.3f) continue;
                var mf = r.GetComponent<MeshFilter>(); if (mf == null || mf.sharedMesh == null || !mf.sharedMesh.isReadable) continue;
                var m = mf.sharedMesh; var v = m.vertices; var tr = r.transform; var mats = r.sharedMaterials;
                for (int s = 0; s < m.subMeshCount; s++)
                {
                    var t = m.GetTriangles(s);
                    for (int i = 0; i < t.Length; i += 3)
                    {
                        Vector3 a = tr.TransformPoint(v[t[i]]), bb = tr.TransformPoint(v[t[i + 1]]), c = tr.TransformPoint(v[t[i + 2]]);
                        float d = (bb.z - c.z) * (a.x - c.x) + (c.x - bb.x) * (a.z - c.z); if (Mathf.Abs(d) < 1e-9f) continue;
                        float l1 = ((bb.z - c.z) * (p.x - c.x) + (c.x - bb.x) * (p.z - c.z)) / d, l2 = ((c.z - a.z) * (p.x - c.x) + (a.x - c.x) * (p.z - c.z)) / d, l3 = 1f - l1 - l2;
                        if (l1 < 0f || l2 < 0f || l3 < 0f) continue;
                        float y = l1 * a.y + l2 * bb.y + l3 * c.y;
                        if (y > best) { best = y; name = $"{r.name}（{(s < mats.Length && mats[s] != null ? mats[s].name : "?")}）"; }
                    }
                }
            }
            return float.IsNegativeInfinity(best) ? 0f : best;
        }

        // ---- 撮影（編集中。ボケなし。夕方 16:30） ----

        /// <summary>撮った絵（1280×720、上から数える）の上の位置。</summary>
        static Vector2 Project(Camera cam, Vector3 p)
        {
            var v = cam.worldToCameraMatrix.MultiplyPoint(p);
            var c = Matrix4x4.Perspective(cam.fieldOfView, (float)SceneShot.Width / SceneShot.Height, cam.nearClipPlane, cam.farClipPlane) * new Vector4(v.x, v.y, v.z, 1f);
            return new Vector2((c.x / c.w * 0.5f + 0.5f) * SceneShot.Width, (0.5f - c.y / c.w * 0.5f) * SceneShot.Height);
        }

        /// <summary>「走り」の物の番号。</summary>
        public static int ItemIndex(Sample4Switcher sw) => System.Array.FindIndex(sw.items, it => it != null && it.name == ItemName);

        /// <summary>走りの板を、編集中に見せるコマ f にする（シーンは保存しない）。</summary>
        public static void SetEditFrame(Sample4Switcher sw, int f)
        {
            var it = sw.items[ItemIndex(sw)];
            foreach (var go in it.versions) if (go != null) foreach (var rf in go.GetComponentsInChildren<RunFramesBoard>(true)) { rf.editFrame = f; rf.SetFrame(f); }
        }

        /// <summary>カメラ view で、走りの板（版 version）を撮る。返り値：画面の上での、走りの板と今の人物の 1ドットの大きさ（画素）など。</summary>
        public static string Shot(Sample4Switcher sw, string path, int version, int view, int frame)
        {
            int idx = ItemIndex(sw);
            SetEditFrame(sw, frame);
            Sample4Shots.Shot(sw, path, idx, version, view);
            // 画面の上の大きさ（撮ったときのカメラ。Shot はカメラを動かしたまま）
            sw.item = idx; sw.version = version; sw.view = view; sw.Apply(true);
            var cam = SceneShot.MainCamera();
            var it = sw.items[idx];
            var runs = it.versions[version].GetComponentsInChildren<PersonBillboard>(true).Select(p => p.transform);
            var rows = new List<string>();
            foreach (var t in runs.Concat(it.person.GetComponentsInChildren<PersonBillboard>().Select(p => p.transform)))
            {
                var pb = t.GetComponent<PersonBillboard>();
                Vector2 a = Project(cam, t.position), b = Project(cam, t.position + Vector3.up * pb.cellSize);
                float cellPx = Mathf.Abs(b.y - a.y);
                int dots = pb.material != null && pb.material.mainTexture != null ? pb.material.mainTexture.height : 0;
                rows.Add($"{t.name}：板の高さ {cellPx:F1}画素（{dots}ドット → 1ドット {cellPx / Mathf.Max(dots, 1):F2}画素）、足元の画素 ({a.x:F0}, {a.y:F0})、板の上 ({b.x:F0}, {b.y:F0})、絵 {pb.LastView}");
            }
            return $"{System.IO.Path.GetFileName(path)}：{sw.CurrentView().name}、コマ {frame}\n  " + string.Join("\n  ", rows);
        }
    }
}
