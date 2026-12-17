using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-17 窓の決まり W4（カフェで決まった物）を、ほかの建物に当てる道具。比べるためだけ。
    /// 決まり：ガラスの面は壁から 6。枠は絵でなく形にし、前の面を壁から 1、厚み 3。ガラスの絵の平均の明るさは 145〜150（ここでは 147 になる γ を、絵ごとに計算で求める）。
    /// 枠の位置は、絵ごとの表（Pattern）で持つ。カフェの窓の版（Sample4CafeW）は変えていない。
    /// </summary>
    public static class Sample4Window
    {
        const float Dot = 1f / PixelAssetUtil.DotsPerUnit;
        public const float Recess = 6f, FrameFront = 1f, FrameThickness = 3f, GlassLum = 147f;
        public const string FrameChild = "窓の枠";

        /// <summary>枠の位置の表（絵の画素。左上から）。left・top：外の枠の幅、right・bottom：外の枠が始まる位置、mullions：縦の桟（始め、終わり）、transoms：横の桟。solidBottom：下の枠の上の面を、ガラスの面まで延ばす（店の窓の腰）。</summary>
        public sealed class Pattern
        {
            public int w, h, left, top, right, bottom;
            public (int a, int b)[] mullions = new (int, int)[0], transoms = new (int, int)[0];
            public bool solidBottom;
            static bool In((int a, int b)[] l, int v) => l.Any(r => v >= r.a && v < r.b);
            public bool IsFrame(int x, int y) => x < left || x >= right || y < top || y >= bottom || In(mullions, x) || In(transoms, y);
        }

        /// <summary>2階の窓・住宅の窓（32×48）：外の枠 3、中ほどの横の桟 2（カフェの W4 と同じ）。</summary>
        public static readonly Pattern Small = new Pattern { w = 32, h = 48, left = 3, top = 3, right = 29, bottom = 45, transoms = new[] { (23, 25) } };
        /// <summary>商店の店の窓（96×64）：外の枠 8（下は 7）、縦の桟 3 が2本、上のほうの横の桟 4。カフェの店の窓（外の枠 3、縦の桟2本、下の枠と腰 17）とは位置が違う。</summary>
        public static readonly Pattern ShopWin = new Pattern { w = 96, h = 64, left = 8, top = 8, right = 88, bottom = 57, mullions = new[] { (32, 35), (61, 64) }, transoms = new[] { (15, 19) }, solidBottom = true };

        public static Material Mat(string name) => AssetDatabase.LoadAssetAtPath<Material>($"{Sample4Scene.MatFolder}/{name}.mat");
        /// <summary>32×48 の窓の、ガラスの絵と枠の絵：カフェの W4 と同じ材質（元の絵が同じ）。</summary>
        public static Material SmallGlass => Mat("M_S4E_CafeW4_Window");
        public static Material SmallFrame => Mat("M_S4E_CafeFrame_Window");

        // ---- 絵 ----

        /// <summary>ガラスの絵：枠の画素を、となりのガラスの色で埋め、くぼみの暗さを付け、平均の明るさが GlassLum になるまで明るくする（もともと明るい暖かい色は変えない。カフェの W4 と同じ作り方）。</summary>
        public static Color32[] Glass(Color32[] src, Pattern p, out float before, out float after, out float gamma)
        {
            int w = p.w, h = p.h; var px = new Color32[src.Length];
            int I(int x, int y) => (h - 1 - y) * w + x;
            int Near(int v, (int a, int b)[] bars) { foreach (var (a, b) in bars) if (v >= a && v < b) return v - a < b - v ? a - 1 : b; return v; }
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int sx = Near(Mathf.Clamp(x, p.left, p.right - 1), p.mullions), sy = Near(Mathf.Clamp(y, p.top, p.bottom - 1), p.transoms);
                    var c = src[I(sx, sy)]; float f = y < 2 ? 0.72f : x == 0 || x == w - 1 ? 0.86f : 1f;
                    px[I(x, y)] = f < 1f ? Sample4Shop.Mul(c, f) : c;
                }
            Color32 G(Color32 c, float g)
            {
                if (c.r > c.b && Sample4Shop.Lum(c) > 150f) return c;
                byte B(byte v) => (byte)Mathf.RoundToInt(255f * Mathf.Pow(v / 255f, g));
                return new Color32(B(c.r), B(c.g), B(c.b), c.a);
            }
            float Mean(float g)
            {
                float s = 0f; int n = 0;
                for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) if (!p.IsFrame(x, y)) { s += Sample4Shop.Lum(G(px[I(x, y)], g)); n++; }
                return s / n;
            }
            before = Mean(1f);
            float lo = 0.2f, hi = 1f; for (int i = 0; i < 24; i++) { float m = (lo + hi) * 0.5f; if (Mean(m) > GlassLum) lo = m; else hi = m; }
            gamma = (lo + hi) * 0.5f; after = Mean(gamma);
            for (int i = 0; i < px.Length; i++) px[i] = G(px[i], gamma);
            return px;
        }

        /// <summary>前へ出す枠の絵（商店の店の窓）。元の絵の枠には、茶色い点と途切れた線があるので、元の絵の緑4色で引き直す：外の上と左の線 L、面 M、外の右と下の線 D、ガラス側の線 K、桟は L・M・K。</summary>
        public static Color32[] ShopFrame(Pattern p)
        {
            Color32 L = new Color32(0x51, 0x68, 0x4C, 255), M = new Color32(0x41, 0x5B, 0x41, 255), D = new Color32(0x2F, 0x42, 0x33, 255), K = new Color32(0x1D, 0x2D, 0x26, 255);
            int w = p.w, h = p.h; var px = new Color32[w * h];
            void Rect(int x0, int y0, int x1, int y1, Color32 c) { for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) px[(h - 1 - y) * w + x] = c; }
            Rect(0, 0, w - 1, h - 1, M);
            Rect(0, h - 1, w - 1, h - 1, D); Rect(w - 1, 0, w - 1, h - 1, D); Rect(0, 0, w - 1, 0, L); Rect(0, 0, 0, h - 1, L);
            Rect(p.left - 1, p.top - 1, p.right, p.top - 1, K); Rect(p.left - 1, p.top - 1, p.left - 1, p.bottom - 1, K); Rect(p.right, p.top - 1, p.right, p.bottom - 1, K);
            Rect(p.left - 1, p.bottom, p.right, p.bottom, L);
            foreach (var (a, b) in p.transoms) { Rect(p.left, a, p.right - 1, a, L); Rect(p.left, b - 1, p.right - 1, b - 1, K); }
            foreach (var (a, b) in p.mullions) { Rect(a, p.top, a, p.bottom - 1, L); Rect(a + 1, p.top, b - 2, p.bottom - 1, M); Rect(b - 1, p.top, b - 1, p.bottom - 1, K); }
            return px;
        }

        // ---- 形 ----

        /// <summary>窓1つ分の枠の形を足す。origin：窓の穴の、外から見た左下の点（壁の面の上）。枠の前の面と、ガラスの側を向く面（厚み）だけを作る。</summary>
        public static void AddFrame(PixelMeshBuilder b, int sub, Pattern p, Vector3 origin, Vector3 right, Vector3 normal)
        {
            List<int> Cuts(int a, int b0, int max, (int a, int b)[] bars) => new[] { 0, a, b0, max }.Concat(bars.SelectMany(r => new[] { r.a, r.b })).Distinct().OrderBy(v => v).ToList();
            var xs = Cuts(p.left, p.right, p.w, p.mullions); var ys = Cuts(p.top, p.bottom, p.h, p.transoms);
            int nx = xs.Count - 1, ny = ys.Count - 1;
            bool F(int i, int j) => p.IsFrame(xs[i], ys[j]);
            Vector3 V(float x, float y, float d) => origin + right * (x * Dot) + Vector3.up * ((p.h - y) * Dot) - normal * (d * Dot);
            Vector2 T(float x, float y) => new Vector2(x / p.w, 1f - y / p.h);
            // 前の面：となり合う枠の升目を、できるだけ大きな長方形にまとめる
            var used = new bool[nx, ny];
            for (int j = 0; j < ny; j++)
                for (int i = 0; i < nx; i++)
                {
                    if (used[i, j] || !F(i, j)) continue;
                    int i1 = i; while (i1 + 1 < nx && F(i1 + 1, j) && !used[i1 + 1, j]) i1++;
                    int j1 = j; while (j1 + 1 < ny && Enumerable.Range(i, i1 - i + 1).All(k => F(k, j1 + 1) && !used[k, j1 + 1])) j1++;
                    for (int a = i; a <= i1; a++) for (int c = j; c <= j1; c++) used[a, c] = true;
                    float x0 = xs[i], x1 = xs[i1 + 1], y0 = ys[j], y1 = ys[j1 + 1];
                    b.AddQuad(sub, V(x0, y1, FrameFront), V(x0, y0, FrameFront), V(x1, y0, FrameFront), V(x1, y1, FrameFront), T(x0, y1), T(x0, y0), T(x1, y0), T(x1, y1), normal);
                }
            // ガラスの升目の4辺：枠の厚みの面（ガラスの内側を向く）。絵は、枠の絵の、ガラスの所にある1色の所から取る
            float back = FrameFront + FrameThickness; Vector2 uv = T(p.left + 3, p.top + 3); Vector2 du = new Vector2(3f / p.w, 0f), dv = new Vector2(0f, -3f / p.h);
            void Side(Vector3 a, Vector3 a2, Vector3 c2, Vector3 c, Vector3 n) => b.AddQuad(sub, a, a2, c2, c, uv, uv + dv, uv + du + dv, uv + du, n);
            for (int i = 0; i < nx; i++)
                for (int j = 0; j < ny; j++)
                {
                    if (F(i, j)) continue;
                    float x0 = xs[i], x1 = xs[i + 1], y0 = ys[j], y1 = ys[j + 1];
                    float low = p.solidBottom && y1 == p.bottom ? Recess : back;
                    Side(V(x0, y1, FrameFront), V(x0, y0, FrameFront), V(x0, y0, back), V(x0, y1, back), right);
                    Side(V(x1, y1, FrameFront), V(x1, y0, FrameFront), V(x1, y0, back), V(x1, y1, back), -right);
                    Side(V(x0, y0, FrameFront), V(x1, y0, FrameFront), V(x1, y0, back), V(x0, y0, back), Vector3.down);
                    Side(V(x0, y1, FrameFront), V(x1, y1, FrameFront), V(x1, y1, low), V(x0, y1, low), Vector3.up);
                }
        }

        /// <summary>枠のメッシュを保存し、建物の Prefab の子「窓の枠」にする（前の物は消す）。返り値は三角形の数。</summary>
        public static int SaveFrames(PixelMeshBuilder b, Material[] mats, string name)
        {
            string mp = $"{Sample4Shop.Folder}/{name}_Frames_Mesh.asset", prefab = $"{PixelAssetUtil.PrefabFolder}/{name}.prefab";
            if (AssetDatabase.LoadAssetAtPath<Object>(mp) != null) AssetDatabase.DeleteAsset(mp);
            var used = b.KeepUsed(mats); var mesh = PixelAssetUtil.SaveMesh(b, mp);
            SetChild(prefab, FrameChild, mesh, used);
            return mesh.triangles.Length / 3;
        }

        /// <summary>Prefab の子（名前 child）を、このメッシュで置き直す。</summary>
        public static void SetChild(string prefab, string child, Mesh mesh, Material[] mats)
        {
            var root = PrefabUtility.LoadPrefabContents(prefab);
            try
            {
                var old = root.transform.Find(child); if (old != null) Object.DestroyImmediate(old.gameObject);
                var go = new GameObject(child); go.transform.SetParent(root.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh; go.AddComponent<MeshRenderer>().sharedMaterials = mats;
                PrefabUtility.SaveAsPrefabAsset(root, prefab);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
    }

    /// <summary>
    /// 2026-12-17 商店 E1 に、窓の決まり W4 を当てた版（Sea2_Shop_S4W4）。E1 の設定値を写し、窓（2階・左・裏・右の窓と、店の窓）だけを変える。E1・部品・CafeBuilder は変えない。
    /// メニュー「PixelCity > 作り込みの見本（4枚比べ） > 商店の窓 W4 を作る」。そのあと「… > 試験用のシーンを作る」。
    /// </summary>
    public static class Sample4ShopW
    {
        const float Dot = 1f / PixelAssetUtil.DotsPerUnit;
        public const string Name = "Sea2_Shop_S4W4";

        [MenuItem("PixelCity/作り込みの見本（4枚比べ）/商店の窓 W4 を作る")]
        static void Menu() => Debug.Log("[PixelCity] " + Build());

        public static string Build()
        {
            var log = new List<string>(); var c3 = CornerC3.Materials(); string F = Sample4Shop.Folder, e1 = Sample4ShopE.Names[0];
            foreach (var old in new[] { $"{F}/{Name}_Mesh.asset", $"{F}/{Name}_Lights_Mesh.asset", $"{F}/{Name}_Edges.asset", $"{CornerC3.MeshFolder}/{Name}_Parts_Mesh.asset" })
                if (AssetDatabase.LoadAssetAtPath<Object>(old) != null) AssetDatabase.DeleteAsset(old);
            var e = AssetDatabase.LoadAssetAtPath<CafeSpec>($"{F}/{e1}_Spec.asset");
            string path = $"{F}/{Name}_Spec.asset"; var s = AssetDatabase.LoadAssetAtPath<CafeSpec>(path);
            if (s == null) { s = ScriptableObject.CreateInstance<CafeSpec>(); AssetDatabase.CreateAsset(s, path); }
            EditorUtility.CopySerialized(e, s); s.name = Name + "_Spec";

            s.recessDepth = Sample4Window.Recess * Dot; // 扉は doorRecessDepth（24）なので変わらない
            var pat = Sample4Window.ShopWin; var tex = e.shopWindowMaterial.GetTexture("_BaseMap") as Texture2D;
            var glass = Sample4Window.Glass(LookTestP4Builder.ReadPixels(tex), pat, out float before, out float after, out float gamma);
            s.windowMaterial = Sample4Window.SmallGlass;
            s.shopWindowMaterial = Sample4ShopE.Save("ShopW4_ShopWindow", "window_shop_w4", e.shopWindowMaterial, glass, tex, log, $"ガラスの平均の明るさ {before:F0} → {after:F0}（γ{gamma:F2}）");
            var frameMat = Sample4ShopE.Save("ShopFrame_ShopWindow", "windowframe_shop", e.shopWindowMaterial, Sample4Window.ShopFrame(pat), tex, log, "前へ出す枠（緑4色で引き直し）");
            EditorUtility.SetDirty(s);

            CafeBuilder.Build(s);
            CornerC3.CafeParts(s, Name, c3, false, false); Sample4Shop.ShopLights(Name, -0.03f, c3); // E1 と同じ小物と灯り
            string edges = Sample4Shop.PartialEdges(Name), prefab = $"{PixelAssetUtil.PrefabFolder}/{Name}.prefab";
            string attach = BuildingParts.Attach(null, s, prefab, Sample4ShopE.Places(s), out _, true);
            var b = new PixelMeshBuilder(2);
            foreach (var o in s.openings)
            {
                if (o.kind != CafeOpeningKind.Window && o.kind != CafeOpeningKind.ShopWindow) continue;
                bool shop = o.kind == CafeOpeningKind.ShopWindow; var (origin, right, normal) = Sample4CafeW.Frame(s, o, shop);
                Sample4Window.AddFrame(b, shop ? 1 : 0, shop ? pat : Sample4Window.Small, origin, right, normal);
            }
            int frames = Sample4Window.SaveFrames(b, new[] { Sample4Window.SmallFrame, frameMat }, Name);
            AssetDatabase.SaveAssets();
            int T(string n) => Sample4Shop.Triangles(AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/{n}.prefab"));
            log.Insert(0, $"{Name}：三角形 {T(Name)}（E1 {T(e1)}、うち枠 {frames}）、{edges}、{attach}");
            return string.Join("\n  ", log);
        }
    }
}
