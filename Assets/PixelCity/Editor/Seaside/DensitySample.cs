using System;
using System.Collections.Generic;
using System.Linq;
using PixelCity.Air;
using PixelCity.LookTest;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-25（指示：Phase 4 試し3 密度の見本）：デフォルメの縮尺（試し2〔ScaleSample〕の値）のまま、今ある物だけで、1画面分の小さな集落を作った、試験用のシーン。標準ではない。
    /// - 見本の数字と置き場所は、このファイルだけに書く（決まりの数字 BuildingRules・標準の建物・町のシーン・試し2 のシーンは、変えない）。
    /// - 置き場所の座標（マス）：石畳の小道は x の向き（画面の左下 → 右上）。z が大きいほうが画面の左上。乱数の種は固定。
    /// - 柱や柵の横木など、画面で 3画素より細くなる所は、今ある形の部品ごとに、太さだけを足した写しを使う（Thick。高さは変えない）。柵は、今ある柵を、短く切った写しも使う。
    /// - 光は、試し2 と同じ（再生中に Phase4Look.Apply）。
    /// メニュー「PixelCity > 海辺の町（Phase 4 試し3） > 密度の見本のシーンを作る」。
    /// </summary>
    public static class DensitySample
    {
        const float D = BuildingRules.Dot, Person = ScaleSample.Person, Eave = ScaleSample.Eave, Ridge = ScaleSample.Ridge, DoorH = ScaleSample.DoorH, WindowH = ScaleSample.WindowH, KWindow = ScaleSample.KWindow, KLamp = ScaleSample.KLamp, Part = ScaleSample.Part;
        public const string ScenePath = "Assets/PixelCity/Scenes/Candidates/DensitySample_Phase4.unity", Folder = PixelAssetUtil.ModelFolder + "/DensitySample";
        const string Town = "Assets/PixelCity/Scenes/Candidates/SeasideTown.unity", Src = PixelAssetUtil.ModelFolder + "/Detail3/House01_C3_BlueGray_Wood_Spec.asset";
        const float Foot = 8f, Rise = 25.2f;

        // ================= 家 =================
        /// <summary>家1軒：間口・奥行き（ドット）、扉の中心（表の左の端から）、表の窓の中心、小道のどちら側（+1＝奥〔画面の左上〕、−1＝手前）、小道に沿った位置、小道の端から壁まで、向きのずれ（度）。</summary>
        internal sealed class House
        {
            /* 2026-12-26 試し4（DensitySample2）：大きい建物も同じ作りで作れるように、軒・屋根の上・屋根の高さ・扉の大きさを、家ごとに変えられるようにした（書かなければ、試し3 のまま） */ public float eave = Eave, ridge = Ridge, rise = Rise, doorW = 32 * ScaleSample.KDoor, doorHigh = DoorH;
            public string name, wall, roof, door; public float W, Dep, doorAt; public float[] win, back; public bool log, chimney; public int side; public float x, set, yaw;
            public Vector3 pos; public Quaternion rot;
            /// <summary>壁に沿って s、壁から外へ off、高さ y（ドット）の点。</summary>
            public Vector3 P(WallSide w, float s, float off, float y = 0f)
            {
                Vector3 l = w == WallSide.Front ? new Vector3(s - W * 0.5f, y, -Dep * 0.5f - off) : w == WallSide.Back ? new Vector3(W * 0.5f - s, y, Dep * 0.5f + off) : w == WallSide.Left ? new Vector3(-W * 0.5f - off, y, Dep * 0.5f - s) : new Vector3(W * 0.5f + off, y, s - Dep * 0.5f);
                return pos + rot * (l * D);
            }
            public float Yaw(WallSide w) => rot.eulerAngles.y + (w == WallSide.Front ? 0f : w == WallSide.Left ? 90f : w == WallSide.Back ? 180f : 270f);
        }
        internal static readonly House[] Houses =
        {
            new House { name = "DensitySample_H1", wall = "Brick", roof = "RoofGreenGray", door = "", W = 104, Dep = 76, doorAt = 30, win = new[] { 72f }, back = new[] { 52f }, chimney = true, side = 1, x = -2.42f, set = 0.50f, yaw = 5f },
            new House { name = "DensitySample_H2", log = true, W = 96, Dep = 72, doorAt = 66, win = new[] { 28f }, back = new[] { 48f }, side = 1, x = -1.32f, set = 0.46f, yaw = -4f },
            new House { name = "DensitySample_H3", wall = "RenderWall", roof = "RoofRedBrown", door = "", W = 112, Dep = 76, doorAt = 28, win = new[] { 60f, 90f }, back = new[] { 56f }, chimney = true, side = 1, x = -0.19f, set = 0.44f, yaw = 3f },
            new House { name = "DensitySample_H4", wall = "", roof = "", door = "", W = 100, Dep = 72, doorAt = 30, win = new[] { 69f }, back = new[] { 50f }, chimney = true, side = 1, x = 0.94f, set = 0.50f, yaw = -6f },
            new House { name = "DensitySample_H5", wall = "OldBoards", roof = "RoofShingle", door = "WoodDoor", W = 100, Dep = 72, doorAt = 30, win = new[] { 69f }, back = new[] { 30f, 70f }, side = -1, x = -0.80f, set = 0.56f, yaw = 4f },
            new House { name = "DensitySample_H6", wall = "LhWall", roof = "", door = "WoodDoor", W = 92, Dep = 70, doorAt = 62, win = new[] { 28f }, back = new[] { 28f, 64f }, chimney = true, side = -1, x = 0.24f, set = 0.52f, yaw = -5f },
        };

        static void Size(HouseSpec s, House h)
        {
            float slope = h.rise / (h.Dep * 0.5f); // 屋根のいちばん上は、どの家も 1.6倍。勾配は、奥行きで決まる（0.66〜0.72）
            s.width = h.W * D; s.depth = h.Dep * D; s.floors = 1; s.foundationHeight = Foot * D; s.floorHeight = (h.eave - Foot) * D; s.roofRise = h.rise * D;
            s.roofThickness = 3 * D; s.ridgeTileLift = 1 * D; s.ridgeTileWidth = 12 * D; s.ridgeTileHeight = (h.ridge - h.eave - h.rise - 3 * Mathf.Sqrt(1f + slope * slope) - 1f) * D;
            s.wing = false; s.chimney = h.chimney; s.chimneySize = 32 * Part * D; s.chimneyAboveRidge = 32 * Part * D; s.flueSize = 20 * Part * D; s.flueDepth = 32 * Part * D; s.chimneyPosition = Chimney(h) * D;
            s.doorSize = new Vector2(h.doorW, h.doorHigh) * D; s.windowSize = new Vector2(32 * KWindow, WindowH) * D; s.windowSillHeight = (DoorH - WindowH) * D;
            s.doorStepDepth = 16 * Part * D; s.sillProjection = 3 * D; s.sillThickness = 2 * D; s.sillExtension = 2 * D;
            s.openings = new List<OpeningSpec> { new OpeningSpec(OpeningKind.Door, WallSide.Front, 0, h.doorAt * D), new OpeningSpec(OpeningKind.Window, WallSide.Left, 0, h.Dep * 0.5f * D), new OpeningSpec(OpeningKind.Window, WallSide.Right, 0, h.Dep * 0.5f * D) };
            foreach (var w in h.win) s.openings.Add(new OpeningSpec(OpeningKind.Window, WallSide.Front, 0, w * D)); foreach (var w in h.back) s.openings.Add(new OpeningSpec(OpeningKind.Window, WallSide.Back, 0, w * D));
        }
        internal static Vector2 Chimney(House h) => new Vector2(0.25f * h.W * (h.doorAt < h.W * 0.5f ? 1f : -1f), h.Dep * 0.19f);

        /// <summary>tweak：2026-12-26 試し4 から、絵・瓦の段の間隔・屋根の作り方だけを差し替えるための口（試し3 では使わない）。</summary>
        internal static string BuildHouse(House h, Action<HouseSpec, BuildingDef> tweak = null)
        {
            BuildingRules r; BuildingDef d; HouseSpec s; BuildingShell b; var c3 = CornerC3.Materials(); Material frame = WindowKit.SmallFrame;
            if (!h.log)
            {
                r = BuildingRules.WoodHouse.With(q => { q.eaveOut = 6; q.vergeOut = 8; q.fasciaH = 6; q.fasciaT = 2; q.bargeW = 6; q.bargeT = 3; q.glassRecess = 3; q.doorRecess = 5; q.chimneyCapP = 3; q.chimneyCapH = 4; q.gutterBelowFascia = 10 * Part; q.rainBelowGutter = 8 * Part; });
                d = DecidedBuildings.GableDef(h.name, "密度の見本の家", Src, r, out s); Size(s, h); b = BuildingShell.From(s, r); d.shell = b; d.roof = q => RoofKit.Gable(s, r, q);
                if (h.wall != "") d.mats[WallKit.Wall] = h.wall == "Brick" ? KitTownBuildings.S4("M_S4E1_Brick") : KitTownBuildings.Mat(h.wall); if (h.roof != "") d.mats[WallKit.Roof] = KitTownBuildings.Mat(h.roof); if (h.door != "") d.mats[WallKit.Door] = KitTownBuildings.Mat(h.door);
            }
            else
            {
                // ログハウス（決まり 2-5 の写し。KitTownHouses の森の小屋と同じ組み立て）。丸太1段 8ドットは、そのまま
                r = BuildingRules.LogHouse.With(q => { q.eaveOut = 7; q.vergeOut = 8; q.fasciaH = 5; q.fasciaT = 2; q.bargeW = 6; q.bargeT = 3; q.glassRecess = 3; q.doorRecess = 5; q.logEnd = 5; });
                var pm = new BuildingParts.PMats { c3 = c3 }; s = RoofKit.GableSpec(AssetDatabase.LoadAssetAtPath<HouseSpec>(Src), h.name, r); Size(s, h); b = BuildingShell.From(s, r); b.wallFace = LogKit.Face(r.logRelief); b.treadJoint = false; b.eaveBottom = b.wallTop - r.eaveOut * D * s.roofRise / (s.depth * 0.5f);
                d = new BuildingDef { name = h.name, label = "密度の見本のログハウス", rules = r, shell = b, service = WallSide.Left }; d.temp.Add(s); d.roof = q => { RoofKit.Gable(s, r, q); LogKit.Corners(b, q, r.logCourse * D); };
                Material LH(string k) => KitTownBuildings.S4("M_LH_" + k); var m = d.mats; m[WallKit.Wall] = LH("Logs"); m[WallKit.Corner] = LH("LogEnd"); m[WallKit.Roof] = LH("ShinglesR2"); m[WallKit.Door] = LH("Door"); m[WallKit.Trim] = pm.Flat(r.trimRgb); m[WallKit.Stone] = s.stoneMaterial;
                m[WallKit.Chimney] = s.stoneMaterial; m[WallKit.ChimneyCap] = pm.Flat(0x8C8984); m[WallKit.Flue] = s.flueMaterial; m[WallKit.FlueDeep] = s.flueDeepMaterial; m[WallKit.Window] = WindowKit.SmallGlass; d.doorFrame = pm.Flat(r.frameRgb); frame = KitTownBuildings.Mat("LogFrame");
            }
            tweak?.Invoke(s, d); d.frames.Clear(); d.places = new List<BuildingParts.Place>(); d.small = () => Small(h, b, frame); float gutter = b.gutterY, rain = b.eaveBottom; string log = BuildingKit.Build(d); Parts(h, b, gutter, rain); return log.Split('\n')[0];
        }

        /// <summary>窓の枠・雨だれ・花台（ScaleSample.Small と同じ作り）。花台は、小道の側と、手前の家の裏（画面に写る面）。</summary>
        static void Small(House h, BuildingShell b, Material frame)
        {
            string pf = BuildingKit.PrefabPath(h.name); var c3 = CornerC3.Materials(); var fb = new PixelMeshBuilder(1); var sb = new PixelMeshBuilder(3); sb.SetUvScale(1, PixelAssetUtil.UvScaleFor(c3.wood));
            foreach (var o in b.openings.Where(o => !o.IsDoor))
            {
                var w = b.Wall(o.wall); fb.SetTransform(Matrix4x4.TRS(w.P(o.s0, o.y0), Quaternion.identity, Vector3.one * KWindow)); WindowKit.AddFrame(fb, 0, WindowKit.Small, Vector3.zero, w.right, w.normal, BuildingRules.WoodHouse);
                sb.SetTransform(Matrix4x4.TRS(w.P(o.Center, o.y0), Quaternion.identity, Vector3.one * KWindow)); Vector3 P(float x, float y, float off) => (w.right * x + Vector3.up * y + w.normal * off) * D;
                if (!h.log) PropMesh.Decal(sb, 0, P(0, -4 - 11, 0.5f / KWindow), w.right * (16 * D), Vector3.up * (20 * D), w.normal);
                if (o.wall != WallSide.Front && !(h.side < 0 && o.wall == WallSide.Back)) continue; float sill = 6f;
                WallKit.Box(sb, 1, P(-15, 0, sill - 7), P(15, 8, sill - 1)); PropMesh.Decal(sb, 2, P(0, 7, sill - 0.5f), w.right * (32 * D), Vector3.up * (14 * D), w.normal);
            }
            WindowKit.SetChild(pf, WindowKit.FrameChild, PixelAssetUtil.SaveMesh(fb, BuildingKit.MeshPath(h.name, "_Frames")), new[] { frame }); var mats = sb.KeepUsed(new[] { c3.Part("streaks"), c3.wood, c3.Part("flowerbox") });
            WindowKit.SetChild(pf, "小物", PixelAssetUtil.SaveMesh(sb, BuildingKit.MeshPath(h.name, "_Small")), mats);
        }

        /// <summary>家の部品（ScaleSample.Parts と同じ比）。室外機は付けない（指示）。ログハウスは、決定版と同じく、軒どい・雨水の管・基礎の通気口なし。</summary>
        static void Parts(House h, BuildingShell s, float gutter, float rain)
        {
            var root = PrefabUtility.LoadPrefabContents(BuildingKit.PrefabPath(h.name));
            try
            {
                int n = 0; float W = h.W, Dep = h.Dep;
                void Put(string part, WallSide side, float at, float y, float off, Vector3 k)
                {
                    var w = s.Wall(side); var g = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"{BuildingParts.PrefabFolder}/Part_{part}.prefab"), root.transform);
                    g.name = $"部品_{n++:00}_{part}"; g.transform.localPosition = w.P(at * D, y * D, off * D); g.transform.localRotation = Quaternion.LookRotation(-w.normal, Vector3.up); g.transform.localScale = k;
                }
                var one = Vector3.one * Part; float gy = gutter / D, ry = rain / D, len = (W + 16f) / 192f, vent = Foot + 1 * Part, pl = 4f; bool left = h.doorAt < W * 0.5f;
                if (!h.log)
                {
                    foreach (var side in new[] { WallSide.Front, WallSide.Back }) { Put("EaveGutter_L192X55", side, W * 0.5f, gy, 6f, new Vector3(len, Part, Part)); Put("RainPipe_H75", side, W * 0.5f + 55f * len, 0f, 0f, new Vector3(Part, ry / 75f, Part)); }
                    Put("FoundationVent", WallSide.Front, h.win[0], vent, pl, one); Put("FoundationVent", WallSide.Left, Dep * 0.5f, vent, pl, one); Put("FoundationVent", WallSide.Right, Dep * 0.5f, vent, pl, one); Put("FoundationVent", WallSide.Back, h.back[0], vent, pl, one);
                }
                Put("Lamp", WallSide.Front, h.doorAt + (left ? -17.3f : 17.3f), ry - 24.5f * Part, 0f, one); Put("Vent", WallSide.Left, 14.4f, 36f, 0f, one); Put("Faucet", WallSide.Left, Dep - 14f, 0f, 0f, one);
                PrefabUtility.SaveAsPrefabAsset(root, BuildingKit.PrefabPath(h.name));
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        // ================= 太さだけを足した写し =================
        internal static readonly Dictionary<string, GameObject> Made = new Dictionary<string, GameObject>(); public static readonly List<string> ThickLog = new List<string>();

        /// <summary>
        /// 今ある Prefab の写し：大きさを k 倍にし、部品（つながった面のかたまり）ごとに、太さが min ドットより細い向きだけを、中心をそのままに min まで太らせる。長さが 8ドットより短い部品（ボルトなど）と、厚みのない板は、変えない。
        /// cut が 0 より大きいとき（柵だけ）：長さを cut ドット（もとの大きさで）に切る。横木は縮め、端の柱は端へ寄せ、はみ出す縦の板は外す。pole：立った柱だけを太らせる（街灯。笠の縁の板は、変えない）。
        /// </summary>
        internal static GameObject Thick(string src, Vector3 k, float min, float cut = 0f, bool pole = false)
        {
            string key = $"{src}_{k.x:F2}_{k.y:F2}_{k.z:F2}_T{min:F1}" + (cut > 0f ? $"_L{cut:F0}" : ""); if (Made.TryGetValue(key, out var made)) return made;
            var pf = AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/{src}.prefab"); var root = new GameObject(src); Made[key] = root; var comps = new List<(Bounds b, Vector3 e, float x0, float xs, bool drop)>(); int thick = 0; float maxE = 1f;
            foreach (var mf in pf.GetComponentsInChildren<MeshFilter>(true).OrderBy(f => f.name == "縁の線"))
            {
                var m = Object.Instantiate(mf.sharedMesh); m.name = $"{key}_{root.transform.childCount}".Replace('.', '_'); var v = m.vertices; var nr = m.normals; var of = new int[v.Length]; bool line = mf.name == "縁の線";
                if (!line)
                {
                    var ids = new Dictionary<Vector3Int, int>(); var id = new int[v.Length]; for (int i = 0; i < v.Length; i++) { var q = Vector3Int.RoundToInt(v[i] * 8192f); if (!ids.TryGetValue(q, out id[i])) { id[i] = ids.Count; ids[q] = id[i]; } }
                    var par = Enumerable.Range(0, ids.Count).ToArray(); int Find(int a) { while (par[a] != a) { par[a] = par[par[a]]; a = par[a]; } return a; } var t = m.triangles; for (int i = 0; i < t.Length; i += 3) { par[Find(id[t[i]])] = Find(id[t[i + 1]]); par[Find(id[t[i + 1]])] = Find(id[t[i + 2]]); }
                    var at = new Dictionary<int, int>(); var bs = new List<Bounds>(); int first = comps.Count; for (int i = 0; i < v.Length; i++) { int r = Find(id[i]); if (!at.TryGetValue(r, out int c)) { at[r] = c = bs.Count; bs.Add(new Bounds(v[i], Vector3.zero)); } var bb = bs[c]; bb.Encapsulate(v[i]); bs[c] = bb; of[i] = first + c; }
                    foreach (var b in bs)
                    {
                        var z = Vector3.Scale(b.size, k) / D; var e = Vector3.one; float lng = Mathf.Max(z.x, z.y, z.z); for (int a = 0; a < 3; a++) if (lng >= 8f && !(pole && (a == 1 || z.y < lng)) && z[a] > 0.05f && z[a] < min) { e[a] = min / z[a]; maxE = Mathf.Max(maxE, e[a]); }
                        if (e != Vector3.one) thick++; float cx = b.center.x / D, x0 = 0f, xs = 1f; bool drop = false;
                        if (cut > 0f) { if (b.size.x / D > 40f) xs = cut / 96f; else if (b.size.y / D > 30f && cx > 60f) x0 = (cut - 96f) * D; else if (cx > cut - 6f) drop = true; }
                        comps.Add((b, e, x0, xs, drop));
                    }
                }
                else for (int i = 0; i < v.Length; i++) { float best = 1e9f; for (int c = 0; c < comps.Count; c++) { float d = comps[c].b.SqrDistance(v[i]) * 1e4f + comps[c].b.size.sqrMagnitude * 1e-3f; if (d < best) { best = d; of[i] = c; } } }
                for (int i = 0; i < v.Length; i++) { var (b, e, x0, xs, _) = comps[of[i]]; Vector3 Pre(Vector3 p) { p.x = p.x * xs + x0; return Vector3.Scale(p, k); } var c = Pre(b.center); v[i] = c + Vector3.Scale(Pre(v[i]) - c, e); if (nr.Length > 0) { var s = Vector3.Scale(k, e); nr[i] = new Vector3(nr[i].x / s.x, nr[i].y / s.y, nr[i].z / s.z).normalized; } }
                m.vertices = v; if (nr.Length > 0) m.normals = nr; for (int s = 0; s < m.subMeshCount; s++) { var t = m.GetTriangles(s); var keep = new List<int>(); for (int i = 0; i < t.Length; i += 3) if (!comps[of[t[i]]].drop) { keep.Add(t[i]); keep.Add(t[i + 1]); keep.Add(t[i + 2]); } m.SetTriangles(keep, s); }
                m.RecalculateBounds(); string path = $"{Folder}/{m.name}_Mesh.asset"; if (AssetDatabase.LoadAssetAtPath<Mesh>(path) != null) AssetDatabase.DeleteAsset(path); AssetDatabase.CreateAsset(m, path);
                var g = new GameObject(mf.name); g.transform.SetParent(root.transform, false); g.AddComponent<MeshFilter>().sharedMesh = m; var mr = g.AddComponent<MeshRenderer>(); var o = mf.GetComponent<MeshRenderer>(); mr.sharedMaterials = o.sharedMaterials; mr.shadowCastingMode = o.shadowCastingMode; mr.receiveShadows = o.receiveShadows;
            }
            ThickLog.Add($"{key}：太らせた部品 {thick}、いちばん大きい倍率 {maxE:F2}（{min}ドットまで）"); return root;
        }

        // ================= シーン =================
        public const float Yaw = ScaleSample.Yaw, Pitch = ScaleSample.Pitch, Fov = ScaleSample.Fov;
        /// <summary>見る点（1つだけ）と、人の大きさを合わせる人の位置。</summary>
        static readonly Vector3 Focus = new Vector3(0.05f, 0.3f, 0.10f);
        const float PersonX = 0.12f, Half = 0.29f; // 小道の幅 0.58マス＝74ドット＝人の背丈の 1.37倍
        /// <summary>小道の真ん中の線（ゆるい曲がり）。</summary>
        static float Path(float x) => 0.38f * Mathf.Sin(0.55f * x + 0.35f);
        static float Tilt(float x) => Mathf.Atan(0.38f * 0.55f * Mathf.Cos(0.55f * x + 0.35f)); // 小道の向き（ラジアン。x の向きから z の向きへ）
        /// <summary>小道の線から side の側へ off だけ離れた点。</summary>
        static Vector3 Side(float x, float off) { float a = Tilt(x); return new Vector3(x - Mathf.Sin(a) * off, 0f, Path(x) + Mathf.Cos(a) * off); }
        static float PathDist(Vector3 p) => Mathf.Abs(p.z - Path(p.x)) * Mathf.Cos(Tilt(p.x));

        static Quaternion Rot => Quaternion.Euler(Pitch, Yaw, 0); static float dist;
        /// <summary>画面の位置（1280×720 の中心から、画素）と、カメラからの奥行き。</summary>
        static Vector3 Screen(Vector3 p) { var q = Quaternion.Inverse(Rot) * (p - (Focus - Rot * Vector3.forward * dist)); float f = 360f / Mathf.Tan(Fov * 0.5f * Mathf.Deg2Rad); return new Vector3(q.x / q.z * f, q.y / q.z * f, q.z); }
        static bool Seen(Vector3 p, float mx, float below) { var s = Screen(p); return s.z > 1f && Mathf.Abs(s.x) < 640f + mx && s.y > -360f - below && s.y < 372f; }

        internal enum K { Tuft, Tall, White, Flower, Fern, Flower2 }
        static readonly string[] CardMat = { "M_GrassTuft", "M_GrassTall", "M_Seaside1b_GrassTallWhite", "M_FlowerBed", "M_Seaside1b_Fern", "M_FlowerBed02" };
        static readonly float[] CardSize = { 56f, 64f, 64f, 24f, 64f, 28f };

        [MenuItem("PixelCity/海辺の町（Phase 4 試し3）/密度の見本のシーンを作る")] static void M() => Debug.Log("[PixelCity] " + Build());

        public static string Build()
        {
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder(PixelAssetUtil.ModelFolder, "DensitySample"); Made.Clear(); ThickLog.Clear();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); var log = Houses.Select(h => BuildHouse(h)).ToList(); AssetDatabase.SaveAssets();
            TownLabBuilder.CopySceneKeepGuid(Town, ScenePath); var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            Transform Root(string n) => scene.GetRootGameObjects().First(g => g.name.StartsWith(n)).transform; void Clear(Transform t) { foreach (Transform c in t.Cast<Transform>().ToList()) Object.DestroyImmediate(c.gameObject); }
            var keep = new[] { "Directional Light", "CameraRig", "Volume", "PixelWind", "街灯の光", "新しい街の候補の位置", "人物の光の受け方", "空気感", "設備の光", "板の計算", "画面の陰影の効果" };
            foreach (var g in scene.GetRootGameObjects()) if (!keep.Any(k => g.name.StartsWith(k))) Object.DestroyImmediate(g);
            foreach (Transform c in Root("空気感").Cast<Transform>().ToList()) if (c.name.StartsWith("足元の小物")) Object.DestroyImmediate(c.gameObject);
            var lights = Root("街灯の光").GetComponent<LampLights>(); Clear(lights.transform); var glows = Root("設備の光").GetComponent<PropGlows>(); Clear(glows.transform); glows.items.Clear(); glows.lights = new Light[0]; glows.lightIntensity = new float[0]; glows.fixtures = new Renderer[0]; glows.nightOnly = new Renderer[0];
            { float lo = 3f, hi = 60f; for (int i = 0; i < 40; i++) { dist = (lo + hi) * 0.5f; var a = new Vector3(PersonX, 0f, Path(PersonX)); if (Screen(a + Vector3.up * (Person * D)).y - Screen(a).y > ScaleSample.PersonPx) lo = dist; else hi = dist; } }

            var count = new SortedDictionary<string, int>(); var rng = new System.Random(20261225); float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            var top = new Dictionary<string, Transform>(); Transform Top(string n) { if (!top.TryGetValue(n, out var t)) top[n] = t = new GameObject(n).transform; return t; }
            // 置いた物の場所（中心と半径）。あとから置く物が、重なりすぎないように使う
            var used = new List<(Vector3 p, float r)>(); bool Free(Vector3 p, float r) => used.All(u => (new Vector2(u.p.x - p.x, u.p.z - p.z)).magnitude > u.r + r);
            GameObject Pf(string n, string group, string kind, Vector3 at, float yaw, float k, float r = 0f, GameObject made = null)
            {
                var g = made != null ? Object.Instantiate(made) : (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/{n}.prefab"));
                g.name = kind + " " + n; g.transform.SetParent(Top(group), false); g.transform.SetPositionAndRotation(at, Quaternion.Euler(0, yaw, 0)); g.transform.localScale = Vector3.one * k; if (r > 0f) used.Add((at, r)); if (kind != "") count[kind] = (count.TryGetValue(kind, out int c) ? c : 0) + 1; return g;
            }
            var cards = new List<(Vector3 p, K k, int v, float s, bool m)>(); void Card(Vector3 p, K k, float s) => cards.Add((p, k, rng.Next(4), s, rng.Next(2) == 0));

            // ---- 地面と小道 ----
            Material Mat(string n) => AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/{n}.mat"); void Ground(string n, PixelMeshBuilder b, Material m) { var g = new GameObject(n); g.transform.SetParent(Top("地面"), false); g.AddComponent<MeshFilter>().sharedMesh = PixelAssetUtil.SaveMesh(b, $"{Folder}/{(m.name)}_Ground_Mesh.asset"); g.AddComponent<MeshRenderer>().sharedMaterial = m; }
            var grass = Mat("M_Grass"); var gb = new PixelMeshBuilder(1); gb.SetUvScale(0, PixelAssetUtil.UvScaleFor(grass)); const float E = 160f; gb.AddRect(0, new Vector3(-E, 0, -E), Vector3.right * (2 * E), Vector3.forward * (2 * E), new Vector2(-E, -E), Vector3.up); Ground("平らな芝", gb, grass);
            var pave = Mat("M_Paving"); var pb = new PixelMeshBuilder(1); pb.SetUvScale(0, PixelAssetUtil.UvScaleFor(pave)); const float St = 0.125f; // 石の絵の1段（16ドット）ごとに、道の端を少しずつ出し入れする（列の向きは、道を横切る向き）
            for (int i = -72; i < 176; i++) { float x0 = i * St, x1 = x0 + St; Vector3 Q(float x, float o) { var p = Side(x, o); p.y = 1.5f * D; return p; } float l = Half + Mathf.Round(R(-3f, 4f)) * D, r = Half + Mathf.Round(R(-3f, 4f)) * D; pb.AddQuad(0, Q(x0, -r), Q(x0, l), Q(x1, l), Q(x1, -r), new Vector2(-r, x0), new Vector2(l, x0), new Vector2(l, x1), new Vector2(-r, x1), Vector3.up); }
            Ground("石畳の小道", pb, pave);

            // ---- 家と、扉の前の道 ----
            var doors = new List<(Vector3 a, Vector3 b)>(); var glowBy = new List<Transform>();
            foreach (var h in Houses)
            {
                h.pos = Side(h.x, h.side * (Half + h.set + h.Dep * 0.5f * D)); h.rot = Quaternion.Euler(0, -Tilt(h.x) * Mathf.Rad2Deg + (h.side < 0 ? 180f : 0f) + h.yaw, 0);
                var g = Pf(h.name, "家", "家", h.pos, h.rot.eulerAngles.y, 1f); glowBy.Add(g.transform); doors.Add((h.P(WallSide.Front, h.doorAt, 2), h.P(WallSide.Front, h.doorAt, (h.set + 0.1f) / D)));
                if (h.chimney && h.side > 0) { var c = Chimney(h); var o = new GameObject("煙突の煙"); o.transform.SetParent(Top("煙"), false); o.transform.position = h.pos + h.rot * (new Vector3(c.x, Ridge + 32 * Part + 2f, c.y) * D); o.transform.localScale = Vector3.one * 0.30f; TownEffectsBuilder.Setup(o.AddComponent<ParticleSystem>(), Mat("M_SmokePuff"), new Vector3(0.25f, 0f, 0.10f), 7 + glowBy.Count); count["煙突の煙"] = (count.TryGetValue("煙突の煙", out int n) ? n : 0) + 1; }
            }
            bool InHouse(Vector3 p, float m) { foreach (var h in Houses) { var q = Quaternion.Inverse(h.rot) * (p - h.pos); if (Mathf.Abs(q.x) < h.W * 0.5f * D + m && Mathf.Abs(q.z) < h.Dep * 0.5f * D + m) return true; } return false; }
            float DoorDist(Vector3 p) { float best = 9f; foreach (var (a, b) in doors) { var ab = b - a; float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude); best = Mathf.Min(best, (p - a - ab * t).magnitude); } return best; }
            // 庭（家の前・手前の家の裏・畑・花畑・小道のわき・ベンチの前）：背の高い草と低木を、ばらまかない。低い花だけを、少し置く
            bool Yard(Vector3 p)
            {
                if (PathDist(p) < Half + 0.34f || new Rect(1.70f, -2.32f, 2.12f, 1.75f).Contains(new Vector2(p.x, p.z)) || new Rect(-3.45f, -2.48f, 1.40f, 2.0f).Contains(new Vector2(p.x, p.z)) || new Rect(1.10f, -2.05f, 0.9f, 1.6f).Contains(new Vector2(p.x, p.z)) || new Rect(2.2f, 0.2f, 0.85f, 0.75f).Contains(new Vector2(p.x, p.z))) return true;
                foreach (var h in Houses) { var q = Quaternion.Inverse(h.rot) * (p - h.pos); float z = q.z / D; if (Mathf.Abs(q.x) < h.W * 0.5f * D + 0.12f && z > -h.Dep * 0.5f - (h.set + 0.1f) / D && z < h.Dep * 0.5f + (h.side < 0 ? 92f : 10f)) return true; }
                return false;
            }
            bool Open(Vector3 p, float r) => PathDist(p) > Half + r && DoorDist(p) > 0.13f + r && !InHouse(p, r);

            // ---- 小物（鉢には、花の板を立てる） ----
            void Pot(Vector3 p, float k = 1.2f) { Pf("Pot01_C3", "小物", "鉢植え", p, R(0, 90), k, 9 * k * D); Card(p + Vector3.up * (13f * k * D), rng.Next(3) == 0 ? K.Flower : K.Flower2, k); }
            void Prop(string n, string kind, Vector3 p, float yaw, float k, float r) => Pf(n, "小物", kind, p, yaw, k, r);
            void Fat(string n, string kind, Vector3 p, float yaw, float k, float r) => Pf(n, "小物", kind, p, yaw, 1f, r, Thick(n, Vector3.one * k, 3.8f));
            void Bed(Vector3 p, float yaw) { Prop("FlowerBed01_C3", "花壇", p, yaw, 1f, 0.2f); var q = Quaternion.Euler(0, yaw, 0); used.Add((p + q * Vector3.right * 0.28f, 0.16f)); used.Add((p + q * Vector3.left * 0.28f, 0.16f)); for (int i = 0; i < 7; i++) for (int j = 0; j < 2; j++) Card(p + q * (new Vector3(-45 + i * 15 + R(-2, 2), 10, -5 + j * 9 + R(-1, 1)) * D), i % 3 == 0 ? K.Flower : K.Flower2, R(1.0f, 1.3f)); }
            var H = Houses; const WallSide F = WallSide.Front, L = WallSide.Left, B = WallSide.Back, Rt = WallSide.Right;
            // 家の前（扉の両わき・窓の下）。手前の家は、裏（画面に写る面）も
            foreach (var h in H) { bool left = h.doorAt < h.W * 0.5f; Pot(h.P(F, h.doorAt + (left ? 23 : -23), 15)); Pot(h.P(F, h.doorAt + (left ? -24 : 24), 16), 1.05f); }
            Prop("Prop_Planter_Air", "プランター", H[0].P(F, 78, 14), H[0].Yaw(F), 1.0f, 0.13f); Prop("FlowerBuckets01_C3", "花の桶", H[0].P(F, 84, 34), H[0].Yaw(F) + 8, 1.0f, 0.14f); Prop("Prop_WateringCan_Air", "じょうろ", H[0].P(F, 58, 34), H[0].Yaw(F) - 30, 1.0f, 0.1f);
            Fat("Bench01_C3", "ベンチ", H[1].P(F, 24, 20), H[1].Yaw(F), 1.1f, 0.2f); Pf("Person_SitMan", "人物", "人（座った姿）", H[1].P(F, 22, 33), H[1].Yaw(F) + 180f, 1f, 0.1f);
            Prop("Prop_Planter_Air", "プランター", H[2].P(F, 66, 14), H[2].Yaw(F), 1.0f, 0.13f); Prop("Prop_Planter_Air", "プランター", H[2].P(F, 100, 14), H[2].Yaw(F), 1.0f, 0.13f); Prop("FlowerStand01_C3", "花の台", H[2].P(F, 84, 38), H[2].Yaw(F), 1.0f, 0.2f);
            Prop("Prop_Planter_Air", "プランター", H[3].P(F, 74, 14), H[3].Yaw(F), 1.0f, 0.13f); Prop("Prop_Boxes_Air", "木箱", H[3].P(F, 92, 34), H[3].Yaw(F) + 12, 1.0f, 0.13f); Pot(H[3].P(F, 68, 38), 1.0f);
            Prop("Sea2_Woodpile", "薪の棚", H[0].P(L, 40, 20), H[0].Yaw(L), 0.62f, 0.25f); Prop("Prop_Drum_Air", "ドラム缶", H[0].P(L, 74, 18), 0, 1.0f, 0.11f); Prop("Prop_Boxes_Air", "木箱", H[2].P(L, 60, 14), H[2].Yaw(L), 0.9f, 0.1f); Prop("Prop_Drum_Air", "ドラム缶", H[3].P(Rt, 14, 16), 0, 1.0f, 0.11f); Fat("Sea2_Wheelbarrow", "手押し車", H[3].P(Rt, 48, 30), H[3].Yaw(Rt) + 80, 1.0f, 0.26f);
            Prop("Prop_Planter_Air", "プランター", H[4].P(B, 50, 13), H[4].Yaw(B), 1.0f, 0.13f); Pot(H[4].P(B, 16, 15)); Pot(H[4].P(B, 86, 15), 1.3f); Prop("Sea2_Woodpile", "薪の棚", H[4].P(L, 34, 20), H[4].Yaw(L), 0.62f, 0.25f);
            Prop("Prop_Planter_Air", "プランター", H[5].P(B, 46, 13), H[5].Yaw(B), 1.0f, 0.13f); Pot(H[5].P(B, 12, 15)); Pot(H[5].P(B, 80, 15)); Prop("FlowerBuckets01_C3", "花の桶", H[5].P(B, 46, 32), H[5].Yaw(B), 1.0f, 0.14f);
            foreach (var (i, s, off, t) in new[] { (4, 30f, 62f, 6f), (4, 88f, 66f, -4f), (5, 34f, 74f, 8f) }) Fat("Prop_Laundry_Air", "洗濯物", H[i].P(B, s, off), H[i].Yaw(B) + t, 1.2f, 0.2f);
            // 小道ぞいの庭と畑
            Fat("Bench01_C3", "ベンチ", Side(2.62f, Half + 0.30f), -Tilt(2.62f) * Mathf.Rad2Deg, 1.1f, 0.2f); Pf("Person_SitWoman", "人物", "人（座った姿）", Side(2.62f, Half + 0.20f), -Tilt(2.62f) * Mathf.Rad2Deg + 180f, 1f, 0.1f);
            Fat("Sea2_ProduceStand", "野菜の台", Side(1.62f, -Half - 0.30f), -Tilt(1.62f) * Mathf.Rad2Deg + 180f, 1.0f, 0.28f); Prop("Sea2_Signpost", "道しるべ", Side(3.55f, -Half - 0.18f), 20f, 1.0f, 0.12f); Prop("Sea2_Mailbox", "郵便受け", Side(-3.05f, Half + 0.17f), -Tilt(-3f) * Mathf.Rad2Deg, 1.0f, 0.08f);
            for (int j = 0; j < 3; j++) for (int i = 0; i < 2; i++) Bed(new Vector3(2.25f + i * 1.0f, 0, -1.02f - j * 0.44f), R(-3, 3));
            for (int j = 0; j < 3; j++) Bed(new Vector3(-2.75f + 0.08f * j, 0, -1.12f - j * 0.46f), R(-4, 4)); Bed(new Vector3(-3.85f, 0, -1.05f), 4f); Bed(new Vector3(-3.6f, 0, 0.88f), -8f); Bed(new Vector3(-4.6f, 0, 0.75f), 6f);
            Fat("Sea2_PicnicTable", "木のテーブル", new Vector3(1.55f, 0, -1.75f), 24f, 1.0f, 0.36f); Prop("Prop_WateringCan_Air", "じょうろ", new Vector3(1.72f, 0, -1.02f), 40f, 1.0f, 0.1f);
            foreach (var (x, z, y, k) in new[] { (-1.72f, -1.02f, 20f, 1.0f), (3.95f, -0.95f, 200f, 1.2f), (-4.7f, -0.85f, 70f, 1.1f), (0.6f, -2.25f, 130f, 1.1f), (3.65f, 1.0f, 300f, 1.0f), (-1.6f, -2.9f, 10f, 1.4f), (4.9f, -0.75f, 30f, 1.3f) }) Prop("RockSet01", "庭石", new Vector3(x, 0, z), y, k, 0.3f * k);
            foreach (var (x, z, k) in new[] { (-3.2f, -2.35f, 1.2f), (1.05f, -2.7f, 1.3f), (3.4f, 1.75f, 1.2f), (-3.35f, 1.55f, 1.2f), (4.3f, -1.9f, 1.3f) }) Prop("Stump01", "切り株", new Vector3(x, 0, z), R(0, 360), k, 0.14f * k);
            foreach (var (x, z, y, k) in new[] { (-2.35f, -3.0f, 25f, 1.0f), (2.0f, -2.75f, -20f, 1.1f), (4.35f, 0.95f, 60f, 1.0f) }) Prop("Log01", "丸太", new Vector3(x, 0, z), y, k, 0.32f);

            // ---- 街灯 6本 ----
            var lampAt = new[] { (-3.55f, 1f), (-1.72f, -1f), (-0.93f, 1f), (0.86f, -1f), (1.62f, 1f), (3.05f, -1f) }; SeasideProps.Lamps.Clear();
            foreach (var (x, side) in lampAt) SeasideProps.Lamps.Add(Pf("StreetLamp01_C3", "街灯", "街灯", Side(x, side * (Half + 0.14f)), 0f, 1f, 0.09f, Thick("StreetLamp01_C3", Vector3.one * KLamp, 4.2f, 0f, true)));

            // ---- 柵：小道の両側（扉の前と、庭の入口は、あける） ----
            var gaps = new List<(int side, float a, float b)>(); foreach (var h in H) { var d = doors[Array.IndexOf(H, h)].b; gaps.Add((h.side, d.x - 0.19f, d.x + 0.19f)); } gaps.Add((1, 2.30f, 2.95f)); gaps.Add((-1, 1.18f, 2.06f)); gaps.Add((-1, -2.35f, -2.05f)); gaps.Add((1, -4.2f, -3.9f)); gaps.Add((-1, 3.35f, 3.75f));
            void Fence(Vector3 a, Vector3 b) { const float kx = 1.3f; float len = (b - a).magnitude / D; int n = Mathf.Max(1, Mathf.CeilToInt(len / (96f * kx + 6f))); for (int i = 0; i < n; i++) { float one = len / n; if (one < 20f) return; float cut = Mathf.Clamp(Mathf.Round(one / kx / 8f) * 8f, 16f, 96f); var p = Vector3.Lerp(a, b, i / (float)n); var g = Pf("Fence01_075_C3", "柵", "柵", p, Quaternion.LookRotation(Vector3.Cross(b - a, Vector3.up)).eulerAngles.y, 1f, 0f, Thick("Fence01_075_C3", new Vector3(kx, 0.3f * Person / 32f, kx), Screen(p).z < 11.8f ? 4f : 5.2f, cut)); g.transform.rotation = Quaternion.FromToRotation(Vector3.right, (b - a).normalized); g.transform.localScale = new Vector3(one / (cut * kx), 1f, 1f); } }
            foreach (int side in new[] { 1, -1 })
            {
                var stops = gaps.Where(g => g.side == side).OrderBy(g => g.a).ToList(); float x = -5.8f; foreach (var (a, b) in stops.Select(g => (g.a, g.b)).Append((7.5f, 7.5f))) { while (x < a - 0.12f) { float x1 = Mathf.Min(a, x + 0.95f); if (a - x1 < 0.3f) x1 = a; Fence(Side(x, side * (Half + 0.06f)), Side(x1, side * (Half + 0.06f))); x = x1; } x = Mathf.Max(x, b); }
            }
            // 畑と花畑のまわり、手前の家の裏庭の境
            foreach (var line in new[] { new[] { (1.72f, -2.30f), (2.75f, -2.36f), (3.78f, -2.30f), (3.80f, -1.30f), (3.76f, -0.62f) }, new[] { (-2.12f, -2.42f), (-2.70f, -2.46f), (-3.40f, -2.02f), (-3.45f, -1.42f) }, new[] { (-1.95f, -2.3f), (-1.0f, -2.42f), (0.1f, -2.38f) } })
                for (int i = 0; i + 1 < line.Length; i++) Fence(new Vector3(line[i].Item1, 0, line[i].Item2), new Vector3(line[i + 1].Item1, 0, line[i + 1].Item2));

            // ---- 木：家の裏・画面の端（1.3〜2.0倍）。日は小道に沿って左下から差すので、家の左下には高い木を置かない ----
            var trees = new[] { ("Tree01", 229.4f, "広葉樹"), ("BlossomTree01", 165.9f, "花の咲く木"), ("Conifer01", 274.9f, "針葉樹") };
            void Tree(int kind, float x, float z, float ratio) { var (n, now, label) = trees[kind]; Pf(n, "木", label, new Vector3(x, 0, z), R(0, 360), ratio * Person / now, 0.17f); }
            foreach (var (t, x, z, h) in new[] { (1, -3.0f, 1.75f, 1.55f), (0, -1.98f, 1.98f, 1.9f), (2, -1.45f, 2.30f, 2.0f), (1, -0.78f, 2.02f, 1.5f), (0, 0.32f, 2.12f, 1.85f), (2, 0.95f, 2.15f, 2.0f), (1, 1.62f, 1.72f, 1.6f), (0, 2.25f, 1.42f, 1.75f), (2, 3.0f, 1.45f, 1.9f), (1, 3.95f, 1.45f, 1.5f), (1, -0.42f, -2.72f, 1.4f), (0, 0.85f, -1.62f, 1.45f), (1, 4.25f, -1.35f, 1.6f), (0, 5.0f, -1.5f, 1.8f), (0, 2.9f, -2.95f, 1.7f), (1, 1.5f, -3.3f, 1.5f), (2, 5.6f, 0.95f, 2.0f), (0, -4.6f, 1.75f, 1.6f) }) Tree(t, x, z, h);
            // 奥の林と、手前の右の木立（間を 0.62〜0.9マスあけて、画面に写る所だけ）
            for (int i = 0; i < 9000; i++)
            {
                float x = R(-8f, 20f), z = R(-7f, 20f); var p = new Vector3(x, 0, z); bool back = z > Path(x) + 2.75f, east = x > 5.6f, near = z < -3.3f && x > -0.6f; if (!back && !east && !near) continue; if (!Seen(p, 60f, near ? 40f : 20f) || PathDist(p) < Half + 0.42f) continue;
                float gap = back || east ? 0.29f : 0.36f; if (!Free(p, gap)) continue; double q = rng.NextDouble(); var (n, now, label) = trees[back || east ? (q < 0.42 ? 2 : q < 0.76 ? 0 : 1) : (q < 0.5 ? 1 : 0)]; Pf(n, "木", label, p, R(0, 360), R(back || east ? 1.5f : 1.3f, 2.0f) * Person / now, gap * 0.9f);
            }

            // ---- 生け垣と低木（0.4〜0.6倍） ----
            foreach (var (x, z, y, h) in new[] { (-3.05f, 1.28f, 8f, 0.5f), (-4.35f, 1.22f, -6f, 0.55f), (4.55f, -0.62f, -4f, 0.5f), (2.8f, -2.62f, 2f, 0.55f), (0.95f, -3.05f, -12f, 0.6f), (-0.95f, -3.2f, 10f, 0.5f), (5.2f, 0.62f + 0.35f, 6f, 0.5f) }) { var p = new Vector3(x, 0, z); Pf("Hedge01", "生け垣と低木", "生け垣", p, y, h * Person / 45.1f, 0.2f); var d = Quaternion.Euler(0, y, 0) * Vector3.right; used.Add((p + d * 0.4f, 0.2f)); used.Add((p - d * 0.4f, 0.2f)); }
            foreach (var (h, w, s, off) in new[] { (0, Rt, 20f, 19f), (0, Rt, 62f, 19f), (1, Rt, 22f, 20f), (1, Rt, 60f, 18f), (2, Rt, 24f, 19f), (2, Rt, 64f, 18f), (0, B, 30f, 26f), (0, B, 80f, 26f), (1, B, 40f, 26f), (2, B, 30f, 26f), (2, B, 86f, 26f), (3, B, 40f, 26f), (4, L, 70f, 22f), (5, L, 50f, 24f), (4, Rt, 40f, 19f), (5, Rt, 30f, 22f) }) Pf("Shrub01", "生け垣と低木", "低木", H[h].P(w, s, off), R(0, 360), R(0.4f, 0.55f) * Person / 43f, 0.14f);
            for (int i = 0; i < 9000; i++) { var p = new Vector3(R(-8f, 18f), 0, R(-7f, 18f)); if (!Seen(p, 40f, 30f) || !Open(p, 0.17f) || Yard(p) || !Free(p, 0.17f)) continue; if (Screen(p).z > 14f && rng.Next(2) > 0) continue; Pf("Shrub01", "生け垣と低木", "低木", p, R(0, 360), R(0.4f, 0.6f) * Person / 43f, 0.17f); }

            // ---- 草と花の板：地面が見える所に（花は、かたまりで） ----
            float Noise(Vector3 p, float f, float o) => Mathf.PerlinNoise(p.x * f + o, p.z * f + o * 1.7f);
            for (int i = 0; i < 60000; i++)
            {
                var p = new Vector3(R(-8f, 20f), 0, R(-7f, 20f)); if (!Seen(p, 20f, 20f) || !Open(p, 0.03f)) continue; bool yard = Yard(p); if (used.Any(u => (new Vector2(u.p.x - p.x, u.p.z - p.z)).magnitude < u.r * (yard ? 0.95f : 0.55f)) || R(0f, 1f) > (yard ? YardRate : CardRate)) continue;
                float n = Noise(p, 0.9f, 31f), m = Noise(p, 1.3f, 77f); double q = rng.NextDouble(); var flower = m > 0.5f ? K.Flower2 : K.Flower;
                if (yard) { if (q < 0.35) cards.Add((p, K.Tuft, 0, 1f, false)); else Card(p, n > 0.5f ? flower : K.Flower, R(1.0f, 1.15f)); continue; } // 短い草は、低い絵（15ドット）だけ
                if (n > 0.50f && q < 0.80) Card(p, flower, R(1.0f, 1.45f)); else if (q < 0.03) Card(p, K.Tall, 1.0f); else if (q < 0.07) Card(p, K.White, 1.0f); else if (q < 0.15) Card(p, K.Fern, 1.0f); else Card(p, q < 0.72 ? K.Flower2 : K.Tuft, R(1.0f, 1.2f));
            }
            Cards(Top("草と花"), cards); foreach (var g in cards.GroupBy(c => c.k)) count["板：" + new[] { "短い草", "背の高い草", "白い穂の草", "花（小）", "シダ", "花（大）" }[(int)g.Key]] = g.Count();

            // ---- 人（立った姿 3人） ----
            Pf("Person_Man_A", "人物", "人（立った姿）", new Vector3(PersonX, 0, Path(PersonX)), Yaw + 180f, 1f); Pf("Person_Woman_A", "人物", "人（立った姿）", Side(-1.35f, 0.08f), 80f, 1f); Pf("Person_Child_A", "人物", "人（立った姿）", H[3].P(F, 34, 42), Yaw + 150f, 1f);

            // ---- 光：街灯の光源と光の輪、玄関の灯りの板（ScaleSample と同じ） ----
            lights.name = "街灯の光"; lights.transform.localScale = Vector3.one * KLamp; SeasideProps.LampLightsFor(scene); SeasideProps.Lamps.Clear(); lights.name = "街灯の光（街灯と同じ比）"; lights.lightIntensity *= KLamp * KLamp; foreach (var l in lights.lights) l.range *= KLamp;
            var holder = new GameObject("玄関の灯り（部品と同じ比）").transform; holder.SetParent(glows.transform, false); holder.localScale = Vector3.one * Part; foreach (var t in glowBy) PropGlowsC3.AddFor(glows, t, holder, true);
            count["光源（街灯の Point Light）"] = lights.lights.Length;

            foreach (var g in Made.Values) if (g != null) Object.DestroyImmediate(g); Made.Clear();
            var v = Object.FindFirstObjectByType<NewTownViews>(); v.views = new[] { new LookView { name = "密度の見本", focus = Focus, yaw = Yaw, pitch = Pitch, distance = dist, fov = Fov } }; v.targets = new Transform[1]; v.defaultDof = new[] { PersonDof.なし }; v.persons1x = v.persons2x = new GameObject[0]; v.view = 0; v.showLabel = false; foreach (var a in Object.FindObjectsByType<AirSwitcher>(FindObjectsSortMode.None)) a.showLabel = false;
            var eye = Object.FindFirstObjectByType<PersonEyeViews>(); if (eye != null) Object.DestroyImmediate(eye);
            v.ApplyView(); SeasideBuilder.DrawState(); EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); string gpu = BoardGpuStandard.Apply(ScenePath, true);
            foreach (var a in Object.FindObjectsByType<PixelCity.BoardGpu.BoardGpuSwitch>(FindObjectsSortMode.None)) a.showLabel = false; EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
            return string.Join("\n", log) + "\n" + string.Join("\n", ThickLog) + $"\nカメラの距離 {dist:F3}\n{gpu}\n" + string.Join("、", count.Select(c => $"{c.Key} {c.Value}"));
        }

        /// <summary>草と花の板を置く割合（0〜1）。地面だけが見える所の割合を、測って決めた値。</summary>
        public static float CardRate = 0.40f, YardRate = 0.13f;

        /// <summary>草と花の板（SeasideGrass と同じ設定。4マスの区画ごとに 1つ）。</summary>
        internal static void Cards(Transform root, List<(Vector3 p, K k, int v, float s, bool m)> all)
        {
            foreach (var g in all.GroupBy(c => (Mathf.FloorToInt(c.p.x / 4f), Mathf.FloorToInt(c.p.z / 4f))).OrderBy(g => g.Key))
            {
                var o = new Vector3((g.Key.Item1 + 0.5f) * 4f, 0, (g.Key.Item2 + 0.5f) * 4f); var kinds = g.Select(c => c.k).Distinct().OrderBy(k => k).ToList(); var go = new GameObject($"草の区画 {g.Key.Item1},{g.Key.Item2}"); go.transform.SetParent(root, false); go.transform.position = o; var list = new List<PixelBillboards.Card>(); Vector3 lo = Vector3.positiveInfinity, hi = Vector3.negativeInfinity;
                foreach (var c in g) { float z = CardSize[(int)c.k] * D * c.s, u0 = c.v / 4f, u1 = (c.v + 1) / 4f; if (c.m) (u0, u1) = (u1, u0); var l = c.p - o; list.Add(new PixelBillboards.Card { position = l, size = new Vector2(z, z), uvRect = new Vector4(u0, 0f, u1, 1f), normal = Vector3.up, material = kinds.IndexOf(c.k), phase = Mathf.Repeat(c.p.x * 0.37f + c.p.z * 0.61f, 1f) }); lo = Vector3.Min(lo, l - new Vector3(z, 0, z)); hi = Vector3.Max(hi, l + Vector3.one * z); }
                var bb = go.AddComponent<PixelBillboards>(); bb.facing = PixelBillboards.FacingMode.VerticalAxis; bb.pivot = PixelBillboards.PivotMode.Bottom; bb.cards = list; bb.materials = kinds.Select(k => AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/{CardMat[(int)k]}.mat")).ToArray(); bb.drawWithRenderer = false; bb.castShadows = ShadowCastingMode.On; bb.receiveShadows = true;
                bb.depthBulge = 0.6f; bb.grid = 4; bb.hideBelowPixelsPerUnit = SeasideGrass.HidePpu; bb.windSwayDots = 0f; bb.windGroupDots = 0f; bb.windAmplitudeDots = 0f; bb.localBounds = new Bounds((lo + hi) * 0.5f, hi - lo + Vector3.one * 0.1f);
            }
        }
    }
}
