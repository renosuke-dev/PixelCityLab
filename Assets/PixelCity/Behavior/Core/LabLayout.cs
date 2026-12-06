using System.Collections.Generic;

namespace PixelCity.Behavior
{
    /// <summary>
    /// B-1 の配置（住宅2棟、職場1棟、飲食店1棟、歩道、住民5人）。
    /// シーンの灰色の箱も、テストも、行動の記録も、この同じ定義から作る（画面と記録がずれないように）。
    ///
    /// 歩道は 6マス間隔の格子（x＝-6, 0, 6、z＝-6, 0, 6）。建物は格子の4つの区画に1棟ずつ置く。
    /// </summary>
    public static class LabLayout
    {
        public const double Grid = 6.0;
        public const double SidewalkWidth = 0.6;

        public sealed class ResidentSpec
        {
            public string Name;
            public int HomeIndex;
            public Personality Traits;
            public string Note;
        }

        /// <summary>住民5人。性格の違いが行動に出るように、値を散らしてある。</summary>
        public static readonly ResidentSpec[] Residents =
        {
            new ResidentSpec { Name = "青木", HomeIndex = 0, Note = "朝型の働き者。外食はあまりしない",
                Traits = new Personality { Diligence = 0.9, Sociability = 0.2, Stamina = 0.6, Curiosity = 0.2, NightOwl = 0.0 } },
            new ResidentSpec { Name = "井上", HomeIndex = 0, Note = "外食好き",
                Traits = new Personality { Diligence = 0.5, Sociability = 0.9, Stamina = 0.5, Curiosity = 0.5, NightOwl = 0.4 } },
            new ResidentSpec { Name = "上田", HomeIndex = 0, Note = "夜型で散歩好き。疲れやすい",
                Traits = new Personality { Diligence = 0.3, Sociability = 0.4, Stamina = 0.3, Curiosity = 0.9, NightOwl = 0.8 } },
            new ResidentSpec { Name = "江藤", HomeIndex = 1, Note = "体力があり、外食もする",
                Traits = new Personality { Diligence = 0.7, Sociability = 0.6, Stamina = 0.9, Curiosity = 0.4, NightOwl = 0.2 } },
            new ResidentSpec { Name = "小野", HomeIndex = 1, Note = "家で食べる派",
                Traits = new Personality { Diligence = 0.6, Sociability = 0.1, Stamina = 0.4, Curiosity = 0.3, NightOwl = 0.3 } },
        };

        public static World CreateWorld()
        {
            var w = new World();
            var g = w.Graph;
            var lines = new[] { -Grid, 0, Grid };

            // 格子の交差点
            var cross = new Dictionary<(int, int), int>();
            for (int ix = 0; ix < 3; ix++)
                for (int iz = 0; iz < 3; iz++)
                    cross[(ix, iz)] = g.AddNode(new Vec2(lines[ix], lines[iz]));

            // 交差点の間に中間の点を置く（入口をつなぐ場所と、散歩の行き先を増やすため）
            var mid = new Dictionary<(double, double), int>();
            void Link(int a, int b)
            {
                var pa = g[a];
                var pb = g[b];
                var m = Vec2.Lerp(pa, pb, 0.5);
                int n = g.AddNode(m);
                mid[(m.X, m.Z)] = n;
                g.Connect(a, n);
                g.Connect(n, b);
            }
            for (int ix = 0; ix < 3; ix++)
                for (int iz = 0; iz < 3; iz++)
                {
                    if (ix < 2) Link(cross[(ix, iz)], cross[(ix + 1, iz)]);
                    if (iz < 2) Link(cross[(ix, iz)], cross[(ix, iz + 1)]);
                }

            Place Building(string name, PlaceKind kind, double cx, double cz, double sx, double sz, double height,
                           Vec2 outward, (double, double) sidewalkPoint, OpeningHours hours)
            {
                var center = new Vec2(cx, cz);
                double half = outward.X != 0 ? sx * 0.5 : sz * 0.5;
                var door = center + outward * (half + 0.05);
                int doorNode = g.AddNode(door);
                g.Connect(doorNode, mid[sidewalkPoint]);
                return w.AddPlace(new Place
                {
                    Name = name,
                    Kind = kind,
                    Center = center,
                    Size = new Vec2(sx, sz),
                    Height = height,
                    Door = door,
                    DoorNode = doorNode,
                    Outward = outward,
                    Hours = hours,
                });
            }

            Building("住宅A", PlaceKind.Home, -3, 3, 3.6, 3.6, 1.6, new Vec2(0, -1), (-3, 0), null);
            Building("住宅B", PlaceKind.Home, -3, -3, 3.6, 3.6, 1.6, new Vec2(-1, 0), (-6, -3), null);
            Building("職場", PlaceKind.Work, 3, 3, 4.0, 3.6, 2.4, new Vec2(0, 1), (3, 6), new OpeningHours().Add(7, 30, 19, 0));
            w.Restaurant = Building("飲食店", PlaceKind.Restaurant, 3, -3, 3.2, 3.2, 1.4, new Vec2(-1, 0), (0, -3),
                new OpeningHours().Add(11, 0, 14, 0).Add(17, 0, 21, 0));
            return w;
        }

        public static Place Home(World w, int index) => w.Places[index];
        public static Place Workplace(World w) => w.Places[2];

        /// <summary>B-1 の標準の状態（1日目 0:00、全員が家で寝ている）を作る。空腹・疲労の初期値は種から決める。</summary>
        public static Simulation CreateSimulation(SimulationSettings settings)
        {
            var world = CreateWorld();
            var sim = new Simulation(world, settings);
            var setup = new Rng(Rng.DeriveSeed(settings.Seed, 1000));
            foreach (var spec in Residents)
            {
                double hunger = setup.Range(25.0, 40.0);
                double fatigue = setup.Range(45.0, 60.0);
                sim.AddResident(spec.Name, Home(world, spec.HomeIndex), Workplace(world), spec.Traits, hunger, fatigue, ActionKind.Sleep);
            }
            return sim;
        }

        public static Simulation CreateSimulation(ulong seed) =>
            CreateSimulation(new SimulationSettings { Seed = seed });
    }
}
