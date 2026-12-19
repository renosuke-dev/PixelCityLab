using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using PixelCity.Behavior;
using PixelCity.LookTest;
using Object = UnityEngine.Object;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-19（指示：Phase 2 陸上競技場 その3 門からの道と待機のテント）：海辺の町の競技場に、門からの道と、待機所（テント・机・椅子・荷物・水筒）を置く。
    /// - 人の道（町の側）：柵と重なっていた P16（校舎への道）・P17（競技場南口）は、SeasideCompact.StadiumFencePaths で引き直す（柵と門は動かさない）。ここでは、その形で人の道の形と白線を作り直す（Apply3）。
    /// - 人の道（競技場の中。このファイル）：今の人の道と同じ作り（敷石 M_C3_Paving、地面の高さ＋0.012マス、UV は世界の xz）。幅 3m（0.75マス。町の人の道と同じ★）。
    ///   北東：校門と競技場の門の間の敷石の面（前庭）→ 学校との共用の入口の門のまん中 → 西へ 1マス → 東の曲走路の中心へ向けて、走路の外の縁の 0.2m 手前まで。
    ///   南：P17 の終わり（南口の門のまん中の、柵の線）→ 北へ（スタンドの裏）→ 東へ（スタンドの裏・用具庫と更衣室の手前）→ 北へ（本部テントと用具庫の間）→ 走路の外の縁の 0.2m 手前まで。曲がり角は丸く（円の扇）。
    /// - 待機所：北東の角（学校との共用の入口の北西）。テントは本部テント V4 と同じ形（OBJ を共有）・同じ絵の作りで、天幕の色見本だけを替えた絵（えんじ。★）。
    ///   長い机・折りたたみ椅子 4・スポーツバッグ 6（3色）・水筒 4本の組：Pipeline/blender/waiting_area/waiting_props.py（Claude Code が書いた）を Blender 5.2.5 で画面なしで動かした物（OBJ と絵。輪郭の線 0、材質 1）。
    /// メニュー「PixelCity > 海辺の町（段2） > 門からの道と待機所を作って置く（その3。今の SeasideTown に）」。シーン全体の作り直し（Dan2Place）でも、走幅跳の次に置く。
    /// </summary>
    public static class Dan2WaitArea
    {
        const float U = 0.25f; // 1m（マス）
        public const string RootName = "待機所と競技場の道（競技場その3。2026-12-19）";
        public const string PathName = "人の道（競技場の中。学校との共用の入口から待機所と走路へ・南口から本部テントの横へ）";
        public const string AreaName = "待機所（テント・長い机・折りたたみ椅子・荷物・水筒）";
        public const string ViewName = "（N）競技場：待機所（その3）";
        public const string ModelDir = PixelAssetUtil.ModelFolder + "/Seaside2/WaitArea";
        public const string TexDir = PixelAssetUtil.TextureFolder + "/Seaside2/WaitArea";
        public const string Atlas = "waitprops_atlas_blender525.png", Mat = "M_Sea2_WaitProps";
        public const string TentAtlas = "waittent_atlas_blender525.png", TentMat = "M_Sea2_WaitTent", TentPrefab = "Sea2_WaitTent";
        public static readonly (string obj, string prefab, string label)[] Props =
        {
            ("Desk", "Sea2_WaitDesk", "長い机"), ("Chair", "Sea2_WaitChair", "折りたたみ椅子"),
            ("BagA", "Sea2_WaitBagA", "スポーツバッグ（紺）"), ("BagB", "Sea2_WaitBagB", "スポーツバッグ（赤）"), ("BagC", "Sea2_WaitBagC", "スポーツバッグ（黒）"),
            ("Bottles", "Sea2_WaitBottles", "水筒（4本）"),
        };
        public const float Scale = 0.25f;
        /// <summary>道の半分の幅（マス。北東 3m・南 3m〔2026-12-19 その3b で 2m から〕）。</summary>
        public const float PathHalf = 0.375f, SouthHalf = (float)(SeasideCompact.SouthPathWidth * 0.5);
        /// <summary>★地面からの高さ：今の人の道（0.012マス）と同じ考え方で、4mm 上（0.016マス）。競技場の台の縁の印（地面＋0.014マス）が、道の上に出ないため。</summary>
        public const float PathLift = 0.016f;

        public static bool Ready => AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/{TentPrefab}.prefab") != null &&
                                    Props.All(p => AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/{p.prefab}.prefab") != null);

        // ================= 位置（マス。柵・門は Dan2Stadium.BuildRest と同じ式） =================
        static SeasideLayout.Site S03 => SeasidePlan.L.SiteOf("S03");
        public static float FenceE => (float)(S03.pos.X + S03.sx * 0.5 - 0.3);
        public static float FenceS => (float)(S03.pos.Z - S03.sz * 0.5 + 0.3);
        public static float FenceN => (float)(S03.pos.Z + S03.sz * 0.5 - 0.3);
        /// <summary>学校との共用の入口（東の柵）の門のまん中の z、南口の門のまん中の x。</summary>
        public static float GateZ => (float)S03.pos.Z + (float)(SeasideCompact.EastGateZM / 4); // 2026-12-20（その3c-2）：東口（G4。z 0）
        /// <summary>前の、学校との共用の入口の門のまん中の z（z 24m）。2026-12-20（その3c-2）：門は東口へ動かしたが、待機所の場所は変えない（テントと人物の目線は、この値で置く）。</summary>
        public static float OldGateZ => (float)S03.pos.Z + 6f;
        public static float GateSX => (float)S03.pos.X + 4f;
        /// <summary>東の半円の中心。</summary>
        public static Vector2 EastC => new Vector2(Dan2Stadium.C.x + Dan2Stadium.HalfS, Dan2Stadium.C.y);
        // 南の道
        /// <summary>南口の門の中の、通れる所のまん中の x（SeasideCompact.SouthGatePassage。P17 と同じ）。</summary>
        public static float SouthX { get { var (a, b) = SeasideCompact.SouthGatePassage(S03); return (float)((a + b) * 0.5); } }
        /// <summary>
        /// 南の道の始まりの z：西岸の生活道路の帯（車道と歩道。RF＝0）の北の縁。★P17（町の人の道）は、帯の縁から柵までの斜面（台の縁）で、地形の面より下になって見えない
        /// （前の P17 も同じ。地形の格子が 1〜2マスで、人の道は格子より細かく地面の式の高さを取るため）。ここから門までは、競技場の道が、地形の面に沿って覆う。
        /// </summary>
        public static float SouthStartZ { get { float x = SouthX, z = (float)SeasidePlan.L.Path("P17").pts[0].Z; while (z < FenceS && SeasideGround.RF.At(x, z) <= 0.005f) z += 0.01f; return z; } }
        public static Vector2 S0 => new Vector2(SouthX, SouthStartZ);
        public static Vector2 S1 => new Vector2(SouthX, FenceS + 0.87f);
        public static Vector2 S2 => new Vector2(Dan2Stadium.C.x + Dan2Stadium.HalfS + 0.56f, FenceS + 0.87f);
        public static Vector2 S3 => new Vector2(S2.x, Dan2Stadium.C.y - Dan2Stadium.ROut - 0.05f);
        /// <summary>
        /// 2026-12-20（その3c-2）：競技場の中の道（帯）。東口（G4）から入って T字で、走路の外の縁から 3.5m（道の中心）の線に沿って北へ → 待機所への枝 → 集合の場所（北側のつなぎの敷石）。南の道は前のまま。
        /// 道ごとの表（名前／使う人／時間帯／始まり／終わり／目的／幅／高さの並び／通れる条件）は Dan2EastSide.PathTable。
        /// ★南へは延ばさない（T字の南の端は、東口から入る道の南の縁でそろえて終える。あとで南へ延ばす：更衣室・本部へ）。
        /// </summary>
        public sealed class PathLine { public string name; public List<Vector2> pts; public float half; public bool rampStart, rampEnd; }
        /// <summary>東の選手の道の中心の半径（m）：走路の外の縁（Dan2Stadium.ROut）から 3.5m 外。</summary>
        public static float EastPathR => Dan2Stadium.ROut / U + 3.5f;
        public static List<PathLine> PathLines
        {
            get
            {
                float R = EastPathR, ex = Dan2Stadium.HalfS / U; // 東の半円の中心（m）
                Vector2 Pm(float x, float z) => Dan2NorthLink.P2(x, z);
                Vector2 Arc(float deg) => Pm(ex + R * Mathf.Cos(deg * Mathf.Deg2Rad), R * Mathf.Sin(deg * Mathf.Deg2Rad));
                float zT0 = (float)(SeasideCompact.EastGateZM - Dan2EastSide.StemHalfM); // T字の南の縁
                float a0 = Mathf.Asin(zT0 / R) * Mathf.Rad2Deg, a1 = Mathf.Acos(((float)Dan2EastSide.EastPathXM - ex) / R) * Mathf.Rad2Deg;
                var arc = new List<Vector2>(); int n = Mathf.CeilToInt((a1 - a0) / 3f); for (int i = 0; i <= n; i++) arc.Add(Arc(a0 + (a1 - a0) * i / n));
                arc.Add(Pm((float)Dan2EastSide.EastPathXM, (float)Dan2NorthLink.HZ0)); // 北へ、北側のつなぎの穴の南の縁まで（その先は、穴の地面の敷石）
                float zb = (float)Dan2EastSide.WaitBranchZM; float xb = ex + Mathf.Sqrt(R * R - zb * zb);
                return new List<PathLine>
                {
                    new PathLine { name = "競技場の道・東口から（T字まで）", pts = new List<Vector2> { Pm((float)Dan2EastSide.HoleEx0, (float)SeasideCompact.EastGateZM), Pm(ex + R, (float)SeasideCompact.EastGateZM) }, half = (float)Dan2EastSide.StemHalfM * U, rampStart = true },
                    new PathLine { name = "競技場の道・東の選手の道（走路の外を北へ → 集合の場所）", pts = arc, half = (float)Dan2EastSide.EastPathHalfM * U, rampEnd = true },
                    new PathLine { name = "競技場の道・待機所への枝", pts = new List<Vector2> { Pm(xb, zb), Pm((float)Dan2EastSide.WaitBranchEndXM, zb) }, half = (float)Dan2EastSide.EastPathHalfM * U },
                    new PathLine { name = "競技場の道・南", pts = new List<Vector2> { S0, S1, S2, S3 }, half = SouthHalf },
                };
            }
        }
        public static List<List<Vector2>> Lines => PathLines.Select(p => p.pts).ToList();
        /// <summary>Lines の道ごとの、半分の幅。</summary>
        public static float[] LineHalf => PathLines.Select(p => p.half).ToArray();

        // ---- 待機所（テントの中心と、テントの向きの座標：along＝北、out＝西〔走路の側〕。m） ----
        /// <summary>★テントの中心：学校との共用の入口の門から、西へ 2.19マス・北へ 1.47マス（道の北の縁から 1.7m、柵から 7.0m、走路の外の縁から 5.7m）。長い辺は南北。</summary>
        public static Vector2 TentC => new Vector2(FenceE - 2.19f, OldGateZ + 1.47f);
        public const float TentYaw = 90f;
        static Vector2 At(float along, float outM) => TentC + new Vector2(-outM, along) * U;

        /// <summary>置く物（プレハブ、名前、along、out、向き〔度。Unity の y の回り。0 で物の前（+Z）が北〕、地面からの高さ m、大きさの倍率）。★配置。</summary>
        public static readonly (string pf, string label, float along, float outM, float yaw, float y, float scale)[] Items =
        {
            ("Sea2_WaitDesk", "長い机", 0f, -0.75f, -90f, 0f, 1f),                         // テントの奥の半分（東）。長い辺は南北、前は西
            ("Sea2_WaitChair", "折りたたみ椅子 1", -0.5f, 0.55f, -90f, 0f, 1f),           // 手前の半分（西）。走路を向く
            ("Sea2_WaitChair", "折りたたみ椅子 2", 0.55f, 0.6f, -82f, 0f, 1f),
            ("Sea2_WaitChair", "折りたたみ椅子 3（荷物を載せた）", -1.6f, 0.45f, -102f, 0f, 1f),
            // 2026-12-19（その3b。本人の決定「外に出ている椅子は不自然なので、消す」）：テントの外の南西の「折りたたみ椅子 4（机から離した）」と、その脇の「スポーツバッグ 6（黒）」を置かない
            ("Sea2_WaitBagA", "スポーツバッグ 1（紺。テントの中の地面）", 1.5f, -0.9f, 90f, 0f, 1f),
            ("Sea2_WaitBagB", "スポーツバッグ 2（赤。テントの中の地面）", 1.55f, -0.33f, 80f, 0f, 1f),
            ("Sea2_WaitBagC", "スポーツバッグ 3（黒。机の脇）", -1.62f, -0.85f, 100f, 0f, 1f),
            ("Sea2_WaitBagB", "スポーツバッグ 5（赤。椅子の脇）", 1.15f, 0.95f, 20f, 0f, 1f),
            ("Sea2_WaitBottles", "水筒（4本。机の上）", -0.45f, -0.75f, -90f, 0.70f, 1f),
        };
        /// <summary>★椅子 3 の上のバッグ：0.85倍（長さ 0.38m。座面の左右の脚の管の間に入る）。座面の中心から前へ 0.045m（背もたれと 1cm あける）。</summary>
        public const float ChairBagScale = 0.85f, ChairSeatTop = 0.46f, ChairBagForward = 0.045f;

        // ================= メニュー・まとめて置く =================
        [MenuItem("PixelCity/海辺の町（段2）/門からの道と待機所を作って置く（その3。今の SeasideTown に）")]
        static void Menu() { SeasideCompact.On = true; Debug.Log("[PixelCity] " + Apply3()); }

        /// <summary>
        /// 今の SeasideTown に：人の道（P16・P17 を引き直した形）と白線を作り直し（同じ名前の物の形だけを替える）、待機所と競技場の道を置き、
        /// 画面の陰影の効果 S1（海辺の町だけ）を付け、位置の切り替え N に待機所を足す。シーンを保存する。
        /// </summary>
        public static string Apply3()
        {
            SeasideCompact.On = true; SeasidePlan.Prepare(); SeaTownBuilder.InitMaterials(); SeasideGround.BuildField(); // 人の道・白線を作り直すのに要る（SeasideBuilder の始めと同じ）
            var log = new List<string> { BuildPrefabs() };
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != SeasideBuilder.ScenePath) scene = EditorSceneManager.OpenScene(SeasideBuilder.ScenePath, OpenSceneMode.Single);
            var root = scene.GetRootGameObjects().First(g => g.name == SeasideBuilder.Root);
            var top = root.transform.Find("段2の設備（2026-12-11）"); if (top == null) return "段2の設備がない（段2を先に）";
            var net = root.transform.Find("道と橋"); if (net == null) return "道と橋がない";
            log.Add(Rebuild(net, t => SeasideRoads.BuildPaths(t, SeasideBuilder.Folder)));
            var lines = typeof(SeasideRoads).GetMethod("Lines", BindingFlags.NonPublic | BindingFlags.Static);
            log.Add(Rebuild(net, t => (string)lines.Invoke(null, new object[] { t, SeasideBuilder.Folder })));
            log.Add(Place(top));
            log.Add(SeasideAoSetup.BuildAssets());
            log.Add(SeasideAoSetup.Attach(scene));
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
            return string.Join("\n", log);
        }

        /// <summary>
        /// build を一時の親の下で動かし、できた物と同じ名前の、net の下（孫まで）の物の形と材質だけを替える（物の位置・並びは変えない）。
        /// 前と後の三角形の違い（形の中で、同じ位置の三角形がない物の数）も数える。前の形は、作り直す前に読む（同じファイルに書き直すと、前の形は消えるため）。
        /// </summary>
        internal static string Rebuild(Transform net, System.Func<Transform, string> build)
        {
            var tmp = new GameObject("一時（作り直し）"); var res = new List<string>();
            var beforeAll = net.GetComponentsInChildren<MeshFilter>(true).GroupBy(m => m.name).ToDictionary(g => g.Key, g => TriKeys(g.First().sharedMesh));
            try
            {
                string msg = build(tmp.transform);
                foreach (Transform t in tmp.transform)
                {
                    var dst = net.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == t.name && x != t); if (dst == null) { res.Add($"{t.name}：今のシーンにない"); continue; }
                    var mfS = t.GetComponent<MeshFilter>(); var mfD = dst.GetComponent<MeshFilter>(); if (mfS == null || mfD == null) continue;
                    var before = beforeAll.TryGetValue(t.name, out var bk) ? bk : new HashSet<string>(); var after = TriKeys(mfS.sharedMesh);
                    int gone = before.Except(after).Count(), added = after.Except(before).Count();
                    mfD.sharedMesh = mfS.sharedMesh; dst.GetComponent<MeshRenderer>().sharedMaterials = t.GetComponent<MeshRenderer>().sharedMaterials;
                    res.Add($"{t.name}：三角形 {before.Count}→{after.Count}（なくなった {gone}・増えた {added}）{Box(mfD.sharedMesh, before, after)}");
                }
                return msg + "。" + string.Join("、", res);
            }
            finally { Object.DestroyImmediate(tmp); }
        }
        static HashSet<string> TriKeys(Mesh m)
        {
            var s = new HashSet<string>(); if (m == null) return s; var v = m.vertices;
            for (int sm = 0; sm < m.subMeshCount; sm++) { var t = m.GetTriangles(sm); for (int i = 0; i < t.Length; i += 3) { var k = new[] { v[t[i]], v[t[i + 1]], v[t[i + 2]] }.Select(p => $"{p.x:F3},{p.y:F3},{p.z:F3}").OrderBy(x => x); s.Add(sm + ":" + string.Join("|", k)); } }
            return s;
        }
        static string Box(Mesh m, HashSet<string> before, HashSet<string> after)
        {
            var diff = before.Except(after).Concat(after.Except(before)).SelectMany(k => k.Split(':')[1].Split('|')).Select(p => p.Split(',').Select(float.Parse).ToArray()).ToList();
            if (diff.Count == 0) return "";
            return $"（違う所 x {diff.Min(p => p[0]):F1}〜{diff.Max(p => p[0]):F1}・z {diff.Min(p => p[2]):F1}〜{diff.Max(p => p[2]):F1}）";
        }

        // ================= プレハブ =================
        static Texture2D ImportTex(string p)
        {
            AssetDatabase.ImportAsset(p, ImportAssetOptions.ForceUpdate);
            var ti = (TextureImporter)AssetImporter.GetAtPath(p);
            ti.textureType = TextureImporterType.Default; ti.sRGBTexture = true; ti.filterMode = FilterMode.Point; ti.mipmapEnabled = true; ti.mipMapBias = -0.5f;
            ti.textureCompression = TextureImporterCompression.Uncompressed; ti.wrapMode = TextureWrapMode.Clamp; ti.npotScale = TextureImporterNPOTScale.None;
            ti.alphaSource = TextureImporterAlphaSource.None; ti.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(p);
        }
        static Material EnsureMat(string name, Texture2D tex, float smooth)
        {
            string mp = $"{PixelAssetUtil.MaterialFolder}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(mp);
            if (mat == null) { mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name }; AssetDatabase.CreateAsset(mat, mp); }
            mat.SetTexture("_BaseMap", tex); mat.SetTexture("_MainTex", tex); mat.SetColor("_BaseColor", Color.white); mat.SetColor("_Color", Color.white);
            mat.SetTextureScale("_BaseMap", Vector2.one); mat.SetTextureOffset("_BaseMap", Vector2.zero);
            mat.SetFloat("_Metallic", 0f); mat.SetFloat("_Smoothness", smooth); mat.SetFloat("_Surface", 0f); mat.SetFloat("_AlphaClip", 0f);
            mat.SetFloat("_Cull", (float)CullMode.Back); mat.SetFloat("_ReceiveShadows", 1f); mat.SetFloat("_CastShadows", 1f);
            BaseShaderGUI.SetMaterialKeywords(mat, UnityEditor.Rendering.Universal.ShaderGUI.LitGUI.SetMaterialKeywords); EditorUtility.SetDirty(mat);
            return mat;
        }
        static Mesh ImportObj(string objPath)
        {
            var mi = (ModelImporter)AssetImporter.GetAtPath(objPath); if (mi == null) return null;
            mi.globalScale = Scale; mi.useFileScale = true; mi.importNormals = ModelImporterNormals.Import;
            mi.importAnimation = false; mi.importCameras = false; mi.importLights = false; mi.importBlendShapes = false;
            mi.isReadable = true; mi.optimizeMeshPolygons = false; mi.optimizeMeshVertices = false; mi.meshCompression = ModelImporterMeshCompression.Off;
            mi.materialImportMode = ModelImporterMaterialImportMode.None; mi.SaveAndReimport();
            return AssetDatabase.LoadAllAssetsAtPath(objPath).OfType<Mesh>().FirstOrDefault();
        }

        public static string BuildPrefabs()
        {
            var log = new List<string>();
            if (!File.Exists($"{TexDir}/{Atlas}") || !File.Exists($"{TexDir}/{TentAtlas}")) return $"待機所：絵がない（{TexDir}）";
            var atlas = ImportTex($"{TexDir}/{Atlas}");
            var tAtlas = ImportTex($"{TexDir}/{TentAtlas}");
            PixelDensitySettings.Set(atlas, 256); PixelDensitySettings.Set(tAtlas, 256); AssetDatabase.SaveAssetIfDirty(PixelDensitySettings.Load()); // 1m＝64ドット＝256ドット/マス（形の UV は OBJ の物。記録のため）
            var mat = EnsureMat(Mat, atlas, 0.15f); var tMat = EnsureMat(TentMat, tAtlas, 0.1f); AssetDatabase.SaveAssets();
            foreach (var (obj, pf, label) in Props)
            {
                var mesh = ImportObj($"{ModelDir}/{obj}.obj"); if (mesh == null) { log.Add($"{obj}：OBJ が読めない"); continue; }
                PixelAssetUtil.SavePrefab($"{PixelAssetUtil.PrefabFolder}/{pf}.prefab", mesh, new[] { mat }, r => r.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.On);
                var b = mesh.bounds; log.Add($"{label}（{pf}：三角形 {mesh.triangles.Length / 3}、外形 {b.size.x / Scale:F3}×{b.size.z / Scale:F3}×高さ {b.size.y / Scale:F3}m、下の端 {b.min.y / Scale:F4}m）");
            }
            var tMesh = AssetDatabase.LoadAllAssetsAtPath($"{Dan2HqTent.ModelDir}/HqTent_V4_Blender525.obj").OfType<Mesh>().FirstOrDefault();
            if (tMesh == null) log.Add("待機のテント：V4 の形がない");
            else
            {
                PixelAssetUtil.SavePrefab($"{PixelAssetUtil.PrefabFolder}/{TentPrefab}.prefab", tMesh, new[] { tMat }, r => r.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.On);
                log.Add($"待機のテント（{TentPrefab}：V4 の形 {tMesh.name} を共有・三角形 {tMesh.triangles.Length / 3}、絵 {TentAtlas}）");
            }
            return "待機所のプレハブ：" + string.Join("、", log);
        }

        // ================= 競技場の中の道 =================
        public static Mesh BuildPaths(Transform parent, out int tris)
        {
            var paving = AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/M_C3_Paving.mat");
            var mb = new SeasideGround.MB();
            // ★高さ：地面の式（TerrainY）と、地形の面（格子の区画の形。斜面では式より高い所がある）・歩道の外の芝の縁の、高いほう＋PathLift。それらに一時の当たり判定を付けて、真上から測る
            var temp = new List<GameObject>();
            foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                bool terrain = r.name.StartsWith("区画 ") && r.transform.parent != null && r.transform.parent.name.StartsWith("地形");
                if (!terrain && !r.name.StartsWith("芝の縁")) continue; // 地形の区画と、歩道の外の芝の縁（帯のそばの斜面を覆う。前の P17 は、この下に隠れていた）
                var b = r.bounds; if (b.max.x < 25f || b.min.x > 56f || b.max.z < 48f || b.min.z > 90f) continue;
                var go = new GameObject("tmp_path_ground") { hideFlags = HideFlags.HideAndDontSave }; go.transform.SetPositionAndRotation(r.transform.position, r.transform.rotation); go.transform.localScale = r.transform.lossyScale;
                go.AddComponent<MeshCollider>().sharedMesh = r.GetComponent<MeshFilter>().sharedMesh; temp.Add(go);
            }
            Physics.SyncTransforms();
            var hits = new RaycastHit[8];
            float G(float x, float z)
            {
                float y = SeasideGround.TerrainY(x, z); int n = Physics.RaycastNonAlloc(new Vector3(x, 60f, z), Vector3.down, hits, 140f);
                for (int i = 0; i < n; i++) if (temp.Any(t => t == hits[i].collider.gameObject)) y = Mathf.Max(y, hits[i].point.y);
                return y;
            }
            try
            {
            float hw = PathHalf;
            void StripL(Vector2 a, Vector2 b, float s0, System.Func<float, float> lift, Vector2 nA, Vector2 nB)
            {   // nA・nB：両端の横の向き（長さは半分の幅。曲がりのゆるい点では、となりの区間と同じ点を使う〔すき間を作らない〕）
                var d = b - a; float len = d.magnitude; int k = Mathf.Max(1, Mathf.CeilToInt(len / 0.125f));
                Vector3 QL(Vector2 p, float s) => new Vector3(p.x, G(p.x, p.y) + lift(s), p.y);
                for (int i = 0; i < k; i++) { float t0 = i / (float)k, t1 = (i + 1) / (float)k; var p0 = a + d * t0; var p1 = a + d * t1; var n0 = Vector2.Lerp(nA, nB, t0); var n1 = Vector2.Lerp(nA, nB, t1); float sa = s0 + len * t0, sb = s0 + len * t1; mb.Quad(paving, QL(p0 - n0, sa), QL(p1 - n1, sb), QL(p1 + n1, sb), QL(p0 + n0, sa)); }
            }
            void JointL(Vector2 c, System.Func<Vector2, float> lf)
            {   // 扇の点の高さは、その点を道の線に写した所の帯の高さ（下げる所でも、帯と同じ高さ）
                const int N = 16; Vector3 QJ(Vector2 p) => new Vector3(p.x, G(p.x, p.y) + lf(p), p.y);
                for (int i = 0; i < N; i++) { float a0 = i * Mathf.PI * 2f / N, a1 = (i + 1) * Mathf.PI * 2f / N; var p0 = c + new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)) * hw; var p1 = c + new Vector2(Mathf.Cos(a1), Mathf.Sin(a1)) * hw; mb.Quad(paving, QJ(c), QJ(p0), QJ(p1), QJ(p1)); }
            }
            // 2026-12-20（その3c-2）：道ごとに、帯の高さ（地面＋PathLift）を、穴の縁でそろえる：東口からの道は、東口の前の穴の西の縁（地面と同じ高さ）から 1.6m で上げる。
            // 東の選手の道は、北側のつなぎの穴の南の縁（敷石と同じ高さ）へ、最後の 1.6m で下げる（4%）。曲がりの継ぎ目の扇は、8°より大きく曲がる所だけ
            foreach (var pl in PathLines)
            {
                var l = pl.pts; hw = pl.half; var acc = new List<float> { 0f }; for (int i = 1; i < l.Count; i++) acc.Add(acc[i - 1] + Vector2.Distance(l[i - 1], l[i])); float tot = acc[acc.Count - 1];
                float Lift(float s) { float k = 1f; if (pl.rampStart) k = Mathf.Min(k, Mathf.Clamp01(s / 0.4f)); if (pl.rampEnd) k = Mathf.Min(k, Mathf.Clamp01((tot - s) / 0.4f)); return PathLift * k; }
                float SOf(Vector2 p) { float best = float.MaxValue, bs = 0; for (int j = 1; j < l.Count; j++) { var a = l[j - 1]; var ab = l[j] - a; float l2 = ab.sqrMagnitude; if (l2 < 1e-10f) continue; float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / l2); float d = (a + ab * t - p).sqrMagnitude; if (d < best) { best = d; bs = acc[j - 1] + Mathf.Sqrt(l2) * t; } } return bs; }
                Vector2 Nseg(int j) { var dd = (l[j] - l[j - 1]).normalized; return new Vector2(-dd.y, dd.x) * hw; }
                Vector2 Nat(int v, int seg) { if (v <= 0 || v >= l.Count - 1) return Nseg(seg); float ang = Vector2.Angle(l[v] - l[v - 1], l[v + 1] - l[v]); if (ang > 8f) return Nseg(seg); var b = (Nseg(v) + Nseg(v + 1)).normalized; return b * (hw / Mathf.Max(0.5f, Vector2.Dot(b, Nseg(v).normalized))); } // ゆるい曲がりは、二等分の向き（となりと同じ点）
                for (int i = 1; i < l.Count; i++) StripL(l[i - 1], l[i], acc[i - 1], Lift, Nat(i - 1, i), Nat(i, i));
                for (int i = 1; i < l.Count - 1; i++) { float ang = Vector2.Angle(l[i] - l[i - 1], l[i + 1] - l[i]); if (ang > 8f) JointL(l[i], p => Lift(SOf(p))); }
            }
            tris = mb.Tris;
            var go = mb.Save(parent, PathName, $"{SeasideBuilder.Folder}/Dan2_StadiumPaths_Mesh.asset", true);
            return go.GetComponent<MeshFilter>().sharedMesh;
            }
            finally { foreach (var g in temp) Object.DestroyImmediate(g); }
        }

        /// <summary>道の中心の線（Lines）と前庭の長さ（m）。</summary>
        public static string PathInfo()
        {
            var sb = new List<string>();
            foreach (var pl in PathLines) { float L = 0; for (int i = 1; i < pl.pts.Count; i++) L += Vector2.Distance(pl.pts[i - 1], pl.pts[i]); var a = Dan2NorthLink.Mm(pl.pts[0]); var b = Dan2NorthLink.Mm(pl.pts[pl.pts.Count - 1]); sb.Add($"{pl.name} 幅 {pl.half * 2 / U:F1}m・{L / U:F1}m（{a.x:F1},{a.z:F1}）→（{b.x:F1},{b.z:F1}）"); }
            return string.Join("、", sb) + $"。東の選手の道の中心は、走路の外の縁から {EastPathR - Dan2Stadium.ROut / U:F2}m";
        }

        // ================= 待機所を置く =================
        public static string Place(Transform top)
        {
            if (!Ready) BuildPrefabs();
            var prev = top.Find(RootName); if (prev != null) Object.DestroyImmediate(prev.gameObject);
            var root = new GameObject(RootName); root.transform.SetParent(top, false);
            BuildPaths(root.transform, out int ptris);
            var area = new GameObject(AreaName); area.transform.SetParent(root.transform, false);
            GameObject Put(string pf, string label, Vector2 p, float yaw, float yM, float scale)
            {
                var src = AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/{pf}.prefab"); if (src == null) return null;
                var g = (GameObject)PrefabUtility.InstantiatePrefab(src, area.transform); g.name = label;
                g.transform.SetPositionAndRotation(new Vector3(p.x, SeasideGround.TerrainY(p.x, p.y) + yM * U, p.y), Quaternion.Euler(0, yaw, 0));
                if (Mathf.Abs(scale - 1f) > 1e-4f) g.transform.localScale = Vector3.one * scale;
                return g;
            }
            Put(TentPrefab, "待機のテント（本部テント V4 と同じ形。天幕はえんじ）", TentC, TentYaw, 0f, 1f);
            GameObject chair3 = null;
            foreach (var it in Items) { var g = Put(it.pf, it.label, At(it.along, it.outM), it.yaw, it.y, it.scale); if (it.label.StartsWith("折りたたみ椅子 3")) chair3 = g; }
            if (chair3 != null)
            {
                var t = chair3.transform; var p = t.position + t.rotation * new Vector3(0, ChairSeatTop * U, ChairBagForward * U);
                var src = AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/Sea2_WaitBagA.prefab");
                var g = (GameObject)PrefabUtility.InstantiatePrefab(src, area.transform); g.name = "スポーツバッグ 4（紺。椅子 3 の上。0.85倍）";
                g.transform.SetPositionAndRotation(p, t.rotation); g.transform.localScale = Vector3.one * ChairBagScale;
            }
            return $"競技場の道：{PathInfo()}、三角形 {ptris}。待機所：{area.transform.childCount} 個（テントの中心 {TentC.x:F3},{TentC.y:F3}）\n{AddView()}";
        }

        // ================= 位置の切り替え N と、撮る位置 =================
        /// <summary>★待機所の近景：テントの中心の少し南西を、西南西の斜め上から（テントの開いた西の側と、机・椅子・荷物。向こうに柵と学校の斜面）。</summary>
        public static Vector3 NearFocus => new Vector3(TentC.x - 0.12f, Dan2Stadium.Y0 + 0.1f, TentC.y - 0.12f);
        public const float NearYaw = 62f, NearPitch = 26f, NearDist = 4.5f, NearFov = 30f;
        /// <summary>人物の目線（画像4の左）：学校との共用の入口の門を入った所（門の 0.6マス西）の道の上、目の高さ 1.5m。西北西（待機所と東の曲走路）を見る。</summary>
        public static Vector3 EyePos => new Vector3(FenceE - 0.6f, Dan2Stadium.Y0 + 0.375f, OldGateZ);
        public const float EyeYaw = 290f, EyePitch = 4f, EyeFov = 45f;
        /// <summary>寄り（画像4の右）：テントの西南西 3.6m・目の高さ 1.5m から、机・椅子・荷物を見る。</summary>
        public static Vector3 CloseEye => new Vector3(TentC.x - 0.82f, Dan2Stadium.Y0 + 0.375f, TentC.y - 0.42f);
        public const float CloseYaw = 62f, ClosePitch = 18f, CloseFov = 40f;

        public static string AddView()
        {
            var views = Object.FindFirstObjectByType<NewTownViews>(); if (views == null) return "位置の切り替え：なし";
            // 2026-12-20（その3c-2）：前からある時は、同じ番目で入れ替える（あとから足した位置の番目を、ずらさない）
            var list = views.views.ToList(); var nv = new LookView { name = ViewName, focus = NearFocus, yaw = NearYaw, pitch = NearPitch, distance = NearDist, fov = NearFov };
            int at = list.FindIndex(x => x.name == ViewName); if (at >= 0) list[at] = nv; else list.Add(nv);
            views.views = list.ToArray(); System.Array.Resize(ref views.targets, views.views.Length);
            var dd = views.defaultDof.Take(views.views.Length).ToList(); while (dd.Count < views.views.Length) dd.Add(PersonDof.なし); views.defaultDof = dd.ToArray();
            EditorUtility.SetDirty(views);
            return $"位置の切り替え：{ViewName}（{System.Array.FindIndex(views.views, v => v.name == ViewName)}番目）";
        }
    }
}
