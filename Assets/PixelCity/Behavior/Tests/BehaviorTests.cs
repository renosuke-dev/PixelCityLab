using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace PixelCity.Behavior.Tests
{
    /// <summary>
    /// 実験B Phase B-1 の合格基準 E1〜E4、E6 を確かめるテスト（E5 は画面で確かめる）。
    /// 思考のコードは Unity に依存しないので、すべて Edit Mode で動く。
    /// </summary>
    public class BehaviorTests
    {
        // ---------------------------------------------------------------
        // 準備

        static readonly Personality Average = new Personality { Diligence = 0.5, Sociability = 0.5, Stamina = 0.5, Curiosity = 0.5, NightOwl = 0.0 };

        static Personality With(double diligence = 0.5, double sociability = 0.5, double stamina = 0.5, double curiosity = 0.5, double nightOwl = 0.0) =>
            new Personality { Diligence = diligence, Sociability = sociability, Stamina = stamina, Curiosity = curiosity, NightOwl = nightOwl };

        /// <summary>ゆらぎなしのシミュレーションを、指定の時刻で作る。</summary>
        static Simulation NewSim(int hour, int minute = 0)
        {
            var sim = new Simulation(LabLayout.CreateWorld(), new SimulationSettings { Seed = 1, Noise = 0 });
            sim.Time = GameTime.At(1, hour, minute);
            return sim;
        }

        static Place HomeA(Simulation sim) => LabLayout.Home(sim.World, 0);
        static Place Work(Simulation sim) => LabLayout.Workplace(sim.World);

        /// <summary>住民を置く。at を省くと家にいる。current の行動を、2時間前から続けている状態にする。</summary>
        static Resident Add(Simulation sim, Personality p, double hunger, double fatigue, Place at = null, ActionKind current = ActionKind.Rest, double workedMinutes = 0)
        {
            var r = sim.AddResident("住民" + sim.Residents.Count, HomeA(sim), Work(sim), p, hunger, fatigue, current);
            r.WorkedMinutesToday = workedMinutes;
            sim.PlaceAt(r, at ?? r.Home, sim.Time - 2 * GameTime.SecondsPerHour);
            return r;
        }

        static Candidate Choose(Simulation sim, Resident r) => Simulation.Best(sim.Evaluate(r));

        static bool HasTerm(Candidate c, string label) => c.Terms.Any(t => t.Label == label);

        // ---------------------------------------------------------------
        // E1 自律性：自分の状態と時刻から行動を選ぶ

        [Test]
        public void E1_HungryAtNoon_ChoosesToEat_BecauseOfHunger()
        {
            var sim = NewSim(12);
            var r = Add(sim, Average, hunger: 75, fatigue: 20);
            var c = Choose(sim, r);
            Assert.That(c.Action.Kind, Is.EqualTo(ActionKind.EatOut).Or.EqualTo(ActionKind.EatHome));
            Assert.That(HasTerm(c, "空腹"), "理由の内訳に空腹が入っている");
        }

        [Test]
        public void E1_TiredAtNight_ChoosesSleep_BecauseOfNightAndFatigue()
        {
            var sim = NewSim(23);
            var r = Add(sim, Average, hunger: 20, fatigue: 70);
            var c = Choose(sim, r);
            Assert.That(c.Action.Kind, Is.EqualTo(ActionKind.Sleep));
            Assert.That(HasTerm(c, "夜") && HasTerm(c, "疲労"));
        }

        [Test]
        public void E1_RestedMorning_ChoosesWork()
        {
            var sim = NewSim(8);
            var r = Add(sim, Average, hunger: 10, fatigue: 10);
            var c = Choose(sim, r);
            Assert.That(c.Action.Kind, Is.EqualTo(ActionKind.Work));
        }

        [Test]
        public void E1_SameResident_DifferentTime_ChoosesDifferently()
        {
            // 同じ状態でも、昼と夜で選ぶ行動が変わる（時刻を見ている）
            var noon = NewSim(10);
            var night = NewSim(23);
            var a = Choose(noon, Add(noon, Average, hunger: 15, fatigue: 45));
            var b = Choose(night, Add(night, Average, hunger: 15, fatigue: 45));
            Assert.That(a.Action.Kind, Is.Not.EqualTo(b.Action.Kind));
            Assert.That(b.Action.Kind, Is.EqualTo(ActionKind.Sleep));
        }

        [Test]
        public void E1_WorkDone_WorkIsNotChosen()
        {
            var sim = NewSim(15);
            var r = Add(sim, With(diligence: 1.0), hunger: 10, fatigue: 20, workedMinutes: Tuning.WorkMinutesPerDay);
            var list = sim.Evaluate(r);
            Assert.That(list.First(c => c.Action.Kind == ActionKind.Work).Available, Is.False);
            Assert.That(Simulation.Best(list).Action.Kind, Is.Not.EqualTo(ActionKind.Work));
        }

        // ---------------------------------------------------------------
        // E2 個性：同じ場所・同じ時刻でも、性格や状態が違えば別の行動を選ぶ

        [Test]
        public void E2_SamePlaceAndTime_DifferentPersonality_ChoosesDifferently()
        {
            var sim = NewSim(12, 30);
            var work = Work(sim);
            var sociable = Add(sim, With(sociability: 0.9), hunger: 60, fatigue: 30, at: work, current: ActionKind.Work, workedMinutes: 240);
            var homebody = Add(sim, With(sociability: 0.1), hunger: 60, fatigue: 30, at: work, current: ActionKind.Work, workedMinutes: 240);
            var a = Choose(sim, sociable);
            var b = Choose(sim, homebody);
            Assert.That(a.Action.Kind, Is.EqualTo(ActionKind.EatOut));
            Assert.That(b.Action.Kind, Is.Not.EqualTo(ActionKind.EatOut));
        }

        [Test]
        public void E2_SamePlaceAndTime_DifferentNeeds_ChoosesDifferently()
        {
            var sim = NewSim(19);
            var hungry = Add(sim, Average, hunger: 80, fatigue: 30);
            var tired = Add(sim, Average, hunger: 10, fatigue: 85);
            Assert.That(Choose(sim, hungry).Action.Kind, Is.EqualTo(ActionKind.EatOut).Or.EqualTo(ActionKind.EatHome));
            Assert.That(Choose(sim, tired).Action.Kind, Is.EqualTo(ActionKind.Rest).Or.EqualTo(ActionKind.Sleep));
        }

        [Test]
        public void E2_TwoDayRecord_HasScenesWhereResidentsDiffer()
        {
            var rec = BehaviorRecord.Run(20261207, 2);
            Assert.That(rec.E2.Count, Is.GreaterThan(0));
        }

        // ---------------------------------------------------------------
        // E3 環境への反応：店が閉まっているときは別の行動に切り替える

        [Test]
        public void E3_RestaurantOpen_SociableHungryResident_EatsOut()
        {
            var sim = NewSim(12);
            var r = Add(sim, With(sociability: 0.9), hunger: 70, fatigue: 20);
            Assert.That(Choose(sim, r).Action.Kind, Is.EqualTo(ActionKind.EatOut));
        }

        [Test]
        public void E3_RestaurantClosed_SameResident_EatsAtHome_AndRecordsWhy()
        {
            var sim = NewSim(15, 30);
            var r = Add(sim, With(sociability: 0.9), hunger: 70, fatigue: 20);
            var list = sim.Evaluate(r);
            var eatOut = list.First(c => c.Action.Kind == ActionKind.EatOut);
            Assert.That(eatOut.Available, Is.False);
            Assert.That(eatOut.ClosedByHours, Is.True);
            Assert.That(eatOut.UnavailableReason, Does.Contain("閉店"));
            Assert.That(Simulation.Best(list).Action.Kind, Is.EqualTo(ActionKind.EatHome));
            // 開いていれば外食が一番だった、という点数が残っている（記録の【E3】の印に使う）
            Assert.That(eatOut.Total, Is.GreaterThan(Simulation.Best(list).Total));
        }

        [Test]
        public void E3_RestaurantClosesWhileWalking_ResidentChoosesAgain()
        {
            var sim = NewSim(13, 55);
            var r = Add(sim, With(sociability: 0.9), hunger: 70, fatigue: 20);
            sim.ForceStart(r, ActionKind.EatOut);
            Assert.That(r.Traveling, Is.True);
            sim.RunUntil(GameTime.At(1, 14, 3));
            var last = sim.Log.Last(d => d.Resident == r);
            Assert.That(last.Trigger, Is.EqualTo(DecisionTrigger.TargetUnavailable));
            Assert.That(last.Chosen.Action.Kind, Is.Not.EqualTo(ActionKind.EatOut));
        }

        [Test]
        public void E3_TwoDayRecord_HasScenesWhereClosureChangedTheChoice()
        {
            var rec = BehaviorRecord.Run(20261207, 2);
            Assert.That(rec.E3.Count, Is.GreaterThan(0));
            Assert.That(rec.E3.All(d => d.Chosen.Action.Kind != ActionKind.EatOut || d.Trigger == DecisionTrigger.TargetUnavailable));
        }

        // ---------------------------------------------------------------
        // E4 安定性：細かく切り替え続けない、止まったまま動かなくならない

        [Test]
        public void E4_SmallScoreLead_DoesNotSwitch_LargeLead_Does()
        {
            // 仕事中に空腹が少しずつ増える。食事の点数が仕事を上回っても、余裕（SwitchMargin）を超えるまでは仕事を続ける
            var sim = NewSim(11, 30);
            var r = Add(sim, With(diligence: 0.5, sociability: 0.5), hunger: 0, fatigue: 30, at: Work(sim), current: ActionKind.Work, workedMinutes: 200);
            var work = sim.GetAction(ActionKind.Work);

            double Lead(double hunger)
            {
                r.Hunger = hunger;
                var list = sim.Evaluate(r);
                double current = list.First(c => c.Action == work).Total;
                double best = list.Where(c => c.Available && c.Action != work).Max(c => c.Total);
                return best - current;
            }

            double small = Enumerable.Range(0, 101).Select(h => (double)h).First(h => Lead(h) > 0.03 && Lead(h) < work.SwitchMargin - 0.03);
            double large = Enumerable.Range(0, 101).Select(h => (double)h).First(h => Lead(h) > work.SwitchMargin + 0.03);

            r.Hunger = small;
            for (int i = 0; i < 6; i++) sim.Step(); // 1分（考える機会が1回ある）
            Assert.That(r.Action, Is.SameAs(work), "少しの差では切り替えない");

            r.Hunger = large;
            for (int i = 0; i < 6; i++) sim.Step();
            Assert.That(r.Action, Is.Not.SameAs(work), "はっきりした差なら切り替える");
        }

        [Test]
        public void E4_ManySeeds_NoRapidSwitching_NobodyStuck()
        {
            foreach (ulong seed in Enumerable.Range(1, 10).Select(i => (ulong)i))
            {
                var rec = BehaviorRecord.Run(seed, 2);
                Assert.That(rec.StuckSteps, Is.EqualTo(0), "seed " + seed + "：歩いている途中で止まった");
                foreach (var s in rec.Stats)
                {
                    string who = "seed " + seed + " " + s.Resident + " " + s.Day + "日目";
                    Assert.That(s.Decisions, Is.LessThanOrEqualTo(16), who + "：判断が多すぎる");
                    Assert.That(s.ABA, Is.EqualTo(0), who + "：30分以内に元の行動へ戻った");
                    Assert.That(s.ShortActions, Is.LessThanOrEqualTo(2), who + "：10分未満の行動が多い");
                    Assert.That(s.LongestGapMinutes, Is.LessThanOrEqualTo(12 * 60), who + "：12時間以上、何も選び直していない");
                }
            }
        }

        [Test]
        public void E4_EveryDay_EachResidentSleepsEatsAndWorks()
        {
            var rec = BehaviorRecord.Run(20261207, 2);
            foreach (var s in rec.Stats)
            {
                string who = s.Resident + " " + s.Day + "日目";
                double M(ActionKind k) => s.MinutesByAction.TryGetValue(k, out double m) ? m : 0;
                Assert.That(M(ActionKind.Sleep), Is.GreaterThanOrEqualTo(6 * 60), who + "：睡眠");
                Assert.That(M(ActionKind.Work), Is.GreaterThanOrEqualTo(6 * 60), who + "：仕事");
                Assert.That(M(ActionKind.EatHome) + M(ActionKind.EatOut), Is.GreaterThanOrEqualTo(40), who + "：食事");
            }
        }

        // ---------------------------------------------------------------
        // E6 再現性：同じ条件と同じ種なら、同じ判断になる

        [Test]
        public void E6_SameSeed_GivesSameDecisions()
        {
            var a = BehaviorRecord.Run(20261207, 2);
            var b = BehaviorRecord.Run(20261207, 2);
            Assert.That(a.Decisions.Count, Is.GreaterThan(50));
            Assert.That(b.Fingerprint(), Is.EqualTo(a.Fingerprint()));
            Assert.That(b.ToMarkdown("t", "t"), Is.EqualTo(a.ToMarkdown("t", "t")));
        }

        [Test]
        public void E6_DifferentSeed_GivesDifferentDecisions()
        {
            // 種が実際に使われていることの確認（ゆらぎ、初期状態、散歩の行き先）
            Assert.That(BehaviorRecord.Run(2, 2).Fingerprint(), Is.Not.EqualTo(BehaviorRecord.Run(1, 2).Fingerprint()));
        }

        [Test]
        public void E6_WithoutLog_SameResult()
        {
            // 画面で長く動かすときは記録を残さない（KeepLog=false）。記録の有無で判断が変わらないこと
            var a = LabLayout.CreateSimulation(new SimulationSettings { Seed = 7, KeepLog = true });
            var b = LabLayout.CreateSimulation(new SimulationSettings { Seed = 7, KeepLog = false });
            var bDecisions = new List<string>();
            b.Decided += d => bDecisions.Add(d.Time + d.Resident.Name + d.Chosen.Action.Label);
            a.RunUntil(GameTime.At(2, 18));
            b.RunUntil(GameTime.At(2, 18));
            Assert.That(b.Log, Is.Empty);
            Assert.That(bDecisions, Is.EqualTo(a.Log.Where(d => d.Trigger != DecisionTrigger.Start || d.Time > 0)
                                                     .Select(d => d.Time + d.Resident.Name + d.Chosen.Action.Label)));
            for (int i = 0; i < a.Residents.Count; i++)
                Assert.That(b.Residents[i].Position, Is.EqualTo(a.Residents[i].Position));
        }

        // ---------------------------------------------------------------
        // 歩道の網

        [Test]
        public void Graph_EveryPlaceReachesEveryOtherPlace()
        {
            var w = LabLayout.CreateWorld();
            foreach (var a in w.Places)
                foreach (var b in w.Places)
                    Assert.That(w.Graph.FindPath(a.DoorNode, b.DoorNode), Is.Not.Null, a.Name + "→" + b.Name);
        }

        [Test]
        public void Rng_SameSeed_SameSequence()
        {
            var a = new Rng(123);
            var b = new Rng(123);
            for (int i = 0; i < 100; i++) Assert.That(b.NextUInt(), Is.EqualTo(a.NextUInt()));
        }
    }
}
