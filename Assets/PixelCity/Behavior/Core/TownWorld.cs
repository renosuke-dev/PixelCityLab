using System;
using System.Collections.Generic;
using System.Linq;

namespace PixelCity.Behavior
{
    /// <summary>
    /// B-2 の街（2026-12-08 まとめ作業 塊F）：TownSpec から、歩道の網と建物を作り、住民を置く。Unity に依存しない。
    /// 歩道の網：道路ごとに両側の歩道の中心線（道路の中心から ±1.3125）。交差点の4つの角に点を置き、角どうしを横断歩道でつなぐ
    /// （横断歩道は、交差点の4つの口に1本ずつ）。歩道はマップの端（0〜幅、0〜奥行き）まで。建物の入口は、いちばん近い歩道の線へ、まっすぐの通路でつなぐ。
    /// 歩行者の移動の方式は B-1 と同じ自前の経路探索（WalkGraph の A*）。
    /// </summary>
    public static class TownWorld
    {
        public const double SidewalkOffset = 1.3125;
        public const double RoadHalf = 1.0, RoadBandHalf = 1.5625;

        /// <summary>横断歩道の線（網の点の番号の組）。車が人を待つ判定に使う。</summary>
        public sealed class Built
        {
            public World World;
            public TownSpec Spec;
            public readonly List<(int a, int b)> Crosswalks = new List<(int a, int b)>();
            public readonly List<Place> Homes = new List<Place>(), Workplaces = new List<Place>(), Restaurants = new List<Place>();
            /// <summary>街の暮らしの追加（2026-12-08 塊E）をしたか。</summary>
            public bool TownLife;
            /// <summary>バス停の位置（歩道の上。Traffic のバスが止まる所）。</summary>
            public readonly List<Vec2> BusStopPositions = new List<Vec2>();
        }

        // ---- 2026-12-08 重さの対策と作り込みの見本 塊E ----

        /// <summary>
        /// 休みの曜日（仮に決めた。報告の「自分で決めたこと」）：工場・倉庫は土・日、カフェは火、パン屋は水、花屋は月、本屋は木、大きな店は休みなし。
        /// 曜日の番号は 0＝月 … 6＝日。
        /// </summary>
        public static int[] ClosedDays(string prefab)
        {
            switch (prefab)
            {
                case "Factory01": case "Warehouse02": return new[] { 5, 6 };
                case "Cafe01": return new[] { 1 };
                case "Shop02a": return new[] { 2 };
                case "Shop02b": return new[] { 0 };
                case "Shop03": return new[] { 3 };
                default: return new int[0];
            }
        }

        /// <summary>買い物ができる建物（大きな店、パン屋、花屋、本屋）。</summary>
        public static bool IsShop(string prefab) => prefab == "Shop04" || prefab == "Shop02a" || prefab == "Shop02b" || prefab == "Shop03";

        /// <summary>
        /// バス停（6つ）。バスは「街の大回り」（道路 S・C・N・A。左回り）を走り、乗り口のある左の側（周回の内側の歩道）に止まる。
        /// 位置は歩道の中心線の上。outward は道路の向き（待つ人が向く向き）。交差点の横断歩道にかからない所。
        /// </summary>
        public static List<(string name, Vec2 pos, Vec2 outward)> BusStopSpots(TownSpec spec)
        {
            double A = spec.RoadX[0], C = spec.RoadX[2], S = spec.RoadZ[0], N = spec.RoadZ[2], o = SidewalkOffset;
            return new List<(string, Vec2, Vec2)>
            {
                ("バス停1（道路 S・本屋の前）", new Vec2(10.6, S + o), new Vec2(0, -1)),
                ("バス停2（道路 S・店の通り）", new Vec2(19.3, S + o), new Vec2(0, -1)),
                ("バス停3（道路 C・工場の前）", new Vec2(C - o, 10.25), new Vec2(1, 0)),
                ("バス停4（道路 N・北の住宅の東）", new Vec2(19.3, N - o), new Vec2(0, 1)),
                ("バス停5（道路 N・北の住宅の西）", new Vec2(9.75, N - o), new Vec2(0, 1)),
                ("バス停6（道路 A・西の住宅）", new Vec2(A + o, 20.0), new Vec2(-1, 0)),
            };
        }

        public static Built Build(TownSpec spec) => Build(spec, false);

        /// <summary>
        /// 2026-12-08 塊E：格子でない街（定義に歩く網がある街）。網の点と線、建物の入口・席・バス停の点は、定義のとおり（エディタが道路の形から作った）。
        /// 建物・席・バス停の扱い（休みの曜日、買い物、席の種類）は、格子の街と同じ。
        /// </summary>
        static Built BuildNetwork(TownSpec spec, bool townLife)
        {
            var built = new Built { Spec = spec, World = new World(), TownLife = townLife };
            var w = built.World; var g = w.Graph;
            foreach (var p in spec.WalkNodes) g.AddNode(p);
            foreach (var e in spec.WalkEdges) { g.Connect(e.a, e.b); if (e.cross) built.Crosswalks.Add((e.a, e.b)); }
            for (int i = 0; i < spec.Places.Count; i++)
            {
                var ps = spec.Places[i];
                var place = new Place
                {
                    Name = ps.Name, Kind = ps.Kind, Center = ps.Center, Size = ps.Size, Height = ps.Height,
                    Door = ps.Door, Outward = ps.Outward, Hours = TownSpec.ParseHours(ps.Hours),
                };
                if (townLife)
                {
                    var closed = ClosedDays(ps.Prefab);
                    if (closed.Length > 0) (place.Hours ?? (place.Hours = new OpeningHours().Add(0, 0, 24, 0))).ClosedOn(closed);
                    place.Shop = IsShop(ps.Prefab);
                }
                place.DoorNode = spec.PlaceNodes[i];
                w.AddPlace(place);
                if (ps.Kind == PlaceKind.Home) built.Homes.Add(place);
                else if (ps.Kind == PlaceKind.Work) built.Workplaces.Add(place);
                else built.Restaurants.Add(place);
            }
            w.Restaurant = built.Restaurants.FirstOrDefault();
            if (townLife)
            {
                w.Restaurants.AddRange(built.Restaurants);
                foreach (var p in w.Places) if (p.Shop) w.Shops.Add(p);
                for (int i = 0; i < spec.Spots.Count; i++)
                {
                    var s = spec.Spots[i];
                    var hours = string.IsNullOrEmpty(s.HoursOf) ? null : w.Places.FirstOrDefault(p => p.Name.StartsWith(s.HoursOf));
                    var place = new Place
                    {
                        Name = s.Name, Kind = s.Kind == "park" ? PlaceKind.Park : PlaceKind.Seat, Center = s.Position, Size = new Vec2(0.4, 0.4), Height = 0,
                        Door = s.Position, Outward = s.Facing, Hours = hours?.Hours, Seats = s.Seats, SeatSpacing = s.Spacing,
                        Sitting = s.Kind != "park", FaceCenter = s.Kind == "cafe", Elevation = s.Elevation,
                    };
                    place.DoorNode = s.Elevation > 0 && hours != null ? hours.DoorNode : spec.SpotNodes[i];
                    w.AddPlace(place);
                    if (s.Kind == "cafe") w.CafeSeats.Add(place);
                    else w.Parks.Add(place);
                    if (s.Kind != "park" && !s.Name.Contains("公園の小道")) w.MeetSpots.Add(place);
                }
                foreach (var (name, pos, outward, node) in spec.BusStops)
                {
                    var stop = new Place { Name = name, Kind = PlaceKind.BusStop, Center = pos, Size = new Vec2(0.5, 0.3), Door = pos, Outward = outward, Seats = 4, SeatSpacing = 0.2, DoorNode = node };
                    w.AddPlace(stop);
                    w.BusStops.Add(stop);
                    built.BusStopPositions.Add(pos);
                }
            }
            return built;
        }

        /// <summary>townLife（2026-12-08 塊E）：休みの曜日、買い物の店、席（spot）とバス停の場所を足す。false なら前と同じ。</summary>
        public static Built Build(TownSpec spec, bool townLife)
        {
            if (spec.HasNetwork) return BuildNetwork(spec, townLife); // 2026-12-08 塊E：格子でない街
            var built = new Built { Spec = spec, World = new World(), TownLife = townLife };
            var w = built.World; var g = w.Graph;
            double o = SidewalkOffset;
            // 線ごとに、線の上の点（位置と番号）を集め、最後に並べてつなぐ
            var hLines = new Dictionary<double, List<(double s, int node)>>(); // 東西の歩道（z）：点の x
            var vLines = new Dictionary<double, List<(double s, int node)>>(); // 南北の歩道（x）：点の z
            var nodeAt = new Dictionary<(long, long), int>();
            long K(double v) => (long)Math.Round(v * 10000);
            int Node(double x, double z)
            {
                var key = (K(x), K(z));
                if (nodeAt.TryGetValue(key, out int n)) return n;
                n = g.AddNode(new Vec2(x, z)); nodeAt[key] = n; return n;
            }
            void OnH(double z, double x, int n) { if (!hLines.TryGetValue(z, out var l)) hLines[z] = l = new List<(double, int)>(); l.Add((x, n)); }
            void OnV(double x, double z, int n) { if (!vLines.TryGetValue(x, out var l)) vLines[x] = l = new List<(double, int)>(); l.Add((z, n)); }

            // 交差点の角
            foreach (var cx in spec.RoadX)
                foreach (var cz in spec.RoadZ)
                    foreach (var sx in new[] { -1, 1 })
                        foreach (var sz in new[] { -1, 1 })
                        {
                            double x = cx + sx * o, z = cz + sz * o;
                            int n = Node(x, z);
                            OnH(z, x, n); OnV(x, z, n);
                        }
            // 歩道の端（マップの端）
            foreach (var cz in spec.RoadZ)
                foreach (var sz in new[] { -1, 1 })
                {
                    double z = cz + sz * o;
                    OnH(z, 0, Node(0, z)); OnH(z, spec.Width, Node(spec.Width, z));
                }
            foreach (var cx in spec.RoadX)
                foreach (var sx in new[] { -1, 1 })
                {
                    double x = cx + sx * o;
                    OnV(x, 0, Node(x, 0)); OnV(x, spec.Depth, Node(x, spec.Depth));
                }

            // 建物と入口
            foreach (var ps in spec.Places)
            {
                var place = new Place
                {
                    Name = ps.Name, Kind = ps.Kind, Center = ps.Center, Size = ps.Size, Height = ps.Height,
                    Door = ps.Door, Outward = ps.Outward, Hours = TownSpec.ParseHours(ps.Hours),
                };
                if (townLife)
                {
                    var closed = ClosedDays(ps.Prefab);
                    if (closed.Length > 0) (place.Hours ?? (place.Hours = new OpeningHours().Add(0, 0, 24, 0))).ClosedOn(closed);
                    place.Shop = IsShop(ps.Prefab);
                }
                // いちばん近い歩道の線（入口の外向きの側）へ、まっすぐの通路
                double bestD = double.MaxValue; double lineV = 0; bool horizontal = true;
                foreach (var cz in spec.RoadZ) foreach (var sz in new[] { -1, 1 })
                {
                    double z = cz + sz * o, d = Math.Abs(z - ps.Door.Z);
                    if (ps.Outward.Z * (z - ps.Door.Z) >= -1e-6 && Math.Abs(ps.Outward.Z) > 0.5 && d < bestD && ps.Door.X > 0 - 0.5 && ps.Door.X < spec.Width + 0.5) { bestD = d; lineV = z; horizontal = true; }
                }
                foreach (var cx in spec.RoadX) foreach (var sx in new[] { -1, 1 })
                {
                    double x = cx + sx * o, d = Math.Abs(x - ps.Door.X);
                    if (ps.Outward.X * (x - ps.Door.X) >= -1e-6 && Math.Abs(ps.Outward.X) > 0.5 && d < bestD) { bestD = d; lineV = x; horizontal = false; }
                }
                // 網の入口の点は、入口の前の席の並び（Place.SlotPosition：入口から外へ 0.22）の上に置く（入口まで行ってから席へ戻る往復をなくす）
                int door = g.AddNode(ps.Door + ps.Outward * 0.22);
                int attach = horizontal ? Node(ps.Door.X, lineV) : Node(lineV, ps.Door.Z);
                if (horizontal) OnH(lineV, ps.Door.X, attach); else OnV(lineV, ps.Door.Z, attach);
                g.Connect(door, attach);
                place.DoorNode = door;
                w.AddPlace(place);
                if (ps.Kind == PlaceKind.Home) built.Homes.Add(place);
                else if (ps.Kind == PlaceKind.Work) built.Workplaces.Add(place);
                else built.Restaurants.Add(place);
            }
            w.Restaurant = built.Restaurants.FirstOrDefault();
            if (townLife)
            {
                w.Restaurants.AddRange(built.Restaurants);
                foreach (var p in w.Places) if (p.Shop) w.Shops.Add(p);
                // 席（ベンチ、カフェの席、公園の小道）とバス停：いちばん近い歩道の線へ、まっすぐの通路でつなぐ（屋上の席はカフェの入口から）
                foreach (var s in spec.Spots)
                {
                    var hours = string.IsNullOrEmpty(s.HoursOf) ? null : w.Places.FirstOrDefault(p => p.Name.StartsWith(s.HoursOf));
                    var place = new Place
                    {
                        Name = s.Name, Kind = s.Kind == "park" ? PlaceKind.Park : PlaceKind.Seat, Center = s.Position, Size = new Vec2(0.4, 0.4), Height = 0,
                        Door = s.Position, Outward = s.Facing, Hours = hours?.Hours, Seats = s.Seats, SeatSpacing = s.Spacing,
                        Sitting = s.Kind != "park", FaceCenter = s.Kind == "cafe", Elevation = s.Elevation,
                    };
                    place.DoorNode = s.Elevation > 0 && hours != null ? hours.DoorNode : AttachSpot(spec, g, s.Position + s.Facing * (s.Kind == "cafe" ? 0 : 0.25), OnH, OnV, Node);
                    w.AddPlace(place);
                    if (s.Kind == "cafe") w.CafeSeats.Add(place);
                    else w.Parks.Add(place);
                    if (s.Kind != "park" && !s.Name.Contains("公園の小道")) w.MeetSpots.Add(place);
                }
                foreach (var (name, pos, outward) in BusStopSpots(spec))
                {
                    var stop = new Place { Name = name, Kind = PlaceKind.BusStop, Center = pos, Size = new Vec2(0.5, 0.3), Door = pos, Outward = outward, Seats = 4, SeatSpacing = 0.2 };
                    stop.DoorNode = AttachSpot(spec, g, pos, OnH, OnV, Node);
                    w.AddPlace(stop);
                    w.BusStops.Add(stop);
                    built.BusStopPositions.Add(pos);
                }
                // 公園のベンチは Parks に入れたが、テラスの席は CafeSeats だけ。広場のベンチは Parks（公園で過ごす）にも使う
            }

            // 線の上の点を並べてつなぐ。交差点の中（道路の帯の中）を横切る区間は横断歩道
            foreach (var kv in hLines)
            {
                var pts = kv.Value.Distinct().OrderBy(t => t.s).ToList();
                for (int i = 0; i + 1 < pts.Count; i++)
                {
                    if (pts[i].node == pts[i + 1].node) continue;
                    g.Connect(pts[i].node, pts[i + 1].node);
                    double mid = (pts[i].s + pts[i + 1].s) * 0.5;
                    if (spec.RoadX.Any(cx => Math.Abs(mid - cx) < RoadBandHalf - 0.2)) built.Crosswalks.Add((pts[i].node, pts[i + 1].node));
                }
            }
            foreach (var kv in vLines)
            {
                var pts = kv.Value.Distinct().OrderBy(t => t.s).ToList();
                for (int i = 0; i + 1 < pts.Count; i++)
                {
                    if (pts[i].node == pts[i + 1].node) continue;
                    g.Connect(pts[i].node, pts[i + 1].node);
                    double mid = (pts[i].s + pts[i + 1].s) * 0.5;
                    if (spec.RoadZ.Any(cz => Math.Abs(mid - cz) < RoadBandHalf - 0.2)) built.Crosswalks.Add((pts[i].node, pts[i + 1].node));
                }
            }
            return built;
        }

        /// <summary>席・バス停を、いちばん近い歩道の線へつなぐ（向きは問わない）。網の点の番号を返す。</summary>
        static int AttachSpot(TownSpec spec, WalkGraph g, Vec2 at, Action<double, double, int> onH, Action<double, double, int> onV, Func<double, double, int> node)
        {
            double o = SidewalkOffset, bestD = double.MaxValue, lineV = 0; bool horizontal = true;
            foreach (var cz in spec.RoadZ) foreach (var sz in new[] { -1, 1 })
            {
                double z = cz + sz * o, d = Math.Abs(z - at.Z);
                if (d < bestD && at.X >= 0 && at.X <= spec.Width) { bestD = d; lineV = z; horizontal = true; }
            }
            foreach (var cx in spec.RoadX) foreach (var sx in new[] { -1, 1 })
            {
                double x = cx + sx * o, d = Math.Abs(x - at.X);
                if (d < bestD && at.Z >= 0 && at.Z <= spec.Depth) { bestD = d; lineV = x; horizontal = false; }
            }
            int door = g.AddNode(at);
            int attach = horizontal ? node(at.X, lineV) : node(lineV, at.Z);
            if (horizontal) onH(lineV, at.X, attach); else onV(lineV, at.Z, attach);
            if (attach != door) g.Connect(door, attach);
            return door;
        }

        static readonly string[] Surnames =
        {
            "青木", "井上", "上田", "江藤", "小野", "加藤", "木村", "工藤", "近藤", "斉藤", "清水", "鈴木", "瀬川", "曽根", "高橋",
            "千葉", "辻", "寺田", "中村", "西田", "野口", "原田", "平野", "藤田", "本田", "前田", "三浦", "村上", "森", "山本",
        };

        /// <summary>住民の割り当て（家、職場、外食の店、性格）。人数は count（30。重さの確認では100・300）。同じ種なら同じ割り当て。</summary>
        public sealed class ResidentInfo { public Resident Resident; public string Sprite; }

        /// <summary>
        /// シミュレーションを作る：1日目 0:00、全員が家で寝ている。家は定員の順に割り当て（定員を超えたら最初の家から重ねる）。
        /// 職場は、種から決めた順に回して割り当てる。外食の店は、家からの道のりがいちばん短い店。性格は種から（0.1〜0.9）。
        /// </summary>
        public static Simulation CreateSimulation(Built town, SimulationSettings settings, int count, List<ResidentInfo> infos = null, WeatherPlan weather = null)
        {
            settings.TownLife = town.TownLife;
            var sim = new Simulation(town.World, settings) { Weather = weather };
            var setup = new Rng(Rng.DeriveSeed(settings.Seed, 2000));
            var homes = new List<Place>();
            foreach (var h in town.Homes)
            {
                var spec = town.Spec.Places.First(p => p.Name == h.Name);
                for (int k = 0; k < Math.Max(1, spec.Capacity); k++) homes.Add(h);
            }
            // 家の順を混ぜる（同じ家の人が続けて並ばないように）
            for (int i = homes.Count - 1; i > 0; i--) { int j = setup.Range(0, i + 1); var t = homes[i]; homes[i] = homes[j]; homes[j] = t; }
            var works = town.Workplaces;
            for (int i = 0; i < count; i++)
            {
                var home = homes[i % homes.Count];
                var work = works[setup.Range(0, works.Count)];
                var traits = new Personality
                {
                    Diligence = setup.Range(0.1, 0.9), Sociability = setup.Range(0.1, 0.9), Stamina = setup.Range(0.1, 0.9),
                    Curiosity = setup.Range(0.1, 0.9), NightOwl = setup.Range(0.0, 0.7),
                };
                double hunger = setup.Range(25.0, 40.0), fatigue = setup.Range(45.0, 60.0);
                string name = Surnames[i % Surnames.Length] + (i >= Surnames.Length ? (i / Surnames.Length + 1).ToString() : "");
                var r = sim.AddResident(name, home, work, traits, hunger, fatigue, ActionKind.Sleep);
                // 外食の店：家から近い店（同じ近さなら種で）
                Place best = null; double bestLen = double.MaxValue;
                foreach (var rest in town.Restaurants)
                {
                    double len = town.World.Graph.PathLength(home.DoorNode, rest.DoorNode) + setup.Range(0.0, 2.0);
                    if (len < bestLen) { bestLen = len; best = rest; }
                }
                r.Restaurant = best;
                // 2026-12-08 塊E：子ども（8人に1人。働かない。平日の昼は学校＝家の中の扱い）
                if (town.TownLife && i % 8 == 3) { r.IsChild = true; r.Traits.Diligence = 0.5; }
                infos?.Add(new ResidentInfo { Resident = r, Sprite = r.IsChild ? "Person_Child_" + new[] { "A", "B", "C" }[setup.Range(0, 3)] : SpriteFor(work, setup) });
            }
            if (town.TownLife)
            {
                // 知り合いの組（大人のうち、種で並べて2人ずつ。6組）。会う予定は日ごとに決める
                var adults = sim.Residents.Where(r => !r.IsChild).ToList();
                var pairRng = new Rng(Rng.DeriveSeed(settings.Seed, 3000));
                for (int i = adults.Count - 1; i > 0; i--) { int j = pairRng.Range(0, i + 1); var t = adults[i]; adults[i] = adults[j]; adults[j] = t; }
                var pairs = new List<(Resident, Resident)>();
                for (int i = 0; i + 1 < adults.Count && pairs.Count < 6; i += 2)
                {
                    adults[i].Friends.Add(adults[i + 1]); adults[i + 1].Friends.Add(adults[i]);
                    pairs.Add((adults[i], adults[i + 1]));
                }
                sim.PlanDay = (s, day) => PlanMeetings(s, day, pairs);
            }
            return sim;
        }

        /// <summary>
        /// 会う予定（2026-12-08 塊E）：組ごとに、その日に会うかを種で決める（休みの日 60%、平日 25%）。
        /// 時刻：休みの日は 13:00〜16:00、平日は 18:30〜19:30（10分刻み）。場所：席（ベンチ・カフェの席）から種で。
        /// その時刻に開いていない席（カフェの営業時間の外・休みの日）と、雨の日の外の席は選ばない（雨なら、いつもの外食の店の前で会う）。
        /// </summary>
        public static void PlanMeetings(Simulation sim, int day, List<(Resident a, Resident b)> pairs)
        {
            var w = sim.World;
            for (int k = 0; k < pairs.Count; k++)
            {
                var (a, b) = pairs[k];
                a.Meet = null; b.Meet = null;
                var rng = new Rng(Rng.DeriveSeed(sim.Settings.Seed, 4000 + (ulong)(day * 100 + k)));
                long dayStart = GameTime.At(day, 0);
                bool holiday = GameTime.IsHoliday(dayStart);
                if (rng.NextDouble() >= (holiday ? 0.6 : 0.25)) continue;
                long time = holiday ? GameTime.At(day, 13) + rng.Range(0, 19) * 600 : GameTime.At(day, 18, 30) + rng.Range(0, 7) * 600;
                bool rain = sim.Weather != null && sim.Weather.At(time) == WeatherKind.Rain;
                var choices = w.MeetSpots.Where(p => !rain && (p.Hours == null || (p.Hours.IsOpen(time) && p.Hours.MinutesUntilClose(time) > 60))).ToList();
                Place place = choices.Count > 0 ? choices[rng.Range(0, choices.Count)] : (a.Restaurant ?? w.Restaurant);
                if (place == null) continue;
                a.Meet = new MeetPlan { Day = day, Time = time, Place = place, Partner = b };
                b.Meet = new MeetPlan { Day = day, Time = time, Place = place, Partner = a };
            }
        }

        /// <summary>人物の絵：工場・倉庫で働く人は作業着、ほかは男性・女性・年配の人（色違い3通り）。</summary>
        static string SpriteFor(Place work, Rng rng)
        {
            string color = new[] { "A", "B", "C" }[rng.Range(0, 3)];
            if (work.Name.StartsWith("F")) return "Person_Worker_" + color;
            return "Person_" + new[] { "Man", "Woman", "Elder", "Woman", "Man" }[rng.Range(0, 5)] + "_" + color;
        }
    }
}
