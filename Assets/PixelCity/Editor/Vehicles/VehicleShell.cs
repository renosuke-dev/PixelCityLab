using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 塊C（2026-12-08 Phase 2 光の反映と街角の作り込み）：車を、1つのつながった殻（から）として作る。今の車（VehicleBuilder の箱を重ねた形）は残し、別の名前（_C2）で作る。
    /// 作り方：
    /// - Codex の原案（三面図：横・上・前・後ろ）を Pipeline で整形した4枚の絵（1マス256ドット、背景は透明）から、形を読み取る。
    ///   横の図の輪郭 → 長さの位置ごとの屋根の高さ（ボンネット → 窓 → 屋根 → 後ろの窓 → トランクが、1本の線でつながる）。
    ///   上の図の輪郭 → 長さの位置ごとの幅（前後の角の丸み）。前の図の輪郭 → 高さごとの幅の絞り（上へ行くほど細い窓まわり）。
    ///   タイヤ：横の図で、輪郭の下の端が地面に届く列のまとまり → タイヤの位置と大きさ。その上を、半径＋3ドットの円で切り欠く（フェンダー）。
    /// - 長さの方向に STEP ドットおきに断面を作り、となりの断面と四角形でつなぐ（1枚の殻。前と後ろの端は、断面の形の板でふさぐ）。
    ///   断面＝左の側面（下から上へ LEVELS 段）→ 上の面（左から右へ TOPSEG 段）→ 右の側面（上から下へ）。
    /// - 絵の貼り方：面の向きでいちばん近い図を選ぶ（横向きの面＝横の図、上向き＝上の図、前向き＝前の図、後ろ向き＝後ろの図）。図の中の位置は、面の位置をそのまま写す（引き伸ばしなし）。
    /// - 面の向き（法線）は、四角形ごとに平ら（なめらかにしない。前回の「ドット絵の車」と同じ考え方）。
    /// - 窓・ライト・格子・ドアの継ぎ目などは、絵に描かれた物（形は足さない）。タイヤは円柱（横の面は横の図の絵、接地面は暗い色）。
    /// </summary>
    public static class VehicleShell
    {
        public const int Dpu = 256;
        const int STEP = 3, LEVELS = 5, TOPSEG = 4; // 2026-12-08：段を減らして、平らな面の帯を太く（8・6 では細い帯の縞が出た）
        public const string TexFolder = PixelAssetUtil.TextureFolder + "/Vehicles";
        public const string MeshFolder = PixelAssetUtil.ModelFolder + "/Vehicles";

        sealed class View { public int w, h; public bool[] on; public Color32[] px; public bool On(int x, int y) => x >= 0 && y >= 0 && x < w && y < h && on[y * w + x]; }

        static View Load(string file)
        {
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            t.LoadImage(File.ReadAllBytes(file));
            var px = t.GetPixels32(); int w = t.width, h = t.height; Object.DestroyImmediate(t);
            // GetPixels32 は下の行から。上の行から並べ直す
            var flip = new Color32[px.Length];
            for (int y = 0; y < h; y++) System.Array.Copy(px, (h - 1 - y) * w, flip, y * w, w);
            return new View { w = w, h = h, px = flip, on = flip.Select(c => c.a > 128).ToArray() };
        }

        /// <summary>車を作る。kind：絵の名前（car_sedan など。{kind}_c2_side.png ほか4枚）。name：Prefab の名前。tint：車体の色を変えた絵の頭（null なら元の絵）。</summary>
        public static string Build(string kind, string name, string tint = null, int tireRadiusDots = 19)
        {
            string pre = $"{TexFolder}/{kind}_c2" + (tint != null ? "_" + tint : "");
            var side = Load(pre + "_side.png"); var top = Load(pre + "_top.png"); var front = Load(pre + "_front.png"); var back = Load(pre + "_back.png");
            float D = 1f / Dpu;
            float L = side.w * D, H = side.h * D, W = top.h * D;
            // ---- 横の図：列ごとの屋根の高さ、下の端 ----
            int[] topRow = new int[side.w], botRow = new int[side.w];
            for (int x = 0; x < side.w; x++)
            {
                topRow[x] = -1; botRow[x] = -1;
                for (int y = 0; y < side.h; y++) if (side.On(x, y)) { if (topRow[x] < 0) topRow[x] = y; botRow[x] = y; }
            }
            // タイヤ：下の端が地面（下から2ドット以内）に届く列のまとまり
            var wheels = new List<(float cx, float r)>();
            for (int x = 0; x < side.w;)
            {
                if (botRow[x] >= side.h - 2) { int x0 = x; while (x < side.w && botRow[x] >= side.h - 2) x++; int x1 = x - 1; if (x1 - x0 >= 4) wheels.Add(((x0 + x1) * 0.5f, tireRadiusDots)); /* 位置は接地の列のまとまりの中心、半径は実物の大きさから（引数） */ }
                else x++;
            }
            // 敷居（車体の下の端）：タイヤのあいだの列の、下の端の中央値
            var mid = new List<int>();
            for (int x = 0; x < side.w; x++) if (topRow[x] >= 0 && wheels.All(wh => Mathf.Abs(x - wh.cx) > wh.r + 6)) mid.Add(botRow[x]);
            mid.Sort(); int sillRow = mid.Count > 0 ? mid[mid.Count / 2] : side.h - 10;
            float sillY = (side.h - 1 - sillRow) * D;
            float Bottom(float xImg)
            {
                int xi = Mathf.Clamp(Mathf.RoundToInt(xImg), 0, side.w - 1);
                float b = Mathf.Max(sillY, botRow[xi] >= 0 && botRow[xi] < side.h - 2 ? (side.h - 1 - botRow[xi]) * D : sillY);
                foreach (var wh in wheels)
                {
                    float rr = (wh.r + 3f), dx = xImg - wh.cx;
                    if (Mathf.Abs(dx) < rr) b = Mathf.Max(b, (wh.r + Mathf.Sqrt(rr * rr - dx * dx)) * D);
                }
                return b;
            }
            // 屋根の高さは、前後2列の平均でならす（1ドットの段で、断面ごとに高さが揺れないように）
            float Top(float xImg) { int xi = Mathf.Clamp(Mathf.RoundToInt(xImg), 0, side.w - 1); float s = 0; int n = 0; for (int k = -2; k <= 2; k++) { int xx = xi + k; if (xx < 0 || xx >= side.w || topRow[xx] < 0) continue; s += (side.h - topRow[xx]) * D; n++; } return n > 0 ? s / n : sillY; }
            // ---- 上の図：列ごとの、車体の幅の範囲（ドアミラーの出っぱりを除くため、前後 7列の中央値）----
            var tc = new float[top.w]; var th = new float[top.w];
            {
                var y0s = new float[top.w]; var y1s = new float[top.w];
                for (int x = 0; x < top.w; x++) { int a = -1, c = -1; for (int y = 0; y < top.h; y++) if (top.On(x, y)) { if (a < 0) a = y; c = y; } y0s[x] = a; y1s[x] = c; }
                for (int x = 0; x < top.w; x++)
                {
                    var wa = new List<float>(); var wb = new List<float>();
                    for (int k = -7; k <= 7; k++) { int xx = x + k; if (xx < 0 || xx >= top.w || y0s[xx] < 0) continue; wa.Add(y0s[xx]); wb.Add(y1s[xx]); }
                    if (wa.Count == 0) { tc[x] = top.h * 0.5f; th[x] = 0f; continue; }
                    wa.Sort(); wb.Sort(); float a0 = Mathf.Max(wa[wa.Count / 2], y0s[x] < 0 ? wa[wa.Count / 2] : y0s[x]), a1 = Mathf.Min(wb[wb.Count / 2], y1s[x] < 0 ? wb[wb.Count / 2] : y1s[x]);
                    tc[x] = (a0 + a1 + 1f) * 0.5f; th[x] = Mathf.Max(0f, (a1 - a0 + 1f) * 0.5f);
                }
            }
            int TopCol(float xImg) => Mathf.Clamp(Mathf.RoundToInt(xImg * top.w / (float)side.w), 0, top.w - 1);
            float HalfW(float xImg) => th[TopCol(xImg)] * D;
            // ---- 前・後ろの図：高さごとの幅（ミラーを除くため上下5行の中央値）。いちばん広い所＝1 ----
            (float[] fwm, float fmax, float fcen, float fhalf) Rows(View v)
            {
                var fw = new float[v.h]; var fcs = new float[v.h];
                for (int y = 0; y < v.h; y++) { int x0 = -1, x1 = -1; for (int x = 0; x < v.w; x++) if (v.On(x, y)) { if (x0 < 0) x0 = x; x1 = x; } fw[y] = x0 < 0 ? 0 : x1 - x0 + 1; fcs[y] = x0 < 0 ? v.w * 0.5f : (x0 + x1 + 1) * 0.5f; }
                var m = new float[v.h];
                for (int y = 0; y < v.h; y++) { var win = new List<float>(); for (int k = -5; k <= 5; k++) if (y + k >= 0 && y + k < v.h) win.Add(fw[y + k]); win.Sort(); m[y] = win[win.Count / 2]; }
                int best = 0; for (int y = 1; y < v.h; y++) if (m[y] > m[best]) best = y;
                return (m, Mathf.Max(1f, m[best]), fcs[best], m[best] * 0.5f);
            }
            var fr = Rows(front); var bk = Rows(back);
            float Taper(float y) { int row = Mathf.Clamp(Mathf.RoundToInt(front.h - 1 - y / H * front.h), 0, front.h - 1); return Mathf.Clamp(fr.fwm[row] / fr.fmax, 0.55f, 1f); }
            float maxHw = 0f; for (int x = 0; x < side.w; x++) maxHw = Mathf.Max(maxHw, HalfW(x));

            // ---- 断面をつなぐ ----
            var b = new PixelMeshBuilder(5); // 0 横、1 上、2 前、3 後ろ、4 タイヤの接地面
            int nS = side.w / STEP + 1;
            var sections = new List<Vector3[]>();
            for (int s = 0; s < nS; s++)
            {
                float xImg = Mathf.Min(s * STEP, side.w - 1) + 0.5f;
                float z = L * 0.5f - xImg * D; // 前が +Z
                float y0 = Bottom(xImg), y1 = Mathf.Max(y0 + D, Top(xImg)), hw = HalfW(xImg);
                var pts = new List<Vector3>();
                for (int j = 0; j <= LEVELS; j++) { float y = Mathf.Lerp(y0, y1, j / (float)LEVELS); pts.Add(new Vector3(-hw * Taper(y), y, z)); }
                float topHw = hw * Taper(y1);
                for (int j = 1; j < TOPSEG; j++) { float t = j / (float)TOPSEG; float x = Mathf.Lerp(-topHw, topHw, t); pts.Add(new Vector3(x * 0.92f, y1 + D * 2f * Mathf.Sin(t * Mathf.PI) * 0f, z)); }
                for (int j = LEVELS; j >= 0; j--) { var p = pts[j]; pts.Add(new Vector3(-p.x, p.y, z)); }
                sections.Add(pts.ToArray());
            }
            Vector2 UV(int sub, Vector3 p)
            {
                switch (sub)
                {
                    case 0: return new Vector2((L * 0.5f - p.z) / L, p.y / H);                          // 横：前が左
                    case 1: { float xImg = (L * 0.5f - p.z) / D; int c = TopCol(xImg); float hw = Mathf.Max(D, th[c] * D); return new Vector2((L * 0.5f - p.z) / L, 1f - (tc[c] + p.x / hw * th[c]) / top.h); } // 上：前が左。列ごとの車体の幅に合わせる
                    case 2: return new Vector2((fr.fcen - p.x / maxHw * fr.fhalf) / front.w, p.y / H); // 前：いちばん広い所の幅を、車体の幅に合わせる
                    default: return new Vector2((bk.fcen + p.x / maxHw * bk.fhalf) / back.w, p.y / H);  // 後ろ
                }
            }
            int Pick(Vector3 n)
            {
                // 横の図をやや優先（横の図は窓・ドア・肩の線まで描かれていて、いちばん情報が多い）。前・後ろの図は、ほぼ垂直な面（格子、ライト、バンパー）だけ
                float ax = Mathf.Abs(n.x), ay = n.y, az = Mathf.Abs(n.z);
                if (ax >= 0.45f && ax * 1.3f >= ay && ax * 1.3f >= az) return 0;
                if (az >= 0.6f && az >= ay * 1.2f) return n.z > 0 ? 2 : 3;
                if (ay >= ax && ay >= az) return 1;
                if (az > ax) return n.z > 0 ? 2 : 3;
                return 0;
            }
            void Quad(Vector3 a, Vector3 bb, Vector3 c, Vector3 d)
            {
                var n = Vector3.Cross(bb - a, d - a); if (n.sqrMagnitude < 1e-12f) n = Vector3.Cross(c - bb, a - bb);
                if (n.sqrMagnitude < 1e-12f) return;
                var qc = (a + bb + c + d) * 0.25f; var outward = qc - new Vector3(0f, (sillY + H) * 0.4f, qc.z);
                if (Vector3.Dot(n, outward) < 0f) n = -n;
                n.Normalize(); int sub = Pick(n);
                b.AddQuad(sub, a, bb, c, d, UV(sub, a), UV(sub, bb), UV(sub, c), UV(sub, d), n);
            }
            for (int s = 0; s + 1 < sections.Count; s++)
            {
                var A = sections[s]; var B = sections[s + 1]; // A が前
                for (int k = 0; k + 1 < A.Length; k++) Quad(B[k], B[k + 1], A[k + 1], A[k]);
            }
            // 前と後ろの端をふさぐ（断面の形の板）
            void Cap(Vector3[] sec, bool isFront)
            {
                var c = sec.Aggregate(Vector3.zero, (acc, v) => acc + v) / sec.Length;
                int sub = isFront ? 2 : 3;
                for (int k = 0; k + 1 < sec.Length; k++)
                {
                    var p0 = sec[k]; var p1 = sec[k + 1];
                    b.AddTriangle(sub, c, p0, p1, UV(sub, c), UV(sub, p0), UV(sub, p1), isFront ? Vector3.forward : Vector3.back);
                }
            }
            Cap(sections[0], true); Cap(sections[sections.Count - 1], false);
            // ---- タイヤ ----
            float tireW = 26 * D;
            foreach (var wh in wheels)
            {
                float z = L * 0.5f - wh.cx * D, r = wh.r * D, hwAt = HalfW(wh.cx);
                foreach (float sx in new[] { -1f, 1f })
                {
                    float xo = sx * (hwAt - 2 * D), xi = xo - sx * tireW;
                    const int N = 16;
                    for (int i = 0; i < N; i++)
                    {
                        float a0 = i * Mathf.PI * 2f / N, a1 = (i + 1) * Mathf.PI * 2f / N;
                        Vector3 P(float x, float a) => new Vector3(x, r + Mathf.Sin(a) * r, z + Mathf.Cos(a) * r);
                        // 外の面（横の図の絵）
                        var c0 = new Vector3(xo, r, z); var e0 = P(xo, a0); var e1 = P(xo, a1);
                        b.AddTriangle(0, c0, e0, e1, UV(0, c0), UV(0, e0), UV(0, e1), new Vector3(sx, 0f, 0f));
                        // 接地面
                        var i0 = P(xi, a0); var i1 = P(xi, a1);
                        var uv0 = new Vector2(0, 0); var uv1 = new Vector2(1, 0); var uv2 = new Vector2(1, 1); var uv3 = new Vector2(0, 1);
                        float am = (a0 + a1) * 0.5f; b.AddQuad(4, e0, e1, i1, i0, uv0, uv1, uv2, uv3, new Vector3(0f, Mathf.Sin(am), Mathf.Cos(am)));
                    }
                }
            }
            if (!AssetDatabase.IsValidFolder(MeshFolder)) AssetDatabase.CreateFolder(PixelAssetUtil.ModelFolder, "Vehicles");
            var mats = new[]
            {
                Mat($"M_{name}_Side", pre + "_side.png"), Mat($"M_{name}_Top", pre + "_top.png"), Mat($"M_{name}_Front", pre + "_front.png"), Mat($"M_{name}_Back", pre + "_back.png"),
                CornerBuilder.Lit("M_C2_Tire", "Corner/paint_metal_c2.png", new Color32(0x26, 0x27, 0x2A, 0xFF), 0.1f),
            };
            var mesh = PixelAssetUtil.SaveMesh(b, $"{MeshFolder}/{name}_Mesh.asset");
            var go = PixelAssetUtil.SavePrefab($"{PixelAssetUtil.PrefabFolder}/{name}.prefab", mesh, mats);
            return $"{name}：長さ {L * 4f:F2}m・幅 {W * 4f:F2}m・高さ {H * 4f:F2}m、断面 {sections.Count}、タイヤ {wheels.Count}（{string.Join("・", wheels.Select(w => $"位置{w.cx:F0} 半径{w.r:F0}ドット"))}）、敷居 {sillY / D:F0}ドット、三角形 {mesh.triangles.Length / 3}";
        }

        static Material Mat(string name, string texPath)
        {
            string rel = texPath.Substring(PixelAssetUtil.TextureFolder.Length + 1);
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            if (tex != null) PixelDensitySettings.Set(tex, Dpu);
            var m = CornerBuilder.Lit(name, rel, Color.white, 0.35f);
            m.SetFloat("_AlphaClip", 0f);
            EditorUtility.SetDirty(m);
            return m;
        }
    }
}
