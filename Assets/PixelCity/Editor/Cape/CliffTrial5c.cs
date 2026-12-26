using System;
using System.Collections.Generic;
using System.Linq;
using PixelCity.LookTest;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using K = PixelCity.EditorTools.DensitySample.K;
using P = PixelCity.EditorTools.CapePlan;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-26（指示：Phase 4 試し5c）：岩どうしのすき間をなくした崖。割り方は、試し5b の崖（種 71）と同じ（CliffErosion に Fit を渡すと、割れ目はそのままで、ずれ・角の丸み・細いすき間・割れ目の線だけが変わる）。
    /// シーン：試し5b の崖（形・絵・材質は、試し5b のファイルのまま）と、直した崖。離れた所に、種を変えた例を3つ。岬のシーンと、試し5b のシーンは変えない。
    /// </summary>
    public static class CliffTrial5c
    {
        const float D = P.D, Up = P.Up; public const string ScenePath = "Assets/PixelCity/Scenes/Candidates/Cape_T5c_Cliff.unity", Folder = PixelAssetUtil.ModelFolder + "/Cape_T5c"; const string Tex = "Cape_T5c/cape_t5c_rock";
        public const int Seed = CliffTrial5b.Seed; static readonly int[] Seeds = { Seed, 69, 77, 67 }; public static readonly string[] Names = { "試し5b の崖", "直した崖", "種を変えた例 1", "種を変えた例 2", "種を変えた例 3" };

        [MenuItem("PixelCity/灯台の岬（Phase 4 段1）/試し5c すき間をなくした崖の見本のシーンを作る")] static void M() => Debug.Log("[PixelCity] " + Build());
        public static string Build(int samples = 5) { string s; using (new CapeSaveGuard()) s = Scene(samples); return s + "\n" + CapeSaveGuard.Last; }

        /// <summary>岩の付け方（数字は、ここの1か所）。</summary>
        public static CliffErosion.Fit Tight() => new CliffErosion.Fit { shift = 2f, turn = 0.5f, seam = 1f, wave = 2.6f, close = true };
        public static void Look(RockSkin k) { k.tight = true; k.line = 0.12f; k.vary = 0.11f; }
        public static (PixelMeshBuilder b, RockSkin skin, CliffErosion cut) Make(int seed, string png, Vector2 grassUv) => CliffTrial5b.Make(seed, png, grassUv, Tight(), Look);

        static string Scene(int samples)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew(); EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); DetailHouse.Folders(); string log = "", TexDir = PixelAssetUtil.TextureFolder + "/Cape_T5c", MatDir = PixelAssetUtil.MaterialFolder + "/Cape_T5c";
            foreach (var f in new[] { Folder, TexDir, MatDir }) if (!AssetDatabase.IsValidFolder(f)) AssetDatabase.CreateFolder(System.IO.Path.GetDirectoryName(f).Replace('\\', '/'), System.IO.Path.GetFileName(f));
            Material Load(string n) => AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/{n}.mat") ?? throw new InvalidOperationException("材質がない：" + n); Mesh Old(string folder, string n) => AssetDatabase.LoadAssetAtPath<Mesh>($"{folder}/{n}_Mesh.asset") ?? throw new InvalidOperationException("前の試しの形がない：" + n);
            Material rock = Load("Cape1/M_Cape_Rock"), grass = Load("M_Grass"), fringe = Load("Cape1/M_Cape_Fringe"), fence = Load("Cape1/M_Cape_Wood"), sea = Load("M_Sea_SeaWater"), stone = Load("Cape1/M_Cape_QuayWall"), pave = Load("Cape1/M_Cape_Paving"); var gs = PixelAssetUtil.UvScaleFor(grass); var st = DetailHouse.Open(ScenePath);
            void Put(Transform root, string name, Mesh m, Material[] mats, bool shadow = true) { var g = new GameObject(name); g.transform.SetParent(root, false); g.AddComponent<MeshFilter>().sharedMesh = m; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterials = mats; r.shadowCastingMode = shadow ? ShadowCastingMode.On : ShadowCastingMode.Off; }
            Mesh Base(string n) => Old(CliffTrial5.Folder, n); Put(null, "海の面", Base("海の面"), new[] { sea }, false); var cards = new List<(Vector3 p, K k, int v, float s, bool m)>();
            for (int i = 0; i < samples; i++)
            {
                var root = new GameObject(Names[i]).transform; root.position = CliffTrial5.Off(i); double t0 = sw.Elapsed.TotalSeconds; RockSkin skin;
                if (i == 0)
                {
                    // 試し5b の崖：試し5b のファイルをそのまま使う。棚の場所だけ、同じ種で計算し直す（絵は、一時の所に書いて、消す）
                    const string tmp = "Logs/t5b_tmp.png"; skin = CliffTrial5b.Make(CliffTrial5b.Seed, tmp, gs).skin; log += $"試し5b の崖：計算し直した絵が、試し5b のファイルと同じか {System.IO.File.ReadAllBytes(tmp).SequenceEqual(System.IO.File.ReadAllBytes(PixelAssetUtil.TextureFolder + "/Cape_T5b/cape_t5b_rock.png"))}\n"; System.IO.File.Delete(tmp); Put(root, "崖", Old(CliffTrial5b.Folder, CliffTrial5b.Names[1]), new[] { Load("Cape_T5b/M_Cape_T5b_Rock"), grass, fringe });
                }
                else
                {
                    string tx = i == 1 ? Tex : $"{Tex}_s{i - 1}"; var (b, sk, cut) = Make(Seeds[i - 1], $"{PixelAssetUtil.TextureFolder}/{tx}.png", gs); skin = sk; double t1 = sw.Elapsed.TotalSeconds; AssetDatabase.ImportAsset($"{PixelAssetUtil.TextureFolder}/{tx}.png"); var m = CornerBuilder.Lit("Cape_T5c/M_Cape_T5c_Rock" + (i == 1 ? "" : "_s" + (i - 1)), tx + ".png", Color.white, 0.1f); var used = b.KeepUsed(new[] { m, grass, fringe }); Put(root, "崖", PixelAssetUtil.SaveMesh(b, $"{Folder}/{Names[i]}_Mesh.asset"), used); log += $"{Names[i]}（種 {Seeds[i - 1]}）：{Tell(sk, cut)}、形と絵を作る {t1 - t0:F2}秒\n";
                }
                Put(root, "上の草地", Base("上の草地"), new[] { grass }); Put(root, "うしろの壁", Base("うしろの壁"), new[] { rock }); Put(root, "足もとの台", Base("足もとの台"), new[] { pave, stone }); Put(root, "木の柵", Base("木の柵"), new[] { fence }); CliffTrial5.People(root);
                log += CliffTrial5.Scatter(cards, i, skin.ledges.Where(l => l.depth >= 6f && l.area >= 50f).Select(l => (l.p * D, l.n, l.depth)).ToList(), skin.shelf);
            }
            DensitySample.Cards(new GameObject("草と花").transform, cards); DetailHouse.Lights(st, new GameObject[0], new Transform[0]); var vs = Views(); DetailHouse.Finish(st, vs); string gpu = BoardGpuStandard.Apply(ScenePath, true); DetailHouse.Finish(st, vs); return $"{log}{gpu}\n全部で {sw.Elapsed.TotalSeconds:F1}秒";
        }

        /// <summary>1つの崖の数：大きさと、角の丸み（となりと接する角／外へ出ている角。10%・真ん中・90%）。</summary>
        public static string Tell(RockSkin skin, CliffErosion cut)
        {
            string Q(bool open, string z) { var l = cut.edges.Where(q => q.open == open && (z == null || q.zone == z)).Select(q => q.r).OrderBy(q => q).ToList(); return l.Count == 0 ? $"{z} なし" : $"{z} {l[l.Count / 10]:F1}・{l[l.Count / 2]:F1}・{l[l.Count * 9 / 10]:F1}（{l.Count}）"; } var zs = new[] { "波の帯", "上と風の側", "そのほか", "奥のへこみ" };
            return $"かたまり {cut.rocks.Count}（見える {skin.size.Count}）、落ちた {cut.lost}、大きさ {CliffTrial5b.Sizes(skin)}、となりの一部にした細い破片 {skin.merged}、絵 {skin.charts}枚 1024×{skin.height}、となりが同じ原案 {skin.samePic}（切り出す所も同じ {skin.sameNext}）\n　接する角の丸み{Q(false, null)}、外へ出ている角 {string.Join(" ", zs.Select(z => Q(true, z)))}\n{skin.Tally}\n";
        }

        /// <summary>視点：試し5b と同じ番号・同じカメラ（0 試し5b・1 直した崖、2・3 近く、4〜6 種を変えた例、7〜12 まわり、13〜16 足もとと上の縁）。</summary>
        public static LookView[] Views() { var v = CliffTrial5.Views(Names).Concat(CliffTrial5b.Views().Skip(13)).ToArray(); for (int i = 13; i < v.Length; i++) v[i].name = v[i].name.Replace(CliffTrial5b.Names[1], "　").Replace(CliffTrial5b.Names[0], Names[0]).Replace("　", Names[1]); return v; }
    }
}
