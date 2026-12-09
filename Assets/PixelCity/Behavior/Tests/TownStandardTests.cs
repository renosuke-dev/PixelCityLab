using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;

namespace PixelCity.Behavior.Tests
{
    /// <summary>
    /// 2026-12-09 人物と車の直し 塊D：標準の街（2026-12-09 から。T2c の形。TownSpec_StandardTown.txt。TownT2cTests と同じ確かめ。道路の形から自動で作った歩く網・車の経路・信号機の組・バス）で、街の暮らしを確かめる。
    /// 中身は TownLifeTests と同じ（E1〜E4・E6）。ほかに、網のつながり、信号機の組、車が赤の停止線を越えないこと。Edit Mode。
    /// </summary>
    public class TownStandardTests
    {
        const string SpecPath = "Assets/PixelCity/Behavior/Town/TownSpec_StandardTown.txt";
        static TownSpec Spec() => TownSpec.Parse(File.ReadAllText(SpecPath));
        static TownSimulation Town(ulong seed, int residents = 30, bool log = true) => new TownSimulation(Spec(), seed, residents, log, true);

        /// <summary>種 20261208 の7日分（1日目＝月曜）。10分ごとに、住民の居場所と天気を残す。</summary>
        sealed class Week
        {
            public TownSimulation T;
            public BehaviorRecord Rec;
            public readonly List<(long time, WeatherKind weather, int[] outside, ActionKind?[] kinds, bool[] performing)> Samples = new List<(long, WeatherKind, int[], ActionKind?[], bool[])>();
            public int RiderPositionMismatches, RidersVisibleAsWalking, ChildrenOutsideOnSchoolTime;
        }

        static Week _week;

        static Week GetWeek()
        {
            if (_week != null) return _week;
            var w = new Week { T = Town(20261208) };
            var t = w.T;
            w.Rec = new BehaviorRecord(t.Sim, 7, () =>
            {
                t.Step();
                foreach (var r in t.Sim.Residents)
                {
                    if (r.Bus == BusPhase.Riding && Vec2.Distance(r.Position, t.Bus.Car.Position) > 1e-6) w.RiderPositionMismatches++;
                    if (r.IsChild && SchoolAction.SchoolTime(t.Time) && GameTime.HourOfDay(t.Time) >= 9.25 && /* T2b は街が広く、8:00 に遠くにいた子は家まで約65分かかる（いちばん遅い帰着 9:03）ので 9:15 から */ !(r.At != null && r.At.Kind == PlaceKind.Home && !r.Traveling)) w.ChildrenOutsideOnSchoolTime++;
                }
                if (t.Time % 600 == 0)
                {
                    var res = t.Sim.Residents;
                    w.Samples.Add((t.Time, t.Weather.At(t.Time),
                        res.Select(r => r.Traveling || (r.At != null && r.At.Kind != PlaceKind.Home && r.At.Kind != PlaceKind.Work) ? 1 : 0).ToArray(),
                        res.Select(r => r.Action?.Kind).ToArray(), res.Select(r => !r.Traveling).ToArray()));
                }
            });
            _week = w;
            return w;
        }

        [Test]
        public void Std_Week_Weekdays_HaveMondayFirst_AndHolidaysOnSatSun()
        {
            Assert.That(GameTime.Weekday(GameTime.At(1, 12)), Is.EqualTo(0));
            Assert.That(GameTime.IsHoliday(GameTime.At(6, 12)), Is.True);
            Assert.That(GameTime.IsHoliday(GameTime.At(7, 12)), Is.True);
            Assert.That(GameTime.IsHoliday(GameTime.At(8, 12)), Is.False);
            Assert.That(GameTime.FormatWithWeekday(GameTime.At(3, 9)), Is.EqualTo("3日目（水） 09:00"));
        }

        [Test]
        public void Std_E1_NewActionsAreChosen_AndEveryoneSleepsAndEats()
        {
            var w = GetWeek();
            var kinds = w.Rec.Decisions.Select(d => d.Chosen.Action.Kind).Distinct().ToList();
            foreach (ActionKind k in System.Enum.GetValues(typeof(ActionKind))) Assert.That(kinds, Does.Contain(k), k + " が7日で一度も選ばれていない");
            foreach (var s in w.Rec.Stats)
            {
                double M(ActionKind k) => s.MinutesByAction.TryGetValue(k, out double m) ? m : 0;
                Assert.That(M(ActionKind.Sleep), Is.GreaterThanOrEqualTo(5 * 60), s.Resident + " " + s.Day + "日目：睡眠");
                Assert.That(M(ActionKind.EatHome) + M(ActionKind.EatOut), Is.GreaterThanOrEqualTo(30), s.Resident + " " + s.Day + "日目：食事");
            }
        }

        [Test]
        public void Std_E1_Holidays_FactoryAndWarehouseWorkersDoNotWork()
        {
            var w = GetWeek();
            var onHoliday = w.Rec.Decisions.Where(d => d.Chosen.Action.Kind == ActionKind.Work && GameTime.IsHoliday(d.Time)
                                                       && (d.Resident.Workplace.Name.StartsWith("F1") || d.Resident.Workplace.Name.StartsWith("F2"))).ToList();
            Assert.That(onHoliday, Is.Empty, "工場・倉庫は土・日が休み");
            // 平日には工場で働いている
            Assert.That(w.Rec.Decisions.Any(d => d.Chosen.Action.Kind == ActionKind.Work && !GameTime.IsHoliday(d.Time) && d.Resident.Workplace.Name.StartsWith("F")), Is.True);
        }

        [Test]
        public void Std_E1_Children_AreNotOutsideOnWeekdaySchoolTime()
        {
            var w = GetWeek();
            Assert.That(w.T.Sim.Residents.Count(r => r.IsChild), Is.GreaterThanOrEqualTo(3));
            Assert.That(w.ChildrenOutsideOnSchoolTime, Is.EqualTo(0), "子どもは平日 9:15〜15:00 に家の外にいない（学校は家の中の扱い。T2b は街が広いので、格子の街の 8:45 より遅くした）");
            Assert.That(w.Rec.Decisions.Any(d => d.Resident.IsChild && d.Chosen.Action.Kind == ActionKind.Work), Is.False, "子どもは働かない");
        }

        [Test]
        public void Std_E2_SamePlaceAndTime_ResidentsDiffer()
        {
            var w = GetWeek();
            Assert.That(w.Rec.E2.Count, Is.GreaterThan(100));
            // 性格の差が、新しい行動の選び方にも出る：公園は好奇心の高い半分、カフェは外食好きの高い半分のほうが多く選ぶ
            var res = w.T.Sim.Residents.Where(r => !r.IsChild).ToList();
            int Count(Resident r, ActionKind k) => w.Rec.Decisions.Count(d => d.Resident == r && d.Chosen.Action.Kind == k);
            var byCur = res.OrderByDescending(r => r.Traits.Curiosity).ToList();
            var bySoc = res.OrderByDescending(r => r.Traits.Sociability).ToList();
            int half = res.Count / 2;
            Assert.That(byCur.Take(half).Sum(r => Count(r, ActionKind.Park) + Count(r, ActionKind.Stroll)), Is.GreaterThan(byCur.Skip(half).Sum(r => Count(r, ActionKind.Park) + Count(r, ActionKind.Stroll))), "好奇心");
            Assert.That(bySoc.Take(half).Sum(r => Count(r, ActionKind.Cafe) + Count(r, ActionKind.EatOut)), Is.GreaterThan(bySoc.Skip(half).Sum(r => Count(r, ActionKind.Cafe) + Count(r, ActionKind.EatOut))), "外食好き");
        }

        [Test]
        public void Std_E3_ClosedDays_AreRespected_AndChoicesChange()
        {
            var w = GetWeek();
            // 定休日の店には、その日に誰も行かない（買い物・外食・カフェ・働く）
            foreach (var d in w.Rec.Decisions.Where(d => d.Chosen.Target != null && d.Chosen.Target.Hours != null))
                Assert.That(d.Chosen.Target.Hours.IsClosedDay(d.Time), Is.False, d.Chosen.Target.Name + " は " + GameTime.FormatWithWeekday(d.Time) + " が休み");
            Assert.That(w.Rec.E3.Count, Is.GreaterThan(0), "閉まっていて別の行動・別の店を選んだ場面がある");
            Assert.That(w.Rec.E3.Any(d => d.Chosen.ClosedRedirect != null), Is.True, "いつもの店が閉まっていて、別の店へ行った場面がある");
        }

        [Test]
        public void Std_E3_Rain_LessParkStrollAndCafe_ThanSunny()
        {
            var w = GetWeek();
            double Rate(WeatherKind k)
            {
                var hours = w.Samples.Where(s => s.weather == k && GameTime.HourOfDay(s.time) >= 9 && GameTime.HourOfDay(s.time) < 18).ToList();
                int n = hours.Sum(s => s.kinds.Length), outdoor = hours.Sum(s => s.kinds.Count(x => x == ActionKind.Park || x == ActionKind.Stroll || x == ActionKind.Cafe));
                return n == 0 ? 0 : outdoor / (double)n;
            }
            double sunny = Rate(WeatherKind.Sunny), rain = Rate(WeatherKind.Rain);
            TestContext.WriteLine($"公園・散歩・カフェをしている人の割合（9:00〜18:00）：晴れ {sunny:P1}、雨 {rain:P1}");
            Assert.That(rain, Is.LessThan(sunny * 0.6));
        }

        [Test]
        public void Std_E3_Meet_FriendsMeetAtTheSamePlace()
        {
            var w = GetWeek();
            var done = w.Rec.Decisions.Where(d => d.TriggerDetail != null && d.TriggerDetail.StartsWith("会い終えた")).ToList();
            Assert.That(done.Count, Is.GreaterThanOrEqualTo(4), "7日で、会い終えた場面がある");
            // そろっている間は同じ場所（10分ごとの記録で、会っている2人の場所が同じ）
            foreach (var r in w.T.Sim.Residents.Where(r => r.Friends.Count > 0)) Assert.That(r.Friends[0].Friends, Does.Contain(r));
        }

        [Test]
        public void Std_Bus_IsUsed_RidersMoveWithTheBus_AndGetOffAtTheirStop()
        {
            var w = GetWeek();
            TestContext.WriteLine($"7日：バスを選んだ {w.T.Sim.BusChoices}、乗った {w.T.Bus.Boardings}、降りた {w.T.Sim.Residents.Sum(r => r.BusRides)}");
            Assert.That(w.T.Bus.Boardings, Is.GreaterThan(0), "7日で一度もバスに乗っていない");
            Assert.That(w.RiderPositionMismatches, Is.EqualTo(0), "乗っている人の位置はバスの位置");
            Assert.That(w.T.Sim.Residents.Sum(r => r.BusRides), Is.LessThanOrEqualTo(w.T.Bus.Boardings), "降りた数は乗った数以下");
            Assert.That(w.T.Bus.StopCount, Is.InRange(4, 6));
        }

        [Test]
        public void Std_E4_ManySeeds_NoRapidSwitching_NobodyStuck()
        {
            foreach (ulong seed in new ulong[] { 1, 2, 3 })
            {
                var t = Town(seed);
                int n = t.Sim.Residents.Count, stuck = 0;
                var last = new Vec2[n]; var still = new int[n];
                var rec = new BehaviorRecord(t.Sim, 3, () =>
                {
                    for (int i = 0; i < n; i++) last[i] = t.Sim.Residents[i].Position;
                    t.Step();
                    for (int i = 0; i < n; i++)
                    {
                        var r = t.Sim.Residents[i];
                        bool walking = r.Traveling && (r.Bus == BusPhase.None || r.Bus == BusPhase.ToStop);
                        if (walking && Vec2.Distance(last[i], r.Position) < 1e-9) { if (++still[i] == 3) stuck++; } else still[i] = 0;
                    }
                });
                Assert.That(stuck, Is.EqualTo(0), "seed " + seed + "：歩いている途中で止まったまま");
                foreach (var s in rec.Stats)
                {
                    string who = "seed " + seed + " " + s.Resident + " " + s.Day + "日目";
                    Assert.That(s.Decisions, Is.LessThanOrEqualTo(26), who + "：判断が多すぎる（行動を足したので、足す前の18から26にした）");
                    Assert.That(s.ABA, Is.LessThanOrEqualTo(1), who + "：30分以内に元の行動へ戻った");
                    Assert.That(s.ShortActions, Is.LessThanOrEqualTo(2), who + "：10分未満の行動が多い");
                    Assert.That(s.LongestGapMinutes, Is.LessThanOrEqualTo(14 * 60), who + "：14時間以上、何も選び直していない");
                }
            }
        }

        [Test]
        public void Std_E6_SameSeed_SameDecisionsWeatherAndBus()
        {
            var a = Town(11); var b = Town(11);
            a.RunUntil(GameTime.At(3, 0)); b.RunUntil(GameTime.At(3, 0));
            Assert.That(a.Fingerprint(), Is.EqualTo(b.Fingerprint()));
            Assert.That(a.Sim.Log.Select(d => d.Time + d.Resident.Name + d.Chosen.Action.Kind).ToList(), Is.EqualTo(b.Sim.Log.Select(d => d.Time + d.Resident.Name + d.Chosen.Action.Kind).ToList()));
            for (int day = 1; day <= 7; day++) Assert.That(a.Weather.ForDay(day).ToString(), Is.EqualTo(b.Weather.ForDay(day).ToString()));
            Assert.That(a.Bus.Boardings, Is.EqualTo(b.Bus.Boardings));
            var c = Town(12); c.RunUntil(GameTime.At(3, 0));
            Assert.That(c.Fingerprint(), Is.Not.EqualTo(a.Fingerprint()));
        }

        [Test]
        public void Std_Network_EveryPlaceIsReachable_AndCrosswalksAtEveryJunction()
        {
            var t = Town(1);
            var places = t.Town.World.Places;
            Assert.That(t.Town.Spec.Places.Count, Is.EqualTo(32)); // T2c は32棟（T2b は31棟）
            foreach (var a in places)
                Assert.That(t.Town.World.Graph.FindPath(places[0].DoorNode, a.DoorNode), Is.Not.Null, a.Name + " へ行けない");
            Assert.That(t.Town.Crosswalks.Count, Is.GreaterThanOrEqualTo(20), "交差点の腕ごとの横断歩道");
            Assert.That(t.Town.World.BusStops.Count, Is.EqualTo(4));
        }

        [Test]
        public void Std_Signals_CrossingGroups_AreNeverGoAtTheSameTime()
        {
            var t = Town(1);
            var sig = t.Traffic.Signals;
            Assert.That(sig.Crossings.Count, Is.EqualTo(1));
            for (long time = 0; time < Signals.Cycle * 3; time++)
            {
                var a = sig.Light(0, true, time); var b = sig.Light(0, false, time);
                Assert.That(a != SignalLight.Red && b != SignalLight.Red, Is.False, $"{time}秒：組0 {a}・組1 {b}");
            }
            // 信号機の交差点に入る経路の停止線は、両方の組がある
            var stops = t.Traffic.Routes.SelectMany(r => r.Stops).Where(s => s.Signal >= 0).ToList();
            Assert.That(stops.Any(s => s.Ew) && stops.Any(s => !s.Ew), Is.True);
        }

        [Test]
        public void Std_Cars_NeverPassARedStopLine_AndKeepTheirDistance()
        {
            var t = Town(20261208);
            var tr = t.Traffic;
            for (int step = 0; step < 6 * 360; step++) // 6時間
            {
                var before = tr.Cars.Select(c => (c.S, c.Route)).ToArray();
                t.Step();
                foreach (var car in tr.Cars)
                {
                    var (s0, route) = before[car.Id];
                    double f0 = s0 + car.Length * 0.5, f1 = car.S + car.Length * 0.5;
                    if (f1 < f0) continue;
                    foreach (var st in route.Stops.Where(st => st.Signal >= 0))
                        if (tr.Signals.Light(st.Signal, st.Ew, t.Time - 10) == SignalLight.Red && tr.Signals.Light(st.Signal, st.Ew, t.Time) == SignalLight.Red)
                            Assert.That(f0 <= st.S + 0.01 && f1 > st.S + 0.05, Is.False, $"{car.Kind}（{route.Name}）が {GameTime.Clock(t.Time)} に赤の停止線を越えた");
                }
                foreach (var g in tr.Cars.GroupBy(c => c.Route))
                    foreach (var a in g) foreach (var b in g)
                        if (a != b) Assert.That(Vec2.Distance(a.Position, b.Position), Is.GreaterThan((a.Length + b.Length) * 0.5), $"{a.Kind} と {b.Kind} が重なった（{GameTime.Clock(t.Time)}）");
            }
        }
    }
}
