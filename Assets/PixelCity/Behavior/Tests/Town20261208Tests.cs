using System.IO;
using System.Linq;
using NUnit.Framework;

namespace PixelCity.Behavior.Tests
{
    /// <summary>
    /// 実験B Phase B-2（2026-12-08 まとめ作業 塊F）：32棟の街（TownSpec_StandardTown_20261208.txt）で、E1〜E4・E6 と、信号機・車を確かめる。Edit Mode。
    /// </summary>
    public class Town20261208Tests // 2026-12-09 塊D：前の標準（2026-12-08 の32棟の街）のテスト。名前を前の標準に合わせた
    {
        const string SpecPath = "Assets/PixelCity/Behavior/Town/TownSpec_StandardTown_20261208.txt";
        static TownSpec Spec() => TownSpec.Parse(File.ReadAllText(SpecPath));
        static TownSimulation Town(ulong seed, int residents = 30, bool log = true) => new TownSimulation(Spec(), seed, residents, log);

        [Test]
        public void Town_SpecHas32Buildings_AndEveryPlaceIsReachable()
        {
            var t = Town(1);
            var places = t.Town.World.Places;
            Assert.That(places.Count, Is.EqualTo(32));
            Assert.That(t.Town.Homes.Count, Is.EqualTo(20));
            Assert.That(t.Town.Restaurants.Count, Is.GreaterThanOrEqualTo(2));
            foreach (var a in places)
                Assert.That(t.Town.World.Graph.FindPath(places[0].DoorNode, a.DoorNode), Is.Not.Null, a.Name + " へ行けない");
            Assert.That(t.Town.Crosswalks.Count, Is.EqualTo(9 * 4), "横断歩道は交差点9つ×4");
        }

        [Test]
        public void E1_Town_ResidentsChooseSleepWorkEatRestStroll()
        {
            var rec = new BehaviorRecord(Town(20261208).Sim, 1, null); // 住民だけ（車なし）で1日
            var kinds = rec.Decisions.Select(d => d.Chosen.Action.Kind).Distinct().ToList();
            // 足す前の6つの行動（2026-12-08 塊E で足した行動は、街の暮らしの追加のテスト TownLifeTests で確かめる）
            foreach (var k in new[] { ActionKind.Sleep, ActionKind.EatHome, ActionKind.EatOut, ActionKind.Work, ActionKind.Rest, ActionKind.Stroll }) Assert.That(kinds, Does.Contain(k), k + " が選ばれていない");
            foreach (var s in rec.Stats)
            {
                double M(ActionKind k) => s.MinutesByAction.TryGetValue(k, out double m) ? m : 0;
                Assert.That(M(ActionKind.Sleep), Is.GreaterThanOrEqualTo(5 * 60), s.Resident + "：睡眠");
                Assert.That(M(ActionKind.EatHome) + M(ActionKind.EatOut), Is.GreaterThanOrEqualTo(30), s.Resident + "：食事");
            }
        }

        [Test]
        public void E2_Town_SamePlaceAndTime_ResidentsDiffer()
        {
            var t = Town(20261208);
            var rec = new BehaviorRecord(t.Sim, 1, t.Step);
            Assert.That(rec.E2.Count, Is.GreaterThanOrEqualTo(5), "同じ場所・同じ時刻で、別の行動を選んだ場面");
        }

        [Test]
        public void E3_Town_ClosedRestaurant_IsUnavailable_AndSomeoneChoseOtherwise()
        {
            var t = Town(20261208);
            var rec = new BehaviorRecord(t.Sim, 2, t.Step);
            Assert.That(rec.E3.Count, Is.GreaterThanOrEqualTo(1), "店が閉まっていて、別の行動を選んだ場面");
            // パン屋（7:00-12:00、15:00-19:00）は 13:00 に閉まっている
            var bakery = t.Town.Restaurants.First(p => p.Name.Contains("パン屋"));
            Assert.That(bakery.IsOpen(GameTime.At(1, 13)), Is.False);
            Assert.That(bakery.IsOpen(GameTime.At(1, 8)), Is.True);
        }

        [Test]
        public void E4_Town_ManySeeds_NoRapidSwitching_NobodyStuck()
        {
            foreach (ulong seed in Enumerable.Range(1, 5).Select(i => (ulong)i))
            {
                var t = Town(seed);
                // 止まったまま：歩いている途中で、3刻み（ゲーム内30秒）続けて位置が変わらない。
                // （1刻みだけ同じ位置になるのは、歩く途中で行き先を変えて引き返すときに起こる。B-1 と同じ決まりで、止まってはいない）
                int n = t.Sim.Residents.Count, stuck = 0; var last = new Vec2[n]; var still = new int[n];
                var rec = new BehaviorRecord(t.Sim, 2, () =>
                {
                    for (int i = 0; i < n; i++) last[i] = t.Sim.Residents[i].Position;
                    t.Step();
                    for (int i = 0; i < n; i++)
                    {
                        var r = t.Sim.Residents[i];
                        if (r.Traveling && Vec2.Distance(last[i], r.Position) < 1e-9) { if (++still[i] == 3) stuck++; } else still[i] = 0;
                    }
                });
                Assert.That(stuck, Is.EqualTo(0), "seed " + seed + "：歩いている途中で止まったまま");
                foreach (var s in rec.Stats)
                {
                    string who = "seed " + seed + " " + s.Resident + " " + s.Day + "日目";
                    Assert.That(s.Decisions, Is.LessThanOrEqualTo(18), who + "：判断が多すぎる");
                    Assert.That(s.ABA, Is.LessThanOrEqualTo(1), who + "：30分以内に元の行動へ戻った（街では、帰る途中で空腹になって外食し、元の行動へ戻る1回を許す）");
                    Assert.That(s.ShortActions, Is.LessThanOrEqualTo(2), who + "：10分未満の行動が多い");
                    Assert.That(s.LongestGapMinutes, Is.LessThanOrEqualTo(14 * 60), who + "：14時間以上、何も選び直していない");
                }
            }
        }

        [Test]
        public void E6_Town_SameSeed_SameDecisionsAndCars()
        {
            var a = Town(7); var b = Town(7);
            a.RunUntil(GameTime.At(2, 0)); b.RunUntil(GameTime.At(2, 0));
            Assert.That(a.Fingerprint(), Is.EqualTo(b.Fingerprint()));
            Assert.That(a.Sim.Log.Select(d => d.Time + d.Resident.Name + d.Chosen.Action.Kind).ToList(),
                Is.EqualTo(b.Sim.Log.Select(d => d.Time + d.Resident.Name + d.Chosen.Action.Kind).ToList()));
            var c = Town(8); c.RunUntil(GameTime.At(2, 0));
            Assert.That(c.Fingerprint(), Is.Not.EqualTo(a.Fingerprint()), "種が違えば結果も違う");
        }

        [Test]
        public void Signals_CrossingDirections_AreNeverGoAtTheSameTime()
        {
            var t = Town(1);
            var sig = t.Traffic.Signals;
            Assert.That(sig.Crossings.Count, Is.EqualTo(2));
            for (int i = 0; i < sig.Crossings.Count; i++)
                for (long time = 0; time < Signals.Cycle * 3; time++)
                {
                    var ew = sig.Light(i, true, time); var ns = sig.Light(i, false, time);
                    Assert.That(ew != SignalLight.Red && ns != SignalLight.Red, Is.False, $"信号機{i} {time}秒：東西 {ew}・南北 {ns}");
                }
            // 1回りで、青・黄・赤がそろって出る
            var seen = Enumerable.Range(0, (int)Signals.Cycle).Select(s => sig.Light(0, true, s)).Distinct().ToList();
            Assert.That(seen.Count, Is.EqualTo(3));
        }

        [Test]
        public void Cars_NeverPassARedStopLine_AndKeepTheirDistance()
        {
            var t = Town(20261208);
            var tr = t.Traffic;
            for (int step = 0; step < 6 * 360; step++) // 6時間
            {
                var before = tr.Cars.Select(c => (c.S, c.Route)).ToArray();
                t.Step();
                foreach (var car in tr.Cars)
                {
                    // 赤信号の停止線を、前の端が越えていない（周回の始めに戻る分は除く）
                    var (s0, route) = before[car.Id];
                    double f0 = s0 + car.Length * 0.5, f1 = car.S + car.Length * 0.5;
                    if (f1 < f0) continue;
                    foreach (var st in route.Stops.Where(st => st.Signal >= 0))
                    {
                        // その刻みのはじめから赤だった停止線を、刻みの中で越えていない
                        if (tr.Signals.Light(st.Signal, st.Ew, t.Time - 10) == SignalLight.Red && tr.Signals.Light(st.Signal, st.Ew, t.Time) == SignalLight.Red)
                            Assert.That(f0 <= st.S + 0.01 && f1 > st.S + 0.05, Is.False, $"{car.Kind}（{route.Name}）が {GameTime.Clock(t.Time)} に赤の停止線を越えた");
                    }
                }
                // 同じ経路の車どうしは、車の長さの半分の合計より近づかない
                foreach (var g in tr.Cars.GroupBy(c => c.Route))
                    foreach (var a in g) foreach (var b in g)
                        if (a != b) Assert.That(Vec2.Distance(a.Position, b.Position), Is.GreaterThan((a.Length + b.Length) * 0.5), $"{a.Kind} と {b.Kind} が重なった（{GameTime.Clock(t.Time)}）");
            }
        }
    }
}
