using System.Collections.Generic;
using System.IO;
using System.Linq;
using PixelCity.LookTest;
using UnityEditor;
using UnityEngine;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// A-4：ドット絵として描いた車に見える乗用車（見た目の上限テスト2）。見本の乗用車 Car01_Detail を元に、別の名前で作る。
    /// - 形：Car01_Detail と同じ設定値（赤）で、丸めの段を減らす（上から見た四隅 3→2面、上の縁 2→1面）。法線は面ごと（なめらかな明暗をやめる）。
    /// - 絵：計算で描く（Codex は使わない）。色は P4_A の色の表（48色）に寄せる。
    ///   塗装：上下に3段（下の暗い帯、まん中、肩の下の明るい帯）と肩の1ドットの明るい線。ぼかさない。
    ///   窓：暗い面に、2ドットの斜めの映り込みの線。ライト・後ろのライト・格子・ナンバー・ホイール・タイヤ：1ドットの縁と、2〜3色。
    /// - 面の縁に1ドットの線（P4 と同じ作り方）。
    /// - 細かさ：Car01_Pixel は 1マス128ドット（建物と同じ）。Car01_Pixel2x は同じ形に、2倍の細かさの絵（1マス256ドット）と、半分の太さの縁の線。
    /// 結果：Prefabs/LookTest/Car01_Pixel.prefab・Car01_Pixel2x.prefab。メニュー「PixelCity > 見た目の上限テスト2 > ドット絵の車を作る」。
    /// </summary>
    public static class LookTestCar
    {
        const float Dot = 1f / PixelAssetUtil.DotsPerUnit;
        const string Name = "Car01_Pixel";

        [MenuItem("PixelCity/見た目の上限テスト2/ドット絵の車を作る")]
        static void Menu() => Debug.Log("[PixelCity] " + Build());

        public static string Build()
        {
            var log = new List<string>();
            foreach (var f in new[] { LookTestP4Builder.TexFolder, LookTestP4Builder.MatFolder, LookTestP4Builder.PrefabFolder, LookTestP4Builder.MeshFolder }) LookTestSceneBuilder.EnsureFolder(f);
            var pal = LoadPalette(LookTestP4Builder.PalettePath(0));
            // 1. 形（VehicleBuilder で作り、LookTest のフォルダへ移す）
            string specPath = $"{LookTestP4Builder.MeshFolder}/{Name}_Spec.asset";
            var spec = AssetDatabase.LoadAssetAtPath<VehicleSpec>(specPath);
            var fresh = ScriptableObject.CreateInstance<VehicleSpec>();
            VehicleBuilder.Catalog[0].fill(fresh);
            fresh.detail = true; fresh.cornerSteps = 2; fresh.edgeSteps = 1;
            if (spec == null) { fresh.name = Name + "_Spec"; AssetDatabase.CreateAsset(fresh, specPath); spec = fresh; }
            else { EditorUtility.CopySerialized(fresh, spec); spec.name = Name + "_Spec"; Object.DestroyImmediate(fresh); EditorUtility.SetDirty(spec); }
            log.Add(VehicleBuilder.Build(spec, Name));
            string builtPrefab = $"{PixelAssetUtil.PrefabFolder}/{Name}.prefab", builtMesh = $"{VehicleBuilder.Folder}/{Name}_Mesh.asset";
            var srcMesh = AssetDatabase.LoadAssetAtPath<Mesh>(builtMesh);
            var flat = MeshFlatten.Flat(srcMesh) ?? Object.Instantiate(srcMesh);
            string meshPath = $"{LookTestP4Builder.MeshFolder}/{Name}_Mesh.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            flat.hideFlags = HideFlags.None; flat.name = Name + "_Mesh";
            if (mesh == null) { AssetDatabase.CreateAsset(flat, meshPath); mesh = flat; }
            else { EditorUtility.CopySerialized(flat, mesh); Object.DestroyImmediate(flat); }
            var builtMats = AssetDatabase.LoadAssetAtPath<GameObject>(builtPrefab).GetComponent<MeshRenderer>().sharedMaterials.Select(m => m.name).ToArray();
            AssetDatabase.DeleteAsset(builtPrefab); AssetDatabase.DeleteAsset(builtMesh); // 標準のフォルダには残さない
            log.Add($"形：三角形 {mesh.triangles.Length / 3}（Car01_Detail は 866）。法線は面ごと");

            // 2. 絵とマテリアル（1倍と2倍）
            foreach (int k in new[] { 1, 2 })
            {
                string suffix = k == 1 ? "" : "2x";
                var mats = new Material[builtMats.Length];
                var avgs = new Vector3[builtMats.Length];
                for (int i = 0; i < builtMats.Length; i++)
                {
                    string part = Part(builtMats[i]);
                    var (tex, avg) = Texture(part, k, pal);
                    mats[i] = Mat($"M_CarPx_{part}{suffix}", tex, part == "paint" ? 0.3f : part == "glass" ? 0.6f : 0.2f);
                    avgs[i] = avg;
                }
                var edge = LookTestP4Builder.EdgeLines(mesh, avgs, pal, "P4A", out int lines, Dot / k);
                string edgePath = $"{LookTestP4Builder.MeshFolder}/{Name}{suffix}_Edges.asset";
                var saved = AssetDatabase.LoadAssetAtPath<Mesh>(edgePath);
                if (saved == null) { AssetDatabase.CreateAsset(edge.mesh, edgePath); saved = edge.mesh; }
                else { EditorUtility.CopySerialized(edge.mesh, saved); Object.DestroyImmediate(edge.mesh); }
                var go = new GameObject(Name + suffix);
                try
                {
                    go.AddComponent<MeshFilter>().sharedMesh = mesh;
                    go.AddComponent<MeshRenderer>().sharedMaterials = mats;
                    var child = new GameObject("縁の線");
                    child.transform.SetParent(go.transform, false);
                    child.AddComponent<MeshFilter>().sharedMesh = saved;
                    var cr = child.AddComponent<MeshRenderer>();
                    cr.sharedMaterials = edge.materials;
                    cr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    string path = $"{LookTestP4Builder.PrefabFolder}/{Name}{suffix}.prefab";
                    PrefabUtility.SaveAsPrefabAsset(go, path);
                    log.Add($"{path}（1マス{128 * k}ドット、縁の線 {lines}本）");
                }
                finally { Object.DestroyImmediate(go); }
            }
            AssetDatabase.SaveAssets();
            return string.Join("\n", log);
        }

        static string Part(string matName)
        {
            if (matName.StartsWith("M_CarPaintD")) return "paint";
            if (matName.StartsWith("M_CarGlassD")) return "glass";
            if (matName.StartsWith("M_CarTireD")) return "tire";
            if (matName.StartsWith("M_CarHubD")) return "hub";
            if (matName.StartsWith("M_CarHeadD")) return "head";
            if (matName.StartsWith("M_CarTailD")) return "tail";
            if (matName.StartsWith("M_CarPlateD")) return "plate";
            if (matName.StartsWith("M_CarGrilleD")) return "grille";
            return "trim";
        }

        public static Color32[] LoadPalette(string path)
        {
            var t = new Texture2D(2, 2); t.LoadImage(File.ReadAllBytes(path));
            var p = t.GetPixels32(); Object.DestroyImmediate(t);
            return p;
        }

        static Material Mat(string name, Texture2D tex, float smooth)
        {
            string path = $"{LookTestP4Builder.MatFolder}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetTexture("_BaseMap", tex); m.SetTexture("_MainTex", tex);
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", 0f);
            EditorUtility.SetDirty(m);
            return m;
        }

        // ---- 絵（下から上へ。y は高さ。k は細かさの倍率） ----
        static readonly Color32 Red = new Color32(0xB8, 0x3A, 0x32, 255), Dark = new Color32(0x2A, 0x2A, 0x2E, 255), Rubber = new Color32(0x2C, 0x2C, 0x2E, 255),
            TrimC = new Color32(0x3C, 0x3E, 0x42, 255), GlassC = new Color32(0x3A, 0x48, 0x58, 255), Cream = new Color32(0xEE, 0xEA, 0xD2, 255),
            TailC = new Color32(0xB8, 0x30, 0x2C, 255), Amber = new Color32(0xE0, 0x90, 0x30, 255), Silver = new Color32(0xB8, 0xBA, 0xBC, 255), PlateC = new Color32(0xE4, 0xE4, 0xDC, 255);

        static Color32 Scale(Color32 c, float f) => new Color32((byte)Mathf.Clamp(c.r * f, 0, 255), (byte)Mathf.Clamp(c.g * f, 0, 255), (byte)Mathf.Clamp(c.b * f, 0, 255), 255);

        static (Texture2D, Vector3) Texture(string part, int k, Color32[] pal)
        {
            int w, h; System.Func<int, int, Color32> f;
            switch (part)
            {
                case "paint":
                    // 64×64（1マス128ドットで貼る。行＝車体の下端からの高さのドット）：0〜8 暗い帯、8〜18 少し暗い、18〜24 明るい帯、24 肩の線（1ドット）、25〜 そのまま
                    w = 64 * k; h = 64 * k;
                    f = (x, y) => { float d = y / (float)k; return Scale(Red, d < 8 ? 0.68f : d < 18 ? 0.9f : d < 24 ? 1.12f : d < 25 ? 1.3f : 1.0f); };
                    break;
                case "glass":
                    // 64×64：暗い面と、2ドットの斜めの映り込みの線（21ドットおき）、その横に1ドットの少し明るい線
                    w = 64 * k; h = 64 * k;
                    f = (x, y) => { int d = ((x + y) / k) % 21; return d < 2 ? Scale(GlassC, 1.7f) : d == 2 ? Scale(GlassC, 1.25f) : GlassC; };
                    break;
                case "tire":
                    // 8×64：ゴムに、4ドットおきの溝（1ドット少し明るい）
                    w = 8 * k; h = 64 * k;
                    f = (x, y) => (y / k) % 4 == 0 ? Scale(Rubber, 1.4f) : Rubber;
                    break;
                case "hub":
                    // 12×12：外の明るい輪（1ドット）、暗い地に5本の腕、まん中の2×2の飾り
                    w = 12 * k; h = 12 * k;
                    f = (x, y) =>
                    {
                        float cx = (x + 0.5f) / k - 6f, cy = (y + 0.5f) / k - 6f, r = Mathf.Sqrt(cx * cx + cy * cy);
                        if (r > 6f) return Rubber;
                        if (r > 5f) return Silver;
                        if (r < 1.5f) return Scale(Silver, 0.75f);
                        float a = Mathf.Atan2(cy, cx) * Mathf.Rad2Deg; float m = Mathf.Repeat(a + 90f, 72f);
                        return m < 18f || m > 54f ? Scale(Silver, 0.9f) : Dark;
                    };
                    break;
                case "head":
                    // 12×8：1ドットの暗い縁、中は明るいクリーム、左上に1ドットの白、下の1行は少し暗い
                    w = 12 * k; h = 8 * k;
                    f = (x, y) => { int dx = x / k, dy = y / k; if (dx == 0 || dx == 11 || dy == 0 || dy == 7) return TrimC; if (dx == 1 && dy == 6) return new Color32(255, 255, 250, 255); return dy == 1 ? Scale(Cream, 0.85f) : Cream; };
                    break;
                case "tail":
                    // 12×8：暗い縁、赤、上の1行は明るい赤、外側の2列は橙（方向指示器）
                    w = 12 * k; h = 8 * k;
                    f = (x, y) => { int dx = x / k, dy = y / k; if (dx == 0 || dx == 11 || dy == 0 || dy == 7) return TrimC; if (dx >= 9) return Amber; return dy == 6 ? Scale(TailC, 1.3f) : TailC; };
                    break;
                case "grille":
                    // 16×8：暗い枠、中は暗い横の桟と少し明るい横の桟を1行おき
                    w = 16 * k; h = 8 * k;
                    f = (x, y) => { int dx = x / k, dy = y / k; if (dx == 0 || dx == 15 || dy == 0 || dy == 7) return Dark; return dy % 2 == 0 ? new Color32(0x6A, 0x6C, 0x70, 255) : new Color32(0x1E, 0x1E, 0x22, 255); };
                    break;
                case "plate":
                    // 12×4：明るい板に1ドットの暗い縁、まん中の行に暗い点3つ（文字）
                    w = 12 * k; h = 4 * k;
                    f = (x, y) => { int dx = x / k, dy = y / k; if (dx == 0 || dx == 11 || dy == 0 || dy == 3) return TrimC; if ((dy == 1 || dy == 2) && (dx == 3 || dx == 6 || dx == 8)) return Dark; return PlateC; };
                    break;
                default:
                    w = 64 * k; h = 64 * k;
                    f = (x, y) => TrimC;
                    break;
            }
            var px = new Color32[w * h];
            Vector3 sum = Vector3.zero;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    var c = f(x, y);
                    var q = LookTestP4Builder.Nearest(pal, new Vector3(c.r, c.g, c.b));
                    px[y * w + x] = q; sum += new Vector3(q.r, q.g, q.b);
                }
            string path = $"{LookTestP4Builder.TexFolder}/car_px_{part}{(k == 1 ? "" : "_2x")}.png";
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
            t.SetPixels32(px); t.Apply();
            File.WriteAllBytes(path, t.EncodeToPNG());
            Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            bool whole = part == "hub" || part == "head" || part == "tail" || part == "plate" || part == "grille";
            imp.filterMode = FilterMode.Point; imp.mipmapEnabled = true; imp.mipMapBias = PixelTextureImporter.MipBias;
            imp.textureCompression = TextureImporterCompression.Uncompressed; imp.npotScale = TextureImporterNPOTScale.None;
            imp.wrapMode = whole ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            imp.SaveAndReimport();
            return (AssetDatabase.LoadAssetAtPath<Texture2D>(path), sum / px.Length);
        }
    }
}
