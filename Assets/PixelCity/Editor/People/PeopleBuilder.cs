using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 人物（2026-12-08 まとめ作業 塊C）。整形した人物の絵（Art/Textures/person_（名前）_01.png：64ドット角のマス4つ）から、
    /// 服の色違いの絵（計算で色を変える）、切り抜きのマテリアル、Prefab（PersonBillboard）を作る。メニュー「PixelCity > 人物を再生成」。
    /// - 服の色違い：服の主な色（依頼文で指定した色）に近い画素だけを選び、色相・彩度・明るさを変える。肌・髪・靴は変えない。
    ///   選ぶ条件：色相が主な色から ±hueRange 以内、明るさ（V）が範囲の中、彩度が minSat 以上。
    /// - Prefab：Person_（名前）_A（元の色）、_B、_C（色違い）。座った姿は Person_SitWoman・Person_SitMan（1枚の絵の中の別のマス）。
    /// </summary>
    public static class PeopleBuilder
    {
        public class Person
        {
            public string key, texture, label; public float hue, hueRange = 22f, vMin, vMax, minSat = 0.18f;
            public (float hue, float sat, float val)[] variants; // 色違い：色相（度）、彩度の倍率、明るさの倍率
        }

        public static readonly Person[] People =
        {
            new Person { key = "Man", texture = "person_man_01", label = "大人の男性（会社員）", hue = 226f, vMin = 0.25f, vMax = 0.65f,
                variants = new[] { (150f, 0.9f, 1.0f), (24f, 0.9f, 1.1f) } },
            new Person { key = "Woman", texture = "person_woman_01", label = "大人の女性", hue = 90f, vMin = 0.35f, vMax = 0.80f,
                variants = new[] { (32f, 0.75f, 1.12f), (350f, 0.75f, 0.85f) } },
            new Person { key = "Elder", texture = "person_elder_01", label = "年配の男性", hue = 30f, hueRange = 14f, vMin = 0.3f, vMax = 0.68f, minSat = 0.35f,
                variants = new[] { (105f, 0.6f, 1.0f), (215f, 0.5f, 1.05f) } },
            new Person { key = "Child", texture = "person_child_01", label = "小学生の子ども", hue = 4f, hueRange = 18f, vMin = 0.45f, vMax = 0.86f, minSat = 0.4f,
                variants = new[] { (215f, 0.9f, 0.9f), (95f, 0.75f, 0.95f) } },
            new Person { key = "Worker", texture = "person_worker_01", label = "作業着の人", hue = 211f, vMin = 0.25f, vMax = 0.75f,
                variants = new[] { (140f, 0.55f, 0.95f), (40f, 0.5f, 1.05f) } },
        };

        public const string SittingTexture = "person_sitting_01";
        const string Folder = PixelAssetUtil.TextureFolder;

        [MenuItem("PixelCity/人物を再生成")]
        public static void Menu() => Debug.Log("[PixelCity] " + BuildAll());

        public static string BuildAll()
        {
            var log = new List<string>();
            foreach (var p in People)
            {
                string src = $"{Folder}/{p.texture}.png";
                if (!File.Exists(src)) { log.Add("絵がありません：" + src); continue; }
                var names = new List<string> { p.texture };
                for (int v = 0; v < p.variants.Length; v++)
                {
                    string name = $"{p.texture}_c{v + 1}";
                    int changed = Recolor(src, $"{Folder}/{name}.png", p, p.variants[v]);
                    names.Add(name);
                    log.Add($"{name}：服の色を変えた画素 {changed}");
                }
                AssetDatabase.Refresh();
                for (int v = 0; v < names.Count; v++)
                {
                    string prefab = $"Person_{p.key}_{(char)('A' + v)}";
                    var mat = PixelAssetUtil.EnsureCutoutMaterial($"M_{prefab}", names[v] + ".png", 0.1f, PixelTextureImporter.CardAlphaCutoff);
                    log.Add(SavePrefab(prefab, mat, false, new Vector4(0, 1, 2, 3)));
                }
            }
            if (File.Exists($"{Folder}/{SittingTexture}.png"))
            {
                var mat = PixelAssetUtil.EnsureCutoutMaterial("M_Person_Sitting", SittingTexture + ".png", 0.1f, PixelTextureImporter.CardAlphaCutoff);
                log.Add(SavePrefab("Person_SitWoman", mat, true, new Vector4(0, 0, 1, 1)));
                log.Add(SavePrefab("Person_SitMan", mat, true, new Vector4(2, 2, 3, 3)));
            }
            else log.Add("座った姿の絵がありません");
            AssetDatabase.SaveAssets();
            return string.Join("\n", log);
        }

        static string SavePrefab(string name, Material mat, bool sitting, Vector4 cells)
        {
            string path = $"{PixelAssetUtil.PrefabFolder}/{name}.prefab";
            bool exists = AssetDatabase.LoadAssetAtPath<GameObject>(path) != null;
            var root = exists ? PrefabUtility.LoadPrefabContents(path) : new GameObject(name);
            try
            {
                var pb = root.GetComponent<PixelCity.PersonBillboard>();
                if (pb == null) pb = root.AddComponent<PixelCity.PersonBillboard>();
                pb.material = mat; pb.cells = 4; pb.cellSize = 0.5f; pb.cellIndex = cells; pb.sitting = sitting;
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { if (exists) PrefabUtility.UnloadPrefabContents(root); else Object.DestroyImmediate(root); }
            return path;
        }

        /// <summary>服の主な色に近い画素の色相・彩度・明るさを変えて、別の絵として保存する。変えた画素の数を返す。</summary>
        static int Recolor(string src, string dst, Person p, (float hue, float sat, float val) to)
        {
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            tex.LoadImage(File.ReadAllBytes(src));
            var px = tex.GetPixels32();
            int n = 0;
            for (int i = 0; i < px.Length; i++)
            {
                var c = px[i]; if (c.a < 128) continue;
                Color.RGBToHSV(c, out float h, out float s, out float v);
                float dh = Mathf.Abs(Mathf.DeltaAngle(h * 360f, p.hue));
                if (dh > p.hueRange || s < p.minSat || v < p.vMin || v > p.vMax) continue;
                // 色相は、主な色からのずれを保ったまま回す
                float nh = Mathf.Repeat(to.hue + Mathf.DeltaAngle(p.hue, h * 360f), 360f) / 360f;
                var nc = Color.HSVToRGB(nh, Mathf.Clamp01(s * to.sat), Mathf.Clamp01(v * to.val));
                px[i] = new Color32((byte)Mathf.RoundToInt(nc.r * 255f), (byte)Mathf.RoundToInt(nc.g * 255f), (byte)Mathf.RoundToInt(nc.b * 255f), c.a);
                n++;
            }
            tex.SetPixels32(px); tex.Apply();
            File.WriteAllBytes(dst, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            return n;
        }
    }
}
