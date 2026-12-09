using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-09 車の窓とミラー 塊C：校舎（School02_C3）の時計を、街の時刻に合わせて動かす。
    /// - 文字盤：今の時計の絵（part_school2_clock_c3、36×36ドット）から、針の画素（中心につながる暗い画素）を消した絵（part_school2_clockface_c3）を作る。
    ///   針と重なって消えた時の目盛りは、左右反対の時の目盛りを写して戻す。消した所は、まわり 5×5 ドットの明るい画素の中央の色で埋める。
    /// - 針：長い針・短い針・軸は、色が一様な小さな板（今の時計の絵の、針の暗い画素の色を貼る）。回すのは板なので、ドットがにじまず、欠けない。
    /// - 校舎の Prefab には、子「時計（針が動く）」を足すだけ（校舎の形・壁の小物のメッシュは作り直さない。今の時計の絵の 0.25ドット手前に、文字盤の板を重ねる）。
    /// - 夜は、設備の光と同じ明るさの決まりで、文字盤をうっすら発光させる（PixelCity.SchoolClock）。
    /// </summary>
    public static class SchoolClockC3
    {
        const float Dot = 1f / PixelAssetUtil.DotsPerUnit;
        public const string Child = "時計（針が動く）";
        const string Src = "Corner3/part_school2_clock_c3.png", FaceTex = "Corner3/part_school2_clockface_c3.png";

        [MenuItem("PixelCity/街角の作り込み3/校舎の時計の針を動かす（2026-12-09 塊C）")]
        public static void Menu() => Debug.Log("[PixelCity] " + Build());

        static Color32[] Read(string rel, out int w, out int h)
        {
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            t.LoadImage(File.ReadAllBytes($"{PixelAssetUtil.TextureFolder}/{rel}"));
            var px = t.GetPixels32(); w = t.width; h = t.height; Object.DestroyImmediate(t);
            var o = new Color32[px.Length];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) o[y * w + x] = px[(h - 1 - y) * w + x]; // 上の行から
            return o;
        }

        static float Luma(Color32 c) => 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;

        /// <summary>文字盤の絵を作る。戻り値：消した針の画素、戻した目盛り、針の色の画素（元の絵の上からの x, y）。</summary>
        public static (int removed, int ticks, Vector2Int handTexel) MakeFace()
        {
            var px = Read(Src, out int w, out int h);
            var c = new Vector2((w - 1) * 0.5f, (h - 1) * 0.5f);
            float R(int x, int y) => Vector2.Distance(new Vector2(x, y), c);
            bool Dark(Color32 p) => p.a > 128 && Luma(p) < 110f;
            // 文字盤の内側の半径（縁の暗い輪の内側）：中心から右へ、最初に暗い画素が 2つ続く所の手前
            float rim = w * 0.5f - 2f;
            for (int x = Mathf.CeilToInt(c.x) + 4; x < w - 1; x++) { int y = Mathf.RoundToInt(c.y); if (Dark(px[y * w + x]) && Dark(px[y * w + x + 1]) && x - c.x > w * 0.36f) { rim = x - c.x - 0.5f; break; } }
            // 針：中心の 3×3 から、暗い画素をたどってつながる所（縁の輪の内側だけ）
            var hand = new bool[w * h]; var q = new Queue<Vector2Int>();
            for (int y = Mathf.FloorToInt(c.y) - 1; y <= Mathf.CeilToInt(c.y) + 1; y++) for (int x = Mathf.FloorToInt(c.x) - 1; x <= Mathf.CeilToInt(c.x) + 1; x++) if (Dark(px[y * w + x])) { hand[y * w + x] = true; q.Enqueue(new Vector2Int(x, y)); }
            while (q.Count > 0)
            {
                var p = q.Dequeue();
                for (int dy = -1; dy <= 1; dy++) for (int dx = -1; dx <= 1; dx++)
                {
                    int x = p.x + dx, y = p.y + dy; if (x < 0 || y < 0 || x >= w || y >= h) continue;
                    int i = y * w + x; if (hand[i] || !Dark(px[i]) || R(x, y) > rim - 0.5f) continue;
                    hand[i] = true; q.Enqueue(new Vector2Int(x, y));
                }
            }
            // 針のふちの、文字盤より少し暗い画素（なめらかにした針の縁）も、針に含める（隣り合う所を 2回たどる）
            {
                var lum = Enumerable.Range(0, w * h).Where(i => !hand[i] && px[i].a > 128 && !Dark(px[i]) && R(i % w, i / w) < rim).Select(i => Luma(px[i])).OrderBy(v => v).ToList();
                float faceL = lum.Count > 0 ? lum[lum.Count / 2] : 200f;
                for (int pass = 0; pass < 2; pass++)
                {
                    var add = new List<int>();
                    for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
                    {
                        int i = y * w + x; if (hand[i] || px[i].a < 128 || R(x, y) > rim - 1.5f || Luma(px[i]) > faceL - 18f) continue;
                        bool near = false; for (int dy = -1; dy <= 1 && !near; dy++) for (int dx = -1; dx <= 1; dx++) { int xx = x + dx, yy = y + dy; if (xx >= 0 && yy >= 0 && xx < w && yy < h && hand[yy * w + xx]) { near = true; break; } }
                        if (near) add.Add(i);
                    }
                    foreach (int i in add) hand[i] = true;
                }
            }
            // 針の色：中心にいちばん近い、いちばん暗い画素
            var ht = Enumerable.Range(0, w * h).Where(i => hand[i]).OrderBy(i => R(i % w, i / w) > 2.5f ? 1 : 0).ThenBy(i => Luma(px[i])).First();
            var handTexel = new Vector2Int(ht % w, ht / w);
            // 消す：まわり 5×5 の、針でも暗くもない画素の中央の色
            var o = (Color32[])px.Clone(); int removed = 0;
            var faceAll = Enumerable.Range(0, w * h).Where(i => !hand[i] && px[i].a > 128 && !Dark(px[i]) && R(i % w, i / w) < rim).Select(i => px[i]).ToList();
            Color32 Med(List<Color32> l) { var rr = l.Select(p => p.r).OrderBy(v => v).ToList(); var gg = l.Select(p => p.g).OrderBy(v => v).ToList(); var bb = l.Select(p => p.b).OrderBy(v => v).ToList(); return new Color32(rr[l.Count / 2], gg[l.Count / 2], bb[l.Count / 2], 255); }
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
            {
                if (!hand[y * w + x]) continue;
                var nb = new List<Color32>();
                for (int dy = -2; dy <= 2; dy++) for (int dx = -2; dx <= 2; dx++) { int xx = x + dx, yy = y + dy; if (xx < 0 || yy < 0 || xx >= w || yy >= h) continue; int j = yy * w + xx; if (!hand[j] && px[j].a > 128 && !Dark(px[j]) && R(xx, yy) < rim) nb.Add(px[j]); }
                o[y * w + x] = nb.Count > 0 ? Med(nb) : Med(faceAll); removed++;
            }
            // 目盛り：残った暗い画素（縁の内側）の、中心からの距離の中央を目盛りの半径とし、12の時の位置に目盛りがなければ、左右反対の時から写す
            var tickPx = Enumerable.Range(0, w * h).Where(i => !hand[i] && Dark(px[i]) && R(i % w, i / w) < rim - 0.5f).ToList();
            int ticks = 0;
            if (tickPx.Count > 0)
            {
                float rt = tickPx.Select(i => R(i % w, i / w)).OrderBy(v => v).ElementAt(tickPx.Count / 2);
                Vector2 At(int hr) { float a = hr * Mathf.PI / 6f; return c + new Vector2(Mathf.Sin(a), -Mathf.Cos(a)) * rt; }
                bool Has(int hr) { var p = At(hr); return tickPx.Any(i => Vector2.Distance(new Vector2(i % w, i / w), p) < 1.8f) && !hand[Mathf.RoundToInt(p.y) * w + Mathf.RoundToInt(p.x)]; }
                for (int hr = 0; hr < 12; hr++)
                {
                    if (Has(hr)) continue;
                    int mh = (12 - hr) % 12; if (!Has(mh)) continue;
                    var pm = At(mh); var pt = At(hr);
                    foreach (int i in tickPx)
                    {
                        var d = new Vector2(i % w, i / w) - pm; if (d.magnitude > 1.8f) continue;
                        int x = Mathf.RoundToInt(pt.x - d.x), y = Mathf.RoundToInt(pt.y + d.y); // 左右反対
                        if (x >= 0 && y >= 0 && x < w && y < h) o[y * w + x] = px[i];
                    }
                    ticks++;
                }
            }
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var up = new Color32[w * h]; for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) up[(h - 1 - y) * w + x] = o[y * w + x];
            tex.SetPixels32(up); tex.Apply();
            File.WriteAllBytes($"{PixelAssetUtil.TextureFolder}/{FaceTex}", tex.EncodeToPNG()); Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset($"{PixelAssetUtil.TextureFolder}/{FaceTex}");
            return (removed, ticks, handTexel);
        }

        public static string Build()
        {
            var (removed, ticks, ht) = MakeFace();
            const int TW = 36, TH = 36;
            var face = PixelAssetUtil.EnsureCutoutMaterial("M_C3_School2ClockFace", FaceTex, 0.25f);
            face.EnableKeyword("_EMISSION"); face.SetColor("_EmissionColor", Color.black); face.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            EditorUtility.SetDirty(face);
            var handMat = AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/M_C3_School2Clock.mat"); // 今の時計の絵（針の暗い画素の色を貼る）
            var huv = new Vector2((ht.x + 0.5f) / TW, (TH - ht.y - 0.5f) / TH);
            if (!AssetDatabase.IsValidFolder(SchoolC3.Folder)) AssetDatabase.CreateFolder(PixelAssetUtil.ModelFolder, "School3");
            // 文字盤の板（36×36ドット、中心が原点、−z を向く）
            var fb = new PixelMeshBuilder(1);
            float s = 18 * Dot;
            fb.AddQuad(0, new Vector3(-s, -s, 0), new Vector3(-s, s, 0), new Vector3(s, s, 0), new Vector3(s, -s, 0), new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0), Vector3.back);
            var faceMesh = PixelAssetUtil.SaveMesh(fb, $"{SchoolC3.Folder}/School02_C3_ClockFace_Mesh.asset");
            Mesh Hand(string n, float len, float wid, float tail)
            {
                var b = new PixelMeshBuilder(1);
                float hw = wid * 0.5f * Dot;
                b.AddQuad(0, new Vector3(-hw, -tail * Dot, 0), new Vector3(-hw, len * Dot, 0), new Vector3(hw, len * Dot, 0), new Vector3(hw, -tail * Dot, 0), huv, huv, huv, huv, Vector3.back);
                return PixelAssetUtil.SaveMesh(b, $"{SchoolC3.Folder}/School02_C3_Clock{n}_Mesh.asset");
            }
            // ★針の大きさ（ドット）：今の絵の針に合わせた。長い針 長さ 12・幅 2、短い針 8・2、軸 3×3
            var longM = Hand("HandLong", 12f, 2f, 2f); var shortM = Hand("HandShort", 8f, 2f, 1.5f); var capM = Hand("Cap", 1.5f, 3f, 1.5f);
            string path = $"{PixelAssetUtil.PrefabFolder}/School02_C3.prefab";
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var t = root.transform.Find(Child); GameObject go;
                if (t != null) go = t.gameObject; else { go = new GameObject(Child); go.transform.SetParent(root.transform, false); }
                // 今の時計の絵（SchoolC3：中心 (0, 2×階の高さ − 0.3, 表の面 − 0.5ドット)）の 0.25ドット手前
                go.transform.localPosition = new Vector3(0f, 2f * SchoolC3.FH - 0.3f, -SchoolC3.D * 0.5f - 0.75f * Dot); go.transform.localRotation = Quaternion.identity; go.transform.localScale = Vector3.one;
                Renderer Part(GameObject g, Mesh m, Material mat, bool shadows)
                {
                    var mf = g.GetComponent<MeshFilter>(); if (mf == null) mf = g.AddComponent<MeshFilter>(); mf.sharedMesh = m;
                    var mr = g.GetComponent<MeshRenderer>(); if (mr == null) mr = g.AddComponent<MeshRenderer>(); mr.sharedMaterials = new[] { mat };
                    mr.shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
                    return mr;
                }
                var faceR = Part(go, faceMesh, face, false);
                GameObject Sub(string n, float zDots)
                {
                    var tt = go.transform.Find(n); GameObject g; if (tt != null) g = tt.gameObject; else { g = new GameObject(n); g.transform.SetParent(go.transform, false); }
                    g.transform.localPosition = new Vector3(0f, 0f, -zDots * Dot); g.transform.localScale = Vector3.one; return g;
                }
                var hh = Sub("短い針", 0.3f); Part(hh, shortM, handMat, false);
                var mm = Sub("長い針", 0.5f); Part(mm, longM, handMat, false);
                var cap = Sub("軸", 0.7f); Part(cap, capM, handMat, false);
                var sc = go.GetComponent<PixelCity.SchoolClock>(); if (sc == null) sc = go.AddComponent<PixelCity.SchoolClock>();
                sc.hourHand = hh.transform; sc.minuteHand = mm.transform; sc.face = faceR;
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            AssetDatabase.SaveAssets();
            return $"校舎の時計：文字盤の絵（針の画素 {removed} を消した。戻した目盛り {ticks}）、針の色の画素 ({ht.x},{ht.y})、Prefab School02_C3 に子「{Child}」（文字盤の板・短い針・長い針・軸、SchoolClock）";
        }
    }
}
