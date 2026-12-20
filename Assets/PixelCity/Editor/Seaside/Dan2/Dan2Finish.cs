using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using PixelCity.Behavior;
using PixelCity.LookTest;
using Object = UnityEngine.Object;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-18（指示：Phase 2 陸上競技場の雰囲気 その1 フィニッシュ一式）：海辺の町の競技場の、フィニッシュのまわりに足す物。
    /// - 周回板と鐘（1組）：フィニッシュの 3.5m 手前、1レーンの内側の縁から芝の側へ 1m。板の面は無地。めくり板の重なり（厚み）と上の金具、横に下げた金色の鐘を形で。
    ///   ★面は、走ってくる人（2レーンの、フィニッシュの 20m 手前）のほうへ向ける。
    /// - フィニッシュポスト（2本1組）：幅 0.08×厚 0.02×高 1.4m。フィニッシュの線の延長の上、走路の内と外の縁から ★0.35m（近い面まで。決まりは 0.30m 以上）。
    /// - 本部席（1か所）：5.4×3.6×高 3m のテント（柱 4本、無地の屋根の布。屋根の色は、スタンドの座席の青 ★）。中に長机 1.8×0.6×0.7m と椅子 3。
    ///   案の「フィニッシュの 8〜15m 手前」は、スタンド（東の端がフィニッシュの 9.8m 手前）と走路の間（2.9m）に入らないので、スタンドの東の端から ★1.2m あけた所へずらした。走路との間も 1.2m。
    /// - 人物：確かめ用の人物のうち、スタンドにいた1人（Person_Man_B）を、本部席の前（走路の外）へ動かし、走ってくる向き（西）へ向ける。
    /// - 寸法は m（1m＝0.25マス＝32ドット）。絵：Codex の原案 finish-sea2-codex-20261218.png（3×3 の見本の表）→ レシピ sea2_lap_plate など 9 → Art/Textures/Seaside2/（32×32、1個1色・4段）。
    /// - 出す・消す：キー 0（StadiumFinishToggle。根に付く）。消すと、人物もスタンドの元の位置に戻る。
    /// - 2026-12-19（その1b）：本部席は「本部テントの版」の親の下（Dan2HqTent。V0＝この本部席、V1〜V4。キー − で切り替え）。
    /// - 2026-12-19（その1c）：本部テントの始めの版を V4 に。電光のタイマーを足す（Dan2FinishTimer。表示はキー ^ で T1〜T3）。
    /// - 2026-12-19（その1d）：電光のタイマーを作り直した物（Dan2LedTimer。走路の内側、フィニッシュの線の延長の上。表示「00:00.00」）に替える。その1c のタイマーは置かない（ファイルは残す）。
    /// メニュー「PixelCity > 海辺の町（段2） > 競技場のフィニッシュ一式を置く（今の SeasideTown に）」。シーン全体の作り直し（段1b）でも、Dan2Place から置く。
    /// </summary>
    public static class Dan2Finish
    {
        const float U = 0.25f; // 1m（マス）
        public const string RootName = "フィニッシュ一式（競技場その1。2026-12-18）";
        public const string LapBoard = "Sea2_LapBoard", Post = "Sea2_FinishPost", Hq = "Sea2_HqTent";
        public static readonly string[] Prefabs = { LapBoard, Post, Hq };
        public const string PersonSource = "Person_Man_B";
        public const string ViewName = "（N）競技場：フィニッシュのまわり（その1）";

        // ---- 置き場の数字（m。★は自分で決めた値） ----
        public const float LapBefore = 3.5f, LapInside = 1.0f, LapAimBefore = 20f; // 周回板：フィニッシュの手前、内側の縁から芝の側へ、向ける先（2レーンの、フィニッシュの手前）
        public const float PostGap = 0.35f, PostW = 0.08f, PostT = 0.02f, PostH = 1.4f;   // ポスト：走路の縁から近い面まで
        public const float HqW = 5.4f, HqD = 3.6f, HqEave = 2.25f, HqRidge = 3.0f, HqPass = 1.2f; // 本部席：幅・奥行き・軒・棟・人の通る幅
        public const float TableW = 1.8f, TableD = 0.6f, TableH = 0.7f;

        public static bool Ready => Prefabs.All(p => AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/{p}.prefab") != null);

        public sealed class FM { public Material plate, edge, bell, tent, table, chair, pipe, post, black; }
        public static FM Mats() => new FM
        {
            plate = Dan2Buildings.L("LapPlate", "sea2_lap_plate", 0.15f), edge = Dan2Buildings.L("LapEdge", "sea2_lap_edge", 0.2f), bell = Dan2Buildings.L("Bell", "sea2_bell", 0.45f),
            tent = Dan2Buildings.L("TentCanvas", "sea2_tent", 0.05f), table = Dan2Buildings.L("TableTop", "sea2_tabletop", 0.25f), chair = Dan2Buildings.L("ChairSeat", "sea2_chair", 0.2f),
            pipe = Dan2Buildings.L("Pipe", "sea2_pipe", 0.4f), post = Dan2Buildings.L("PostWhite", "sea2_post", 0.15f), black = Dan2Buildings.L("BlackMetal", "sea2_blackmetal", 0.25f),
        };

        [MenuItem("PixelCity/海辺の町（段2）/競技場のフィニッシュ一式を置く（今の SeasideTown に）")]
        static void Menu() { SeasideCompact.On = true; Debug.Log("[PixelCity] " + Apply()); }

        /// <summary>プレハブを作り、SeasideTown の競技場に置いて、シーンを保存する（前に置いた物は、人物を元に戻してから消す）。</summary>
        public static string Apply()
        {
            SeasideCompact.On = true; SeasidePlan.Prepare();
            var log = new List<string> { BuildProps() };
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != SeasideBuilder.ScenePath) scene = EditorSceneManager.OpenScene(SeasideBuilder.ScenePath, OpenSceneMode.Single);
            var root = scene.GetRootGameObjects().First(g => g.name == SeasideBuilder.Root);
            var top = root.transform.Find("段2の設備（2026-12-11）"); if (top == null) return "段2の設備がない（段2を先に）";
            log.Add(Place(top));
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
            return string.Join("\n", log);
        }

        // ================= プレハブ =================
        public static string BuildProps()
        {
            var m = Mats(); string F = Dan2Buildings.Folder; var log = new List<string>();
            void P(string n, Dan2Kit k) { k.SavePrefab(n, F, null, true); var e = CornerC3.Edges(n); log.Add($"{n}（本体 {Tris(n, false)}・縁の線 {Tris(n, true)} 三角形）"); }
            P(LapBoard, LapBoardKit(m)); P(Post, PostKit(m)); P(Hq, HqKit(m));
            return "フィニッシュ一式のプレハブ：" + string.Join("、", log);
        }

        /// <summary>プレハブの三角形（本体＝根と子の形、縁の線は別）。</summary>
        public static int Tris(string prefab, bool edges)
        {
            var go = AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/{prefab}.prefab"); if (go == null) return -1;
            return go.GetComponentsInChildren<MeshFilter>(true).Where(f => f.sharedMesh != null && (f.gameObject.name == "縁の線") == edges).Sum(f => f.sharedMesh.triangles.Length / 3);
        }

        static Vector3 M(float x, float y, float z) => new Vector3(x, y, z) * U;
        static void B(Dan2Kit k, int s, float x0, float y0, float z0, float x1, float y1, float z1, BoxFaces f = BoxFaces.All) => k.Box(s, M(x0, y0, z0), M(x1, y1, z1), f);
        const BoxFaces NoBottom = BoxFaces.Sides | BoxFaces.Top;

        /// <summary>周回板と鐘（表＝−Z。原点は台の下の中心）。台 0.70×0.36、支柱 2本、黒い背板 0.76×0.48（高さ 1.12〜1.60）、めくり板の束 2つ（重なりの小口が、下と横に 5mm〜1.5cm 見える）、上の棒と輪の金具、横の腕に下げた鐘。</summary>
        static Dan2Kit LapBoardKit(FM m)
        {
            var k = new Dan2Kit(m.black, m.plate, m.edge, m.bell, m.pipe);
            B(k, 0, -0.35f, 0f, -0.18f, 0.35f, 0.05f, 0.18f, NoBottom);                                 // 台
            foreach (float x in new[] { -0.32f, 0.32f }) B(k, 0, x - 0.02f, 0.05f, -0.02f, x + 0.02f, 1.13f, 0.02f, BoxFaces.Sides | BoxFaces.Top); // 支柱
            B(k, 0, -0.38f, 1.12f, 0.01f, 0.38f, 1.60f, 0.03f);                                          // 背板
            foreach (var (x0, x1) in new[] { (-0.37f, -0.01f), (0.01f, 0.37f) })
            {
                B(k, 2, x0, 1.14f, -0.025f, x1, 1.58f, 0.01f, BoxFaces.All & ~BoxFaces.Back);            // 重なった板の小口（明るい灰色）
                B(k, 1, x0 + 0.005f, 1.155f, -0.031f, x1 - 0.005f, 1.575f, -0.025f, BoxFaces.All & ~BoxFaces.Back); // いちばん前の板（無地の面）
                foreach (float rx in new[] { x0 + 0.08f, x1 - 0.08f }) B(k, 4, rx - 0.012f, 1.555f, -0.04f, rx + 0.012f, 1.615f, 0.02f); // 輪の金具
            }
            B(k, 4, -0.39f, 1.585f, -0.05f, 0.39f, 1.605f, -0.035f);                                     // 上の棒
            // 鐘：左の支柱（−x）から横へ出した腕に、金色の鐘を下げる
            B(k, 0, -0.56f, 0.98f, -0.012f, -0.34f, 1.00f, 0.012f);                                     // 腕
            var bc = M(-0.49f, 0f, 0f);
            B(k, 3, -0.50f, 0.935f, -0.01f, -0.48f, 0.98f, 0.01f);                                       // 吊り手
            k.Frustum(3, bc, 0.06f * U, 0.032f * U, 0.835f * U, 0.935f * U, 10);                         // 鐘の胴（下 12cm・上 6.4cm・高さ 10cm）
            k.Disc(3, bc, 0.032f * U, 0.935f * U, 10);                                                   // 肩の面
            k.Disc(0, bc, 0.06f * U, 0.835f * U, 10, true);                                              // 口（下から見える内側は黒）
            B(k, 3, -0.497f, 0.80f, -0.007f, -0.483f, 0.835f, 0.007f);                                   // 舌
            return k;
        }

        /// <summary>フィニッシュポスト（表＝−Z＝走ってくる人の側。幅 0.08 は x、厚み 0.02 は z）。</summary>
        static Dan2Kit PostKit(FM m)
        {
            var k = new Dan2Kit(m.post);
            B(k, 0, -PostW * 0.5f, 0f, -PostT * 0.5f, PostW * 0.5f, PostH, PostT * 0.5f, NoBottom);
            return k;
        }

        /// <summary>本部席（表＝−Z＝走路の側。原点は床の中心）。柱 4本（角から 5cm 内）、軒の高さ 2.25m の梁、妻の垂木、切妻の屋根の布（棟 3.0m、厚み 1ドット）。長机は前寄り、椅子 3 は机の後ろで前を向く。</summary>
        static Dan2Kit HqKit(FM m)
        {
            var k = HqKitEmpty(m);
            HqTentPart(k); HqDeskPart(k);
            return k;
        }

        /// <summary>本部席の材質の並び（0 屋根の布、1 銀色のパイプ、2 机の天板、3 椅子の座面）。2026-12-19 その1b：テントと、机・椅子を分けて作れるようにした（HqKit の形は前と同じ）。</summary>
        public static Dan2Kit HqKitEmpty(FM m) => new Dan2Kit(m.tent, m.pipe, m.table, m.chair);

        /// <summary>本部席のテントの部分（柱 4本・梁・妻の垂木・屋根の布）。</summary>
        public static void HqTentPart(Dan2Kit k)
        {
            float hx = HqW * 0.5f, hz = HqD * 0.5f, px = hx - 0.05f, pz = hz - 0.05f, p = 0.02f;
            foreach (float x in new[] { -px, px }) foreach (float z in new[] { -pz, pz }) B(k, 1, x - p, 0f, z - p, x + p, HqEave, z + p, BoxFaces.Sides);       // 柱
            foreach (float z in new[] { -pz, pz }) B(k, 1, -px - p, HqEave - 0.04f, z - p, px + p, HqEave, z + p, BoxFaces.Sides | BoxFaces.Bottom);           // 軒の梁
            foreach (float x in new[] { -px, px }) B(k, 1, x - p, HqEave - 0.04f, -pz + p, x + p, HqEave, pz - p, BoxFaces.Sides | BoxFaces.Bottom);          // 妻の梁
            foreach (float x in new[] { -px, px }) foreach (float z in new[] { -pz, pz }) k.Beam(1, M(x, HqEave, z), M(x, HqRidge - 0.02f, 0f), 0.04f * U, 0.04f * U); // 妻の垂木
            k.Gable(0, 0, -hx * U, hx * U, -hz * U, hz * U, HqEave * U, HqRidge * U, 1f / 128f);         // 屋根の布（棟は x の向き）
        }

        /// <summary>本部席の机と椅子の部分（長机 1・椅子 3）。</summary>
        public static void HqDeskPart(Dan2Kit k)
        {
            // 長机（前寄り）
            float tz = -0.6f, th = 0.03f;
            B(k, 2, -TableW * 0.5f, TableH - th, tz - TableD * 0.5f, TableW * 0.5f, TableH, tz + TableD * 0.5f);
            foreach (float x in new[] { -TableW * 0.5f + 0.06f, TableW * 0.5f - 0.06f }) foreach (float z in new[] { tz - TableD * 0.5f + 0.06f, tz + TableD * 0.5f - 0.06f })
                    B(k, 1, x - 0.015f, 0f, z - 0.015f, x + 0.015f, TableH - th, z + 0.015f, BoxFaces.Sides);
            // 椅子 3（机の後ろ。前＝−Z を向く）
            foreach (float cx in new[] { -0.6f, 0f, 0.6f })
            {
                float cz = tz + 0.55f;
                B(k, 3, cx - 0.2f, 0.42f, cz - 0.2f, cx + 0.2f, 0.45f, cz + 0.2f);                       // 座面
                B(k, 3, cx - 0.2f, 0.66f, cz + 0.18f, cx + 0.2f, 0.90f, cz + 0.20f);                     // 背もたれ
                foreach (float x in new[] { cx - 0.18f, cx + 0.18f })
                {
                    B(k, 1, x - 0.01f, 0f, cz - 0.19f, x + 0.01f, 0.42f, cz - 0.17f, BoxFaces.Sides);       // 前の脚
                    B(k, 1, x - 0.01f, 0f, cz + 0.20f, x + 0.01f, 0.92f, cz + 0.22f, BoxFaces.Sides | BoxFaces.Top); // 後ろの脚（背もたれまで）
                }
            }
        }

        // ================= 置く =================
        public static Vector2 LapPos => new Vector2(Dan2Stadium.C.x + Dan2Stadium.HalfS - LapBefore * U, Dan2Stadium.C.y - Dan2Stadium.RIn + LapInside * U);
        public static float FinishX => Dan2Stadium.C.x + Dan2Stadium.HalfS;
        /// <summary>スタンドの東の端（屋根の端まで。Dan2Stadium の sx1＋0.1）。</summary>
        public static float StandEast => Dan2Stadium.C.x + 8f + 0.1f;
        /// <summary>★2026-12-20（その4b B-2）：本部テントの中心の x（m）。スタンドを東へ広げたので、フィニッシュの先（x 46.5〜51.9。フィニッシュの線の 4.3m 先、競技場の道・南の北への脚 x 42.9〜45.9 の東 0.6m）へ動かした。z は前と同じ。</summary>
        public const float HqXM = 49.2f;
        public static Vector2 HqPos => new Vector2(Dan2Stadium.C.x + HqXM * U, Dan2Stadium.C.y - Dan2Stadium.ROut - HqPass * U - HqD * U * 0.5f);
        /// <summary>位置の切り替え（N）の「フィニッシュのまわり」：俯角 22°・距離 6・画角 30°。2026-12-20（その4b）：本部テントを東へ動かしたので、注視点を東へ 5.9m（周回板・タイマー・フィニッシュの線・本部テントが入る）。</summary>
        public static LookView FinishView => new LookView { name = ViewName, focus = Dan2NorthLink.W(44.5, 1.2, -40.5), yaw = 125f, pitch = 22f, distance = 6f, fov = 30f };
        /// <summary>動かした人物の位置：本部席の前（走路との間の通路）の、西寄り（本部席の机からフィニッシュの線の延長を見る線に、かからない所）。</summary>
        public static Vector2 PersonPos => new Vector2(HqPos.x - 1.25f * U, Dan2Stadium.C.y - Dan2Stadium.ROut - 0.55f * U);

        public static string Place(Transform top)
        {
            if (!Ready) BuildProps();
            var c = Dan2Stadium.C; float y = Dan2Stadium.Y0; float fx = FinishX, zIn = c.y - Dan2Stadium.RIn, zOut = c.y - Dan2Stadium.ROut;
            var ppl = top.Find("競技場の人物（確かめ用）");
            Transform person = null;
            if (ppl != null) foreach (Transform t in ppl) { var src = PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject); if (src != null && src.name == PersonSource) person = t; }
            Vector3 offPos = person != null ? person.position : Vector3.zero; Quaternion offRot = person != null ? person.rotation : Quaternion.identity;
            var old = top.Find(RootName);
            if (old != null)
            {
                var ot = old.GetComponent<StadiumFinishToggle>(); if (ot != null && ot.person != null) { offPos = ot.personOffPosition; offRot = ot.personOffRotation; ot.person.SetPositionAndRotation(offPos, offRot); }
                Object.DestroyImmediate(old.gameObject);
            }
            var root = new GameObject(RootName); root.transform.SetParent(top, false);
            var added = new List<GameObject>();
            Transform Put(string pf, string label, Vector2 p, float yaw, float py)
            {
                var src = AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/{pf}.prefab");
                var g = (GameObject)PrefabUtility.InstantiatePrefab(src, root.transform); g.name = label;
                g.transform.SetPositionAndRotation(new Vector3(p.x, py, p.y), Quaternion.Euler(0, yaw, 0)); added.Add(g); return g.transform;
            }
            // 周回板と鐘（芝の面 y＋0.003 の上）。面は、2レーンの、フィニッシュの 20m 手前へ向ける
            var lap = LapPos; var aim = new Vector2(fx - LapAimBefore * U, c.y - (Dan2Stadium.InnerR + 1.5f * Dan2Stadium.Lane)); var f = (aim - lap).normalized;
            float lapYaw = Mathf.Atan2(-f.x, -f.y) * Mathf.Rad2Deg;
            Put(LapBoard, "周回板と鐘", lap, lapYaw, y + 0.003f);
            // フィニッシュポスト（表を走ってくる人＝西へ。yaw 90 で、幅 0.08 が線の延長の向き）
            float half = PostW * 0.5f * U, gap = PostGap * U;
            Put(Post, "フィニッシュポスト（内）", new Vector2(fx, zIn + gap + half), 90f, y + 0.003f);
            Put(Post, "フィニッシュポスト（外）", new Vector2(fx, zOut - gap - half), 90f, SeasidePlan.Hg(fx, zOut - gap - half));
            // 本部席（表＝走路の側＝北。yaw 180）
            var hq = HqPos; var hqT = Put(Hq, "本部席（テント・長机・椅子）", hq, 180f, SeasidePlan.Hg(hq.x, hq.y));
            // 出す・消す（キー 0）。人物は、本部席の前で、走ってくる向き（西）を向く
            var tg = root.AddComponent<StadiumFinishToggle>(); tg.added = added.ToArray(); tg.shown = true;
            string pmsg = "人物：見つからない（" + PersonSource + "）";
            if (person != null)
            {
                var pp = PersonPos; tg.person = person; tg.personOffPosition = offPos; tg.personOffRotation = offRot;
                tg.personOnPosition = new Vector3(pp.x, SeasidePlan.Hg(pp.x, pp.y), pp.y); tg.personOnRotation = Quaternion.Euler(0, 270f, 0);
                pmsg = $"人物：{PersonSource} をスタンド（{offPos.x:F2},{offPos.z:F2}）から本部席の前（{pp.x:F2},{pp.y:F2}。フィニッシュの {(fx - pp.x) / U:F1}m 手前、走路の縁から {(zOut - pp.y) / U:F1}m）へ。西を向く";
            }
            tg.Apply(); EditorUtility.SetDirty(tg);
            // 2026-12-19 その1b：本部テントの版（V0〜V4。キー −）。本部席を版の親の下へ移し、キー 0 は版の親ごと出す・消す
            string vmsg = Dan2HqTent.Place(root.transform, tg, hqT);
            // 2026-12-19 その1d：電光のタイマー（作り直した物。キー 0 で一式ごと出す・消す）。その1c のタイマー（Dan2FinishTimer）は置かない
            vmsg += "\n" + Dan2LedTimer.Place(root.transform, tg);
            // ★位置の切り替え（N）に、フィニッシュのまわりを1つ足す（報告の画像1と同じ：俯角 22°・距離 6・画角 30°。いつも最後に置くので、ほかの位置の番号は変わらない）
            var views = Object.FindFirstObjectByType<NewTownViews>();
            if (views != null)
            {
                var list = views.views.Where(x => x.name != ViewName).ToList();
                var later = list.Where(x => x.name == Dan2HighJump.ViewName).ToList(); list.RemoveAll(x => x.name == Dan2HighJump.ViewName); // 2026-12-19 その2：高跳びの近景は、いつもこの位置の次（F9 → N を8回＝フィニッシュのまわり、9回＝高跳び）
                list.Add(FinishView);
                list.AddRange(later);
                views.views = list.ToArray(); System.Array.Resize(ref views.targets, views.views.Length);
                var dd = views.defaultDof.Take(views.views.Length).ToList(); while (dd.Count < views.views.Length) dd.Add(PersonDof.なし); views.defaultDof = dd.ToArray();
                EditorUtility.SetDirty(views);
            }
            return $"フィニッシュ一式：周回板（フィニッシュの {LapBefore}m 手前・内側の縁から {LapInside}m・向き {lapYaw:F1}°）、ポスト 2（走路の縁から {PostGap}m）、本部席（中心 {hq.x:F3},{hq.y:F3}。フィニッシュの {(fx - hq.x) / U:F1}m 手前）。{pmsg}\n{vmsg}";
        }
    }
}
