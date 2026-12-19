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
    ///   ★1500m・リレーの印は省いた。線は、走路の形に沿った帯のメッシュ（なめらか）。
    /// - フィールド：刈り目の縞の芝、西の半円に走幅跳の助走路と砂場、東の半円に高跳びのマット（★1つずつ）。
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
            // 走幅跳（西の半円）：助走路 40m と砂場
            { float zc = c.y + 1.5f; float rx0 = c.x - h - 6f, rx1 = c.x - h + 4f; Quad(k, 0, new Vector2(rx0, zc + 0.15f), new Vector2(rx0, zc - 0.15f), new Vector2(rx1, zc - 0.15f), new Vector2(rx1, zc + 0.15f), y + 0.0045f);
              k.Box(4, new Vector3(rx0 - 2.25f, y, zc - 0.34f), new Vector3(rx0, y + 0.006f, zc + 0.34f), BoxFaces.Top); k.Box(5, new Vector3(rx0 - 2.3f, y, zc - 0.39f), new Vector3(rx0 + 0.02f, y + 0.02f, zc + 0.39f), BoxFaces.Sides); }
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
            // 柵（敷地の縁。南口と学校側の入口はあける）
            var site = SeasidePlan.L.SiteOf("S03"); float hx = (float)site.sx * 0.5f - 0.3f, hz = (float)site.sz * 0.5f - 0.3f; var sc = SeasidePlan.V(site.pos); int fences = 0;
            var gates = new List<(Vector2 p, float yaw, string label)> { (new Vector2(sc.x + 4f, sc.y - hz), 0f, "南口"), (new Vector2(sc.x + hx, sc.y + 6f), 90f, "学校との共用の入口") };
            void Side(Vector2 a, Vector2 b)
            {
                var d = (b - a); float len = d.magnitude; var dir = d / len; float yaw = Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg - 90f;
                for (float t = 0; t + 2f <= len + 1e-3f; t += 2f)
                {
                    var p = a + dir * (t + 1f); if (gates.Any(g => Vector2.Distance(g.p, p) < 1.6f)) continue;
                    if (Put("Fence01_200_C3", "競技場の柵", p, yaw) != null) fences++;
                }
            }
            Side(sc + new Vector2(-hx, -hz), sc + new Vector2(hx, -hz)); Side(sc + new Vector2(hx, -hz), sc + new Vector2(hx, hz)); Side(sc + new Vector2(hx, hz), sc + new Vector2(-hx, hz)); Side(sc + new Vector2(-hx, hz), sc + new Vector2(-hx, -hz));
            foreach (var g in gates)
            {
                var gt = Put("Sea2_ForestGate", "競技場の門（" + g.label + "）", g.p, g.yaw);
                var off = Quaternion.Euler(0, g.yaw, 0) * new Vector3(1.25f, 0, -0.3f);
                Put("Sea2_FeeBoard", "案内の板（" + g.label + "）", g.p + new Vector2(off.x, off.z), g.yaw + 180f);
            }
            log.Add($"柵 {fences}、門 {gates.Count}");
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
