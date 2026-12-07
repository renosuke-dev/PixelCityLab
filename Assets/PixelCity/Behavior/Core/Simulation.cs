using System;
using System.Collections.Generic;

namespace PixelCity.Behavior
{
    /// <summary>街の動かない部分（歩道の網と建物）。</summary>
    public sealed class World
    {
        public readonly WalkGraph Graph = new WalkGraph();
        public readonly List<Place> Places = new List<Place>();
        public Place Restaurant;

        public Place AddPlace(Place place)
        {
            place.Id = Places.Count;
            Places.Add(place);
            return place;
        }
    }

    public sealed class SimulationSettings
    {
        public ulong Seed = 20261207;
        /// <summary>1回の Step で進めるゲーム内の秒。</summary>
        public long StepSeconds = 10;
        /// <summary>考える間隔（ゲーム内の秒）。等速（ゲーム内1分＝実時間1秒）で、1秒に1回になる。</summary>
        public long ThinkIntervalSeconds = 60;
        /// <summary>歩く速さ（1分あたりのマス）。</summary>
        public double WalkSpeed = 1.2;
        /// <summary>点数に足すゆらぎの幅（±）。同じ点数の住民が、そろって同じ動きをしないようにするため。</summary>
        public double Noise = 0.03;
        /// <summary>判断をすべて残すか（記録とテスト用。長く動かすときは false にして、各住民の最後の判断だけ持つ）。</summary>
        public bool KeepLog = true;
        /// <summary>この空腹より小さいときは、食事（家で食べる・外食）を選べない（B-2：35。B-1 は 0 で、前と同じ）。20 では、外食好きの住民が少しの空腹で外食し、すぐ満腹になって元の行動へ戻った。
        /// B-2 の街では、店で満腹になったあと、ほかの行動には歩く距離の分だけ点数が下がり、外食だけ下がらないので、満腹のまま外食を選び直し続けた（2026-12-08）。</summary>
        public double MinHungerToEat = 0;
    }

    /// <summary>
    /// 自律行動のシミュレーション。Unity に依存しない。Step を呼ぶたびに StepSeconds だけ進む。
    /// 同じ設定・同じ種なら、何度動かしても同じ結果になる（E6）。
    /// </summary>
    public sealed class Simulation
    {
        public readonly World World;
        public readonly SimulationSettings Settings;
        public readonly List<Resident> Residents = new List<Resident>();
        public readonly List<Decision> Log = new List<Decision>();
        public readonly ActionDef[] Actions;
        public long Time;

        /// <summary>判断のたびに呼ばれる。</summary>
        public event Action<Decision> Decided;

        /// <summary>考えた回数（続けると決めた分も含む）。</summary>
        public long ThinkCount;

        readonly DecisionContext _ctx = new DecisionContext();

        public Simulation(World world, SimulationSettings settings)
        {
            World = world;
            Settings = settings;
            Actions = new ActionDef[]
            {
                new SleepAction(),
                new EatHomeAction(),
                new EatOutAction(),
                new WorkAction(),
                new RestAction(),
                new StrollAction(),
            };
            _ctx.Sim = this;
        }

        public ActionDef GetAction(ActionKind kind)
        {
            foreach (var a in Actions)
                if (a.Kind == kind) return a;
            return null;
        }

        /// <summary>住民を、家で、指定の行動をしている状態で置く。考えるタイミングは住民ごとにずらす。</summary>
        public Resident AddResident(string name, Place home, Place workplace, Personality traits, double hunger, double fatigue, ActionKind initial)
        {
            var r = new Resident
            {
                Id = Residents.Count,
                Name = name,
                Home = home,
                Workplace = workplace,
                Traits = traits,
                Hunger = hunger,
                Fatigue = fatigue,
            };
            r.Rng = new Rng(Rng.DeriveSeed(Settings.Seed, (ulong)r.Id));
            r.At = home;
            r.Position = home.SlotPosition(r.Id);
            r.WorkDay = GameTime.Day(Time);
            Residents.Add(r);

            // 考えるタイミングを住民ごとにずらす（人数が増えても、同じ瞬間に全員が考えないように）
            for (int i = 0; i < Residents.Count; i++)
                Residents[i].NextThink = Time + Settings.ThinkIntervalSeconds * i / Math.Max(1, Residents.Count) + Settings.StepSeconds;

            var action = GetAction(initial);
            r.Action = action;
            r.Target = action.TargetFor(r, World);
            r.ActionStart = Time;
            r.PerformStart = Time;

            // 開始時の行動も記録に残す（1日目の最初の時間の使い方を数えるため）
            var start = new Candidate(action, r.Target);
            start.Add("開始時の状態", 0);
            var decision = new Decision
            {
                Time = Time,
                Resident = r,
                Where = home.Name,
                Trigger = DecisionTrigger.Start,
                TriggerDetail = "",
                Chosen = start,
                Candidates = new List<Candidate> { start },
                Hunger = hunger,
                Fatigue = fatigue,
            };
            r.LastDecision = decision;
            if (Settings.KeepLog) Log.Add(decision);
            return r;
        }

        public void RunUntil(long time)
        {
            while (Time < time) Step();
        }

        public void Step()
        {
            long dt = Settings.StepSeconds;
            Time += dt;
            double minutes = dt / 60.0;

            foreach (var r in Residents)
            {
                int day = GameTime.Day(Time);
                if (day != r.WorkDay)
                {
                    r.WorkDay = day;
                    r.WorkedMinutesToday = 0;
                }

                _ctx.R = r;
                _ctx.Time = Time;

                if (r.Traveling) Move(r, minutes);
                else if (r.Action != null) r.Action.Perform(_ctx, minutes);

                if (Time >= r.NextThink)
                {
                    r.NextThink += Settings.ThinkIntervalSeconds;
                    Think(r);
                }
            }
        }

        void Move(Resident r, double minutes)
        {
            double distance = Settings.WalkSpeed * minutes;
            var before = r.Position;
            r.Position = r.Route.Advance(distance);
            r.WalkedDistance += Vec2.Distance(before, r.Position);
            r.Hunger = Math.Min(100, r.Hunger + Tuning.HungerWalk * minutes);
            r.Fatigue = Math.Min(100, r.Fatigue + Tuning.FatigueAwake * Tuning.FatigueWalkFactor * Tuning.StaminaFactor(r) * minutes);

            if (r.Route.Arrived)
            {
                r.Traveling = false;
                r.Route = null;
                r.PerformStart = Time;
                if (r.Target != null) r.At = r.Target;
                else r.AtNode = r.TargetNode;
            }
        }

        /// <summary>考える（1分に1回）。行動が終わった・使えなくなった・はっきり良い行動が出た、のどれかなら選び直す。</summary>
        void Think(Resident r)
        {
            ThinkCount++;
            _ctx.R = r;
            _ctx.Time = Time;

            if (r.Action == null)
            {
                Decide(r, DecisionTrigger.Start, "", Evaluate(r));
                return;
            }

            string invalid = r.Action.Invalidated(_ctx);
            if (invalid != null)
            {
                Decide(r, DecisionTrigger.TargetUnavailable, invalid, Evaluate(r));
                return;
            }

            if (!r.Traveling)
            {
                string done = r.Action.Completed(_ctx);
                if (done != null)
                {
                    if (r.Action.Kind == ActionKind.Stroll) r.LastStrollEnd = Time;
                    Decide(r, DecisionTrigger.Completed, done, Evaluate(r));
                    return;
                }
            }

            if (!r.Action.CanBeOutscored) return;
            if (!r.Traveling && r.MinutesPerforming(Time) < r.Action.MinMinutes) return;

            var candidates = Evaluate(r);
            Candidate current = null, best = null;
            foreach (var c in candidates)
            {
                if (c.Action == r.Action) current = c;
                if (c.Available && (best == null || c.Total > best.Total)) best = c;
            }
            if (best == null || current == null || best.Action == r.Action) return;
            if (best.Total > current.Total + r.Action.SwitchMargin)
            {
                string detail = best.Action.Label + " " + best.Total.ToString("0.00") + " が " + r.Action.Label + " " +
                                current.Total.ToString("0.00") + " を " + r.Action.SwitchMargin.ToString("0.00") + " 以上上回った";
                if (r.Action.Kind == ActionKind.Stroll) r.LastStrollEnd = Time;
                Decide(r, DecisionTrigger.Outscored, detail, candidates);
            }
        }

        /// <summary>すべての行動の候補に点数をつける。</summary>
        public List<Candidate> Evaluate(Resident r)
        {
            _ctx.R = r;
            _ctx.Time = Time;
            var list = new List<Candidate>(Actions.Length);
            foreach (var action in Actions)
            {
                var target = action.TargetFor(r, World);
                var cand = new Candidate(action, target);
                cand.UnavailableReason = action.Unavailable(_ctx, target, out cand.ClosedByHours);
                if (cand.UnavailableReason == null) cand.ClosedByHours = false;
                action.Score(_ctx, cand);
                if (Settings.Noise > 0) cand.Add("ゆらぎ", r.Rng.Range(-Settings.Noise, Settings.Noise));
                list.Add(cand);
            }
            return list;
        }

        void Decide(Resident r, DecisionTrigger trigger, string detail, List<Candidate> candidates)
        {
            Candidate best = null;
            foreach (var c in candidates)
                if (c.Available && (best == null || c.Total > best.Total)) best = c;
            if (best == null) best = candidates[0]; // くつろぐ・家で食べるは常に選べるので、ここには来ない

            var decision = new Decision
            {
                Time = Time,
                Resident = r,
                Where = r.Traveling ? "移動中" : r.At != null ? r.At.Name : "歩道",
                Trigger = trigger,
                TriggerDetail = detail,
                Previous = r.Action,
                Chosen = best,
                Candidates = candidates,
                Hunger = r.Hunger,
                Fatigue = r.Fatigue,
            };

            Start(r, best);
            decision.RouteLength = r.Traveling && r.Route != null ? r.Route.TotalLength : 0;
            r.LastDecision = decision;
            if (Settings.KeepLog) Log.Add(decision);
            Decided?.Invoke(decision);
        }

        void Start(Resident r, Candidate chosen)
        {
            var action = chosen.Action;
            int origin = r.OriginNode(World.Graph);
            var start = r.Position;

            r.Action = action;
            r.Target = chosen.Target;
            r.TargetNode = -1;
            r.ActionStart = Time;
            r.PerformStart = -1;

            if (action.Kind == ActionKind.Stroll) r.TargetNode = PickStrollNode(r, origin);

            bool alreadyThere = !r.Traveling && ((r.Target != null && r.At == r.Target) || (r.Target == null && r.AtNode == r.TargetNode));
            if (alreadyThere)
            {
                r.PerformStart = Time;
                return;
            }

            var route = new Route();
            route.Add(start, r.At == null && r.AtNode >= 0 ? r.AtNode : -1);
            int goal = r.Target != null ? r.Target.DoorNode : r.TargetNode;
            var path = World.Graph.FindPath(origin, goal);
            if (path != null)
                foreach (int node in path) route.Add(World.Graph[node], node);
            if (r.Target != null) route.Add(r.Target.SlotPosition(r.Id), -1);

            r.Route = route;
            r.Traveling = true;
            r.At = null;
            r.AtNode = -1;
        }

        int PickStrollNode(Resident r, int origin)
        {
            var g = World.Graph;
            var choices = new List<int>();
            for (int i = 0; i < g.NodeCount; i++)
                if (IsStreetNode(i) && g.PathLength(origin, i) >= StrollAction.MinDistance) choices.Add(i);
            if (choices.Count == 0) return origin;
            return choices[r.Rng.Range(0, choices.Count)];
        }

        bool IsStreetNode(int node)
        {
            foreach (var p in World.Places)
                if (p.DoorNode == node) return false;
            return true;
        }

        /// <summary>選べる候補のうち、いちばん点数の高いもの。</summary>
        public static Candidate Best(List<Candidate> candidates)
        {
            Candidate best = null;
            foreach (var c in candidates)
                if (c.Available && (best == null || c.Total > best.Total)) best = c;
            return best;
        }

        /// <summary>テスト用：住民を建物の前に立たせ、そこで今の行動を続けている状態にする。</summary>
        public void PlaceAt(Resident r, Place place, long performingSince)
        {
            r.Traveling = false;
            r.Route = null;
            r.At = place;
            r.AtNode = -1;
            r.Position = place.SlotPosition(r.Id);
            r.Target = r.Action != null ? r.Action.TargetFor(r, World) : place;
            r.PerformStart = performingSince;
        }

        /// <summary>テスト用：点数に関係なく、指定の行動を始めさせる（判断の記録には残さない）。</summary>
        public void ForceStart(Resident r, ActionKind kind)
        {
            var action = GetAction(kind);
            Start(r, new Candidate(action, action.TargetFor(r, World)));
        }

        /// <summary>今の位置から、その建物まで歩く時間（分）。</summary>
        public double TravelMinutes(Resident r, Place target)
        {
            if (!r.Traveling && r.At == target) return 0;
            int origin = r.OriginNode(World.Graph);
            double length = World.Graph.PathLength(origin, target.DoorNode);
            if (r.Traveling && r.Route != null) length += Vec2.Distance(r.Position, World.Graph[origin]);
            return length / Settings.WalkSpeed;
        }
    }
}
