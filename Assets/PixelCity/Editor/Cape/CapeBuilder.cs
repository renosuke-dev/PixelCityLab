using System;
using System.Collections.Generic;
using System.Linq;
using PixelCity.LookTest;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using K = PixelCity.EditorTools.DensitySample.K;
using Object = UnityEngine.Object;
using P = PixelCity.EditorTools.CapePlan;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-26（指示：Phase 4 段1 その1 土台。その1c で、岸壁と中の段を広げ、その1d で、左手前の入り江・滝の崖・砂浜を作った）：場面「灯台の岬と、小さな港」の土台。3段の崖、階段、台、灯台と付属の建物、草木、人2人。
    /// - 割り付けの数字は CapePlan、崖の形は CapeCliff、絵は Pipeline/phase4_s1/make_textures.py（元は Codex の原案 6枚）。乱数の種は固定。
    /// - シーンは、海辺の町のシーンの写しから、町の物を外して作る（試し2〜4 と同じ。太陽・画面効果・カメラの仕組みが、町と同じになる）。光は、再生中に Phase4Look.Apply（試し1 の値）。
    /// メニュー「PixelCity > 灯台の岬（Phase 4 段1） > 土台のシーンを作る」。
    /// </summary>
    public static class CapeBuilder
    {
        const float D = P.D;
        public const string ScenePath = "Assets/PixelCity/Scenes/Candidates/Cape_Phase4.unity", Folder = PixelAssetUtil.ModelFolder + "/Cape1", MatFolder = PixelAssetUtil.MaterialFolder + "/Cape1", AnnexName = "Cape_Annex", TowerName = "Cape_Lighthouse";
        /// <summary>人が歩ける面の物（次の指示の、歩いて見る仕組みで使う）。</summary>
        public const string WalkRoot = "歩ける面";

        // ================= 材質 =================
        static Material Lit(string name, string tex, float smooth = 0.1f) => CornerBuilder.Lit("Cape1/M_Cape_" + name, tex, Color.white, smooth);
        static Material Load(string n) => AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/{n}.mat") ?? throw new InvalidOperationException("材質がない：" + n);
        sealed class Mats { public Material rock, fringe, fence, grass, dirt, pave, stone, cap, step, section, water, sea, sand, wet, white, red, slate, wood, black, glass, lantern, door, foot; public Material[] shore; }
        static Mats Make()
        {
            foreach (var f in new[] { MatFolder, Folder }) if (!AssetDatabase.IsValidFolder(f)) AssetDatabase.CreateFolder(System.IO.Path.GetDirectoryName(f).Replace('\\', '/'), System.IO.Path.GetFileName(f));
            string fp = PixelAssetUtil.TextureFolder + "/Cape1/grass_tuft_cape_fringe.png"; var ti = (TextureImporter)AssetImporter.GetAtPath(fp); if (ti.wrapModeU != TextureWrapMode.Repeat) { ti.wrapModeU = TextureWrapMode.Repeat; ti.wrapModeV = TextureWrapMode.Clamp; ti.SaveAndReimport(); }
            var m = new Mats { rock = Lit("Rock", "Cape1/cape_rock.png"), pave = Lit("Paving", "Cape1/cape_paving.png"), stone = Lit("QuayWall", "Cape1/cape_quaywall.png"), cap = CornerBuilder.Lit("Cape1/M_Cape_Har_Cap", "Cape1/cape_quaywall.png", new Color(1.34f, 1.27f, 1.18f), 0.1f) /* 階段の壁の笠の石と同じ（CapeHarbor） */, step = Lit("Step", "Cape1/cape_step.png") /* 階段の段だけ。段2 その6 で、岸壁の石の色を変えたとき、段は、前の色の絵のまま */, section = Lit("Section", "Cape1/cape_section.png"), white = Lit("LhWall", "Cape1/cape_lhwall_s.png"), red = Lit("LhRed", "Cape1/cape_lhred_s.png"), foot = Lit("LhFoot", "Cape1/cape_lhfoot_s.png"), slate = Lit("Slate", "Cape1/cape_slate.png") };
            m.fringe = PixelAssetUtil.EnsureCutoutMaterial("Cape1/M_Cape_Fringe", "Cape1/grass_tuft_cape_fringe.png", 0.1f); m.grass = Load("M_Grass"); m.dirt = Load("M_sea_trail_dirt"); m.water = Load("M_Seaside_SeaCut_1b"); m.sea = Load("M_Sea_SeaWater"); m.sand = Load("M_Sea_sea_sand"); m.wet = Load("M_Sea_sea_wetsand"); m.shore = new[] { Load("M_Seaside_SeaShore1"), Load("M_Seaside_SeaShore2"), Load("M_Seaside_SeaShore3") };
            m.wood = CornerC3.Materials().wood; m.fence = CornerBuilder.Lit("Cape1/M_Cape_Wood", AssetDatabase.GetAssetPath(m.wood.GetTexture("_BaseMap")).Substring(PixelAssetUtil.TextureFolder.Length + 1), new Color(0.60f, 0.54f, 0.50f), 0.1f); m.black = Load("M_Sea2_BlackMetal"); m.door = Load("M_Sea2_LhDoor"); m.glass = DetailHouse.LitGlass();
            // 灯室：窓の明かりの絵を、面の色と発光の両方に使う（試し4 の、点いた窓と同じ強さ）
            m.lantern = Lit("Lantern", "DensitySample2/ds2_window_glow.png"); var g = AssetDatabase.LoadAssetAtPath<Texture2D>(PixelAssetUtil.TextureFolder + "/DensitySample2/ds2_window_glow.png"); m.lantern.SetTexture("_EmissionMap", g); m.lantern.SetColor("_EmissionColor", TownEffectsBuilder.GlowIntensity); m.lantern.EnableKeyword("_EMISSION"); m.lantern.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive; EditorUtility.SetDirty(m.lantern); return m;
        }

        // ================= 建物 =================
        /// <summary>付属の建物：試し4 の作り込んだ家と同じ大きさ・同じ作り（軒 1.0、屋根の上 1.6、扉 0.7、窓 0.4）。瓦だけ、青みの灰色。</summary>
        static string BuildAnnex(Mats m)
        {
            Material Ds(string k) => Load("DensitySample2/M_DS2_" + k); var o = DetailHouse.H3; var h = new DensitySample.House { name = AnnexName, wall = o.wall, roof = o.roof, door = o.door, W = o.W, Dep = o.Dep, doorAt = o.doorAt, win = o.win, back = o.back, chimney = true, side = 1 };
            string log = DensitySample.BuildHouse(h, (s, d) => { s.tileCourse = DetailHouse.Course * D; s.ridgeTileLength = DetailHouse.RidgeLen * D; d.mats[WallKit.Wall] = Ds("Wall_H3"); d.mats[WallKit.Roof] = m.slate; d.mats[WallKit.Stone] = Ds("FootStone"); d.mats[WallKit.Chimney] = Ds("ChimneyBrick"); d.mats[WallKit.Window] = m.glass; var r = d.rules; d.roof = q => DetailHouse.Roof(s, r, q); });
            return log + $"、瓦の段の線を外した {DetailHouse.DropCourseLines(h)}";
        }

        /// <summary>灯台（ドット）：石の台 r40・高さ 12、塔 r32→23・高さ 120、回廊、灯室、瓦の円すい屋根。いちばん上が 194（人の背丈の 3.59倍）。石の段は 6ドット（2026-12-31 まで 8）、瓦の段は 8ドット。</summary>
        static string BuildTower(Mats m)
        {
            var k = new Dan2Kit(m.stone, m.white, m.red, m.black, m.slate, m.lantern, m.glass, m.door, m.wood, m.foot).Sprite(6, 7); var c = Vector3.zero; const int N = 24;
            void Fr(int s, float r0, float r1, float y0, float y1, bool outw = true, int n = N) => k.Frustum(s, c, r0 * D, r1 * D, y0 * D, y1 * D, n, outw); void Ring(int s, float r0, float r1, float y, bool down = false) => k.Ring(s, c, r0 * D, r1 * D, y * D, N, down);
            Fr(9, 41, 40, 0, 12); Ring(0, 30, 40, 12); float R(float y) => Mathf.Lerp(32f, 23f, (y - 12f) / 120f);
            foreach (var (y0, y1, s) in new[] { (12f, 48f, 1), (48f, 66f, 2), (66f, 92f, 1), (92f, 110f, 2), (110f, 132f, 1) }) Fr(s, R(y0), R(y1), y0, y1);
            Vector3 Dv(float a) => new Vector3(Mathf.Sin(a * Mathf.Deg2Rad), 0, -Mathf.Cos(a * Mathf.Deg2Rad)); // 0＝扉の向き（−Z）
            void Panel(int s, float a, float y, float w, float h, float off) { var n = Dv(a); var t = new Vector3(-n.z, 0, n.x); k.Panel(s, n * ((R(y - h * 0.5f) + off) * D) + Vector3.up * (y * D), t * (-w * 0.5f * D), Vector3.up * (h * 0.5f * D), n); }
            void Bx(int s, float a, float r, float y0, float y1, float w, float dep) { var n = Dv(a); k.b.SetTransform(Matrix4x4.TRS(n * (r * D) + Vector3.up * (y0 * D), Quaternion.LookRotation(-n, Vector3.up), Vector3.one)); k.Box(s, new Vector3(-w * 0.5f, 0, -dep * 0.5f) * D, new Vector3(w * 0.5f, y1 - y0, dep * 0.5f) * D); k.b.SetTransform(null); }
            Panel(7, 0, 28, 18, 32, 1.2f); Bx(8, 0, R(46) + 2, 45, 48, 24, 8); foreach (float x in new[] { -21f, 21f }) Bx(0, x, R(28) + 0.5f, 12, 45, 4, 4);
            foreach (var (a, y) in new[] { (0f, 79f), (-75f, 56f), (-75f, 100f), (90f, 79f), (180f, 79f) }) { /* 段1 その5：目標の絵の割合（灯台の高さの 5%・3%）へ。前は 10×15 */ Panel(6, a, y, 6, 10, 1.2f); Bx(8, a, R(y - 5.5f) + 1f, y - 6.5f, y - 5f, 8, 3.5f); Bx(8, a, R(y + 5.5f) + 1f, y + 5f, y + 6.3f, 8, 3); }
            // 回廊
            for (int i = 0; i < 12; i++) Bx(8, i * 30 + 15, 27.5f, 126, 132, 4, 9); Ring(3, 0, 34, 132, true); Fr(3, 34, 34, 132, 136); Ring(3, 0, 34, 136); for (int i = 0; i < 12; i++) Bx(3, i * 30, 32, 136, 150, 3.4f, 3.4f);
            foreach (var (y0, y1) in new[] { (141f, 143.5f), (148.5f, 151.5f) }) { Fr(3, 33.4f, 33.4f, y0, y1); Fr(3, 30.8f, 30.8f, y0, y1, false); Ring(3, 30.8f, 33.4f, y1); Ring(3, 30.8f, 33.4f, y0, true); }
            // 灯室
            Fr(1, 20, 20, 136, 143); Fr(5, 18, 18, 143, 163); Ring(3, 0, 20, 143); for (int i = 0; i < 8; i++) Bx(3, i * 45 + 22.5f, 18.3f, 143, 163, 3.2f, 2.4f); Fr(3, 19.4f, 19.4f, 151.5f, 153.5f); Fr(3, 21, 21, 161, 164);
            // 屋根：斜面 8ドットを1段として 4段
            float[] rr = { 26, 20.4f, 14.8f, 9.2f, 3.4f }; Ring(8, 0, 26, 163, true); for (int i = 0; i < 4; i++) { float y0 = 163 + i * 5.75f, y1 = y0 + 5.75f; for (int j = 0; j < N; j++) { float a0 = j * 360f / N, a1 = (j + 1) * 360f / N, u0 = j * 2f * Mathf.PI * rr[i] / N / 128f, u1 = (j + 1) * 2f * Mathf.PI * rr[i] / N / 128f, v0 = i * 8f / 128f, v1 = v0 + 7.99f / 128f; k.b.AddQuadFacing(4, Dv(a0) * (rr[i] * D) + Vector3.up * (y0 * D), Dv(a0) * (rr[i + 1] * D) + Vector3.up * (y1 * D), Dv(a1) * (rr[i + 1] * D) + Vector3.up * (y1 * D), Dv(a1) * (rr[i] * D) + Vector3.up * (y0 * D), new Vector2(u0, v0), new Vector2(u0, v1), new Vector2(u1, v1), new Vector2(u1, v0), Dv((a0 + a1) * 0.5f) + Vector3.up); } }
            Bx(3, 0, 0, 185, 190, 5, 5); Bx(3, 0, 0, 190, 194, 3, 3); k.SavePrefab(TowerName, Folder); return "灯台：高さ 194ドット";
        }

        // ================= シーン =================
        [MenuItem("PixelCity/灯台の岬（Phase 4 段1）/1 灯台と付属の建物を作る")] static void M1() => Debug.Log("[PixelCity] " + BuildParts());
        [MenuItem("PixelCity/灯台の岬（Phase 4 段1）/2 土台のシーンを作る（彫った崖、組み合わせ A の草木）")] static void M2() => Debug.Log("[PixelCity] " + Build());
        [MenuItem("PixelCity/灯台の岬（Phase 4 段1）/2b 土台のシーンを作る（前の、柱を並べた崖と、前の草木）")] static void M2b() => Debug.Log("[PixelCity] " + Build(false));
        [MenuItem("PixelCity/灯台の岬（Phase 4 段1）/2c 土台のシーンを作る（彫った崖、前の草木）")] static void M2c() => Debug.Log("[PixelCity] " + Build(true, false));
        [MenuItem("PixelCity/灯台の岬（Phase 4 段1）/2e 土台のシーンを作る（岩を足す前。洞窟・アーチ・海の岩なし）")] static void M2e() => Debug.Log("[PixelCity] " + Build(true, true, false));
        [MenuItem("PixelCity/灯台の岬（Phase 4 段1）/2f 土台のシーンを作る（前の海。2枚の板）")] static void M2f() => Debug.Log("[PixelCity] " + Build(true, true, true, false));
        [MenuItem("PixelCity/灯台の岬（Phase 4 段1）/2g 土台のシーンを作る（滝を足す前）")] static void M2g() => Debug.Log("[PixelCity] " + Build(true, true, true, true, false));
        [MenuItem("PixelCity/灯台の岬（Phase 4 段1）/2h 土台のシーンを作る（滝を直す前。水たまりから落ちる、2枚の面の滝）")] static void M2h() => Debug.Log("[PixelCity] " + Build(true, true, true, true, true, 1));
        [MenuItem("PixelCity/灯台の岬（Phase 4 段1）/2i 水が集まる所を計算し直して、沢の道から、土台のシーンを作る")] static void M2i() { CapeStream.Replan = true; Debug.Log("[PixelCity] " + Build()); }
        [MenuItem("PixelCity/灯台の岬（Phase 4 段1）/2d 草木の場所の表を、決まりから作り直して、土台のシーンを作る")] static void M2d() { CapePlants.Replan = true; Debug.Log("[PixelCity] " + Build()); }

        [MenuItem("PixelCity/灯台の岬（Phase 4 段1）/2j 土台のシーンを作る（踏み跡を足す前）")] static void M2j() { CapeTread.On = false; try { Debug.Log("[PixelCity] " + Build()); } finally { CapeTread.On = true; } }

        [MenuItem("PixelCity/灯台の岬（Phase 4 段1）/2k 土台のシーンを作る（前の台とカメラ。案ア。段2 その1b より前）")] static void M2k() { P.WideSea = false; try { Debug.Log("[PixelCity] " + Build()); } finally { P.WideSea = true; } }

        [MenuItem("PixelCity/灯台の岬（Phase 4 段1）/2l 土台のシーンを作る（家・倉庫・低い建物を入れる前。段2 その2 より前）")] static void M2l() { CapeHouses.On = false; try { Debug.Log("[PixelCity] " + Build()); } finally { CapeHouses.On = true; } }

        [MenuItem("PixelCity/灯台の岬（Phase 4 段1）/2m 土台のシーンを作る（港の物を入れる前。桟橋・防波堤・階段の壁・足した柵なし。段2 その3）")] static void M2m() { CapeHarbor.On = false; try { Debug.Log("[PixelCity] " + Build()); } finally { CapeHarbor.On = true; } }

        [MenuItem("PixelCity/灯台の岬（Phase 4 段1）/2n 土台のシーンを作る（明かり・煙・映り込みを入れる前。段2 その4 より前）")] static void M2n() { CapeLantern.On = false; try { Debug.Log("[PixelCity] " + Build()); } finally { CapeLantern.On = true; } }
        /// <summary>段2 その5：立っている人のいない岬（比べる時用）。</summary>
        [MenuItem("PixelCity/灯台の岬（Phase 4 段1）/2o 土台のシーンを作る（立っている人なし。段2 その5）")] static void M2o() { CapePeople.On = false; try { Debug.Log("[PixelCity] " + Build()); } finally { CapePeople.On = true; } }

        /// <summary>どこまで進んだかを、すぐにディスクへ書く（途中で PC が落ちても、どの段で落ちたかが残る）。</summary>
        static void Step(string s) { using var f = new System.IO.FileStream("Logs/cape_build.txt", System.IO.FileMode.Append); var b = System.Text.Encoding.UTF8.GetBytes($"{DateTime.Now:MM-dd HH:mm:ss.f} {s}（メモリ {GC.GetTotalMemory(false) / 1048576}MB）\n"); f.Write(b, 0, b.Length); f.Flush(true); }

        public static string BuildParts()
        {
            string log; using (new CapeSaveGuard()) { Step("== 建物：始め"); EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); DetailHouse.Folders(); var m = Make(); Step("材質"); log = BuildAnnex(m); Step("付属の建物"); log += "\n" + BuildTower(m); Step("灯台"); AssetDatabase.SaveAssets(); Step("保存"); }
            return log + "\n" + CapeSaveGuard.Last;
        }

        /// <summary>carved：彫った崖（CapeRelief。段1 その2a）。false なら、前の、柱を並べた崖（CapeCliff）で作り直す。mix：組み合わせ A の草木（CapePlants。段1 その2b）。false なら、前の草木（町の草木を縮めた物）を、前と同じ場所に置く。rocks：洞窟・アーチ・海の岩（CapeRocks。段1 その2c）。sea：深さの色・透け・泡・寄せる波のある海（CapeSea。段1 その3a）。false なら、前の海（2枚の板）だけ。</summary>
        public static string Build(bool carved = true, bool mix = true, bool rocks = true, bool sea = true, bool fall = true, int fallVer = 2) { string log; bool houses = CapeHouses.On, harbor = CapeHarbor.On, lamps = CapeLantern.On; CapeHouses.On = houses && carved && mix && rocks && sea && fall && fallVer == 2 && CapeTread.On && P.WideSea; /* 段2 その2：家と倉庫は、今の形の岬だけに置く */ CapeHarbor.On = harbor && CapeHouses.On; /* 段2 その3：港の物も、同じ */ CapeLantern.On = lamps && CapeHarbor.On; /* 段2 その4：明かりと煙も、同じ */ try { CapeFall.On = fall && carved && mix && rocks && sea; CapeFall.Ver = fallVer; using (new CapeSaveGuard()) { log = Scene(carved, carved && mix, carved && mix && rocks, carved && mix && rocks && sea, fall); Step("歩く仕組み"); log += "\n" + CapeWalk.AddToScene(); if (carved && mix && rocks && sea && fall && fallVer == 2) log += "\n" + CapeTune.AddToScene(); /* 段1 その4b：調整の画面。今の形の岬だけに置く */ } } finally { CapeHouses.On = houses; CapeHarbor.On = harbor; CapeLantern.On = lamps; } return log + "\n" + CapeSaveGuard.Last; }

        static string Scene(bool carved, bool mix, bool rocks, bool sea, bool fall)
        {
            Step("== シーン：始め"); EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); DetailHouse.Folders(); var m = Make(); string log = ""; DensitySample.Made.Clear(); DensitySample.ThickLog.Clear();
            var st = DetailHouse.Open(ScenePath); var count = new SortedDictionary<string, int>(); void Count(string k, int n = 1) => count[k] = (count.TryGetValue(k, out int c) ? c : 0) + n; var rng = new System.Random(20261226); float Rn(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            var top = new Dictionary<string, Transform>(); Transform Top(string n) { if (!top.TryGetValue(n, out var t)) top[n] = t = new GameObject(n).transform; return t; }
            GameObject Put(string group, string name, PixelMeshBuilder b, Material[] mats, bool shadow = true, bool own = false) { var g = new GameObject(name); g.transform.SetParent(Top(group), false); var used = b.KeepUsed(mats); g.AddComponent<MeshFilter>().sharedMesh = PixelAssetUtil.SaveMesh(b, $"{Folder}/{name}{(own && carved ? "_彫り" : "")}_Mesh.asset"); var r = g.AddComponent<MeshRenderer>(); r.sharedMaterials = used; r.shadowCastingMode = shadow ? ShadowCastingMode.On : ShadowCastingMode.Off; return g; }
            PixelMeshBuilder New(params Material[] ms) { var b = new PixelMeshBuilder(ms.Length); for (int i = 0; i < ms.Length; i++) b.SetUvScale(i, PixelAssetUtil.UvScaleFor(ms[i])); return b; }
            void Flat(PixelMeshBuilder b, int s, Vector2[] poly, float y, Func<Vector3, Vector2> uv, bool down = false) { foreach (var (i, j, k) in P.Tris(poly)) { Vector3 p = P.W(poly[i], y), q = P.W(poly[j], y), r = P.W(poly[k], y); b.AddTriangle(s, p, q, r, uv(p), uv(q), uv(r), down ? Vector3.down : Vector3.up); } }
            Vector2 XZ(Vector3 p) => new Vector2(p.x, p.z); var gs = PixelAssetUtil.UvScaleFor(m.grass);

            // ---- 台：海の面、断面、底 ----
            {
                var b = New(m.sea); Flat(b, 0, P.Base, 0f, XZ); string seaG = sea ? CapeSea.OldGroup : CapeSea.Group; /* 段1 その3a：前の海は、「前の海」の下にしまう */ Put(seaG, "海の面", b, new[] { m.sea }, false);
                b = New(m.water, m.section, m.stone); float u = 0; for (int i = 0; i < P.Base.Length; i++) { Vector2 a = P.Base[i], c = P.Base[(i + 1) % P.Base.Length]; float l = (c - a).magnitude * P.S; var o = P.Dir(new Vector2((c - a).y, -(c - a).x)); void Q(int s, float y0, float y1, float v0) => b.AddQuadFacing(s, P.W(a, y0), P.W(a, y1), P.W(c, y1), P.W(c, y0), new Vector2(u, v0), new Vector2(u, v0 + (y1 - y0) * D), new Vector2(u + l, v0 + (y1 - y0) * D), new Vector2(u + l, v0), o); Q(0, -P.Cut, 0, 0); Q(1, P.Bottom, -P.Cut, 0); u += l; }
                Flat(b, 2, P.Base, P.Bottom, XZ, true); Put(seaG, "台の断面", b, new[] { m.water, m.section, m.stone });
                // 岸の近くの明るい海：岸からの距離で 3段（8ドットの四角。今の材質のまま）
                var land = new[] { P.UpP, P.MidP, P.QuayP, P.Beach }; b = New(m.shore); const float C = 8f / P.Person; float bx0 = P.Base.Min(q => q.x), bx1 = P.Base.Max(q => q.x), by0 = P.Base.Min(q => q.y), by1 = P.Base.Max(q => q.y); for (float f = by0; f < by1; f += C) { int k0 = -1; float r0 = 0; for (float r = bx0; ; r += C) { var q = new Vector2(r + C * 0.5f, f + C * 0.5f); int k = -1; if (r < bx1 && P.Inside(P.Base, q) && P.EdgeDist(P.Base, q) > C * 0.7f) { float d = land.Min(l => P.Inside(l, q) ? 0f : P.EdgeDist(l, q)); k = d < 0.75f ? 0 : d < 1.15f ? 1 : d < 1.6f ? 2 : -1; if (land.Any(l => P.Inside(l, q) && P.EdgeDist(l, q) > 0.5f)) k = -1; } if (k != k0) { if (k0 >= 0) { Vector3 A = P.W(r0, f, 0.4f), B = P.W(r0, f + C, 0.4f), G = P.W(r, f + C, 0.4f), H = P.W(r, f, 0.4f); b.AddQuad(k0, A, B, G, H, XZ(A), XZ(B), XZ(G), XZ(H), Vector3.up); } k0 = k; r0 = r; } if (r >= bx1) break; } }
                Put(seaG, "岸の近くの海", b, m.shore, false);
                // 砂浜：波打ちぎわの点ごとに、岸壁の下の線まで、9つに分ける。手前の2つ（0.4 まで）が、濡れた砂。高さは SandY
                b = New(m.wet, m.sand); var sh = P.ShoreLine; var bk = P.BeachBack.Reverse().ToArray(); float bl = (bk[1] - bk[0]).magnitude, br = (bk[2] - bk[1]).magnitude; Vector2 Bk(float k) { k *= bl + br; return k < bl ? Vector2.Lerp(bk[0], bk[1], k / bl) : Vector2.Lerp(bk[1], bk[2], (k - bl) / br); }
                Vector3 V(int i, int j) { Vector2 a = sh[i], c = Bk(i / (sh.Length - 1f)); float l = (c - a).magnitude, d = Mathf.Min(j < 3 ? j * 0.2f : Mathf.Lerp(0.4f, l, (j - 2) / 7f), l * j / 9f); var q = Vector2.Lerp(a, c, d / Mathf.Max(l, 1e-4f)); return P.W(q, P.SandY(q)); }
                for (int i = 0; i + 1 < sh.Length; i++) for (int j = 0; j < 9; j++) { Vector3 A = V(i, j), B = V(i, j + 1), G = V(i + 1, j + 1), H = V(i + 1, j); b.AddQuadFacing(j < 2 ? 0 : 1, A, B, G, H, XZ(A), XZ(B), XZ(G), XZ(H), Vector3.up); }
                Put(WalkRoot, "砂浜", b, new[] { m.wet, m.sand });
            }

            // ---- 崖 ----
            Step("海と台");
            var cliff = new CapeCliff(20261226, gs); cliff.Around(P.UpP, P.Up, q => P.Inside(P.MidP, q) ? P.Mid - 6f : P.RockFoot, new HashSet<int> { P.UpOpenEdge }, 27f, 0.065f, P.UpLimit);
            // 階段と踊り場の下
            {
                float St(float x, float y0, int n) => y0 + Mathf.Min(n, Mathf.Floor(x / P.Tread) + 1) * P.Riser; int nl = Mathf.RoundToInt((P.Mid - P.Quay) / P.Riser), nh = Mathf.RoundToInt((P.Up - P.Mid) / P.Riser); float xl = (nl - 1) * P.Tread + 4f + P.LandL + 7f; Vector2 lx = (P.Low(1, 0) - P.Low(0, 0)).normalized, lz = (P.Low(0, 1) - P.Low(0, 0)).normalized, hx = (P.High(1, 0) - P.High(0, 0)).normalized, hz = (P.High(0, 1) - P.High(0, 0)).normalized;
                var under = new CapeCliff(7, gs); under.Under(x => P.Low(x, -7f), xl, lx, -lz, x => St(x, P.Quay, nl), P.Quay - 4f, 10f); under.Under(z => P.Low(xl, z - 7f), 74f, lz, lx, _ => P.Mid, P.Quay - 4f, 9f); under.Under(x => P.High(x, -7f), (nh - 1) * P.Tread, hx, -hz, x => St(x, P.Mid, nh), P.Mid - 4f, 4f);
                if (!carved) { Put("崖", "階段の下の岩", under.b, new[] { m.rock, m.grass, m.fringe }); Count("岩の柱", under.columns); Count("岩のかたまり", under.blocks); } cliff.ledges.AddRange(under.ledges);
            }
            var cliff2 = new CapeCliff(41, gs); cliff2.Around(P.MidP, P.Mid, q => P.Inside(P.UpP, q) ? (float?)null : P.RockFoot, new HashSet<int>(), 14f, 0.05f, P.MidLimit); var cm = new[] { m.rock, m.grass, m.fringe }; CapeRelief.Set carve = null; CapeRocks.Made rock = null; List<CapeRelief.Plant> plants = null; var turf = mix ? new List<(Vector3 a, Vector3 b, Vector3 c)>() : null; if (!carved) { Put("崖", "上の段の崖", cliff.b, cm); Put("崖", "中の段の崖", cliff2.b, cm); Count("岩の柱", cliff.columns + cliff2.columns); Count("岩のかたまり", cliff.blocks + cliff2.blocks); }
            else
            {
                // 段1 その2a：彫った崖。前の崖は、形だけ計算して置かない（乱数の順番を変えず、今ある草木の場所を変えないため）
                carve = CapeRelief.Make(CapeRelief.Seed); plants = CapeRelief.Dress(carve, CapeRelief.Seed); var (ru, rm) = CapeRelief.Save(carve); if (rocks) { rock = CapeRocks.Make(carve); Step("洞窟・アーチ・海の岩"); } Put("崖", "上の段の崖", CapeRelief.Mesh(carve, new[] { carve.up }, gs, turf), new[] { ru, m.grass, m.fringe, m.fringe }, true, true); Put("崖", "中の段の崖", CapeRelief.Mesh(carve, new[] { carve.mid }, gs, turf), new[] { rm, m.grass, m.fringe, m.fringe }, true, true); Put("崖", "階段の下の岩", CapeRelief.Mesh(carve, new[] { carve.low, carve.high }, gs, turf), new[] { rm, m.grass, m.fringe, m.fringe }, true, true);
                if (!mix) Put("草と花", "崖の縁の草とつる", CapeRelief.Hang(plants), new[] { m.fringe, Load("M_Ivy") }); string tp = Folder + "/Cape_CliffPlants.txt", tb = CapeRelief.Table(plants); if (!System.IO.File.Exists(tp) || System.IO.File.ReadAllText(tp) != tb) { System.IO.File.WriteAllText(tp, tb); AssetDatabase.ImportAsset(tp); } log += CapeRelief.Stats(carve, plants);
                // 段2 その5：石の面（踊り場、上の階段の上の端）のまわり 6ドットで、地面より上へ出ている岩の先を、地面の 1ドット下へ
                { var pv = P.Paved; int low = 0; foreach (var (n, k, y) in new[] { ("上の段の崖", 1, P.Up), ("中の段の崖", 0, P.Mid) }) { var cm0 = Top("崖").Find(n).GetComponent<MeshFilter>().sharedMesh; var v = cm0.vertices; for (int i = 0; i < v.Length; i++) { float h = v[i].y / D; if (h <= y - 1f || h > y + 4f) continue; var q = CapeWalk.Q(v[i]); if (!P.Inside(pv[k], q) && P.EdgeDist(pv[k], q) * P.Person > 6f) continue; v[i].y = (y - 1f) * D; low++; } cm0.vertices = v; EditorUtility.SetDirty(cm0); } log += $"\n石の面より上へ出ていた岩の点を下げた：{low}"; }
                // 同じく、踊り場の縁の石のすぐ下の、岩の上の端の芝を、芝の絵で張らず、いちばん近い岩の点の色にする
                if (turf != null)
                {
                    float xe = ((P.Mid - P.Quay) / P.Riser - 1) * P.Tread + 4f; Vector2 o = P.Low(0, 0), u = P.Low(1, 0) - o, w = P.Low(0, 1) - o; bool Near(Vector3 p) { var q = CapeWalk.Q(p) - o; float x = Vector2.Dot(q, u) / u.sqrMagnitude, z = Vector2.Dot(q, w) / w.sqrMagnitude; return x > xe - 12f && x < xe + P.LandL + 24f && z > -32f && z < P.LandDepth && p.y > 150f * D && p.y < (P.Mid - 0.5f) * D; }
                    var hit = turf.Where(t => Near((t.a + t.b + t.c) / 3f)).ToList(); turf.RemoveAll(t => hit.Contains(t)); var rk = Top("崖").Find("階段の下の岩").GetComponent<MeshFilter>().sharedMesh; var rv = rk.vertices; var ruv = rk.uv; var on = rk.GetTriangles(0).Distinct().ToArray(); var nb = new PixelMeshBuilder(1); foreach (var t in hit) { var c = (t.a + t.b + t.c) / 3f; var uv = ruv[on.OrderBy(i => (rv[i] - c).sqrMagnitude).First()]; nb.AddTriangle(0, t.a, t.b, t.c, uv, uv, uv, Vector3.up); } if (hit.Count > 0) Put("崖", "踊り場の下の岩の上", nb, new[] { rm }, true, true); log += $"、踊り場の下の岩の芝を、岩の色に：{hit.Count}面";
                }
            }

            if (CapeStream.On) { if (CapeStream.Replan || !System.IO.File.Exists(CapeStream.TablePath)) log += CapeStream.Plan(Top("崖").GetComponentsInChildren<MeshFilter>(), carve); CapeStream.Replan = false; Step("沢の道"); }
            Step(carved ? $"崖（彫った部品 {carve.All.Sum(c => c.parts.Count)}）" : $"崖（かたまり {cliff.blocks + cliff2.blocks}）");
            // ---- 段の上の地面と、踏み分け道 ----
            void Ground(string name, Vector2[] poly, float y, Vector2[][] paths, float first = 13f)
            {
                var b = New(m.grass, m.dirt); if (!mix) Flat(b, 0, poly, y, XZ); /* 組み合わせ A の草木では、草の面は CapePlants が張る */ var paved = P.Paved; int n = 0; const float St = 4f; foreach (var line in paths) { n++; var c = P.Smooth(line, St / P.Person); float up = y + 0.4f + n * 0.12f, half = n == 1 ? first : 13f; for (int i = 0; i + 1 < c.Count; i++) { Vector2 t = (c[i + 1] - c[i]).normalized, s = new Vector2(-t.y, t.x) / P.Person; float l = half + Mathf.Round(Rn(-3f, 3f)), r = half + Mathf.Round(Rn(-3f, 3f)); var over = paved.Select(h => P.Cutout(new List<Vector2> { c[i] - s * r, c[i] + s * l, c[i + 1] + s * l + t * 0.01f, c[i + 1] - s * r + t * 0.01f }, h)).FirstOrDefault(h => h != null); if (over != null) { /* 段2 その5：石の面（踊り場、上の階段の上の端）にかかる分は、切り落とす */ foreach (var p in over) for (int k = 1; k + 1 < p.Count; k++) { Vector3 a3 = P.W(p[0], up), b3 = P.W(p[k], up), c3 = P.W(p[k + 1], up); b.AddTriangle(1, a3, b3, c3, XZ(a3), XZ(b3), XZ(c3), Vector3.up); } continue; } Vector3 A = P.W(c[i] - s * r, up), B = P.W(c[i] + s * l, up), G = P.W(c[i + 1] + s * l + t * 0.01f, up), H = P.W(c[i + 1] - s * r + t * 0.01f, up); b.AddQuadFacing(1, A, B, G, H, XZ(A), XZ(B), XZ(G), XZ(H), Vector3.up); } }
                Put(WalkRoot, name, b, new[] { m.grass, m.dirt }, true, true);
            }
            Ground("上の段（草地と道）", carved ? carve.upLawn : P.UpP, P.Up, P.UpPaths); Ground("中の段（草地と道）", carved ? carve.midLawn : P.MidP, P.Mid, P.MidPaths, P.MainPath);
            // ---- 岸壁 ----
            {
                var b = New(m.pave, m.stone); var e = (P.QuayP[P.QuayFront + 1] - P.QuayP[P.QuayFront]).normalized; Vector3 ex = P.Dir(e), ez = P.Dir(new Vector2(-e.y, e.x)); Vector2 Uv(Vector3 p) => new Vector2(Vector3.Dot(p, ex), Vector3.Dot(p, ez)); Flat(b, 0, P.QuayP, P.Quay, Uv);
                float u = 0; void Edge(Vector2 a, Vector2 c, bool stair0, bool stair1) // stair0・stair1：その端が、砂浜への階段の口（縁の石を、そこで切る）
                {
                    Vector2 t = (c - a).normalized, o = new Vector2(t.y, -t.x); float l = (c - a).magnitude * P.S, w = 12f / P.Person, ov = 2f / P.Person; Vector2 A = stair0 ? a : a - t * ov, C = stair1 ? c : c + t * ov; var on = P.Dir(o); Vector2 T(float uu, int course, float d) => new Vector2(uu, (96f - course * 12f - d) * D);
                    b.AddQuadFacing(1, P.W(a, -8f), P.W(a, P.Quay), P.W(c, P.Quay), P.W(c, -8f), new Vector2(u, -8f * D), new Vector2(u, P.Quay * D), new Vector2(u + l, P.Quay * D), new Vector2(u + l, -8f * D), on);
                    float y1 = P.Quay + 1.5f, y0 = P.Quay - 6f; b.AddQuadFacing(1, P.W(A + o * ov, y1), P.W(A - o * w, y1), P.W(C - o * w, y1), P.W(C + o * ov, y1), T(u, 2, 0), T(u, 2, 12), T(u + l, 2, 12), T(u + l, 2, 0), Vector3.up); b.AddQuadFacing(1, P.W(A + o * ov, y0), P.W(A + o * ov, y1), P.W(C + o * ov, y1), P.W(C + o * ov, y0), T(u, 2, 8), T(u, 2, 0), T(u + l, 2, 0), T(u + l, 2, 8), on);
                    b.AddQuadFacing(1, P.W(A - o * w, P.Quay), P.W(A - o * w, y1), P.W(C - o * w, y1), P.W(C - o * w, P.Quay), T(u, 4, 2), T(u, 4, 0), T(u + l, 4, 0), T(u + l, 4, 2), -on); b.AddQuadFacing(1, P.W(a, y0), P.W(A + o * ov, y0), P.W(C + o * ov, y0), P.W(c, y0), T(u, 4, 2), T(u, 4, 0), T(u + l, 4, 0), T(u + l, 4, 2), Vector3.down); u += l;
                    foreach (var (at, on2, cut) in new[] { (A, -1f, stair0), (C, 1f, stair1) }) if (cut) b.AddQuadFacing(1, P.W(at + o * ov, y0), P.W(at + o * ov, y1), P.W(at - o * w, y1), P.W(at - o * w, y0), T(0, 6, 7.5f), T(0, 6, 0), T(14f * D, 6, 0), T(14f * D, 6, 7.5f), P.Dir(t) * on2);
                }
                for (int i = 0; i < P.QuayEdges; i++)
                {
                    Vector2 a = P.QuayP[i], c = P.QuayP[i + 1]; if (i != P.BeachStairEdge) { Edge(a, c, false, false); continue; }
                    // 砂浜へ下りる階段（岸壁の石の絵）：縁の石を、階段の幅だけ切る。1段ずつ、外へ下りる。両わきに、段より 3ドット高い石
                    float h = P.BeachStairW * 0.5f; Edge(a, P.BeachStep(-h, 0), false, true); Edge(P.BeachStep(h, 0), c, true, false); Vector3 S(float x, float z, float y) => P.W(P.BeachStep(x, z), y); Vector2 U2(float x, int course, float d) => new Vector2(x, 96f - course * 12f - d) * D; Vector3 so = (S(0, 1, 0) - S(0, 0, 0)).normalized, sx = (S(1, 0, 0) - S(0, 0, 0)).normalized; int n = P.BeachStepN;
                    b.AddQuadFacing(1, S(-h, 0, P.Quay + 0.2f), S(-h, -12, P.Quay + 0.2f), S(h, -12, P.Quay + 0.2f), S(h, 0, P.Quay + 0.2f), U2(-h, 2, 0), U2(-h, 2, 12), U2(h, 2, 12), U2(h, 2, 0), Vector3.up);
                    for (int k = 0; k < n; k++)
                    {
                        float yt = P.Quay - k * P.Riser, yl = k == n - 1 ? -6f : yt - P.Riser, z = k * P.Tread + (k == 0 ? 0.1f : 0f); b.AddQuadFacing(1, S(-h, z, yl), S(-h, z, yt + (k == 0 ? 0.2f : 0f)), S(h, z, yt + (k == 0 ? 0.2f : 0f)), S(h, z, yl), U2(-h, k + 3, yt - yl), U2(-h, k + 3, 0), U2(h, k + 3, 0), U2(h, k + 3, yt - yl), so); if (k == n - 1) break;
                        float y = yt - P.Riser, z1 = (k + 1) * P.Tread; b.AddQuadFacing(1, S(-h, k * P.Tread, y), S(-h, z1, y), S(h, z1, y), S(h, k * P.Tread, y), U2(-h, k + 4, 10), U2(-h, k + 4, 0), U2(h, k + 4, 0), U2(h, k + 4, 10), Vector3.up);
                        foreach (float side in new[] { -1f, 1f }) { float x0 = side * h, x1 = side * (h + 7f), z0 = k * P.Tread, yc = y + 3f; b.AddQuadFacing(1, S(x0, z0, yc), S(x0, z1, yc), S(x1, z1, yc), S(x1, z0, yc), U2(0, 5, 0), U2(10, 5, 0), U2(10, 5, 7), U2(0, 5, 7), Vector3.up); foreach (var (x, dir) in new[] { (x0, -side), (x1, side) }) b.AddQuadFacing(1, S(x, z0, -6), S(x, z0, yc), S(x, z1, yc), S(x, z1, -6), new Vector2(0, -6) * D, new Vector2(0, yc) * D, new Vector2(10, yc) * D, new Vector2(10, -6) * D, sx * dir); b.AddQuadFacing(1, S(x0, z1, -6), S(x0, z1, yc), S(x1, z1, yc), S(x1, z1, -6), new Vector2(0, -6) * D, new Vector2(0, yc) * D, new Vector2(7, yc) * D, new Vector2(7, -6) * D, so); }
                    }
                }
                Put(WalkRoot, "岸壁（敷石）", b, new[] { m.pave, m.stone });
            }
            // ---- 階段 ----
            string stairs = ""; void Stair(string name, Vector2 at, int dir, float ang, float y0, float y1, float landing, float fill)
            {
                // 階段の座標（ドット）：x＝上る向き、z＝手前の端から奥へ、y＝高さ
                var b = New(m.stone, m.pave, m.cap, m.step); int n = Mathf.RoundToInt((y1 - y0) / P.Riser); float ca = Mathf.Cos(ang * Mathf.Deg2Rad), sa = Mathf.Sin(ang * Mathf.Deg2Rad); Vector3 X = P.R * (dir * ca) + P.F * sa, Z = P.R * (-dir * sa) + P.F * ca, O = P.W(at); Vector3 V(float x, float y, float z) => O + (X * x + Z * z + Vector3.up * y) * D; Vector2 T(float uu, int course, float d) => new Vector2(uu * D, (96f - course * 12f - d) * D);
                void Box(float x0, float x1, float z0, float z1, float ya, float yb, bool f, bool bk, bool en, bool topOn) { if (f) b.AddQuadFacing(0, V(x0, ya, z0), V(x0, yb, z0), V(x1, yb, z0), V(x1, ya, z0), new Vector2(x0, ya) * D, new Vector2(x0, yb) * D, new Vector2(x1, yb) * D, new Vector2(x1, ya) * D, -Z); if (bk) b.AddQuadFacing(0, V(x0, ya, z1), V(x0, yb, z1), V(x1, yb, z1), V(x1, ya, z1), new Vector2(x0, ya) * D, new Vector2(x0, yb) * D, new Vector2(x1, yb) * D, new Vector2(x1, ya) * D, Z); if (en) b.AddQuadFacing(0, V(x0, ya, z0), V(x0, yb, z0), V(x0, yb, z1), V(x0, ya, z1), new Vector2(z0, ya) * D, new Vector2(z0, yb) * D, new Vector2(z1, yb) * D, new Vector2(z1, ya) * D, -X); if (topOn) b.AddQuadFacing(0, V(x0, yb, z0), V(x0, yb, z1), V(x1, yb, z1), V(x1, yb, z0), T(z0, 5, 0), T(z1, 5, 0), T(z1, 5, x1 - x0), T(z0, 5, x1 - x0), Vector3.up); }
                for (int i = 0; i < n; i++)
                {
                    float x = i * P.Tread, h = y0 + (i + 1) * P.Riser, hp = h - P.Riser, x1 = i < n - 1 ? x + P.Tread : landing > 0f ? x + 4f : x + P.TopStep; if (i == n - 1 && landing <= 0f) h += 0.2f; /* 段2 その5：前は −0.25 で、上の段の草の面の下にかくれていた */ int k = rng.Next(8), k2 = rng.Next(8); float uu = rng.Next(96);
                    b.AddQuadFacing(3, V(x, hp, 0), V(x, h, 0), V(x, h, P.StairW), V(x, hp, P.StairW), T(uu, k, 8), T(uu, k, 0), T(uu + P.StairW, k, 0), T(uu + P.StairW, k, 8), -X); b.AddQuadFacing(3, V(x, h, 0), V(x1, h, 0), V(x1, h, P.StairW), V(x, h, P.StairW), T(uu, k, 0.01f), T(uu, k, x1 - x), T(uu + P.StairW, k, x1 - x), T(uu + P.StairW, k, 0.01f), Vector3.up);
                    // 両わきの縁の石（段より 3ドット高い）と、その下の壁
                    Box(x, x1, -7f, 0f, y0 - 4f, h + 3f, true, true, true, true); Box(x, x1, P.StairW, P.StairW + fill, y0 - 4f, h + 3f, false, true, true, true); if (i == n - 1) b.AddQuadFacing(0, V(x1, h - 6, P.StairW), V(x1, h + 3, P.StairW), V(x1, h + 3, P.StairW + fill), V(x1, h - 6, P.StairW + fill), T(0, 6, 9), T(0, 6, 0), T(fill, 6, 0), T(fill, 6, 9), X); b.AddQuadFacing(0, V(x, h, P.StairW), V(x, h + 3, P.StairW), V(x1, h + 3, P.StairW), V(x1, h, P.StairW), T(x, k2, 4), T(x, k2, 1), T(x1, k2, 1), T(x1, k2, 4), -Z);
                }
                // 段2 その5：縁の石の1列（上の面と、四方の面）。土の道・草地との境を、まっすぐにしめる
                void Rim(float x0, float x1, float z0, float z1, float ya, float yb, bool alongZ) { float l = alongZ ? z1 - z0 : x1 - x0, w = alongZ ? x1 - x0 : z1 - z0; b.AddQuadFacing(2, V(x0, yb, z0), V(x0, yb, z1), V(x1, yb, z1), V(x1, yb, z0), alongZ ? T(0, 5, w) : T(0, 5, w), alongZ ? T(l, 5, w) : T(0, 5, 0), alongZ ? T(l, 5, 0) : T(l, 5, 0), alongZ ? T(0, 5, 0) : T(l, 5, w), Vector3.up); foreach (var (p, q, nn) in new[] { (new Vector2(x0, z0), new Vector2(x1, z0), -Z), (new Vector2(x0, z1), new Vector2(x1, z1), Z), (new Vector2(x0, z0), new Vector2(x0, z1), -X), (new Vector2(x1, z0), new Vector2(x1, z1), X) }) { float len = (q - p).magnitude; b.AddQuadFacing(2, V(p.x, ya, p.y), V(p.x, yb, p.y), V(q.x, yb, q.y), V(q.x, ya, q.y), T(0, 5, yb - ya), T(0, 5, 0), T(len, 5, 0), T(len, 5, yb - ya), nn); } }
                if (landing <= 0f) { float xt = (n - 1) * P.Tread + P.TopStep; Rim(xt, xt + P.RimW, -7f, P.StairW + fill, y1 - 5f, y1 + P.RimH, true); }
                float xe = (n - 1) * P.Tread + 4f; if (landing > 0f)
                {
                    float zb = P.LandDepth, xl = xe + landing; b.AddQuadFacing(1, V(xe - 0.5f, y1 + 0.2f, 0), V(xe - 0.5f, y1 + 0.2f, zb), V(xl, y1 + 0.2f, zb), V(xl, y1 + 0.2f, 0), new Vector2(xe, 0) * D, new Vector2(xe, zb) * D, new Vector2(xl, zb) * D, new Vector2(xl, 0) * D, Vector3.up);
                    Box(xe, xl + 7f, -7f, 0f, y0 - 4f, y1 + 3f, true, true, false, false); const float Lip = 2.5f; Rim(xe, xl + 7f + Lip, -7f - Lip, 0f, y1 - 1.5f, y1 + 3f, false); Rim(xl, xl + 7f + Lip, 0f, zb, y1 - 1.5f, y1 + 3f, true); Rim(xe - 0.5f, xl + 7f, zb, zb + P.RimW, y1 - 5f, y1 + P.RimH, false); /* 段2 その5：手前・右・奥の縁の石 */ { const float c0 = -11f, half = 6.5f; /* 角の台石：地面に立つランタンの足を、のせる */ Rim(xl + 0.3f, xl + 0.3f + 2f * half - 1.5f, c0, -0.3f, y1 - 8f, y1 + 5.3f, false); /* 高さは、柱の黒い足（地面から 5ドット）が、かくれる所まで */ }
                    b.AddQuadFacing(0, V(xl + 7, y0 - 4, -7), V(xl + 7, y1 + 3, -7), V(xl + 7, y1 + 3, zb), V(xl + 7, y0 - 4, zb), new Vector2(-7, y0 - 4) * D, new Vector2(-7, y1 + 3) * D, new Vector2(zb, y1 + 3) * D, new Vector2(zb, y0 - 4) * D, X); b.AddQuadFacing(0, V(xl, y1 - 6, zb), V(xl, y1 + 3, zb), V(xl + 7, y1 + 3, zb), V(xl + 7, y1 - 6, zb), T(xl, 6, 9), T(xl, 6, 0), T(xl + 7, 6, 0), T(xl + 7, 6, 9), Z);
                }
                Put(WalkRoot, name, b, new[] { m.stone, m.pave, m.cap, m.step }); stairs += $"{name}：{n}段、1段 {P.Riser}ドット、踏み面 {P.Tread}、幅 {P.StairW}（{P.StairW / P.Person:F2}）、高さ {y0}→{y1}\n";
            }
            float runLow = ((P.Mid - P.Quay) / P.Riser - 1) * P.Tread + 4f, runHigh = ((P.Up - P.Mid) / P.Riser - 1) * P.Tread + 4f; Stair("階段（岸壁→中の段）と踊り場", P.LowStair, 1, P.LowAng, P.Quay, P.Mid, P.LandL, 20f); Stair("階段（中の段→上の段）", P.HighStair, -1, P.HighAng, P.Mid, P.Up, 0f, 24f);

            Step("地面・岸壁・階段");
            // ---- 柵：太い杭と、横木2本（人の背丈の 0.31。いちばん奥でも 3画素より太い） ----
            var fences = new Dan2Kit(m.fence); float[] rails = carved ? new[] { 4.5f, 14.5f } : new[] { 7f, 13f }; float railH = carved ? 2.6f : 3.8f, railRn = carved ? 0.4f / 0.7f : 1f; float[] rails0 = { 7f, 13f }; Dan2Kit walk = null; /* 段1 その5：横木の間に、うしろの物が見えるように、間を広げて、細くした。walk：前の横木の形（歩ける所の表を焼く時だけ使う。表を変えないため） */ int posts = 0; Func<float, float, float> Rf = Rn; void Fence(params Vector3[] line) // x・y＝割り付け、z＝高さ（ドット）
            {
                for (int i = 0; i + 1 < line.Length; i++)
                {
                    Vector3 a = P.W(line[i].x, line[i].y, line[i].z), c = P.W(line[i + 1].x, line[i + 1].y, line[i + 1].z); float l = (c - a).magnitude / D; int n = Mathf.Max(1, Mathf.RoundToInt(l / 27f)); var yaw = Quaternion.LookRotation(Vector3.ProjectOnPlane(c - a, Vector3.up).normalized);
                    for (int j = i == 0 ? 0 : 1; j <= n; j++) { float turn = Rf(-6, 6); fences.b.SetTransform(Matrix4x4.TRS(Vector3.Lerp(a, c, j / (float)n), yaw * Quaternion.Euler(0, turn, 0), Vector3.one)); var top = new Vector3(2.7f, 17f + Rf(-1f, 1.5f), 2.7f) * D; fences.Box(0, new Vector3(-2.7f, -3f, -2.7f) * D, top); if (walk != null) { walk.b.SetTransform(Matrix4x4.TRS(Vector3.Lerp(a, c, j / (float)n), yaw * Quaternion.Euler(0, turn, 0), Vector3.one)); walk.Box(0, new Vector3(-2.7f, -3f, -2.7f) * D, top); walk.b.SetTransform(null); } posts++; }
                    fences.b.SetTransform(null); for (int r = 0; r < rails.Length; r++) for (int j = 0; j < n; j++) { float j0 = Rf(-0.7f, 0.7f), j1 = Rf(-0.7f, 0.7f); Vector3 p0 = Vector3.Lerp(a, c, j / (float)n), p1 = Vector3.Lerp(a, c, (j + 1f) / n); fences.Beam(0, p0 + Vector3.up * ((rails[r] + j0 * railRn) * D), p1 + Vector3.up * ((rails[r] + j1 * railRn) * D), 3f * D, railH * D); walk?.Beam(0, p0 + Vector3.up * ((rails0[r] + j0) * D), p1 + Vector3.up * ((rails0[r] + j1) * D), 3f * D, 3.8f * D); }
                }
            }
            Vector3 V3(float r, float f, float y) => new Vector3(r, f, y); float U = P.Up, Md = P.Mid;
            // 段の縁に沿わせる（縁から 0.17 内側）。階段の上り口と、踊り場の幅は、あける。彫った崖では、この線は乱数を進めるためだけに引き（捨てる）、削れた縁の内側へ、引き直す。
            var real = fences; if (carved) fences = new Dan2Kit(m.fence);
            Vector3 In(Vector2[] poly, int i, float y) { var p = P.Inset(poly, i, 0.17f); return V3(p.x, p.y, y); } Vector3 On(Vector2[] poly, int i, int j, float r, float y) { Vector2 a = P.Inset(poly, i, 0.17f), c = P.Inset(poly, j, 0.17f); return V3(r, Mathf.Lerp(a.y, c.y, Mathf.InverseLerp(a.x, c.x, r)), y); }
            Fence(new[] { 17, 0, 1, 2, 3, 4, 5, 6, 7 }.Select(i => In(P.UpP, i, U)).Append(On(P.UpP, 7, 8, P.UpP[8].x - 0.12f, U)).ToArray()); Fence(new[] { 10, 11, 12, 13, 14, 15 }.Select(i => In(P.UpP, i, U)).Prepend(On(P.UpP, 9, 10, P.UpP[9].x + 0.25f, U)).ToArray());
            float lr = P.Low(((P.Mid - P.Quay) / P.Riser - 1) * P.Tread + 4f, P.LandDepth).x, rr = P.Low(((P.Mid - P.Quay) / P.Riser - 1) * P.Tread + 11f + P.LandL, P.LandDepth).x; var lip = P.Keeps.First(k => k.name.EndsWith("滝の口")); float lip0 = lip.c.x - lip.size.x * 0.5f - 0.1f, lip1 = lip.c.x + lip.size.x * 0.5f + 0.1f; // 滝の口では、柵を切る
            Fence(On(P.MidP, 0, 1, -6.78f, Md), On(P.MidP, 0, 1, lip0, Md)); Fence(On(P.MidP, 0, 1, lip1, Md), In(P.MidP, 1, Md), In(P.MidP, 2, Md), In(P.MidP, 3, Md), On(P.MidP, 3, 5, lr - 0.05f, Md)); Fence(new[] { On(P.MidP, 3, 5, rr + 0.08f, Md) }.Concat(new[] { 5, 6, 7, 8 }.Select(i => In(P.MidP, i, Md))).ToArray());
            if (carved)
            {
                fences = real; walk = new Dan2Kit(m.fence); posts = 0; var fr = new System.Random(20261227); Rf = (a, b) => a + (float)fr.NextDouble() * (b - a); float Mf(float r) => On(P.MidP, r < P.MidP[1].x ? 0 : r < P.MidP[2].x ? 1 : 3, r < P.MidP[1].x ? 1 : r < P.MidP[2].x ? 2 : 5, r, Md).y;
                Fence(CapeRelief.Rail(carve.up, P.UpP[17].x, P.UpP[17].y, P.UpP[8].x - 0.12f, 3.98f, U)); Fence(CapeRelief.Rail(carve.up, P.UpP[9].x + 0.25f, 5.76f, P.UpP[15].x, P.UpP[15].y, U));
                Fence(CapeRelief.Rail(carve.mid, -6.78f, Mf(-6.78f), lip0 - 0.06f, Mf(lip0), Md)); Fence(CapeRelief.Rail(carve.mid, lip1 + 0.06f, Mf(lip1), lr - 0.05f, Mf(lr - 0.05f), Md)); Fence(CapeRelief.Rail(carve.mid, rr + 0.08f, Mf(rr + 0.08f), P.MidP[8].x, P.MidP[8].y, Md));
                if (CapeHarbor.On) { /* 段2 その3：足した柵 4か所。作りは同じ。歩けない所は、CapeHarbor.Solid */ var keep = (fences, walk, posts); fences = new Dan2Kit(m.fence); walk = null; posts = 0; fr = new System.Random(20261231); foreach (var l in CapeHarbor.FenceLines) Fence(l); Put("柵", CapeHarbor.Fences, fences.b, new[] { m.fence }); Count("足した柵の杭", posts); (fences, walk, posts) = keep; } Rf = Rn;
            }
            {
                // 階段の柵は、横木を1本だけにする（段の面が見えるように）
                rails = rails0 = new[] { 12f }; railH = 3.8f; railRn = 1f; Vector3 L(float x, float z, float y) { var p = P.Low(x, z); return V3(p.x, p.y, y); } Vector3 H(float x, float z, float y) { var p = P.High(x, z); return V3(p.x, p.y, y); }
                if (CapeHarbor.On) Fence(L(runLow + 10f, -3.5f, Md + 3f), L(runLow + P.LandL + 3.5f, -3.5f, Md + 3f), L(runLow + P.LandL + 3.5f, 66, Md + 3f)); /* 段2 その3：階段の両側は、石の低い壁になったので、柵は、踊り場だけ */ else { Fence(L(5, -3.5f, P.Quay + 12f), L(runLow, -3.5f, Md + 3f), L(runLow + P.LandL + 3.5f, -3.5f, Md + 3f), L(runLow + P.LandL + 3.5f, 66, Md + 3f)); Fence(H(5, -3.5f, Md + 12f), H(runHigh, -3.5f, U + 3f)); }
            }
            if (walk != null) PixelAssetUtil.SaveMesh(walk.b, CapeWalk.FencePath); Put("柵", "木の柵", fences.b, new[] { m.fence }, true, true); Count("柵の杭", posts);

            // ---- 建物・人 ----
            var used = new List<(Vector2 p, float r)>(); GameObject Pf(string n, string group, string kind, Vector2 at, float y, float yaw, float k, float r = 0f)
            {
                var g = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/{n}.prefab")); if (g == null) throw new InvalidOperationException("Prefab がない：" + n); g.name = kind + " " + n; g.transform.SetParent(Top(group), false); g.transform.SetPositionAndRotation(P.W(at, y), Quaternion.Euler(0, yaw, 0)); g.transform.localScale = Vector3.one * k; if (r > 0) used.Add((at, r)); Count(kind); return g;
            }
            Pf(TowerName, "建物", "灯台", P.Lighthouse, U, P.YawTo(0.94f, -0.34f), 1f, 0.85f); var annex = Pf(AnnexName, "建物", "付属の建物", P.Annex, U, 0f, 1f); Top("人物"); if (!CapeHarbor.On) { Pf("Person_Man_A", "人物", "人", P.PersonQuay, P.Quay, P.Yaw + 180f, P.Human, 0.3f); Pf("Person_Woman_A", "人物", "人", P.PersonUp, U, P.Yaw + 180f, P.Human, 0.3f); } /* 前の形の岬の2人。今の岬の5人は、CapePeople */
            bool InAnnex(Vector2 q, float mg) { var d = Quaternion.Inverse(annex.transform.rotation) * (P.W(q) - P.W(P.Annex)) / D; return Mathf.Abs(d.x) < 56 + mg && Mathf.Abs(d.z) < 38 + mg; } bool Door(Vector2 q) => P.SegDist(P.AnnexDoor, P.AnnexDoor + new Vector2(0.4f, -0.6f), q) < 0.42f || P.SegDist(P.Lighthouse, P.Lighthouse + new Vector2(1.0f, -0.3f), q) < 0.4f;

            Step("柵・建物・人");
            // ---- 草木 ----
            int boards = 0; if (mix) { log += CapePlants.Put(Top, carve, plants, turf, Top("崖").GetComponentsInChildren<MeshFilter>().Select(f => f.sharedMesh), Count); if (rock != null) log += CapeRocks.Place(rock, Top, (n, b, rmat) => Put("崖", n, b, new[] { rmat }, true, true), Count); }
            else
            {
                // 前の草木（町の草木を縮めた物。2026-12-27 の、段1 その2a まで）。乱数の順番と数字は、変えない
                var cards = new List<(Vector3 p, K k, int v, float s, bool m)>(); void Card(Vector3 p, K k, float s) => cards.Add((p, k, rng.Next(4), s, rng.Next(2) == 0));
                var trees = new[] { ("Tree01", 229.4f, "広葉樹"), ("BlossomTree01", 165.9f, "花の咲く木"), ("Conifer01", 274.9f, "針葉樹") }; void Tree(int k, float r, float f, float y, float ratio) { var (n, now, label) = trees[k]; Pf(n, "木", label, new Vector2(r, f), y, Rn(0, 360), ratio * P.Person / now, 0.42f); }
                void Shrub(float r, float f, float y, float h) => Pf("Shrub01", "低木", "低木", new Vector2(r, f), y, Rn(0, 360), h * P.Person / 43f, 0.3f);
                foreach (var (k, r, f, h) in P.UpTrees) Tree(k, r, f, U, h); foreach (var (k, r, f, h) in P.MidTrees) Tree(k, r, f, Md, h);
                foreach (var s in P.UpShrubs) Shrub(s.x, s.y, U, s.z); foreach (var s in P.MidShrubs) Shrub(s.x, s.y, Md, s.z); foreach (var s in P.QuayShrubs) Shrub(s.x, s.y, P.Quay, s.z);
                float Noise(Vector2 p, float s, float o) => Mathf.PerlinNoise(p.x * s + o, p.y * s + o * 1.7f); bool Hit(Vector2 q, float k) => used.Any(u => (u.p - q).sqrMagnitude < u.r * u.r * k * k);
                void Scatter(Vector2[] poly, float y, Vector2[][] paths, int tries, Func<Vector2, float> rate)
                {
                    float x0 = poly.Min(q => q.x), x1 = poly.Max(q => q.x), y0 = poly.Min(q => q.y), y1 = poly.Max(q => q.y); var ln = paths.Select(l => P.Smooth(l, 0.15f)).ToArray();
                    for (int i = 0; i < tries; i++)
                    {
                        var q = new Vector2(Rn(x0, x1), Rn(y0, y1)); if (!P.Inside(poly, q) || Rn(0, 1) > rate(q) || Hit(q, 0.6f) || Door(q) && y == U || y == U && InAnnex(q, 5f)) continue; float pd = ln.Min(l => P.LineDist(l, q)); if (pd < 0.30f) continue;
                        if (pd < 0.45f) { cards.Add((P.W(q, y), K.Tuft, 0, 0.42f, false)); continue; } float n = Noise(q, 0.7f, 31f), m1 = Noise(q, 0.9f, 77f); double e = rng.NextDouble(); var fl = m1 > 0.5f ? K.Flower2 : K.Flower;
                        if (n > 0.52f && e < 0.7) Card(P.W(q, y), fl, Rn(0.8f, 1f)); else if (e < 0.04) Card(P.W(q, y), K.White, 0.5f); else if (e < 0.13) Card(P.W(q, y), K.Fern, 0.45f); else if (e < 0.5) Card(P.W(q, y), fl, Rn(0.75f, 0.95f)); else Card(P.W(q, y), K.Tuft, Rn(0.4f, 0.52f));
                    }
                }
                // 空けておく所には、草も置かない（板の幅の半分だけ、外も）。階段の下と、上の段の下も、除く。建物のまわりの歩く幅では、少なくする。
                bool Kept(Vector2 q, float y) => P.Keeps.Any(k => k.y == y && k.In(q, 0.22f)); float hiRun = ((P.Up - P.Mid) / P.Riser - 1) * P.Tread + 4f; var highP = new[] { P.High(-6, -18), P.High(hiRun, -18), P.High(hiRun, 90), P.High(-6, 90) }; if (P.Area(highP) < 0) Array.Reverse(highP); float RingDist(Vector2 q) => Mathf.Min((q - P.Lighthouse).magnitude - 41f / P.Person, InAnnex(q, P.Ring * P.Person) ? 0f : 9f);
                Scatter(P.UpP, U, P.UpPaths, 8900, q => Kept(q, U) ? 0f : RingDist(q) < P.Ring ? 0.14f : q.y > 5.2f ? 0.16f : 0.30f); Scatter(P.MidP, Md, P.MidPaths, 5500, q => { if (P.Inside(P.UpP, q) || P.Inside(highP, q) || Kept(q, Md)) return 0f; float e = P.EdgeDist(P.MidP, q); return e < 0.45f || P.EdgeDist(P.UpP, q) < 0.6f ? 0.6f : 0.25f; });
                // 崖の岩の段：しだ・草・花
                int onLedge = 0, was = cards.Count; foreach (var l in cliff.ledges.Concat(cliff2.ledges)) { if (Rn(0, 1) > 0.42f) continue; onLedge++; Card(l.p, rng.NextDouble() < 0.35 ? K.Fern : K.Tuft, Rn(0.38f, 0.55f)); if (rng.Next(3) == 0) Card(l.p + Vector3.up * D, K.Flower2, Rn(0.7f, 0.9f)); } if (carved) cards.RemoveRange(was, cards.Count - was); else Count("板（岩の段の上）", onLedge);
                // 岸壁の、崖のきわ
                float loRun = ((P.Mid - P.Quay) / P.Riser - 1) * P.Tread + 20f + P.LandL;
                for (int i = 0; i < 900; i++) { var q = new Vector2(Rn(-3.2f, 10.5f), Rn(-5.5f, 0.9f)); float e = Mathf.Min(P.Inside(P.MidP, q) ? 0f : P.EdgeDist(P.MidP, q), P.Inside(P.UpP, q) ? 0f : P.EdgeDist(P.UpP, q)); if (P.Inside(P.QuayP, q) && P.EdgeDist(P.QuayP, q) > 0.3f && e > 0.3f && e < 0.6f && !Kept(q, P.Quay) && !Hit(q, 0.5f) && !P.Inside(new[] { P.Low(-6, -20), P.Low(loRun, -20), P.Low(loRun, 90), P.Low(-6, 90) }, q)) Card(P.W(q, P.Quay), K.Tuft, Rn(0.4f, 0.5f)); }
                if (carved)
                {
                    // 削れた縁より外になった草は、外す。崖の草・花・低木は、場所の表（CapeRelief.Dress）のとおりに置く
                    Vector2 Pq(Vector3 v) => new Vector2(Vector3.Dot(v, P.R), Vector3.Dot(v, P.F)) / P.S; int gone = cards.RemoveAll(c => { float y = c.p.y / D; var poly = Mathf.Abs(y - U) < 1f ? carve.upLawn : Mathf.Abs(y - Md) < 1f ? carve.midLawn : null; if (poly == null) return false; var q = Pq(c.p); return !P.Inside(poly, q) || P.EdgeDist(poly, q) < 3f / P.Person; }); Count("外した板（縁の外）", gone);
                    CapeRelief.Cards(Top("草と花"), plants, SeasideGrass.HidePpu); foreach (var s in plants.Where(p => p.kind == "低木")) Pf("Shrub01", "低木", "崖の低木", new Vector2(s.a.x, -s.a.z) / P.Person, s.a.y, s.v * 90f, s.size * P.Person / 43f); Count("崖の草と花の板", plants.Count(p => p.size > 0f && p.kind != "低木"));
                }
                DensitySample.Cards(Top("草と花"), cards); Count("草と花の板", cards.Count); int inKeep = cards.Count(c => { var q = new Vector2(Vector3.Dot(c.p, P.R), Vector3.Dot(c.p, P.F)) / P.S; return P.Keeps.Any(k => Mathf.Abs(c.p.y / D - k.y) < 3f && k.In(q, 0f)); }); Count("板（空けておく所の中）", inKeep);
                boards = cards.Count;
            }

            if (CapeHouses.On) { log += CapeHouses.Put(Top, Count); Step("家と倉庫"); } if (CapeHarbor.On) { log += CapeHarbor.Put(Top, Count); Step("港の物"); log += "\n" + CapePeople.Put(Top, Count); }
            Step($"草木（板 {boards}）"); if (sea) { log += "\n" + CapeSea.Put(Top); if (fall) log += "\n" + CapeFall.Put(Top, (k, n) => Count(k, n)); log += "\n" + "\n" + CapeSea.Use(CapeSea.Saved); Step("海"); }
            log += "\n" + CapeLight.Put(Top); if (CapeLantern.On) log += "\n" + CapeLantern.Put(Top, Count); Step("日没直後の光の物");
            // ---- 光、カメラ、保存 ----
            DetailHouse.Lights(st, new GameObject[0], new[] { annex.transform }); float dist = CamDistance(); var views = new List<LookView> { new LookView { name = "固定アングル", focus = Focus, yaw = P.Yaw, pitch = P.Pitch, distance = dist, fov = P.Fov } }; for (int i = 1; i < 4; i++) views.Add(new LookView { name = $"全周の確かめ {i * 90}°", focus = Focus, yaw = P.Yaw + i * 90, pitch = P.Pitch, distance = dist * P.Back(i), fov = P.Fov });
            DetailHouse.Finish(st, views.ToArray()); Step("1回目の保存"); string gpu = BoardGpuStandard.Apply(ScenePath, true); DetailHouse.Finish(st, views.ToArray()); Step("2回目の保存");
            var bw = cliff.blockW.Concat(cliff2.blockW).Select(v => v / P.Person).ToList(); var bh = cliff.blockH.Concat(cliff2.blockH).Select(v => v / P.Person).ToList();
            return $"{log}\n{stairs}{(carved ? "（使っていない）前の崖の" : "")}岩のかたまり：幅 {bw.Min():F2}〜{bw.Max():F2}（平均 {bw.Average():F2}）、高さ {bh.Min():F2}〜{bh.Max():F2}\nカメラの距離 {dist:F3}\n{gpu}\n" + string.Join("、", count.Select(c => $"{c.Key} {c.Value}"));
        }

        public static Vector3 FocusOf(Vector3 look) => P.W(look.x, look.z) + Vector3.up * (look.y * P.S);
        public static Vector3 Focus => FocusOf(P.Look);
        /// <summary>固定アングルのカメラの場所（世界）：前（案ア）と、今の版。</summary>
        public static Vector3 EyeA => FocusOf(P.LookA) - Quaternion.Euler(P.Pitch, P.Yaw, 0f) * Vector3.forward * DistanceA();
        public static Vector3 Eye => Focus - Quaternion.Euler(P.Pitch, P.Yaw, 0f) * Vector3.forward * CamDistance();
        /// <summary>合わせる所（中の段の踊り場）で、1P が、画面（縦 720）で RefPx 画素になる距離（人の大きさ Human を変えても、カメラは動かない）。</summary>
        public static float CamDistance() => P.WideSea ? P.DistI : DistanceA();
        /// <summary>前のカメラ（案ア）の距離。</summary>
        public static float DistanceA()
        {
            var rot = Quaternion.Euler(P.Pitch, P.Yaw, 0); float px = 360f / Mathf.Tan(P.Fov * 0.5f * Mathf.Deg2Rad), lo = 3f, hi = 60f; var a = P.W(P.PersonRef, P.Mid); float Y(Vector3 p, float d) { var q = Quaternion.Inverse(rot) * (p - (FocusOf(P.LookA) - rot * Vector3.forward * d)); return q.y / q.z * px; }
            for (int i = 0; i < 40; i++) { float d = (lo + hi) * 0.5f; if (Y(a + Vector3.up * (P.Person * D), d) - Y(a, d) > P.RefPx) lo = d; else hi = d; } return lo;
        }
    }
}
