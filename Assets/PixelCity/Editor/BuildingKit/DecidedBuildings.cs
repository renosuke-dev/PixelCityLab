using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-18 建物の作りの仕組み：本人が決めた決定版（商店 E1＋窓 W4、カフェ E＋窓 W4、住宅 E＋角の板 K1＋玄関 G2＋帯 B2、モダンな家 M2）の定義。
    /// 2026-12-18（2回目）：住宅の帯を B2（BuildingRules.WoodHouse の高さ 6）に。モダンな家 M2 を足した（形・絵は ModernHouses と同じ。名前だけ決定版）。
    /// 大きさと窓の位置は、標準の街・海辺の町の設定値から読む（書き換えない）。作りの数字は BuildingRules。絵と材質は、前の版で作った物を使い回す。
    /// 2026-12-18（3回目）：ログハウス L1 を足した（形・絵は LogHouses の L1 と同じ。名前だけ決定版）。
    /// 2026-12-18（4回目）：ログハウスの屋根の色を R2 に（本人の選択。色は BuildingRules.LogHouse.roofRgb〜roofRgb4。材質は M_LH_ShinglesR2）。
    /// メニュー「PixelCity > 建物の仕組み > 決定版を作る（商店・カフェ・住宅・モダンな家・ログハウス）」。比べる前の版（Sample4 の各版）は、変えない。
    /// </summary>
    public static class DecidedBuildings
    {
        const float Dot = BuildingRules.Dot;
        public const string Shop = "Sea2_Shop_Kit", Cafe = "Cafe01_Kit", House = "House01_Kit", Modern = "House04_Kit", Log = "LogHouse_Kit";
        public static readonly string[] Names = { Shop, Cafe, House, Modern, Log };

        [MenuItem("PixelCity/建物の仕組み/決定版を作る（商店・カフェ・住宅・モダンな家・ログハウス）")]
        static void Menu() => Debug.Log("[PixelCity] " + BuildAll());
        [MenuItem("PixelCity/建物の仕組み/決まりの数字の表をコンソールに出す")]
        static void TableMenu() => Debug.Log("[PixelCity] 決まりの数字\n" + BuildingRules.Table());

        public static string BuildAll() => string.Join("\n", Names.Select(n => BuildingKit.Build(Def(n))));

        public static BuildingDef Def(string name) => name == Shop ? ShopDef() : name == Cafe ? CafeDef() : name == House ? HouseDef(House, BuildingRules.WoodHouse) : name == Modern ? ModernHouses.Def(Modern) : name == Log ? LogHouses.Def(Log) : throw new ArgumentException("決定版にない名前: " + name);

        static T Load<T>(string path) where T : Object
        {
            var a = AssetDatabase.LoadAssetAtPath<T>(path);
            if (a == null) throw new InvalidOperationException("元の物がない: " + path);
            return a;
        }
        static Material Mat(string name) => Load<Material>($"{Sample4Scene.MatFolder}/{name}.mat");

        /// <summary>陸屋根の建物に共通の所（設定値の写し・壁の寸法・屋根・材質。レンガと縁材と2階の窓は、商店とカフェで同じ物）。</summary>
        internal static BuildingDef Flat(string name, string label, string srcSpec, BuildingRules r, CornerC3.Mats c3, out CafeSpec s, Action<CafeSpec> change = null)
        {
            var spec = s = RoofKit.FlatSpec(Load<CafeSpec>(srcSpec), name, r, c3.Paint(new Color32(0x2A, 0x2C, 0x2E, 0xFF))); change?.Invoke(spec);
            var shell = BuildingShell.From(spec, r); var d = new BuildingDef { name = name, label = label, rules = r, shell = shell }; d.temp.Add(spec);
            d.roof = b => RoofKit.Flat(spec, shell, b); d.attach = root => RoofKit.Attachments(spec, root);
            var m = d.mats;
            m[WallKit.Wall] = Mat("M_S4E1_Brick"); m[WallKit.Trim] = Mat("M_S4B_Trim"); m[WallKit.Window] = WindowKit.SmallGlass;
            m[WallKit.Roof] = spec.roofMaterial; m[WallKit.Stone] = spec.stoneMaterial; m[WallKit.Sign] = spec.signMaterial; m[WallKit.Rail] = spec.railMaterial;
            m[WallKit.Forecourt] = spec.forecourtMaterial; m[WallKit.Line] = spec.lineMaterial; m[WallKit.Balcony] = spec.balconyMaterial; m[WallKit.BalconyDoor] = spec.balconyDoorMaterial;
            d.frames.Add((CafeOpeningKind.Window, WindowKit.Small, WindowKit.SmallFrame));
            return d;
        }

        /// <summary>商店：E1 ＋ 窓 W4（前の版 Sea2_Shop_S4W4 と同じ）。表が道、裏に搬入口。2026-12-18：name・rules を変えると、比べる版（Sample4BigEaves の C1・C2）も同じ処理で作れる。</summary>
        public static BuildingDef ShopDef(string name = Shop, BuildingRules rules = null)
        {
            var c3 = CornerC3.Materials(); var r = rules ?? BuildingRules.BrickShop;
            var d = Flat(name, "商店", PixelAssetUtil.ModelFolder + "/Seaside2/Sea2_Shop_Spec.asset", r, c3, out var s,
                x => x.roofBoxes = new List<CafeRoofBox> { new CafeRoofBox { center = new Vector2(0.25f, 0.5f), size = new Vector3(0.25f, 8 * Dot, 0.25f), brick = false, hatch = true } }); // 点検の口
            d.mats[WallKit.Door] = Mat("M_S4B_Door"); d.mats[WallKit.ShopWindow] = Mat("M_S4E_ShopW4_ShopWindow"); d.mats[WallKit.Awning] = Mat("M_S4B_Awning");
            d.frames.Add((CafeOpeningKind.ShopWindow, WindowKit.ShopWin, Mat("M_S4E_ShopFrame_ShopWindow")));
            d.small = () => { CornerC3.CafeParts(s, name, c3, false, false); Sample4Shop.ShopLights(name, -0.03f, c3); };
            d.service = WallSide.Back;
            // 雨水の管：前の版は、角から 25.6（0.20マス）。決まりの 25 にそろえる
            float a = r.rainFromCorner * Dot, depth = s.depth;
            d.places = Sample4ShopE.Places(s).Select(p => { if (p.key == "RainPipe") p.s = p.s < depth * 0.5f ? a : depth - a; return p; }).ToList();
            return d;
        }

        /// <summary>カフェ：E ＋ 窓 W4（前の版 Cafe01_S4W4 と同じ）。表と左が道、裏に勝手口。</summary>
        static BuildingDef CafeDef()
        {
            var c3 = CornerC3.Materials(); var r = BuildingRules.BrickShop;
            var d = Flat(Cafe, "カフェ", CornerC3.MeshFolder + "/Cafe01_C3_Spec.asset", r, c3, out var s);
            d.mats[WallKit.Door] = Mat("M_S4E_CafeDoor"); d.mats[WallKit.ShopWindow] = Mat("M_S4E_CafeW4_ShopWindow"); d.mats[WallKit.Awning] = Mat("M_S4E_CafeAwning");
            d.frames.Add((CafeOpeningKind.ShopWindow, WindowKit.CafeWin, Mat("M_S4E_CafeFrame_ShopWindow")));
            float beltTop = s.foundationHeight + s.floorHeight + s.beltHeight * 0.5f;
            d.small = () =>
            {
                Sample4CafeE.RemapAttachments(BuildingKit.PrefabPath(Cafe), c3);
                CornerC3.CafeParts(s, Cafe, c3, true, false, s.width - s.pilasterWidth * 0.5f, beltTop + 21 * Dot); // 吊り看板は、角の柱の上・階の境の帯より上
            };
            d.streets = new[] { WallSide.Front, WallSide.Left }; d.service = WallSide.Back;
            d.places = Sample4CafeE.Places(s);
            return d;
        }

        /// <summary>住宅：E ＋ 角の板 K1 ＋ 玄関 G2。表が道。勝手口はなく、台所は左の側面の裏寄り。name・rules・色を変えると、前の版（Sample4HouseE・Sample4HouseK）も同じ処理で作れる。</summary>
        public static BuildingDef HouseDef(string name, BuildingRules r, uint? corner = null, uint? belt = null)
        {
            var d = GableDef(name, "住宅", PixelAssetUtil.ModelFolder + "/Detail3/House01_C3_BlueGray_Wood_Spec.asset", r, out _, corner, belt);
            d.places = HousePlaces(d.shell);
            return d;
        }

        /// <summary>2026-12-23（街へ広げる その3）：切妻の家に共通の所（HouseDef から分けた）。大きさ・窓・翼（L字）は srcSpec（HouseSpec）から読む。部品の置き場所は空（自動）。</summary>
        internal static BuildingDef GableDef(string name, string label, string srcSpec, BuildingRules r, out HouseSpec spec, uint? corner = null, uint? belt = null)
        {
            var c3 = CornerC3.Materials(); var pm = new BuildingParts.PMats { c3 = c3 };
            var s = spec = RoofKit.GableSpec(Load<HouseSpec>(srcSpec), name, r);
            var shell = BuildingShell.From(s, r); var d = new BuildingDef { name = name, label = label, rules = r, shell = shell, service = WallSide.Left }; d.temp.Add(s);
            if (s.wing)
            {
                var u = BuildingShell.From(s, r); u.openings.Clear(); u.wing = true; u.width = s.wingLength; u.depth = s.wingWidth; u.roofRise = s.roofRise / (s.depth * 0.5f) * s.wingWidth * 0.5f; u.at = new Vector2(s.wingCenterX, -s.depth * 0.5f - s.wingLength * 0.5f);
                foreach (var o in s.wingOpenings) { bool door = o.kind == OpeningKind.Door; u.Add(door ? CafeOpeningKind.Door : CafeOpeningKind.Window, o.wall == WallSide.Front ? WallSide.Right : o.wall == WallSide.Left ? WallSide.Front : WallSide.Back, o.floor, o.center, door ? s.doorSize : s.windowSize, door ? 0f : s.windowSillHeight); }
                shell.Stack(u); d.roof = b => RoofKit.GableL(s, u, r, b);
            }
            else d.roof = b => RoofKit.Gable(s, r, b);
            uint cc = corner ?? r.trimRgb, bc = belt ?? r.trimRgb; var m = d.mats;
            d.cornerSub = cc == r.trimRgb ? WallKit.Trim : WallKit.Corner; d.beltSub = bc == r.trimRgb ? WallKit.Trim : bc == cc ? WallKit.Corner : WallKit.Belt;
            m[WallKit.Wall] = Mat("M_S4E_HouseWall"); m[WallKit.Roof] = Mat("M_S4E_HouseRoof"); m[WallKit.Door] = Mat("M_S4E_HouseDoor"); m[WallKit.Window] = WindowKit.SmallGlass;
            m[WallKit.Trim] = pm.Flat(r.trimRgb); m[WallKit.Corner] = pm.Flat(cc); m[WallKit.Belt] = pm.Flat(bc); m[WallKit.Stone] = s.stoneMaterial;
            m[WallKit.Flue] = s.flueMaterial; m[WallKit.FlueDeep] = s.flueDeepMaterial; m[WallKit.Chimney] = Mat("M_S4E1_Brick"); m[WallKit.ChimneyCap] = Mat("M_S4B_Trim");
            d.frames.Add((CafeOpeningKind.Window, WindowKit.Small, WindowKit.SmallFrame)); d.doorFrame = pm.Flat(r.frameRgb);
            d.small = () => HouseSmall(shell, c3, name);
            return d;
        }

        /// <summary>住宅の小物（今の住宅にある物のうち、残した物）：窓台の下の雨だれと、花台（表の1階と、左の2階）。</summary>
        internal static void HouseSmall(BuildingShell body, CornerC3.Mats c3, string name, bool flowers = true)
        {
            var mats = new[] { c3.Part("streaks"), c3.wood, c3.Part("flowerbox") }; var b = new PixelMeshBuilder(3); b.SetUvScale(1, PixelAssetUtil.UvScaleFor(c3.wood));
            foreach (var s in body.Boxes) foreach (var o in s.openings.Where(o => o.kind == CafeOpeningKind.Window))
            {
                var w = s.Wall(o.wall); float y0 = o.y0, c = o.Center; int h = o.floor == 0 ? 20 : 32;
                PropMesh.Decal(b, 0, w.P(c, y0 - s.sillT - (h * 0.5f + 1f) * Dot, 0.5f * Dot), w.right * (16 * Dot), Vector3.up * (h * Dot), w.normal);
                if (!flowers || !(s.wing ? o.wall == WallSide.Right && o.floor == 0 : (o.wall == WallSide.Front && o.floor == 0) || (o.wall == WallSide.Left && o.floor == 1))) continue; // 翼は、建物の表（妻）の1階
                WallKit.Box(b, 1, w.P(c - 15 * Dot, y0, s.sillP - 7 * Dot), w.P(c + 15 * Dot, y0 + 8 * Dot, s.sillP - 1 * Dot));
                PropMesh.Decal(b, 2, w.P(c, y0 + 7 * Dot, s.sillP - 0.5f * Dot), w.right * (32 * Dot), Vector3.up * (14 * Dot), w.normal);
            }
            if (!flowers) mats = b.KeepUsed(mats);
            WindowKit.SetChild(BuildingKit.PrefabPath(name), "小物", PixelAssetUtil.SaveMesh(b, BuildingKit.MeshPath(name, "_Small")), mats);
        }

        /// <summary>
        /// 住宅の部品の置き場所（★。理由は why）。壁の s は、外から見た左の端から。間口 2・奥行き 2。表に玄関（左寄り）。左の側面は、台所を裏寄りに、庭を表寄りに置いたと考えた。
        /// 切妻なので、雨水は軒のある表と裏（商店・カフェは側面）。室外機は屋上がないので、地面に置く（配管のカバーが腰の石の帯に届く、壁から 37 の所）。
        /// </summary>
        public static List<BuildingParts.Place> HousePlaces(BuildingShell s)
        {
            var L = new List<BuildingParts.Place>(); var r = s.rules;
            void W(string key, WallSide wall, float sAlong, float y, string why, string variant = "", float off = 0f) => L.Add(new BuildingParts.Place { key = key, wall = wall, s = sAlong, y = y, why = why, variant = variant, off = off });
            float vy = s.foundationHeight + 1 * Dot, pipe = s.width - r.rainFromCorner * Dot;
            L.Add(PartsAuto.Gutter(s, WallSide.Front, pipe, "表の軒"));
            W("RainPipe", WallSide.Front, pipe, 0f, "表の軒どいの水を、玄関と反対の角で下ろす");
            W("Lamp", WallSide.Front, 0.5f, PartsAuto.LampY(s, s.openings.First(o => o.IsDoor)), "玄関の上（ひさしがないので付ける）");
            W("FoundationVent", WallSide.Front, 1.5f, vy, "居間の窓の下");
            W("RoofUnit", WallSide.Left, 0.42f, 0f, "屋上がないので、台所の外の地面に置く", "", PartsAuto.GroundUnitOff(s));
            W("Vent", WallSide.Left, 0.375f, 83 * Dot, "1階の台所の天井の近く（裏寄り）");
            W("FoundationVent", WallSide.Left, 1.0f, vy, "窓の下");
            W("Faucet", WallSide.Left, 1.62f, 0f, "庭の水まき（表寄り。勝手口がないため）");
            W("FoundationVent", WallSide.Right, 1.0f, vy, "窓の下");
            L.Add(PartsAuto.Gutter(s, WallSide.Back, pipe, "裏の軒"));
            W("RainPipe", WallSide.Back, pipe, 0f, "裏の軒どいの水を、裏の角で下ろす");
            W("Vent", WallSide.Back, 1.0f, 163 * Dot, "2階の便所（窓の間）", "Round");
            W("FoundationVent", WallSide.Back, 1.5f, vy, "床下の通気");
            return L;
        }
    }
}
