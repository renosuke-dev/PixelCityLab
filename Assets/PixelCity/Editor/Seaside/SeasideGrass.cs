using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using PixelCity.Behavior;
using Cls = PixelCity.EditorTools.SeaTownBuilder.Cls;
using Object = UnityEngine.Object;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-11（指示：海辺の町 段1b 塊C）：草を生やす（Phase 1 のやり方）。つめた形だけ。
    /// - 板：Phase 1（GraphicsLab・標準の街の草花）と同じ、縦軸のまわりにだけカメラを向く板（PixelBillboards、根元が下端、奥行きのふくらみ 0.6、格子 4）。
    ///   風は草のシェーダー（SG_PixelWindLit）の素材。町の最後の「板の計算」で、標準と同じ GPU の計算になる。
    /// - かたまりで生やす：1束に数株（Phase 1 と同じく、束の半径の中に散らし、株ごとに大きさ 0.8〜1.2倍・左右反転・絵の番号を変える）。
    /// - 場所ごとの生やし方（指示の表）：芝はまばら（建物と塀のきわ、木の根元、柵の足元に寄せる）。草地・空き地・川岸・森の縁は多め（背の高い草、花のかたまり、低木）。
    ///   森の中は木の根元に下草とシダ。畑のあぜ（畑の縁）は帯で。砂浜の陸側は砂地の草をまばらに。
    /// - 生えない所：車道・歩道（道の帯）、敷石（広場・駐車場・建物の置き場・人の道）、水面と川の岸の斜面、濡れた砂、建物の中、敷地（学校・競技場と走路・駐車場・畑）、橋の床の下、人物の目線の位置のまわり 1マス。
    /// - ★上限：草の板の総数 Cap 枚。超えるときは、草地と森の束から減らす。★4マスの区画ごとに 1つの板の物にし、1マスが画面で HidePpu 画素より小さく映る区画は描かない（遠い草と L1）。
    /// 草と木の葉の色は変えない（今の素材のまま）。
    /// </summary>
    public static class SeasideGrass
    {
        public const string RootName = "草（段1b。Phase 1 の板）";
        public const int Cap = 36000;          // ★草の板の総数の上限（標準の静止の街の板 18,666枚の約2倍。前回の計測で、板を2倍にしても L1 58fps）
        public const float HidePpu = 32f;      // ★1マスが 32画素より小さく映る区画は描かない（視野 30°なら約 42マス＝168m より遠く。キーの F5・F8（34〜40マス）までは出る。L1（115マス以上）では描かない）
        public const float ChunkSize = 4f;

        // 板の種類：素材、板の大きさ（マス）、絵の数
        enum K { Tuft, Tall, TallWhite, Flower, Fern, Sand }
        static readonly float[] Size = { 0.4375f, 0.5f, 0.5f, 0.1875f, 0.5f, 0.5f };
        static Material[] mats;

        struct Tuft { public Vector3 p; public K k; public int v; public float s; public bool mirror; }
        sealed class Bundle { public string zone; public readonly List<Tuft> t = new List<Tuft>(); public bool keep = true; }

        public static readonly Dictionary<string, int> ZoneCards = new Dictionary<string, int>();
        public static int Total, Shrubs, Chunks;

        static SeasideElevation E => SeasidePlan.E;

        static void EnsureMaterials()
        {
            Material Load(string n) => AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/{n}.mat");
            var tuft = Load("M_GrassTuft");
            var tall = Load("M_GrassTall") ?? NatureTreeSetup.CopyMaterial("M_GrassTuft", "M_GrassTall", "grass_tuft_tall_01.png", m => m.SetFloat("_WindAmplitudeDots", 4f));
            var flower = Load("M_FlowerBed") ?? NatureTreeSetup.CopyMaterial("M_GrassTuft", "M_FlowerBed", "flower_bed_01.png", m => m.SetFloat("_WindAmplitudeDots", 1.5f));
            var white = NatureTreeSetup.CopyMaterial("M_GrassTuft", "M_Seaside1b_GrassTallWhite", "Seaside1b/grass_tall_white_1b.png", m => m.SetFloat("_WindAmplitudeDots", 4f));
            var fern = NatureTreeSetup.CopyMaterial("M_GrassTuft", "M_Seaside1b_Fern", "Seaside1b/fern_1b.png", m => m.SetFloat("_WindAmplitudeDots", 1.5f));
            var sand = NatureTreeSetup.CopyMaterial("M_GrassTuft", "M_Seaside1b_GrassSand", "Seaside1b/grass_sand_1b.png", m => m.SetFloat("_WindAmplitudeDots", 2.5f));
            mats = new[] { tuft, tall, white, flower, fern, sand };
        }

        // ================= 生えない所 =================
        static List<(Vector2 a, Vector2 b, float hw)> pathSegs;
        static List<Vector2> eyePts = new List<Vector2>();
        static List<Rect> siteRects; static List<(Vector2 c, float r)> siteDiscs; static List<Rect> fieldRects; static List<Bounds> propBoxes;
        static float PathDist(Vector2 q, out float hw)
        {
            float best = 99f; hw = 0;
            foreach (var (a, b, h) in pathSegs) { var ab = b - a; float l2 = ab.sqrMagnitude; float t = l2 < 1e-6f ? 0 : Mathf.Clamp01(Vector2.Dot(q - a, ab) / l2); float d = (q - (a + ab * t)).magnitude - h; if (d < best) { best = d; hw = h; } }
            return best;
        }
        /// <summary>草の根元を置けない所（null）か、その所の地面の種類（帯）。点検も同じ式を、余白 0 で使う。</summary>
        public static string Forbidden(Vector2 q, float margin)
        {
            if (q.x < 0.4f || q.y < 0.4f || q.x > SeasideLayout.W - 0.4f || q.y > SeasideLayout.H - 0.4f) return "地図の端";
            if (SeasideGround.RF.At(q.x, q.y) < 0.12f + margin) return "車道・歩道";
            if (SeasideGround.RF.Paved(q.x, q.y)) return "敷石（広場・駐車場・建物の置き場）";
            if (SeasideGround.InHole(q.x, q.y) || Dan2NorthLink.OnSchoolPath(q)) return "北側のつなぎ・校内の道（2026-12-19 その3c-1）";
            if (PathDist(q, out _) < 0.33f + margin) return "人の道";
            var (s, d, _, _, _) = E.Nearest(q.x, q.y); var (_, half) = E.At(s);
            if (!double.IsNaN(E.RiverWater(q.x, q.y)) || Math.Abs(d) < half + 0.3 + margin) return "水面";
            if (Math.Abs(d) < half + (E.TownWeight(s) > 0.3 ? 0.6 : 0.9) + margin) return "川の岸の斜面"; // 町は石の壁の上まで（RiverReach は河川敷の芝まで含むので使わない）
            foreach (var (bc, bd, bl, bhw) in new[] { SeasideBridges.RoadBridge, SeasideBridges.FootBridge })
            { var o = q - bc; if (Mathf.Abs(Vector2.Dot(o, bd)) < bl + 0.3f + margin && Mathf.Abs(Vector2.Dot(o, new Vector2(-bd.y, bd.x))) < bhw + 0.3f + margin) return "橋の下"; }
            double dc = E.CoastDistance(q.x, q.y);
            if (dc < 1.2 + margin) return "濡れた砂・海";
            if (dc < 3.3 + margin) return "濡れた砂・海";
            if (dc > 5.2 - margin && dc < SeasideGround.BeachOut + 0.35 + margin) return "堤防・遊歩道";
            foreach (var b in SeasidePlan.Buildings) if (b.box.Contains(q, 0.06f + margin)) return "建物の中";
            foreach (var e in eyePts) if ((q - e).magnitude < 1.0f + margin) return "人物の目線のまわり"; // ★塊D：目の高さのカメラのすぐ手前を、草の板がふさがない
            foreach (var r in siteRects) if (q.x > r.xMin - margin && q.x < r.xMax + margin && q.y > r.yMin - margin && q.y < r.yMax + margin) return "敷地（学校・競技場と走路・駐車場・小屋）";
            foreach (var (c, r) in siteDiscs) if ((q - c).magnitude < r + margin) return "敷地（灯台・焚き火・見晴らし台）";
            foreach (var r in fieldRects) if (q.x > r.xMin - margin && q.x < r.xMax + margin && q.y > r.yMin - margin && q.y < r.yMax + margin) return "畑の中";
            foreach (var bx in propBoxes) if (q.x > bx.min.x - 0.04f - margin && q.x < bx.max.x + 0.04f + margin && q.y > bx.min.z - 0.04f - margin && q.y < bx.max.z + 0.04f + margin) return "物（車・物置・花壇・設備）";
            return null;
        }

        static void Prepare(UnityEngine.SceneManagement.Scene scene)
        {
            SeasideBridges.Prepare(); eyePts = SeasidePersonEye.Points().Concat(Dan2Remains.EyePoints()).Select(e => new Vector2(e.eye.x, e.eye.z)).ToList(); // 2026-12-22：足した 4か所も
            pathSegs = new List<(Vector2, Vector2, float)>();
            foreach (var p in SeasidePlan.L.Paths)
            {
                float hw = SeasideLayout.Stage1Path(p) ? (float)p.width * 0.5f : 0.35f; // 森の小道は半幅 0.35 マスとして扱う
                for (int i = 1; i < p.pts.Count; i++) pathSegs.Add((SeasidePlan.V(p.pts[i - 1]), SeasidePlan.V(p.pts[i]), hw));
            }
            siteRects = new List<Rect>(); siteDiscs = new List<(Vector2, float)>();
            foreach (var id in SeasideCompact.On && Dan2Place.Ready ? new[] { "S01", "S02", "S03", "S04", "S07", "S11", "S18", "S08", "S09", "S13" } : new[] { "S01", "S02", "S03", "S04", "S07", "S11", "S18" }) // 今ある学校・体育館・競技場と走路・広場・駐車場・共同畑（印だけの敷地は空き地として生やす）。段2：商店・集会所・料金所の敷地も
            {
                var s = SeasidePlan.L.SiteOf(id); var c = SeasidePlan.V(s.pos); if (!s.sized) continue;
                float hx = (float)s.sx * 0.5f + 0.2f, hz = (float)s.sz * 0.5f + 0.2f; siteRects.Add(new Rect(c.x - hx, c.y - hz, 2 * hx, 2 * hz));
            }
            foreach (var (id, r) in new[] { ("S20", 2.2f), ("S15", 0.9f), ("S16", 1.0f) }) siteDiscs.Add((SeasidePlan.V(SeasidePlan.L.SiteOf(id).pos), r));
            fieldRects = SeasideLayout.Fields.Select(f => new Rect((float)f.x0 / 4f, (float)f.z0 / 4f, (float)(f.x1 - f.x0) / 4f, (float)(f.z1 - f.z0) / 4f)).ToList();
            // 車・住宅のまわりの物（生け垣・柵は除く。柵の足元には寄せる）・設備（街灯・ベンチ・標識など）の箱
            propBoxes = new List<Bounds>();
            foreach (var rootName in new[] { "車", "住宅のまわり（段1b）", "設備" })
            {
                var root = scene.GetRootGameObjects().FirstOrDefault(g => g.name == rootName); if (root == null) continue;
                foreach (Transform t in root.transform)
                {
                    if (t.name.Contains("生け垣") || t.name.Contains("柵")) continue;
                    var rs = t.GetComponentsInChildren<Renderer>(); if (rs.Length == 0) continue;
                    var bb = rs[0].bounds; foreach (var r in rs) bb.Encapsulate(r.bounds); if (bb.size.x > 6 || bb.size.z > 6) continue; propBoxes.Add(bb);
                }
            }
            // 2026-12-11 段2：新しい設備（郵便受け・薪の山・机・料金所のまわり など。競技場と畑は、敷地で外れる）
            var d2 = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).FirstOrDefault(t => t.name == "段2の設備（2026-12-11）");
            if (d2 != null) foreach (Transform t in d2) { var rs = t.GetComponentsInChildren<Renderer>(); if (rs.Length == 0) continue; var bb = rs[0].bounds; foreach (var r in rs) bb.Encapsulate(r.bounds); if (bb.size.x > 6 || bb.size.z > 6) continue; propBoxes.Add(bb); }
        }

        // ================= 生やす =================
        public static string Build(UnityEngine.SceneManagement.Scene scene, string folder)
        {
            if (!SeasideCompact.On) return "草：つめた形だけ（段1の形には生やさない）";
            EnsureMaterials(); Prepare(scene); ZoneCards.Clear(); Shrubs = 0;
            foreach (var old in scene.GetRootGameObjects().Where(g => g.name == RootName).ToList()) Object.DestroyImmediate(old);
            var root = new GameObject(RootName); UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, scene);
            // 2026-12-24（作り直しの直し）：決まった位置のファイルがあれば、それを読んで置く（下の乱数の置き方は、使わない）
            if (SeasidePlaced.HasGrass)
            {
                var (pc, pn, ps) = SeasidePlaced.Grass(root.transform, n => mats.First(m => m.name == n), Chunk); Total = pc; Chunks = pn; Shrubs = ps;
                return $"草の板 {pc}枚、区画 {pn}、低木 {ps}（決まった位置。Placed のファイルから）";
            }
            var rng = new System.Random(20261211); var bundles = new List<Bundle>();
            float R() => (float)rng.NextDouble();

            // 1束：中心 c のまわり半径 r に n 株。kinds は（種類, 重み）
            Bundle Make(string zone, Vector2 c, float r, int n, params (K k, float w)[] kinds)
            {
                var bd = new Bundle { zone = zone }; float tw = kinds.Sum(x => x.w);
                for (int i = 0; i < n; i++)
                {
                    float a = R() * Mathf.PI * 2, rr = r * Mathf.Sqrt(R()); var q = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * rr;
                    if (Forbidden(q, 0.02f) != null) continue;
                    float pick = R() * tw; K k = kinds[0].k; foreach (var (kk, w) in kinds) { pick -= w; if (pick < 0) { k = kk; break; } }
                    int v = rng.Next(4);
                    if (k == K.Tall) v = new[] { 0, 3, 2, 2, 1 }[rng.Next(5)];           // ススキ 2・葉だけ 2・葦 1
                    if (k == K.Sand) v = rng.Next(3);                                    // ★砂地の草の 4つ目（枯れた葉先）は、整形で細い葉が消えたので使わない
                    float y = Mathf.Min(SeasidePlan.Hg(q.x, q.y), Mathf.Min(SeasidePlan.Hg(q.x + 0.08f, q.y), SeasidePlan.Hg(q.x - 0.08f, q.y))) - 0.006f;
                    y = Mathf.Min(y, Mathf.Min(SeasidePlan.Hg(q.x, q.y + 0.08f), SeasidePlan.Hg(q.x, q.y - 0.08f)) - 0.006f);
                    bd.t.Add(new Tuft { p = new Vector3(q.x, y, q.y), k = k, v = v, s = 0.8f + 0.4f * R(), mirror = rng.Next(2) == 1 });
                }
                if (bd.t.Count > 0) bundles.Add(bd); return bd;
            }

            // ---- 1. 芝（町の芝）：まばらな草の房。建物と塀のきわ、木の根元、柵の足元に寄せる ----
            foreach (var b in SeasidePlan.Buildings)
            {
                var co = b.box.Corners(); float off = 0.18f;
                for (int e = 0; e < 4; e++)
                {
                    var a = co[e]; var c = co[(e + 1) % 4]; float len = (c - a).magnitude; var nrm = ((a + c) * 0.5f - b.box.c).normalized;
                    for (float t = 0.3f; t < len - 0.3f; t += 0.9f + R() * 0.8f)
                    {
                        var q = Vector2.Lerp(a, c, t / len) + nrm * (off + R() * 0.12f);
                        if (b.door != Vector2.zero && (q - b.door).magnitude < 0.7f) continue; // 玄関の前は空ける
                        if (R() < 0.55f) Make("芝（建物のきわ）", q, 0.1f, 2 + rng.Next(3), (K.Tuft, 1f), (K.Flower, 0.12f));
                    }
                    if (R() < 0.8f) Make("芝（建物のきわ）", co[e] + (co[e] - b.box.c).normalized * 0.22f, 0.08f, 3 + rng.Next(2), (K.Tuft, 1f), (K.Flower, 0.2f)); // 角
                }
            }
            // 2026-12-11 軽くする：順番の決まらない取り方だと、乱数を使う順が作り直しのたびに変わり、草の置き方がぶれていた（段1b から）。位置の順に並べる
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).OrderBy(t => t.position.x).ThenBy(t => t.position.z).ThenBy(t => t.position.y).ThenBy(t => t.name))
            {
                if (!PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject)) continue; var src = PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject); if (src == null) continue;
                if (!new[] { "Tree01", "Conifer01", "BlossomTree01", "StreetTree01" }.Contains(src.name)) continue;
                var p = new Vector2(t.position.x, t.position.z); if (p.y > SeasideElevation.ForestEdge(p.x) - 1) continue; // 森は下の 4.
                int nb = rng.Next(3); for (int i = 0; i < nb; i++) { float a = R() * Mathf.PI * 2; Make("芝（木の根元）", p + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (0.2f + R() * 0.2f), 0.09f, 2 + rng.Next(3), (K.Tuft, 1f), (K.Flower, 0.1f)); }
            }
            var lots = scene.GetRootGameObjects().Where(g => g.name.StartsWith("住宅のまわり") || g.name.StartsWith("建物") || g.name.StartsWith("新しい街の候補")).SelectMany(g => g.GetComponentsInChildren<Transform>()).Where(t => t.name.Contains("柵") || t.name.Contains("生け垣")).Select(t => t.gameObject).Distinct().ToList();
            foreach (var f in lots)
            {
                var rs = f.GetComponentsInChildren<Renderer>(); if (rs.Length == 0) continue; var bb = rs[0].bounds; foreach (var r in rs) bb.Encapsulate(r.bounds);
                bool alongX = bb.size.x >= bb.size.z; float len = alongX ? bb.size.x : bb.size.z; if (len > 8) continue;
                for (float t = 0.15f; t < len - 0.1f; t += 0.5f + R() * 0.6f)
                    foreach (float sg in new[] { -1f, 1f })
                    {
                        if (R() > 0.35f) continue;
                        var q = alongX ? new Vector2(bb.min.x + t, sg < 0 ? bb.min.z - 0.08f : bb.max.z + 0.08f) : new Vector2(sg < 0 ? bb.min.x - 0.08f : bb.max.x + 0.08f, bb.min.z + t);
                        Make("芝（柵と生け垣の足元）", q, 0.07f, 2 + rng.Next(2), (K.Tuft, 1f));
                    }
            }

            // ---- 2.〜6. 面を 0.6 マスの升目で見る（ずらした点） ----
            const float cell = 0.6f;
            for (float x = 0.5f; x < SeasideLayout.W - 0.5f; x += cell)
                for (float z = 0.5f; z < SeasideLayout.H - 0.5f; z += cell)
                {
                    var q = new Vector2(x + (R() - 0.5f) * cell, z + (R() - 0.5f) * cell); float roll = R();
                    if (Forbidden(q, 0.05f) != null) continue;
                    double dc = E.CoastDistance(q.x, q.y);
                    if (dc < 5.4) { if (roll < 0.2f) Make("砂浜の陸側（砂地の草）", q, 0.18f, 1 + rng.Next(3), (K.Sand, 1f)); continue; }
                    // 川岸（川の溝の帯の芝。岸の斜面の上から外）
                    var (s, d, _, _, _) = E.Nearest(q.x, q.y); float reach = (float)E.RiverReach(s, q.y);
                    if (Mathf.Abs((float)d) < SeasideGround.StripReach(s) && s < E.MouthS)
                    {
                        if (roll < 0.30f) Make("川岸", q, 0.22f, 3 + rng.Next(4), (K.Tuft, 1f), (K.Tall, 0.9f), (K.TallWhite, 0.45f), (K.Flower, 0.25f));
                        else if (roll < 0.312f) PlaceShrub(root, q, rng, "川岸の低木");
                        continue;
                    }
                    // 畑のあぜ（畑の縁の外 0.1〜0.6 マス）
                    if (fieldRects.Any(r => q.x > r.xMin - 0.6f && q.x < r.xMax + 0.6f && q.y > r.yMin - 0.6f && q.y < r.yMax + 0.6f))
                    { if (roll < 0.55f) Make("畑のあぜ", q, 0.18f, 3 + rng.Next(3), (K.Tuft, 1f), (K.Tall, 0.25f), (K.Flower, 0.2f)); continue; }
                    var w = SeasideGround.Weights(q.x, q.y); float forest = w[(int)Cls.ForestFloor] + w[(int)Cls.ForestSoil], lawn = w[(int)Cls.Lawn], meadow = w[(int)Cls.Meadow];
                    if (w[(int)Cls.Rock] > 0.5f) continue;
                    if (forest > 0.6f) { if (roll < 0.03f) Make("森の中", q, 0.25f, 2 + rng.Next(2), (K.Fern, 1f), (K.Tuft, 0.5f)); continue; }
                    if (forest > 0.15f) // 森の縁
                    {
                        if (roll < 0.34f) Make("森の縁", q, 0.25f, 3 + rng.Next(4), (K.Tuft, 1f), (K.Tall, 0.7f), (K.Fern, 0.5f), (K.Flower, 0.15f));
                        else if (roll < 0.355f) PlaceShrub(root, q, rng, "森の縁の低木");
                        continue;
                    }
                    bool vacant = SeasideLayout.MarkSites.Any(id => { var st = SeasidePlan.L.SiteOf(id); if (!st.sized) return false; var c = SeasidePlan.V(st.pos); return Mathf.Abs(q.x - c.x) < (float)st.sx / 2 + 0.6f && Mathf.Abs(q.y - c.y) < (float)st.sz / 2 + 0.6f; });
                    if (meadow > 0.5f || vacant) // 草地・空き地
                    {
                        string zn = vacant ? "空き地" : "草地";
                        // ★かたまり：ゆっくり変わる模様の濃い所は花と背の高い草を多く、薄い所は草の房をまばらに
                        float patch = SeasideGround.Noise(q.x * 0.11f + 5.3f, q.y * 0.11f + 1.7f);
                        if (patch > 0.62f) { if (roll < 0.42f) Make(zn, q, 0.24f, 3 + rng.Next(5), (K.Tall, 1f), (K.TallWhite, 0.8f), (K.Tuft, 0.6f), (K.Flower, 0.45f)); else if (roll < 0.44f) PlaceShrub(root, q, rng, zn + "の低木"); }
                        else if (roll < 0.16f) Make(zn, q, 0.2f, 2 + rng.Next(4), (K.Tuft, 1f), (K.Tall, 0.2f), (K.Flower, 0.12f));
                        continue;
                    }
                    if (lawn > 0.5f && roll < 0.022f) Make("芝（まばら）", q, 0.12f, 2 + rng.Next(3), (K.Tuft, 1f), (K.Flower, 0.08f));
                }
            // ---- 4. 森の中：木の根元に下草とシダ（近くの森の木。遠くの木の形の所は、L2 では見えない距離） ----
            foreach (var line in File.Exists(SeasideNature.TreesCsv) ? File.ReadAllLines(SeasideNature.TreesCsv).Skip(1) : new string[0])
            {
                var c = line.Split(','); if (c.Length < 4 || c[3].StartsWith("遠く")) continue; var p = new Vector2(float.Parse(c[0]), float.Parse(c[2]));
                int nb = 1 + rng.Next(2);
                for (int i = 0; i < nb; i++) { float a = R() * Mathf.PI * 2; Make("森の中（木の根元）", p + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (0.3f + R() * 0.35f), 0.2f, 2 + rng.Next(3), (K.Fern, 1f), (K.Tuft, 0.6f)); }
            }

            // ---- ★上限：超えたら、草地と森の束から減らす ----
            int total = bundles.Sum(b => b.t.Count), dropped = 0;
            if (total > Cap)
            {
                var pool = bundles.Where(b => b.zone == "草地" || b.zone.StartsWith("森")).OrderBy(_ => rng.Next()).ToList();
                foreach (var b in pool) { if (total <= Cap) break; b.keep = false; total -= b.t.Count; dropped++; }
            }

            // ---- 区画ごとに 1つの板の物 ----
            var chunks = new Dictionary<(int, int), List<Tuft>>();
            foreach (var b in bundles.Where(b => b.keep))
            {
                ZoneCards[b.zone] = (ZoneCards.TryGetValue(b.zone, out var n0) ? n0 : 0) + b.t.Count;
                foreach (var t in b.t) { var key = (Mathf.FloorToInt(t.p.x / ChunkSize), Mathf.FloorToInt(t.p.z / ChunkSize)); if (!chunks.TryGetValue(key, out var l)) chunks[key] = l = new List<Tuft>(); l.Add(t); }
            }
            Total = 0; Chunks = 0;
            foreach (var kv in chunks.OrderBy(k => k.Key.Item2).ThenBy(k => k.Key.Item1))
            {
                var (cx, cz) = kv.Key; var list = kv.Value; var origin = new Vector3((cx + 0.5f) * ChunkSize, 0, (cz + 0.5f) * ChunkSize);
                float baseY = list.Min(t => t.p.y); origin.y = baseY;
                var used = list.Select(t => t.k).Distinct().OrderBy(k => k).ToList();
                var go = new GameObject($"草の区画 {cx},{cz}"); go.transform.SetParent(root.transform, false); go.transform.position = origin;
                var cards = new List<PixelBillboards.Card>(); var min = Vector3.positiveInfinity; var max = Vector3.negativeInfinity;
                foreach (var t in list)
                {
                    var local = t.p - origin; float sz = Size[(int)t.k] * t.s; float u0 = t.v / 4f, u1 = (t.v + 1) / 4f; if (t.mirror) (u0, u1) = (u1, u0);
                    cards.Add(new PixelBillboards.Card { position = local, size = new Vector2(sz, sz), uvRect = new Vector4(u0, 0f, u1, 1f), normal = Vector3.up, material = used.IndexOf(t.k), phase = Mathf.Repeat(t.p.x * 0.37f + t.p.z * 0.61f, 1f) });
                    min = Vector3.Min(min, local - new Vector3(sz, 0f, sz)); max = Vector3.Max(max, local + new Vector3(sz, sz, sz));
                }
                Chunk(go, cards, used.Select(k => mats[(int)k]).ToArray(), new Bounds((min + max) * 0.5f, max - min + Vector3.one * 0.1f));
                Total += cards.Count; Chunks++;
            }
            var zones = string.Join("、", ZoneCards.OrderByDescending(k => k.Value).Select(k => $"{k.Key} {k.Value}"));
            return $"草の板 {Total}枚（上限 {Cap}。減らした束 {dropped}）、区画 {Chunks}（{ChunkSize}マス角）、低木 {Shrubs}。場所ごと：{zones}";
        }

        /// <summary>草の区画 1つ（板の物）。乱数で置くときも、決まった位置を読むときも、同じ設定。</summary>
        static void Chunk(GameObject go, List<PixelBillboards.Card> cards, Material[] ms, Bounds bounds)
        {
            var bb = go.AddComponent<PixelBillboards>();
            bb.facing = PixelBillboards.FacingMode.VerticalAxis; bb.pivot = PixelBillboards.PivotMode.Bottom; bb.cards = cards;
            bb.materials = ms; bb.drawWithRenderer = false; bb.castShadows = ShadowCastingMode.On; bb.receiveShadows = true;
            bb.depthBulge = 0.6f; bb.grid = 4; bb.hideBelowPixelsPerUnit = HidePpu;
            bb.windSwayDots = 0f; bb.windGroupDots = 0f; bb.windAmplitudeDots = 0f; // 揺れはシェーダー（Phase 1 と同じ）
            bb.localBounds = bounds;
        }

        static GameObject shrubPf;
        static void PlaceShrub(GameObject root, Vector2 q, System.Random rng, string label)
        {
            if (Forbidden(q, 0.35f) != null) return;
            if (shrubPf == null) shrubPf = AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/Shrub01.prefab"); if (shrubPf == null) return;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(shrubPf); go.name = label; go.transform.SetParent(root.transform, false);
            go.transform.position = new Vector3(q.x, SeasidePlan.Hg(q.x, q.y) - 0.01f, q.y); go.transform.rotation = Quaternion.Euler(0, rng.Next(360), 0); go.transform.localScale = Vector3.one * (0.7f + (float)rng.NextDouble() * 0.5f);
            Shrubs++;
        }
    }
}
