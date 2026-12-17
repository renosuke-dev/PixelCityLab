using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-11 作り込みの見本（4枚比べ）塊C：商店の B・C・D（A は段2の Sea2_Shop のまま。別の名前で作り、標準と候補は変えない）。
    /// - B（Sea2_Shop_S4B）：形は A。絵だけ直す（壁・縁材・窓・扉・店の窓・日よけ）。面ごとの色のまとまり（k平均で 4〜5段、小さな点のかたまりを、まわりの色に吸収）、
    ///   くぼみの暗さ（へこんだ面の上の2列と左右の1列を、1段暗く）、縁の線は部分的に（PartialEdge）。ノーマルマップは外す（細かい陰影の点が戻るため）。
    /// - C（Sea2_Shop_S4C）：絵は A。形だけ直す。大きな前後関係を3つ（CafeSpec の前後関係の値。★数字は Shape の中）。縁の線は A と同じ作り方。
    /// - D（Sea2_Shop_S4D）：C の形に、B の絵と部分的な縁の線。
    /// メニュー「PixelCity > 作り込みの見本（4枚比べ） > 商店の B・C・D を作る」。
    /// </summary>
    public static class Sample4Shop
    {
        public const string Folder = PixelAssetUtil.ModelFolder + "/Sample4";
        const string SrcSpec = PixelAssetUtil.ModelFolder + "/Seaside2/Sea2_Shop_Spec.asset";
        const float Dot = 1f / PixelAssetUtil.DotsPerUnit;

        [MenuItem("PixelCity/作り込みの見本（4枚比べ）/商店の B・C・D を作る")]
        static void Menu() => Debug.Log("[PixelCity] " + BuildAll());

        public static string BuildAll()
        {
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder(PixelAssetUtil.ModelFolder, "Sample4");
            var log = new List<string>();
            var c3 = CornerC3.Materials();
            var pics = Pictures(log);
            log.Add(Build("Sea2_Shop_S4B", false, pics, c3));
            log.Add(Build("Sea2_Shop_S4C", true, null, c3));
            log.Add(Build("Sea2_Shop_S4D", true, pics, c3));
            AssetDatabase.SaveAssets();
            return string.Join("\n", log);
        }

        static string Build(string name, bool shape, Dictionary<string, Material> pics, CornerC3.Mats c3)
        {
            // 前の形のメッシュは消してから作る（読み込み済みのメッシュに上書きすると、描画に古い形が残ることがある）
            foreach (var p in new[] { $"{Folder}/{name}_Mesh.asset", $"{Folder}/{name}_Lights_Mesh.asset", $"{Folder}/{name}_Edges.asset", $"{CornerC3.MeshFolder}/{name}_Parts_Mesh.asset", $"{CornerC3.MeshFolder}/{name}_Edges.asset" })
                if (AssetDatabase.LoadAssetAtPath<Object>(p) != null) AssetDatabase.DeleteAsset(p);
            var src = AssetDatabase.LoadAssetAtPath<CafeSpec>(SrcSpec);
            string path = $"{Folder}/{name}_Spec.asset";
            var s = AssetDatabase.LoadAssetAtPath<CafeSpec>(path);
            if (s == null) { s = ScriptableObject.CreateInstance<CafeSpec>(); AssetDatabase.CreateAsset(s, path); }
            EditorUtility.CopySerialized(src, s); s.name = name + "_Spec";
            if (shape) Shape(s, c3);
            if (pics != null)
            {
                s.wallMaterial = pics["Brick"]; s.trimMaterial = pics["Trim"]; s.windowMaterial = pics["Window"]; s.doorMaterial = pics["Door"];
                s.shopWindowMaterial = pics["ShopWindow"]; s.awningMaterial = pics["Awning"];
            }
            EditorUtility.SetDirty(s);
            CafeBuilder.Build(s);
            int parts = CornerC3.CafeParts(s, name, c3, false);
            ShopLights(name, shape ? -0.03f : 0f, c3);
            string edges = pics != null ? PartialEdges(name) : CornerC3.Edges(name);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/{name}.prefab");
            return $"{name}：小物 {parts}、{edges}、三角形 {Triangles(prefab)}";
        }

        /// <summary>
        /// C の形（★数字。1ドット＝3.125cm）：
        /// ① 窓と店の窓のへこみ 12ドット（37.5cm。A は 4ドット）。入口のへこみ 24ドット（75cm）、内側の左右の面は外壁のレンガ、前に段（A と同じ 16ドットの石の段）。
        /// ② 布の日よけに厚み 3ドット（垂れも同じ厚み）、支えの腕 3本（2ドット角）。軒の帯（屋根の高さ）を 12ドット出し、高さも 12ドット（A は出 4・高さ 8）。笠木の出 6ドット（A は 4）。
        /// ③ 1階と2階の間の帯（高さ 10ドット、出 4ドット）。建物の角の柱（幅 12ドット、出 3ドット）。看板を壁から 4ドット離し、板の厚み 3ドット、支えの金具 2本。基礎の出は A のまま（4ドット＝12.5cm）。
        /// </summary>
        internal static void Shape(CafeSpec s, CornerC3.Mats c3)
        {
            var r = BuildingRules.BrickShop; // 2026-12-18：決まりになった数字は BuildingRules から。決まりと違う所（前の版のへこみ 12、腕 3本）だけ、ここに残した
            s.recessDepth = 12 * Dot;
            s.doorRecessDepth = r.doorRecess * Dot; s.doorRevealWall = true;
            s.awningThickness = r.awningT * Dot; s.awningArms = 3;
            s.corniceProjection = r.corniceP * Dot; s.corniceHeight = r.corniceH * Dot; s.copingOverhang = r.copingP * Dot;
            s.beltHeight = r.beltH * Dot; s.beltProjection = r.beltP * Dot;
            s.pilasterWidth = r.cornerW * Dot; s.pilasterProjection = r.cornerP * Dot;
            s.signStandoff = r.signOff * Dot; s.signThickness = r.signT * Dot;
            s.railMaterial = c3.Paint(new Color32(0x2A, 0x2C, 0x2E, 0xFF));
        }

        /// <summary>ひさしの下の灯り（段2 の商店と同じ形）。dy：C・D は日よけに厚みがあるので、少し下げる。</summary>
        internal static void ShopLights(string name, float dy, CornerC3.Mats c3)
        {
            var glow = AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/M_LampGlowD.mat");
            var k = new Dan2Kit(glow, c3.Paint(new Color32(0x2A, 0x2C, 0x2E, 0xFF)));
            foreach (float x in new[] { -0.9f, 0f, 0.9f }) { k.Box(0, new Vector3(x - 0.04f, 0.70f + dy, -1.07f), new Vector3(x + 0.04f, 0.73f + dy, -1.03f)); k.Box(1, new Vector3(x - 0.05f, 0.73f + dy, -1.075f), new Vector3(x + 0.05f, 0.745f + dy, -1.0f)); }
            var root = PrefabUtility.LoadPrefabContents($"{PixelAssetUtil.PrefabFolder}/{name}.prefab");
            try { k.AddChildTo(root, "ひさしの下の灯り（段2）", $"{Folder}/{name}_Lights_Mesh.asset", false); PrefabUtility.SaveAsPrefabAsset(root, $"{PixelAssetUtil.PrefabFolder}/{name}.prefab"); }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        public static int Triangles(GameObject go) => go == null ? 0 : go.GetComponentsInChildren<MeshFilter>(true).Where(f => f.sharedMesh != null).Sum(f => f.sharedMesh.triangles.Length / 3);

        // ---- 縁の線（部分的に） ----

        /// <summary>
        /// B・D の縁の線（★部分的に。物を線で一周させない）：
        /// ・上を向く面の、外へ折れる縁（笠木・軒の帯・窓台・段・帯の上の角）：明るい線（A と同じ色の決め方）を残す。
        /// ・へこみの奥の面（ガラス・扉）の、上の辺と左の辺：暗い線（くぼみの奥）。張り出しの下の面が壁に付く辺（軒・日よけ・窓台の下）も、壁の側に暗い線。
        /// ・建物の角、張り出しの横の角、面の端（厚みのない板の縁）：線なし。
        /// </summary>
        public static bool KeepPartial(LookTestP4Builder.EdgeInfo e)
        {
            if (e.boundary) return false;
            if (e.light) return true;
            if (e.convex) return false;
            if (Mathf.Abs(e.face.y) > 0.3f) return false;
            var d = e.p1 - e.p0; bool vertical = Mathf.Abs(d.y) > Mathf.Abs(d.x) + Mathf.Abs(d.z);
            if (!vertical) return e.other.y < -0.5f;
            return Vector3.Dot(e.other, Vector3.Cross(e.face, Vector3.up)) > 0.5f;
        }

        internal static string PartialEdges(string name)
        {
            string path = $"{PixelAssetUtil.PrefabFolder}/{name}.prefab";
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var old = root.transform.Find("縁の線"); if (old != null) Object.DestroyImmediate(old.gameObject);
                var mf = root.GetComponent<MeshFilter>(); var mr = root.GetComponent<MeshRenderer>();
                var avgs = mr.sharedMaterials.Select(m => AvgColor(m)).ToArray();
                var (mesh, mats) = LookTestP4Builder.EdgeLines(mf.sharedMesh, avgs, null, CornerC3.Variant, out int count, Dot, KeepPartial);
                if (mesh == null) { PrefabUtility.SaveAsPrefabAsset(root, path); return "縁の線 0"; }
                AssetDatabase.CreateAsset(mesh, $"{Folder}/{name}_Edges.asset");
                var child = new GameObject("縁の線"); child.transform.SetParent(root.transform, false);
                child.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = child.AddComponent<MeshRenderer>(); r.sharedMaterials = mats; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                PrefabUtility.SaveAsPrefabAsset(root, path);
                return $"縁の線（部分的）{count}本";
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        internal static Vector3 AvgColor(Material m)
        {
            if (m == null) return Vector3.one * 128f;
            var c = m.GetColor("_BaseColor"); var px = LookTestP4Builder.ReadPixels(m.GetTexture("_BaseMap") as Texture2D);
            double r = 0, g = 0, b = 0; foreach (var p in px) { r += p.r; g += p.g; b += p.b; }
            return new Vector3((float)(r / px.Length) * c.r, (float)(g / px.Length) * c.g, (float)(b / px.Length) * c.b);
        }

        // ---- B の絵 ----

        /// <summary>B の絵を作り、材質（M_S4B_*）を返す。材質は A の材質の複製（つや・切り抜きの設定は同じ）に、新しい絵を入れ、ノーマルマップを外す。</summary>
        static Dictionary<string, Material> Pictures(List<string> log)
        {
            var A = AssetDatabase.LoadAssetAtPath<CafeSpec>(SrcSpec);
            string tf = Sample4Scene.TexFolder;
            var list = new (string key, Material src, string file, System.Func<Color32[], int, int, Color32[]> paint)[]
            {
                ("Brick", A.wallMaterial, "wall_brick_s4b", Brick),
                ("Trim", A.trimMaterial, "trim_s4b", TrimBlocks),
                ("Window", A.windowMaterial, "window_s4b", (px, w, h) => Generic(px, w, h, 10, false, 6, true)),
                ("Door", A.doorMaterial, "door_shop2_s4b", (px, w, h) => Generic(px, w, h, 10, false, 6, true)),
                ("ShopWindow", A.shopWindowMaterial, "window_shop_s4b", (px, w, h) => Generic(FixMagenta(px, w, h), w, h, 22, false, 4, true)),
                ("Awning", A.awningMaterial, "awning_s4b", (px, w, h) => Generic(px, w, h, 4, true, 8, false)),
            };
            var result = new Dictionary<string, Material>();
            foreach (var (key, srcMat, file, paint) in list)
            {
                var tex = srcMat.GetTexture("_BaseMap") as Texture2D;
                var px = LookTestP4Builder.ReadPixels(tex);
                var outPx = paint(px, tex.width, tex.height);
                string tp = $"{tf}/{file}.png";
                Sample4Scene.WritePng(outPx, tex.width, tex.height, tp, tex);
                string mp = $"{Sample4Scene.MatFolder}/M_S4B_{key}.mat";
                var m = AssetDatabase.LoadAssetAtPath<Material>(mp);
                if (m == null) { m = new Material(srcMat); AssetDatabase.CreateAsset(m, mp); } else m.CopyPropertiesFromMaterial(srcMat);
                m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(tp));
                if (m.HasProperty("_BumpMap")) m.SetTexture("_BumpMap", null); m.DisableKeyword("_NORMALMAP");
                EditorUtility.SetDirty(m);
                result[key] = m;
                log.Add($"B の絵 {file}.png（{tex.width}×{tex.height}）：色 {Colors(px)} → {Colors(outPx)}");
            }
            return result;
        }

        internal static int Colors(Color32[] px) => px.Where(p => p.a > 0).Select(p => (p.r << 16) | (p.g << 8) | p.b).Distinct().Count();

        /// <summary>店の窓の絵の左右の端に残った、背景の抜き残りのマゼンタを、となりの色にする。</summary>
        static Color32[] FixMagenta(Color32[] src, int w, int h)
        {
            var px = (Color32[])src.Clone();
            // 左右の端の3列だけ（中の紫の品物は変えない）。抜き残りの縁は、暗い紫（73,14,82 など）にもなっている
            bool Mag(Color32 c) => c.r + c.b > 120 && c.g < 0.45f * Mathf.Min(c.r, c.b);
            for (int pass = 0; pass < 3; pass++)
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        if ((x >= 3 && x < w - 3) || !Mag(px[y * w + x])) continue;
                        int nx = x < w / 2 ? x + 1 : x - 1; px[y * w + x] = px[y * w + nx];
                    }
            return px;
        }

        /// <summary>
        /// 面ごとの色のまとまり：k平均（k 色）で色を分け、4つながりの小さなかたまり（minSize 未満の画素数）を、となりの多い色に吸収（2回）。
        /// recess：へこみの奥の面の絵（窓・扉・店の窓）。上の2列と左右の1列を、1段暗くする（くぼみの暗さ）。
        /// </summary>
        internal static Color32[] Generic(Color32[] px, int w, int h, int k, bool wrap, int minSize, bool recess)
        {
            var (lab, pal) = KMeans(px, k, 7);
            for (int i = 0; i < 2; i++) Absorb(lab, w, h, minSize, wrap);
            var outPx = new Color32[px.Length];
            for (int i = 0; i < px.Length; i++) { var c = pal[lab[i]]; outPx[i] = new Color32(c.r, c.g, c.b, px[i].a); }
            if (recess)
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        float f = y >= h - 2 ? 0.72f : (x == 0 || x == w - 1) ? 0.86f : 1f; // 画素は左下から。上の2列（y が大きい）が、へこみの上の面の下
                        if (f < 1f) outPx[y * w + x] = Mul(outPx[y * w + x], f);
                    }
            return outPx;
        }

        internal static Color32 Mul(Color32 c, float f) => new Color32((byte)(c.r * f), (byte)(c.g * f), (byte)(c.b * f), c.a);

        /// <summary>
        /// レンガ：目地の位置を元の絵から読み、レンガ1個を1色（4段の色から、元の平均に近い色）で塗る。上の1列は1段明るく（縁の位置）。
        /// 横の目地は2列：上の列（上のレンガの下）は暗い色（くぼみの暗さ）、下の列は目地の色。縦の目地は目地の色。
        /// </summary>
        static Color32[] Brick(Color32[] px, int w, int h)
        {
            // 横の目地の列：レンガの赤みが少ない列。目地の画素：赤みが少なく明るい
            var jointRow = new bool[h];
            for (int y = 0; y < h; y++) { float rb = 0; for (int x = 0; x < w; x++) rb += px[y * w + x].r - px[y * w + x].b; jointRow[y] = rb / w < 65f; }
            return Blocks(px, w, h, jointRow, c => c.r - c.b < 50 && c.r > 110, 4);
        }

        /// <summary>縁材（石の板）：レンガと同じ作り。横の目地は、明るさの平均が低い列。目地の画素は、まわりより暗い画素。石の色は3段。</summary>
        static Color32[] TrimBlocks(Color32[] px, int w, int h)
        {
            var jointRow = new bool[h];
            for (int y = 0; y < h; y++) { float l = 0; for (int x = 0; x < w; x++) l += Lum(px[y * w + x]); jointRow[y] = l / w < 196f; }
            return Blocks(px, w, h, jointRow, c => Lum(c) < 188f, 3);
        }

        /// <summary>
        /// 2026-12-12 商店を仕上げる（E）のレンガ：D と同じ作り（同じ4段の色）で、①上の明るい列を、hiEvery 個に1個だけ、hiMix の強さで付ける（ふつうの距離の横縞を弱める）。
        /// ②darkFrac の割合のレンガを、元の絵（A）の暗いレンガの色にする（E2。暗い方から 10% のレンガの平均と、その 1.12倍の2つ）。
        /// </summary>
        internal static Color32[] BrickE(Color32[] px, int w, int h, int hiEvery, float hiMix, float darkFrac)
        {
            var jointRow = new bool[h];
            for (int y = 0; y < h; y++) { float rb = 0; for (int x = 0; x < w; x++) rb += px[y * w + x].r - px[y * w + x].b; jointRow[y] = rb / w < 65f; }
            return Blocks(px, w, h, jointRow, c => c.r - c.b < 50 && c.r > 110, 4, hiEvery, hiMix, darkFrac, true);
        }

        static uint Hash(int i) { uint x = (uint)i * 2654435761u; x ^= x >> 15; x *= 2246822519u; x ^= x >> 13; return x; }

        /// <summary>目地で区切られた1個（レンガ・石）を1色で塗る。jointRow：横の目地の列。Mortar：縦の目地を探す画素の判定。tones：色の段の数。</summary>
        internal static Color32[] Blocks(Color32[] px, int w, int h, bool[] jointRow, System.Func<Color32, bool> Mortar, int tones, int hiEvery = 1, float hiMix = 1f, float darkFrac = 0f, bool shadowFromBrick = false)
        {
            var outPx = new Color32[px.Length];
            // 目地の色（明るい目地の画素の中央値）と、その暗い色
            var mortarPx = px.Where(Mortar).ToList();
            var mortar = mortarPx.Count > 0 ? Median(mortarPx) : new Color32(180, 165, 145, 255);
            var mortarDark = Mul(mortar, 0.7f);
            // 段（つながった、目地でない列）ごとに、縦の目地を探す
            var bricks = new List<(List<int> idx, int top, Vector3 mean)>();
            int y0 = 0; while (y0 < h && !jointRow[y0]) y0++; // 目地の列から始める（巻き戻しを避ける）
            for (int k = 0; k < h; )
            {
                int y = (y0 + k) % h; if (jointRow[y]) { k++; continue; }
                var rows = new List<int>(); while (k < h && !jointRow[(y0 + k) % h]) { rows.Add((y0 + k) % h); k++; }
                var jointCol = new bool[w];
                for (int x = 0; x < w; x++) { int m = rows.Count(r => Mortar(px[r * w + x])); jointCol[x] = m * 2 > rows.Count; }
                int x0 = 0; while (x0 < w && !jointCol[x0]) x0++;
                if (x0 == w) x0 = 0;
                for (int j = 0; j < w; )
                {
                    int x = (x0 + j) % w; if (jointCol[x]) { j++; continue; }
                    var idx = new List<int>(); while (j < w && !jointCol[(x0 + j) % w]) { foreach (var r in rows) idx.Add(r * w + (x0 + j) % w); j++; }
                    var mean = Vector3.zero; foreach (var i in idx) mean += new Vector3(px[i].r, px[i].g, px[i].b); mean /= Mathf.Max(1, idx.Count);
                    bricks.Add((idx, rows.Max(), mean));
                }
            }
            // レンガの色：平均の色を k平均で4つ（明るさの順）
            var means = bricks.Select(b => new Color32((byte)b.mean.x, (byte)b.mean.y, (byte)b.mean.z, 255)).ToArray();
            var (blab, bpal) = KMeans(means, tones, 3);
            var order = Enumerable.Range(0, bpal.Length).OrderBy(i => Lum(bpal[i])).ToArray();
            int Rank(int l) => System.Array.IndexOf(order, l);
            for (int i = 0; i < px.Length; i++) outPx[i] = mortar;
            // 2026-12-12（E）：くぼみの暗さの列を、いちばん暗いレンガの 0.7倍に（目地の色の 0.7倍は、レンガより明るく、目地が2列の明るい線＝ふつうの距離の横縞になっていた）
            var shadowRow = shadowFromBrick ? Mul(bpal[order[0]], BuildingRules.BrickShop.jointDark) : mortarDark;
            for (int y = 0; y < h; y++) if (jointRow[y] && !jointRow[(y + 1) % h]) for (int x = 0; x < w; x++) outPx[y * w + x] = shadowRow; // 上のレンガのすぐ下の列
            // 2026-12-12（E2）：元の絵の暗いレンガの色（暗い方から 10% のレンガの平均）
            Color32 dark = new Color32(0, 0, 0, 255);
            if (darkFrac > 0f)
            {
                var sorted = means.OrderBy(Lum).Take(Mathf.Max(1, means.Length / 10)).ToList();
                dark = new Color32((byte)sorted.Average(c => c.r), (byte)sorted.Average(c => c.g), (byte)sorted.Average(c => c.b), 255);
            }
            for (int b = 0; b < bricks.Count; b++)
            {
                int rank = Rank(blab[b]); var c = bpal[order[rank]]; var hi = rank + 1 < order.Length ? bpal[order[rank + 1]] : Mul(c, 1.1f);
                // 2026-12-12（E）：上の明るい列は hiEvery 個に1個、hiMix の強さ。暗いレンガ（darkFrac）は、明るい列なし
                bool isDark = darkFrac > 0f && (Hash(b * 7 + 3) % 1000) < darkFrac * 1000f;
                if (isDark) { c = (Hash(b * 13 + 5) & 1) == 0 ? dark : Mul(dark, 1.12f); hi = c; }
                else if (hiEvery > 1 && Hash(b) % (uint)hiEvery != 0) hi = c;
                else if (hiMix < 1f) hi = Color32.Lerp(c, hi, hiMix);
                foreach (var i in bricks[b].idx) outPx[i] = (i / w) == bricks[b].top ? hi : c;
            }
            for (int i = 0; i < px.Length; i++) outPx[i].a = px[i].a;
            return outPx;
        }

        internal static float Lum(Color32 c) => 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;

        static Color32 Median(List<Color32> l)
        {
            var r = l.Select(c => c.r).OrderBy(v => v).ToList(); var g = l.Select(c => c.g).OrderBy(v => v).ToList(); var b = l.Select(c => c.b).OrderBy(v => v).ToList();
            int m = l.Count / 2; return new Color32(r[m], g[m], b[m], 255);
        }

        /// <summary>k平均（sRGB の値のまま。透明な画素は数えない。始めの点は k-means++（種は固定）。20回）。</summary>
        internal static (int[] lab, Color32[] pal) KMeans(Color32[] px, int k, int seed)
        {
            var pts = px.Select(p => new Vector3(p.r, p.g, p.b)).ToArray();
            var opaque = Enumerable.Range(0, px.Length).Where(i => px[i].a > 0).OrderBy(i => Lum(px[i])).ToArray();
            if (opaque.Length == 0) return (new int[px.Length], new[] { new Color32(255, 255, 255, 255) });
            k = Mathf.Min(k, opaque.Length);
            var cen = new Vector3[k]; var rng = new System.Random(seed); var d2 = new float[opaque.Length];
            cen[0] = pts[opaque[opaque.Length / 2]];
            for (int c = 1; c < k; c++)
            {
                double total = 0;
                for (int i = 0; i < opaque.Length; i++) { float best = float.MaxValue; for (int j = 0; j < c; j++) best = Mathf.Min(best, (pts[opaque[i]] - cen[j]).sqrMagnitude); d2[i] = best; total += best; }
                double pick = rng.NextDouble() * total, acc = 0; int sel = opaque.Length - 1;
                for (int i = 0; i < opaque.Length; i++) { acc += d2[i]; if (acc >= pick) { sel = i; break; } }
                cen[c] = pts[opaque[sel]];
            }
            var lab = new int[px.Length];
            for (int it = 0; it < 20; it++)
            {
                var sum = new Vector3[k]; var n = new int[k];
                foreach (var i in opaque)
                {
                    int best = 0; float bd = float.MaxValue;
                    for (int c = 0; c < k; c++) { float d = (pts[i] - cen[c]).sqrMagnitude; if (d < bd) { bd = d; best = c; } }
                    lab[i] = best; sum[best] += pts[i]; n[best]++;
                }
                for (int c = 0; c < k; c++) if (n[c] > 0) cen[c] = sum[c] / n[c];
            }
            var pal = cen.Select(c => new Color32((byte)Mathf.Clamp(c.x, 0, 255), (byte)Mathf.Clamp(c.y, 0, 255), (byte)Mathf.Clamp(c.z, 0, 255), 255)).ToArray();
            return (lab, pal);
        }

        /// <summary>4つながりの同じ色のかたまりで、画素数が minSize 未満の物を、まわりにいちばん多い色にする。</summary>
        internal static void Absorb(int[] lab, int w, int h, int minSize, bool wrap)
        {
            var comp = new int[lab.Length]; for (int i = 0; i < comp.Length; i++) comp[i] = -1;
            var stack = new Stack<int>(); var members = new List<int>();
            int N(int x, int y) { if (wrap) { x = (x + w) % w; y = (y + h) % h; } else if (x < 0 || y < 0 || x >= w || y >= h) return -1; return y * w + x; }
            int id = 0;
            for (int s = 0; s < lab.Length; s++)
            {
                if (comp[s] >= 0) continue;
                members.Clear(); stack.Push(s); comp[s] = id;
                while (stack.Count > 0)
                {
                    int i = stack.Pop(); members.Add(i); int x = i % w, y = i / w;
                    foreach (var j in new[] { N(x + 1, y), N(x - 1, y), N(x, y + 1), N(x, y - 1) })
                        if (j >= 0 && comp[j] < 0 && lab[j] == lab[s]) { comp[j] = id; stack.Push(j); }
                }
                if (members.Count < minSize)
                {
                    var count = new Dictionary<int, int>();
                    foreach (var i in members)
                    {
                        int x = i % w, y = i / w;
                        foreach (var j in new[] { N(x + 1, y), N(x - 1, y), N(x, y + 1), N(x, y - 1) })
                            if (j >= 0 && comp[j] != id) { count.TryGetValue(lab[j], out int c); count[lab[j]] = c + 1; }
                    }
                    if (count.Count > 0) { int nl = count.OrderByDescending(kv => kv.Value).First().Key; foreach (var i in members) lab[i] = nl; }
                }
                id++;
            }
        }
    }
}
