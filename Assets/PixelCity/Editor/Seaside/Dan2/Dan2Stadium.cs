using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using PixelCity.Behavior;
using Object = UnityEngine.Object;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-11（指示：海辺の町 段2 塊B）：陸上競技場（実寸の 400m・4レーン）。敷地 S03、走路の中心 S04（長い向きは東西）。
    /// - 走路：内側の半径 36.50m、直線 84.39m、レーン 1.22m（白線 5cm を含む）。1レーンの、内側の線から 0.30m 外で 400m。
    ///   ホームストレート＝南の直線（西から東へ走る。反時計回り）。フィニッシュは南の直線の東の端。100m・110m のための延長（西へ 6.6マス＝26m）。
    /// - 線：レーンの線、フィニッシュ、100m・110m のスタート、200m（西の曲走路で階段式）、400m（東の曲走路で階段式）、800m（同、1つ目の曲走路の分）、レーンの番号（線で描いた 1〜4）。
    ///   ★リレーの印は省いた。線は、走路の形に沿った帯のメッシュ（なめらか）。
    ///   2026-12-19（陸上競技場その2c。本人の決定「1500m のスタートの線を足す」）：1500m のスタートの線（全部のレーンを横切る白い弧。Start1500Line）。
    /// - フィールド：刈り目の縞の芝、西の半円に走幅跳の助走路と砂場、東の半円に高跳びのマット（★1つずつ）。
    ///   2026-12-19（その2c。本人の決定「走幅跳は、走路の外へ出す」）：走幅跳は、北の直線（スタンドのない側）の外に、走路と平行に置く（LjZ・LjPitX）。
    ///   2026-12-19（陸上競技場その2b。本人の決定）：2つの半円（1レーンの内側の縁の内側）は、ぜんぶ走路と同じ舗装。芝は、2本の直線の間の長方形だけ（境目はまっすぐな線）。
    ///   ★東の境目は、半円の始まり（フィニッシュの線）から西へ TurfCutEast（1.0m）ずらした（タイマーと内側のポストを、ぜんぶ舗装の上に載せるため）。
    ///   ★舗装の高さは、芝の面と同じ（地面＋0.003マス。走路の面より 4mm 低い。境目は、今までの芝と走路の境目と同じく、縁石の下）。芝の面に置いてある物（タイマー・ポスト・周回板・高跳びのすのこ）の接地を変えないため。
    /// - スタンド（南の直線の外）、用具庫と更衣室、まわりの低い柵、南口と学校側の入口（門と案内の板）、照明の柱 4本（★本物の光源なし、灯具の発光と光の輪）、小物。
    /// </summary>
    public static class Dan2Stadium
    {
        const float U = 0.25f; // 1m ＝ 0.25マス
        public const float InnerR = 36.5f * U, Straight = 84.39f * U, Lane = 1.22f * U, Line = 0.05f * U; public const int Lanes = 4;
        public static float HalfS => Straight * 0.5f;
        public static float ROut => InnerR + Lanes * Lane + 0.5f * U; // 外側の縁（50cm のゆとり）
        public static float RIn => InnerR - 0.05f * U;               // 内側の縁石の内
        public const float Chute = 6.6f; // 100m・110m の延長（マス）
        /// <summary>2026-12-19（その2b）：芝の長方形の端を、半円の始まりの線から直線の側へずらす量（m）。★東 1.0（タイマーの西の端がフィニッシュの線の 0.96m 手前のため）、西 0。</summary>
        public const float TurfCutEast = 1.0f, TurfCutWest = 0f;
        /// <summary>芝の長方形の東西の端（マス）。この間が芝、外（半円の側）は舗装。</summary>
        public static float TurfEastX => C.x + HalfS - TurfCutEast * U;
        public static float TurfWestX => C.x - HalfS + TurfCutWest * U;
        /// <summary>半円の舗装の面の高さ（地面からのマス）。芝の面と同じ。</summary>
        public const float InfieldPaveY = 0.003f;

        // ---- 走幅跳（2026-12-19 その2c：北の直線の外へ。大きさと作りは前〔西の半円〕と同じ：助走路 40m×1.2m、砂場 9m×2.72m、まわりの縁 9.28m×3.12m・高さ 8cm） ----
        /// <summary>★助走路の中心の線の、走路のいちばん外の縁（ROut）からの距離（m）。3.1m：砂場の縁が 1.54m、助走路が 2.5m 離れる（指示：1.5m 以上）。</summary>
        public const float LongJumpOut = 3.1f;
        /// <summary>助走路の中心の線の z（マス）。北の直線の外。</summary>
        public static float LjZ => C.y + ROut + LongJumpOut * U;
        /// <summary>助走路の西の端（＝砂場の東の端）の x（マス）。★助走路の東の端から縁の西の端まで（12.3マス＝49.2m）のまん中を、走路の中心 C.x にそろえる。★走る向きは西（北の直線を走る向きと同じ。前と同じ）。砂場は西の端。</summary>
        public static float LjPitX => C.x - 3.85f;
        /// <summary>助走路（xz、マス）。</summary>
        public static Rect LjRunway => Rect.MinMaxRect(LjPitX, LjZ - 0.15f, LjPitX + 10f, LjZ + 0.15f);
        /// <summary>砂場とまわりの縁（xz、マス）。</summary>
        public static Rect LjPit => Rect.MinMaxRect(LjPitX - 2.3f, LjZ - 0.39f, LjPitX + 0.02f, LjZ + 0.39f);
        /// <summary>★助走路の面の高さ（地面からのマス）。芝と半円の舗装と同じ 地面＋0.003（走路の外の地面〔芝。高さは地面と同じ〕より 1.2cm 上、走路の面より 4mm 下）。
        /// 砂場の面はその 6mm 上、縁は地面から 8cm（前と同じ）。前（西の半円）は、芝の面より 6mm 上（地面＋0.0045）だった。</summary>
        public const float LjRunY = 0.003f;

        public static Vector2 C => SeasidePlan.V(SeasidePlan.L.SiteOf("S04").pos);
        public static float Y0 => SeasidePlan.Hg(C.x, C.y);

        /// <summary>走路の中心線から外への半径 r の線を、反時計回り（上から見て）に、南の直線の西の端から並べた点（閉じた線）。</summary>
        public static List<Vector2> Loop(float r, int n = 64)
        {
            var c = C; float h = HalfS; var l = new List<Vector2>();
            for (int i = 0; i <= n; i++) { float t = -Mathf.PI * 0.5f + Mathf.PI * i / n; l.Add(c + new Vector2(h + Mathf.Cos(t) * r, Mathf.Sin(t) * r)); }   // 南の東の端 → 東の半円 → 北の東の端
            for (int i = 0; i <= n; i++) { float t = Mathf.PI * 0.5f + Mathf.PI * i / n; l.Add(c + new Vector2(-h + Mathf.Cos(t) * r, Mathf.Sin(t) * r)); }  // 北の西の端 → 西の半円 → 南の西の端
            l.Add(l[0]); return l;
        }
        public static float Length(List<Vector2> l) { float s = 0; for (int i = 1; i < l.Count; i++) s += Vector2.Distance(l[i - 1], l[i]); return s; }
        /// <summary>1レーンの計測の線（内側の線から 0.30m 外）の長さ（m）。</summary>
        public static float Lane1Meters => Length(Loop(InnerR + 0.30f * U, 2048)) / U;

        // ================= 小物のプレハブ =================
        public static string Props(Dan2Buildings.M m)
        {
            string F = Dan2Buildings.Folder; var log = new List<string>();
            void P(string n, Dan2Kit k, bool sh = true) { k.SavePrefab(n, F, null, sh); CornerC3.Edges(n); log.Add(n); }
            // ハードル（積んだ物 5台）
            { var k = new Dan2Kit(m.white, m.black, m.metal);
              for (int i = 0; i < 5; i++) { float y = i * 0.03f, z = i * 0.06f;
                k.Box(2, new Vector3(-0.15f, y, z - 0.08f), new Vector3(-0.14f, y + 0.012f, z + 0.08f)); k.Box(2, new Vector3(0.14f, y, z - 0.08f), new Vector3(0.15f, y + 0.012f, z + 0.08f));
                k.Box(2, new Vector3(-0.15f, y, z - 0.005f), new Vector3(-0.14f, y + 0.2f, z + 0.005f)); k.Box(2, new Vector3(0.14f, y, z - 0.005f), new Vector3(0.15f, y + 0.2f, z + 0.005f));
                for (int s = 0; s < 6; s++) k.Box(s % 2, new Vector3(-0.15f + s * 0.05f, y + 0.18f, z - 0.004f), new Vector3(-0.15f + (s + 1) * 0.05f, y + 0.205f, z + 0.004f)); }
              P("Sea2_Hurdles", k); }
            // スターティングブロック
            { var k = new Dan2Kit(m.metal, m.black); k.Box(0, new Vector3(-0.01f, 0, -0.1f), new Vector3(0.01f, 0.01f, 0.1f));
              foreach (var (x, z) in new[] { (-0.03f, -0.04f), (0.03f, 0.03f) }) { k.b.SetTransform(Matrix4x4.TRS(new Vector3(x, 0.0f, z), Quaternion.Euler(-35, 0, 0), Vector3.one)); k.Box(1, new Vector3(-0.025f, 0, -0.005f), new Vector3(0.025f, 0.04f, 0.005f)); }
              k.b.SetTransform(null); P("Sea2_StartBlock", k, false); }
            // 給水の机（机と、ボトル）
            { var k = new Dan2Kit(m.white, m.metal, m.c3.Paint(new Color32(0x4A, 0x8A, 0xC0, 0xFF)));
              k.Box(0, new Vector3(-0.3f, 0.17f, -0.1f), new Vector3(0.3f, 0.185f, 0.1f)); foreach (var x in new[] { -0.28f, 0.28f }) foreach (var z in new[] { -0.08f, 0.08f }) k.Box(1, new Vector3(x - 0.008f, 0, z - 0.008f), new Vector3(x + 0.008f, 0.17f, z + 0.008f));
              for (int i = 0; i < 6; i++) k.Box(2, new Vector3(-0.22f + i * 0.08f, 0.185f, -0.02f), new Vector3(-0.2f + i * 0.08f, 0.245f, 0.0f));
              P("Sea2_WaterTable", k); }
            // 記録の表示の板（★。暗い面に、明るい四角の模様。文字なし）
            { var k = new Dan2Kit(m.metal, m.black, m.yellow, m.white);
              foreach (var x in new[] { -0.6f, 0.6f }) k.Box(0, new Vector3(x - 0.04f, 0, -0.04f), new Vector3(x + 0.04f, 0.9f, 0.04f));
              k.Box(0, new Vector3(-0.75f, 0.9f, -0.06f), new Vector3(0.75f, 1.5f, 0.06f)); k.Box(1, new Vector3(-0.7f, 0.95f, -0.065f), new Vector3(0.7f, 1.45f, -0.06f), BoxFaces.Front);
              var rng = new System.Random(3); for (int r = 0; r < 5; r++) for (int c = 0; c < 8; c++) if (rng.NextDouble() < 0.55) k.Box(r == 0 ? 2 : 3, new Vector3(-0.62f + c * 0.16f, 1.0f + r * 0.085f, -0.07f), new Vector3(-0.52f + c * 0.16f, 1.04f + r * 0.085f, -0.065f), BoxFaces.Front);
              P("Sea2_Scoreboard", k); }
            // 照明の柱（高さ 20m。灯具の箱 6つ。光の輪は場所に置くとき）
            { var k = new Dan2Kit(m.metal, m.lampGlow, m.black, m.c3.stone);
              k.Box(3, new Vector3(-0.15f, 0, -0.15f), new Vector3(0.15f, 0.1f, 0.15f)); k.Frustum(0, Vector3.zero, 0.07f, 0.045f, 0.1f, 5.0f, 10);
              k.Box(0, new Vector3(-0.5f, 4.95f, -0.04f), new Vector3(0.5f, 5.35f, 0.04f));
              for (int r = 0; r < 2; r++) for (int c = 0; c < 3; c++) { var p = new Vector3(-0.32f + c * 0.32f, 5.05f + r * 0.2f, -0.06f); k.BoxC(2, p, new Vector3(0.22f, 0.16f, 0.06f)); k.BoxC(1, p + new Vector3(0, 0, -0.031f), new Vector3(0.18f, 0.12f, 0.004f)); }
              P("Sea2_Floodlight", k); }
            return "競技場の小物：" + string.Join("・", log);
        }

        // ================= 競技場を置く =================
        public const string RootName = "陸上競技場（段2。400m・4レーン）";
        /// <summary>段2の高跳びのマット（5.0×3.0×高さ 0.70m。長い辺が東西）。2026-12-19（その2）から、走路のメッシュの外の、別の物（影は落とさない。前と同じ）。</summary>
        public const string OldMatName = "高跳びのマット（段2）";
        public static Vector3 OldMatMin => new Vector3(C.x + HalfS + 3.4f, Y0, C.y - 0.375f);
        public static Vector3 OldMatMax => new Vector3(C.x + HalfS + 4.65f, Y0 + 0.175f, C.y + 0.375f);

        public static string Build(Transform parent, Dan2Buildings.M m)
        {
            var root = new GameObject(RootName); root.transform.SetParent(parent, false);
            string F = SeasideBuilder.Folder; var log = new List<string>();
            var k = TrackKit(m, log);
            Save(root.transform, k, "走路・線・フィールド", $"{F}/Dan2_Track_Mesh.asset", false);
            OldMat(root.transform, m.mat); // 高跳びのマット（東の半円）。2026-12-19（その2）から別の物。その2b から、出ない状態で残す（Dan2HighJump.Place が隠す）
            BuildRest(root, m, log);
            return string.Join("、", log);
        }

        [MenuItem("PixelCity/海辺の町（段2）/競技場の内側の地面を作り直す（その2b。半円を舗装、芝は長方形。今の SeasideTown に）")]
        static void MenuInfield() { SeasideCompact.On = true; Debug.Log("[PixelCity] " + ApplyInfield()); }

        /// <summary>
        /// 2026-12-19（その2b）：今の SeasideTown の競技場で、走路のメッシュ（走路・線・フィールド）を TrackKit で作り直し（同じファイルに上書き。芝は長方形だけ、半円は舗装）、
        /// 高跳びの一式を置き直す（助走面とキー ^ の切り替えを外し、段2のマットは出ない状態で残す）。使わなくなった助走面の形のファイルを消す。シーンを保存する。
        /// </summary>
        public static string ApplyInfield()
        {
            SeasideCompact.On = true; SeasidePlan.Prepare();
            var scene = UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene();
            if (scene.path != SeasideBuilder.ScenePath) scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(SeasideBuilder.ScenePath, UnityEditor.SceneManagement.OpenSceneMode.Single);
            var root = scene.GetRootGameObjects().First(g => g.name == SeasideBuilder.Root);
            var top = root.transform.Find("段2の設備（2026-12-11）"); if (top == null) return "段2の設備がない（段2を先に）";
            var stadium = top.Find(RootName); if (stadium == null) return "競技場がない";
            var trk = stadium.Find("走路・線・フィールド"); if (trk == null) return "走路の形がない";
            var m = Dan2Buildings.Mats(); var lg = new List<string>();
            var k = TrackKit(m, lg); var used = k.b.KeepUsed(k.mats); var mesh = k.Save($"{SeasideBuilder.Folder}/Dan2_Track_Mesh.asset");
            trk.GetComponent<MeshFilter>().sharedMesh = mesh; trk.GetComponent<MeshRenderer>().sharedMaterials = used;
            var hj = Dan2HighJump.Place(top);
            bool del = AssetDatabase.DeleteAsset($"{SeasideBuilder.Folder}/Dan2_HighJumpRunup_Mesh.asset"); // その2 の助走面の形（もう使わない）
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene); UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
            return $"競技場の内側の地面：走路のメッシュ 三角形 {mesh.triangles.Length / 3}・材質 {used.Length}。芝 x {TurfWestX:F4}〜{TurfEastX:F4}（東の端をフィニッシュの線から {TurfCutEast:F2}m 手前へ）、半円は舗装（高さ 地面＋{InfieldPaveY}）。" +
                   $"助走面の形のファイル：{(del ? "消した" : "なし")}\n{hj}";
        }

        /// <summary>段2の高跳びのマットを、別の物として置く（同じ名前の物は作り直す）。形・材質・位置は、走路のメッシュの中にあった時と同じ。</summary>
        public static GameObject OldMat(Transform parent, Material mat)
        {
            var old = parent.Find(OldMatName); if (old != null) Object.DestroyImmediate(old.gameObject);
            var k = new Dan2Kit(mat); k.Box(0, OldMatMin, OldMatMax);
            Save(parent, k, OldMatName, $"{SeasideBuilder.Folder}/Dan2_HighJumpMat_Mesh.asset", false);
            return parent.Find(OldMatName).gameObject;
        }

        /// <summary>走路（舗装の帯）・延長・縁石・線・フィールドの芝・半円の舗装（2026-12-19 その2b から）・走幅跳の形（1つのメッシュ。材質の並びは前と同じ。高跳びのマットは 2026-12-19 から入れない）。</summary>
        public static Dan2Kit TrackKit(Dan2Buildings.M m, List<string> log)
        {
            var c = C; float y = Y0, h = HalfS;
            var turfDark = Dan2Buildings.L("TurfDark", "sea2_turf", 0.04f, new Color(0.86f, 0.9f, 0.82f));
            var curb = AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/M_C3_Curb.mat") ?? m.white;
            // ---- 走路（舗装の帯）と延長 ----
            var k = new Dan2Kit(m.track, m.trackLine, m.turf, turfDark, m.sand, curb, m.mat, m.white);
            float yT = y + 0.004f, yL = y + 0.0058f;
            var inner = Loop(RIn); var outer = Loop(ROut);
            for (int i = 1; i < inner.Count; i++) Quad(k, 0, inner[i - 1], outer[i - 1], outer[i], inner[i], yT);
            // 延長（南の直線を、西へ）
            { float x0 = c.x - h - Chute, x1 = c.x - h; float z0 = c.y - ROut, z1 = c.y - RIn; Quad(k, 0, new Vector2(x0, z1), new Vector2(x0, z0), new Vector2(x1, z0), new Vector2(x1, z1), yT); }
            // 内側の縁石（低い白い縁）
            for (int i = 1; i < inner.Count; i++) k.Beam(5, new Vector3(inner[i - 1].x, yT + 0.006f, inner[i - 1].y), new Vector3(inner[i].x, yT + 0.006f, inner[i].y), 0.0156f, 0.0125f);
            // ---- 線：レーンの線（内の縁・3本・外の縁）。白線 5cm（線の中心は、レーンの境） ----
            int nLines = 0;
            for (int ln = 0; ln <= Lanes; ln++)
            {
                float r = InnerR + ln * Lane + Line * 0.5f; var l = Loop(r, 96);
                for (int i = 1; i < l.Count; i++) k.Strip(1, l[i - 1], l[i], Line, yL); nLines++;
                // 延長の線
                k.Strip(1, new Vector2(c.x - h - Chute, c.y - r), new Vector2(c.x - h, c.y - r), Line, yL);
            }
            // フィニッシュ（南の直線の東の端）と、100m・110m のスタート（延長の上）
            float zIn = c.y - InnerR, zOut = c.y - (InnerR + Lanes * Lane);
            k.Strip(1, new Vector2(c.x + h, zIn), new Vector2(c.x + h, zOut), Line, yL);
            foreach (float d in new[] { 100f, 110f }) { float x = c.x + h - d * U; k.Strip(1, new Vector2(x, zIn), new Vector2(x, zOut), Line, yL); }
            // 階段式のスタート：200m（西の曲走路）、400m・800m（東の曲走路）。計測の半径：1レーンは内の線から 0.30m、ほかは 0.20m
            float Rho(int lane) => lane == 1 ? InnerR + 0.30f * U : InnerR + (lane - 1) * Lane + 0.20f * U;
            void Tick(Vector2 center, float ang, int lane)
            {
                float r0 = InnerR + (lane - 1) * Lane + Line, r1 = InnerR + lane * Lane;
                var d = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)); k.Strip(1, center + d * r0, center + d * r1, Line, yL);
            }
            var west = c + new Vector2(-h, 0); var east = c + new Vector2(h, 0);
            for (int ln = 1; ln <= Lanes; ln++)
            {
                float rho = Rho(ln), rho1 = Rho(1);
                Tick(west, Mathf.PI * 1.5f - (200f * U - Straight) / rho, ln);                         // 200m
                Tick(east, -Mathf.PI * 0.5f + 2f * Mathf.PI * (rho - rho1) / rho, ln);                 // 400m（1周の差）
                Tick(east, -Mathf.PI * 0.5f + Mathf.PI * (rho - rho1) / rho, ln);                      // 800m（1つ目の曲走路の差）
            }
            // 1500m（2026-12-19 その2c）：フィニッシュから走る向きに 100m 先（1レーンの計測の線で。東の曲走路の出口の手前）。全部のレーンを横切る1本の弧（外のレーンほど前へ出る）。白・幅 5cm・高さは今の線と同じ
            { var l = Start1500Line(); for (int i = 1; i < l.Count; i++) k.Strip(1, l[i - 1], l[i], Line, yL); }
            // レーンの番号（フィニッシュの手前。線で描いた 1〜4）
            for (int ln = 1; ln <= Lanes; ln++) Digit(k, 7, ln, new Vector2(c.x + h - 1.2f, c.y - (InnerR + (ln - 0.5f) * Lane)), yL, 0.11f);
            log.Add($"走路：1レーン {Lane1Meters:F2}m（内の線から 0.30m 外）、レーン {Lanes}、線 {nLines}＋延長");
            // ---- フィールド：刈り目の縞（南北の縞、幅 1マス） ----
            // 2026-12-19（その2b）：芝は、直線の間の長方形（TurfWestX〜TurfEastX）だけ。縞の位置と色の並びは前と同じ（前の縞を、長方形で切り取る）
            float x0f = c.x - h - RIn, x1f = c.x + h + RIn; int stripe = 0; float tw = TurfWestX, te = TurfEastX;
            for (float x = x0f; x < x1f - 1e-3f; x += 1f, stripe++)
            {
                float xa = x, xb = Mathf.Min(x1f, x + 1f);
                for (float xs = xa; xs < xb - 1e-4f; xs += 0.25f)
                {
                    float xe = Mathf.Min(xb, xs + 0.25f);
                    float qa = Mathf.Max(xs, tw), qb = Mathf.Min(xe, te); if (qb - qa < 1e-4f) continue;
                    Quad(k, 2 + (stripe % 2), new Vector2(qa, c.y + RIn), new Vector2(qa, c.y - RIn), new Vector2(qb, c.y - RIn), new Vector2(qb, c.y + RIn), y + 0.003f);
                }
            }
            // ---- 2つの半円（と、芝を切った直線の端の帯）：走路と同じ舗装（材質 0。UV は世界の xz で、走路と同じ） ----
            InfieldPaving(k, c, h, y + InfieldPaveY);
            // 走幅跳：助走路 40m と砂場。2026-12-19（その2c）から、北の直線の外（前は西の半円の中。助走路の東 16m が芝に入っていた。あとは、芝と舗装がそのまま見える）。
            // 大きさ・作り・材質は前と同じ。★高さ：助走路は 地面＋LjRunY（前は 地面＋0.0045）、砂場の面はその 6mm 上、縁は地面から 8cm（前と同じ）
            { float zc = LjZ; float rx0 = LjPitX, rx1 = rx0 + 10f; Quad(k, 0, new Vector2(rx0, zc + 0.15f), new Vector2(rx0, zc - 0.15f), new Vector2(rx1, zc - 0.15f), new Vector2(rx1, zc + 0.15f), y + LjRunY);
              k.Box(4, new Vector3(rx0 - 2.25f, y, zc - 0.34f), new Vector3(rx0, y + LjRunY + 0.0015f, zc + 0.34f), BoxFaces.Top); k.Box(5, new Vector3(rx0 - 2.3f, y, zc - 0.39f), new Vector3(rx0 + 0.02f, y + 0.02f, zc + 0.39f), BoxFaces.Sides); }
            // 高跳びのマット（東の半円）は、2026-12-19（その2）から OldMat（別の物）。材質の並び（6＝マット）はそのまま（使わない材質は KeepUsed が外す）
            return k;
        }

        static void BuildRest(GameObject root, Dan2Buildings.M m, List<string> log)
        {
            var c = C; float y = Y0, h = HalfS; string F = SeasideBuilder.Folder;
            // ---- スタンド（南の直線の外。4段・座席・手すり・屋根・下の通路の入口） ----
            {
                var s = new Dan2Kit(m.concrete, m.seats, m.metal, m.c3.Paint(new Color32(0x5A, 0x5E, 0x62, 0xFF)), m.black);
                float sx0 = c.x - 2f, sx1 = c.x + 8f, zf = c.y - ROut - 0.75f; float baseH = 0.25f, step = 0.1f, dep = 0.25f;
                s.Box(0, new Vector3(sx0, y, zf - 4 * dep - 0.1f), new Vector3(sx1, y + baseH, zf));                                      // 下の壁（中は通路）
                foreach (float xo in new[] { 2.5f, 7.5f }) s.Box(4, new Vector3(sx0 + xo - 0.2f, y, zf + 0.001f), new Vector3(sx0 + xo + 0.2f, y + 0.2f, zf + 0.002f), BoxFaces.Front); // 通路の入口（暗い口）
                for (int t = 0; t < 4; t++)
                {
                    float za = zf - t * dep, zb = za - dep, top = y + baseH + (t + 1) * step;
                    s.Box(0, new Vector3(sx0, y + baseH, zb), new Vector3(sx1, top, za), BoxFaces.Top | BoxFaces.Left | BoxFaces.Right);
                    s.Box(1, new Vector3(sx0 + 0.05f, top - step, za - 0.001f), new Vector3(sx1 - 0.05f, top, za), BoxFaces.Front);                 // 段の前の座席の面
                    s.Box(1, new Vector3(sx0 + 0.05f, top, za - 0.09f), new Vector3(sx1 - 0.05f, top + 0.05f, za - 0.002f), BoxFaces.Front | BoxFaces.Top); // 座面
                }
                float back = zf - 4 * dep, topY = y + baseH + 4 * step;
                s.Box(0, new Vector3(sx0, y, back - 0.08f), new Vector3(sx1, topY + 0.1f, back)); // 後ろの壁
                foreach (float x in new[] { sx0, sx1 }) s.Box(0, new Vector3(x - 0.04f, y + baseH, back), new Vector3(x + 0.04f, topY + 0.12f, zf));
                // 手すり（前と横）
                s.Beam(2, new Vector3(sx0, y + baseH + 0.25f, zf + 0.02f), new Vector3(sx1, y + baseH + 0.25f, zf + 0.02f), 0.015f, 0.015f);
                for (float x = sx0 + 0.25f; x < sx1; x += 0.5f) s.Box(2, new Vector3(x - 0.006f, y + baseH, zf + 0.012f), new Vector3(x + 0.006f, y + baseH + 0.25f, zf + 0.026f));
                // 屋根（★上の 2段に。後ろの柱で支える片流れ）
                foreach (float x in new[] { sx0 + 0.3f, (sx0 + sx1) * 0.5f, sx1 - 0.3f }) s.Box(2, new Vector3(x - 0.03f, topY, back - 0.06f), new Vector3(x + 0.03f, topY + 0.75f, back));
                s.b.SetTransform(Matrix4x4.identity); s.Shed(3, 2, sx0 - 0.1f, sx1 + 0.1f, back - 0.08f, back + 0.62f, topY + 0.78f, topY + 0.62f, 0.03f);
                Save(root.transform, s, "スタンド（4段・座席・手すり・屋根）", $"{F}/Dan2_Stand_Mesh.asset");
                log.Add($"スタンド：長さ {(sx1 - sx0) * 4:F0}m、4段");
            }
            // ---- 用具庫と更衣室、柵、門、照明、小物 ----
            Transform Put(string pf, string label, Vector2 p, float yaw, float dy = 0f)
            {
                var src = AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/{pf}.prefab"); if (src == null) return null;
                var g = (GameObject)PrefabUtility.InstantiatePrefab(src, root.transform); g.name = label;
                g.transform.SetPositionAndRotation(new Vector3(p.x, y + dy, p.y), Quaternion.Euler(0, yaw, 0)); return g.transform;
            }
            Put("Sea2_StadiumHouse", "用具庫と更衣室", new Vector2(c.x + 13.5f, c.y - ROut - 2.2f), 180f);
            // 柵（敷地の縁。南口と学校側の入口はあける）。2026-12-19（その3b）：部品の実際の長さで並べる（SeasideCompact.StadiumFence。門に入らない、角を閉じる）
            log.Add(PlaceFence(root.transform));
            foreach (var g in SeasideCompact.FenceGates(SeasidePlan.L.SiteOf("S03")))
            {
                if (!g.forest) continue; // 北口（G3）は、北側のつなぎ（Dan2NorthLink）が作る。東口（G4。C2）は、Dan2EastSide が作る（2026-12-20 その4a）
                var gp = SeasidePlan.V(g.p); float gy = (float)g.yaw;
                Put("Sea2_ForestGate", "競技場の門（" + g.label + "）", gp, gy);
                var off = Quaternion.Euler(0, gy, 0) * new Vector3(1.25f, 0, -0.3f);
                Put("Sea2_FeeBoard", "案内の板（" + g.label + "）", gp + new Vector2(off.x, off.z), gy + 180f);
            }
            // 照明の柱（四隅）。光の輪は街灯の光（LampLights）に足す（夜だけ）
            var halos = new List<Renderer>();
            foreach (var (sxn, szn) in new[] { (-1, -1), (1, -1), (1, 1), (-1, 1) })
            {
                var p = c + new Vector2(sxn * (h + ROut * 0.55f), szn * (ROut + 1.0f)); var toward = (c - p).normalized; float yaw = Mathf.Atan2(toward.x, toward.y) * Mathf.Rad2Deg + 180f;
                var f = Put("Sea2_Floodlight", "照明の柱", p, yaw);
                if (f != null && m.halo != null)
                {
                    var hk = new Dan2Kit(m.halo).Sprite(0); var hc = new Vector3(0, 5.15f, -0.2f); // 形の中心＝物の原点（街灯の光が、カメラの向きに回して 0.75倍にする）
                    hk.Panel(0, Vector3.zero, Vector3.right * 1.4f, Vector3.up * 1.0f, Vector3.back);
                    var used = hk.b.KeepUsed(hk.mats); var hm = hk.Save($"{F}/Dan2_FloodHalo_Mesh.asset");
                    var hg = new GameObject("光の輪"); hg.transform.SetParent(f, false); hg.transform.localPosition = hc; hg.AddComponent<MeshFilter>().sharedMesh = hm; var hr = hg.AddComponent<MeshRenderer>(); hr.sharedMaterials = used; hr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; halos.Add(hr);
                }
            }
            AddHalos(halos); log.Add("照明 4（光の輪は夜だけ）");
            // 小物：ハードル、スターティングブロック、ベンチ、記録の表示の板
            Put("Sea2_Hurdles", "ハードル（積んだ物）", new Vector2(c.x - h - Chute - 0.6f, c.y - ROut - 0.5f), 90f);
            Put("Sea2_Hurdles", "ハードル（積んだ物）", new Vector2(c.x - h - Chute - 0.6f, c.y - ROut - 1.3f), 90f);
            for (int ln = 1; ln <= Lanes; ln++) Put("Sea2_StartBlock", "スターティングブロック", new Vector2(c.x + h - 100f * U - 0.12f, c.y - (InnerR + (ln - 0.5f) * Lane)), 90f, 0.004f);
            foreach (float x in new[] { 0f, 2f, 5f }) Put("Bench01_C3", "ベンチ（スタンドの前）", new Vector2(c.x + x, c.y - ROut - 0.45f), 0f);
            // 給水の机は、2026-12-19（その1b。本人の決定「不要」）から置かない（プレハブ Sea2_WaterTable は残す。どこにも置いていない）
            Put("Sea2_Scoreboard", "記録の表示の板（★）", new Vector2(c.x - h - RIn - 2.5f, c.y + 3.5f), 90f);
        }

        public const string FenceName = "競技場の柵";
        /// <summary>柵の部品を、SeasideCompact.StadiumFence の並べ方で、parent の下に置く（名前は「競技場の柵」。x の倍率つき）。</summary>
        public static string PlaceFence(Transform parent)
        {
            var pieces = SeasideCompact.StadiumFence(SeasidePlan.L.SiteOf("S03")); int n = 0, tris = 0;
            foreach (var pc in pieces)
            {
                var src = AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/{pc.prefab}.prefab"); if (src == null) continue;
                var g = (GameObject)PrefabUtility.InstantiatePrefab(src, parent); g.name = FenceName;
                g.transform.SetPositionAndRotation(new Vector3((float)pc.start.X, Y0, (float)pc.start.Z), Quaternion.Euler(0, (float)pc.yaw, 0));
                g.transform.localScale = new Vector3((float)pc.scale, 1f, 1f); n++;
                tris += g.GetComponentsInChildren<MeshFilter>(true).Sum(m => m.sharedMesh != null ? m.sharedMesh.triangles.Length / 3 : 0);
            }
            var by = pieces.GroupBy(p => p.prefab).OrderBy(gr => gr.Key).Select(gr => $"{gr.Key} {gr.Count()}");
            return $"柵 {n}（{string.Join("・", by)}。倍率 {pieces.Min(p => p.scale):F4}〜{pieces.Max(p => p.scale):F4}、三角形 {tris}）、門 2";
        }

        // ================= 木を置かない所（2026-12-19 その3b） =================
        /// <summary>柵の中（柵の線の内。margin だけ外へ広げる）。</summary>
        public static bool InsideFence(Vector2 p, float margin = 0f)
        {
            var (x0, x1, z0, z1) = SeasideCompact.FenceRect(SeasidePlan.L.SiteOf("S03"));
            return p.x > x0 - margin && p.x < x1 + margin && p.y > z0 - margin && p.y < z1 + margin;
        }
        /// <summary>走路の帯（内側の縁石の内 RIn 〜 外の縁 ROut）・延長・走幅跳（助走路と砂場の縁）の上に、中心 p・半径 r の円が入る深さ（マス。0 なら入らない）と、どこか。</summary>
        public static (float depth, string where) Overhang(Vector2 p, float r)
        {
            var c = C; float h = HalfS; float best = 0f; string w = "";
            // 走路の帯：まっすぐな軸（c.x−h〜c.x+h）からの距離 d が RIn〜ROut
            float ax = Mathf.Clamp(p.x, c.x - h, c.x + h); float d = Vector2.Distance(p, new Vector2(ax, c.y));
            float dTrack = d > ROut ? d - ROut : (d < RIn ? RIn - d : 0f); if (r - dTrack > best) { best = r - dTrack; w = "走路"; }
            foreach (var (name, rc) in new[] { ("延長", Rect.MinMaxRect(c.x - h - Chute, c.y - ROut, c.x - h, c.y - RIn)), ("走幅跳", LjRunway), ("走幅跳", LjPit) })
            {
                float dx = Mathf.Max(rc.xMin - p.x, 0f, p.x - rc.xMax), dz = Mathf.Max(rc.yMin - p.y, 0f, p.y - rc.yMax); float dr = Mathf.Sqrt(dx * dx + dz * dz);
                if (r - dr > best) { best = r - dr; w = name; }
            }
            return (best, w);
        }
        /// <summary>木の枝先の届く半径（マス。木の板〔Clumps の板〕の中心の、幹からの水平の距離＋板の幅の半分の、いちばん大きい値 × 倍率）。</summary>
        public static float TreeReach(GameObject treePrefab, float scale)
        {
            float r = 0f;
            foreach (var pb in treePrefab.GetComponentsInChildren<PixelBillboards>(true))
                foreach (var cd in pb.cards) { var q = pb.transform.localToWorldMatrix.MultiplyPoint3x4(cd.position) - treePrefab.transform.position; r = Mathf.Max(r, new Vector2(q.x, q.z).magnitude + cd.size.x * 0.5f); }
            return r * scale;
        }
        public static readonly string[] TreePrefabs = { "Tree01", "Conifer01", "BlossomTree01", "Shrub01", "StreetTree01" };
        /// <summary>★競技場のまわりに木を置かない：幹が柵の中（柵の線から外へ 0.25マス〔1m〕まで）、または、枝先が走路・延長・走幅跳の上に入る。</summary>
        public static bool TreeBlocked(Vector2 p, float reach) => InsideFence(p, 0.25f) || Overhang(p, reach).depth > 0f || Dan2NorthLink.TreeBlocked(p) || Dan2EastSide.TreeBlocked(p, reach); // 2026-12-19（その3c-1）：北側のつなぎ・新しい柵・校内の道。2026-12-20（その3c-2）：東側（学校の柵1周・門の前・道・予備の場所）

        /// <summary>夜だけ光る光の輪として、街灯の光（LampLights）の halos に足す（時刻で入り・切り）。</summary>
        public static void AddHalos(List<Renderer> rs)
        {
            var ll = Object.FindFirstObjectByType<PixelCity.LookTest.LampLights>(); if (ll == null || rs.Count == 0) return;
            ll.halos = ll.halos.Where(h => h != null).Concat(rs).Distinct().ToArray(); EditorUtility.SetDirty(ll);
        }

        /// <summary>
        /// 2026-12-19（その2b）：東と西の半円の舗装。縁は、1レーンの内側の縁（走路の内側の縁と同じ点 Loop(RIn)）と、芝の長方形の端のまっすぐな線。
        /// 凸な形なので、形の中の点（点の平均）から扇に分ける（縁の線は、走路・芝の三角形の辺と同じ所で切れる）。
        /// </summary>
        static void InfieldPaving(Dan2Kit k, Vector2 c, float h, float y)
        {
            var l = Loop(RIn); int n = (l.Count - 1) / 2; // 東の半円 l[0..n-1]（南の東の端 → 北の東の端）、西の半円 l[n..2n-1]（北の西の端 → 南の西の端）。最後の点は l[0] の繰り返し
            void Fan(List<Vector2> ol)
            {
                var cen = Vector2.zero; foreach (var p in ol) cen += p; cen /= ol.Count;
                for (int i = 0; i < ol.Count; i++)
                {
                    var a = ol[i]; var b = ol[(i + 1) % ol.Count]; if ((a - b).sqrMagnitude < 1e-12f) continue;
                    k.b.AddTriangle(0, new Vector3(cen.x, y, cen.y), new Vector3(a.x, y, a.y), new Vector3(b.x, y, b.y), cen, a, b, Vector3.up);
                }
            }
            List<Vector2> Side(Vector2 cornerA, IEnumerable<Vector2> arc, Vector2 cornerB)
            {
                var ol = new List<Vector2> { cornerA };
                foreach (var p in arc) if ((p - ol[ol.Count - 1]).sqrMagnitude > 1e-10f && (p - cornerB).sqrMagnitude > 1e-10f) ol.Add(p);
                ol.Add(cornerB); return ol;
            }
            float te = TurfEastX, tw = TurfWestX;
            Fan(Side(new Vector2(te, c.y - RIn), l.GetRange(0, n), new Vector2(te, c.y + RIn)));
            Fan(Side(new Vector2(tw, c.y + RIn), l.GetRange(n, n), new Vector2(tw, c.y - RIn)));
        }

        // ================= 1500m のスタートの線（2026-12-19 その2c） =================
        /// <summary>1レーンの計測の線（内側の線から 0.30m 外）の半径（マス）。</summary>
        public static double Rho1 => InnerR + 0.30 * U;
        /// <summary>1500m のスタートの、1レーンの計測の線の上の点の角度（ラジアン。東の半円の中心から見て +x が 0、反時計回り＝走る向き。フィニッシュの線は −π/2）。フィニッシュから走る向きに 100m。</summary>
        public static double Start1500Angle => -System.Math.PI * 0.5 + 100.0 * U / Rho1;

        /// <summary>
        /// 点（px, pz。マス。1レーンの計測の線より外）から、計測の線の内へ入らずに、計測の線の「南の直線の西の端」（西の曲走路の終わり）まで走る、いちばん短い長さ（マス）。
        /// 計測の線は凸な形（2つの半円と2本の直線）なので、点から走る向きに接線を引き、接点から先は線に沿う（糸を張った形）。
        /// 接点が東の半円の上（北の東の端まで）なら、東の半円への接線。その先なら、点は北の直線の線より外にあるので、西の半円への接線（北の直線の上は通らない）。
        /// </summary>
        public static double RunTo(double px, double pz)
        {
            double rho = Rho1, h = HalfS, pi = System.Math.PI;
            double ex = px - (C.x + h), ez = pz - C.y, d = System.Math.Sqrt(ex * ex + ez * ez);
            if (d < rho - 1e-9) return double.NaN;
            double phT = System.Math.Atan2(ez, ex) + System.Math.Acos(System.Math.Min(1.0, rho / d));
            if (phT <= pi * 0.5) return System.Math.Sqrt(System.Math.Max(0, d * d - rho * rho)) + rho * (pi * 0.5 - phT) + 2 * h + pi * rho;
            double wx = px - (C.x - h), wz = pz - C.y, dw = System.Math.Sqrt(wx * wx + wz * wz), a = System.Math.Atan2(wz, wx); if (a < 0) a += 2 * pi;
            double psi = a + System.Math.Acos(rho / dw);
            return System.Math.Sqrt(dw * dw - rho * rho) + rho * (pi * 1.5 - psi);
        }

        /// <summary>東の半円の中心から半径 r（マス）の線の上で、RunTo がスタートの点（1レーンの計測の線の上。RunTo＝計測の線に沿う長さ）と同じになる角度（二分法）。r が計測の線より内なら、スタートの角度。</summary>
        public static double Start1500AngleAt(double r)
        {
            double rho = Rho1, a0 = Start1500Angle; if (r <= rho) return a0;
            double target = rho * (System.Math.PI * 0.5 - a0) + 2 * HalfS + System.Math.PI * rho, ex = C.x + HalfS, ez = C.y;
            double F(double a) => RunTo(ex + r * System.Math.Cos(a), ez + r * System.Math.Sin(a)) - target; // 角度が大きいほど短い（前にある）
            double lo = a0, hi = System.Math.PI * 0.5; if (F(hi) > 0) return double.NaN;
            for (int i = 0; i < 200 && hi - lo > 1e-13; i++) { double mid = (lo + hi) * 0.5; if (F(mid) > 0) lo = mid; else hi = mid; }
            return (lo + hi) * 0.5;
        }

        /// <summary>
        /// 1500m のスタートの線の中心の線（マス。内から外へ）。内側の縁（InnerR）から、4レーンの外の線の内の縁（InnerR＋4レーン。フィニッシュの線と同じ）まで。
        /// 内側の縁〜1レーンの計測の線：半径の向きのまっすぐな線。計測の線から外：どの点から走っても、フィニッシュまで同じ長さ（RunTo が同じ）になる点。
        /// 東の半円への接線になる所は、計測の線の「糸をほどくときの曲線」（インボリュート。接線の長さ s ＝ 計測の線に沿って前へ進む長さ）を、s を 0.05マスずつ（線の向きの変わり 0.31° ずつ）。
        /// その外（接点が東の半円の終わりより先、西の半円への接線になる所）は、半径 0.02マスずつ二分法で。レーンの線（白線の中心）の上の点は、必ず入れる。
        /// </summary>
        public static List<Vector2> Start1500Line()
        {
            double rho = Rho1, a0 = Start1500Angle, ex = C.x + HalfS, ez = C.y, rOut = InnerR + Lanes * Lane;
            double sEnd = System.Math.Min(rho * (System.Math.PI * 0.5 - a0), System.Math.Sqrt(rOut * rOut - rho * rho)), rEnd = System.Math.Sqrt(rho * rho + sEnd * sEnd);
            var pts = new List<Vector2>();
            void Add(double x, double z) { var p = new Vector2((float)x, (float)z); if (pts.Count == 0 || (p - pts[pts.Count - 1]).sqrMagnitude > 1e-8f) pts.Add(p); }
            Add(ex + InnerR * System.Math.Cos(a0), ez + InnerR * System.Math.Sin(a0));
            var ss = new List<double>(); for (double s = 0; s < sEnd - 1e-9; s += 0.05) ss.Add(s); ss.Add(sEnd);
            for (int ln = 0; ln <= Lanes; ln++) { double r = InnerR + ln * Lane + Line * 0.5; if (r > rho && r < rEnd) ss.Add(System.Math.Sqrt(r * r - rho * rho)); }
            ss.Sort();
            foreach (var s in ss) { double ph = a0 + s / rho; Add(ex + rho * System.Math.Cos(ph) + s * System.Math.Sin(ph), ez + rho * System.Math.Sin(ph) - s * System.Math.Cos(ph)); }
            if (rEnd < rOut - 1e-9)
            {
                var rs = new List<double>(); for (double r = rEnd + 0.02; r < rOut - 1e-9; r += 0.02) rs.Add(r); rs.Add(rOut);
                for (int ln = 0; ln <= Lanes; ln++) { double r = InnerR + ln * Lane + Line * 0.5; if (r > rEnd && r < rOut) rs.Add(r); }
                rs.Sort();
                foreach (var r in rs) { double a = Start1500AngleAt(r); Add(ex + r * System.Math.Cos(a), ez + r * System.Math.Sin(a)); }
            }
            return pts;
        }

        /// <summary>1500m のスタートの線の数字（報告用。長さは m）。</summary>
        public static string Start1500Info()
        {
            double rho = Rho1, a0 = Start1500Angle, pi = System.Math.PI, ex = C.x + HalfS, ez = C.y;
            double sEnd = rho * (pi * 0.5 - a0), rEnd = System.Math.Sqrt(rho * rho + sEnd * sEnd);
            var sb = new System.Text.StringBuilder();
            sb.Append($"1500m のスタート：1レーンの計測の線（半径 {rho / U:F2}m）で、フィニッシュから {(a0 + pi * 0.5) * rho / U:F2}m。東の曲走路（長さ {pi * rho / U:F2}m）の中、東の半円の中心から {a0 * 180 / pi:F2}°、出口（北の直線の東の端）まで {sEnd / U:F2}m。");
            sb.Append($" 糸をほどくときの曲線（東の半円への接線）が届く半径 {rEnd / U:F3}m（内側の線から {(rEnd - InnerR) / U:F3}m）。");
            sb.Append(" まっすぐな線（スタートの点を通る半径の向きの線）より前へ出た量（白線の中心の上で、その線に沿って）：");
            double maxDiff = 0;
            for (int ln = 0; ln <= Lanes; ln++)
            {
                double r = InnerR + ln * Lane + Line * 0.5, a = Start1500AngleAt(r);
                sb.Append($" 線{ln}（{(r - InnerR) / U:F3}m）{r * (a - a0) / U:F3}m・角度 {(a - a0) * 180 / pi:F3}°；");
                if (r > rho && r < rEnd)
                {   // 糸をほどくときの曲線の式と、二分法の答えの差
                    double s = System.Math.Sqrt(r * r - rho * rho), ph = a0 + s / rho, ix = rho * System.Math.Cos(ph) + s * System.Math.Sin(ph), iz = rho * System.Math.Sin(ph) - s * System.Math.Cos(ph);
                    maxDiff = System.Math.Max(maxDiff, System.Math.Abs(System.Math.Atan2(iz, ix) - a) * r);
                }
            }
            sb.Append($" 式と二分法の差 {maxDiff / U * 1000:F4}mm。");
            // 近い線：400m・800m の階段式の線（TrackKit の Tick と同じ式）との、いちばん近い所
            var line = Start1500Line(); double near = double.MaxValue; string nearWhat = "";
            double Rho(int lane) => lane == 1 ? InnerR + 0.30 * U : InnerR + (lane - 1) * Lane + 0.20 * U;
            for (int ln = 1; ln <= Lanes; ln++)
                foreach (var (nm, ang) in new[] { ("400m", -pi * 0.5 + 2 * pi * (Rho(ln) - Rho(1)) / Rho(ln)), ("800m", -pi * 0.5 + pi * (Rho(ln) - Rho(1)) / Rho(ln)) })
                {
                    double r0 = InnerR + (ln - 1) * Lane + Line, r1 = InnerR + ln * Lane;
                    for (int t = 0; t <= 20; t++)
                    {
                        double r = r0 + (r1 - r0) * t / 20.0; var q = new Vector2((float)(ex + r * System.Math.Cos(ang)), (float)(ez + r * System.Math.Sin(ang)));
                        foreach (var p in line) { double d = (p - q).magnitude; if (d < near) { near = d; nearWhat = $"{nm}・{ln}レーン"; } }
                    }
                }
            sb.Append($" 400m・800m の線との、いちばん近い所 {near / U:F2}m（{nearWhat}。線の中心どうし）。点 {line.Count}・帯 {line.Count - 1}。");
            return sb.ToString();
        }

        // ================= 位置の切り替え N（2026-12-19 その2c） =================
        public const string LjViewName = "（N）競技場：走幅跳（その2c）", S1500ViewName = "（N）競技場：1500mのスタート（その2c）";
        /// <summary>★走幅跳の近景：助走路の西の端の 2m 東を、南西の斜め上から見る（砂場が手前、助走路が東へ伸びる。向こうに柵と木）。</summary>
        public static Vector3 LjViewFocus => new Vector3(LjPitX + 0.5f, Y0 + 0.01f, LjZ);
        public const float LjViewYaw = 60f, LjViewPitch = 28f, LjViewDist = 8.5f;
        /// <summary>★1500m のスタートの近景：線の2レーンと3レーンの境の点を、走る向きの後ろの斜め上（50°）から見る（外のレーンが右、前へ出る）。</summary>
        public static Vector3 S1500ViewFocus { get { double r = InnerR + 2 * Lane, a = Start1500AngleAt(r); return new Vector3((float)(C.x + HalfS + r * System.Math.Cos(a)), Y0 + 0.01f, (float)(C.y + r * System.Math.Sin(a))); } }
        public static float S1500ViewYaw { get { double a = Start1500AngleAt(InnerR + 2 * Lane); return (float)(System.Math.Atan2(-System.Math.Sin(a), System.Math.Cos(a)) * 180 / System.Math.PI); } }
        public const float S1500ViewPitch = 50f, S1500ViewDist = 3.5f;

        /// <summary>位置の切り替え（N）に、走幅跳の近景と 1500m のスタートの近景を足す（高跳びの次。いつも最後に置く）。</summary>
        public static string AddViews2c()
        {
            var views = Object.FindFirstObjectByType<PixelCity.LookTest.NewTownViews>(); if (views == null) return "位置の切り替え：なし";
            var list = views.views.Where(x => x.name != LjViewName && x.name != S1500ViewName).ToList();
            list.Add(new PixelCity.LookTest.LookView { name = LjViewName, focus = LjViewFocus, yaw = LjViewYaw, pitch = LjViewPitch, distance = LjViewDist, fov = 30f });
            list.Add(new PixelCity.LookTest.LookView { name = S1500ViewName, focus = S1500ViewFocus, yaw = S1500ViewYaw, pitch = S1500ViewPitch, distance = S1500ViewDist, fov = 30f });
            views.views = list.ToArray(); System.Array.Resize(ref views.targets, views.views.Length);
            var dd = views.defaultDof.Take(views.views.Length).ToList(); while (dd.Count < views.views.Length) dd.Add(PixelCity.LookTest.PersonDof.なし); views.defaultDof = dd.ToArray();
            EditorUtility.SetDirty(views);
            int iLj = System.Array.FindIndex(views.views, v => v.name == LjViewName), iS = System.Array.FindIndex(views.views, v => v.name == S1500ViewName);
            return $"位置の切り替え：{LjViewName}（{iLj}番目）、{S1500ViewName}（{iS}番目）";
        }

        [MenuItem("PixelCity/海辺の町（段2）/競技場の走幅跳と1500mのスタートの線を作り直す（その2c。今の SeasideTown に）")]
        static void Menu2c() { SeasideCompact.On = true; Debug.Log("[PixelCity] " + Apply2c()); }

        /// <summary>
        /// 2026-12-19（その2c）：今の SeasideTown の競技場で、走路のメッシュ（走路・線・フィールド）を TrackKit で作り直し（同じファイルに上書き。走幅跳を北の直線の外へ、1500m のスタートの線を足す）、
        /// 高跳びの形を取り込み直し（high_jump.py の PAVE を 0 にした OBJ。プレハブは同じファイルの中身だけ替わる。置き場所は変えない）、位置の切り替え N に2つ足す。シーンを保存する。
        /// </summary>
        public static string Apply2c()
        {
            SeasideCompact.On = true; SeasidePlan.Prepare();
            var scene = UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene();
            if (scene.path != SeasideBuilder.ScenePath) scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(SeasideBuilder.ScenePath, UnityEditor.SceneManagement.OpenSceneMode.Single);
            var root = scene.GetRootGameObjects().First(g => g.name == SeasideBuilder.Root);
            var top = root.transform.Find("段2の設備（2026-12-11）"); if (top == null) return "段2の設備がない（段2を先に）";
            var stadium = top.Find(RootName); if (stadium == null) return "競技場がない";
            var trk = stadium.Find("走路・線・フィールド"); if (trk == null) return "走路の形がない";
            var m = Dan2Buildings.Mats(); var lg = new List<string>();
            var k = TrackKit(m, lg); var used = k.b.KeepUsed(k.mats); var mesh = k.Save($"{SeasideBuilder.Folder}/Dan2_Track_Mesh.asset");
            trk.GetComponent<MeshFilter>().sharedMesh = mesh; trk.GetComponent<MeshRenderer>().sharedMaterials = used;
            var hj = Dan2HighJump.BuildPrefab();
            var vw = AddViews2c();
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene); UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
            return $"走路のメッシュ 三角形 {mesh.triangles.Length / 3}・材質 {used.Length}。走幅跳：助走路 x {LjRunway.xMin:F4}〜{LjRunway.xMax:F4}・z {LjZ:F4}（走路の外の縁から {LongJumpOut:F1}m）、砂場と縁 x {LjPit.xMin:F4}〜{LjPit.xMax:F4}。\n" +
                   Start1500Info() + "\n" + hj + "\n" + vw;
        }

        static void Quad(Dan2Kit k, int m, Vector2 a, Vector2 b, Vector2 c, Vector2 d, float y)
        {
            Vector3 P(Vector2 q) => new Vector3(q.x, y, q.y);
            k.b.AddQuad(m, P(a), P(b), P(c), P(d), new Vector2(a.x, a.y), new Vector2(b.x, b.y), new Vector2(c.x, c.y), new Vector2(d.x, d.y), Vector3.up); // 水平な面（端で三角になっても向きは上）
        }

        /// <summary>線で描いた数字（3×5 のます。白線と同じ絵）。</summary>
        static void Digit(Dan2Kit k, int m, int n, Vector2 at, float y, float size)
        {
            string[] g = n == 1 ? new[] { ".#.", "##.", ".#.", ".#.", "###" } : n == 2 ? new[] { "###", "..#", "###", "#..", "###" } : n == 3 ? new[] { "###", "..#", "###", "..#", "###" } : new[] { "#.#", "#.#", "###", "..#", "..#" };
            float cs = size / 5f;
            // 走る向き（東）から読める向き：数字の上＝東。x の向きに 5段、z の向きに 3列
            for (int r = 0; r < 5; r++) for (int col = 0; col < 3; col++) if (g[r][col] == '#')
                    {
                        float x = at.x + (2 - r) * cs, z = at.y + (1 - col) * cs;
                        k.Box(m, new Vector3(x - cs * 0.5f, y - 0.001f, z - cs * 0.5f), new Vector3(x + cs * 0.5f, y + 0.0005f, z + cs * 0.5f), BoxFaces.Top);
                    }
        }

        static void Save(Transform parent, Dan2Kit k, string name, string path, bool shadows = true)
        {
            var used = k.b.KeepUsed(k.mats); var mesh = k.Save(path);
            var go = new GameObject(name); go.transform.SetParent(parent, false); go.AddComponent<MeshFilter>().sharedMesh = mesh; var r = go.AddComponent<MeshRenderer>(); r.sharedMaterials = used;
            r.shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }
}
