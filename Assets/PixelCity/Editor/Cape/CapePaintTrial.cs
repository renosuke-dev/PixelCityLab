using System;
using System.Globalization;
using System.IO;
using System.Linq;
using PixelCity.Cape;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2027-01-03（指示：Phase 4 試し10 絵の描き込み）：岬のシーンの写しに、倉庫と石畳の絵を切り替えるキー（CapePaintSwitch）を足した、試し用のシーンを作る。
    /// 岬のシーン（Cape_Phase4）、岬の絵・材質・形、保存した値は、変えない。試しの絵は Art/Textures/CapeT10、材質は Materials/CapeT10、絵の貼り方を変えた倉庫の形（点の場所は同じ）は Art/Models/CapeT10。
    /// 絵は Pipeline/phase4_t10/make_textures.py。倉庫の部品（角の石・土台・木の枠・棟とけらばの瓦）は、面ごとに1つずつ絵を割り当てる（貼り方の表 UvFolder）。
    /// メニュー「PixelCity > 灯台の岬（Phase 4 段1） > 試し10 …」。
    /// </summary>
    public static class CapePaintTrial
    {
        public const string ScenePath = "Assets/PixelCity/Scenes/Candidates/Cape_T11_Paint.unity", RootName = "倉庫と石畳の絵（0・1・2・3 で切り替え）", Tex = PixelAssetUtil.TextureFolder + "/CapeT10", UvFolder = "Pipeline/phase4_t10";
        const string Mats = "CapeT10/M_T10_", Meshes = PixelAssetUtil.ModelFolder + "/CapeT10"; static readonly string[] Parts = { "Foot", "Wood", "Cap", "Quoin" };
        /// <summary>凹凸の絵の強さ：壁、石畳、屋根（形で段が付いているので、弱く）、扉、部品。</summary>
        public static readonly (string key, float bump)[] Bump = { ("wall", 1.2f), ("pave", 0.8f), ("roof", 0.6f), ("door", 1.0f), ("parts", 1.0f) };

        [MenuItem("PixelCity/灯台の岬（Phase 4 段1）/試し10 倉庫と石畳の絵を、4通りで比べるシーンを作る")]
        static void M() { if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) Debug.Log("[PixelCity] " + Build()); }

        public static string Build() { string s; using (new CapeSaveGuard()) s = Scene(); return s + "\n" + CapeSaveGuard.Last; }

        static Material Mat(string tag, string key, Vector2 tile, bool bump)
        {
            string file = $"CapeT10/t10_{key}_{(tag == "c" ? "a" : tag)}"; var m = CornerBuilder.Lit(Mats + tag + "_" + key, file + ".png", Color.white, 0.1f, bump ? $"CapeT10/t10_{key}_a_n.png" : null, Bump.First(b => b.key == key).bump);
            if (!bump) { m.SetTexture("_BumpMap", null); m.DisableKeyword("_NORMALMAP"); } m.SetTextureScale("_BaseMap", tile); m.SetTextureScale("_MainTex", tile); EditorUtility.SetDirty(m); return m;
        }

        static string Scene()
        {
            if (Application.isPlaying) return "再生中は使えない"; foreach (var f in new[] { PixelAssetUtil.MaterialFolder + "/CapeT10", Meshes }) if (!AssetDatabase.IsValidFolder(f)) AssetDatabase.CreateFolder(Path.GetDirectoryName(f).Replace('\\', '/'), Path.GetFileName(f)); AssetDatabase.Refresh();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); TownLabBuilder.CopySceneKeepGuid(CapeBuilder.ScenePath, ScenePath); var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var tune = Object.FindFirstObjectByType<CapeTuning>(); if (tune != null) tune.enabled = false; var s = new GameObject(RootName).AddComponent<CapePaintSwitch>(); s.walker = Object.FindFirstObjectByType<CapeWalker>();
            var ware = GameObject.Find("建物/石の倉庫 Cape_Warehouse").GetComponentInChildren<MeshRenderer>(); var quay = GameObject.Find(CapeBuilder.WalkRoot + "/岸壁（敷石）").GetComponent<MeshRenderer>(); string[] tags = { "a", "b", "c", "e" }; var old = PixelDots(quay.sharedMaterials[0]);
            // 倉庫：面の種類（材質の名前）ごとに、試しの材質へ。壁・屋根・扉は、今の貼り方のまま、絵の広さの分だけ、貼る倍率を変える。部品は、貼り方の表のとおり
            var w0 = ware.GetComponent<MeshFilter>().sharedMesh; var now = ware.sharedMaterials; var mesh = new Mesh[5]; mesh[0] = w0; mesh[1] = mesh[3] = mesh[4] = Remap(w0, "a"); mesh[2] = Remap(w0, "b");
            var look = new CapePaintSwitch.Look[5]; look[0] = new CapePaintSwitch.Look { mats = now }; var pave = new CapePaintSwitch.Look[5]; pave[0] = new CapePaintSwitch.Look { mats = quay.sharedMaterials };
            for (int k = 0; k < 4; k++)
            {
                string t = tags[k]; bool b = k >= 2; var wall = Mat(t, "wall", new Vector2(128f / 256f, 128f / 192f), b); var roof = Mat(t, "roof", new Vector2(176f / 352f, 88f / 176f), b); var door = Mat(t, "door", Vector2.one, b); var part = Mat(t, "parts", Vector2.one, b); var pv = Mat(t, "pave", new Vector2(old.x / 384f, old.y / 384f), b);
                var m = (Material[])now.Clone(); for (int i = 0; i < m.Length; i++) { string n = now[i].name; m[i] = i == 0 ? wall : n.Contains("Roof_") ? roof : n.EndsWith("_Doors") ? door : i == 1 || i == 2 || n.EndsWith("_Cap") || n.EndsWith("_Quoin") ? part : now[i]; } look[k + 1] = new CapePaintSwitch.Look { mats = m }; var p = (Material[])quay.sharedMaterials.Clone(); p[0] = pv; pave[k + 1] = new CapePaintSwitch.Look { mats = p };
            }
            var q0 = quay.GetComponent<MeshFilter>(); s.parts = new[] { new CapePaintSwitch.Part { filter = ware.GetComponent<MeshFilter>(), render = ware, mesh = mesh, look = look }, new CapePaintSwitch.Part { filter = q0, render = quay, mesh = Enumerable.Repeat(q0.sharedMesh, 5).ToArray(), look = pave } };
            var view = ViewFile; if (File.Exists(view)) { var c = File.ReadAllText(view).Split(new[] { ' ', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries).Select(v => float.Parse(v, CultureInfo.InvariantCulture)).ToArray(); s.viewPan = new Vector2(c[0], c[1]); s.viewIn = c[2]; }
            AssetDatabase.SaveAssets(); EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); return $"試し10 のシーン：{ScenePath}（人物 {s.walker != null}、倉庫の面の種類 {now.Length}、石畳の元の絵 {old}、見る位置 {s.viewPan} {s.viewIn}）";
        }
        /// <summary>「見る位置」の値（画面の右・上へ動く量、寄せる量。マス）。</summary>
        public const string ViewFile = UvFolder + "/view.txt";
        static Vector2 PixelDots(Material m) { var t = m.GetTexture("_BaseMap"); return new Vector2(t.width, t.height); }

        /// <summary>倉庫の形の写し。点の場所・向きは同じで、部品の面の、絵の貼り方だけを、表のとおりにする。</summary>
        static Mesh Remap(Mesh from, string tag)
        {
            string path = $"{Meshes}/Cape_Warehouse_T10_{tag}_Mesh.asset"; if (AssetDatabase.LoadAssetAtPath<Mesh>(path) != null) AssetDatabase.DeleteAsset(path); var m = Object.Instantiate(from); m.name = Path.GetFileNameWithoutExtension(path); var uv = m.uv; int n = 0;
            foreach (var l in File.ReadAllLines($"{UvFolder}/uv_{tag}.tsv")) { var c = l.Split('\t'); if (c.Length < 9) continue; int b = int.Parse(c[0]); for (int i = 0; i < 4; i++) uv[b + i] = new Vector2(float.Parse(c[1 + i * 2], CultureInfo.InvariantCulture), float.Parse(c[2 + i * 2], CultureInfo.InvariantCulture)); n++; }
            if (n < 900) throw new InvalidOperationException("貼り方の表が足りない：" + n); m.uv = uv; m.RecalculateTangents(); AssetDatabase.CreateAsset(m, path); return m;
        }
    }
}
