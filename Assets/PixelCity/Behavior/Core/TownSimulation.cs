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

        public TownSimulation(TownSpec spec, ulong seed, int residents, bool keepLog)
        {
            Town = TownWorld.Build(spec);
            Sim = TownWorld.CreateSimulation(Town, new SimulationSettings { Seed = seed, KeepLog = keepLog, MinHungerToEat = 35 }, residents, Infos);
            Traffic = Traffic.CreateStandard(spec);
        }

        public long Time => Sim.Time;

        public void Step()
        {
            Sim.Step();
            _peds.Clear();
            foreach (var r in Sim.Residents) if (r.Traveling) _peds.Add(r.Position);
            Traffic.Step(Sim.Time, Sim.Settings.StepSeconds, _peds);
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
