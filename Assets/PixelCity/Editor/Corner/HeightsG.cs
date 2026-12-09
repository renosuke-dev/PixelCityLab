using System.Collections.Generic;
using System.IO;
using System.Linq;
using PixelCity.Behavior;
using PixelCity.LookTest;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-09 人物と車の直し 塊G：高低差のある街の候補（★名前 NewTown_G・NewTownLife_G）。標準の街（平ら）は変えない。
    /// 作り方：塊F の学校・川・丘・海・山のシーン（TerrainF の作り込んだ学校の版）を作り、そこへ高さ（Behavior/Core/TownHeights）を付ける。
    /// - 地面（道・歩道・縁石・敷石・芝・土・砂・運動場・丘・海・山・遠くの野原）：メッシュを格子で切り、高さの分だけ上下させる（HeightMesh）。★Unity の Terrain は使わない（道や縁石の形をそのまま使えるため）。
    /// - 川：F の堤防の川は外し、地面に溝を切った川にする（水面は岸より 1.6m 低い。西の岸に水辺の道、岸に下りる階段）。道が川を渡る所は、すべて橋（橋の上の道は捨て、橋の床に置き換える）。人だけが渡る橋を1つ。
    /// - 建物：傾けない。敷地のいちばん高い所に置き、低い側に基礎の石積みを見せる。玄関の前の地面が低いときは、段を足す。
    /// - 設備・樹木・草花・柵・生け垣・人物：置いた位置の地面の高さへ（柵と生け垣は1つずつなので、坂に沿って段になる）。車：坂の傾きに合わせて傾ける。
    /// - 街灯の光と光の輪、設備の光、窓の明かり：高さを付けたあとで作り直すか、同じだけ上下させる。
    /// - 街の暮らし：TownHeightField（シーンの部品）が、住民と車を道の高さに置く（TownLifeDriver）。
    /// </summary>
    public static class HeightsG
    {
        public const string ScenePath = "Assets/PixelCity/Scenes/Candidates/NewTown_G.unity";
        public const string LifeScenePath = "Assets/PixelCity/Scenes/Candidates/NewTownLife_G.unity";
        public const string SpecPath = "Assets/PixelCity/Behavior/Town/TownSpec_G.txt";
        public const string Folder = PixelAssetUtil.ModelFolder + "/HeightsG";
        const float Dot = 1f / PixelAssetUtil.DotsPerUnit;

        [MenuItem("PixelCity/高低差の候補（塊G）/静止の街を作る")]
        static void Menu() => Debug.Log("[PixelCity] " + Build());
        [MenuItem("PixelCity/高低差の候補（塊G）/街の暮らしのシーンを作る")]
        static void MenuLife() => Debug.Log("[PixelCity] " + BuildLife());

        /// <summary>高さの決まりに、橋（T2c の道の線分が川を渡る所）を入れて返す。</summary>
        public static TownHeights Heights()
        {
            // T2c の街の暮らしの定義（TownSpec_T2c.txt。TownSpec_G.txt と同じ中身）の交差点と道の線分から
            var spec = TownSpec.Parse(File.ReadAllText("Assets/PixelCity/Behavior/Town/TownSpec_T2c.txt"));
            return TownHeights.ForTown(spec, TownLayoutBase.Curb + TownLayoutBase.Walk);
        }

        static readonly string[] RoadLike = { "Road", "Sidewalk", "Curb", "Paving", "RoadPaint", "Crossing", "Line", "StoneBlock" };
        static bool IsRoadLike(Material m) => m != null && RoadLike.Any(k => m.name.Contains(k)) && !m.name.Contains("Grass");

        public static string Build()
        {
            var log = new List<string>();
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder(PixelAssetUtil.ModelFolder, "HeightsG");
            TerrainF.ReusePrefabs = true; // 学校の Prefab は作り直さない（NewTown_F2 とのつながりを保つ）
            try { log.Add(TerrainF.Build(StandardTownC3.ScenePath, ScenePath, true).Split('\n').Last()); } finally { TerrainF.ReusePrefabs = false; }
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var H = Heights();
            float Hr(float x, float z) => (float)H.Road(x, z);
            float Hg(float x, float z) => (float)H.Ground(x, z);
            var top = scene.GetRootGameObjects().First(g => g.name == "学校・川・丘・海・山");
            // ---- F の川（堤防の川と橋）を外す ----
            var oldRiver = top.transform.Find("川"); if (oldRiver != null) Object.DestroyImmediate(oldRiver.gameObject);
            // 川の溝にかかる、外周の物を外す
            int removed = 0;
            foreach (var rn in new[] { "自然物", "設備", "T2cDecor" })
            {
                var r = scene.GetRootGameObjects().FirstOrDefault(g => g.name == rn); if (r == null) continue;
                foreach (Transform t in r.transform.Cast<Transform>().ToList())
                    if (H.InRiverCorridor(t.position.x + 0.0) && !t.name.StartsWith("Chunk")) { Object.DestroyImmediate(t.gameObject); removed++; }
            }
            log.Add($"川の溝にかかる外周の物を外した：{removed}");

            // ---- 地面のメッシュに高さを付ける ----
            // 切る線：街の範囲（x −34〜66、z −34〜68）は 1 おき（2 おきでは、砂浜と芝のように薄く重ねた面の間で、切り方の違いから 2ドットほどの差が出て、下の面が上に出た）。川の土手は 0.125 おき、学校の台地の縁は 0.075 おき（急な所を、高さの決まりに近い形で切る）。街の外は粗く
            var cutX = new List<float>(); var cutZ = new List<float>();
            for (float x = -34f; x <= 66f; x += 1f) cutX.Add(x);
            for (float z = -34f; z <= 68f; z += 1f) cutZ.Add(z);
            for (float x = (float)(H.RiverX - H.RiverHalf - H.BankW - 0.25f); x <= H.RiverX + H.RiverHalf + H.BankW + 0.25f; x += 0.125f) cutX.Add(x);
            cutX.AddRange(new[] { (float)(H.RiverX - H.RiverHalf), (float)(H.RiverX + H.RiverHalf), (float)(H.RiverX - H.RiverHalf - H.BankW), (float)(H.RiverX + H.RiverHalf + H.BankW) });
            foreach (var e in new[] { H.SchoolX0, H.SchoolX1 }) for (int i = -5; i <= 5; i++) cutX.Add((float)(e + (e < -5 ? -1 : 1) * (H.SchoolEdge * 0.5 + i * 0.075)));
            foreach (var e in new[] { H.SchoolZ0, H.SchoolZ1 }) for (int i = -5; i <= 5; i++) cutZ.Add((float)(e + (e < 30 ? -1 : 1) * (H.SchoolEdge * 0.5 + i * 0.075)));
            var riverCut = cutX.Where(x => System.Math.Abs(x - H.RiverX) < H.RiverHalf + H.BankW + 0.6).ToList(); // 遠くの野原と山は、川の溝の所だけ細かく（山を細かく切らない）
            // 遠くの野原（街の地面の下にも敷いてあり、街の地面の細いすき間をふさいでいる）は、街の下では 0.04 低くする（粗く切った面が、街の地面の上に出ないように）。x は 2 おき（山を細かく切らない）
            var farCutX = new List<float>(riverCut); for (float x = -34f; x <= 66f; x += 2f) farCutX.Add(x); farCutX.AddRange(cutX.Where(x => System.Math.Abs(x - H.SchoolX0) < 0.6 || System.Math.Abs(x - H.SchoolX1) < 0.6));
            float HgFar(float x, float z) { float w = Mathf.Min(Mathf.InverseLerp(-58f, -50f, x), Mathf.InverseLerp(95f, 88f, x), Mathf.InverseLerp(-58f, -50f, z), Mathf.InverseLerp(94f, 87f, z)); return Hg(x, z) - 0.04f * w; }
            // 街の地面（T2c_Ground）が覆う所：その下に隠れる、遠くの野原と海の板の小片は捨てる（三角形を増やさないため）
            bool UnderTown(Vector3 c) => c.x > -59f && c.x < 96f && c.z > -59f && c.z < 95f;
            int meshes = 0, tIn = 0, tOut = 0;
            var groundRoots = new[] { "T2c_Ground", "T2c_RoadLines", "玄関の通路" };
            var groundRenderers = new List<MeshRenderer>();
            foreach (var g in scene.GetRootGameObjects().Where(g => groundRoots.Contains(g.name) || g.name.EndsWith("_Ground") || g.name.EndsWith("_RoadLines"))) groundRenderers.AddRange(g.GetComponentsInChildren<MeshRenderer>(true));
            // 学校・丘・海・山の地面の形（Prefab ではない、メッシュだけの子）
            foreach (var r in top.GetComponentsInChildren<MeshRenderer>(true))
                if (PrefabUtility.GetNearestPrefabInstanceRoot(r.gameObject) == null && r.GetComponent<MeshFilter>() != null) groundRenderers.Add(r);
            foreach (var r in groundRenderers.Distinct())
            {
                var mf = r.GetComponent<MeshFilter>(); if (mf == null || mf.sharedMesh == null) continue;
                var mats = r.sharedMaterials; var mesh = mf.sharedMesh;
                bool far = r.name.Contains("遠くの山"), sea = r.name.StartsWith("海");
                float step = mesh.bounds.size.x > 150f ? 8f : 4f;
                System.Func<Vector3, bool> dropSlice = null;
                if (sea) dropSlice = c => UnderTown(c) && c.x + c.z > -14f;
                var m = HeightMesh.Displace(mesh, r.transform.localToWorldMatrix,
                    s => far ? HgFar : (s < mats.Length && IsRoadLike(mats[s])) ? Hr : Hg, step, far ? farCutX : cutX,
                    (s, c) => s < mats.Length && IsRoadLike(mats[s]) && H.OnBridge(new Vec2(c.x, c.z), -0.5), // 橋の床より 0.5 内側の道だけ捨てる（端は床の下に残す）
                    out int a, out int b,
                    (s, c) => { if (s < mats.Length && mats[s] != null && mats[s].name.Contains("Soil") && System.Math.Abs(c.x - H.RiverX) < H.RiverHalf + H.BankW + 0.2) { int gi = System.Array.FindIndex(mats, mm => mm != null && mm.name == "M_Grass"); if (gi >= 0) return gi; } return s; },
                    cutZ, dropSlice);
                tIn += a; tOut += b;
                // 2026-12-10 塊E：道の帯の下にある芝の頂点を、少し下げる（坂では、芝と道で三角形の分け方が違い、道の縁の下の芝が、縁の上に 2mm ほど出た所があった）
                if (r.name == "T2c_Ground") { int gi = System.Array.FindIndex(mats, mm => mm != null && mm.name == "M_Grass"); if (gi >= 0) RoadEdgeClip.SinkGrassUnderRoads(m, gi, TownShapeBuilder.PrepareForLife(new TownShapeT2c()), RoadEdgeClip.GrassSink); }
                string path = $"{Folder}/{SafeName(r.transform)}_{meshes}_Mesh.asset";
                var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if (existing != null) { EditorUtility.CopySerialized(m, existing); Object.DestroyImmediate(m); m = existing; } else AssetDatabase.CreateAsset(m, path);
                mf.sharedMesh = m; meshes++;
            }
            log.Add($"地面のメッシュ {meshes}（三角形 {tIn} → {tOut}）");

            // ---- 建物（傾けない。敷地のいちばん高い所に置き、基礎の石積みと、玄関の段） ----
            var stone = AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/M_C3_Stone.mat");
            var concrete = AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/M_C3_Concrete.mat");
            var plinth = new SchoolC3.MB(); int nb = 0, steps = 0, plinths = 0;
            var buildingRoots = scene.GetRootGameObjects().Where(g => g.name == "建物").SelectMany(g => g.transform.Cast<Transform>()).ToList();
            foreach (Transform t in top.GetComponentsInChildren<Transform>(true))
                if (t.name.StartsWith("校舎") || t.name.StartsWith("体育館")) buildingRoots.Add(t);
            var moved = new HashSet<Transform>(buildingRoots);
            foreach (var t in buildingRoots)
            {
                var rs = t.GetComponentsInChildren<MeshRenderer>(); if (rs.Length == 0) continue;
                // 足もとの形：地面に接する頂点（建物の床の高さから 0.03 以内）を、建物の向きで囲む四角（看板・ひさしは入れない）
                float y0 = t.position.y; var lo = new Vector2(float.MaxValue, float.MaxValue); var hi = new Vector2(float.MinValue, float.MinValue);
                // 本体（いちばん大きいメッシュ）の、縦の面（壁）の頂点だけを使う（看板・郵便受け・敷石などを入れない）
                var body = rs.OrderByDescending(r => r.bounds.size.x * r.bounds.size.y * r.bounds.size.z).First();
                foreach (var r in new[] { body })
                {
                    var mf = r.GetComponent<MeshFilter>(); if (mf == null || mf.sharedMesh == null) continue;
                    var m2w = r.transform.localToWorldMatrix; var nrm = mf.sharedMesh.normals; var verts = mf.sharedMesh.vertices;
                    for (int vi = 0; vi < verts.Length; vi++)
                    {
                        var v = verts[vi]; if (nrm.Length == verts.Length && Mathf.Abs(m2w.MultiplyVector(nrm[vi]).normalized.y) > 0.3f) continue;
                        var w = m2w.MultiplyPoint3x4(v); if (w.y > y0 + 0.03f) continue;
                        var l = t.InverseTransformPoint(w); lo = Vector2.Min(lo, new Vector2(l.x, l.z)); hi = Vector2.Max(hi, new Vector2(l.x, l.z));
                    }
                }
                if (lo.x > hi.x) continue;
                float hmax = float.MinValue, hmin = float.MaxValue;
                for (int i = 0; i <= 4; i++) for (int j = 0; j <= 4; j++) { var w = t.TransformPoint(new Vector3(Mathf.Lerp(lo.x, hi.x, i * 0.25f), 0f, Mathf.Lerp(lo.y, hi.y, j * 0.25f))); float h = Hr(w.x, w.z); hmax = Mathf.Max(hmax, h); hmin = Mathf.Min(hmin, h); }
                t.position = new Vector3(t.position.x, y0 + hmax, t.position.z); nb++;
                if (hmax - hmin > 0.01f)
                {
                    // 基礎の石積み（足もとの四角より 1ドット内側。いちばん低い所の少し下から、建物の床の高さまで。建物の向きのまま）
                    var rt = t.right; rt.y = 0; rt.Normalize(); var fw = t.forward; fw.y = 0; fw.Normalize();
                    var c = t.TransformPoint(new Vector3((lo.x + hi.x) * 0.5f, 0f, (lo.y + hi.y) * 0.5f));
                    RotBox(plinth, stone, new Vector3(c.x, 0f, c.z), rt * ((hi.x - lo.x) * 0.5f - Dot), fw * ((hi.y - lo.y) * 0.5f - Dot), y0 + hmin - 0.06f, y0 + hmax - 0.004f); // 上の面は建物の床の少し下（重なってちらつかないように）
                    plinths++;
                }
                // 玄関の前の段：扉の面（M_C3_Door…・M_C3_SchoolEntrance）の前の地面が床より低いとき
                foreach (var r in t.GetComponentsInChildren<MeshRenderer>())
                {
                    var mats = r.sharedMaterials;
                    for (int s = 0; s < mats.Length; s++)
                    {
                        if (mats[s] == null || !(mats[s].name.StartsWith("M_C3_Door") || mats[s].name.Contains("Entrance") || mats[s].name.Contains("BackDoor"))) continue;
                        foreach (var f in PropGlowsC3.Faces(r, s, 0.02f, true))
                        {
                            if (f.c.y - (t.position.y) > 0.6f) continue; // 1階の扉だけ
                            var front = f.c + f.n * 0.25f; float drop = t.position.y - Hr(front.x, front.z);
                            if (drop < 0.02f) continue;
                            int k = Mathf.Max(1, Mathf.RoundToInt(drop / 0.0625f));
                            for (int i = 0; i < k; i++)
                            {
                                // 段 i の上の面は床から drop×i/k 下。下は前の地面より少し下まで（浮かないように）。扉の向きのままの箱
                                float top0 = t.position.y - drop * i / k, d0 = 0.12f + i * 0.1f;
                                var sc = new Vector3(f.c.x, 0f, f.c.z) + f.n * (d0 - 0.05f); sc.y = 0f;
                                var nh = new Vector3(f.n.x, 0f, f.n.z).normalized; var rgt = Vector3.Cross(Vector3.up, nh);
                                RotBox(plinth, concrete, sc, rgt * (Mathf.Max(0.5f, f.w + 0.15f) * 0.5f), nh * 0.05f, t.position.y - drop - 0.06f, top0 - 0.002f);
                            }
                            steps++;
                        }
                    }
                }
            }
            if (nb > 0)
            {
                var (pm, pmats) = plinth.Save($"{Folder}/Plinths_Mesh.asset");
                var pg = new GameObject("高低差の基礎と段"); UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(pg, scene);
                pg.AddComponent<MeshFilter>().sharedMesh = pm; pg.AddComponent<MeshRenderer>().sharedMaterials = pmats;
            }
            log.Add($"建物 {nb}（基礎の石積み {plinths}、段：扉 {steps}）");

            // ---- 物を地面の高さへ（車は傾ける） ----
            int np = 0;
            void Lift(Transform t, bool car)
            {
                var p = t.position; float h = Hg(p.x, p.z);
                if (car)
                {
                    var f = t.forward; f.y = 0; f.Normalize(); var r = Vector3.Cross(Vector3.up, f);
                    float pitch = Mathf.Atan2(Hr(p.x + f.x * 0.5f, p.z + f.z * 0.5f) - Hr(p.x - f.x * 0.5f, p.z - f.z * 0.5f), 1f) * Mathf.Rad2Deg;
                    float roll = Mathf.Atan2(Hr(p.x + r.x * 0.2f, p.z + r.z * 0.2f) - Hr(p.x - r.x * 0.2f, p.z - r.z * 0.2f), 0.4f) * Mathf.Rad2Deg;
                    t.rotation = Quaternion.LookRotation(f) * Quaternion.Euler(-pitch, 0f, roll);
                    h = Hr(p.x, p.z);
                }
                t.position = new Vector3(p.x, p.y + h, p.z); np++;
            }
            foreach (var rn in new[] { "設備", "自然物", "車", "人物", "人物を写す位置（C1〜C3）", "煙突の煙", "街灯の光" })
            {
                var r = scene.GetRootGameObjects().FirstOrDefault(g => g.name == rn); if (r == null) continue;
                foreach (Transform t in r.transform.Cast<Transform>().ToList()) Lift(t, rn == "車");
            }
            // 学校・丘・海・山の、Prefab の物（ベンチ、人物、街灯、塀、柵、木など）
            foreach (Transform t in top.GetComponentsInChildren<Transform>(true).ToList())
            {
                if (moved.Contains(t)) continue;
                if (PrefabUtility.GetNearestPrefabInstanceRoot(t.gameObject) != t.gameObject) continue;
                if (moved.Any(m => t.IsChildOf(m))) continue;
                Lift(t, false);
            }
            // 草の房の区画（T2cDecor）：板ごとの位置を、その所の地面の高さへ
            int cards = 0;
            var decor = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "T2cDecor");
            // 短い草のメッシュ（区画ごと）：頂点ごとに、その所の地面の高さへ。川の水面と下の土手にかかる草は外す
            if (decor != null)
                foreach (var mf in decor.GetComponentsInChildren<MeshFilter>(true))
                {
                    var src = mf.sharedMesh; if (src == null || src.vertexCount == 0) continue;
                    var m = Object.Instantiate(src); m.name = src.name + "_G";
                    var l2w = mf.transform.localToWorldMatrix; var w2l = mf.transform.worldToLocalMatrix;
                    var v = m.vertices;
                    for (int i = 0; i < v.Length; i++) { var wp = l2w.MultiplyPoint3x4(v[i]); v[i] = w2l.MultiplyPoint3x4(wp + Vector3.up * Hg(wp.x, wp.z)); }
                    m.vertices = v;
                    for (int s = 0; s < m.subMeshCount; s++)
                    {
                        var tri = m.GetTriangles(s); var keep = new List<int>();
                        for (int i = 0; i + 2 < tri.Length; i += 3) { var c = l2w.MultiplyPoint3x4((v[tri[i]] + v[tri[i + 1]] + v[tri[i + 2]]) / 3f); if (System.Math.Abs(c.x - H.RiverX) < H.RiverHalf + H.BankW * 0.5) continue; keep.Add(tri[i]); keep.Add(tri[i + 1]); keep.Add(tri[i + 2]); }
                        m.SetTriangles(keep, s);
                    }
                    m.RecalculateBounds(); cards++;
                    string path = $"{Folder}/Decor_{src.name}.asset";
                    var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                    if (existing != null) { EditorUtility.CopySerialized(m, existing); Object.DestroyImmediate(m); m = existing; } else AssetDatabase.CreateAsset(m, path);
                    mf.sharedMesh = m;
                }
            if (decor != null)
                foreach (var bb in decor.GetComponentsInChildren<PixelBillboards>(true))
                {
                    var l2w = bb.transform.localToWorldMatrix; var w2l = bb.transform.worldToLocalMatrix; float lo = float.MaxValue, hi = float.MinValue;
                    for (int i = 0; i < bb.cards.Count; i++)
                    {
                        var c = bb.cards[i]; var wp = l2w.MultiplyPoint3x4(c.position); float h = Hg(wp.x, wp.z);
                        c.position = w2l.MultiplyPoint3x4(wp + Vector3.up * h); bb.cards[i] = c; lo = Mathf.Min(lo, h); hi = Mathf.Max(hi, h); cards++;
                    }
                    if (bb.cards.Count > 0) { var lb = bb.localBounds; lb.Encapsulate(lb.min + Vector3.up * lo); lb.Encapsulate(lb.max + Vector3.up * hi); bb.localBounds = lb; }
                    EditorUtility.SetDirty(bb);
                }
            log.Add($"物を地面の高さへ：{np}、短い草の区画と草の房の板 {cards}");

            // ---- 川（溝の水面、水辺の道、階段）と橋 ----
            log.Add(River(top.transform, H));
            log.Add(SchoolSteps(top.transform, H));
            // ---- 夜の窓の明かり・設備の光を作り直す ----
            log.Add(TownEffectsBuilder.BuildWindowLights(StandardTownBuilder.Town, "NewTownG"));
            log.Add(PropGlowsC3.Build(scene, true));
            log.Add(ExtraLamps(scene, top.transform));
            // ---- 視点（K1〜K6・C1〜C3 など）の注視点を、その所の道の高さへ。カメラの台の家の位置も ----
            int nv = 0;
            foreach (var views in Object.FindObjectsByType<NewTownViews>(FindObjectsSortMode.None))
            {
                foreach (var lv in views.views) if (!lv.rigOverview && !lv.rigStreet) { lv.focus.y += Hr(lv.focus.x, lv.focus.z); nv++; }
                EditorUtility.SetDirty(views);
            }
            foreach (var rig in Object.FindObjectsByType<CameraRig>(FindObjectsSortMode.None)) { var hp = rig.homeFocus; rig.homeFocus = new Vector3(hp.x, hp.y + Hr(hp.x, hp.z), hp.z); var rp = rig.transform.position; rig.transform.position = new Vector3(rp.x, rp.y + Hr(rp.x, rp.z), rp.z); EditorUtility.SetDirty(rig); }
            log.Add($"視点の注視点を道の高さへ：{nv}");
            // ---- 街の暮らしのための高さ ----
            foreach (var old in scene.GetRootGameObjects().Where(g => g.name == "高さの決まり").ToList()) Object.DestroyImmediate(old);
            var hf = new GameObject("高さの決まり"); UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(hf, scene); var hfc = hf.AddComponent<TownHeightField>(); hfc.junctions = H.Junctions.Select(j => new Vector3((float)j.c.X, (float)j.c.Z, (float)j.r)).ToArray();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            log.Add("保存：" + ScenePath);
            return string.Join("\n", log);
        }

        /// <summary>学校の台地（街より 1m 高い）の、校門の前の段（歩道から校門まで）。段の上に立つ人物などは、段の上の面の高さへ。</summary>
        static string SchoolSteps(Transform top, TownHeights H)
        {
            var gate = top.GetComponentsInChildren<Transform>().FirstOrDefault(t => PrefabUtility.GetNearestPrefabInstanceRoot(t.gameObject) == t.gameObject && t.name.StartsWith("校門"));
            if (gate == null) return "校門がありません";
            var stone = AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/M_C3_Stone.mat");
            var g = new SchoolC3.MB(); float x = gate.position.x, half = 0.6f;
            float za = (float)(H.SchoolZ0 - H.SchoolEdge) - 0.05f, zb = (float)H.SchoolZ0 + 0.02f;
            float lo = (float)H.Road(x, za), hi = (float)H.Road(x, zb);
            int n = Mathf.Max(3, Mathf.RoundToInt((hi - lo) / 0.0625f));
            var tops = new float[n];
            for (int i = 0; i < n; i++)
            {
                float z0 = Mathf.Lerp(za, zb, (float)i / n), z1 = Mathf.Lerp(za, zb, (i + 1f) / n);
                float hz = Mathf.Max((float)H.Road(x - half, z1), (float)H.Road(x + half, z1));
                tops[i] = i == n - 1 ? hi + 0.002f : Mathf.Lerp(lo, hi, (i + 1f) / n) + 0.002f; tops[i] = Mathf.Max(tops[i], hz + 0.002f);
                RotBox(g, stone, new Vector3(x, 0f, (z0 + z1) * 0.5f), Vector3.right * half, Vector3.forward * ((z1 - z0) * 0.5f + 0.005f), lo - 0.06f, tops[i]);
                foreach (float sx in new[] { -1f, 1f }) RotBox(g, stone, new Vector3(x + sx * (half + 0.05f), 0f, (z0 + z1) * 0.5f), Vector3.right * 0.05f, Vector3.forward * ((z1 - z0) * 0.5f + 0.005f), lo - 0.06f, tops[i] + 0.08f);
            }
            var (m, mats) = g.Save($"{Folder}/SchoolSteps_Mesh.asset");
            var go = new GameObject("校門の前の段"); go.transform.SetParent(top, false);
            go.AddComponent<MeshFilter>().sharedMesh = m; go.AddComponent<MeshRenderer>().sharedMaterials = mats;
            int moved = 0;
            foreach (var t in top.GetComponentsInChildren<Transform>().Where(t => PrefabUtility.GetNearestPrefabInstanceRoot(t.gameObject) == t.gameObject).ToList())
            {
                var p = t.position; if (System.Math.Abs(p.x - x) > half || p.z < za || p.z > zb) continue;
                int i = Mathf.Clamp((int)((p.z - za) / (zb - za) * n), 0, n - 1); t.position = new Vector3(p.x, tops[i], p.z); moved++;
            }
            return $"校門の前の段 {n}段（高さ {(hi - lo) * 4:F2}m）、段の上へ動かした物 {moved}";
        }

        /// <summary>塊F で足した街灯（丘の上・海沿い。学校・川・丘・海・山の下）にも、標準の街灯と同じ光源と光の輪を付ける（2026-12-09 塊C の続き。点く時刻は LampLights の決まりのまま）。</summary>
        static string ExtraLamps(UnityEngine.SceneManagement.Scene scene, Transform top)
        {
            var root = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "街灯の光"); if (root == null) return "街灯の光がありません";
            var comp = root.GetComponent<LampLights>(); if (comp == null || comp.lights == null || comp.lights.Length == 0 || comp.halos == null || comp.halos.Length == 0) return "LampLights がありません";
            var lampMat = comp.lampMaterial; var refLight = comp.lights[0]; var refHalo = comp.halos[0];
            var lights = comp.lights.ToList(); var halos = comp.halos.ToList(); int n = 0;
            foreach (var r in top.GetComponentsInChildren<MeshRenderer>())
            {
                int i = System.Array.IndexOf(r.sharedMaterials, lampMat); if (i < 0) continue;
                var inst = PrefabUtility.GetNearestPrefabInstanceRoot(r.gameObject); var name = inst != null ? inst.name : r.name;
                var mf = r.GetComponent<MeshFilter>(); var c = r.transform.TransformPoint(mf.sharedMesh.GetSubMesh(i).bounds.center);
                var lg = new GameObject($"光源（{name}、塊F の街灯）"); lg.transform.SetParent(root.transform, false); lg.transform.position = c - Vector3.up * 0.03f;
                var l = lg.AddComponent<Light>(); l.type = LightType.Point; l.range = refLight.range; l.intensity = refLight.intensity; l.color = refLight.color; l.shadows = LightShadows.None; lights.Add(l);
                var hg = new GameObject($"光の輪（{name}、塊F の街灯）"); hg.transform.SetParent(root.transform, false); hg.transform.position = c; hg.transform.localScale = refHalo.transform.localScale;
                hg.AddComponent<MeshFilter>().sharedMesh = refHalo.GetComponent<MeshFilter>().sharedMesh;
                var hr = hg.AddComponent<MeshRenderer>(); hr.sharedMaterial = refHalo.sharedMaterial; hr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; hr.receiveShadows = false; halos.Add(hr);
                n++;
            }
            comp.lights = lights.ToArray(); comp.halos = halos.ToArray(); EditorUtility.SetDirty(comp);
            return $"塊F の街灯に光源と光の輪：{n}（街灯の光 合わせて {lights.Count}）";
        }

        /// <summary>向きのある箱（横の4面と上の面）。a・b は中心から横の面までの向きと長さ。</summary>
        static void RotBox(SchoolC3.MB g, Material m, Vector3 c, Vector3 a, Vector3 b, float y0, float y1)
        {
            int s = g.S(m);
            var p = new[] { c - a - b, c + a - b, c + a + b, c - a + b };
            for (int i = 0; i < 4; i++)
            {
                var p0 = p[i]; var p1 = p[(i + 1) % 4]; var n = ((p0 + p1) * 0.5f - c); n.y = 0; n.Normalize();
                float u0 = Vector3.Dot(p0, new Vector3(-n.z, 0, n.x)), u1 = Vector3.Dot(p1, new Vector3(-n.z, 0, n.x));
                g.b.AddQuadFacing(s, new Vector3(p0.x, y0, p0.z), new Vector3(p1.x, y0, p1.z), new Vector3(p1.x, y1, p1.z), new Vector3(p0.x, y1, p0.z), new Vector2(u0, y0), new Vector2(u1, y0), new Vector2(u1, y1), new Vector2(u0, y1), n);
            }
            g.b.AddQuadFacing(s, new Vector3(p[0].x, y1, p[0].z), new Vector3(p[1].x, y1, p[1].z), new Vector3(p[2].x, y1, p[2].z), new Vector3(p[3].x, y1, p[3].z), new Vector2(p[0].x, p[0].z), new Vector2(p[1].x, p[1].z), new Vector2(p[2].x, p[2].z), new Vector2(p[3].x, p[3].z), Vector3.up);
        }

        static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));
        static string SafeName(Transform t) => new string(t.name.Select(ch => char.IsLetterOrDigit(ch) ? ch : '_').ToArray());

        /// <summary>川：溝の水面（南へ下る）、西の岸の水辺の道、岸に下りる階段、道の橋、人だけが渡る橋。</summary>
        static string River(Transform top, TownHeights H)
        {
            var root = new GameObject("川（高低差の候補）"); root.transform.SetParent(top, false);
            Material M(string n) => AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/{n}.mat");
            var water = M("M_C3_Water"); var shore = M("M_C3_WaterShore"); var paving = M("M_C3_Paving"); var stone = M("M_C3_Stone");
            var concBridge = CornerBuilder.Lit("M_C3_BridgeConcrete", $"{CornerC3.TexSub}/bridge_concrete_c3.png", Color.white, 0.1f);
            var railing = PixelAssetUtil.EnsureCutoutMaterial("M_C3_BridgeRailing", $"{CornerC3.TexSub}/part_bridge_railing_c3.png", 0.25f);
            var post = PixelAssetUtil.EnsureCutoutMaterial("M_C3_BridgePost", $"{CornerC3.TexSub}/part_bridge_post_c3.png", 0.25f);
            var plate = PixelAssetUtil.EnsureCutoutMaterial("M_C3_BridgePlate", $"{CornerC3.TexSub}/part_bridge_plate_c3.png", 0.25f);
            var drain = PixelAssetUtil.EnsureCutoutMaterial("M_C3_BridgeDrain", $"{CornerC3.TexSub}/part_bridge_drain_c3.png", 0.25f);
            var road = M("M_C3_Road_Town"); if (road == null) road = M("M_C3_Road"); var sidewalk = M("M_C3_Sidewalk"); var metal = M("M_C3_Paint_Gutter");
            var g = new SchoolC3.MB();
            float rx = (float)H.RiverX, wh = (float)(H.RiverHalf - 0.3), z0 = -60f, z1 = 96f; // 街の地面の南北の端まで（南の端の水面は、海の水面とほぼ同じ高さ）
            // 水面（溝の底より上。南へ下る）と岸の近くの帯
            // ★水辺の道は、2つの道の橋の間（z −2.5〜40.5）だけ。橋の下は、床の下から水辺の道まで約 1m しかなく、人が通れないため。両端に岸の上へ上がる階段
            const float PathZ0 = -2.5f, PathZ1 = 40.5f;
            for (float z = z0; z < z1; z += 1f)
            {
                float y0 = (float)H.RiverWater(z), y1 = (float)H.RiverWater(z + 1f);
                void Strip(Material mat, float x0, float x1)
                {
                    int s = g.S(mat);
                    g.b.AddQuadFacing(s, new Vector3(x0, y0, z), new Vector3(x0, y1, z + 1f), new Vector3(x1, y1, z + 1f), new Vector3(x1, y0, z), new Vector2(x0, z), new Vector2(x0, z + 1f), new Vector2(x1, z + 1f), new Vector2(x1, z), Vector3.up);
                }
                Strip(water, rx - wh + 0.3f, rx + wh - 0.3f); Strip(shore, rx - wh, rx - wh + 0.3f); Strip(shore, rx + wh - 0.3f, rx + wh);
                // 西の岸の水辺の道（水面より 0.08 上の敷石の帯。溝の斜面の下の段）
                float za = Mathf.Max(z, PathZ0), zb = Mathf.Min(z + 1f, PathZ1);
                if (zb - za < 0.01f) continue;
                float py0 = (float)H.RiverWater(za) + 0.08f, py1 = (float)H.RiverWater(zb) + 0.08f, px0 = rx - (float)H.RiverHalf, px1 = px0 + 0.55f;
                int sp = g.S(paving);
                g.b.AddQuadFacing(sp, new Vector3(px0, py0, za), new Vector3(px0, py1, zb), new Vector3(px1, py1, zb), new Vector3(px1, py0, za), new Vector2(px0, za), new Vector2(px0, zb), new Vector2(px1, zb), new Vector2(px1, za), Vector3.up);
                // 水辺の道の水の側の、低い石の縁
                g.Box(stone, new Vector3(px1 + 0.02f, (py0 + py1) * 0.5f - 0.05f, (za + zb) * 0.5f), new Vector3(0.05f, 0.12f, zb - za));
            }
            // 水辺の道の両端の石の止め
            foreach (float ze in new[] { PathZ0, PathZ1 }) { float py = (float)H.RiverWater(ze) + 0.08f; g.Box(stone, new Vector3(rx - (float)H.RiverHalf + 0.275f, py - 0.05f, ze), new Vector3(0.6f, 0.14f, 0.06f)); }
            // 岸に下りる階段（西の岸、3か所：水辺の道の両端と中ほど）。踏み面の上は、その踏み面の岸の側の端の地面の高さ（斜面に埋めた段）
            int stairs = 0;
            foreach (float zs in new[] { PathZ0 + 0.35f, 19.0f, PathZ1 - 0.35f })
            {
                float botY = (float)H.RiverWater(zs) + 0.08f;
                float x0 = rx - (float)(H.RiverHalf + H.BankW) - 0.15f, x1 = rx - (float)H.RiverHalf + 0.25f;
                float topY = (float)H.Ground(x0, zs);
                int n = Mathf.Max(3, Mathf.RoundToInt((topY - botY) / 0.0625f));
                var tops = new float[n + 1];
                for (int i = 0; i < n; i++) { float xa = Mathf.Lerp(x0, x1, (float)i / n); tops[i] = Mathf.Max((float)H.Ground(xa, zs) + 0.015f, botY); }
                tops[n] = botY;
                for (int i = 0; i < n; i++)
                {
                    float xa = Mathf.Lerp(x0, x1, (float)i / n), xb = Mathf.Lerp(x0, x1, (i + 1f) / n);
                    RotBox(g, stone, new Vector3((xa + xb) * 0.5f, 0f, zs), Vector3.right * ((xb - xa) * 0.5f + 0.01f), Vector3.forward * 0.25f, botY - 0.1f, tops[i]);
                }
                // 手すり（両側。踏み面の高さに沿う帯と、2段おきの柱）
                foreach (float side in new[] { -0.27f, 0.27f })
                {
                    int sm = g.S(metal);
                    for (int i = 0; i < n; i++)
                    {
                        float xa = Mathf.Lerp(x0, x1, (float)i / n), xb = Mathf.Lerp(x0, x1, (i + 1f) / n), ya = tops[i] + 0.22f, yb = tops[i + 1] + 0.22f;
                        foreach (float fz in new[] { -1f, 1f })
                        {
                            float zz = zs + side + fz * Dot;
                            g.b.AddQuadFacing(sm, new Vector3(xa, ya, zz), new Vector3(xb, yb, zz), new Vector3(xb, yb + 2 * Dot, zz), new Vector3(xa, ya + 2 * Dot, zz), new Vector2(xa, ya), new Vector2(xb, yb), new Vector2(xb, yb + 2 * Dot), new Vector2(xa, ya + 2 * Dot), new Vector3(0, 0, fz));
                        }
                        if (i % 2 == 0) g.Box(metal, new Vector3(xa + 0.03f, tops[i] + 0.11f, zs + side), new Vector3(2 * Dot, 0.22f, 2 * Dot));
                    }
                    g.Box(metal, new Vector3(x1 - 0.03f, botY + 0.11f, zs + side), new Vector3(2 * Dot, 0.22f, 2 * Dot));
                }
                stairs++;
            }
            var (rm, rmats) = g.Save($"{Folder}/River_Mesh.asset");
            var rgo = new GameObject("川の水面と水辺の道"); rgo.transform.SetParent(root.transform, false);
            rgo.AddComponent<MeshFilter>().sharedMesh = rm; rgo.AddComponent<MeshRenderer>().sharedMaterials = rmats;
            var ws = top.GetComponent<WaterScroll>(); if (ws != null) ws.materials = new[] { water, shore };
            string rbLog = RoadBridges(root.transform, H);
            // 人だけが渡る橋（★ z＝12。両岸の土手の上を結ぶ、細い鉄の橋。西の岸の階段の近く）
            {
                var fg = new SchoolC3.MB(); float zf = 12f, w = 0.35f;
                float xa = rx - (float)(H.RiverHalf + H.BankW) - 0.2f, xb = rx + (float)(H.RiverHalf + H.BankW) + 0.2f;
                float ya = (float)H.Road(xa, zf), yb = (float)H.Road(xb, zf);
                int n = 24;
                for (int i = 0; i < n; i++)
                {
                    float t0 = (float)i / n, t1 = (i + 1f) / n, x0 = Mathf.Lerp(xa, xb, t0), x1 = Mathf.Lerp(xa, xb, t1);
                    float arch(float t) => Mathf.Lerp(ya, yb, t) + 0.12f * Mathf.Sin(t * Mathf.PI);
                    float y0 = arch(t0), y1 = arch(t1);
                    var wood = M("M_C3_Wood"); int s = fg.S(wood != null ? wood : paving);
                    fg.b.AddQuadFacing(s, new Vector3(x0, y0, zf - w), new Vector3(x0, y0, zf + w), new Vector3(x1, y1, zf + w), new Vector3(x1, y1, zf - w), new Vector2(x0, zf - w), new Vector2(x0, zf + w), new Vector2(x1, zf + w), new Vector2(x1, zf - w), Vector3.up);
                    fg.Box(metal, new Vector3((x0 + x1) * 0.5f, (y0 + y1) * 0.5f - 0.04f, zf - w), new Vector3(x1 - x0 + 0.01f, 0.08f, 2 * Dot));
                    fg.Box(metal, new Vector3((x0 + x1) * 0.5f, (y0 + y1) * 0.5f - 0.04f, zf + w), new Vector3(x1 - x0 + 0.01f, 0.08f, 2 * Dot));
                    foreach (float sz in new[] { -w, w }) { fg.Box(metal, new Vector3((x0 + x1) * 0.5f, (y0 + y1) * 0.5f + 0.24f, zf + sz), new Vector3(x1 - x0 + 0.01f, 2 * Dot, 2 * Dot)); if (i % 2 == 0) fg.Box(metal, new Vector3(x0, y0 + 0.12f, zf + sz), new Vector3(2 * Dot, 0.24f, 2 * Dot)); }
                }
                var (fm, fmats) = fg.Save($"{Folder}/FootBridge_Mesh.asset");
                var fgo = new GameObject("人だけが渡る橋"); fgo.transform.SetParent(root.transform, false);
                fgo.AddComponent<MeshFilter>().sharedMesh = fm; fgo.AddComponent<MeshRenderer>().sharedMaterials = fmats;
            }
            return $"川：水面（岸より {H.RiverDepth * 4:F1}m 低い。南へ下る）、西の岸の水辺の道、岸に下りる階段 {stairs}、道の橋 {H.Bridges.Count}、人だけが渡る橋 1（{rbLog}）";
        }

        /// <summary>
        /// 道の橋（2026-12-09 車の窓とミラー 塊B で River から分けた。欄干と親柱を左右でそろえる直しを含む）。
        /// root の下の「橋{n}（道）」を作る（あれば、メッシュとマテリアルだけ差し替える）。メッシュは Bridge{n}_Mesh.asset に上書きする。
        /// </summary>
        /// <summary>2026-12-10 塊E：橋の床の高さ（H.Road からの差）。街の車道は −0.0313、歩道は +0.002（縁石の高さ 0.0333）。</summary>
        public const float DeckRoad = -0.029f, DeckWalk = 0.004f;
        public static string RoadBridges(Transform root, TownHeights H)
        {
            Material M(string n) => AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/{n}.mat");
            var stone = M("M_C3_Stone");
            var concBridge = CornerBuilder.Lit("M_C3_BridgeConcrete", $"{CornerC3.TexSub}/bridge_concrete_c3.png", Color.white, 0.1f);
            var railing = PixelAssetUtil.EnsureCutoutMaterial("M_C3_BridgeRailing", $"{CornerC3.TexSub}/part_bridge_railing_c3.png", 0.25f);
            var post = PixelAssetUtil.EnsureCutoutMaterial("M_C3_BridgePost", $"{CornerC3.TexSub}/part_bridge_post_c3.png", 0.25f);
            var plate = PixelAssetUtil.EnsureCutoutMaterial("M_C3_BridgePlate", $"{CornerC3.TexSub}/part_bridge_plate_c3.png", 0.25f);
            var drain = PixelAssetUtil.EnsureCutoutMaterial("M_C3_BridgeDrain", $"{CornerC3.TexSub}/part_bridge_drain_c3.png", 0.25f);
            var road = M("M_C3_Road_Town"); if (road == null) road = M("M_C3_Road"); var sidewalk = M("M_C3_Sidewalk"); var curb = M("M_C3_Curb");
            float rx = (float)H.RiverX;
            var log = new List<string>();
            int bi = 0;
            float E = (float)(H.RiverHalf + H.BankW);
            foreach (var (c, d, half, width) in H.Bridges)
            {
                var bg = new SchoolC3.MB(); bi++;
                Vector2 C = new Vector2((float)c.X, (float)c.Z), D = new Vector2((float)d.X, (float)d.Z), N = new Vector2(-D.y, D.x);
                float hw = (float)width, roadHalf = hw - (TownLayoutBase.Curb + TownLayoutBase.Walk);
                float L = (float)half; int seg = Mathf.CeilToInt(2f * L / 0.25f);
                Vector3 P(float s, float off, float dy) { var q = C + D * s + N * off; return new Vector3(q.x, (float)H.Road(q.x, q.y) + dy, q.y); }
                // 横の位置 off の線が、溝（|x − 川の中心| < E）の上にある s の範囲
                (float a, float b) Span(float off)
                {
                    float sa = (rx - E - C.x - N.x * off) / D.x, sb = (rx + E - C.x - N.x * off) / D.x;
                    if (sa > sb) { var tmp = sa; sa = sb; sb = tmp; }
                    return (Mathf.Max(-L, sa - 0.4f), Mathf.Min(L, sb + 0.4f));
                }
                for (int i = 0; i < seg; i++)
                {
                    float s0 = -L + 2f * L * i / seg, s1 = -L + 2f * L * (i + 1) / seg;
                    void Q(Material mat, float o0, float o1, float dy, Vector3 nrm)
                    {
                        int s = bg.S(mat); var a0 = P(s0, o0, dy); var a1 = P(s1, o0, dy); var a2 = P(s1, o1, dy); var a3 = P(s0, o1, dy);
                        bg.b.AddQuadFacing(s, a0, a1, a2, a3, new Vector2(a0.x, a0.z), new Vector2(a1.x, a1.z), new Vector2(a2.x, a2.z), new Vector2(a3.x, a3.z), nrm);
                    }
                    // 2026-12-10 塊E：床の高さを、手前の道とそろえる（車道は街の車道 −0.0313 の 0.0023 上、歩道は街の歩道 0.002 の 0.002 上）。
                    // 前は、車道 +0.004・歩道 +0.034 で、街の道より 0.035 高く、橋の両端に段があった。縁石（上の面と、車道の側の立ち上がりの面）を足した。
                    // 前は、歩道の板が車道の端から始まり、車道との段の面がなく、すき間から下が見えた
                    Q(road, -roadHalf, roadHalf, DeckRoad, Vector3.up);
                    float cbw = roadHalf + TownLayoutBase.Curb;
                    Q(curb, roadHalf, cbw, DeckWalk, Vector3.up); Q(curb, -cbw, -roadHalf, DeckWalk, Vector3.up);
                    Q(sidewalk, cbw, hw, DeckWalk, Vector3.up); Q(sidewalk, -hw, -cbw, DeckWalk, Vector3.up);
                    foreach (float sg in new[] { -1f, 1f }) { int sc = bg.S(curb); var c0 = P(s0, sg * roadHalf, DeckWalk); var c1 = P(s1, sg * roadHalf, DeckWalk); var c2 = P(s1, sg * roadHalf, DeckRoad); var c3 = P(s0, sg * roadHalf, DeckRoad); bg.b.AddQuadFacing(sc, c0, c1, c2, c3, new Vector2(s0, DeckWalk), new Vector2(s1, DeckWalk), new Vector2(s1, DeckRoad), new Vector2(s0, DeckRoad), new Vector3(-sg * N.x, 0f, -sg * N.y)); }
                    // 床の下面
                    Q(concBridge, -hw, hw, -0.16f, Vector3.down);
                    foreach (float sg in new[] { -1f, 1f })
                    {
                        var (sa, sb) = Span(sg * hw);
                        if (s1 < sa || s0 > sb) continue;
                        // 床の側面（橋げたの面。コンクリートの絵）
                        int s = bg.S(concBridge); var a0 = P(s0, sg * hw, DeckWalk); var a1 = P(s1, sg * hw, DeckWalk); var a2 = P(s1, sg * hw, -0.16f); var a3 = P(s0, sg * hw, -0.16f);
                        bg.b.AddQuadFacing(s, a0, a1, a2, a3, new Vector2(s0, a0.y), new Vector2(s1, a1.y), new Vector2(s1, a2.y), new Vector2(s0, a3.y), new Vector3(sg * N.x, 0f, sg * N.y));
                    }
                }
                // 2026-12-09 車の窓とミラー 塊B：欄干の始まりと終わりを、左右で同じ s（道の向きに直角な線）にそろえる。
                // 前回は、左右それぞれ「その側の線が溝にかかる範囲」で決めていて、斜めに渡る橋では左右で 1マス以上ずれていた。左右の長いほうに合わせて伸ばす（溝の端から端までを覆う）
                var (rsA, rsB) = RailSpan(Span(-hw), Span(hw));
                // 欄干の板：88×36ドットの絵を、標準の密度（1マス128ドット、1枚 0.6875マス）に近い同じ長さで、左右とも同じ s に並べる（絵の柱が左右で向かい合う）。坂に沿う
                int tiles = RailTiles(rsA, rsB);
                foreach (float sg in new[] { -1f, 1f })
                    for (int i = 0; i < tiles; i++)
                    {
                        float ta = Mathf.Lerp(rsA, rsB, (float)i / tiles), tb = Mathf.Lerp(rsA, rsB, (i + 1f) / tiles);
                        var pa = P(ta, sg * (hw - 0.02f), DeckWalk); var pb = P(tb, sg * (hw - 0.02f), DeckWalk);
                        var mid = (pa + pb) * 0.5f; var right = pb - pa; var nn = new Vector3(sg * N.x, 0f, sg * N.y);
                        bg.Decal(railing, mid + Vector3.up * (18 * Dot), sg > 0 ? -right : right, Vector3.up * (36 * Dot), nn);
                        bg.Decal(railing, mid + Vector3.up * (18 * Dot) - nn * (2 * Dot), sg > 0 ? right : -right, Vector3.up * (36 * Dot), -nn);
                    }
                // 下の桁（2本。床の下、溝の上だけ）
                foreach (float og in new[] { -1f, 1f })
                {
                    float off = og * (hw - 0.35f); var (sa, sb) = Span(off);
                    int n = Mathf.CeilToInt((sb - sa) / 0.5f);
                    for (int i = 0; i < n; i++)
                    {
                        float s0 = Mathf.Lerp(sa, sb, (float)i / n), s1 = Mathf.Lerp(sa, sb, (i + 1f) / n); var pa = P(s0, off, 0); var pb = P(s1, off, 0);
                        var cm = (pa + pb) * 0.5f; float yTop = Mathf.Min(pa.y, pb.y) - 0.16f;
                        RotBox(bg, concBridge, new Vector3(cm.x, 0, cm.z), new Vector3(D.x, 0, D.y) * ((s1 - s0) * 0.5f + 0.01f), new Vector3(N.x, 0, N.y) * 0.1f, yTop - 0.12f, yTop);
                    }
                }
                // 親柱（欄干の両端、4本。道の中心線をはさんで向かい合う）と名前の板、橋脚（川の中に1本）、水抜き
                foreach (float sg in new[] { -1f, 1f })
                {
                    float sa = rsA, sb = rsB;
                    foreach (float se in new[] { sa, sb })
                    {
                        var p = P(se, sg * (hw + 0.06f), DeckWalk);
                        var ax = new Vector3(D.x, 0, D.y); var ay = new Vector3(N.x, 0, N.y);
                        RotBox(bg, stone, new Vector3(p.x, 0, p.z), ax * 0.11f, ay * 0.11f, p.y - 0.3f, p.y + 0.5f);
                        var nn = ax * Mathf.Sign(se); // 橋の外（道の向きの先）へ向く
                        bg.Decal(post, p + Vector3.up * 0.25f + nn * 0.115f, Vector3.Cross(Vector3.up, nn) * 0.22f, Vector3.up * 0.5f, nn);
                        if (sg > 0 && se == sa) bg.Decal(plate, p + Vector3.up * 0.32f - nn * 0.116f + ay * 0f, Vector3.Cross(Vector3.up, -nn) * (56 * Dot) * 0.8f, Vector3.up * (20 * Dot) * 0.8f, -nn);
                    }
                }
                {
                    var pc = P(0, 0, 0); float bed = (float)H.RiverWater(pc.z) - 0.2f;
                    RotBox(bg, concBridge, new Vector3(pc.x, 0, pc.z), new Vector3(N.x, 0, N.y) * (hw - 0.1f), new Vector3(D.x, 0, D.y) * 0.15f, bed, pc.y - 0.16f - 0.12f);
                    var dpos = P(0, hw + Dot, -0.08f); bg.Decal(drain, dpos, new Vector3(D.x, 0, D.y) * (24 * Dot), Vector3.up * (24 * Dot), new Vector3(N.x, 0, N.y));
                }
                var (bm, bmats) = bg.Save($"{Folder}/Bridge{bi}_Mesh.asset");
                var bt = root.Find($"橋{bi}（道）"); GameObject bgo;
                if (bt != null) bgo = bt.gameObject; else { bgo = new GameObject($"橋{bi}（道）"); bgo.transform.SetParent(root, false); }
                var bmf = bgo.GetComponent<MeshFilter>(); if (bmf == null) bmf = bgo.AddComponent<MeshFilter>();
                var bmr = bgo.GetComponent<MeshRenderer>(); if (bmr == null) bmr = bgo.AddComponent<MeshRenderer>();
                bmf.sharedMesh = bm; bmr.sharedMaterials = bmats;
                var (rR, rL) = (Span(-hw), Span(hw));
                log.Add($"橋{bi}：欄干 s {rsA:F2}〜{rsB:F2}（前回の作り：右 {rR.a:F2}〜{rR.b:F2}、左 {rL.a:F2}〜{rL.b:F2}）、絵 {tiles}枚×2（1枚 {(rsB - rsA) / tiles:F3}マス）");
            }
            return string.Join("、", log);
        }

        /// <summary>欄干の始まりと終わり：右と左の範囲（その側の線が溝にかかる s の範囲）の和。道の向きに直角な線で、左右がそろう。</summary>
        public static (float a, float b) RailSpan((float a, float b) right, (float a, float b) left) => (Mathf.Min(right.a, left.a), Mathf.Max(right.b, left.b));
        /// <summary>欄干の絵 1枚の長さ（88ドット、1マス128ドット）。</summary>
        public const float RailTileLen = 88f / 128f;
        public static int RailTiles(float a, float b) => Mathf.Max(1, Mathf.RoundToInt((b - a) / RailTileLen));

        /// <summary>2026-12-09 車の窓とミラー 塊B：道の橋だけを作り直す（静止の街と街の暮らしの、高低差の候補。ほかは変えない）。</summary>
        [MenuItem("PixelCity/高低差の候補（塊G）/道の橋だけを作り直す（2026-12-09 欄干と親柱を左右でそろえる）")]
        public static void MenuRebuildRoadBridges() => Debug.Log("[PixelCity] " + RebuildRoadBridges());

        public static string RebuildRoadBridges()
        {
            var H = Heights(); var log = new List<string>();
            foreach (var path in new[] { ScenePath, LifeScenePath })
            {
                var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                var top = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "学校・川・丘・海・山");
                var root = top == null ? null : top.transform.Find("川（高低差の候補）");
                if (root == null) { log.Add(path + "：川が見つからない"); continue; }
                log.Add(path + "：" + RoadBridges(root, H));
                EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            }
            AssetDatabase.SaveAssets();
            return string.Join("\n", log);
        }

        /// <summary>街の暮らし：高低差の候補の静止の街から作る（定義は T2c と同じ中身の TownSpec_G.txt）。バス停を置き直したら、道の高さへ。</summary>
        public static string BuildLife()
        {
            var r = PixelCity.BehaviorEditor.TownLifeNewTownBuilder.Rebuild(ScenePath, LifeScenePath, SpecPath);
            var scene = EditorSceneManager.OpenScene(LifeScenePath, OpenSceneMode.Single);
            var H = Heights(); int n = 0;
            var props = scene.GetRootGameObjects().First(g => g.name == "設備");
            foreach (Transform t in props.transform) if (t.name.StartsWith("バス停") && Mathf.Abs(t.position.y) < 1e-4f) { var p = t.position; t.position = new Vector3(p.x, (float)H.Road(p.x, p.z), p.z); n++; }
            PropGlowsC3.Build(scene, true);
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            return r + $"\nバス停を道の高さへ：{n}";
        }
    }
}
