using System.Collections.Generic;
using System.Text;

namespace PixelCity.Behavior
{
    /// <summary>
    /// B-2 の街の動き（2026-12-08 まとめ作業 塊F）：住民（B-1 と同じ思考のコード）と車（Traffic）を、同じ決まった刻み（ゲーム内10秒）で進める。
    /// 住民を先に進め、その位置を使って車を進める（横断歩道で人を待つため）。同じ定義・同じ種・同じ人数なら、何度動かしても同じ結果（E6）。
    /// </summary>
    public sealed class TownSimulation
    {
        public readonly TownWorld.Built Town;
        public readonly Simulation Sim;
        public readonly Traffic Traffic;
        public readonly List<TownWorld.ResidentInfo> Infos = new List<TownWorld.ResidentInfo>();
        readonly List<Vec2> _peds = new List<Vec2>();

        /// <summary>天気（townLife のとき）。</summary>
        public readonly WeatherPlan Weather;
        /// <summary>バス（townLife のとき）。</summary>
        public readonly BusLine Bus;

        public TownSimulation(TownSpec spec, ulong seed, int residents, bool keepLog) : this(spec, seed, residents, keepLog, false) { }

        /// <summary>townLife（2026-12-08 重さの対策と作り込みの見本 塊E）：曜日・子ども・新しい行動・会う予定・天気・バスを足す。false なら前と同じ。</summary>
        public TownSimulation(TownSpec spec, ulong seed, int residents, bool keepLog, bool townLife)
        {
            Town = TownWorld.Build(spec, townLife);
            var settings = new SimulationSettings { Seed = seed, KeepLog = keepLog, MinHungerToEat = 35 };
            if (townLife) Weather = new WeatherPlan(Rng.DeriveSeed(seed, 9000));
            Sim = TownWorld.CreateSimulation(Town, settings, residents, Infos, Weather);
            Traffic = spec.Routes.Count > 0 ? Traffic.CreateFromSpec(spec, townLife ? Town.BusStopPositions : null) : Traffic.CreateStandard(spec, townLife ? Town.BusStopPositions : null); // 2026-12-08 塊E：格子でない街は定義の経路
            if (townLife)
            {
                Bus = new BusLine(Traffic, Town.World.BusStops);
                Sim.Bus = Bus;
            }
        }

        public long Time => Sim.Time;

        public void Step()
        {
            Sim.Step();
            _peds.Clear();
            foreach (var r in Sim.Residents) if (r.Traveling && r.Bus == BusPhase.None || r.Bus == BusPhase.ToStop) _peds.Add(r.Position);
            Traffic.Step(Sim.Time, Sim.Settings.StepSeconds, _peds);
            if (Bus != null)
            {
                // バス停に止まっている間に、乗る・降りる。乗っている人の位置は、バスの位置
                var bus = Bus.Car;
                if (bus.AtStop >= 0)
                    foreach (var r in Sim.Residents)
                    {
                        if (r.Bus == BusPhase.Riding && r.BusTo == bus.AtStop) Sim.Alight(r, bus.AtStop);
                        else if (r.Bus == BusPhase.Waiting && r.BusFrom == bus.AtStop) { Sim.Board(r); Bus.Boardings++; }
                    }
                foreach (var r in Sim.Residents) if (r.Bus == BusPhase.Riding) r.Position = bus.Position;
            }
        }

        public void RunUntil(long time) { while (Sim.Time < time) Step(); }

        /// <summary>今の状態の指紋（住民の行動・位置・空腹・疲労、車の位置・速さ）。同じなら同じ状態。</summary>
        public string Fingerprint()
        {
            var sb = new StringBuilder();
            sb.Append(Sim.Time).Append('|');
            foreach (var r in Sim.Residents)
                sb.Append(r.Action?.Kind).Append(',').Append(r.Position.X.ToString("R")).Append(',').Append(r.Position.Z.ToString("R")).Append(',')
                  .Append(r.Hunger.ToString("R")).Append(',').Append(r.Fatigue.ToString("R")).Append(';');
            foreach (var c in Traffic.Cars) sb.Append(c.S.ToString("R")).Append(',').Append(c.Speed.ToString("R")).Append(';');
            return sb.ToString();
        }
    }
}
