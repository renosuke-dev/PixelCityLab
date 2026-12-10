using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-10 Blenderで車を作る試し：比べる画像（塊E）と、車の数字。夕方（シーンに保存した光）、ボケなし。
    /// 試験用のシーン（BlenderCar_Town）を、パスを決めて開いてから撮る。止めてある車（根「車」）と人物（根「人物」）と、試しの車の根は隠す。
    /// 画像は ラベルなしで書き出す（ラベルは、あとで PowerShell で入れる）。
    /// </summary>
    public static class BlenderCarShots
    {
        static string Root => Path.GetDirectoryName(Application.dataPath).Replace('\\', '/');

        public static void Open()
        {
            var a = EditorSceneManager.GetActiveScene();
            if (a.isDirty) EditorSceneManager.SaveScene(a);
            if (a.path != BlenderCarScene.ScenePath) EditorSceneManager.OpenScene(BlenderCarScene.ScenePath, OpenSceneMode.Single);
            AssetDatabase.Refresh();
        }

        static IDisposable NoDof() => SceneShot.OverrideProfile(p => { if (p.TryGet<DepthOfField>(out var d)) d.active = false; });

        static List<GameObject> HideTown()
        {
            var hidden = new List<GameObject>();
            foreach (var g in EditorSceneManager.GetActiveScene().GetRootGameObjects())
                if ((g.name == "車" || g.name.StartsWith("人物") || g.name == BlenderCarScene.RootName) && g.activeSelf) { g.SetActive(false); hidden.Add(g); }
            return hidden;
        }

        static void Show(List<GameObject> h) { foreach (var g in h) if (g != null) g.SetActive(true); }

        /// <summary>撮影の場所：L2 の並びの 2台目（Blender の乗用車）の位置と向き。</summary>
        public static (Vector3 pos, Quaternion rot) Spot(string name = "L2：Sport01_B_Blue")  // 2026-12-10 スポーツ寄りの描き込み：並びを組み直したので、2台目（今回の青）の場所
        {
            var root = EditorSceneManager.GetActiveScene().GetRootGameObjects().First(g => g.name == BlenderCarScene.RootName);
            var t = root.transform.Find(name);
            return (t.position, t.rotation);
        }

        static GameObject Place(string prefab, Vector3 pos, Quaternion rot)
        {
            var pf = AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/{prefab}.prefab");
            var g = (GameObject)PrefabUtility.InstantiatePrefab(pf);
            g.hideFlags = HideFlags.DontSave;
            g.transform.SetPositionAndRotation(pos, rot);
            return g;
        }

        public static readonly (string name, float az, float pitch, float dist)[] Six =
        {
            ("斜め前", 140f, 18f, 2.9f), ("真横", 90f, 4f, 3.0f), ("正面", 180f, 6f, 2.6f),
            ("斜め後ろ", 40f, 18f, 2.9f), ("斜め上", 150f, 50f, 3.0f), ("真上", 0f, 89.5f, 3.4f),
        };

        /// <summary>車の向き h から、方位 az（カメラの位置。0＝車のうしろ、90＝車の右、180＝車の前）の、ShotView の yaw（カメラは車を向く）。</summary>
        static float Yaw(Quaternion rot, float az) => rot.eulerAngles.y - az;

        static Color32[] Render(Vector3 focus, float yaw, float pitch, float dist, float fov, int w, int h)
        {
            using (NoDof()) return SceneShot.ShotView(null, focus, yaw, pitch, dist, fov, w, h);
        }

        /// <summary>2台（a＝左の列、b＝右の列）を、同じ場所に1台ずつ置いて、6方向から撮り、3列×2段（各方向に a と b を並べる）にまとめる。</summary>
        public static string SixViews(string a, string b, string outPath, int w = 400, int h = 300)
        {
            Open();
            var hidden = HideTown();
            var (pos, rot) = Spot();
            var tiles = new List<Color32[]>();
            try
            {
                foreach (var v in Six)
                    foreach (var pf in new[] { a, b })
                    {
                        var g = Place(pf, pos, rot);
                        try { tiles.Add(Render(pos + Vector3.up * 0.17f, Yaw(rot, v.az), v.pitch, v.dist, 25f, w, h)); }
                        finally { UnityEngine.Object.DestroyImmediate(g); }
                    }
            }
            finally { Show(hidden); }
            // 3列 × 2段（1つの方向＝a と b の2枚）
            int cols = 6, rows = 2;
            var can = Grid(tiles, w, h, cols, rows);
            SceneShot.SavePng(can, w * cols, h * rows, outPath);
            return $"{outPath}（{w * cols}×{h * rows}）";
        }

        /// <summary>タイルを cols × rows に並べる（tiles は 左上から右へ。画素は左下から）。</summary>
        public static Color32[] Grid(List<Color32[]> tiles, int w, int h, int cols, int rows)
        {
            int W = w * cols, H = h * rows; var can = new Color32[W * H];
            for (int i = 0; i < tiles.Count; i++)
            {
                int cx = i % cols, cy = rows - 1 - i / cols;
                for (int y = 0; y < h; y++) Array.Copy(tiles[i], y * w, can, (cy * h + y) * W + cx * w, w);
            }
            return can;
        }

        /// <summary>車の数字（壁と同じ測り方。車の画素だけ）：90%を覆う色（5ビット）・明暗の段（明るさ8ずつ、2%以上）・平ら（となりとの差が2未満）。</summary>
        public static string Metrics(string[] prefabs, string[] dirs)
        {
            Open();
            var hidden = HideTown();
            var (pos, rot) = Spot();
            var lines = new List<string>();
            try
            {
                foreach (var pf in prefabs)
                    foreach (var dn in dirs)
                    {
                        var v = Six.Concat(SixD).First(s => s.name == dn);
                        var g = Place(pf, pos, rot);
                        var bl = HideBlockers(CamPos(pos + Vector3.up * 0.17f, Yaw(rot, v.az), v.pitch, v.dist), pos + Vector3.up * 0.17f);   // 2026-12-10：カメラと車の間の物を隠す
                        var cam = SceneShot.MainCamera(); var go = UnityEngine.Object.Instantiate(cam.gameObject); go.hideFlags = HideFlags.HideAndDontSave;
                        foreach (var l in go.GetComponents<AudioListener>()) UnityEngine.Object.DestroyImmediate(l);
                        try
                        {
                            var c = go.GetComponent<Camera>(); var r = Quaternion.Euler(v.pitch, Yaw(rot, v.az), 0f);
                            var focus = pos + Vector3.up * 0.17f;
                            go.transform.SetPositionAndRotation(focus - r * Vector3.forward * v.dist, r); c.fieldOfView = 25f;
                            Color32[] px; bool[] mask;
                            using (NoDof())
                            {
                                px = SceneShot.Render(c);
                                var rs = g.GetComponentsInChildren<MeshRenderer>(); var orig = rs.Select(x => x.sharedMaterials).ToArray();
                                mask = SceneShot.Mask(c, m => { for (int i = 0; i < rs.Length; i++) rs[i].sharedMaterials = m == null ? orig[i] : Enumerable.Repeat(m, orig[i].Length).ToArray(); });
                            }
                            lines.Add($"{pf}・{dn}：{Count(px, mask)}");
                        }
                        finally { UnityEngine.Object.DestroyImmediate(go); UnityEngine.Object.DestroyImmediate(g); Show(bl); }
                    }
            }
            finally { Show(hidden); }
            return string.Join("\n", lines);
        }

        static string Count(Color32[] px, bool[] mask)
        {
            int W = SceneShot.Width, H = SceneShot.Height;
            var cnt = new Dictionary<int, int>(); var lum = new int[33]; int n = 0, flat = 0, pairs = 0;
            for (int y = 0; y < H; y++) for (int x = 0; x < W; x++)
            {
                int i = y * W + x; if (!mask[i]) continue; n++;
                var c = px[i]; int k = (c.r >> 3) << 10 | (c.g >> 3) << 5 | (c.b >> 3);
                cnt[k] = cnt.TryGetValue(k, out var q) ? q + 1 : 1;
                float L = SceneShot.Luma(c); lum[Mathf.Clamp((int)(L / 8f), 0, 32)]++;
                if (x + 1 < W && mask[i + 1]) { pairs++; if (Mathf.Abs(L - SceneShot.Luma(px[i + 1])) < 2f) flat++; }
                if (y + 1 < H && mask[i + W]) { pairs++; if (Mathf.Abs(L - SceneShot.Luma(px[i + W])) < 2f) flat++; }
            }
            if (n == 0) return "車の画素 0";
            int acc = 0, cover = 0; foreach (var v in cnt.Values.OrderByDescending(v => v)) { acc += v; cover++; if (acc >= n * 0.9f) break; }
            int steps = lum.Count(v => v >= n * 0.02f);
            return $"車の画素 {n}、90%を覆う色 {cover}、明暗の段 {steps}、平ら {100f * flat / Mathf.Max(1, pairs):F0}%";
        }

        /// <summary>L2（街角）と K5（近景）を、ボケなしで撮る（試しの車の根は表示したまま。止めてある車と人物も、そのまま）。</summary>
        public static string Street(string outL2, string outK5)
        {
            Open();
            var rig = UnityEngine.Object.FindFirstObjectByType<CameraRig>(); var views = UnityEngine.Object.FindFirstObjectByType<PixelCity.LookTest.NewTownViews>();
            var k5 = views.views[4];
            using (NoDof())
            {
                SceneShot.ShotView(outL2, rig.homeFocus, rig.homeYaw, rig.street.pitch, rig.street.distance, rig.street.fieldOfView);
                SceneShot.ShotView(outK5, k5.focus, k5.yaw, k5.pitch, k5.distance, k5.fov);
            }
            return outL2 + "\n" + outK5;
        }

        /// <summary>走る車の、0.1 秒おきの n コマ（近景。カメラは車について行く）。t0：走り始めからの時刻。</summary>
        public static string WheelFrames(string outPath, float t0, int n = 6, float dt = 0.1f, int w = 360, int h = 270)
        {
            Open();
            var root = EditorSceneManager.GetActiveScene().GetRootGameObjects().First(g => g.name == BlenderCarScene.RootName);
            var car = root.transform.Find(BlenderCarScene.DriveName).gameObject;
            var drv = car.GetComponent<VehicleTestDrive>(); var wh = car.GetComponent<VehicleWheels>();
            var savedPos = car.transform.position; var savedRot = car.transform.rotation;
            var tiles = new List<Color32[]>(); var info = new List<string>();
            try
            {
                wh.Set(0f, 0f);
                // 前の 1 秒をなぞって、前輪の向きを今の曲がり方に合わせる
                drv.Pose(t0 - 1f, out var pp, out var pr);
                for (float t = t0 - 1f + dt; t <= t0 + 1e-4f; t += dt)
                {
                    drv.Pose(t, out var p, out var r);
                    wh.Advance(Vector3.Dot(p - pp, r * Vector3.forward), Mathf.DeltaAngle(pr.eulerAngles.y, r.eulerAngles.y), dt);
                    pp = p; pr = r;
                }
                for (int i = 0; i < n; i++)
                {
                    float t = t0 + i * dt;
                    drv.Pose(t, out var p, out var r);
                    if (i > 0) wh.Advance(Vector3.Dot(p - pp, r * Vector3.forward), Mathf.DeltaAngle(pr.eulerAngles.y, r.eulerAngles.y), dt);
                    pp = p; pr = r;
                    car.transform.SetPositionAndRotation(p, r);
                    var focus = p + r * new Vector3(0f, 0.075f, 0.2f); // 前輪の近く（前の車軸は前へ 0.33）
                    tiles.Add(Render(focus, Yaw(r, 100f), 8f, 1.15f, 30f, w, h));
                    info.Add($"{t:F2}秒：進んだ距離 {drv.Distance(t, out _) * 4f:F2}m、回転 {wh.SpinAngle:F0}°、前輪 {wh.SteerAngle:F1}°");
                }
            }
            finally { car.transform.SetPositionAndRotation(savedPos, savedRot); wh.Set(0f, 0f); }
            var can = Grid(tiles, w, h, n, 1);
            SceneShot.SavePng(can, w * n, h, outPath);
            return outPath + "\n" + string.Join("\n", info);
        }

        // ======================================================== 2026-12-10 スポーツ寄りの描き込み 塊D
        /// <summary>6方向（★今回は真上の代わりに真後ろ）。</summary>
        public static readonly (string name, float az, float pitch, float dist)[] SixD =
        {
            ("斜め前", 140f, 18f, 2.9f), ("真横", 90f, 4f, 3.0f), ("正面", 180f, 6f, 2.6f),
            ("真後ろ", 0f, 6f, 2.6f), ("斜め上", 150f, 50f, 3.0f), ("斜め後ろ", 40f, 18f, 2.9f),
        };

        static readonly string[] BlockerRoots = { "設備", "自然物", "街灯の光", "設備の光", "T2cDecor" };

        /// <summary>カメラと車の間にある物（街灯・光の輪・木など）を隠す（★塊A の指示：街灯などが車をふさがない位置で撮る）。返り値：隠した物。</summary>
        public static List<GameObject> HideBlockers(Vector3 cam, Vector3 target, float radius = 0.35f)
        {
            var hidden = new List<GameObject>();
            var seg = target - cam; float len = seg.magnitude; var dir = seg / Mathf.Max(1e-4f, len);
            foreach (var root in EditorSceneManager.GetActiveScene().GetRootGameObjects())
            {
                if (!BlockerRoots.Contains(root.name) || !root.activeInHierarchy) continue;
                foreach (Transform ch in root.transform)
                {
                    if (!ch.gameObject.activeSelf) continue;
                    var rs = ch.GetComponentsInChildren<Renderer>(); if (rs.Length == 0) continue;
                    var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
                    if (b.size.magnitude > 8f) continue;   // 広い物（地面の飾りの塊など）は除く
                    b.Expand(radius * 2f);
                    bool hit = false;
                    for (float s = 0f; s <= len * 0.85f; s += 0.05f) if (b.Contains(cam + dir * s)) { hit = true; break; }
                    if (hit) { ch.gameObject.SetActive(false); hidden.Add(ch.gameObject); }
                }
            }
            return hidden;
        }

        static Vector3 CamPos(Vector3 focus, float yaw, float pitch, float dist) => focus - Quaternion.Euler(pitch, yaw, 0f) * Vector3.forward * dist;

        /// <summary>画像 1：2台（a＝左、b＝右）を同じ場所に1台ずつ置き、6方向（SixD）から撮る。カメラと車の間の街灯などは隠す。返り値に隠した物の数。</summary>
        public static string SixViewsD(string a, string b, string outPath, int w = 400, int h = 300)
        {
            Open();
            var hidden = HideTown();
            var (pos, rot) = Spot();
            var tiles = new List<Color32[]>(); var info = new List<string>();
            try
            {
                foreach (var v in SixD)
                {
                    var focus = pos + Vector3.up * 0.17f; float yaw = Yaw(rot, v.az);
                    var bl = HideBlockers(CamPos(focus, yaw, v.pitch, v.dist), focus);
                    info.Add($"{v.name}：隠した物 {bl.Count}（{string.Join("・", bl.Select(g => g.name).Take(4))}）");
                    try
                    {
                        foreach (var pf in new[] { a, b })
                        {
                            var g = Place(pf, pos, rot);
                            try { tiles.Add(Render(focus, yaw, v.pitch, v.dist, 25f, w, h)); }
                            finally { UnityEngine.Object.DestroyImmediate(g); }
                        }
                    }
                    finally { Show(bl); }
                }
            }
            finally { Show(hidden); }
            var can = Grid(tiles, w, h, 6, 2);
            SceneShot.SavePng(can, w * 6, h * 2, outPath);
            return $"{outPath}（{w * 6}×{h * 2}）\n" + string.Join("\n", info);
        }

        /// <summary>
        /// 画像 2：K5（近景）に、今回の青と白を並べて撮り、前まわり（青）・車輪（青）・後ろまわり（白）を 4倍に切り抜く。
        /// ★K5 の向きでは、並びの車は正面をカメラへ向けているので、青は右斜め前（前と横と車輪）、白は右斜め後ろ（後ろと横）が見えるように、
        /// 置き場の中で向きだけ回す（撮る間だけ。シーンは変えない）。止めてある街の車（根「車」）と、ほかの試しの車は隠す。
        /// </summary>
        public static string K5Pair(string outMain, string outCrops, int cw = 106, int ch = 60, int scale = 4, float turn = 35f, float shift = 0.12f)
        {
            Open();
            var views = UnityEngine.Object.FindFirstObjectByType<PixelCity.LookTest.NewTownViews>();
            var k5 = views.views[4];
            var root = EditorSceneManager.GetActiveScene().GetRootGameObjects().First(g => g.name == BlenderCarScene.RootName);
            var blue = root.transform.Find("K5：Sport01_B_Blue"); var white = root.transform.Find("K5：Sport01_B_White");
            var saved = new[] { (blue, blue.position, blue.rotation), (white, white.position, white.rotation) };
            var hidden = new List<GameObject>();
            foreach (var g in EditorSceneManager.GetActiveScene().GetRootGameObjects()) if ((g.name == "車" || g.name.StartsWith("人物")) && g.activeSelf) { g.SetActive(false); hidden.Add(g); }
            foreach (Transform t in root.transform) if (t != blue && t != white && t.gameObject.activeSelf) { t.gameObject.SetActive(false); hidden.Add(t.gameObject); }
            var camPos = CamPos(k5.focus, k5.yaw, k5.pitch, k5.distance);
            var camF = Quaternion.Euler(0f, k5.yaw, 0f) * Vector3.forward;
            blue.rotation = Quaternion.LookRotation(-camF) * Quaternion.Euler(0f, turn, 0f);
            white.rotation = Quaternion.LookRotation(camF) * Quaternion.Euler(0f, -turn, 0f);
            var camR = Quaternion.Euler(0f, k5.yaw, 0f) * Vector3.right;   // 回した車が歩道の縁にかからないよう、道の中央寄り（画面の左）へずらす
            blue.position -= camR * shift; white.position -= camR * shift;
            Color32[] px; int W = SceneShot.Width, H = SceneShot.Height;
            var bl = HideBlockers(camPos, k5.focus, 0.15f);
            var go = new GameObject("tmpcam") { hideFlags = HideFlags.HideAndDontSave }; var cam = go.AddComponent<Camera>();
            var tiles = new List<Color32[]>(); var info = new List<string>();
            try
            {
                using (NoDof()) px = SceneShot.ShotView(null, k5.focus, k5.yaw, k5.pitch, k5.distance, k5.fov);
                SceneShot.SavePng(px, W, H, outMain);
                cam.fieldOfView = k5.fov; cam.aspect = (float)W / H; go.transform.SetPositionAndRotation(camPos, Quaternion.Euler(k5.pitch, k5.yaw, 0f));
                Vector3 Side(Transform t) => t.right * (Vector3.Dot(t.right, camPos - t.position) >= 0 ? 1f : -1f);
                var pts = new[]
                {
                    ("前まわり（青）", blue.position + blue.forward * 0.53f + Vector3.up * 0.10f),
                    ("車輪（青、前輪）", blue.position + blue.forward * 0.345f + Side(blue) * 0.22f + Vector3.up * 0.08f),
                    ("後ろまわり（白）", white.position - white.forward * 0.55f + Vector3.up * 0.13f),
                };
                foreach (var (pn, wp) in pts)
                {
                    var vp = cam.WorldToViewportPoint(wp);
                    int cx = Mathf.Clamp(Mathf.RoundToInt(vp.x * W) - cw / 2, 0, W - cw), cy = Mathf.Clamp(Mathf.RoundToInt(vp.y * H) - ch / 2, 0, H - ch);
                    var tile = new Color32[cw * scale * ch * scale];
                    for (int y = 0; y < ch * scale; y++) for (int x = 0; x < cw * scale; x++) tile[y * cw * scale + x] = px[(cy + y / scale) * W + cx + x / scale];
                    tiles.Add(tile);
                    info.Add($"{pn}：画面の ({cx},{H - cy - ch}) から {cw}×{ch}（左上が原点）");
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go); Show(bl); Show(hidden);
                foreach (var (t, p0, r0) in saved) t.SetPositionAndRotation(p0, r0);
            }
            var can = Grid(tiles, cw * scale, ch * scale, 3, 1);
            SceneShot.SavePng(can, cw * scale * 3, ch * scale, outCrops);
            return outMain + "\n" + outCrops + "\n" + string.Join("\n", info);
        }

        /// <summary>画像 3 のラベル用：L2（または K5）の見る向きで、試しの車の根の子の、画面の位置（左上が原点）。</summary>
        public static string LabelPositions(bool k5View)
        {
            Open();
            var rig = UnityEngine.Object.FindFirstObjectByType<CameraRig>(); var views = UnityEngine.Object.FindFirstObjectByType<PixelCity.LookTest.NewTownViews>();
            Vector3 focus; float yaw, pitch, dist, fov;
            if (k5View) { var k = views.views[4]; focus = k.focus; yaw = k.yaw; pitch = k.pitch; dist = k.distance; fov = k.fov; }
            else { focus = rig.homeFocus; yaw = rig.homeYaw; pitch = rig.street.pitch; dist = rig.street.distance; fov = rig.street.fieldOfView; }
            var go = new GameObject("tmpcam") { hideFlags = HideFlags.HideAndDontSave }; var cam = go.AddComponent<Camera>();
            cam.fieldOfView = fov; cam.aspect = (float)SceneShot.Width / SceneShot.Height; go.transform.SetPositionAndRotation(CamPos(focus, yaw, pitch, dist), Quaternion.Euler(pitch, yaw, 0f));
            var root = EditorSceneManager.GetActiveScene().GetRootGameObjects().First(g => g.name == BlenderCarScene.RootName);
            var lines = new List<string>();
            try
            {
                foreach (Transform t in root.transform)
                {
                    var vp = cam.WorldToViewportPoint(t.position + Vector3.up * 0.4f);
                    if (vp.z > 0 && vp.x > 0 && vp.x < 1 && vp.y > 0 && vp.y < 1) lines.Add($"{t.name}\t{Mathf.RoundToInt(vp.x * SceneShot.Width)}\t{Mathf.RoundToInt((1 - vp.y) * SceneShot.Height)}");
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
            return string.Join("\n", lines);
        }

        /// <summary>絵の作りの3段（Pipeline/blender/out の途中の絵）を、同じ車に貼り替えて、斜め前と真横から撮る（3列×2段）。</summary>
        public static string Stages(string prefab, string[] stagePngs, string outPath, int w = 420, int h = 300)
        {
            Open();
            var hidden = HideTown();
            var (pos, rot) = Spot();
            var tiles = new List<Color32[]>();
            var made = new List<UnityEngine.Object>();
            try
            {
                var texs = stagePngs.Select(p =>
                {
                    var t = new Texture2D(2, 2, TextureFormat.RGBA32, true, false) { hideFlags = HideFlags.DontSave };
                    t.LoadImage(File.ReadAllBytes(p)); t.filterMode = FilterMode.Point; t.wrapMode = TextureWrapMode.Clamp; t.mipMapBias = PixelTextureImporter.MipBias; t.Apply(true);
                    made.Add(t); return t;
                }).ToArray();
                foreach (var dn in new[] { "斜め前", "真横" })
                    foreach (var tex in texs)
                    {
                        var v = Six.First(s => s.name == dn);
                        var g = Place(prefab, pos, rot);
                        try
                        {
                            foreach (var r in g.GetComponentsInChildren<MeshRenderer>())
                                r.sharedMaterials = r.sharedMaterials.Select(m => { var c = new Material(m) { hideFlags = HideFlags.DontSave }; c.SetTexture("_BaseMap", tex); c.SetTexture("_MainTex", tex); made.Add(c); return c; }).ToArray();
                            tiles.Add(Render(pos + Vector3.up * 0.17f, Yaw(rot, v.az), v.pitch, v.dist * 0.62f, 25f, w, h));
                        }
                        finally { UnityEngine.Object.DestroyImmediate(g); }
                    }
            }
            finally { Show(hidden); foreach (var o in made) UnityEngine.Object.DestroyImmediate(o); }
            var can = Grid(tiles, w, h, 3, 2);
            SceneShot.SavePng(can, w * 3, h * 2, outPath);
            return outPath;
        }
    }
}
