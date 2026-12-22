using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-18 建物の作りの仕組み：窓の決まり W4 の道具（2026-12-17 の Sample4Window を移した物。中身は同じ）。
    /// 決まりの数字（ガラスの面・枠の前の面・厚み・ガラスの絵の明るさ）は BuildingRules。ガラスの絵の γ は、絵ごとに、決まりの明るさになる値を計算で求める。
    /// 枠の位置は、絵ごとの表（Pattern）で持つ。
    /// </summary>
    public static class WindowKit
    {
        const float Dot = 1f / PixelAssetUtil.DotsPerUnit;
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
        /// <summary>商店の店の窓（96×64）：外の枠 8（下は 7）、縦の桟 3 が2本、上のほうの横の桟 4。カフェの店の窓とは位置が違う。</summary>
        public static readonly Pattern ShopWin = new Pattern { w = 96, h = 64, left = 8, top = 8, right = 88, bottom = 57, mullions = new[] { (32, 35), (61, 64) }, transoms = new[] { (15, 19) }, solidBottom = true };
        /// <summary>カフェの店の窓（96×64）：外の枠 3、縦の桟2本（3 と 2）、下の枠と腰 17。</summary>
        public static readonly Pattern CafeWin = new Pattern { w = 96, h = 64, left = 3, top = 3, right = 93, bottom = 47, mullions = new[] { (31, 34), (63, 65) }, solidBottom = true };

        /// <summary>2026-12-18 モダンな家：窓の種類（絵・枠の表・枠の絵の組）。大きさ（ドット）は、枠の表の w・h。</summary>
        /// <summary>pattern が空の種類は、枠を付けない（2026-12-23：集会所の2枚扉）。</summary>
        public sealed class Style { public string name; public Pattern pattern; public Material glass, frame; }

        public static Material Mat(string name) => AssetDatabase.LoadAssetAtPath<Material>($"{Sample4Scene.MatFolder}/{name}.mat");
        /// <summary>32×48 の窓の、ガラスの絵と枠の絵：カフェの W4 と同じ材質（元の絵が同じ）。</summary>
        public static Material SmallGlass => Mat("M_S4E_CafeW4_Window");
        public static Material SmallFrame => Mat("M_S4E_CafeFrame_Window");

        // ---- 絵 ----

        /// <summary>ガラスの絵：枠の画素を、となりのガラスの色で埋め、くぼみの暗さを付け、平均の明るさが lum（決まりの glassLum）になるまで明るくする（もともと明るい暖かい色は変えない。カフェの W4 と同じ作り方）。</summary>
        public static Color32[] Glass(Color32[] src, Pattern p, float lum, out float before, out float after, out float gamma)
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
            float lo = 0.2f, hi = 1f; for (int i = 0; i < 24; i++) { float m = (lo + hi) * 0.5f; if (Mean(m) > lum) lo = m; else hi = m; }
            gamma = (lo + hi) * 0.5f; after = Mean(gamma);
            for (int i = 0; i < px.Length; i++) px[i] = G(px[i], gamma);
            return px;
        }

        /// <summary>前へ出す枠の絵（商店の店の窓）。元の絵の枠には、茶色い点と途切れた線があるので、元の絵の緑4色で引き直す：外の上と左の線 L、面 M、外の右と下の線 D、ガラス側の線 K、桟は L・M・K。</summary>
        public static Color32[] ShopFrame(Pattern p)
        {
            return Frame(p, new Color32(0x51, 0x68, 0x4C, 255), new Color32(0x41, 0x5B, 0x41, 255), new Color32(0x2F, 0x42, 0x33, 255), new Color32(0x1D, 0x2D, 0x26, 255));
        }

        /// <summary>枠の絵を、4色で引く（2026-12-18：商店の緑の枠の引き方を、色を選べる形にした）。L：外の上と左の線、M：面、D：外の右と下の線、K：ガラス側の線。</summary>
        public static Color32[] Frame(Pattern p, Color32 L, Color32 M, Color32 D, Color32 K)
        {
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
        public static void AddFrame(PixelMeshBuilder b, int sub, Pattern p, Vector3 origin, Vector3 right, Vector3 normal, BuildingRules rules)
        {
            float FrameFront = rules.frameFront, FrameThickness = rules.frameThickness, Recess = rules.glassRecess;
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
}
