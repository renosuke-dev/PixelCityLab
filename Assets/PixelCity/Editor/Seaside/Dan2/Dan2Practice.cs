using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Rendering;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using PixelCity.Behavior;
using PixelCity.LookTest;
using Object = UnityEngine.Object;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-20（指示：Phase 2 陸上競技場 その6 「放課後の練習の風景」に、仮の人物と小物を足す）。
    /// B：走る、仮の人物（2人目・アニメ調の試しの走りのコマ person_runner3d_anime_pix。Meshy 6 Lite の無料の枠の形から撮った物＝この実験の中だけ。公開する物には使わない）。
    /// - 板：町の人物と同じ PersonBillboard（光は P3〔PersonLightingMode に材質を足す〕・影を落とす・縦の軸でカメラを向く・足もとが下端）。1コマ 128ドット・板 0.5マス（2m）・1m＝64ドット（背丈 112ドット＝1.75m）。
    /// - 動き：PixelCity.PracticeRunners（道すじ・速さ・向き・コマ送り）。コマは、自分の進んだ距離 ÷ 1周期で進む距離 StrideM で送る（足がすべらない）。
    /// - 服の色★：シャツの紫の 4段だけを、青・白に入れ替えた絵（Pipeline/blender/practice/runner_colors.py）。コマは作り直していない。
    /// メニュー「PixelCity > 海辺の町（段2） > 放課後の練習の風景（その6。今の SeasideTown に）」。2回目は、同じ名前の物を作り直す。
    /// </summary>
    public static class Dan2Practice
    {
        const float U = 0.25f;
        public const string RootName = "放課後の練習の風景（競技場その6。2026-12-20。キー ^）";
        public const string RunName = "走る人（仮の人物。走りのコマの板）", RunExtraName = "走る人（重さを測る用の 6人。始めは消す）";
        public const string StandName = "立つ人（町の人物の板）", PropsName = "練習の小物";
        public const string KeyName = "練習の風景の出す・消す（その6。キー ^）";

        // ================= 走る人の数字 =================
        /// <summary>★1周期（10コマ）で進む距離（m）。コマの絵（横向き 20〜39）で、地面に着いた足が 1コマで後ろへ動く量 21〜23ドット（平均 21.9。4組）× 10 ÷ 64。</summary>
        public const float StrideM = 3.42f;
        public const int Frames = 10;
        /// <summary>相談役の案：集団走 4人 5.0 m/秒。（その7）スプリント 2人：いちばん速い所 8.5 m/秒。</summary>
        public const float GroupSpeed = 5.0f;
        /// <summary>★集団：1レーンと2レーン（基準の線＝1・2レーンの境）。前の2人と後ろの2人（前後 1.4〜1.5m）・少しずらす。(前後 m, 横 m〔外が +〕, 位相, 服の色)</summary>
        public static readonly (float along, float lateral, float phase, int color)[] Group =
        {
            (0.00f, -0.55f, 0.00f, 0), (-0.35f, 0.66f, 0.37f, 1), (-1.50f, -0.66f, 0.71f, 2), (-1.75f, 0.55f, 0.18f, 1),
        };
        /// <summary>★集団の、始めの位置（南の直線〔ホームの直線〕の西の端から、m）。</summary>
        public const float GroupStartM = 22f;
        /// <summary>
        /// スプリント 2人（2026-12-21 その7。その6 のジョグ 2人を直した）：向こう正面（北の直線）の 3レーンと 4レーンで、並んで、コーンの間を片道ずつ走る（集団の 1・2レーンと分ける）。
        /// 止まる所の間 ShuttleM は、半周期の倍数（17.5周期）。片道ごとに位相が 0.5 ずれ、止まるコマは、4 と 9（どちらも地面に足が着いたコマ）を交互にとる。
        /// </summary>
        public static float ShuttleM => 35 * StrideM * 0.5f;   // 59.85m
        /// <summary>★加速 9m・減速 11m（案：加速 8〜10m、減速 10〜12m）。★休み：遅いほうの人が 7.0秒（案 6〜8秒）。速いほうは、そのぶん長く休んで、いっしょに走り出す。★再生の始め：東の端で休んでいて、2秒あとに西へ走り出す。</summary>
        public const float SprintAccelM = 9f, SprintDecelM = 11f, SprintRestSeconds = 7f, SprintWaitSeconds = 2f;
        /// <summary>(横 m, 服の色, 止まるときの位相, いちばん速い所の速さ m/秒)。★止まるコマ：横向きの絵の 4（左足が体の下に着く）と 9（右足）。2人で、ちがう足にする。★4レーンの人が 0.3 m/秒 速い。</summary>
        public static readonly (float lateral, int color, float stop, float speed)[] Sprint = { (-0.61f, 2, 0.45f, 8.5f), (0.61f, 0, 0.95f, 8.8f) };
        /// <summary>地面に足が着いたコマ（横向きの絵の 4・9）。</summary>
        public static readonly int[] PlantedFrames = { 4, 9 };
        /// <summary>重さを測る用の 6人：集団の半周前を、同じ速さで走る 6人（3列×2）。</summary>
        public static readonly (float along, float lateral, float phase, int color)[] Extra =
        {
            (0f, -0.6f, 0.1f, 1), (-0.2f, 0.6f, 0.5f, 0), (-1.5f, -0.6f, 0.8f, 2), (-1.7f, 0.6f, 0.3f, 0), (-3.0f, -0.6f, 0.6f, 1), (-3.2f, 0.6f, 0.9f, 2),
        };

        /// <summary>走りの絵と材質（0 紫〔元の絵〕・1 青・2 白）。</summary>
        public static readonly (string tex, string mat, string label)[] Colors =
        {
            ("person_runner3d_anime_pix", "M_Person_Runner3D_Anime_Pix", "紫（元の絵）"),
            ("person_runner3d_anime_pix_blue", "M_Person_Runner3D_Anime_Pix_Blue", "青"),
            ("person_runner3d_anime_pix_white", "M_Person_Runner3D_Anime_Pix_White", "白"),
        };

        static Vector2 C => Dan2Stadium.C;
        static float H => Dan2Stadium.HalfS;
        public static float LoopR => Dan2Stadium.InnerR + 1f * Dan2Stadium.Lane;
        public static float ShuttleR => Dan2Stadium.InnerR + 3f * Dan2Stadium.Lane;
        public static float ShuttleX0 => C.x - ShuttleM * 0.5f * U;
        public static float ShuttleX1 => C.x + ShuttleM * 0.5f * U;

        // ================= 材質 =================
        public static Material[] RunnerMaterials(List<string> log)
        {
            var res = new Material[Colors.Length];
            for (int i = 0; i < Colors.Length; i++)
            {
                string tp = $"{PixelAssetUtil.TextureFolder}/{Colors[i].tex}.png";
                AssetDatabase.ImportAsset(tp);
                var ti = AssetImporter.GetAtPath(tp) as TextureImporter; if (ti == null) throw new System.Exception("絵がない：" + tp);
                if (ti.maxTextureSize < 8192) { ti.maxTextureSize = 8192; ti.SaveAndReimport(); }
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(tp);
                if (tex.width != 5120 || tex.height != 128) throw new System.Exception($"走りの絵の大きさが 5120×128 でない：{tp} {tex.width}×{tex.height}");
                var m = PixelAssetUtil.EnsureCutoutMaterial(Colors[i].mat, Colors[i].tex + ".png", 0.1f, PixelTextureImporter.CardAlphaCutoff);
                P3Material(m); res[i] = m;
                log.Add($"{Colors[i].tex}：{tex.width}×{tex.height}・{ti.filterMode}・ミップ {ti.mipmapEnabled}（{ti.mipMapBias}）・圧縮 {ti.textureCompression}・材質 {m.name}");
            }
            return res;
        }

        /// <summary>P3 の材質（Sample4Runner・PersonLightingSetup と同じ作り）。</summary>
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

        static string RegisterP3(Material[] mats)
        {
            var plm = Object.FindFirstObjectByType<PersonLightingMode>(); if (plm == null) return "人物の光の設定（PersonLightingMode）がない";
            var from = plm.p3From.ToList(); var to = plm.p3To.ToList(); int add = 0;
            foreach (var src in mats)
            {
                var p3 = AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/{src.name}{PersonLightingSetup.Suffix}.mat");
                if (p3 == null || from.Contains(src)) continue; from.Add(src); to.Add(p3); add++;
            }
            plm.p3From = from.ToArray(); plm.p3To = to.ToArray(); EditorUtility.SetDirty(plm); plm.Apply();
            return $"人物の光：{plm.mode}（下限 {plm.floor}）、P3 の材質 {plm.p3To.Length}（足した {add}）";
        }

        // ================= 走る人を置く =================
        static PersonBillboard Board(Transform parent, string name, Material m)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false);
            var pb = go.AddComponent<PersonBillboard>();
            pb.material = m; pb.cells = Frames * 4; pb.cellSize = 0.5f; pb.cellIndex = new Vector4(0, Frames, 2 * Frames, 3 * Frames); pb.sitting = false;
            pb.castShadows = UnityEngine.Rendering.ShadowCastingMode.On;
            return pb;
        }

        static PracticeRunners NewRunners(Transform parent, string name)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false);
            var pr = go.AddComponent<PracticeRunners>();
            pr.center = C; pr.halfStraight = H; pr.y = Dan2Ground5.YTrack; pr.loopR = LoopR; pr.shuttleR = ShuttleR; pr.shuttleX0 = ShuttleX0; pr.shuttleX1 = ShuttleX1;
            pr.accelM = SprintAccelM; pr.decelM = SprintDecelM; pr.sprintWait = SprintWaitSeconds; pr.strideM = StrideM; pr.frames = Frames; pr.previewTime = 0f;
            pr.sprintHalf = Sprint.Max(s => pr.SprintLeg(s.speed)) + SprintRestSeconds; // 遅いほうの人の走る時間＋休み
            return pr;
        }

        public static string PlaceRunners(Transform root, Material[] mats)
        {
            var log = new List<string>();
            var pr = NewRunners(root, RunName); var list = new List<PracticeRunners.Runner>();
            for (int i = 0; i < Group.Length; i++)
            {
                var g = Group[i];
                var pb = Board(pr.transform, $"集団走 {i + 1}（{(g.lateral < 0 ? 1 : 2)}レーン・{Colors[g.color].label}）", mats[g.color]);
                list.Add(new PracticeRunners.Runner { board = pb, path = 0, along = GroupStartM + g.along, lateral = g.lateral, speed = GroupSpeed, phase0 = g.phase });
            }
            for (int i = 0; i < Sprint.Length; i++)
            {
                // 進んだ距離は、時刻 0（東の端で休んでいる）で 0。東の端で止まるときの位相＝phase0、西の端＝phase0＋0.5（片道 17.5周期）
                var j = Sprint[i];
                var pb = Board(pr.transform, $"スプリント {i + 1}（{(j.lateral < 0 ? 3 : 4)}レーン・{Colors[j.color].label}・{j.speed:F1} m/秒）", mats[j.color]);
                list.Add(new PracticeRunners.Runner { board = pb, path = 1, along = 0f, lateral = j.lateral, speed = j.speed, phase0 = j.stop });
            }
            pr.runners = list.ToArray(); pr.Pose(0f); EditorUtility.SetDirty(pr);
            // 重さを測る用（始めは消す）
            var ex = NewRunners(root, RunExtraName); var el = new List<PracticeRunners.Runner>(); float half = pr.LoopLength(LoopR) / U * 0.5f;
            for (int i = 0; i < Extra.Length; i++)
            {
                var e = Extra[i]; var pb = Board(ex.transform, $"重さ用 {i + 1}", mats[e.color]);
                el.Add(new PracticeRunners.Runner { board = pb, path = 0, along = GroupStartM + half + e.along, lateral = e.lateral, speed = GroupSpeed, phase0 = e.phase });
            }
            ex.runners = el.ToArray(); ex.Pose(0f); ex.gameObject.SetActive(false); EditorUtility.SetDirty(ex);
            float cycG = StrideM / GroupSpeed;
            var sp = string.Join("・", Sprint.Select(s => $"{s.speed:F1} m/秒（1周期 {StrideM / s.speed:F3}秒・1コマ {StrideM / s.speed / Frames * 1000f:F1}ms・片道 {pr.SprintLeg(s.speed):F2}秒・休み {pr.SprintRest(s.speed):F2}秒）"));
            log.Add($"走る人 {list.Count}（集団走 {Group.Length}：1・2レーン {GroupSpeed} m/秒、1周期 {cycG:F3}秒・1コマ {cycG / Frames * 1000f:F0}ms／スプリント {Sprint.Length}：向こう正面の 3・4レーン、止まる所の間 {ShuttleM:F2}m、加速 {SprintAccelM}m・減速 {SprintDecelM}m、{sp}、1往復 {2f * pr.sprintHalf:F2}秒）。" +
                    $"1周期で進む距離 {StrideM}m。周回の基準の線 半径 {LoopR / U:F2}m・1周 {pr.LoopLength(LoopR) / U:F1}m（{pr.LoopLength(LoopR) / U / GroupSpeed:F1}秒）。重さ用 {el.Count}（消してある）");
            return string.Join("\n", log);
        }

        // ================= C：練習の小物（Blender のスクリプト Pipeline/blender/practice/practice_props.py の出力） =================
        public const string ModelDir = PixelAssetUtil.ModelFolder + "/Seaside2/Practice";
        public const string TexDir = PixelAssetUtil.TextureFolder + "/Seaside2/Practice";
        public const string Atlas = "practiceprops_atlas_blender525.png", Mat = "M_Sea2_PracticeProps";
        public const float Scale = 0.25f;
        public static readonly (string obj, string prefab, string label)[] Props =
        {
            ("Cone", "Sea2_PracticeCone", "コーン"), ("Hurdle", "Sea2_PracticeHurdle", "ハードル（立てた向き）"), ("StartBlock", "Sea2_PracticeStartBlock", "スターティングブロック"),
            ("BottleCrate", "Sea2_PracticeBottleCrate", "ボトルのかご（ボトル 6本）"), ("MiniHurdle", "Sea2_PracticeMiniHurdle", "ミニハードル"), ("Jacket", "Sea2_PracticeJacket", "たたんだ上着"),
        };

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
            if (!File.Exists($"{TexDir}/{Atlas}")) return $"練習の小物：絵がない（{TexDir}）";
            var atlas = ImportTex($"{TexDir}/{Atlas}");
            PixelDensitySettings.Set(atlas, 256); AssetDatabase.SaveAssetIfDirty(PixelDensitySettings.Load()); // 1m＝64ドット＝256ドット/マス
            var mat = EnsureMat(Mat, atlas, 0.15f); AssetDatabase.SaveAssets();
            foreach (var (obj, pf, label) in Props)
            {
                var mesh = ImportObj($"{ModelDir}/{obj}.obj"); if (mesh == null) { log.Add($"{obj}：OBJ が読めない"); continue; }
                PixelAssetUtil.SavePrefab($"{PixelAssetUtil.PrefabFolder}/{pf}.prefab", mesh, new[] { mat }, r => r.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.On);
                var b = mesh.bounds; log.Add($"{label}（{pf}：三角形 {mesh.triangles.Length / 3}、外形 {b.size.x / Scale:F3}×{b.size.z / Scale:F3}×高さ {b.size.y / Scale:F3}m、下の端 {b.min.y / Scale:F4}m）");
            }
            return "練習の小物：" + string.Join("・", log);
        }

        // ================= C：立つ人と、小物の場所（走路の中心から m。x 東・z 北。向き＝度。0＝北） =================
        public static Vector2 W(float xm, float zm) => new Vector2(C.x + xm * U, C.y + zm * U);
        static float Lc(int lane) => Dan2Stadium.InnerR / U + (lane - 0.5f) * Dan2Stadium.Lane / U;   // レーンのまん中の半径（m）
        static float RInfM => Dan2Ground5.RInf / U;                                                 // 芝・舗装の縁（排水のふたの内）
        static float FinishXM => Dan2Stadium.HalfS / U;
        public static float SprintEndXM => ShuttleM * 0.5f + 0.5f;                                  // スプリントの始まりと終わりのコーン（止まる所の 0.5m 先）

        /// <summary>★立つ人（今ある確かめ用の 4人を動かす：src＝プレハブの名前。add＝新しく置く町の人物）。</summary>
        public static readonly (string role, string prefab, bool reuse, float x, float z, float yaw)[] People =
        {
            ("時計を持つ顧問（フィニッシュの線の内側・周回板の近く。走ってくる集団のほう）", "Person_Man_A", true, 40.30f, -35.20f, 263f),
            ("記録の係（本部テントの机の西の端。走路のほう）", "Person_Man_B", true, 47.85f, -44.30f, 0f),
            ("待つ選手 1（待機所のテントの前）", "Person_Woman_A", true, 80.30f, 28.40f, 250f),
            ("待つ選手 2（待機所のテントの前）", "Person_Child_A", true, 80.55f, 30.10f, 205f),
            ("待つ選手 3（待機所のテントの前）", "Person_Woman_B", false, 80.15f, 31.70f, 300f),
            ("高跳びを待つ選手（助走面の始まりのあたり。マットのほう）", "Person_Man_C", false, 45.50f, -6.00f, 61f),
            ("見ている人 1（スタンドの前の横の通路。入口 +16 の西）", "Person_Elder_A", false, 14.80f, -44.00f, 355f),
            ("見ている人 2（スタンドの前の横の通路。入口 +16 の東）", "Person_Woman_C", false, 17.40f, -44.20f, 10f),
        };

        /// <summary>★小物の場所（prefab の番号 → Props）。</summary>
        public static List<(string label, int prefab, float x, float z, float yaw)> PropSpots()
        {
            var l = new List<(string, int, float, float, float)>();
            float rc = RInfM - 0.35f; // コーン：排水のふたの内の縁から 0.35m 内（舗装の上）
            float a = 8f * Mathf.Deg2Rad;
            l.Add(("コーン（東の曲走路の入口。フィニッシュの先 8°）", 0, FinishXM + rc * Mathf.Sin(a), -rc * Mathf.Cos(a), 0f));
            l.Add(("コーン（東の曲走路の出口）", 0, FinishXM + 0.4f, rc, 0f));
            l.Add(("コーン（西の曲走路の入口）", 0, -FinishXM - 0.4f, rc, 0f));
            l.Add(("コーン（西の曲走路の出口）", 0, -FinishXM - 0.4f, -rc, 0f));
            float zo = Dan2Stadium.InnerR / U + 4f * Dan2Stadium.Lane / U + 0.25f, z23 = Dan2Stadium.InnerR / U + 2f * Dan2Stadium.Lane / U;
            foreach (var sx in new[] { -1f, 1f })
            {
                string side = sx < 0 ? "西" : "東";
                l.Add(($"コーン（スプリントの始まりと終わり・{side}。4レーンの外のゆとり）", 0, sx * SprintEndXM, zo, 0f));
                l.Add(($"コーン（スプリントの始まりと終わり・{side}。2・3レーンの境の線）", 0, sx * SprintEndXM, z23, 0f));
            }
            float zl4 = -Lc(4);
            foreach (var (x, i) in new[] { -14f, -5.5f, 3f, 11.5f }.Select((x, i) => (x, i))) l.Add(($"ハードル {i + 1}（ホームの直線の 4レーン。間 8.5m）", 1, x, zl4, 90f));
            l.Add(("スターティングブロック（100m のスタートの線の 3レーン）", 2, FinishXM - 100f - 0.05f - 0.45f, -Lc(3), 90f));
            l.Add(("ボトルのかご（顧問の足もとの近く）", 3, 40.85f, -35.55f, 0f));
            foreach (var (x, i) in new[] { -39.5f, -38.5f, -37.5f, -36.5f, -35.5f }.Select((x, i) => (x, i))) l.Add(($"ミニハードル {i + 1}（芝の長方形の南西の角の近く。間 1.0m）", 4, x, -33.0f, 90f));
            l.Add(("たたんだ上着（スタンドの前の通路の北の縁の外）", 5, 19.80f, -43.13f, 10f));
            l.Add(("たたんだ上着（待機所のテントの中の前の端）", 5, 81.70f, 29.40f, 80f));
            return l;
        }
        /// <summary>今ある待機所のバッグ（同じ形を使う）。</summary>
        public static readonly (string label, string prefab, float x, float z, float yaw)[] Bags =
        {
            ("スポーツバッグ（赤。スタンドの前の通路の北の縁の外）", "Sea2_WaitBagB", 19.20f, -43.13f, 0f),
            ("スポーツバッグ（紺。待機所のテントの中の前の端）", "Sea2_WaitBagA", 81.70f, 28.20f, 90f),
        };

        /// <summary>面の高さ（xz の真下の、見える面のうち、地形の高さ＋0.5m より低い、いちばん高い面）。物・人物の足もとに使う。skip の下の物は数えない。</summary>
        public static float SurfaceAt(UnityEngine.SceneManagement.Scene scene, float x, float z, Transform skip = null)
        {
            float best = float.NegativeInfinity, ceil = SeasidePlan.Hg(x, z) + 0.5f * U;
            foreach (var r in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<MeshRenderer>(false)))
            {
                if (!r.enabled || (skip != null && r.transform.IsChildOf(skip))) continue;
                if ((r.gameObject.hideFlags & HideFlags.DontSave) != 0) continue; // 芝の草の板の区画など
                var b = r.bounds; if (x < b.min.x || x > b.max.x || z < b.min.z || z > b.max.z || b.min.y > ceil) continue;
                var mf = r.GetComponent<MeshFilter>(); if (mf == null || mf.sharedMesh == null || !mf.sharedMesh.isReadable) continue;
                var m = mf.sharedMesh; var v = m.vertices; var t = m.triangles; var mx = r.transform.localToWorldMatrix;
                for (int i = 0; i < t.Length; i += 3)
                {
                    var p0 = mx.MultiplyPoint3x4(v[t[i]]); var p1 = mx.MultiplyPoint3x4(v[t[i + 1]]); var p2 = mx.MultiplyPoint3x4(v[t[i + 2]]);
                    if (x < Mathf.Min(p0.x, Mathf.Min(p1.x, p2.x)) - 1e-6f || x > Mathf.Max(p0.x, Mathf.Max(p1.x, p2.x)) + 1e-6f || z < Mathf.Min(p0.z, Mathf.Min(p1.z, p2.z)) - 1e-6f || z > Mathf.Max(p0.z, Mathf.Max(p1.z, p2.z)) + 1e-6f) continue;
                    float d = (p1.z - p2.z) * (p0.x - p2.x) + (p2.x - p1.x) * (p0.z - p2.z); if (Mathf.Abs(d) < 1e-12f) continue;
                    float l1 = ((p1.z - p2.z) * (x - p2.x) + (p2.x - p1.x) * (z - p2.z)) / d, l2 = ((p2.z - p0.z) * (x - p2.x) + (p0.x - p2.x) * (z - p2.z)) / d, l3 = 1 - l1 - l2;
                    if (l1 < -1e-5f || l2 < -1e-5f || l3 < -1e-5f) continue;
                    var n = Vector3.Cross(p1 - p0, p2 - p0); if (Mathf.Abs(n.normalized.y) < 0.5f) continue; // 立てた面（壁）は除く
                    float y = l1 * p0.y + l2 * p1.y + l3 * p2.y; if (y <= ceil && y > best) best = y;
                }
            }
            return float.IsNegativeInfinity(best) ? SeasidePlan.Hg(x, z) : best;
        }

        static Transform PersonsRoot(List<Transform> all) => all.FirstOrDefault(t => t.name == "競技場の人物（確かめ用）");

        public static (List<GameObject> moved, GameObject oldBlock, string log) PlacePeopleAndProps(UnityEngine.SceneManagement.Scene scene, Transform root, List<Transform> all)
        {
            var log = new List<string>(); var moved = new List<GameObject>();
            var standRoot = new GameObject(StandName); standRoot.transform.SetParent(root, false);
            var propsRoot = new GameObject(PropsName); propsRoot.transform.SetParent(root, false);
            // 今ある確かめ用の 4人（プレハブの名前で見分ける）
            var pr = PersonsRoot(all); var exist = new Dictionary<string, Transform>();
            if (pr != null) foreach (Transform t in pr) { var src = PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject); if (src != null) exist[src.name] = t; }
            var tg = Object.FindFirstObjectByType<StadiumFinishToggle>();
            // 今ある、3レーンのスターティングブロック（段2の C# の物）：高さを測る前に隠す（2026-12-24：出たままだと、新しいブロックが、その上〔4cm〕に乗る）
            var zl3 = W(0f, -Lc(3)).y;
            var oldBlock = all.Where(t => t != null && t.name == "スターティングブロック" && Mathf.Abs(t.position.z - zl3) < 0.05f).Select(t => t.gameObject).FirstOrDefault(); if (oldBlock != null) oldBlock.SetActive(false);
            foreach (var p in People)
            {
                var q = W(p.x, p.z); Transform t;
                if (p.reuse)
                {
                    if (!exist.TryGetValue(p.prefab, out t)) { log.Add($"{p.role}：今ある {p.prefab} がない"); continue; }
                    moved.Add(t.gameObject); t.gameObject.SetActive(true);
                }
                else
                {
                    var src = AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/{p.prefab}.prefab"); if (src == null) { log.Add($"{p.role}：{p.prefab} がない"); continue; }
                    t = ((GameObject)PrefabUtility.InstantiatePrefab(src, standRoot.transform)).transform;
                }
                t.name = "人物（競技場。" + p.role.Split('（')[0] + "）";
                float y = SurfaceAt(scene, q.x, q.y, root);
                t.SetPositionAndRotation(new Vector3(q.x, y, q.y), Quaternion.Euler(0f, p.yaw, 0f));
                if (p.prefab == Dan2Finish.PersonSource && tg != null && tg.person == t) { tg.personOnPosition = t.position; tg.personOnRotation = t.rotation; EditorUtility.SetDirty(tg); }
                log.Add($"{p.role}：{p.prefab}{(p.reuse ? "（今ある人を動かした）" : "（足した）")} ({p.x:F2}, {p.z:F2})・向き {p.yaw:F0}°・足もと 面＋{(y - SurfaceAt(scene, q.x, q.y, root)) / U * 1000f:F1}mm");
            }
            // 小物
            var spots = PropSpots(); int n = 0;
            foreach (var s in spots)
            {
                var src = AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/{Props[s.prefab].prefab}.prefab"); if (src == null) { log.Add(Props[s.prefab].prefab + " がない"); continue; }
                var g = (GameObject)PrefabUtility.InstantiatePrefab(src, propsRoot.transform); g.name = s.label;
                var q = W(s.x, s.z); g.transform.SetPositionAndRotation(new Vector3(q.x, SurfaceAt(scene, q.x, q.y, root), q.y), Quaternion.Euler(0f, s.yaw, 0f)); n++;
            }
            foreach (var b in Bags)
            {
                var src = AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/{b.prefab}.prefab"); if (src == null) { log.Add(b.prefab + " がない"); continue; }
                var g = (GameObject)PrefabUtility.InstantiatePrefab(src, propsRoot.transform); g.name = b.label;
                var q = W(b.x, b.z); g.transform.SetPositionAndRotation(new Vector3(q.x, SurfaceAt(scene, q.x, q.y, root), q.y), Quaternion.Euler(0f, b.yaw, 0f)); n++;
            }
            log.Add($"小物 {n}（コーン {spots.Count(s => s.prefab == 0)}・ハードル {spots.Count(s => s.prefab == 1)}・ブロック {spots.Count(s => s.prefab == 2)}・かご {spots.Count(s => s.prefab == 3)}・ミニハードル {spots.Count(s => s.prefab == 4)}・上着 {spots.Count(s => s.prefab == 5)}・バッグ {Bags.Length}）");
            // 今ある 3レーンのブロックは、練習の風景を出す間は消す（同じ場所に新しい物を置くため）
            log.Add(oldBlock != null ? "今ある 3レーンのスターティングブロック：練習の風景を出す間は消す（キー ^ で消すと、戻る）" : "今ある 3レーンのスターティングブロック：見つからない");
            if (pr != null) foreach (Transform t in pr) if (!moved.Contains(t.gameObject)) log.Add($"確かめ用の人物のうち、使わなかった人：{t.name}");
            return (moved, oldBlock, string.Join("\n", log));
        }

        // ================= C-3：撮る位置の候補 3つ（F9 → N） =================
        public const string View1 = "（N）競技場：練習の風景 A スタンドの席から、集団がホームの直線を走ってくる（その6）";
        public const string View2 = "（N）競技場：練習の風景 B フィニッシュの内側、顧問の後ろの目線（その6）";
        public const string View3 = "（N）競技場：練習の風景 C 東の外、待機所ごしに走路を見る（その6）";
        static LookView Eye(string name, Vector2 eyeM, float eyeH, Vector2 aimM, float aimH, float fov)
        {
            var e = W(eyeM.x, eyeM.y); var a = W(aimM.x, aimM.y);
            var ep = new Vector3(e.x, SeasidePlan.Hg(e.x, e.y) + eyeH * U, e.y); var ap = new Vector3(a.x, Dan2Ground5.YTrack + aimH * U, a.y);
            var d = ap - ep; float yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, pitch = -Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg;
            return new LookView { name = name, focus = ap, yaw = yaw, pitch = pitch, distance = d.magnitude, fov = fov };
        }
        /// <summary>★A：スタンドの 4段目あたり（目の高さ 地面から 2.9m）・入口 +16 の西から、西南西のホームの直線を見る。B：顧問の 2.5m 後ろ（東北東）で 0.8m 北・目の高さ 1.5m から、周回板ごしにホームの直線を西へ（1回目は真後ろ 1.5m で、顧問の板が集団を隠した）。C：待機のテントの北東 4m・目の高さ 1.6m から、待つ選手とテントごしに、東の曲走路を南西へ（1回目はテントの中から撮る形で、屋根が画面の上を占めた）。</summary>
        public static LookView[] Views => new[]
        {
            Eye(View1, new Vector2(12.0f, -47.2f), 2.9f, new Vector2(-6.0f, -37.8f), 0.9f, 40f),
            Eye(View2, new Vector2(42.7f, -34.1f), 1.5f, new Vector2(22.0f, -37.4f), 0.9f, 40f),
            Eye(View3, new Vector2(86.0f, 36.5f), 1.6f, new Vector2(66.0f, 18.0f), 0.5f, 45f),
        };
        /// <summary>★撮る時刻（秒。集団が画面に入る時刻）：A 集団が x −9m、B x 27m、C 東の曲走路の出口へ向かう所。スプリントの 2人は、その時刻の所。</summary>
        public static readonly float[] ViewTimes = { 2.4f, 9.6f, 27.0f };

        public static string AddViews()
        {
            var views = Object.FindFirstObjectByType<NewTownViews>(); if (views == null) return "位置の切り替え：なし";
            var list = views.views.Where(x => x.name != View1 && x.name != View2 && x.name != View3).ToList(); int at = list.Count;
            list.AddRange(Views);
            views.views = list.ToArray(); System.Array.Resize(ref views.targets, views.views.Length);
            var dd = views.defaultDof.Take(views.views.Length).ToList(); while (dd.Count < views.views.Length) dd.Add(PersonDof.なし); views.defaultDof = dd.ToArray();
            EditorUtility.SetDirty(views); return $"位置の切り替え：{at + 1}〜{at + 3}番目 練習の風景 A・B・C（全部で {views.views.Length}）";
        }

        // ================= 点検 =================
        /// <summary>走路の中心の線（楕円）からの半径（マス）。</summary>
        public static float OvalR(Vector2 q) => OvalR(q, false);
        /// <summary>chute：南の直線の西の延長（100m・110m のスタートの所）を、直線として見る（小物の点検。走る人は延長を走らない）。</summary>
        public static float OvalR(Vector2 q, bool chute)
        {
            float dx = q.x - C.x; if (Mathf.Abs(dx) <= H) return Mathf.Abs(q.y - C.y);
            if (chute && q.y < C.y && dx < 0f && dx >= -H - Dan2Stadium.Chute) return Mathf.Abs(q.y - C.y); // 南の直線の西の延長（100m・110m のスタート）
            return Vector2.Distance(q, new Vector2(C.x + Mathf.Sign(dx) * H, C.y));
        }
        public const float BodyR = 0.25f; // ★人の足もとの半径（m。重なりを見る）

        static bool CircleRect(Vector2 c, float r, Rect b) { float x = Mathf.Clamp(c.x, b.xMin, b.xMax), y = Mathf.Clamp(c.y, b.yMin, b.yMax); return (new Vector2(x, y) - c).sqrMagnitude < r * r; }
        static Rect XZ(Bounds b) => Rect.MinMaxRect(b.min.x, b.min.z, b.max.x, b.max.z);

        /// <summary>
        /// その6 の点検：①走る道すじがレーンの中（足もと ± 0.25m がレーンの線の内。2往復・2周を 0.05秒ごと）②走る人どうしの重なり（足もとの間 0.5m 未満）
        /// ③走る人と、立つ人・小物・フィニッシュ一式・タイマー・高跳び・スターティングブロックの重なり ④立つ人と、まわりの物（机・椅子・バッグなど。3m より大きい物を除く）の重なり
        /// ⑤小物が、走路の外の帯 1.0m・縁石と排水のふた・人の道の帯・スタンドの前の通路の上 ⑥小物と人物（立つ人・走る人）の足もとと、面の差（1mm より大きい）。
        /// </summary>
        public static void Rows(UnityEngine.SceneManagement.Scene scene, List<(string name, int n, string note)> rows)
        {
            var all = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToList();
            var root = all.FirstOrDefault(t => t.name == RootName);
            if (root == null) { rows.Add(("その6：練習の風景がない", 1, "")); return; }
            var pr = root.GetComponentsInChildren<PracticeRunners>(true).FirstOrDefault(x => x.name == RunName);
            var props = root.Find(PropsName); var stand = root.Find(StandName);
            if (pr == null || props == null || stand == null) { rows.Add(("その6：走る人・小物・立つ人のどれかがない", 1, "")); return; }
            var kv = root.GetComponentInChildren<KeyVersions>(true);
            var standers = stand.GetComponentsInChildren<PersonBillboard>(true).Select(p => p.transform).ToList();
            if (kv != null && kv.versions.Length > 0) standers.AddRange(kv.versions[0].show.Where(g => g != null && g.GetComponent<PersonBillboard>() != null).Select(g => g.transform));
            var propR = props.GetComponentsInChildren<Renderer>(true).ToList();
            float lap = pr.LoopLength(pr.loopR) / U / GroupSpeed, cyc = 2f * pr.sprintHalf, T = 2f * Mathf.Max(lap, cyc), dt = 0.05f;
            int steps = Mathf.Min(20000, Mathf.CeilToInt(T / dt)); // 数の上限
            var lanes = pr.runners.Select(r => { pr.Compute(r, 0f, out var p0, out _, out _); return Mathf.FloorToInt((OvalR(p0) - Dan2Stadium.InnerR) / Dan2Stadium.Lane); }).ToArray();
            // 走る人と重ならない物（足もとの長方形）
            var finish = all.FirstOrDefault(t => t.name.StartsWith("フィニッシュ一式")); var hj = all.FirstOrDefault(t => t.name.StartsWith("高跳びの一式"));
            var obst = new List<(string name, Rect r)>();
            foreach (var r in propR) obst.Add((r.name, XZ(r.bounds)));
            if (finish != null) foreach (var r in finish.GetComponentsInChildren<Renderer>(false)) obst.Add((r.name, XZ(r.bounds)));
            if (hj != null) foreach (var r in hj.GetComponentsInChildren<Renderer>(false)) obst.Add((r.name, XZ(r.bounds)));
            foreach (var t in all.Where(t => t.name == "スターティングブロック" && t.gameObject.activeInHierarchy)) foreach (var r in t.GetComponentsInChildren<Renderer>()) obst.Add(("スターティングブロック（段2）", XZ(r.bounds)));
            int outLane = 0, rr = 0, ro = 0; float minRR = float.MaxValue, minLaneMargin = float.MaxValue; var hit = new HashSet<string>();
            float bodyU = BodyR * U;
            var pos = new Vector2[pr.runners.Length];
            for (int k = 0; k <= steps; k++)
            {
                float t = k * dt;
                for (int i = 0; i < pr.runners.Length; i++)
                {
                    pr.Compute(pr.runners[i], t, out pos[i], out _, out _);
                    float r = OvalR(pos[i]), lo = Dan2Stadium.InnerR + lanes[i] * Dan2Stadium.Lane, hi = lo + Dan2Stadium.Lane;
                    float mg = Mathf.Min(r - lo, hi - r); minLaneMargin = Mathf.Min(minLaneMargin, mg); if (mg < bodyU) outLane++;
                    foreach (var o in obst) if (CircleRect(pos[i], bodyU, o.r)) { ro++; hit.Add(o.name); }
                    foreach (var s in standers) if ((new Vector2(s.position.x, s.position.z) - pos[i]).magnitude < 2f * bodyU) { ro++; hit.Add(s.name); }
                }
                for (int i = 0; i < pos.Length; i++) for (int j = i + 1; j < pos.Length; j++) { float d = (pos[i] - pos[j]).magnitude; minRR = Mathf.Min(minRR, d); if (d < 2f * bodyU) rr++; }
            }
            rows.Add(("その6：走る人の道すじが、レーンの中にない（足もと ±0.25m がレーンの線にかかる。0.05秒ごと）", outLane, $"走る人 {pr.runners.Length}・{steps + 1}時点（{T:F1}秒）。レーンの線までのいちばん近い所 {minLaneMargin / U:F3}m"));
            rows.Add(("その6：走る人どうしの重なり（足もとの間 0.5m 未満）", rr, $"いちばん近い所 {minRR / U:F3}m"));
            rows.Add(("その6：走る人と、立つ人・小物・フィニッシュ一式・タイマー・高跳び・スターティングブロックの重なり", ro, hit.Count == 0 ? $"相手の物 {obst.Count}・立つ人 {standers.Count}" : "重なった物：" + string.Join("・", hit)));
            SprintRow(pr, rows);
            // ④ 立つ人とまわりの物
            int so = 0; var shit = new List<string>();
            var near = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<MeshRenderer>(false)).Where(r => r.enabled && (r.gameObject.hideFlags & HideFlags.DontSave) == 0).ToList();
            foreach (var s in standers)
            {
                var c = new Vector2(s.position.x, s.position.z); float y = s.position.y;
                foreach (var r in near)
                {
                    var b = r.bounds; if (b.size.x > 3f * U || b.size.z > 3f * U) continue;           // 大きい物（地面・テント・スタンド）は除く
                    if (b.max.y < y + 0.02f * U || b.min.y > y + 1.8f * U) continue;                  // 足もとより下・頭より上
                    if (CircleRect(c, bodyU, XZ(b))) { so++; shit.Add($"{s.name}×{r.name}"); }
                }
            }
            rows.Add(("その6：立つ人と、まわりの物（机・椅子・バッグ・小物など）の重なり", so, so == 0 ? $"立つ人 {standers.Count}" : string.Join("・", shit.Take(6))));
            // ⑤ 小物の置き場所
            float bandIn = Dan2Stadium.ROut, bandOut = Dan2Stadium.ROut + 1.0f * U, edgeIn = Dan2Ground5.RInf, edgeOut = Dan2Stadium.RIn + Dan2Ground5.CurbW * U;
            var paths = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<MeshRenderer>(false)).Where(r => r.name.StartsWith("人の道")).ToList();
            var pathTris = new List<(Vector2 a, Vector2 b, Vector2 c)>();
            foreach (var r in paths) { var mf = r.GetComponent<MeshFilter>(); if (mf == null || mf.sharedMesh == null) continue; var v = mf.sharedMesh.vertices; var ix = mf.sharedMesh.triangles; var mx = r.transform.localToWorldMatrix;
                for (int i = 0; i < ix.Length; i += 3) { var a = mx.MultiplyPoint3x4(v[ix[i]]); var b = mx.MultiplyPoint3x4(v[ix[i + 1]]); var c = mx.MultiplyPoint3x4(v[ix[i + 2]]); pathTris.Add((new Vector2(a.x, a.z), new Vector2(b.x, b.z), new Vector2(c.x, c.z))); } }
            var aisle = Rect.MinMaxRect(C.x + (float)Dan2Stand.FullX0 * U, C.y - 44.88f * U, C.x + 38.06f * U, C.y - 43.38f * U);
            int band = 0, edge = 0, onPath = 0, inAisle = 0; var phit = new List<string>();
            foreach (var r in propR)
            {
                var b = XZ(r.bounds); var pts = new[] { b.min, b.max, new Vector2(b.xMin, b.yMax), new Vector2(b.xMax, b.yMin), b.center };
                float rmin = pts.Min(q => OvalR(q, true)), rmax = pts.Max(q => OvalR(q, true));
                if (rmax > bandIn && rmin < bandOut) { band++; phit.Add(r.name + "（外の帯）"); }
                if (rmax > edgeIn && rmin < edgeOut) { edge++; phit.Add(r.name + "（縁石・ふた）"); }
                if (b.Overlaps(aisle)) { inAisle++; phit.Add(r.name + "（スタンドの前の通路）"); }
                foreach (var (a, bb, c) in pathTris)
                {
                    var tb = Rect.MinMaxRect(Mathf.Min(a.x, Mathf.Min(bb.x, c.x)), Mathf.Min(a.y, Mathf.Min(bb.y, c.y)), Mathf.Max(a.x, Mathf.Max(bb.x, c.x)), Mathf.Max(a.y, Mathf.Max(bb.y, c.y)));
                    if (!tb.Overlaps(b)) continue;
                    if (pts.Any(q => InTri(q, a, bb, c)) || new[] { a, bb, c }.Any(q => b.Contains(q))) { onPath++; phit.Add(r.name + "（人の道）"); break; }
                }
            }
            rows.Add(("その6：小物が、走路の外の帯 1.0m・縁石と排水のふた・人の道の帯・スタンドの前の通路の上にある", band + edge + onPath + inAisle, phit.Count == 0 ? $"小物 {propR.Count}（人の道の三角形 {pathTris.Count}）" : string.Join("・", phit.Take(8))));
            // ⑥ 足もとと面の差
            int feet = 0; float maxD = 0f; var fhit = new List<string>();
            foreach (var t in props.Cast<Transform>())
            {
                var rs = t.GetComponentsInChildren<Renderer>(); if (rs.Length == 0) continue; var b = rs[0].bounds; foreach (var x in rs) b.Encapsulate(x.bounds);
                float s = SurfaceAt(scene, t.position.x, t.position.z, root), d = Mathf.Abs(b.min.y - s); maxD = Mathf.Max(maxD, d); if (d > 0.001f * U) { feet++; fhit.Add($"{t.name} {d / U * 1000f:F1}mm"); }
            }
            foreach (var s0 in standers) { float s = SurfaceAt(scene, s0.position.x, s0.position.z, root), d = Mathf.Abs(s0.position.y - s); maxD = Mathf.Max(maxD, d); if (d > 0.001f * U) { feet++; fhit.Add($"{s0.name} {d / U * 1000f:F1}mm"); } }
            int rs0 = 0;
            for (int k = 0; k < 40; k++) foreach (var r in pr.runners)
                {
                    pr.Compute(r, k * T / 40f, out var q, out _, out _); float s = SurfaceAt(scene, q.x, q.y, root), d = Mathf.Abs(pr.y - s); rs0++;
                    maxD = Mathf.Max(maxD, d); if (d > 0.001f * U) { feet++; fhit.Add($"{r.board.name} {d / U * 1000f:F1}mm"); }
                }
            rows.Add(("その6：小物・立つ人・走る人の足もとと、面の差（1mm より大きい）", feet, (fhit.Count == 0 ? "" : string.Join("・", fhit.Take(6)) + "。") + $"いちばん大きい差 {maxD / U * 1000f:F2}mm（小物 {props.childCount}・立つ人 {standers.Count}・走る人 {rs0}点）"));
        }
        /// <summary>
        /// その7 の点検：スプリントの 2人の動きを、位置（Compute）から 0.01秒ごとに測る（2往復）。いちばん速い所の速さ・加速と減速の距離・休み・休みのコマ・走り出す時刻。
        /// 数える物：休みのコマが地面に足が着いたコマ（4・9）でない／休みが 6〜8秒の外／加速が 8〜10m の外／減速が 10〜12m の外／2人の走り出す時刻の差が 0.02秒より大きい／遅いほうの速さが 8.5 m/秒でない。
        /// </summary>
        static void SprintRow(PracticeRunners pr, List<(string name, int n, string note)> rows)
        {
            var rs = pr.runners.Where(r => r.path == 1).ToList();
            if (rs.Count == 0) { rows.Add(("その7：スプリントの人がいない", 1, "")); return; }
            float dt = 0.01f, T = 4f * pr.sprintHalf; int steps = Mathf.Min(20000, Mathf.CeilToInt(T / dt)); // 数の上限
            int bad = 0; var notes = new List<string>(); var starts = new List<List<float>>();
            foreach (var r in rs)
            {
                float vmax = 0f, distM = 0f, legStartDist = 0f, accelEnd = float.NaN, decelStart = float.NaN, restStart = float.NaN;
                var acc = new List<float>(); var dec = new List<float>(); var rest = new List<float>(); var restFrames = new HashSet<int>(); var st = new List<float>();
                pr.Compute(r, 0f, out var p0, out _, out _); bool moving = false;
                // 1回目：いちばん速い所の速さ
                var sp = new float[steps]; var pp = p0;
                for (int k = 0; k < steps; k++) { pr.Compute(r, (k + 1) * dt, out var p1, out _, out _); sp[k] = (p1 - pp).magnitude / U / dt; pp = p1; vmax = Mathf.Max(vmax, sp[k]); }
                float vTop = vmax * 0.995f;
                for (int k = 0; k < steps; k++)
                {
                    float t = k * dt, v = sp[k];
                    if (!moving && v > 1e-4f)
                    {
                        moving = true; st.Add(t); legStartDist = distM; accelEnd = float.NaN; decelStart = float.NaN;
                        if (!float.IsNaN(restStart) && restStart > 0f) rest.Add(t - restStart);
                    }
                    if (moving && float.IsNaN(accelEnd) && v >= vTop) { accelEnd = distM; acc.Add(accelEnd - legStartDist); }
                    if (moving && v >= vTop) decelStart = distM + v * dt;
                    if (moving && v <= 1e-4f)
                    {
                        moving = false; restStart = t; if (!float.IsNaN(decelStart)) dec.Add(distM - decelStart);
                        pr.Compute(r, t + 0.5f, out _, out _, out float dRest); restFrames.Add(pr.FrameAt(dRest, r.phase0));
                    }
                    distM += v * dt;
                }
                pr.Compute(r, 0f, out _, out _, out float d0); restFrames.Add(pr.FrameAt(d0, r.phase0)); // 時刻 0（東の端で休む）のコマ
                bad += restFrames.Count(f => !PlantedFrames.Contains(f));
                bad += rest.Count(x => x < 6f - 0.02f || x > 8f + 0.02f);
                bad += acc.Count(x => x < 8f - 0.1f || x > 10f + 0.1f);
                bad += dec.Count(x => x < 10f - 0.1f || x > 12f + 0.1f);
                starts.Add(st);
                notes.Add($"{r.board.name}：いちばん速い所 {vmax:F2} m/秒（1コマ {pr.strideM / vmax / pr.frames * 1000f:F1}ms・1周期 {pr.strideM / vmax:F3}秒）・加速 {(acc.Count > 0 ? acc.Average() : 0f):F2}m・減速 {(dec.Count > 0 ? dec.Average() : 0f):F2}m・" +
                          $"片道 {pr.SprintLeg(r.speed):F2}秒・休み {(rest.Count > 0 ? string.Join("／", rest.Select(x => x.ToString("F2"))) : "—")}秒・休みのコマ {string.Join("・", restFrames.OrderBy(f => f))}・走り出し {st.Count}回");
            }
            float slow = rs.Min(r => r.speed); if (Mathf.Abs(slow - 8.5f) > 0.05f) bad++;
            float startGap = 0f; for (int i = 1; i < starts.Count; i++) for (int k = 0; k < Mathf.Min(starts[0].Count, starts[i].Count); k++) startGap = Mathf.Max(startGap, Mathf.Abs(starts[0][k] - starts[i][k]));
            if (startGap > 0.02f) bad++;
            rows.Add(("その7：スプリントの動き（休みのコマが足の着いたコマでない・休み 6〜8秒の外・加速 8〜10m の外・減速 10〜12m の外・走り出しの時刻の差・速さ 8.5 m/秒）", bad,
                      string.Join("。", notes) + $"。2人の走り出しの時刻の差 いちばん大きくて {startGap:F2}秒（0.01秒ごと・{steps}時点）"));
        }

        static bool InTri(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            float d1 = (p.x - b.x) * (a.y - b.y) - (a.x - b.x) * (p.y - b.y), d2 = (p.x - c.x) * (b.y - c.y) - (b.x - c.x) * (p.y - c.y), d3 = (p.x - a.x) * (c.y - a.y) - (c.x - a.x) * (p.y - a.y);
            bool neg = d1 < 0 || d2 < 0 || d3 < 0, pos = d1 > 0 || d2 > 0 || d3 > 0; return !(neg && pos);
        }

        // ================= メニュー =================
        [MenuItem("PixelCity/海辺の町（段2）/放課後の練習の風景（その6。今の SeasideTown に）")]
        static void Menu() { SeasideCompact.On = true; Debug.Log("[PixelCity] " + Apply()); }

        public static string Apply()
        {
            SeasideCompact.On = true; SeasidePlan.Prepare();
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != SeasideBuilder.ScenePath) scene = EditorSceneManager.OpenScene(SeasideBuilder.ScenePath, OpenSceneMode.Single);
            var r = Place(scene);
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
            return r;
        }

        public static string PlaceInChain(UnityEngine.SceneManagement.Scene scene) => Place(scene);

        public static string Place(UnityEngine.SceneManagement.Scene scene)
        {
            var log = new List<string>();
            var all = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToList();
            var stadium = all.FirstOrDefault(t => t.name == Dan2Stadium.RootName); if (stadium == null) return "その6：競技場がない";
            var old = stadium.Find(RootName); if (old != null) Object.DestroyImmediate(old.gameObject);
            var root = new GameObject(RootName); root.transform.SetParent(stadium, false);
            var mats = RunnerMaterials(log);
            log.Add(RegisterP3(mats));
            log.Add(PlaceRunners(root.transform, mats));
            log.Add(BuildPrefabs());
            all = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToList(); // 前の根を消したあとで読み直す
            var (moved, oldBlock, plog) = PlacePeopleAndProps(scene, root.transform, all);
            log.Add(plog);
            var kgo = new GameObject(KeyName); kgo.transform.SetParent(root.transform, false); var kv = kgo.AddComponent<KeyVersions>();
            kv.title = "放課後の練習の風景（その6）"; kv.key = UnityEngine.InputSystem.Key.Equals; kv.keyLabel = "^"; kv.labelRow = 102;
            var show = root.transform.Cast<Transform>().Where(t => t.gameObject != kgo && t.name != RunExtraName).Select(t => t.gameObject).Concat(moved).ToList();
            kv.versions = new[]
            {
                new KeyVersions.Version { label = "出す（走る人・立つ人・小物）", show = show.ToArray() },
                new KeyVersions.Version { label = "消す", show = oldBlock != null ? new[] { oldBlock } : new GameObject[0] },
            };
            kv.index = 0; kv.Apply(); EditorUtility.SetDirty(kv);
            log.Add(Dan2TurfBlades.Place(scene)); // 芝の上に置いた物（顧問・ボトルのかご・ミニハードル）を、芝の草の板が避ける
            log.Add(AddViews());
            return "その6：" + string.Join("\n", log);
        }
    }
}
