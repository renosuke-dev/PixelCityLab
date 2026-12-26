using System;
using System.Collections.Generic;
using System.IO;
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
    /// 2026-12-26（指示：Phase 4 試し7。案58）：つながった1枚の面として彫った崖（CliffSheet）を、部品 5つで組み立てる見本。
    /// シーン：試し5c の崖（形・絵・材質は、試し5c のファイルのまま）と、彫った崖。離れた所に、種を変えた例 3つ、同じ部品をもう1回使った例、絵の持ち方 イ。岬のシーンと、試し5〜5c のシーンは変えない。
    /// </summary>
    public static class CliffTrial7
    {
        const float D = P.D, Up = P.Up; public const string ScenePath = "Assets/PixelCity/Scenes/Candidates/Cape_T7_Cliff.unity", Folder = PixelAssetUtil.ModelFolder + "/Cape_T7"; const string Tex = "Cape_T7/cape_t7_rock";
        public const int Seed = 66; static readonly int[] Seeds = { Seed, 75, 69, 62 }; public static readonly string[] Names = { "試し5c の崖", "彫った崖", "種を変えた例 1", "種を変えた例 2", "種を変えた例 3", "同じ部品をもう1回使った例", "絵の持ち方 イ" };
        /// <summary>見本の置き場所の番号（40 おき。原点から 220 をこえない）。</summary>
        public static readonly int[] Slot = { 0, 1, 2, 3, 4, -1, -2 };

        [MenuItem("PixelCity/灯台の岬（Phase 4 段1）/試し7 彫った崖の見本のシーンを作る")] static void M() => Debug.Log("[PixelCity] " + Build());
        public static string Build(int samples = 7) { string s; using (new CapeSaveGuard()) s = Scene(samples); return s + "\n" + CapeSaveGuard.Last; }

        // ---- 部品と、並べ方 ----
        static Vector3 W(int i) => P.W(CliffTrial5.Foot[i]) / D;
        static Vector3 T(int i) => (W(i + 1) - W(i)).normalized;
        static Vector3 Out(int i) { var t = CliffTrial5.Foot[i + 1] - CliffTrial5.Foot[i]; return P.Dir(new Vector2(t.y, -t.x).normalized); }
        static float Side => (W(1) - W(0)).magnitude - CliffSheet.Span;

        public sealed class Set { public List<CliffSheet> parts; public CliffInk ink; public Mesh stones; public int from; public double carve, paint, stone; }
        /// <summary>部品 5つ（まっすぐ 4、出隅 1）を彫り、絵を1枚に塗る。</summary>
        public static Set Carve(int seed, CarveRule k = null)
        {
            k = k ?? new CarveRule(); var sw = System.Diagnostics.Stopwatch.StartNew(); float a = Mathf.Round(Side * 0.57f), c = Mathf.Round(Side * 0.64f), w0 = CliffErosion.Windward(Out(0)), w1 = CliffErosion.Windward(Out(1));
            var s = new Set { parts = new List<CliffSheet> { new CliffSheet("まっすぐ 1", seed * 31 + 1, a, false, k, w0), new CliffSheet("まっすぐ 2", seed * 31 + 2, Side - a, false, k, w0), new CliffSheet("出隅", seed * 31 + 3, CliffSheet.CornerW, true, k, 0.6f), new CliffSheet("まっすぐ 3", seed * 31 + 4, c, false, k, w1), new CliffSheet("まっすぐ 4", seed * 31 + 5, Side - c, false, k, w1) } };
            s.carve = sw.Elapsed.TotalSeconds; s.ink = new CliffInk(seed * 7 + 1, k); s.ink.Bake(s.parts); s.paint = sw.Elapsed.TotalSeconds - s.carve; return s;
        }
        /// <summary>足もとの石（崩れた石と、丸い岩）：試し5c の計算を、そのまま使う（種も同じ）。</summary>
        public static void Stones(Set s, int seed)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew(); var c = new CliffErosion(seed, Up - 0.25f, -8f, CliffTrial5c.Tight()); c.Edge(W(0), W(1), Out(0), false, true); c.Edge(W(1), W(2), Out(1), true, false); var foot = c.rocks.Where(r => r.foot).ToList();
            float Wet(Vector3 q) { float a = Vector3.Dot(q, P.R), l = CliffErosion.WetTop + 5f * (Mathf.PerlinNoise(a * 0.045f + 11.3f, q.z * 0.03f + 4.7f) - 0.5f) + 3f * (Mathf.PerlinNoise(a * 0.21f + 3.1f, 8.2f) - 0.5f); return q.y < l ? 1f : q.y < l + 2f ? 0.55f : 0f; }
            const string tmp = "Logs/t7_stone.png"; var b = new PixelMeshBuilder(3); var skin = new RockSkin(seed * 7 + 1, 0.40f) { wet = Wet, crack = 0.86f, side = 0.80f, sliver = CliffErosion.Sliver, underFrom = 215f }; CliffTrial5c.Look(skin); skin.Build(foot, b, q => q.y < -1.5f, tmp); s.stones = new Mesh { indexFormat = IndexFormat.UInt32 }; b.WriteTo(s.stones); s.from = s.ink.Append(tmp); File.Delete(tmp); s.stone = sw.Elapsed.TotalSeconds;
        }
        /// <summary>部品を並べて、崖1つにする。again＝左の辺の 2つの部品を、右の辺でも、裏返して、順番を変えて使う。</summary>
        public static CliffRow Join(Set s, Vector2 grassUv, bool again = false, int seed = Seed)
        {
            var r = new CliffRow(s.ink, grassUv); var p = s.parts; r.Place(p[0], W(0), T(0), Out(0)); r.Place(p[1], W(0) + T(0) * p[0].w, T(0), Out(0)); r.Place(p[2], W(0) + T(0) * Side, T(0), Out(0), false, T(1), Out(1)); var at = W(1) + T(1) * CliffSheet.Span;
            if (!again) { r.Place(p[3], at, T(1), Out(1)); r.Place(p[4], at + T(1) * p[3].w, T(1), Out(1)); } else { r.Place(p[0], at, T(1), Out(1), true); r.Place(p[1], at + T(1) * p[0].w, T(1), Out(1), true); }
            if (s.stones != null) r.Stones(s.stones, s.from); r.Finish(seed); return r;
        }

        // ---- 数 ----
        static float Q(List<float> l, float q) { l.Sort(); return l.Count == 0 ? 0 : l[(int)((l.Count - 1) * q)]; }
        public static string Tell(Set s, CliffRow r)
        {
            var z = s.parts.SelectMany(p => p.cells).Select(c => Mathf.Sqrt(Mathf.Max(0f, c.size.x * c.size.y)) / P.Person).ToList(); var g = s.parts.SelectMany(p => p.groove).ToList(); var v = s.parts.SelectMany(p => p.bevel).ToList(); var st = s.parts.SelectMany(p => p.stepDepth).ToList();
            return $"　部品 {string.Join("、", s.parts.Select(p => $"{p.name}（幅 {p.w:F0}、張り出し {p.columns}、区画 {p.cells.Count}、段 {p.steps}）"))}\n　区画 {z.Count}、大きさ 小 {Q(z, 0):F2}・真ん中 {Q(z, .5f):F2}・大 {Q(z, 1):F2}（0.3〜0.8 は {100f * z.Count(q => q >= 0.3f && q <= 0.8f) / z.Count:F0}%）、となりが同じ原案 {s.ink.same}\n　溝の深さ 真ん中 {Q(g, .5f):F1}・90% {Q(g, .9f):F1}、落とした角 {v.Count}（真ん中 {Q(v, .5f):F1}）、段 {st.Count}か所（出 真ん中 {Q(st, .5f):F0}ドット）、棚 {r.ledges.Count}（草 {s.parts.Sum(p => p.ledges.Count(l => l.grass))}）\n　絵 {CliffInk.AW}×{s.ink.height}（うち石 {s.ink.height - s.from}）、つなぎ目 {r.seams}、面の高さが合わない点 {r.off}・最大差 {r.gap:F4}ドット、開いた縁 {s.parts.Sum(p => p.OpenEdges())}、石 {r.stones} 三角形、彫る {s.carve:F2}秒・塗る {s.paint:F2}秒・石 {s.stone:F2}秒\n";
        }

        // ---- シーン ----
        static void Save(Texture2D t, string name) { string p = $"{PixelAssetUtil.TextureFolder}/{name}.png"; File.WriteAllBytes(p, t.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(t); AssetDatabase.ImportAsset(p); }
        static string Scene(int samples)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew(); EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); DetailHouse.Folders(); string log = "", TexDir = PixelAssetUtil.TextureFolder + "/Cape_T7", MatDir = PixelAssetUtil.MaterialFolder + "/Cape_T7";
            foreach (var f in new[] { Folder, TexDir, MatDir }) if (!AssetDatabase.IsValidFolder(f)) AssetDatabase.CreateFolder(Path.GetDirectoryName(f).Replace('\\', '/'), Path.GetFileName(f));
            Material Load(string n) => AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/{n}.mat") ?? throw new InvalidOperationException("材質がない：" + n); Mesh Old(string folder, string n) => AssetDatabase.LoadAssetAtPath<Mesh>($"{folder}/{n}_Mesh.asset") ?? throw new InvalidOperationException("前の試しの形がない：" + n);
            Material rock = Load("Cape1/M_Cape_Rock"), grass = Load("M_Grass"), fringe = Load("Cape1/M_Cape_Fringe"), fence = Load("Cape1/M_Cape_Wood"), sea = Load("M_Sea_SeaWater"), stone = Load("Cape1/M_Cape_QuayWall"), pave = Load("Cape1/M_Cape_Paving"); var gs = PixelAssetUtil.UvScaleFor(grass); var st = DetailHouse.Open(ScenePath);
            void Put(Transform root, string name, Mesh m, Material[] mats, bool shadow = true) { var g = new GameObject(name); g.transform.SetParent(root, false); g.AddComponent<MeshFilter>().sharedMesh = m; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterials = mats; r.shadowCastingMode = shadow ? ShadowCastingMode.On : ShadowCastingMode.Off; }
            Mesh Base(string n) => Old(CliffTrial5.Folder, n); Put(null, "海の面", Base("海の面"), new[] { sea }, false); var cards = new List<(Vector3 p, K k, int v, float s, bool m)>(); Set main = null; CliffRow mainRow = null; Mesh mainMesh = null;
            for (int i = 0; i < samples; i++)
            {
                var root = new GameObject(Names[i]).transform; root.position = CliffTrial5.Off(Slot[i]); List<(Vector3 p, Vector3 n, float depth)> led; List<Vector3> shelf;
                if (i == 0)
                {
                    // 試し5c の崖：試し5c のファイルをそのまま使う。棚の場所だけ、同じ種で計算し直す（絵は、一時の所に書いて、消す）
                    const string tmp = "Logs/t5c_tmp.png"; var skin = CliffTrial5c.Make(CliffTrial5c.Seed, tmp, gs).skin; log += $"試し5c の崖：計算し直した絵が、試し5c のファイルと同じか {File.ReadAllBytes(tmp).SequenceEqual(File.ReadAllBytes(PixelAssetUtil.TextureFolder + "/Cape_T5c/cape_t5c_rock.png"))}\n"; File.Delete(tmp); log += $"　棚 {skin.ledges.Count(l => l.depth >= 6f && l.area >= 50f)}\n"; Put(root, "崖", Old(CliffTrial5c.Folder, CliffTrial5c.Names[1]), new[] { Load("Cape_T5c/M_Cape_T5c_Rock"), grass, fringe }); led = skin.ledges.Where(l => l.depth >= 6f && l.area >= 50f).Select(l => (l.p * D, l.n, l.depth)).ToList(); shelf = skin.shelf;
                }
                else
                {
                    bool again = i == 5, small = i == 6, seedOnly = i > 1 && i < 5; int seed = seedOnly ? Seeds[i - 1] : Seed; var s = main; if (i == 1 || seedOnly) { s = Carve(seed); Stones(s, seed); } var row = small ? mainRow : Join(s, gs, again, seed); string tx = Tex + (seedOnly ? "_s" + (i - 1) : ""); Mesh mesh = mainMesh; Material m;
                    if (small) { Save(s.ink.Small(), Tex + "_small"); Save(s.ink.Pattern(), Tex + "_repeat"); m = CornerBuilder.Lit("Cape_T7/M_Cape_T7_Rock_Small", Tex + "_small.png", Color.white, 0.1f); m.SetTexture("_DetailAlbedoMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{PixelAssetUtil.TextureFolder}/{Tex}_repeat.png")); m.SetTextureScale("_DetailAlbedoMap", s.ink.PatternTiles); m.SetFloat("_DetailAlbedoMapScale", 1f); m.EnableKeyword("_DETAIL_MULX2"); EditorUtility.SetDirty(m); }
                    else { if (!again) Save(s.ink.Texture(), tx); m = CornerBuilder.Lit("Cape_T7/M_Cape_T7_Rock" + (seedOnly ? "_s" + (i - 1) : ""), tx + ".png", Color.white, 0.1f); row.b.KeepUsed(new[] { m, grass, fringe }); mesh = PixelAssetUtil.SaveMesh(row.b, $"{Folder}/{Names[i]}_Mesh.asset"); log += $"{Names[i]}（種 {seed}）：三角形 {mesh.triangles.Length / 3}（{mesh.triangles.Length / 3 / 2658f:F2}倍）\n{Tell(s, row)}"; }
                    if (i == 1) { main = s; mainRow = row; mainMesh = mesh; } Put(root, "崖", mesh, new[] { m, grass, fringe }); led = row.ledges; shelf = row.shelf;
                }
                Put(root, "上の草地", Base("上の草地"), new[] { grass }); Put(root, "うしろの壁", Base("うしろの壁"), new[] { rock }); Put(root, "足もとの台", Base("足もとの台"), new[] { pave, stone }); Put(root, "木の柵", Base("木の柵"), new[] { fence }); CliffTrial5.People(root); log += CliffTrial5.Scatter(cards, Slot[i], led, shelf);
            }
            DensitySample.Cards(new GameObject("草と花").transform, cards); DetailHouse.Lights(st, new GameObject[0], new Transform[0]); var vs = Views(); DetailHouse.Finish(st, vs); string gpu = BoardGpuStandard.Apply(ScenePath, true); DetailHouse.Finish(st, vs); return $"{log}{gpu}\n全部で {sw.Elapsed.TotalSeconds:F1}秒";
        }

        /// <summary>視点：試し5c と同じ番号・同じカメラ（0 試し5c・1 彫った崖、2・3 近く、4〜6 種を変えた例、7〜12 まわり、13〜16 足もとと上の縁）。17 同じ部品をもう1回使った例、18・19 絵の持ち方 イ（固定、近く）。</summary>
        public static LookView[] Views()
        {
            var v = CliffTrial5.Views(Names).Concat(CliffTrial5b.Views().Skip(13)).ToList(); for (int i = 13; i < v.Count; i++) v[i].name = v[i].name.Replace(CliffTrial5b.Names[1], "　").Replace(CliffTrial5b.Names[0], Names[0]).Replace("　", Names[1]);
            LookView To(int from, int i, string n) { var f = v[from]; return new LookView { name = n, focus = f.focus - CliffTrial5.Off(1) + CliffTrial5.Off(Slot[i]), yaw = f.yaw, pitch = f.pitch, distance = f.distance, fov = f.fov }; } v.Add(To(1, 5, Names[5])); v.Add(To(1, 6, Names[6])); v.Add(To(3, 6, Names[6] + " 近く")); return v.ToArray();
        }
        /// <summary>部品のつなぎ目の線（世界の座標。彫った崖＝1、同じ部品をもう1回使った例＝5）。</summary>
        public static List<Vector3[]> SeamLines(int i) { var s = Carve(Seed); var r = Join(s, Vector2.one, i == 5); return r.ends.Take(r.ends.Count - 1).Select(l => l.Select(q => q * D + CliffTrial5.Off(Slot[i])).ToArray()).ToList(); }
    }
}
