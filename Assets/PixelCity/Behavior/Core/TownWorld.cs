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
        }

        public static Built Build(TownSpec spec)
        {
            var built = new Built { Spec = spec, World = new World() };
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
        public static Simulation CreateSimulation(Built town, SimulationSettings settings, int count, List<ResidentInfo> infos = null)
        {
            var sim = new Simulation(town.World, settings);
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
                infos?.Add(new ResidentInfo { Resident = r, Sprite = SpriteFor(work, setup) });
            }
            return sim;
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
