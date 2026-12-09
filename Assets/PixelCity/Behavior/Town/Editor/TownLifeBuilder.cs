using System.Collections.Generic;
using System.Linq;
using PixelCity.Behavior;
using PixelCity.EditorTools;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PixelCity.BehaviorEditor
{
    /// <summary>
    /// 実験B Phase B-2 のシーン（Scenes/TownLife.unity）と、街の定義（Behavior/Town/TownSpec_StandardTown.txt）を作る（2026-12-08 まとめ作業 塊F）。
    /// - 街の定義：32棟の標準の街（StandardTownLayout）の建物から、住宅（定員：アパート3人、ほか1人）、職場（工場・倉庫・花屋・本屋・大きな店）、
    ///   外食の店（カフェ・パン屋）と、その入口・営業時間を書き出す。道路と信号機の位置も。
    /// - シーン：StandardTown（静止の街）の複製から、止まった車と人物を外し、「街の暮らし」（TownLifeDriver・TownLifeOverlay・TownTimeOfDay）を置く。
    ///   信号機には TownSignalHead を付ける。StandardTown は変えない。
    /// メニュー「PixelCity > 実験B > 街の暮らしのシーンを作り直す」。
    /// </summary>
    public static class TownLifeBuilder
    {
        public const string ScenePath = "Assets/PixelCity/Scenes/TownLife_20261208.unity"; // 2026-12-09 塊D：前の標準の名前に移した
        public const string SpecPath = "Assets/PixelCity/Behavior/Town/TownSpec_StandardTown_20261208.txt";

        /// <summary>営業時間（2026-12-08 仮に決めた。E3：閉まっている時間がある店）。</summary>
        public static string Hours(string prefab)
        {
            if (prefab == "Cafe01") return "7:00-10:30,11:30-14:30,17:00-21:30";
            if (prefab == "Shop02a") return "7:00-12:00,15:00-19:00";
            if (prefab == "Shop02b") return "9:00-19:00";
            if (prefab == "Shop03") return "10:00-20:00";
            if (prefab == "Shop04") return "9:00-21:00";
            if (prefab == "Factory01") return "7:30-18:30";
            if (prefab == "Warehouse02") return "8:00-17:30";
            return "";
        }

        public static TownSpec ExportSpec()
        {
            var L = StandardTownBuilder.Town;
            var spec = new TownSpec { Width = L.Width, Depth = L.Depth };
            foreach (var x in L.RoadX) spec.RoadX.Add(x);
            foreach (var z in L.RoadZ) spec.RoadZ.Add(z);
            foreach (var s in L.Signals) spec.Signals.Add(new Vec2(s.x, s.y));
            var counts = new Dictionary<string, int>();
            foreach (var l in L.Lots())
            {
                string code = l.label.Split(' ')[0];
                counts[code] = counts.TryGetValue(code, out int n) ? n + 1 : 1;
                string block = BlockName(l.block);
                var fp = l.fp;
                Vec2 door, outward; PlaceKind kind; int cap = 0;
                if (l.house)
                {
                    float zf = l.face == 'S' ? fp.yMin : fp.yMax;
                    outward = new Vec2(0, l.face == 'S' ? -1 : 1);
                    door = new Vec2(l.door, zf + (float)outward.Z * 0.05f);
                    kind = PlaceKind.Home; cap = l.prefab.StartsWith("Apartment") ? 3 : 1;
                }
                else
                {
                    // 店・工場：表の面の中央（工場と S4 は西、ほかは南か北）。カフェはテラスの上
                    if (Mathf.Abs(l.yaw - 90f) < 1f) { outward = new Vec2(-1, 0); door = new Vec2(fp.xMin + 0.05f, fp.center.y); }
                    else if (Mathf.Abs(l.yaw) < 1f) { outward = new Vec2(0, -1); door = new Vec2(l.prefab == "Cafe01" ? l.pos.x - 0.3f : fp.center.x, fp.yMin + (l.prefab == "Cafe01" ? 0.28f : 0.05f)); }
                    else { outward = new Vec2(0, 1); door = new Vec2(fp.center.x, fp.yMax - 0.05f); }
                    kind = l.prefab == "Cafe01" || l.prefab == "Shop02a" ? PlaceKind.Restaurant : PlaceKind.Work;
                }
                spec.Places.Add(new TownSpec.PlaceSpec
                {
                    Name = $"{code} {ShortName(l.prefab)}（{block}）", Kind = kind, Capacity = cap,
                    Center = new Vec2(fp.center.x, fp.center.y), Size = new Vec2(fp.width, fp.height), Height = 1.7,
                    Door = door, Outward = outward, Hours = Hours(l.prefab), Prefab = l.prefab,
                });
            }
            AddSpots(spec, L);
            return spec;
        }

        /// <summary>
        /// 行き先の席（2026-12-08 重さの対策と作り込みの見本 塊E）：配置の設備のベンチ（公園2、広場1）、カフェのテラスのテーブル2、
        /// カフェの屋上のテーブル3（カフェの Prefab の中の付属のテーブル）、公園の小道（立って過ごす所）。
        /// 座った人の向き：ベンチは背もたれの反対（Prefab の −Z）、テーブルは椅子が並ぶ向き（Prefab の X。座った人はテーブルを向く）。
        /// </summary>
        static void AddSpots(TownSpec spec, StandardTownLayout L)
        {
            Vec2 Dir(float yaw, Vector3 local) { var d = Quaternion.Euler(0f, yaw, 0f) * local; return new Vec2(d.x, d.z); }
            foreach (var p in L.Props())
            {
                if (p.prefab == "Bench01")
                    spec.Spots.Add(new TownSpec.SpotSpec { Name = "ベンチ（" + Inner(p.label) + "）", Kind = "bench", Position = new Vec2(p.position.x, p.position.z), Facing = Dir(p.yaw, Vector3.back), Seats = 2, Spacing = 0.09, HoursOf = "" });
                if (p.prefab == "CafeTableSet01")
                    spec.Spots.Add(new TownSpec.SpotSpec { Name = "カフェのテラスの席（" + Inner(p.label) + "）", Kind = "cafe", Position = new Vec2(p.position.x, p.position.z), Facing = Dir(p.yaw, Vector3.right), Seats = 2, Spacing = 0.234, HoursOf = "S1" });
            }
            // 屋上の席：カフェの Prefab の中の付属のテーブル
            var cafe = L.Buildings().First(b => b.prefab == "Cafe01");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/Cafe01.prefab");
            var rot = Quaternion.Euler(0f, cafe.yaw, 0f); int n = 0;
            foreach (Transform t in prefab.transform)
            {
                if (!t.name.Contains("CafeTableSet01")) continue;
                var w = cafe.position + rot * t.localPosition;
                spec.Spots.Add(new TownSpec.SpotSpec { Name = $"カフェの屋上の席{++n}", Kind = "cafe", Position = new Vec2(w.x, w.z), Elevation = w.y, Facing = Dir(cafe.yaw + t.localEulerAngles.y, Vector3.right), Seats = 2, Spacing = 0.234, HoursOf = "S1" });
            }
            spec.Spots.Add(new TownSpec.SpotSpec { Name = "公園の小道", Kind = "park", Position = new Vec2(8.95f, 2.45f), Facing = new Vec2(-1, 0), Seats = 3, Spacing = 0.3, HoursOf = "" });
        }

        static string Inner(string label) { int a = label.IndexOf('（'), b = label.LastIndexOf('）'); return a >= 0 && b > a ? label.Substring(a + 1, b - a - 1) : label; }

        public static string ShortName(string prefab)
        {
            if (prefab.StartsWith("House")) return "住宅";
            if (prefab.StartsWith("Apartment")) return "アパート";
            if (prefab == "Cafe01") return "カフェ";
            if (prefab == "Shop02a") return "パン屋";
            if (prefab == "Shop02b") return "花屋";
            if (prefab == "Shop03") return "本屋";
            if (prefab == "Shop04") return "大きな店";
            if (prefab == "Factory01") return "工場";
            if (prefab == "Warehouse02") return "倉庫";
            return prefab;
        }

        static string BlockName(Rect b)
        {
            for (int c = 0; c < 4; c++) for (int r = 0; r < 4; r++) if (StandardTownLayout.Block(c, r) == b) return $"C{c + 1}R{r + 1}";
            return "?";
        }

        [MenuItem("PixelCity/前の標準（2026-12-08）/街の暮らしのシーンを作り直す")]
        public static void Menu() => Debug.Log("[PixelCity] " + Rebuild());

        public static string Rebuild()
        {
            var log = new List<string>();
            var spec = ExportSpec();
            System.IO.File.WriteAllText(SpecPath, spec.ToText(), new System.Text.UTF8Encoding(false));
            AssetDatabase.ImportAsset(SpecPath);
            log.Add($"街の定義：建物 {spec.Places.Count}（住宅 {spec.Places.Count(p => p.Kind == PlaceKind.Home)}、職場 {spec.Places.Count(p => p.Kind == PlaceKind.Work)}、外食の店 {spec.Places.Count(p => p.Kind == PlaceKind.Restaurant)}）");
            var yellowOn = EnsureYellowOn();

            TownLabBuilder.CopySceneKeepGuid(StandardTownBuilder.ScenePath, ScenePath);
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            foreach (var go in scene.GetRootGameObjects().Where(g => g.name == "人物" || g.name == "車" || g.name == "街の暮らし").ToList()) Object.DestroyImmediate(go);
            // 2026-12-08 塊E：バス停を、バスの経路（街の大回り）の6つに置き直す（今ある2つは外す。形は同じ BusStop01）
            var setsu = scene.GetRootGameObjects().First(g => g.name == "設備");
            foreach (var t in setsu.GetComponentsInChildren<Transform>(true).Where(t => t != null && t.name.StartsWith("バス停")).Select(t => t.gameObject).ToList()) Object.DestroyImmediate(t);
            var busStopPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/BusStop01.prefab");
            foreach (var (name, pos, outward) in TownWorld.BusStopSpots(spec))
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(busStopPrefab, setsu.transform);
                float yaw = outward.Z < -0.5 ? 0f : outward.Z > 0.5 ? 180f : outward.X > 0.5 ? -90f : 90f; // 道路の側へ向ける（今ある2つと同じ向きの決め方）
                go.transform.SetPositionAndRotation(new Vector3((float)pos.X, 0f, (float)pos.Z), Quaternion.Euler(0f, yaw, 0f));
                go.name = name;
            }
            var root = new GameObject("街の暮らし");
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, scene);
            var driver = root.AddComponent<TownLifeDriver>();
            driver.townSpec = AssetDatabase.LoadAssetAtPath<TextAsset>(SpecPath);
            foreach (var name in new[] { "Man", "Woman", "Elder", "Worker", "Child" })
                foreach (var v in new[] { "A", "B", "C" })
                    driver.personPrefabs.Add(AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/Person_{name}_{v}.prefab"));
            foreach (var c in VehicleBuilder.Catalog) driver.carPrefabs.Add(AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/{c.name}.prefab"));
            driver.sitWoman = AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/Person_SitWoman.prefab");
            driver.sitMan = AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/Person_SitMan.prefab");
            root.AddComponent<TownRain>().driver = driver; // 2026-12-08 塊E：雨の粒
            var overlay = root.AddComponent<TownLifeOverlay>();
            overlay.targetCamera = SceneShot.MainCamera();
            var tod = root.AddComponent<TownTimeOfDay>();
            tod.driver = driver; tod.sun = LightPresets.FindSun();
            tod.lampMaterial = AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/{StreetPropsBuilder.LampGlowMaterial}.mat");
            tod.windowLights = LightPresets.WindowLights();
            // 信号機
            var props = scene.GetRootGameObjects().First(g => g.name == "設備");
            var L = StandardTownBuilder.Town; int heads = 0;
            Material M(string n) => AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/{n}.mat");
            foreach (Transform t in props.transform)
            {
                if (!t.name.StartsWith("信号機（")) continue;
                string cross = t.name.Substring(4, 3); // 例 A×S
                float cx = L.RoadX["ABC".IndexOf(cross[0])], cz = L.RoadZ["SMN".IndexOf(cross[2])];
                var h = t.gameObject.AddComponent<TownSignalHead>();
                h.driver = driver; h.crossing = new Vector2(cx, cz); h.eastWest = t.name.Contains("東へ") || t.name.Contains("西へ");
                var baseMats = t.GetComponentInChildren<MeshRenderer>().sharedMaterials;
                Material[] Set(string g, Material y, string r) { var a = (Material[])baseMats.Clone(); a[1] = M(g); a[2] = y; a[3] = M(r); return a; }
                h.green = Set("M_LampGreenOn", M("M_LampYellowOff"), "M_LampRedOff");
                h.yellow = Set("M_LampGreenOff", yellowOn, "M_LampRedOff");
                h.red = Set("M_LampGreenOff", M("M_LampYellowOff"), "M_LampRedOn");
                heads++;
            }
            log.Add($"信号機の灯り：{heads}基");
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            log.Add("保存：" + ScenePath);
            return string.Join("\n", log);
        }

        [MenuItem("PixelCity/実験B/B-2 の行動の記録を書き出す")]
        public static void RecordMenu() => Debug.Log("[PixelCity] " + WriteRecord("Docs/B-2_行動の記録_20261208.md", 20261208));

        /// <summary>
        /// 行動の記録（F-5 ①）：同じ種で、ゲーム内の1日（1日目 0:00〜24:00）。住民30人のうち5人（性格と職場が違う人：外食好き、好奇心、夜型、勤勉、工場で働く人を順に選ぶ）の判断をすべて。
        /// 何時に、何を選び、きっかけは何で、理由（点数の内訳の大きい順に3つ）とほかの候補は何だったか。
        /// </summary>
        public static string WriteRecord(string path, ulong seed)
        {
            var spec = TownSpec.Parse(System.IO.File.ReadAllText(SpecPath));
            var t = new TownSimulation(spec, seed, 30, true);
            var rec = new BehaviorRecord(t.Sim, 1, t.Step);
            var res = t.Sim.Residents;
            var picks = new List<Resident>();
            void Pick(System.Func<Resident, double> key, string why) { var r = res.Where(x => !picks.Contains(x)).OrderByDescending(key).First(); picks.Add(r); }
            Pick(r => r.Traits.Sociability, "外食好き");
            Pick(r => r.Traits.Curiosity, "好奇心");
            Pick(r => r.Traits.NightOwl, "夜型");
            Pick(r => r.Traits.Diligence, "勤勉");
            Pick(r => r.Workplace.Name.StartsWith("F") ? 1 - r.Id * 0.001 : -1, "工場");
            var sb = new System.Text.StringBuilder();
            sb.Append("# 実験B Phase B-2 行動の記録（2026-12-08）\n\n");
            sb.Append($"- 作成：Claude Code（メニュー「PixelCity > 実験B > B-2 の行動の記録を書き出す」で作り直せる。同じ種なら同じ内容）\n");
            sb.Append($"- 街：32棟の標準の街（`{SpecPath}`）。住民30人、車10台。乱数の種 {seed}。ゲーム内の1日目 0:00〜24:00。\n");
            sb.Append($"- 判断の数：{rec.Decisions.Count}（30人の合計）。同じ場所・同じ時刻で別の行動を選んだ場面（E2）：{rec.E2.Count}。店や職場が閉まっていて別の行動を選んだ場面（E3）：{rec.E3.Count}。\n");
            sb.Append("- 5人は、性格と職場が違う人を選んだ（外食好き・好奇心・夜型・勤勉がいちばん高い人と、工場で働く人）。\n");
            sb.Append("- 「理由」は、選んだ行動の点数の内訳のうち、大きい順に3つ。「ほかの候補」は、選べた候補の点数の高い順に2つと、選べなかった候補の理由。\n\n");
            foreach (var r in picks)
            {
                sb.Append($"## {r.Name}\n\n");
                sb.Append($"- 性格：{r.Traits.Describe()}\n- 家：{r.Home.Name}、職場：{r.Workplace.Name}（{r.Workplace.Hours}）、外食の店：{r.Restaurant?.Name}（{r.Restaurant?.Hours}）\n");
                var st = rec.Stats.FirstOrDefault(s => s.Resident == r.Name);
                if (st != null) sb.Append($"- 1日の時間の使い方（分）：{string.Join("、", st.MinutesByAction.OrderByDescending(k => k.Value).Select(k => t.Sim.GetAction(k.Key).Label + " " + k.Value.ToString("0")))}\n");
                sb.Append("\n| 時刻 | 選んだ行動 | きっかけ | 理由（大きい順） | ほかの候補 |\n| --- | --- | --- | --- | --- |\n");
                foreach (var d in rec.Decisions.Where(d => d.Resident == r))
                {
                    var others = d.Candidates.Where(c => c != d.Chosen && c.Available).OrderByDescending(c => c.Total).Take(2).Select(c => $"{c.Action.Label} {c.Total:0.00}")
                        .Concat(d.Candidates.Where(c => !c.Available).Select(c => $"{c.Action.Label}×{c.UnavailableReason}"));
                    string target = d.Chosen.Target != null ? "（" + d.Chosen.Target.Name + "）" : "";
                    sb.Append($"| {GameTime.Clock(d.Time)} | {d.Chosen.Action.Label}{target} {d.Chosen.Total:0.00} | {d.TriggerText} | {d.Chosen.TopTerms(3)} | {string.Join("、", others)} |\n");
                }
                sb.Append('\n');
            }
            System.IO.File.WriteAllText(path, sb.ToString(), new System.Text.UTF8Encoding(false));
            return $"行動の記録：{path}（判断 {rec.Decisions.Count}、E2 {rec.E2.Count}、E3 {rec.E3.Count}、5人：{string.Join("・", picks.Select(p => p.Name))}）";
        }

        // ---- 2026-12-08 重さの対策と作り込みの見本 塊E：1週間の記録と集計 ----

        [MenuItem("PixelCity/実験B/1週間の行動の記録を書き出す（街の暮らしの追加のあと）")]
        public static void WeekRecordMenu() => Debug.Log("[PixelCity] " + WriteWeekRecord("Docs/B-2_行動の記録_1週間_20261208.md", 20261208));

        /// <summary>動かした結果の数（記録と報告の集計に使う）。</summary>
        public sealed class RunStats
        {
            public int Days;
            public readonly Dictionary<string, int> ActionCounts = new Dictionary<string, int>();
            public readonly Dictionary<string, int> PlaceVisits = new Dictionary<string, int>();
            public int Destinations;
            public double WalkedPerResidentDay, RangePerResidentDay, PlacesPerResidentDay;
            public double BBoxAreaAll;
            /// <summary>時刻（時）ごとの、外にいる住民の数の平均（家と職場の中にいない人。バスに乗っている人は数えない）。</summary>
            public readonly double[] OutsideByHour = new double[24];
            public int BusChoices, BusBoardings;
        }

        /// <summary>種と人数と追加の有無で、days 日分を動かして数える（記録は残さない）。</summary>
        public static RunStats Measure(ulong seed, int residents, bool townLife, int days)
        {
            var spec = TownSpec.Parse(System.IO.File.ReadAllText(SpecPath));
            var t = new TownSimulation(spec, seed, residents, true, townLife);
            return Measure(t, days, null);
        }

        static RunStats Measure(TownSimulation t, int days, System.Action<TownSimulation> each)
        {
            var st = new RunStats { Days = days };
            var res = t.Sim.Residents; int n = res.Count;
            var minX = new double[n]; var maxX = new double[n]; var minZ = new double[n]; var maxZ = new double[n]; var far = new double[n];
            var placesByDay = new HashSet<(int, int, string)>();
            double allMinX = double.MaxValue, allMaxX = double.MinValue, allMinZ = double.MaxValue, allMaxZ = double.MinValue;
            double rangeSum = 0; int rangeN = 0;
            var outside = new double[24]; var outsideN = new int[24];
            int lastDay = 1;
            void ResetBox() { for (int i = 0; i < n; i++) { minX[i] = minZ[i] = double.MaxValue; maxX[i] = maxZ[i] = double.MinValue; far[i] = 0; } }
            void CloseDay() { for (int i = 0; i < n; i++) { rangeSum += far[i]; rangeN++; } }
            ResetBox();
            long end = t.Time + days * GameTime.SecondsPerDay;
            while (t.Time < end)
            {
                t.Step();
                each?.Invoke(t);
                int day = GameTime.Day(t.Time);
                if (day != lastDay) { CloseDay(); ResetBox(); lastDay = day; }
                for (int i = 0; i < n; i++)
                {
                    var r = res[i]; var p = r.Position;
                    if (r.Bus == BusPhase.Riding) continue;
                    far[i] = System.Math.Max(far[i], Vec2.Distance(p, r.Home.Door));
                    allMinX = System.Math.Min(allMinX, p.X); allMaxX = System.Math.Max(allMaxX, p.X); allMinZ = System.Math.Min(allMinZ, p.Z); allMaxZ = System.Math.Max(allMaxZ, p.Z);
                    if (!r.Traveling && r.At != null) placesByDay.Add((day, i, r.At.Name));
                }
                if (t.Time % 600 == 0)
                {
                    int h = (int)GameTime.HourOfDay(t.Time);
                    outside[h] += res.Count(r => r.Bus != BusPhase.Riding && (r.Traveling || (r.At != null && r.At.Kind != PlaceKind.Home && r.At.Kind != PlaceKind.Work) || (r.At == null && r.AtNode >= 0)));
                    outsideN[h]++;
                }
            }
            CloseDay();
            foreach (var d in t.Sim.Log.Where(d => d.Trigger != DecisionTrigger.Start))
            {
                string a = d.Chosen.Action.Label;
                st.ActionCounts[a] = st.ActionCounts.TryGetValue(a, out int c) ? c + 1 : 1;
                if (d.Chosen.Target != null) st.PlaceVisits[d.Chosen.Target.Name] = st.PlaceVisits.TryGetValue(d.Chosen.Target.Name, out int v) ? v + 1 : 1;
            }
            st.Destinations = st.PlaceVisits.Count;
            st.WalkedPerResidentDay = res.Sum(r => r.WalkedDistance) / n / days;
            st.RangePerResidentDay = rangeSum / System.Math.Max(1, rangeN);
            st.PlacesPerResidentDay = placesByDay.Count / (double)(n * days);
            st.BBoxAreaAll = (allMaxX - allMinX) * (allMaxZ - allMinZ);
            for (int h = 0; h < 24; h++) st.OutsideByHour[h] = outsideN[h] > 0 ? outside[h] / outsideN[h] : 0;
            st.BusChoices = t.Sim.BusChoices; st.BusBoardings = t.Bus?.Boardings ?? 0;
            return st;
        }

        /// <summary>
        /// 1週間の行動の記録（塊E-5 ①②）：同じ種で、ゲーム内の7日（1日目＝月曜）。住民30人のうち5人（外食好き・好奇心・夜型・勤勉がいちばん高い大人と、子ども1人）の判断をすべて。
        /// 集計：行動ごとの回数、場所ごとの訪れた回数、バス、晴れと雨の違い、足す前（1日分）との比較。
        /// </summary>
        public static string WriteWeekRecord(string path, ulong seed, string specPath = null, string townLabel = null) // 2026-12-08 塊E：街の定義を選べるようにした（T2 を直した街）
        {
            var spec = TownSpec.Parse(System.IO.File.ReadAllText(specPath ?? SpecPath));
            var t = new TownSimulation(spec, seed, 30, true, true);
            // 晴れと雨の違い：10分ごとに、その時の天気と、行動の種類を数える（9:00〜18:00）
            var byWeather = new Dictionary<WeatherKind, Dictionary<string, int>>(); var samplesByWeather = new Dictionary<WeatherKind, int>();
            var busDays = new List<(int choices, int boardings)>();
            var st = Measure(t, 7, tt =>
            {
                if (tt.Time % GameTime.SecondsPerDay == 0) busDays.Add((tt.Sim.BusChoices, tt.Bus.Boardings)); // 日の終わりの累計
                if (tt.Time % 600 != 0) return;
                double h = GameTime.HourOfDay(tt.Time); if (h < 9 || h >= 18) return;
                var w = tt.Weather.At(tt.Time);
                if (!byWeather.TryGetValue(w, out var dict)) byWeather[w] = dict = new Dictionary<string, int>();
                samplesByWeather[w] = (samplesByWeather.TryGetValue(w, out int s) ? s : 0) + tt.Sim.Residents.Count;
                foreach (var r in tt.Sim.Residents)
                {
                    string k = r.Bus == BusPhase.Riding ? "バスに乗っている" : r.Bus == BusPhase.Waiting ? "バスを待つ" : r.Traveling ? "移動中" : r.Action.Label;
                    dict[k] = dict.TryGetValue(k, out int c) ? c + 1 : 1;
                }
            });
            var before = Measure(seed, 30, false, 1);
            var after1 = Measure(seed, 30, true, 1);
            var res = t.Sim.Residents;
            var picks = new List<Resident>();
            void Pick(System.Func<Resident, double> key) { picks.Add(res.Where(x => !picks.Contains(x) && !x.IsChild).OrderByDescending(key).First()); }
            Pick(r => r.Traits.Sociability); Pick(r => r.Traits.Curiosity); Pick(r => r.Traits.NightOwl); Pick(r => r.Traits.Diligence);
            picks.Add(res.First(r => r.IsChild));
            var sb = new System.Text.StringBuilder();
            sb.Append("# 実験B Phase B-2 行動の記録 1週間（街の暮らしの追加のあと。2026-12-08）\n\n");
            sb.Append("- 作成：Claude Code（メニュー「PixelCity > 実験B > 1週間の行動の記録を書き出す（街の暮らしの追加のあと）」で作り直せる。同じ種なら同じ内容）\n");
            sb.Append($"- 街：{townLabel ?? "32棟の標準の街"}（`{specPath ?? SpecPath}`）。住民30人（うち子ども {res.Count(r => r.IsChild)}人）、車10台（バス停 {t.Town.World.BusStops.Count}つ）。乱数の種 {seed}。ゲーム内の1日目 0:00〜7日目 24:00（1日目＝月曜）。\n");
            sb.Append($"- 判断の数：{t.Sim.Log.Count}（30人・7日の合計）。\n\n");
            sb.Append("## 天気（種で決まる）\n\n| 日 | 曜日 | 天気 |\n| --- | --- | --- |\n");
            for (int d = 1; d <= 7; d++) sb.Append($"| {d}日目 | {GameTime.WeekdayNames[(d - 1) % 7]} | {t.Weather.ForDay(d)} |\n");
            sb.Append("\n## 集計\n\n### 行動ごとの回数（選んだ回数。7日・30人）\n\n| 行動 | 回数 |\n| --- | --- |\n");
            foreach (var kv in st.ActionCounts.OrderByDescending(k => k.Value)) sb.Append($"| {kv.Key} | {kv.Value} |\n");
            sb.Append("\n### 場所ごとの、行き先に選んだ回数（7日・30人）\n\n| 場所 | 回数 |\n| --- | --- |\n");
            foreach (var kv in st.PlaceVisits.OrderByDescending(k => k.Value)) sb.Append($"| {kv.Key} | {kv.Value} |\n");
            sb.Append($"\n### バス\n\n- 7日で、バスを選んだ {st.BusChoices}回、乗った {st.BusBoardings}回（25分待っても来なければ歩くので、選んだ数より少ない）。1人が乗った回数の最大 {res.Max(r => r.BusRides)}。\n");
            sb.Append("\n| 日 | 曜日 | バスを選んだ | 乗った |\n| --- | --- | --- | --- |\n");
            for (int d = 0; d < busDays.Count; d++)
            {
                var prev = d > 0 ? busDays[d - 1] : (0, 0);
                sb.Append($"| {d + 1}日目 | {GameTime.WeekdayNames[d % 7]} | {busDays[d].choices - prev.Item1} | {busDays[d].boardings - prev.Item2} |\n");
            }
            sb.Append($"\n- バスの1周の見積もり：約{t.Bus.LoopMinutes:0}分（ゲーム内）。歩く速さは1分に1.2マス。\n");
            sb.Append("\n### 晴れと雨の違い（9:00〜18:00、10分ごとに、住民がしていたことの割合）\n\n| していたこと | 晴れ | くもり | 雨 |\n| --- | --- | --- | --- |\n");
            var keys = byWeather.Values.SelectMany(d => d.Keys).Distinct().OrderBy(k => k).ToList();
            string P(WeatherKind w, string k) => byWeather.TryGetValue(w, out var d) && samplesByWeather.TryGetValue(w, out int n) && n > 0 ? ((d.TryGetValue(k, out int c) ? c : 0) * 100.0 / n).ToString("0.0") + "%" : "-";
            foreach (var k in keys) sb.Append($"| {k} | {P(WeatherKind.Sunny, k)} | {P(WeatherKind.Cloudy, k)} | {P(WeatherKind.Rain, k)} |\n");
            sb.Append($"\n（数えた住民×時刻：晴れ {(samplesByWeather.TryGetValue(WeatherKind.Sunny, out int a1) ? a1 : 0)}、くもり {(samplesByWeather.TryGetValue(WeatherKind.Cloudy, out int a2) ? a2 : 0)}、雨 {(samplesByWeather.TryGetValue(WeatherKind.Rain, out int a3) ? a3 : 0)}）\n");
            sb.Append("\n### 足す前（1日分）との比較（「行動範囲が狭い」に対して）\n\n| 項目 | 足す前（1日目） | 足したあと（1日目） | 足したあと（7日の平均） |\n| --- | --- | --- | --- |\n");
            sb.Append($"| 行き先に選ばれた場所の数（建物・席・バス停） | {before.Destinations} | {after1.Destinations} | {st.Destinations}（7日で） |\n");
            sb.Append($"| 行動の種類（選ばれた種類の数） | {before.ActionCounts.Count} | {after1.ActionCounts.Count} | {st.ActionCounts.Count} |\n");
            sb.Append($"| 1人1日に、行った場所の数 | {before.PlacesPerResidentDay:0.0} | {after1.PlacesPerResidentDay:0.0} | {st.PlacesPerResidentDay:0.0} |\n");
            sb.Append($"| 1人1日に、歩いた道のり（マス） | {before.WalkedPerResidentDay:0} | {after1.WalkedPerResidentDay:0} | {st.WalkedPerResidentDay:0} |\n");
            sb.Append($"| 1人1日に、家からいちばん遠く離れた距離（マス。平均） | {before.RangePerResidentDay:0.0} | {after1.RangePerResidentDay:0.0} | {st.RangePerResidentDay:0.0} |\n");
            sb.Append($"| 全員が歩いた範囲（外接の四角の広さ、マス²。街は 29.9×29.6） | {before.BBoxAreaAll:0} | {after1.BBoxAreaAll:0} | {st.BBoxAreaAll:0} |\n");
            sb.Append("\n### 時刻ごとの、外にいる住民の数（家と職場の中にいない人。7日の平均）\n\n| 時 | " + string.Join(" | ", Enumerable.Range(0, 24)) + " |\n|" + string.Concat(Enumerable.Repeat(" --- |", 25)) + "\n");
            sb.Append("| 足す前（1日目） | " + string.Join(" | ", before.OutsideByHour.Select(v => v.ToString("0"))) + " |\n");
            sb.Append("| 足したあと（7日） | " + string.Join(" | ", st.OutsideByHour.Select(v => v.ToString("0"))) + " |\n");
            sb.Append("\n## 5人の記録\n\n- 5人：外食好き・好奇心・夜型・勤勉がいちばん高い大人と、子ども1人。\n- 「理由」は、選んだ行動の点数の内訳のうち、大きい順に3つ。「ほかの候補」は、選べた候補の点数の高い順に2つと、選べなかった候補の理由（多いので3つまで）。\n\n");
            foreach (var r in picks)
            {
                sb.Append($"### {r.Name}{(r.IsChild ? "（子ども）" : "")}\n\n- 性格：{r.Traits.Describe()}\n- 家：{r.Home.Name}、職場：{(r.IsChild ? "（なし）" : r.Workplace.Name + "（" + r.Workplace.Hours + "）")}、いつもの外食の店：{r.Restaurant?.Name}\n");
                if (r.Friends.Count > 0) sb.Append($"- 知り合い：{string.Join("、", r.Friends.Select(f => f.Name))}\n");
                sb.Append($"- バスに乗った回数：{r.BusRides}\n\n| 日時 | 天気 | 選んだ行動 | きっかけ | 理由（大きい順） | ほかの候補 |\n| --- | --- | --- | --- | --- | --- |\n");
                foreach (var d in t.Sim.Log.Where(d => d.Resident == r))
                {
                    var others = d.Candidates.Where(c => c != d.Chosen && c.Available).OrderByDescending(c => c.Total).Take(2).Select(c => $"{c.Action.Label} {c.Total:0.00}")
                        .Concat(d.Candidates.Where(c => !c.Available).Take(3).Select(c => $"{c.Action.Label}×{c.UnavailableReason}"));
                    string target = d.Chosen.Target != null ? "（" + d.Chosen.Target.Name + "）" : "";
                    sb.Append($"| {GameTime.FormatWithWeekday(d.Time)} | {WeatherPlan.Name(t.Weather.At(d.Time))} | {d.Chosen.Action.Label}{target} {d.Chosen.Total:0.00} | {d.TriggerText} | {d.Chosen.TopTerms(3)} | {string.Join("、", others)} |\n");
                }
                sb.Append('\n');
            }
            System.IO.File.WriteAllText(path, sb.ToString(), new System.Text.UTF8Encoding(false));
            return $"1週間の記録：{path}（判断 {t.Sim.Log.Count}、行き先 {st.Destinations}、バスに乗った {st.BusBoardings}、5人：{string.Join("・", picks.Select(p => p.Name))}）";
        }

        /// <summary>信号の黄の点いた灯り（光って見える素材）。無ければ、青の点いた灯りを写して色を変える。</summary>
        public static Material EnsureYellowOn()
        {
            string path = $"{PixelAssetUtil.MaterialFolder}/M_LampYellowOn.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m != null) return m;
            var src = AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/M_LampGreenOn.mat");
            m = new Material(src) { name = "M_LampYellowOn" };
            m.SetColor("_BaseColor", new Color32(0xF0, 0xC4, 0x48, 0xFF));
            m.SetColor("_EmissionColor", new Color(1.3f, 0.95f, 0.2f));
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            AssetDatabase.CreateAsset(m, path);
            return m;
        }
    }
}
