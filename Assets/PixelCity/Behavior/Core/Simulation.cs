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

        // 2026-12-08 重さの対策と作り込みの見本 塊E（B-2 の街だけ。B-1 では空）
        public readonly List<Place> Restaurants = new List<Place>();
        public readonly List<Place> Shops = new List<Place>();
        public readonly List<Place> Parks = new List<Place>();
        public readonly List<Place> CafeSeats = new List<Place>();
        public readonly List<Place> MeetSpots = new List<Place>();
        public readonly List<Place> BusStops = new List<Place>();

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
        /// <summary>街の暮らしの追加（2026-12-08 塊E）：曜日、子ども、買い物・公園・カフェ・人に会う、退屈と買い物の必要、バス。B-1 と、足す前の B-2 は false。</summary>
        public bool TownLife;
    }

    /// <summary>バスの情報（2026-12-08 塊E。TownSimulation が Traffic から作る）。思考のコードは、乗るかどうかの見積もりにだけ使う。</summary>
    public interface IBusService
    {
        int StopCount { get; }
        Place Stop(int k);
        /// <summary>今から arriveAfterMinutes 分後に停 k に着いたとき、バスが来るまで待つ分（見積もり）。</summary>
        double WaitMinutes(int k, double arriveAfterMinutes);
        /// <summary>停 from から停 to まで乗る分（見積もり。停まる時間を含む）。</summary>
        double RideMinutes(int from, int to);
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

        /// <summary>天気（null なら晴れのまま）。2026-12-08 塊E。</summary>
        public WeatherPlan Weather;
        /// <summary>バス（null なら乗らない）。2026-12-08 塊E。</summary>
        public IBusService Bus;
        /// <summary>会う予定を、日ごとに決める（null なら作らない）。2026-12-08 塊E。</summary>
        public Action<Simulation, int> PlanDay;
        int _plannedDay = -1;
        /// <summary>バスを選んだ回数（記録用）。</summary>
        public int BusChoices;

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
            if (settings.TownLife)
            {
                var list = new List<ActionDef>(Actions) { new SchoolAction(), new ShopAction(), new ParkAction(), new CafeAction(), new MeetAction() };
                Actions = list.ToArray();
            }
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

            if (PlanDay != null && GameTime.Day(Time) != _plannedDay) { _plannedDay = GameTime.Day(Time); PlanDay(this, _plannedDay); }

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

                if (Settings.TownLife && !r.IsChild) r.ShoppingNeed = Math.Min(100, r.ShoppingNeed + TownTuning.ShoppingNeedPerMinute * minutes);
                if (r.Bus == BusPhase.Waiting || r.Bus == BusPhase.Riding)
                {
                    // バス停で待つ・乗っている：歩かない。空腹と疲労は起きているときと同じ
                    r.Hunger = Math.Min(100, r.Hunger + Tuning.HungerAwake * minutes);
                    r.Fatigue = Math.Min(100, r.Fatigue + Tuning.FatigueAwake * Tuning.StaminaFactor(r) * minutes);
                    if (r.Bus == BusPhase.Waiting && Time - r.BusWaitSince > 25 * 60) WalkInstead(r); // 25分待っても来なければ歩く
                }
                else if (r.Traveling) Move(r, minutes);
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

            if (r.Route.Arrived && r.Bus == BusPhase.ToStop)
            {
                // バス停に着いた：待つ（バス停の席に立つ）
                r.Bus = BusPhase.Waiting; r.BusWaitSince = Time;
                r.Position = Bus.Stop(r.BusFrom).SlotPosition(r.Id);
                return;
            }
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
            if (r.Bus == BusPhase.Waiting || r.Bus == BusPhase.Riding) return; // バスを待つ・乗っている間は考え直さない（降りてから考える）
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
                    if (r.Action.Kind == ActionKind.Park || r.Action.Kind == ActionKind.Cafe) r.LastLeisureEnd = Time; // 2026-12-08 塊E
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
                _ctx.Redirect = null;
                var target = action.TargetFor(_ctx);
                var cand = new Candidate(action, target);
                if (_ctx.Redirect != null && target != null && target.IsOpen(Time)) { cand.ClosedRedirect = _ctx.Redirect; cand.Add("いつもの店は閉まっている", 0); }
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

            r.Bus = BusPhase.None;
            int goal = r.Target != null ? r.Target.DoorNode : r.TargetNode;
            if (Bus != null && r.Target != null && ChooseBus(r, origin, goal, out int from, out int to))
            {
                // バスに乗る：乗るバス停まで歩く（降りたあとの道のりは、降りたときに作る）
                r.Bus = BusPhase.ToStop; r.BusFrom = from; r.BusTo = to; BusChoices++;
                goal = Bus.Stop(from).DoorNode;
                var toStop = new Route();
                toStop.Add(start, r.At == null && r.AtNode >= 0 ? r.AtNode : -1);
                var p1 = World.Graph.FindPath(origin, goal);
                if (p1 != null) foreach (int node in p1) toStop.Add(World.Graph[node], node);
                toStop.Add(Bus.Stop(from).SlotPosition(r.Id), -1);
                r.Route = toStop; r.Traveling = true; r.At = null; r.AtNode = -1;
                return;
            }

            var route = new Route();
            route.Add(start, r.At == null && r.AtNode >= 0 ? r.AtNode : -1);
            var path = World.Graph.FindPath(origin, goal);
            if (path != null)
                foreach (int node in path) route.Add(World.Graph[node], node);
            if (r.Target != null) route.Add(r.Target.SlotPosition(r.Id), -1);

            r.Route = route;
            r.Traveling = true;
            r.At = null;
            r.AtNode = -1;
        }

        /// <summary>
        /// バスに乗るか（2026-12-08 塊E）：歩くより早く着く場合だけ。歩く時間＝道のり÷歩く速さ（雨の日は1.4倍に感じる）。
        /// バスの時間＝乗るバス停まで歩く＋バスが来るまで＋乗る＋降りてから歩く。いちばん早い組み合わせが、歩くより2分以上早ければ乗る。
        /// </summary>
        bool ChooseBus(Resident r, int origin, int goal, out int from, out int to)
        {
            from = to = -1;
            double walk = World.Graph.PathLength(origin, goal) / Settings.WalkSpeed;
            double feel = Weather != null && Weather.At(Time) == WeatherKind.Rain ? 1.4 : 1.0;
            if (walk * feel < 10) return false; // 近いときは考えない
            double best = walk * feel - 2;
            for (int a = 0; a < Bus.StopCount; a++)
            {
                double toA = World.Graph.PathLength(origin, Bus.Stop(a).DoorNode) / Settings.WalkSpeed;
                if (toA * feel > walk * feel * 0.6) continue;
                double wait = Bus.WaitMinutes(a, toA);
                for (int b = 0; b < Bus.StopCount; b++)
                {
                    if (b == a) continue;
                    double fromB = World.Graph.PathLength(Bus.Stop(b).DoorNode, goal) / Settings.WalkSpeed;
                    double total = (toA + fromB) * feel + wait + Bus.RideMinutes(a, b);
                    if (total < best) { best = total; from = a; to = b; }
                }
            }
            return from >= 0;
        }

        /// <summary>バスを降りた（TownSimulation が呼ぶ）：降りたバス停から行き先まで歩く。</summary>
        public void Alight(Resident r, int stop)
        {
            r.Bus = BusPhase.None; r.BusRides++;
            var place = Bus.Stop(stop);
            r.Position = place.SlotPosition(r.Id);
            var route = new Route();
            route.Add(r.Position, -1);
            int goal = r.Target != null ? r.Target.DoorNode : r.TargetNode;
            var path = World.Graph.FindPath(place.DoorNode, goal);
            if (path != null) foreach (int node in path) route.Add(World.Graph[node], node);
            if (r.Target != null) route.Add(r.Target.SlotPosition(r.Id), -1);
            r.Route = route; r.Traveling = true;
        }

        /// <summary>バスに乗った（TownSimulation が呼ぶ）。</summary>
        public void Board(Resident r) { r.Bus = BusPhase.Riding; }

        /// <summary>バスを待つのをやめて歩く。</summary>
        void WalkInstead(Resident r)
        {
            var place = Bus.Stop(r.BusFrom);
            r.Bus = BusPhase.None;
            var route = new Route();
            route.Add(r.Position, -1);
            int goal = r.Target != null ? r.Target.DoorNode : r.TargetNode;
            var path = World.Graph.FindPath(place.DoorNode, goal);
            if (path != null) foreach (int node in path) route.Add(World.Graph[node], node);
            if (r.Target != null) route.Add(r.Target.SlotPosition(r.Id), -1);
            r.Route = route; r.Traveling = true;
        }

        int PickStrollNode(Resident r, int origin)
        {
            // 2026-12-08 塊E：散歩の行き先に、公園と店の通り（買い物の店・公園の近くの点）を足す（4割はそこから選ぶ）
            if (Settings.TownLife && World.Parks.Count + World.Shops.Count > 0 && r.Rng.NextDouble() < 0.4)
            {
                var spots = new List<Place>(World.Parks); spots.AddRange(World.Shops);
                var p = spots[r.Rng.Range(0, spots.Count)];
                if (World.Graph.PathLength(origin, p.DoorNode) >= StrollAction.MinDistance) return NearestStreetNode(p.DoorNode);
            }
            var g = World.Graph;
            var choices = new List<int>();
            for (int i = 0; i < g.NodeCount; i++)
                if (IsStreetNode(i) && g.PathLength(origin, i) >= StrollAction.MinDistance) choices.Add(i);
            if (choices.Count == 0) return origin;
            return choices[r.Rng.Range(0, choices.Count)];
        }

        int NearestStreetNode(int node)
        {
            int best = node; double bd = double.MaxValue;
            for (int i = 0; i < World.Graph.NodeCount; i++)
            {
                if (!IsStreetNode(i)) continue;
                double d = Vec2.Distance(World.Graph[i], World.Graph[node]);
                if (d < bd) { bd = d; best = i; }
            }
            return best;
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
