using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 作り込みの見本（2026-12-08 重さの対策と作り込みの見本 塊D）。今ある物は残し、別の名前で作る（前と後を比べるため）。
    /// - 乗用車 Car01_Detail：塊C の形（VehicleBuilder）に、作り込んだ絵と部品（VehicleSpec.detail）。色は赤（Car01_Red と同じ）
    /// - 街灯 StreetLamp01_Detail：台座の板とボルト、12角の台、柱の2つの輪、灯具の4本の枠・受け皿・2段の屋根・頂部の玉、ガラスの絵
    /// - 自動販売機 Vending01_Detail：正面の絵（Codex の原案）、正面の枠（1ドット出す）、横の継ぎ目、後ろの通気の線、足もとの板（お金の入れ口などの出っぱりは、絵と重なったので付けない）
    /// - モダンな家 House04_Detail：塗り壁と板張りの絵を作り直し、法線マップ（強さ0.8＝住宅01のレンガと同じ）。窓・玄関・帯・手すり・雨どいの部品（ModernHouseSpec.detail）
    /// 絵は Pipeline のレシピ（paint_metal_02、vending_front_02、lamp_glass_02、wall_render_dark_02、wall_wood_02、car_*）で作り、Art/Textures に置いてから実行する。
    /// メニュー「PixelCity > 作り込みの見本を作る」。標準の街（StandardTown）には置かない。
    /// </summary>
    public static class DetailSamples
    {
        const float Dot = 1f / PixelAssetUtil.DotsPerUnit;
        const string MeshFolder = PixelAssetUtil.ModelFolder + "/Detail";

        [MenuItem("PixelCity/作り込みの見本を作る（車・街灯・自動販売機・モダンな家）")]
        static void Menu() => Debug.Log("[PixelCity] " + BuildAll());

        public static string BuildAll()
        {
            if (!AssetDatabase.IsValidFolder(MeshFolder)) AssetDatabase.CreateFolder(PixelAssetUtil.ModelFolder, "Detail");
            var log = new List<string> { Car(), Lamp(), Vending(), House() };
            AssetDatabase.SaveAssets();
            return string.Join("\n", log);
        }

        /// <summary>絵を貼った Lit のマテリアル（無ければ作る。あれば絵・色・つや・法線マップを入れ直す）。</summary>
        public static Material Lit(string name, string tex, Color color, float smoothness, string normal = null, float bump = 0.8f)
        {
            var m = PixelAssetUtil.EnsureLitMaterial(name, tex, color);
            m.SetFloat("_Smoothness", smoothness);
            if (normal != null)
            {
                var n = AssetDatabase.LoadAssetAtPath<Texture2D>($"{PixelAssetUtil.TextureFolder}/{normal}");
                if (n == null) throw new System.Exception("法線マップがありません: " + normal);
                m.SetTexture("_BumpMap", n); m.SetFloat("_BumpScale", bump); m.EnableKeyword("_NORMALMAP");
            }
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material Metal(string name, Color c, float smooth = 0.3f) => Lit(name, "paint_metal_02.png", c, smooth);

        static string Save(string name, PixelMeshBuilder b, Material[] mats)
        {
            mats = b.KeepUsed(mats);
            var mesh = PixelAssetUtil.SaveMesh(b, $"{MeshFolder}/{name}_Mesh.asset");
            var prefab = PixelAssetUtil.SavePrefab($"{PixelAssetUtil.PrefabFolder}/{name}.prefab", mesh, mats);
            return $"{AssetDatabase.GetAssetPath(prefab)}（三角形 {mesh.triangles.Length / 3}）";
        }

        static PixelMeshBuilder New(Material[] mats, params int[] whole)
        {
            var b = new PixelMeshBuilder(mats.Length);
            for (int i = 0; i < mats.Length; i++) if (System.Array.IndexOf(whole, i) < 0) b.SetUvScale(i, PixelAssetUtil.UvScaleFor(mats[i]));
            return b;
        }

        // ---- 乗用車 ----
        static string Car()
        {
            string path = $"{VehicleBuilder.Folder}/Car01_Detail_Spec.asset";
            var spec = AssetDatabase.LoadAssetAtPath<VehicleSpec>(path);
            var fresh = ScriptableObject.CreateInstance<VehicleSpec>();
            VehicleBuilder.Catalog[0].fill(fresh); // 乗用車の赤（Car01_Red と同じ形と色）
            fresh.detail = true;
            if (spec == null) { fresh.name = "Car01_Detail_Spec"; AssetDatabase.CreateAsset(fresh, path); spec = fresh; }
            else { EditorUtility.CopySerialized(fresh, spec); spec.name = "Car01_Detail_Spec"; Object.DestroyImmediate(fresh); EditorUtility.SetDirty(spec); }
            return VehicleBuilder.Build(spec, "Car01_Detail");
        }

        // ---- 街灯 ----
        static string Lamp()
        {
            var s = AssetDatabase.LoadAssetAtPath<StreetPropsSpec>(StreetPropsBuilder.SpecPath);
            var glow = AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/{StreetPropsBuilder.LampGlowMaterial}.mat");
            // ガラス：今の光って見える素材（夜の発光の色）をそのまま写し、絵だけ替える
            string glassPath = $"{PixelAssetUtil.MaterialFolder}/M_LampGlowD.mat";
            var glass = AssetDatabase.LoadAssetAtPath<Material>(glassPath);
            if (glass == null) { glass = new Material(glow); AssetDatabase.CreateAsset(glass, glassPath); }
            else glass.CopyPropertiesFromMaterial(glow);
            var lampTex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{PixelAssetUtil.TextureFolder}/lamp_glass_02.png");
            glass.SetTexture("_BaseMap", lampTex); glass.SetTexture("_MainTex", lampTex); glass.SetColor("_BaseColor", Color.white);
            glass.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            EditorUtility.SetDirty(glass);
            var mats = new[] { Metal("M_PaintCharcoalD", new Color32(0x3A, 0x3A, 0x3C, 0xFF)), glass, Metal("M_PaintGraphiteD", new Color32(0x2A, 0x2A, 0x2C, 0xFF), 0.4f) };
            var b = New(mats, 1);
            float post = s.lampPost; Vector2 g = s.lampGlass;
            // 台座：四角い板（1ドット）とボルト4つ、12角の台（下5→上4ドット、高さ8）
            PropMesh.BoxOnGround(b, 2, Vector3.zero, new Vector3(14 * Dot, Dot, 14 * Dot), BoxFaces.All & ~BoxFaces.Bottom);
            foreach (var (x, z) in new[] { (-1, -1), (1, -1), (1, 1), (-1, 1) })
                PropMesh.BoxOnGround(b, 2, new Vector3(x * 5.5f * Dot, Dot, z * 5.5f * Dot), new Vector3(Dot, Dot, Dot));
            PropMesh.Cylinder(b, 0, Vector3.up * Dot, 5 * Dot, 4 * Dot, 7 * Dot, 12);
            PropMesh.Cylinder(b, 2, Vector3.up * 8 * Dot, 4.5f * Dot, 4.5f * Dot, Dot, 12);                 // 台の上の縁
            // 柱（12角、少し細くなる）と、2つの輪
            PropMesh.Cylinder(b, 0, Vector3.up * 9 * Dot, 2 * Dot, 1.5f * Dot, post - 13 * Dot, 12, false);
            foreach (float y in new[] { 40 * Dot, post - 16 * Dot })
                PropMesh.Cylinder(b, 2, Vector3.up * y, 2.5f * Dot, 2.5f * Dot, 2 * Dot, 12, true, true);
            // 灯具の受け（柱の上の台）と受け皿
            PropMesh.BoxOnGround(b, 0, Vector3.up * (post - 4 * Dot), new Vector3(10 * Dot, 2 * Dot, 10 * Dot), BoxFaces.All);
            PropMesh.BoxOnGround(b, 2, Vector3.up * (post - 2 * Dot), new Vector3(g.x + 4 * Dot, 2 * Dot, g.x + 4 * Dot), BoxFaces.All);
            // ガラス（4面に 0〜1 で絵を貼る）と、4本の角の枠
            float hg = g.x * 0.5f;
            foreach (var (n, r) in new[] { (Vector3.forward, Vector3.left), (Vector3.back, Vector3.right), (Vector3.right, Vector3.forward), (Vector3.left, Vector3.back) })
            {
                Vector3 c = Vector3.up * (post + g.y * 0.5f) + n * hg;
                b.AddQuadFacing(1, c - r * hg - Vector3.up * g.y * 0.5f, c + r * hg - Vector3.up * g.y * 0.5f, c + r * hg + Vector3.up * g.y * 0.5f, c - r * hg + Vector3.up * g.y * 0.5f,
                    new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f), n);
            }
            foreach (var (x, z) in new[] { (-1, -1), (1, -1), (1, 1), (-1, 1) })
                PropMesh.BoxOnGround(b, 2, new Vector3(x * hg, post, z * hg), new Vector3(1.5f * Dot, g.y, 1.5f * Dot), BoxFaces.Sides);
            // 屋根：下の段（ガラスより3ドット外へ出す、3ドット厚、下に1ドットの縁）、上の段、頂部の玉
            float yr = post + g.y;
            PropMesh.BoxOnGround(b, 0, Vector3.up * (yr - Dot), new Vector3(g.x + 8 * Dot, Dot, g.x + 8 * Dot), BoxFaces.All);
            PropMesh.BoxOnGround(b, 0, Vector3.up * yr, new Vector3(g.x + 6 * Dot, 3 * Dot, g.x + 6 * Dot), BoxFaces.All);
            PropMesh.BoxOnGround(b, 0, Vector3.up * (yr + 3 * Dot), new Vector3(g.x - 2 * Dot, 2 * Dot, g.x - 2 * Dot), BoxFaces.All);
            PropMesh.Cylinder(b, 2, Vector3.up * (yr + 5 * Dot), 1 * Dot, 1 * Dot, 2 * Dot, 8);
            PropMesh.Cylinder(b, 2, Vector3.up * (yr + 7 * Dot), 1.5f * Dot, 1.5f * Dot, 2 * Dot, 8);
            return Save("StreetLamp01_Detail", b, mats);
        }

        // ---- 自動販売機 ----
        static string Vending()
        {
            var s = AssetDatabase.LoadAssetAtPath<StreetPropsSpec>(StreetPropsBuilder.SpecPath);
            var front = Lit("M_SignVendingD", "vending_front_02.png", Color.white, 0.35f);
            var mats = new[] { Metal("M_PaintWhiteD", new Color32(0xE6, 0xE6, 0xE2, 0xFF), 0.35f), front, Metal("M_PaintCharcoalD", new Color32(0x3A, 0x3A, 0x3C, 0xFF)),
                               Metal("M_PaintGraphiteD", new Color32(0x2A, 0x2A, 0x2C, 0xFF), 0.4f), Metal("M_PaintSilverD", new Color32(0xB4, 0xB6, 0xBA, 0xFF), 0.45f) };
            var b = New(mats, 1);
            Vector3 v = s.vending; float baseH = 4 * Dot, hz = v.z * 0.5f, hx = v.x * 0.5f;
            // 足もとの板（暗い、少し内側）、本体の箱（前の面は枠と絵で作る）
            PropMesh.BoxOnGround(b, 3, Vector3.zero, new Vector3(v.x - 2 * Dot, baseH, v.z - 2 * Dot));
            PropMesh.BoxOnGround(b, 0, Vector3.up * baseH, v, BoxFaces.All & ~BoxFaces.Bottom & ~BoxFaces.Front);
            // 正面の絵（32×56ドット）。箱の前の面から0.25ドット
            PropMesh.Decal(b, 1, new Vector3(0f, baseH + v.y * 0.5f, -hz - 0.25f * Dot), Vector3.right * v.x, Vector3.up * v.y, Vector3.back);
            // 正面の枠（2ドット幅、1ドット出す）：左右と上下
            float fz0 = -hz - Dot, fz1 = -hz;
            PropMesh.Box(b, 0, new Vector3(-hx + Dot, baseH + v.y * 0.5f, (fz0 + fz1) * 0.5f), new Vector3(2 * Dot, v.y, Dot), BoxFaces.All & ~BoxFaces.Back);
            PropMesh.Box(b, 0, new Vector3(hx - Dot, baseH + v.y * 0.5f, (fz0 + fz1) * 0.5f), new Vector3(2 * Dot, v.y, Dot), BoxFaces.All & ~BoxFaces.Back);
            PropMesh.Box(b, 0, new Vector3(0f, baseH + v.y - Dot, (fz0 + fz1) * 0.5f), new Vector3(v.x, 2 * Dot, Dot), BoxFaces.All & ~BoxFaces.Back);
            PropMesh.Box(b, 0, new Vector3(0f, baseH + Dot, (fz0 + fz1) * 0.5f), new Vector3(v.x, 2 * Dot, Dot), BoxFaces.All & ~BoxFaces.Back);
            // 横の継ぎ目（縦の1ドットの線、2本ずつ）と、後ろの通気の格子（横の線）
            foreach (float sx in new[] { -1f, 1f })
                foreach (float z in new[] { -hz + 6 * Dot, hz - 6 * Dot })
                    PropMesh.Decal(b, 3, new Vector3(sx * (hx + 0.25f * Dot), baseH + v.y * 0.5f, z), Vector3.forward * Dot, Vector3.up * (v.y - 4 * Dot), Vector3.right * sx);
            for (int i = 0; i < 6; i++)
                PropMesh.Decal(b, 3, new Vector3(0f, baseH + 8 * Dot + i * 3 * Dot, hz + 0.25f * Dot), Vector3.right * (v.x - 10 * Dot), Vector3.up * Dot, Vector3.forward);
            // 屋根（2ドット出す）と、その下の明かりの帯の箱（前へ1ドット）
            PropMesh.BoxOnGround(b, 2, Vector3.up * (baseH + v.y), new Vector3(v.x + 2 * Dot, 2 * Dot, v.z + 2 * Dot));
            return Save("Vending01_Detail", b, mats);
        }

        // ---- モダンな家 ----
        static string House()
        {
            string path = "Assets/PixelCity/Art/Models/House04_Detail_Spec.asset";
            var src = AssetDatabase.LoadAssetAtPath<ModernHouseSpec>("Assets/PixelCity/Art/Models/House04_Spec.asset");
            if (src == null) throw new System.Exception("House04_Spec がありません");
            var spec = AssetDatabase.LoadAssetAtPath<ModernHouseSpec>(path);
            if (spec == null) { spec = Object.Instantiate(src); AssetDatabase.CreateAsset(spec, path); }
            else EditorUtility.CopySerialized(src, spec);
            spec.name = "House04_Detail_Spec";
            spec.detail = true;
            spec.renderMaterial = Lit("M_WallRenderDarkD", "wall_render_dark_02.png", Color.white, 0.15f, "wall_render_dark_02_n.png");
            spec.woodMaterial = Lit("M_WallWoodD", "wall_wood_02.png", Color.white, 0.2f, "wall_wood_02_n.png");
            spec.canopyMaterial = Metal("M_PaintCharcoalD", new Color32(0x3A, 0x3A, 0x3C, 0xFF));
            spec.detailMetalMaterial = Metal("M_PaintGraphiteD", new Color32(0x2A, 0x2A, 0x2C, 0xFF), 0.4f);
            spec.detailLightMaterial = Metal("M_PaintWhiteD", new Color32(0xE6, 0xE6, 0xE2, 0xFF), 0.35f);
            EditorUtility.SetDirty(spec);
            var prefab = ModernHouseBuilder.Build(spec);
            return AssetDatabase.GetAssetPath(prefab);
        }
    }
}
