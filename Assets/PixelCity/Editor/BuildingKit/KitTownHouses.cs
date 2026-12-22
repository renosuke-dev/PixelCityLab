using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using static PixelCity.EditorTools.KitTownBuildings;
using Object = UnityEngine.Object;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-23（指示：街へ広げる その3）：海辺の町の、残りの23棟のうち、決定版をそのまま使わない 18種類を、決まった作り（BuildingRules・部品の辞書）で作る。
    /// - 決定版をそのまま使う 3棟：W12＝モダンな家、W15＝住宅、商店＝商店（どれも今ある Prefab）。
    /// - 組1・2・3・4：今の見た目の家（2-3）の数字で、住宅 01（板張り・塗り壁・レンガ × 灰青・緑がかった灰色・赤茶）、平屋の住宅 02、L字の住宅 03、農具小屋、灯台の付属、駐車場のトイレ。
    ///   レンガの店（2-2）の数字で、平屋の大きな店、集会所、アパート。ログハウス（2-5）の数字で、森の小屋。
    /// - 大きさ・窓と入口の位置は、今の建物の設定値から読む。作りの数字は BuildingRules から読む（足した数字はない）。色は、今の建物の絵の色（中ほどの明るさの色）。
    /// - 今の建物にある付ける物（農具・薪・時計・掲示板・自転車の台・ベンチ・色の板）は、同じ物を使う。
    /// メニュー「PixelCity > 建物の仕組み > 残りの23棟の建物を作る（12-23 その3）」。
    /// </summary>
    public static class KitTownHouses
    {
        const float Dot = BuildingRules.Dot;
        public const string Shop04 = "Shop04_Kit", Hall = "Sea2_Hall_Kit", Apartment = "Apartment05_Kit", Shed = "Sea2_FarmShed_Kit", Annex = "Sea2_LighthouseAnnex_Kit", Toilet = "Sea2_Toilet_Kit", Cabin = "Sea2_Cabin_Kit";

        /// <summary>住宅（2-3）の色違い：Prefab の名前、元の設定値、壁・屋根の材質（KitTownBuildings.Mat の名前。空は、板張り・灰青の瓦の決定版の絵。"Brick" は、商店のレンガの絵）。</summary>
        static readonly (string name, string src, string wall, string roof)[] Houses =
        {
            ("House01_RedBrown_Wood_Kit", "House01_C3_RedBrown_Wood", "", "RoofRedBrown"), ("House01_GreenGray_Wood_Kit", "House01_C3_GreenGray_Wood", "", "RoofGreenGray"),
            ("House01_BlueGray_Render_Kit", "House01_C3_BlueGray_Render", "RenderWall", ""), ("House01_GreenGray_Render_Kit", "House01_C3_GreenGray_Render", "RenderWall", "RoofGreenGray"),
            ("House01_Brick_Kit", "House01_C3", "Brick", ""), ("House01_GreenGray_Brick_Kit", "House01_C3_GreenGray_Brick", "Brick", "RoofGreenGray"), ("House01_RedBrown_Brick_Kit", "House01_C3_RedBrown_Brick", "Brick", "RoofRedBrown"),
            ("House02_Kit", "House02_C3", "RenderWall", "RoofRedBrown"), ("House02_GreenGray_Wood_Kit", "House02_C3_GreenGray_Wood", "", "RoofGreenGray"),
            ("House03_Kit", "House03_C3", "", ""), ("House03_RedBrown_Brick_Kit", "House03_C3_RedBrown_Brick", "Brick", "RoofRedBrown"),
        };

        public static readonly string[] Names = Houses.Select(h => h.name).Concat(new[] { Shop04, Hall, Shed, Annex, Toilet, Cabin, Apartment }).ToArray();

        [MenuItem("PixelCity/建物の仕組み/残りの23棟の建物を作る（12-23 その3）")]
        static void Menu() => Debug.Log("[PixelCity] " + BuildAll());
        public static string BuildAll() { var log = new List<string>(); Pictures(log); foreach (var n in Names) log.Add(BuildingKit.Build(Def(n))); return string.Join("\n", log); }

        public static BuildingDef Def(string name)
        {
            foreach (var h in Houses) if (h.name == name) return HouseDef(h);
            return name switch
            {
                Shop04 => Shop04Def(), Hall => HallDef(), Apartment => ApartmentDef(), Shed => ShedDef(), Annex => AnnexDef(), Toilet => ToiletDef(), Cabin => CabinDef(),
                _ => throw new ArgumentException("町の建物にない名前: " + name),
            };
        }

        static string Sea2(string n) => $"{PixelAssetUtil.ModelFolder}/Seaside2/{n}_Spec.asset";
        static Material WallMat(string k) => k == "Brick" ? S4("M_S4E1_Brick") : Mat(k);

        // ---- 住宅（2-3） ----

        static BuildingDef HouseDef((string name, string src, string wall, string roof) h)
        {
            var d = DecidedBuildings.GableDef(h.name, "住宅", h.src == "House01_C3" ? CornerC3.MeshFolder + "/House01_C3_Spec.asset" : SpecPath(h.src), BuildingRules.WoodHouse, out var s); var b = d.shell;
            if (h.wall != "") d.mats[WallKit.Wall] = WallMat(h.wall); if (h.roof != "") d.mats[WallKit.Roof] = Mat(h.roof);
            if (s.wing) d.places = LPlaces(b);
            else if (s.floors > 1) d.places = DecidedBuildings.HousePlaces(b);
            else OneStorey(d);
            return d;
        }

        /// <summary>平屋：軒が扉のすぐ上まで下りるので、玄関の灯り（高さ 22）は扉の上に入らない。扉の横（窓のない側。間が狭ければ反対）の、軒の裏の下に付ける。</summary>
        static void OneStorey(BuildingDef d, bool leftPipe = false) { d.skip.Add("Lamp"); d.adjust = L => { FrontPipe(d.shell, L, leftPipe ? CornerPipe : d.shell.width - CornerPipe); foreach (var o in d.shell.openings.Where(o => o.IsDoor && o.wall == WallSide.Front)) L.Add(SideLamp(d.shell, o)); }; }

        /// <summary>角のすぐ内（32 から）に窓がある壁の、雨水の管の位置（角から）。決まりの 25 では、集水器の幅が窓にかかるので、角の板（6）から 2.5 あけた 19 にする。</summary>
        const float CornerPipe = 19f * Dot;
        /// <summary>表の軒どいの水の出口と、雨水の管を、at へ移す（自動では置けなかった壁）。</summary>
        static void FrontPipe(BuildingShell s, List<BuildingParts.Place> L, float at)
        {
            L.RemoveAll(p => p.wall == WallSide.Front && (p.key == "EaveGutter" || p.key == "RainPipe")); L.Add(PartsAuto.Gutter(s, WallSide.Front, at, "表の軒"));
            L.Add(new BuildingParts.Place { key = "RainPipe", variant = "", wall = WallSide.Front, s = at, y = 0f, tight = true, why = "表の軒の水（窓・扉が角に近いので、決まりの 25 より角へ寄せた）" });
        }

        /// <summary>扉の横の灯り：上の端は、部品が使える高さの上の限りから 2 下。横は、扉の端から 4 あけた所から、点検にかからない所まで 1ドットずつ（両側。上限 48）。</summary>
        static BuildingParts.Place SideLamp(BuildingShell s, BuildingShell.Opening o)
        {
            var def = BuildingParts.Get("Lamp"); float y = s.eaveBottom - (def.h + 2.5f) * Dot, half = def.w * 0.5f * Dot; BuildingParts.Place P(float u) => new BuildingParts.Place { key = "Lamp", variant = "", wall = o.wall, s = u, y = y, why = "扉の横（平屋は、扉の上に入らない）" };
            for (int k = 6; k <= 48; k++) foreach (float u in new[] { o.s1 + half + k * Dot, o.s0 - half - k * Dot }) if (!BuildingParts.Check(s, P(u)).Any()) return P(u);
            Debug.LogWarning("[PixelCity] 扉の横の灯りが、決まりに合わない"); return P(o.s1 + half + 6 * Dot);
        }

        /// <summary>
        /// L字の家の部品（★）：軒どいは、本体の表（翼の左だけ）・本体の裏・翼の左右の4本。雨水の管は、本体の表の左の角、裏は玄関から遠い角（右の裏）、翼は、先の角（左右とも）。台所は左の側面の裏寄り。
        /// 本体の表の、翼の軒の右に残る短い軒（20ドット）には、軒どいを付けない。
        /// </summary>
        static List<BuildingParts.Place> LPlaces(BuildingShell s)
        {
            var w = s.upper[0]; var r = s.rules; var L = new List<BuildingParts.Place>(); float rain = r.rainFromCorner * Dot, eave = r.eaveOut * Dot, verge = r.vergeOut * Dot, vy = s.foundationHeight + 1 * Dot;
            void W(string key, WallSide wall, float at, float y, string why, int box = 0, string variant = "", float off = 0f) => L.Add(new BuildingParts.Place { key = key, wall = wall, s = at, y = y, why = why, box = box, variant = variant, off = off });
            // 軒どい：a〜b（壁に沿って）の間に、水の出口を pipe の真上に合わせて付ける
            void Gutter(WallSide wall, float a, float b, float pipe, int box, string why) { float c = (a + b) * 0.5f; W("EaveGutter", wall, c, s.gutterY, why, box, $"L{Mathf.RoundToInt((b - a) / Dot)}X{Mathf.RoundToInt((pipe - c) / Dot)}", eave); W("RainPipe", wall, pipe, 0f, why + "の水", box); }
            float gutter = eave + BuildingParts.Get("EaveGutter").outDots * Dot, x0 = w.at.x - w.depth * 0.5f + s.width * 0.5f; // 翼の左の壁が、本体の表の壁に付く所
            Gutter(WallSide.Front, -verge, x0 - gutter, CornerPipe, 0, "本体の表の軒（翼まで）"); { var p = L[L.Count - 1]; p.tight = true; L[L.Count - 1] = p; }
            Gutter(WallSide.Back, -verge, s.width + verge, rain, 0, "裏の軒");
            Gutter(WallSide.Front, eave, w.width + verge, w.width - rain, 1, "翼の左の軒"); // 翼の Front は、左を向く面（左の端が本体の側）
            Gutter(WallSide.Back, -verge, w.width - eave, rain, 1, "翼の右の軒");           // 翼の Back は、右を向く面（左の端が先の側）
            var door = s.openings.First(o => o.IsDoor); var lamp = BuildingParts.Get("Lamp");
            W("Lamp", WallSide.Front, door.Center, PartsAuto.LampY(s, door), "玄関の上（ひさしがないので付ける）");
            W("FoundationVent", WallSide.Front, 0.375f, vy, "窓の下"); W("FoundationVent", WallSide.Right, 0.375f, vy, "窓の下", 1);
            W("RoofUnit", WallSide.Left, 0.42f, 0f, "屋上がないので、台所の外の地面に置く", 0, "", PartsAuto.GroundUnitOff(s));
            W("Vent", WallSide.Left, 0.375f, 83 * Dot, "1階の台所の天井の近く（裏寄り）"); W("FoundationVent", WallSide.Left, 0.875f, vy, "窓の下"); W("Faucet", WallSide.Left, 1.4f, 0f, "庭の水まき（表寄り）");
            W("FoundationVent", WallSide.Right, 1.25f, vy, "窓の下"); W("Vent", WallSide.Back, 0.9375f, 163 * Dot, "2階の便所（窓の間）", 0, "Round"); W("FoundationVent", WallSide.Back, 1.375f, vy, "床下の通気");
            return L;
        }

        // ---- 小さい切妻の建物（2-3） ----

        static BuildingDef Small(string name, string label, string src, string wall, string roof, string door, out HouseSpec s)
        {
            var d = DecidedBuildings.GableDef(name, label, Sea2(src), BuildingRules.WoodHouse, out s); d.mats[WallKit.Wall] = Mat(wall); if (roof != "") d.mats[WallKit.Roof] = Mat(roof); d.mats[WallKit.Door] = Mat(door);
            return d;
        }
        /// <summary>今の建物の「付属（段2）」（薪・農具・色の板）を写す。keep：残す材質（空なら全部）。</summary>
        static void Extras(BuildingDef d, string from, Func<Material, bool> keep = null) => d.attach = root =>
        {
            var src = AssetDatabase.LoadAssetAtPath<GameObject>(BuildingKit.PrefabPath(from)).transform.Find("付属（段2）"); var old = root.transform.Find(src.name); if (old != null) Object.DestroyImmediate(old.gameObject);
            var g = Object.Instantiate(src.gameObject, root.transform, false); g.name = src.name; if (keep == null) return;
            var mf = g.GetComponent<MeshFilter>(); var mr = g.GetComponent<MeshRenderer>(); var ks = Enumerable.Range(0, mr.sharedMaterials.Length).Where(i => keep(mr.sharedMaterials[i])).ToArray(); var m = Object.Instantiate(mf.sharedMesh); var tris = ks.Select(i => m.GetTriangles(i)).ToArray();
            m.subMeshCount = ks.Length; for (int i = 0; i < ks.Length; i++) m.SetTriangles(tris[i], i); string p = BuildingKit.MeshPath(d.name, "_Extras"); if (AssetDatabase.LoadAssetAtPath<Mesh>(p) != null) AssetDatabase.DeleteAsset(p); AssetDatabase.CreateAsset(m, p); mf.sharedMesh = m; mr.sharedMaterials = ks.Select(i => mr.sharedMaterials[i]).ToArray();
        };
        static void Streaks(BuildingDef d) { var c3 = CornerC3.Materials(); d.small = () => DecidedBuildings.HouseSmall(d.shell, c3, d.name, false); }

        /// <summary>農具小屋：電気・水道・台所はないと考え、軒どいと雨水と基礎の通気口だけ。</summary>
        static BuildingDef ShedDef()
        {
            var d = Small(Shed, "農具小屋", "Sea2_FarmShed", "OldBoards", "RoofShingle", "BarnDoor", out _); Extras(d, "Sea2_FarmShed"); Streaks(d);
            foreach (var k in new[] { "Lamp", "Faucet", "RoofUnit", "Vent" }) d.skip.Add(k); return d;
        }
        static BuildingDef AnnexDef()
        {
            var d = Small(Annex, "灯台の付属の建物", "Sea2_LighthouseAnnex", "LhWall", "RoofLhAnnex", "LhDoor", out _); d.mats[WallKit.Chimney] = Mat("LhWall");
            d.skip.Add("RoofUnit"); OneStorey(d, true); return d;
        }
        /// <summary>駐車場のトイレ：扉が2つ。今の建物の、屋根に刺さっていたひさしは写さない（軒の出が受け持つ）。色の板は残す。</summary>
        static BuildingDef ToiletDef()
        {
            var d = Small(Toilet, "駐車場のトイレ", "Sea2_Toilet", "BoothBoards", "", "WoodDoor", out _); Extras(d, "Sea2_Toilet", m => m.name != "M_C3_Trim"); Streaks(d);
            foreach (var k in new[] { "Lamp", "RoofUnit" }) d.skip.Add(k); d.adjust = L => FrontPipe(d.shell, L, 91 * Dot); return d; // 角に扉があるので、扉と扉の間。色の板の右
        }

        // ---- 森の小屋（2-5） ----

        static BuildingDef CabinDef()
        {
            var r = BuildingRules.LogHouse; var c3 = CornerC3.Materials(); var pm = new BuildingParts.PMats { c3 = c3 }; Material LH(string k) => S4("M_LH_" + k);
            var s = RoofKit.GableSpec(AssetDatabase.LoadAssetAtPath<HouseSpec>(Sea2("Sea2_Cabin")), Cabin, r); var b = BuildingShell.From(s, r); b.wallFace = LogKit.Face(r.logRelief); b.treadJoint = false;
            b.eaveBottom = b.wallTop - r.eaveOut * Dot * s.roofRise / (s.depth * 0.5f); // 軒どいを付けないので、上の限りは軒先の高さ（決定版のログハウスと同じ）
            var d = new BuildingDef { name = Cabin, label = "森の小屋", rules = r, shell = b, service = WallSide.Left }; d.temp.Add(s);
            d.roof = q => { RoofKit.Gable(s, r, q); LogKit.Corners(b, q, r.logCourse * Dot); }; var m = d.mats;
            m[WallKit.Wall] = LH("Logs"); m[WallKit.Corner] = LH("LogEnd"); m[WallKit.Roof] = LH("ShinglesR2"); m[WallKit.Door] = LH("Door"); m[WallKit.Trim] = pm.Flat(r.trimRgb); m[WallKit.Stone] = s.stoneMaterial;
            m[WallKit.Chimney] = s.stoneMaterial; m[WallKit.ChimneyCap] = pm.Flat(0x8C8984); m[WallKit.Flue] = s.flueMaterial; m[WallKit.FlueDeep] = s.flueDeepMaterial; m[WallKit.Window] = WindowKit.SmallGlass;
            d.frames.Add((CafeOpeningKind.Window, WindowKit.Small, Mat("LogFrame"))); d.doorFrame = pm.Flat(r.frameRgb); Extras(d, "Sea2_Cabin");
            foreach (var k in new[] { "RainPipe", "EaveGutter", "RoofUnit", "FoundationVent", "Lamp" }) d.skip.Add(k); // 決定版のログハウスと同じ
            d.adjust = L => { L.RemoveAll(p => p.key == "EaveGutter"); L.Add(SideLamp(b, b.openings.First(o => o.IsDoor))); }; // 玄関の灯り：決定版はポーチの屋根の下なので付けないが、この小屋にはポーチがなく、今の小屋に灯りがあるので、残す
            return d;
        }

        // ---- 陸屋根（2-2） ----

        static void Hatch(CafeSpec s, Func<CafeRoofBox, bool> which) { foreach (var b in s.roofBoxes.Where(which)) b.hatch = true; }

        static BuildingDef Shop04Def()
        {
            var c3 = CornerC3.Materials(); var r = BuildingRules.BrickShop; var d = DecidedBuildings.Flat(Shop04, "平屋の大きな店", SpecPath("Shop04_C3"), r, c3, out var s);
            d.mats[WallKit.Wall] = Mat("MarketWall"); d.mats[WallKit.Door] = Mat("MarketDoor"); d.mats[WallKit.ShopWindow] = Mat("Market_ShopWindow"); d.frames.Add((CafeOpeningKind.ShopWindow, MarketWin, Mat("Market_Frame")));
            d.service = WallSide.Back; d.adjust = L => L.RemoveAll(p => p.key == "FoundationVent" && p.wall == WallSide.Front); return d;
        }

        /// <summary>集会所：表の2枚の扉は、間に仕切りの面が入らないように、1つの穴（64×64）にして、2枚の扉の絵を貼る。</summary>
        static BuildingDef HallDef()
        {
            var c3 = CornerC3.Materials(); var r = BuildingRules.BrickShop; var d = DecidedBuildings.Flat(Hall, "集会所", Sea2("Sea2_Hall"), r, c3, out var s, x => Hatch(x, b => true)); var b = d.shell;
            var two = b.openings.Where(o => o.IsDoor && o.wall == WallSide.Front).OrderBy(o => o.s0).ToList(); two[0].s1 = two[1].s1; two[0].style = 0; b.openings.Remove(two[1]);
            d.styles.Add(new WindowKit.Style { name = "Double", glass = Mat("HallDoubleDoor") });
            d.mats[WallKit.Wall] = Mat("HallWall"); d.mats[WallKit.Door] = Mat("HallDoor"); d.mats[WallKit.Awning] = Mat("HallAwning"); d.service = WallSide.Back;
            d.small = () => { CornerC3.CafeParts(s, Hall, c3, false, false); Clock(s); };
            return d;
        }
        /// <summary>今の集会所の時計（針が動く）を写し、軒の帯の前に出す。</summary>
        static void Clock(CafeSpec s)
        {
            string path = BuildingKit.PrefabPath(Hall); var src = AssetDatabase.LoadAssetAtPath<GameObject>(BuildingKit.PrefabPath("Sea2_Hall")).transform.Find("時計（針が動く）"); var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var old = root.transform.Find(src.name); if (old != null) Object.DestroyImmediate(old.gameObject); var g = Object.Instantiate(src.gameObject, root.transform, false); g.name = src.name;
                g.transform.localPosition = new Vector3(0f, src.localPosition.y, -s.depth * 0.5f - Mathf.Max(s.corniceProjection, s.copingOverhang) - 1 * Dot); PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        /// <summary>アパート：3階建て・ベランダ 4つ（今の位置と大きさ）。ベランダの出入り口にも、窓と同じ枠（W4）。</summary>
        static BuildingDef ApartmentDef()
        {
            var c3 = CornerC3.Materials(); var r = BuildingRules.BrickShop; var d = DecidedBuildings.Flat(Apartment, "アパート", SpecPath("Apartment05_C3"), r, c3, out var s, x => Hatch(x, b => b.size.y < 0.2f));
            d.mats[WallKit.Door] = S4("M_S4E_HouseDoor"); d.mats[WallKit.Balcony] = Mat("BalconyWall"); d.mats[WallKit.BalconyDoor] = Mat("BalconyGlass"); d.frames.Add((CafeOpeningKind.BalconyDoor, BalconyWin, Mat("BalconyFrame")));
            d.small = () => CornerC3.CafeParts(s, Apartment, c3, false, false); d.service = WallSide.Back; return d;
        }

        // ---- 絵 ----

        static readonly WindowKit.Pattern MarketWin = new WindowKit.Pattern { w = 160, h = 96, left = 5, top = 5, right = 155, bottom = 89, mullions = new[] { (40, 44), (78, 82), (116, 120) }, solidBottom = true };
        static readonly WindowKit.Pattern BalconyWin = new WindowKit.Pattern { w = 32, h = 64, left = 3, top = 4, right = 29, bottom = 59, mullions = new[] { (14, 18) } };

        static Color32 Mid(Color32[] px) { var l = px.Where(c => c.a > 128).OrderBy(Sample4Shop.Lum).ToList(); return l[l.Count / 2]; }
        static Color32 Dim(Color32 c, float f) => K(c, f);
        static Color32 K(Color32 c, float f) => new Color32((byte)Mathf.Min(255, c.r * f), (byte)Mathf.Min(255, c.g * f), (byte)Mathf.Min(255, c.b * f), 255);

        public static void Pictures(List<string> log)
        {
            HouseSpec H(string p) => AssetDatabase.LoadAssetAtPath<HouseSpec>(p); CafeSpec Cf(string p) => AssetDatabase.LoadAssetAtPath<CafeSpec>(p);
            Material wallM = S4("M_S4E_HouseWall"), roofM = S4("M_S4E_HouseRoof"), doorM = S4("M_S4E_HouseDoor");
            { var m = H(SpecPath("House01_C3_GreenGray_Wood")).roofMaterial; var px = Read(m, out var t); Save("RoofGreenGray", m, Sample4HouseE.Slates(px, t.width, t.height), t.width, t.height, log); }
            // 小さい建物の屋根：住宅の瓦の絵（1枚1色）の色だけを、今の屋根の色へ
            var slate = Read(roofM, out var st); var sm = Mid(slate);
            Color32[] Tint(Color32 to) => slate.Select(c => new Color32((byte)Mathf.Min(255, c.r * to.r / (float)sm.r), (byte)Mathf.Min(255, c.g * to.g / (float)sm.g), (byte)Mathf.Min(255, c.b * to.b / (float)sm.b), 255)).ToArray();
            var shed = H(Sea2("Sea2_FarmShed")); var annex = H(Sea2("Sea2_LighthouseAnnex")); var toilet = H(Sea2("Sea2_Toilet")); var hall = Cf(Sea2("Sea2_Hall")); var market = Cf(SpecPath("Shop04_C3")); var apart = Cf(SpecPath("Apartment05_C3"));
            Save("RoofShingle", roofM, Tint(Mid(Read(shed.roofMaterial, out _))), st.width, st.height, log); Save("RoofLhAnnex", roofM, Tint(Mid(Read(annex.roofMaterial, out _))), st.width, st.height, log);
            Save("OldBoards", shed.wallMaterial, Boards(Mid(Read(shed.wallMaterial, out _)), null, 64, 64), 64, 64, log, "たての板 8 ごとに1色"); Save("BarnDoor", shed.doorMaterial, Shape(shed.doorMaterial, 9, out int bw, out int bh), bw, bh, log);
            { var px = Read(toilet.wallMaterial, out var t); var g = px.Where((c, i) => i / t.width < 8).ToArray(); var c = px.Where((q, i) => i / t.width > 14).ToArray(); Save("BoothBoards", toilet.wallMaterial, Boards(Mid(c), Mid(g), 64, 32), 64, 32, log, "たての板 8 ごとに1色。緑の帯は、今の絵と同じ高さ"); }
            { // 板の扉に、今の扉と同じ所（上寄り）の小さな窓（4枚のガラス）
                var px = Planks(C(0x96623F)); Rect(px, 32, 64, 10, 10, 21, 22, C(0xB6845C)); Rect(px, 32, 64, 11, 11, 20, 21, C(0x3A4654)); for (int k = 0; k < 4; k++) { Rect(px, 32, 64, 14 - k, 11 + k, 15 - k, 11 + k, C(0x7E93A3)); Rect(px, 32, 64, 19 - k, 17 + k, 20 - k, 17 + k, C(0x7E93A3)); }
                Rect(px, 32, 64, 15, 11, 16, 21, C(0xB6845C)); Rect(px, 32, 64, 11, 16, 20, 16, C(0xB6845C)); Save("WoodDoor", doorM, px, 32, 64, log);
            }
            Save("LhWall", annex.wallMaterial, Wall(Mid(Read(annex.wallMaterial, out _)), 16), 64, 256, log, "塗り壁（1階分の弱い4段。くり返さない高さ）"); Save("LhDoor", doorM, Planks(C(0x4B5C4F)), 32, 64, log, "今の扉（24×48）の色で、住宅の扉の大きさに引き直し");
            Save("LogFrame", WindowKit.SmallFrame, WindowKit.Frame(WindowKit.Small, C(0x5C4430), C(0x453221), C(0x33251A), C(0x22180F)), 32, 48, log);
            // 集会所
            Save("HallWall", hall.wallMaterial, Wall(Mid(Read(hall.wallMaterial, out _)), 8), 64, 256, log); Save("HallDoor", hall.doorMaterial, Shape(hall.doorMaterial, 10, out int hw, out int hh), hw, hh, log);
            { var one = Shape(hall.doorMaterial, 10, out _, out _); var two = new Color32[64 * 64]; for (int y = 0; y < 64; y++) for (int x = 0; x < 32; x++) { two[y * 64 + x] = one[y * 32 + x]; two[y * 64 + 63 - x] = one[y * 32 + x]; } Save("HallDoubleDoor", hall.doorMaterial, two, 64, 64, log, "左右の扉は、鏡に写した形"); }
            { var px = Read(hall.awningMaterial, out var t); int w = t.width, h = t.height; var col = Enumerable.Range(0, w).Select(x => Mid(Enumerable.Range(0, h).Select(y => px[y * w + x]).ToArray())).ToArray(); var o = new Color32[w * h]; for (int i = 0; i < o.Length; i++) o[i] = col[i % w]; Save("HallAwning", hall.awningMaterial, Sample4Shop.Generic(o, w, h, 5, true, 1, false), w, h, log, "金属の板の、たての列ごとに1色"); }
            // 平屋の大きな店：腰（基礎の上から 48）はレンガ、上は塗り壁。壁の絵の高さ 256 で、くり返さない
            {
                var bc = market.wallMaterial.GetColor("_BaseColor"); var c = Mid(Read(market.wallMaterial, out _)); var tint = ((Color)c).linear * bc.linear; c = tint.gamma; c.a = 255; var br = Read(S4("M_S4E1_Brick"), out var t); int top = Mathf.RoundToInt(market.lowerWallHeight / Dot) + 8; var one = Wall(c, 8 + 48); var px = new Color32[128 * 256];
                for (int y = 0; y < 256; y++) for (int x = 0; x < 128; x++) px[y * 128 + x] = y < top ? br[y % t.height * t.width + x % t.width] : one[y * 64 + x % 64]; Save("MarketWall", market.wallMaterial, px, 128, 256, log, "腰はレンガ（商店の絵）、上は塗り壁", true);
            }
            Glass("Market", market.shopWindowMaterial, MarketWin, 24, C(0xD1D5DB), C(0xA4ACB3), C(0x7C858C), C(0x5A5E63), log); Save("MarketDoor", market.doorMaterial, Shape(market.doorMaterial, 12, out int mw, out int mh), mw, mh, log);
            // アパートのベランダの壁（高さ 28 の低い壁なので、塗り壁の4段は付けず1色）と、出入り口
            { var c = Mid(Read(apart.balconyMaterial, out _)); Save("BalconyWall", apart.balconyMaterial, Enumerable.Repeat(c, 64).ToArray(), 8, 8, log); }
            Glass("Balcony", apart.balconyDoorMaterial, BalconyWin, 12, C(0xF2EBDD), C(0xDFD7C9), C(0xB9B1A0), C(0x625E57), log, "BalconyGlass");
            AssetDatabase.SaveAssets();
        }

        /// <summary>扉：色を k 色にまとめ、小さなかたまりを消し、くぼみの暗さを付ける（商店の扉と同じ処理）。</summary>
        static Color32[] Shape(Material m, int k, out int w, out int h) { var px = Read(m, out var t); w = t.width; h = t.height; return Sample4Shop.Generic(px, w, h, k, false, 6, true); }

        static void Glass(string key, Material src, WindowKit.Pattern p, int colors, Color32 L, Color32 M, Color32 D, Color32 K, List<string> log, string glassKey = null)
        {
            var g = WindowKit.Glass(Read(src, out _), p, BuildingRules.BrickShop.glassLum, out float before, out float after, out float gamma);
            if (before > BuildingRules.BrickShop.glassLum) // WindowKit.Glass は明るくするだけなので、決まりより明るい絵は、ここで同じ明るさまで下げる
            {
                float Mean(float f) { float s = 0f; int n = 0; for (int y = 0; y < p.h; y++) for (int x = 0; x < p.w; x++) if (!p.IsFrame(x, y)) { s += Sample4Shop.Lum(Dim(g[(p.h - 1 - y) * p.w + x], f)); n++; } return s / n; }
                float k = BuildingRules.BrickShop.glassLum / Mean(1f); for (int i = 0; i < g.Length; i++) g[i] = Dim(g[i], k); after = Mean(1f);
            }
            g = Sample4Shop.Generic(g, p.w, p.h, colors, false, 3, false);
            Save(glassKey ?? key + "_ShopWindow", src, g, p.w, p.h, log, $"ガラスの明るさ {before:F0} → {after:F0}（γ{gamma:F2}）"); Save(glassKey == null ? key + "_Frame" : key + "Frame", S4("M_S4E_ShopFrame_ShopWindow"), WindowKit.Frame(p, L, M, D, K), p.w, p.h, log);
        }

        /// <summary>塗り壁（64×256）：1色と、下ほど暗い弱い4段（KitTownBuildings.Plaster と同じ段）。foot：段の始まり（基礎の高さ）。上はくり返さず、同じ色のまま。</summary>
        static Color32[] Wall(Color32 c, int foot) { var px = new Color32[64 * 256]; for (int i = 0; i < px.Length; i++) { int t = i / 64 - foot; px[i] = K(c, t < 6 ? 0.88f : t < 18 ? 0.94f : t < 48 ? 0.975f : 1f); } return px; }

        /// <summary>たての板張り：板の幅 8、1枚1色・4段、継ぎ目は1列（いちばん暗い色×0.7）。band：下から 10 の高さまでの帯の色（ないときは空）。</summary>
        static Color32[] Boards(Color32 c, Color32? band, int w, int h)
        {
            float[] tone = { 0.93f, 1.05f, 0.98f, 1.01f, 0.93f, 1.01f, 1.05f, 0.98f }; var px = new Color32[w * h];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { var q = band.HasValue && y < 10 ? band.Value : c; px[y * w + x] = K(q, x % 8 == 0 ? tone[0] * BuildingRules.WoodHouse.jointDark : tone[x / 8 % 8]); }
            return px;
        }

        /// <summary>板の扉（32×64）：ログハウスの扉と同じ引き方（たての板4枚、横の桟2本、鉄の取っ手、上の2列と左右の1列はくぼみの暗さ）。</summary>
        static Color32[] Planks(Color32 c)
        {
            float[] plank = { 0.96f, 1.03f, 0.92f, 1.0f }; var px = new Color32[32 * 64];
            for (int y = 0; y < 64; y++) for (int x = 0; x < 32; x++)
                {
                    var k = x % 8 == 0 ? K(c, 0.92f * 0.7f) : K(c, plank[x / 8]); if ((y >= 12 && y < 16) || (y >= 46 && y < 50)) k = K(c, y == 12 || y == 46 ? 0.72f : 1.18f);
                    if (x >= 25 && x <= 26 && y >= 28 && y <= 34) k = C(x == 25 ? 0x3A3633u : 0x26221Fu); float f = y >= 62 ? 0.72f : x == 0 || x == 31 ? 0.86f : 1f; px[y * 32 + x] = K(k, f);
                }
            return px;
        }
    }
}
