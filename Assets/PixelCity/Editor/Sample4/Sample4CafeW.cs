using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-17 カフェ E の窓を、見えやすくする版（W1〜W4）を並べる。比べるためだけ。カフェ E（Cafe01_S4E）・商店・部品・CafeBuilder は変えない。
    /// - E の設定値を写し、窓（2階の窓・1階の店の窓・裏と右の窓）だけを変える。扉・部品の置き場所・ほかの数字は E のまま。
    /// - 直しは3つ：へこみの深さ（recess）／枠を前へ（frame：枠の前の面の、壁の面からの奥行き。枠だけの形を足し、ガラスの絵から枠を外す）／ガラスの色を明るく（gamma）。
    /// メニュー「PixelCity > 作り込みの見本（4枚比べ） > カフェの窓の版 W1〜W4 を作る」。そのあと「… > 試験用のシーンを作る」。
    /// </summary>
    public static class Sample4CafeW
    {
        const float Dot = 1f / PixelAssetUtil.DotsPerUnit;
        const string FrameChild = "窓の枠";

        /// <summary>窓の直しの数字。recess：へこみ（ドット）。frame：枠の前の面の奥行き（ドット。0 以下なら、E と同じくガラスの面に描いた枠）。gamma：ガラスの色の明るさ（1 なら E のまま。小さいほど明るい）。</summary>
        public sealed class P { public string name, label; public float recess = 12f, frame, gamma = 1f; }

        /// <summary>枠の厚み（ドット★）。</summary>
        public const float FrameThickness = 3f;

        /// <summary>
        /// 2026-12-17 写り方を見て決めた数字（★。近景＝左へ35°・上へ20°、人物＝地面から1.5m。夕方 16:30、表の2階の窓の平均の明るさ 0〜255）：
        /// W2：枠は奥へ 1。3 だと人物の目線で枠が 41、2 で 58（上と左の枠が暗いまま）、1 で 110。窓を暗くしているのは主に画面の陰影の効果（SSAO。半径 約26ドット）で、壁との段差が 2 以上あると枠に掛かるため。
        /// W3：γ0.5 で、ガラスが近景 65・ふつうの距離 78（A は 71・81。E は 38・45）。
        /// W4：へこみ 8 では、枠がガラスに陰影を落として近景 42 と W1（45）より暗い。6 で 57、ふつうの距離 82（A は 81）。
        /// </summary>
        public static readonly P[] Versions =
        {
            new P { name = "Cafe01_S4W1", label = "W1（へこみを浅く 12→8）", recess = 8f },
            new P { name = "Cafe01_S4W2", label = "W2（枠を前へ。壁の面から奥へ 1）", frame = 1f },
            new P { name = "Cafe01_S4W3", label = "W3（ガラスを明るく γ0.5）", gamma = 0.5f },
            new P { name = "Cafe01_S4W4", label = "W4（組み合わせ：へこみ 6・枠 奥へ 1・ガラス γ0.6）", recess = 6f, frame = 1f, gamma = 0.6f },
        };

        [MenuItem("PixelCity/作り込みの見本（4枚比べ）/カフェの窓の版 W1〜W4 を作る")]
        static void Menu() => Debug.Log("[PixelCity] " + BuildAll());

        public static string BuildAll() => string.Join("\n", Versions.Select(Build));

        public static string Build(P p)
        {
            var log = new List<string>();
            var c3 = CornerC3.Materials();
            var e = AssetDatabase.LoadAssetAtPath<CafeSpec>($"{Sample4Shop.Folder}/{Sample4CafeE.Name}_Spec.asset");
            string F = Sample4Shop.Folder;
            foreach (var old in new[] { $"{F}/{p.name}_Mesh.asset", $"{F}/{p.name}_Edges.asset", $"{F}/{p.name}_Frames_Mesh.asset", $"{CornerC3.MeshFolder}/{p.name}_Parts_Mesh.asset" })
                if (AssetDatabase.LoadAssetAtPath<Object>(old) != null) AssetDatabase.DeleteAsset(old);
            string path = $"{F}/{p.name}_Spec.asset";
            var s = AssetDatabase.LoadAssetAtPath<CafeSpec>(path);
            if (s == null) { s = ScriptableObject.CreateInstance<CafeSpec>(); AssetDatabase.CreateAsset(s, path); }
            EditorUtility.CopySerialized(e, s); s.name = p.name + "_Spec";

            s.recessDepth = p.recess * Dot; // 扉は doorRecessDepth（24）なので変わらない
            string tag = p.name.Substring(p.name.Length - 2);
            if (p.frame > 0f || p.gamma != 1f)
            {
                s.windowMaterial = Glass(e.windowMaterial, "Window", "window_cafe_" + tag.ToLower(), tag, p, false, log);
                s.shopWindowMaterial = Glass(e.shopWindowMaterial, "ShopWindow", "window_shop_cafe_" + tag.ToLower(), tag, p, true, log);
            }
            EditorUtility.SetDirty(s);

            CafeBuilder.Build(s);
            string prefabPath = $"{PixelAssetUtil.PrefabFolder}/{p.name}.prefab";
            Sample4CafeE.RemapAttachments(prefabPath, c3);
            float beltTop = s.foundationHeight + s.floorHeight + s.beltHeight * 0.5f;
            CornerC3.CafeParts(s, p.name, c3, true, false, s.width - s.pilasterWidth * 0.5f, beltTop + 21 * Dot); // E と同じ小物
            string edges = Sample4Shop.PartialEdges(p.name);
            string attach = BuildingParts.Attach(null, s, prefabPath, Sample4CafeE.Places(s), out _, true);
            int frames = Frames(s, p, e, prefabPath, log);
            AssetDatabase.SaveAssets();
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            var eGo = AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/{Sample4CafeE.Name}.prefab");
            log.Insert(0, $"{p.name}：へこみ {p.recess}、枠 {(p.frame > 0f ? $"奥へ {p.frame}" : "ガラスの面")}、ガラスの明るさ γ{p.gamma}、三角形 {Sample4Shop.Triangles(go)}（E との差 {Sample4Shop.Triangles(go) - Sample4Shop.Triangles(eGo)}、うち枠 {frames}）、{edges}、{attach}");
            return string.Join("\n  ", log);
        }

        // ---- 絵 ----

        /// <summary>枠の画素か（左上から数えた位置）。2階の窓（32×48）：外の枠 3ドットと、中ほどの白い横木 2ドット。店の窓（96×64）：外の枠 3ドット、桟2本、下の枠と腰のはめ板。</summary>
        public static bool IsFrame(bool shop, int x, int y) => shop
            ? y <= 2 || y >= 47 || x <= 2 || x >= 93 || (x >= 31 && x <= 33) || x == 63 || x == 64
            : y <= 2 || y >= 45 || x <= 2 || x >= 29 || y == 23 || y == 24;

        /// <summary>
        /// ガラスの面の絵。枠を前へ出す版では、枠の画素を、となりのガラスの色で埋める（斜めから見て、奥にも枠が二重に見えないように）。
        /// 明るくする版では、ガラスの画素だけを 255×(値÷255)^γ にする（カーテンと灯りの、もともと明るい暖かい色は変えない）。
        /// </summary>
        static Material Glass(Material src, string key, string file, string tag, P p, bool shop, List<string> log)
        {
            var tex = src.GetTexture("_BaseMap") as Texture2D; int w = tex.width, h = tex.height;
            var px = LookTestP4Builder.ReadPixels(tex); var o = (Color32[])px.Clone();
            int I(int x, int y) => (h - 1 - y) * w + x;
            if (p.frame > 0f)
            {
                if (!shop) // 2階の窓：ガラスの右の端と、横木の上の影の列に残った、枠の明るい画素（まとめた絵のはみ出し）
                    for (int y = 3; y <= 44; y++) for (int x = 26; x <= 28; x++) if (Sample4Shop.Lum(o[I(x, y)]) > 205f) o[I(x, y)] = o[I(x - 1, y)];
                int gx0 = 3, gx1 = w - 4, gy0 = shop ? 3 : 5, gy1 = shop ? 46 : 44;
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        int sx = Mathf.Clamp(x, gx0, gx1), sy = Mathf.Clamp(y, gy0, gy1);
                        if (shop) { if (sx >= 31 && sx <= 33) sx = sx < 32 ? 30 : 34; else if (sx == 63) sx = 62; else if (sx == 64) sx = 65; }
                        else if (sy >= 22 && sy <= 25) sy = sy < 24 ? 21 : 26; // 横木と、その上下の影の列
                        if (sx != x || sy != y) px[I(x, y)] = o[I(sx, sy)]; else px[I(x, y)] = o[I(x, y)];
                    }
                // くぼみの暗さ（E と同じ：上の2列 0.72、左右の1列 0.86）
                for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { float f = y < 2 ? 0.72f : x == 0 || x == w - 1 ? 0.86f : 1f; if (f < 1f) px[I(x, y)] = Sample4Shop.Mul(px[I(x, y)], f); }
            }
            float before = 0f, after = 0f; int n = 0;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    bool frame = IsFrame(shop, x, y); var c = px[I(x, y)];
                    if (!frame) { before += Sample4Shop.Lum(o[I(x, y)]); n++; }
                    if (p.gamma != 1f && (!frame || p.frame > 0f) && !(c.r > c.b && Sample4Shop.Lum(c) > 150f))
                    {
                        byte G(byte v) => (byte)Mathf.RoundToInt(255f * Mathf.Pow(v / 255f, p.gamma));
                        px[I(x, y)] = c = new Color32(G(c.r), G(c.g), G(c.b), c.a);
                    }
                    if (!frame) after += Sample4Shop.Lum(c);
                }
            return Sample4ShopE.Save($"Cafe{tag}_{key}", file, src, px, tex, log, $"ガラスの平均の明るさ {before / n:F0} → {after / n:F0}");
        }

        /// <summary>
        /// 前へ出す枠の絵（2階の窓・店の窓の1枚ずつ。W2 と W4 で共通）。枠の画素は E の絵のまま、くぼみの暗さ（上の2列・左右の1列）だけを外す（もう、くぼみの奥ではないため★）。
        /// ガラスの所は、枠の横の面・上の面に使う1色で埋める（2階：E5DBC4、店：緑の M）。
        /// </summary>
        static Material FrameMat(Material src, string key, string file, bool shop, List<string> log)
        {
            var tex = src.GetTexture("_BaseMap") as Texture2D; int w = tex.width, h = tex.height;
            var px = LookTestP4Builder.ReadPixels(tex); Color32 side = shop ? px[(h - 1 - 49) * w + 48] : new Color32(0xE5, 0xDB, 0xC4, 0xFF);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int i = (h - 1 - y) * w + x;
                    if (!IsFrame(shop, x, y)) { px[i] = side; continue; }
                    float f = y < 2 ? 0.72f : x == 0 || x == w - 1 ? 0.86f : 1f;
                    if (f < 1f) { byte U(byte v) => (byte)Mathf.Min(255, Mathf.RoundToInt(v / f)); px[i] = new Color32(U(px[i].r), U(px[i].g), U(px[i].b), px[i].a); }
                }
            return Sample4ShopE.Save(key, file, src, px, tex, log, "前へ出す枠");
        }

        // ---- 枠の形 ----

        static int Frames(CafeSpec s, P p, CafeSpec e, string prefabPath, List<string> log)
        {
            if (p.frame <= 0f)
            {
                var r0 = PrefabUtility.LoadPrefabContents(prefabPath);
                try { var old = r0.transform.Find(FrameChild); if (old != null) { Object.DestroyImmediate(old.gameObject); PrefabUtility.SaveAsPrefabAsset(r0, prefabPath); } }
                finally { PrefabUtility.UnloadPrefabContents(r0); }
                return 0;
            }
            var mats = new[] { FrameMat(e.windowMaterial, "CafeFrame_Window", "windowframe_cafe", false, log), FrameMat(e.shopWindowMaterial, "CafeFrame_ShopWindow", "windowframe_shop_cafe", true, log) };
            var b = new PixelMeshBuilder(2);
            foreach (var o in s.openings)
            {
                if (o.kind != CafeOpeningKind.Window && o.kind != CafeOpeningKind.ShopWindow) continue;
                bool shop = o.kind == CafeOpeningKind.ShopWindow;
                var (origin, right, normal) = Frame(s, o, shop);
                int w = shop ? 96 : 32, h = shop ? 64 : 48, sub = shop ? 1 : 0;
                float f = p.frame, t = FrameThickness;
                // x・y：絵の画素の位置（左上から。端は画素の境）、d：壁の面からの奥行き（ドット）
                Vector3 V(float x, float y, float d) => origin + right * (x * Dot) + Vector3.up * ((h - y) * Dot) - normal * (d * Dot);
                Vector2 T(float x, float y) => new Vector2(x / w, 1f - y / h);
                void Front(float x0, float y0, float x1, float y1) => b.AddQuad(sub, V(x0, y1, f), V(x0, y0, f), V(x1, y0, f), V(x1, y1, f), T(x0, y1), T(x0, y0), T(x1, y0), T(x1, y1), normal);
                // 横の面（縦の辺に沿う。dir：右を向くなら +1）・上下の面。絵は、枠の絵の中の1色の所（x 4〜、y 4〜）から、同じ細かさで取る
                void Side(float x, float y0, float y1, float dir) => b.AddQuad(sub, V(x, y1, f), V(x, y0, f), V(x, y0, f + t), V(x, y1, f + t), T(5, 22), T(5, Mathf.Max(5f, 22 - (y1 - y0))), T(5 + t, Mathf.Max(5f, 22 - (y1 - y0))), T(5 + t, 22), right * dir);
                void Flat(float y, float x0, float x1, float depth, float dir) => b.AddQuad(sub, V(x0, y, f), V(x1, y, f), V(x1, y, f + depth), V(x0, y, f + depth), T(5, 5), T(Mathf.Min(28f, 5 + x1 - x0), 5), T(Mathf.Min(28f, 5 + x1 - x0), 5 + depth), T(5, 5 + depth), Vector3.up * dir);
                float bottom = shop ? 47 : 45;
                Front(0, 0, w, 3); Front(0, bottom, w, h); Front(0, 3, 3, bottom); Front(w - 3, 3, w, bottom);
                Flat(3, 3, w - 3, t, -1f); Side(3, 3, bottom, 1f); Side(w - 3, 3, bottom, -1f);
                Flat(bottom, 3, w - 3, shop ? p.recess - f : t, 1f); // 店の窓の腰は、ガラスの面までの箱（上の面がガラスに届く）
                if (shop)
                    foreach (var (x0, x1) in new[] { (31f, 34f), (63f, 65f) }) { Front(x0, 3, x1, bottom); Side(x0, 3, bottom, -1f); Side(x1, 3, bottom, 1f); }
                else { Front(3, 23, w - 3, 25); Flat(23, 3, w - 3, t, 1f); Flat(25, 3, w - 3, t, -1f); }
            }
            var mesh = PixelAssetUtil.SaveMesh(b, $"{Sample4Shop.Folder}/{p.name}_Frames_Mesh.asset");
            var root = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                var old = root.transform.Find(FrameChild); if (old != null) Object.DestroyImmediate(old.gameObject);
                var child = new GameObject(FrameChild); child.transform.SetParent(root.transform, false);
                child.AddComponent<MeshFilter>().sharedMesh = mesh; child.AddComponent<MeshRenderer>().sharedMaterials = mats;
                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            return mesh.triangles.Length / 3;
        }

        /// <summary>窓の穴の、外から見た左下の点（壁の面の上）と、右・外の向き（CafeBuilder の GetWall・OpeningRect と同じ決め方）。</summary>
        public static (Vector3 origin, Vector3 right, Vector3 normal) Frame(CafeSpec s, CafeOpening o, bool shop)
        {
            float hw = s.width * 0.5f, hd = s.depth * 0.5f;
            var (wo, r, n) = o.wall == WallSide.Front ? (new Vector3(-hw, 0f, -hd), Vector3.right, Vector3.back)
                : o.wall == WallSide.Right ? (new Vector3(hw, 0f, -hd), Vector3.forward, Vector3.right)
                : o.wall == WallSide.Back ? (new Vector3(hw, 0f, hd), Vector3.left, Vector3.forward)
                : (new Vector3(-hw, 0f, hd), Vector3.back, Vector3.left);
            float y0 = s.foundationHeight + o.floor * s.floorHeight + (shop ? s.shopWindowSillHeight : s.windowSillHeight);
            float width = shop ? s.shopWindowSize.x : s.windowSize.x;
            return (wo + r * (o.center - width * 0.5f) + Vector3.up * y0, r, n);
        }
    }
}
