using System.Collections.Generic;
using System.IO;
using System.Linq;
using PixelCity.LookTest;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-11 作り込みの見本（4枚比べ）塊A：撮り方をそろえる試験用のシーン（Candidates/Sample4_Town.unity）。
    /// - 標準の街（StandardTown）の複製。角のカフェの場所に商店（段2の Sea2_Shop）を、路上の車1台の場所にスポーツ寄りの車（Sport01_B_Blue）を、
    ///   自動販売機の場所に自動販売機を置く（元の物は隠す）。物ごとに、版 A〜D を同じ位置に重ね、Sample4Switcher が1つだけ表示する。
    /// - カメラの位置は物ごとに固定（このビルダーが、版 A の大きさから決めて、シーンに書く）。
    /// - 灰色の確かめ（灰色一色・横からの低い光1つ）と、市松模様の確かめ（1マス8ドット）の材質も、ここで作る。
    /// - 横に4つ並べた場所：街の東の空き地（x 54〜70, z 20）に、商店の A〜D。
    /// 標準の街・海辺の町・今の商店・車・自動販売機は変えない（見本は、別の名前で作る）。
    /// メニュー「PixelCity > 作り込みの見本（4枚比べ） > 試験用のシーンを作る」。
    /// </summary>
    public static class Sample4Scene
    {
        public const string ScenePath = "Assets/PixelCity/Scenes/Candidates/Sample4_Town.unity";
        public const string RootName = "見本（4枚比べ）";
        /// <summary>今の標準の街（StandardTownBuilder.ScenePath は前の標準 2026-12-08 を指すので使わない）。</summary>
        public const string SourceScene = "Assets/PixelCity/Scenes/StandardTown.unity";
        public const string MatFolder = PixelAssetUtil.MaterialFolder + "/Sample4";
        public const string TexFolder = PixelAssetUtil.TextureFolder + "/Sample4";
        const float Dot = 1f / PixelAssetUtil.DotsPerUnit;

        /// <summary>物ごとの、版 A〜D の Prefab の名前（無い版は null）と、市松模様の確かめで期待する 1m あたりのドット数。</summary>
        public static readonly (string key, string label, string[] prefabs, float dotsPerMeter)[] Items =
        {
            ("Shop", "商店", new[] { "Sea2_Shop", "Sea2_Shop_S4B", "Sea2_Shop_S4C", "Sea2_Shop_S4D", "Sea2_Shop_S4E1", Sample4ShopW.Name, DecidedBuildings.Shop }.Concat(Sample4BigEaves.ShopVersions.Select(v => v.name)).ToArray(), 32f), // 2026-12-18（3回目）：最後に、軒の帯を深くした版 C1・C2（Sample4BigEaves） // 2026-12-18：商店・カフェ・住宅の最後に「決定版」（建物の作りの仕組み DecidedBuildings で作った物）を足した。 2026-12-17：E1 のあとに、窓の決まり W4 を当てた版。2026-12-12：E1（仕上げ）。部品を直す：E2 は Z の切り替えから外した（ファイルは残す）
            // 2026-12-12：B・C・D（Blender の car_sport_s4.py）と、D の白。AIの形の試し：AI（元）・AI（軽）（Meshy の GLB を Blender でそろえた形。灰色一色。比べるためだけ）、AI（色そのまま）・AI（ドット絵）（Meshy の色の絵を下絵に。Sample4Car.BuildAITexPix）
            // 2026-12-13：直しを1つずつ分けた AI 試し1・2・3（Sample4Car.BuildAITrials）を、AI（色そのまま）のあと、AI（ドット絵）の前に入れた
            // 2026-12-14：有料の版 新ア・新イ・新ウ（Sample4Car.BuildAIPaid）を、試し3のあと、AI（ドット絵）の前に入れた
            // 2026-12-17：新エ（Sample4Car.BuildAIT3。車輪が回る）を、新ウのあと、AI（ドット絵）の前に入れた。シーンの上の新エにだけ、その場で車輪を回す部品 Sample4WheelSpin を付ける
            ("Car", "車（スポーツ寄り・青）", new[] { "Sport01_B_Blue", "Sport01_S4B_Blue", "Sport01_S4C_Blue", "Sport01_S4D_Blue", "Sport01_S4D_White", "Sport01_AI_Orig", "Sport01_AI_Lite", "Sport01_AI_Tex", "Sport01_AI_T1", "Sport01_AI_T2", "Sport01_AI_T3", "Sport01_AI_NewA", "Sport01_AI_NewI", "Sport01_AI_NewU", "Sport01_AI_NewE", "Sport01_AI_Pix" }, 64f),
            // 2026-12-17：自動販売機に、AIの形（Sample4Vending.Build。Meshy T3 スマートトポロジー）を足した（B〜D は作っていないので、並びは A → AIの形）。続けて、軽い形＋ラッピング（Sample4VendingLite.Build。AIの形を見本に作った軽い形に、Codex の絵）を足した
            ("Vending", "自動販売機", new[] { "Vending01_C3", Sample4Vending.Name, Sample4VendingLite.Name }, 32f),
            // 2026-12-17：角のカフェ（Sample4CafeE.BuildAll）。商店と同じ場所（標準の街の、元のカフェの場所）・同じカメラ。選んでいるときだけ表示し、その間は商店を隠す
            ("Cafe", "カフェ", new[] { Sample4CafeE.NameA, Sample4CafeE.Name }.Concat(Sample4CafeW.Versions.Select(v => v.name)).Append(DecidedBuildings.Cafe).ToArray(), 32f), // 2026-12-17：窓の版 W1〜W4（Sample4CafeW）を、E のあとに足した
            // 2026-12-17：住宅（Sample4HouseE.BuildAll。切妻・板張り）。カフェと同じく、商店の場所・商店と同じ光の向き
            ("House", "住宅", new[] { Sample4HouseE.NameA, Sample4HouseE.Name }.Concat(Sample4HouseK.Versions.Select(v => v.name)).Append(DecidedBuildings.House).Concat(Sample4HouseB.Versions.Select(v => v.name)).Concat(Sample4BigEaves.HouseVersions.Select(v => v.name)).ToArray(), 32f), // 2026-12-18（3回目）：最後に、大きな出っぱりの版 D1〜D4（Sample4BigEaves） // 2026-12-18：最後に、帯を細くした版 B1〜B3（Sample4HouseB）。  2026-12-17：角の板と玄関の版 K1〜K4・G1・G2・KG（Sample4HouseK）を、E のあとに足した
            // 2026-12-18：モダンな家（ModernHouses.BuildAll）。A は、標準の街の今のモダンな家（変えない）。住宅と同じく、商店の場所・商店と同じ光の向き
            ("Modern", "モダンな家", new[] { ModernHouses.NameA, ModernHouses.M1, ModernHouses.M2, DecidedBuildings.Modern }, 32f), // 2026-12-18（2回目）：最後に、決定版（M2。DecidedBuildings）
            // 2026-12-18：ログハウス（LogHouses.BuildAll）。見本（Meshy の形）→ L1（丸太を形に）→ L2（丸太を絵に）。住宅と同じく、商店の場所・商店と同じ光の向き。L1・L2 は y に −90° 回して置く
            ("Log", "ログハウス", LogHouses.Names.Append(DecidedBuildings.Log).Append(LogHouses.R1).Append(LogHouses.R2).ToArray(), 32f), // 2026-12-18（3回目）：最後に、決定版（L1）と、屋根の色の版 R1・R2
        };

        /// <summary>2026-12-18：モダンな家（A＝標準の街の物、M1・M2＝建物の作りの仕組み ModernHouses）の、版の表示の名前。</summary>
        public static readonly string[] ModernLabels = { "A（今のまま）", "M1（白が主。窓を大きく・平らな屋根）", "M2（M1 の2階を黒に）", "決定版（M2。仕組みから作った物）" };
        static readonly string[] ModernShort = { "A", "M1", "M2", "決定版" };
        /// <summary>2026-12-18：ログハウス（見本＝Meshy の形、L1・L2＝建物の作りの仕組み LogHouses）。</summary>
        public static readonly string[] LogLabels = { "見本（Meshy の形。大きさだけそろえた）", "L1（丸太を形に）", "L2（丸太を絵に）", "決定版（L1＋屋根の色 R2。仕組みから作った物）", "R1（L1 の屋根の色を、見本の色 #2E241E に）", "R2（L1 の屋根の色を、今と見本の中ほど #44372E に）" };
        static readonly string[] LogShort = { "見本", "L1", "L2", "決定版", "R1", "R2" };
        public static readonly string[] VersionLabels = { "A（今のまま）", "B（絵だけ直す）", "C（形だけ直す）", "D（Cの形にBの絵）", "E1（仕上げ・Dの色）", "E2（仕上げ・暗いレンガを少し）" };
        /// <summary>2026-12-12：車の 5番目は「D の白」（商店の 5・6番目は E1・E2）。</summary>
        public static readonly string[] CarLabels = { "A（今のまま）", "B（絵だけ直す）", "C（形だけ直す）", "D（Cの形にBの絵）", "D（白）", "AI（元）", "AI（軽）", "AI（色そのまま）", "AI 試し1（粗くするだけ）", "AI 試し2（明暗を残して段）", "AI 試し3（軽い形・試し2の色）", "AI 新ア（7.5 マルチビュー・Blender で 14,000）", "AI 新イ（7.5 マルチビュー・Meshy の Remesh 14,000）", "AI 新ウ（T3 スマートトポロジー・前の絵。参考）", "AI 新エ（T3 スマートトポロジー・新しいデザイン。車輪が回る）", "AI（ドット絵）" };
        public static readonly string[] VendingLabels = { "A（今のまま）", "AIの形（Meshy T3 スマートトポロジー・車の新エと同じ作りの色）", "軽い形＋ラッピング（コードの形・Codex の絵）" };
        static readonly string[] VendingShort = { "A", "AIの形", "軽い形＋ラッピング" };
        public static readonly string[] CafeLabels = new[] { "A（今のまま）", "E（商店 E1 の決まりを当てた）" }.Concat(Sample4CafeW.Versions.Select(v => v.label)).Append("決定版（E＋窓 W4。仕組みから作った物）").ToArray();
        static readonly string[] CafeShort = new[] { "A", "E" }.Concat(Sample4CafeW.Versions.Select(v => v.name.Substring(v.name.Length - 2))).Append("決定版").ToArray();
        public static readonly string[] ShopLabels = VersionLabels.Take(5).Append("E1＋窓 W4").Append("決定版（E1＋窓 W4。仕組みから作った物）").Concat(Sample4BigEaves.ShopVersions.Select(v => v.label)).ToArray(), HouseLabels = new[] { "A（今のまま）", "E（商店の決まりを当てた）" }.Concat(Sample4HouseK.Versions.Select(v => v.label)).Append("決定版（E＋角の板 K1＋玄関 G2＋帯 B2。仕組みから作った物）").Concat(Sample4HouseB.Versions.Select(v => v.label)).Concat(Sample4BigEaves.HouseVersions.Select(v => v.label)).ToArray();
        static readonly string[] ShopShort = new[] { "A", "B", "C", "D", "E1", "E1＋窓W4", "決定版" }.Concat(Sample4BigEaves.ShopVersions.Select(v => v.shortName)).ToArray(), HouseShort = new[] { "A", "E" }.Concat(Sample4HouseK.Versions.Select(v => v.shortName)).Append("決定版").Concat(Sample4HouseB.Versions.Select(v => v.shortName)).Concat(Sample4BigEaves.HouseVersions.Select(v => v.shortName)).ToArray();
        public static string[] LabelsOf(string key) => key == "Car" ? CarLabels : key == "Vending" ? VendingLabels : key == "Cafe" ? CafeLabels : key == "House" ? HouseLabels : key == "Modern" ? ModernLabels : key == "Log" ? LogLabels : ShopLabels;
        static readonly string[] CarShort = { "A", "B", "C", "D", "D白", "AI元", "AI軽", "AI色", "試し1", "試し2", "試し3", "新ア", "新イ", "新ウ", "新エ", "AIドット" };
        /// <summary>版の短い名前（車は 16：A〜D・D白・AI元・AI軽・AI色・試し1〜3・新ア・新イ・新ウ・新エ・AIドット。商店は A〜D・E1・E2）。</summary>
        static string ShortOf(string key, int v) => key == "Car" ? (v < CarShort.Length ? CarShort[v] : v.ToString()) : key == "Vending" ? VendingShort[v] : key == "Cafe" ? CafeShort[v] : key == "House" ? HouseShort[v] : key == "Modern" ? ModernShort[v] : key == "Log" ? LogShort[v] : ShopShort[v];

        [MenuItem("PixelCity/作り込みの見本（4枚比べ）/試験用のシーンを作る")]
        static void Menu() => Debug.Log("[PixelCity] " + Build());

        public static string Build()
        {
            var log = new List<string>();
            foreach (var f in new[] { MatFolder, TexFolder }) EnsureFolder(f);
            TownLabBuilder.CopySceneKeepGuid(SourceScene, ScenePath);
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            GameObject RootOf(string n) => scene.GetRootGameObjects().FirstOrDefault(g => g.name == n);
            Transform Child(string root, string name) { var r = RootOf(root); if (r == null) return null; foreach (Transform t in r.transform) if (t.name == name) return t; return null; }

            // ---- 元の物を隠し、その場所を使う ----
            var cafe = Child("建物", "S1 角のカフェ（今回）");
            var parked = Child("車", "車（曲がった大通り 4）（今回）");
            var vend = Child("設備", "自動販売機（今回）");
            if (cafe == null || parked == null || vend == null) return "元の物が見つからない（カフェ・車・自動販売機）";
            var vendSrc = PrefabUtility.GetCorrespondingObjectFromSource(vend.gameObject);
            log.Add($"自動販売機の Prefab：{(vendSrc != null ? vendSrc.name : "不明")}");
            var places = new Dictionary<string, (Vector3 p, float yaw)>
            {
                ["Shop"] = (cafe.position, cafe.eulerAngles.y),
                ["Car"] = (parked.position, parked.eulerAngles.y),
                ["Vending"] = (vend.position, vend.eulerAngles.y),
                ["Cafe"] = (cafe.position, cafe.eulerAngles.y),
                ["House"] = (cafe.position, cafe.eulerAngles.y),
                ["Modern"] = (cafe.position, cafe.eulerAngles.y),
                ["Log"] = (cafe.position, cafe.eulerAngles.y),
            };
            cafe.gameObject.SetActive(false); parked.gameObject.SetActive(false); vend.gameObject.SetActive(false);
            log.Add("隠した物：S1 角のカフェ、車（曲がった大通り 4）、自動販売機（今回）");

            var root = new GameObject(RootName);
            var sw = root.AddComponent<Sample4Switcher>();
            var items = new List<Sample4Item>();
            var allVersions = new List<GameObject>();
            foreach (var def in Items)
            {
                var (p, yaw) = places[def.key];
                var holder = new GameObject(def.label); holder.transform.SetParent(root.transform, false);
                holder.transform.SetPositionAndRotation(p, Quaternion.Euler(0f, yaw, 0f));
                var it = new Sample4Item { name = def.label, versions = new GameObject[def.prefabs.Length] };
                for (int v = 0; v < def.prefabs.Length; v++)
                {
                    string pn = def.prefabs[v]; if (pn == null) continue;
                    if (def.key == "Vending" && v == 0 && vendSrc != null) pn = vendSrc.name;
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/{pn}.prefab");
                    if (prefab == null) { log.Add($"{def.label} {ShortOf(def.key, v)}：{pn} がまだ無い"); continue; }
                    var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, holder.transform);
                    go.name = $"{def.label} {LabelsOf(def.key)[v]}";
                    go.transform.localPosition = Vector3.zero; go.transform.localRotation = Quaternion.identity;
                    if (def.key == "Log" && v > 0) go.transform.localRotation = Quaternion.Euler(0f, LogHouses.Yaw, 0f); // 2026-12-18：L1・L2 は妻の壁が正面（−X）なので回す。見本は FBX で正面が −Z
                    AddWheelSpin(go, pn);
                    it.versions[v] = go; allVersions.Add(go);
                }
                var a = it.versions.FirstOrDefault(g => g != null);
                if (a == null) { log.Add($"{def.label}：版が1つも無い"); continue; }
                var lb = LocalBounds(a, holder.transform);
                // 大きさの目安の人物：物の左前の角の外（商店は、店先の台の左）
                var personPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/Person_Man_A.prefab");
                if (personPrefab != null)
                {
                    var person = (GameObject)PrefabUtility.InstantiatePrefab(personPrefab, holder.transform);
                    person.name = "人物（大きさの目安）";
                    // 商店：店先の台の左。車：正面に向かって左の側面の外、後ろ寄り（近景の斜め前で前を隠さない）。自動販売機：左の側面の外、前寄り
                    Vector3 lp = def.key == "Shop" ? new Vector3(-1.32f, 0f, -1.42f)
                        : def.key == "Cafe" ? new Vector3(-1.46f, 0f, -1.42f) // テラス（敷石）の左の外
                        : def.key == "House" ? new Vector3(0.16f, 0f, -1.22f) // 表の、玄関と窓の間の壁の前（左の角は、外の水道が隠れるため）
                        : def.key == "Modern" ? new Vector3(1.2f, 0f, -1.15f) // 右の端の壁の前（玄関・窓・灯りを隠さない所）
                        : def.key == "Log" ? new Vector3(0.95f, 0f, -1.15f) // 2026-12-18：ポーチの右の外（左の角・左の窓・玄関を隠さない所）
                        : def.key == "Car" ? new Vector3(lb.max.x + 0.15f, 0f, lb.min.z + 0.2f)
                        : new Vector3(lb.min.x - 0.12f, 0f, lb.min.z + 0.15f);
                    person.transform.localPosition = lp; person.transform.localRotation = Quaternion.identity;
                    it.person = person;
                }
                if (def.key == "Vending") it.labels = VendingShort;
                if (def.key == "Shop") it.labels = ShopShort;
                if (def.key == "House") { it.labels = HouseShort; it.onlyWhenSelected = true; it.sharesPlaceWith = Items[0].label; }
                if (def.key == "Modern") { it.labels = ModernShort; it.onlyWhenSelected = true; it.sharesPlaceWith = Items[0].label; }
                if (def.key == "Log") { it.labels = LogShort; it.onlyWhenSelected = true; it.sharesPlaceWith = Items[0].label; }
                if (def.key == "Cafe") { it.labels = CafeShort; it.onlyWhenSelected = true; it.sharesPlaceWith = Items[0].label; }
                it.views = Views(def.key, holder.transform, lb);
                it.lightYaw = holder.transform.eulerAngles.y + (def.key == "Car" ? 180f : 0f) + 60f;
                items.Add(it);
                log.Add($"{def.label}：版 {string.Join("", Enumerable.Range(0, it.versions.Length).Where(v => it.versions[v] != null).Select(v => ShortOf(def.key, v)))}、大きさ {lb.size.x:F2}×{lb.size.y:F2}×{lb.size.z:F2}（マス）");
            }

            // ---- 横に4つ並べた場所（商店）----
            {
                var shop = items[0];
                var rowRoot = new GameObject("横に4つ並べた場所（商店）"); rowRoot.transform.SetParent(root.transform, false);
                var row = new List<GameObject>();
                for (int v = 0; v < 4; v++)
                {
                    string pn = Items[0].prefabs[v];
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/{pn}.prefab"); if (prefab == null) continue;
                    var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, rowRoot.transform);
                    go.name = $"商店 {VersionLabels[v]}";
                    go.transform.SetPositionAndRotation(new Vector3(56f + v * 4.25f, 0f, 20f), Quaternion.identity);
                    row.Add(go); allVersions.Add(go);
                }
                shop.row = row.ToArray();
                var c = new Vector3(56f + 1.5f * 4.25f, 0.8f, 20f);
                shop.rowView = new Sample4View { name = "横に4つ並べた場所（正面から左へ20°、上へ15°）", focus = c, yaw = 20f, pitch = 15f, distance = 30f, fov = 30f };
            }
            // ---- 横に並べた場所（車。2026-12-12）：商店の列の 5マス奥（z＝25）に、A・B・C・D・D白・AI元・AI軽・AI色・試し1〜3（2026-12-13）・AIドット を 0.9マスおき（注視点は列の中央）。前は +Z（奥の空き地の側）。カメラは奥の側から（手前の側からは、商店の列の建物に隠れた） ----
            var carItem = items.FirstOrDefault(x => x.name == Items[1].label);
            if (carItem != null)
            {
                carItem.labels = CarShort;
                var rowRoot = new GameObject("横に並べた場所（車）"); rowRoot.transform.SetParent(root.transform, false);
                var row = new List<GameObject>();
                for (int v = 0; v < Items[1].prefabs.Length; v++)
                {
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/{Items[1].prefabs[v]}.prefab"); if (prefab == null) continue;
                    var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, rowRoot.transform);
                    go.name = $"車 {CarLabels[v]}";
                    go.transform.SetPositionAndRotation(new Vector3(56f + v * 0.9f, 0f, 25f), Quaternion.identity);
                    AddWheelSpin(go, Items[1].prefabs[v]);
                    row.Add(go); allVersions.Add(go);
                }
                carItem.row = row.ToArray();
                carItem.rowView = new Sample4View { name = "横に並べた場所（車。正面から左へ20°、上へ15°）", focus = new Vector3(56f + (Items[1].prefabs.Length - 1) * 0.45f, 0.15f, 25f), yaw = 200f, pitch = 15f, distance = 9f, fov = 30f };
            }

            // ---- 部品の見本帳（2026-12-12 商店を仕上げる。空の上の灰色の壁と床）----
            if (Sample4ShopE.AddSheet(root.transform, places["Shop"].yaw) != null) log.Add("部品の見本帳：" + Sample4ShopE.SheetOrigin);

            // ---- 灰色の確かめ：低い横の光、床 ----
            var grayRoot = new GameObject("灰色の確かめ（T）"); grayRoot.transform.SetParent(root.transform, false);
            var lightGo = new GameObject("横からの低い光"); lightGo.transform.SetParent(grayRoot.transform, false);
            var gl = lightGo.AddComponent<Light>(); gl.type = LightType.Directional; gl.color = Color.white; gl.intensity = 2.0f; gl.shadows = LightShadows.Soft; gl.shadowStrength = 1f;
            // 光の向き：商店の正面から左へ60°の方向、上から20°（正面を斜めになめる。左の妻側は正面に近い角度で当たる）
            {
                var (p, yaw) = places["Shop"];
                lightGo.transform.rotation = Quaternion.Euler(20f, yaw + 60f, 0f);
            }
            lightGo.SetActive(false);
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane); floor.name = "灰色の床"; floor.transform.SetParent(grayRoot.transform, false);
            Object.DestroyImmediate(floor.GetComponent<Collider>());
            floor.transform.position = new Vector3(30f, -0.001f, 20f); floor.transform.localScale = new Vector3(40f, 1f, 40f);
            floor.GetComponent<MeshRenderer>().sharedMaterial = GrayMat("M_S4_GrayFloor", new Color(0.42f, 0.42f, 0.42f));
            floor.SetActive(false);

            sw.grayMaterial = GrayMat("M_S4_Gray", new Color(0.62f, 0.62f, 0.62f));
            sw.grayLight = gl; sw.grayFloor = floor;
            sw.sun = RootOf("Directional Light") != null ? RootOf("Directional Light").GetComponent<Light>() : null;
            var cut = CutoutGrays(allVersions);
            sw.cutoutSources = cut.Select(x => x.src).ToArray(); sw.cutoutGrays = cut.Select(x => x.gray).ToArray();
            var chk = Checkers(allVersions);
            sw.checkerSources = chk.Select(x => x.src).ToArray(); sw.checkerMaterials = chk.Select(x => x.chk).ToArray();
            log.Add($"灰色の切り抜きの材質 {cut.Count}、市松模様の材質 {chk.Count}");

            sw.items = items.ToArray(); sw.item = 0; sw.version = 0; sw.view = 0;
            sw.rig = Object.FindFirstObjectByType<CameraRig>();
            var nv = Object.FindFirstObjectByType<NewTownViews>();
            if (nv != null)
            {
                sw.volume = nv.volume;
                // 4枚比べはボケなしに固定（この試験用のシーンだけ。NewTownViews の候補も、なしにする）
                nv.dof = PersonDof.なし; nv.defaultDof = Enumerable.Repeat(PersonDof.なし, nv.views.Length).ToArray(); EditorUtility.SetDirty(nv);
            }
            if (sw.volume == null) sw.volume = Object.FindFirstObjectByType<UnityEngine.Rendering.Volume>();

            // 設備の光（店の窓・看板の光の板）を、隠したカフェを除いて作り直す
            log.Add(PropGlowsC3.Build(scene, true));
            // 隠す物の一覧は、設備の光を作り直したあとで取る（作り直すと、根の物が入れ替わる）
            var keep = new HashSet<string> { RootName, "CameraRig", "PixelWind" };
            sw.environment = scene.GetRootGameObjects().Where(g => !keep.Contains(g.name)).ToArray();
            // 2026-12-12 AIの形の試し（キャラの走り）：4つ目の物「走り」（3Dから撮ったコマの板と、今の人物）
            log.Add(Sample4Runner.AddItem(scene, sw));
            log.Add(Sample4AoTest.AddTo(sw)); // 2026-12-17：画面の陰影の効果の版 S0〜S5（F）
            sw.Apply(true);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            return "試験用のシーン：" + ScenePath + "\n" + string.Join("\n", log);
        }

        /// <summary>2026-12-17：新エだけ、その場で車輪を回す（シーンの上の物にだけ付ける。Prefab は変えない）。</summary>
        static void AddWheelSpin(GameObject go, string prefabName)
        {
            if (prefabName == Sample4Car.AIT3.name && go.GetComponent<VehicleWheels>() != null) go.AddComponent<Sample4WheelSpin>();
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/'); string name = Path.GetFileName(path);
            EnsureFolder(parent); AssetDatabase.CreateFolder(parent, name);
        }

        /// <summary>物の大きさ（holder の向きでの箱。縁の線と人物は除く）。</summary>
        public static Bounds LocalBounds(GameObject go, Transform holder)
        {
            bool has = false; var b = new Bounds();
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null || mf.name == "縁の線") continue;
                var m = mf.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var c = new Vector3((i & 1) == 0 ? m.min.x : m.max.x, (i & 2) == 0 ? m.min.y : m.max.y, (i & 4) == 0 ? m.min.z : m.max.z);
                    var p = holder.InverseTransformPoint(mf.transform.TransformPoint(c));
                    if (!has) { b = new Bounds(p, Vector3.zero); has = true; } else b.Encapsulate(p);
                }
            }
            return b;
        }

        /// <summary>
        /// 物ごとの決まったカメラ（★）：
        /// ①ふつうの距離＝L2 と同じ俯角25°・距離10マス・画角30°（正面から左へ35°）。②③近景の斜め前＝正面から左（右）へ35°・上へ20°、物の実際の高さが画面の高さの半分になる距離。
        /// ④人物の目線＝地面から1.5m（0.375マス）、正面から左へ35°、画角50°、物の高さが画面の約6割の距離（ほぼ水平）。⑤真横（上へ10°、近景の距離）。⑥正面（上へ10°、近景の距離）。
        /// 「左」は、物の正面に向かって左（左の側面が見える側）。
        /// </summary>
        static Sample4View[] Views(string key, Transform holder, Bounds lb)
        {
            // 正面の向き：車の模型は前が +Z（商店・自動販売機は −Z）なので、車は180°回した向きを正面とする
            bool plusZ = key == "Car";
            float yaw = holder.eulerAngles.y + (plusZ ? 180f : 0f);
            // 物の本体の箱（商店は店先の台を含めない：壁の箱だけで距離を決める）
            Bounds body = lb;
            if (key == "Shop" || key == "Cafe") body = new Bounds(new Vector3(0f, 0.9f, 0f), new Vector3(3.1f, 1.8f, 2.1f));
            if (key == "House") body = new Bounds(new Vector3(0f, 1.25f, 0f), new Vector3(2.4f, 2.5f, 2.4f)); // 壁と屋根（煙突の頭は含めない）
            if (key == "Modern") body = new Bounds(new Vector3(0f, 0.8f, 0f), new Vector3(2.9f, 1.6f, 1.95f)); // 箱と屋根の縁（手すり・ポーチは含めない）
            if (key == "Log") body = new Bounds(new Vector3(0f, 0.8f, -0.2f), new Vector3(1.9f, 1.6f, 2.3f)); // 2026-12-18：壁と屋根とポーチ（煙突の頭は含めない）
            Vector3 center = holder.TransformPoint(body.center);
            var corners = Enumerable.Range(0, 8).Select(i => holder.TransformPoint(new Vector3((i & 1) == 0 ? body.min.x : body.max.x, (i & 2) == 0 ? body.min.y : body.max.y, (i & 4) == 0 ? body.min.z : body.max.z))).ToArray();
            var list = new List<Sample4View>();
            // 2026-12-17：自動販売機だけ、右へ35°（左からは、手前の建物に隠れて見えなかった）
            bool right = key == "Vending";
            list.Add(new Sample4View { name = $"ふつうの距離（L2と同じ：俯角25°・距離10マス・画角30°、正面から{(right ? "右" : "左")}へ35°）", focus = center, yaw = yaw + (right ? -35f : 35f), pitch = 25f, distance = 10f, fov = 30f });
            // 近景：物の実際の高さが、注視点の位置で画面の高さの半分になる距離（箱の見かけの高さで測ると、建物は L2 とほぼ同じ距離になるため）
            // 横に長い物（車）は、幅が画面の85%に収まる距離も見て、遠いほうにする
            float dNear = Mathf.Max(body.size.y / (0.5f * 2f * Mathf.Tan(15f * Mathf.Deg2Rad)),
                Mathf.Max(FitWidth(corners, center, yaw + 35f, 20f, 30f, 0.85f), FitWidth(corners, center, yaw - 35f, 20f, 30f, 0.85f)));
            if (key == "House") dNear = 7.4f; // 2026-12-17：高さが半分になる距離（9.3）は、ふつうの距離とほぼ同じになるので、屋根まで全部入る、いちばん近い距離にした
            list.Add(new Sample4View { name = "近景の斜め前（左へ35°・上へ20°、物の高さが画面の約半分）", focus = center, yaw = yaw + 35f, pitch = 20f, distance = dNear, fov = 30f });
            list.Add(new Sample4View { name = "近景の斜め前（右へ35°・上へ20°）", focus = center, yaw = yaw - 35f, pitch = 20f, distance = dNear, fov = 30f });
            // 2026-12-17：カフェだけ、街灯とバス停より建物の側に立つ（同じ角度の遠い所からは、入口と店の窓が、街灯とバス停に隠れた）
            list.Add(key == "Cafe" ? EyeAt(holder, new Vector3(-1.3f, 0.375f, -2.8f), new Vector3(-0.35f, 0.7f, -1.125f)) : key == "House" ? EyeAt(holder, new Vector3(-1.35f, 0.375f, -2.95f), new Vector3(-0.30f, 0.62f, -1f)) : key == "Modern" ? EyeAt(holder, new Vector3(-1.35f, 0.375f, -2.95f), new Vector3(-0.30f, 0.70f, -0.875f))
                : key == "Log" ? EyeAt(holder, new Vector3(-1.45f, 0.375f, -2.45f), new Vector3(-0.15f, 0.55f, -0.9f)) // 2026-12-18：ポーチと玄関が入る向き（遠いとバス停に隠れるので、近く・左から）
                : EyeView(corners, holder, body, yaw + 35f, plusZ));
            list.Add(new Sample4View { name = "真横（左の側面、上へ10°）", focus = center, yaw = yaw + 90f, pitch = 10f, distance = dNear, fov = 30f });
            list.Add(new Sample4View { name = "正面（上へ10°）", focus = center, yaw = yaw, pitch = 10f, distance = dNear, fov = 30f });
            return list.ToArray();
        }

        /// <summary>人物の目線：カメラの高さ 0.375マス（1.5m）。物の正面の中ほどを、画角50°で見る。物の高さが画面の約6割になる水平距離。</summary>
        static Sample4View EyeView(Vector3[] corners, Transform holder, Bounds body, float yaw, bool plusZ)
        {
            const float eye = 0.375f, fov = 50f;
            var target = holder.TransformPoint(new Vector3(body.center.x, body.center.y, plusZ ? body.max.z : body.min.z));
            float best = 3f;
            for (float hd = 0.6f; hd < 40f; hd += 0.02f)
            {
                var dir = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
                var cam = target - dir * hd; cam.y = eye;
                if (ScreenHeightFraction(corners, cam, target - cam, fov) <= 0.6f) { best = hd; break; }
            }
            var camPos = target - Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * best; camPos.y = eye;
            var d = target - camPos; float dist = d.magnitude; float pitch = Mathf.Asin(-d.y / dist) * Mathf.Rad2Deg;
            return new Sample4View { name = $"人物の目線（地面から1.5m、正面から左へ35°、画角50°、俯角{pitch:F0}°）", focus = target, yaw = yaw, pitch = pitch, distance = dist, fov = fov };
        }

        /// <summary>人物の目線（立つ所と見る所を、物の座標で決める。画角50°）。</summary>
        static Sample4View EyeAt(Transform holder, Vector3 camLocal, Vector3 targetLocal)
        {
            Vector3 cam = holder.TransformPoint(camLocal), target = holder.TransformPoint(targetLocal), d = target - cam; float dist = d.magnitude;
            return new Sample4View { name = "人物の目線（地面から1.5m、入口の前、画角50°）", focus = target, yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, pitch = -Mathf.Asin(d.y / dist) * Mathf.Rad2Deg, distance = dist, fov = 50f };
        }

        /// <summary>物の箱の幅が、画面の横の frac に収まる距離（1280×720）。</summary>
        static float FitWidth(Vector3[] corners, Vector3 focus, float yaw, float pitch, float fov, float frac)
        {
            var rot = Quaternion.Euler(pitch, yaw, 0f); var inv = Quaternion.Inverse(rot);
            float tx = Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad) * 16f / 9f, lo = 0.3f, hi = 200f;
            for (int i = 0; i < 60; i++)
            {
                float mid = (lo + hi) * 0.5f; var cam = focus - rot * Vector3.forward * mid; float mn = float.MaxValue, mx = float.MinValue; bool behind = false;
                foreach (var c in corners) { var v = inv * (c - cam); if (v.z < 0.05f) { behind = true; break; } float x = v.x / (v.z * tx); mn = Mathf.Min(mn, x); mx = Mathf.Max(mx, x); }
                if (behind || (mx - mn) * 0.5f > frac) lo = mid; else hi = mid;
            }
            return (lo + hi) * 0.5f;
        }

        /// <summary>物の箱の高さが、画面の縦の frac になる距離（1280×720）。</summary>
        public static float FitDistance(Vector3[] corners, Vector3 focus, float yaw, float pitch, float fov, float frac)
        {
            var rot = Quaternion.Euler(pitch, yaw, 0f);
            float lo = 0.5f, hi = 200f;
            for (int i = 0; i < 60; i++)
            {
                float mid = (lo + hi) * 0.5f;
                var cam = focus - rot * Vector3.forward * mid;
                if (ScreenHeightFraction(corners, cam, rot * Vector3.forward, fov, rot) > frac) lo = mid; else hi = mid;
            }
            return (lo + hi) * 0.5f;
        }

        static float ScreenHeightFraction(Vector3[] corners, Vector3 cam, Vector3 fwd, float fov, Quaternion? rotation = null)
        {
            var rot = rotation ?? Quaternion.LookRotation(fwd, Vector3.up);
            var inv = Quaternion.Inverse(rot);
            float t = Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad), mn = float.MaxValue, mx = float.MinValue;
            foreach (var c in corners)
            {
                var v = inv * (c - cam); if (v.z < 0.05f) return 10f;
                float y = v.y / (v.z * t); mn = Mathf.Min(mn, y); mx = Mathf.Max(mx, y);
            }
            return (mx - mn) * 0.5f;
        }

        // ---- 灰色の材質 ----
        static Material GrayMat(string name, Color c)
        {
            string path = $"{MatFolder}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", 0.1f); m.SetFloat("_Metallic", 0f);
            EditorUtility.SetDirty(m);
            return m;
        }

        static bool IsCutout(Material m) => m != null && m.HasProperty("_AlphaClip") && m.GetFloat("_AlphaClip") > 0.5f;

        static IEnumerable<Material> MaterialsOf(IEnumerable<GameObject> roots) =>
            roots.SelectMany(g => g.GetComponentsInChildren<Renderer>(true)).Where(r => !(r is ParticleSystemRenderer) && !InEdge(r.transform))
                 .SelectMany(r => r.sharedMaterials).Where(m => m != null).Distinct();

        static bool InEdge(Transform t) { for (var p = t; p != null; p = p.parent) if (p.name == "縁の線") return true; return false; }

        /// <summary>切り抜きの絵の材質ごとに、形（透明の所）だけを残した灰色の材質（色は白＋元の透明度の絵 × 灰色）。</summary>
        static List<(Material src, Material gray)> CutoutGrays(IEnumerable<GameObject> roots)
        {
            var list = new List<(Material, Material)>();
            EnsureFolder(TexFolder + "/Gray");
            foreach (var m in MaterialsOf(roots).Where(IsCutout))
            {
                var tex = m.GetTexture("_BaseMap") as Texture2D; if (tex == null) continue;
                var px = LookTestP4Builder.ReadPixels(tex);
                for (int i = 0; i < px.Length; i++) px[i] = new Color32(255, 255, 255, px[i].a);
                string tp = $"{TexFolder}/Gray/s4g_{tex.name}.png";
                WritePng(px, tex.width, tex.height, tp, tex);
                string mp = $"{MatFolder}/M_S4G_{m.name}.mat";
                var g = AssetDatabase.LoadAssetAtPath<Material>(mp);
                if (g == null) { g = new Material(m); AssetDatabase.CreateAsset(g, mp); } else g.CopyPropertiesFromMaterial(m);
                g.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(tp)); g.SetColor("_BaseColor", new Color(0.62f, 0.62f, 0.62f));
                ClearExtras(g);
                EditorUtility.SetDirty(g);
                list.Add((m, g));
            }
            return list;
        }

        /// <summary>市松模様の確かめ：材質ごとに、元の絵と同じ画素数で、1マス8ドットの市松模様の絵（切り抜きは元の透明度を残す）。</summary>
        public const int CheckerCell = 8;
        static List<(Material src, Material chk)> Checkers(IEnumerable<GameObject> roots)
        {
            var list = new List<(Material, Material)>();
            EnsureFolder(TexFolder + "/Checker");
            foreach (var m in MaterialsOf(roots))
            {
                if (!m.HasProperty("_BaseMap")) continue;
                var tex = m.GetTexture("_BaseMap") as Texture2D; if (tex == null) continue;
                string tp = $"{TexFolder}/Checker/s4k_{tex.name}.png";
                if (AssetDatabase.LoadAssetAtPath<Texture2D>(tp) == null)
                {
                    var src = LookTestP4Builder.ReadPixels(tex);
                    var px = new Color32[tex.width * tex.height];
                    for (int y = 0; y < tex.height; y++)
                        for (int x = 0; x < tex.width; x++)
                        {
                            bool odd = ((x / CheckerCell) + (y / CheckerCell)) % 2 == 1;
                            byte a = src.Length == px.Length ? src[y * tex.width + x].a : (byte)255;
                            px[y * tex.width + x] = odd ? new Color32(70, 70, 76, a) : new Color32(232, 228, 214, a);
                        }
                    WritePng(px, tex.width, tex.height, tp, tex);
                }
                string mp = $"{MatFolder}/M_S4K_{m.name}.mat";
                var c = AssetDatabase.LoadAssetAtPath<Material>(mp);
                if (c == null) { c = new Material(m); AssetDatabase.CreateAsset(c, mp); } else c.CopyPropertiesFromMaterial(m);
                c.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(tp)); c.SetColor("_BaseColor", Color.white);
                ClearExtras(c);
                EditorUtility.SetDirty(c);
                list.Add((m, c));
            }
            return list;
        }

        static void ClearExtras(Material m)
        {
            if (m.HasProperty("_BumpMap")) m.SetTexture("_BumpMap", null);
            m.DisableKeyword("_NORMALMAP");
            if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", Color.black);
            m.DisableKeyword("_EMISSION"); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
        }

        /// <summary>画素（左下から）を PNG に書き、読み込みの設定（繰り返しの有無）を元の絵にそろえる。</summary>
        public static void WritePng(Color32[] px, int w, int h, string path, Texture2D like = null)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false); t.SetPixels32(px); t.Apply();
            File.WriteAllBytes(path, t.EncodeToPNG()); Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            if (like != null)
            {
                var si = AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(like)) as TextureImporter;
                var di = AssetImporter.GetAtPath(path) as TextureImporter;
                if (si != null && di != null && (di.wrapMode != si.wrapMode || di.filterMode != si.filterMode))
                { di.wrapMode = si.wrapMode; di.filterMode = si.filterMode; di.SaveAndReimport(); }
            }
        }
    }
}
