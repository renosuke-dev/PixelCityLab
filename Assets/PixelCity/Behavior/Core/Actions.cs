using System;

namespace PixelCity.Behavior
{
    public enum ActionKind
    {
        Sleep,
        EatHome,
        EatOut,
        Work,
        Rest,
        Stroll,
        // 2026-12-08 重さの対策と作り込みの見本 塊E（街の暮らしだけ。ActionsTown.cs）
        School,
        Shop,
        Park,
        Cafe,
        Meet,
    }

    /// <summary>
    /// 状態の変わり方と、点数の重み。数値は B-1 の初期値（2日分の記録を見て決めた）。
    /// 空腹・疲労は 0〜100、点数の式では 0〜1 に直して使う（h＝空腹/100、f＝疲労/100）。
    /// </summary>
    public static class Tuning
    {
        // 空腹の増え方（1分あたり）
        public const double HungerAwake = 0.14;
        public const double HungerWalk = 0.16;
        public const double HungerWork = 0.17;
        public const double HungerRest = 0.12;
        public const double HungerSleep = 0.04;

        // 疲労の増え方（1分あたり）。体力で (1.3 − 0.6×体力) 倍になる
        public const double FatigueAwake = 0.06;
        public const double FatigueWalkFactor = 1.2;
        public const double FatigueWorkFactor = 1.6;
        public const double FatigueRestRecover = 0.08;
        /// <summary>眠っているときの回復。体力で (0.8 + 0.4×体力) 倍になる。</summary>
        public const double FatigueSleepRecover = 0.16;

        // 食事
        public const double EatHomePrepMinutes = 10;
        public const double EatHomeRate = 2.5;
        public const double EatOutRate = 4.0;

        // 仕事
        public const double WorkMinutesPerDay = 480;

        /// <summary>移動の時間1分あたりの減点。</summary>
        public const double DistancePerMinute = 0.006;

        public static double StaminaFactor(Resident r) => 1.3 - 0.6 * r.Traits.Stamina;
    }

    /// <summary>行動を考えるときの材料。</summary>
    public sealed class DecisionContext
    {
        public Simulation Sim;
        public Resident R;
        public long Time;

        public World World => Sim.World;
        public double Hour => GameTime.HourOfDay(Time);
        /// <summary>空腹（0〜1）。</summary>
        public double H => R.Hunger / 100.0;
        /// <summary>疲労（0〜1）。</summary>
        public double F => R.Fatigue / 100.0;

        public double TravelMinutes(Place p) => Sim.TravelMinutes(R, p);

        /// <summary>今の天気（天気を使わないシミュレーションでは晴れ）。2026-12-08 塊E。</summary>
        public WeatherKind Weather => Sim.Weather != null ? Sim.Weather.At(Time) : WeatherKind.Sunny;

        /// <summary>TargetFor が、いつもの行き先が閉まっていて別の行き先にしたときの理由（Evaluate が候補に写す）。</summary>
        public string Redirect;
    }

    /// <summary>
    /// 行動の候補1つ。点数の式（Score）、選べる条件、行き先で続けている間の状態の変化、終わる条件を持つ。
    /// 行動を足すときは、このクラスを1つ足して Simulation の一覧に加える。
    /// </summary>
    public abstract class ActionDef
    {
        public abstract ActionKind Kind { get; }
        /// <summary>候補の名前（「外食」）。</summary>
        public abstract string Label { get; }
        /// <summary>行き先でしているときの名前（「食事中」）。</summary>
        public virtual string DoingLabel => Label;

        /// <summary>この時間（分）は、ほかの行動の点数が上がっても続ける（E4：細かい切り替えを防ぐ）。</summary>
        public virtual double MinMinutes => 15;
        /// <summary>続けている行動より、この値以上に高い候補が出たときだけ切り替える（E4）。</summary>
        public virtual double SwitchMargin => 0.25;
        /// <summary>false の行動は、終わる条件を満たすまで、点数で切り替えない。</summary>
        public virtual bool CanBeOutscored => true;

        /// <summary>この行動をする建物（散歩は null）。</summary>
        public abstract Place TargetFor(Resident r, World w);

        /// <summary>時刻や天気で行き先を選ぶ行動は、こちらを上書きする（2026-12-08 塊E。前からの行動は上と同じ）。</summary>
        public virtual Place TargetFor(DecisionContext c) => TargetFor(c.R, c.World);

        /// <summary>選べない理由（選べれば null）。closedByHours は、理由が営業時間かどうか。</summary>
        public virtual string Unavailable(DecisionContext c, Place target, out bool closedByHours)
        {
            closedByHours = false;
            return null;
        }

        /// <summary>点数の内訳を候補に足す。選べない候補にも計算する（「開いていれば何点だったか」を残すため）。</summary>
        public abstract void Score(DecisionContext c, Candidate candidate);

        /// <summary>行き先で続けている間の、状態の変化。</summary>
        public abstract void Perform(DecisionContext c, double minutes);

        /// <summary>行き先で続けていて、終わったか（終わった理由。続けるなら null）。</summary>
        public virtual string Completed(DecisionContext c) => null;

        /// <summary>移動中・続けている間に、行き先が使えなくなったか（理由。使えるなら null）。</summary>
        public virtual string Invalidated(DecisionContext c) => null;

        protected static void AwakeTick(Resident r, double minutes, double hungerRate, double fatigueFactor)
        {
            r.Hunger = Clamp(r.Hunger + hungerRate * minutes);
            r.Fatigue = Clamp(r.Fatigue + Tuning.FatigueAwake * fatigueFactor * Tuning.StaminaFactor(r) * minutes);
        }

        protected static double Clamp(double v) => v < 0 ? 0 : v > 100 ? 100 : v;

        protected static void AddDistance(DecisionContext c, Candidate cand)
        {
            if (cand.Target == null) return;
            double minutes = c.TravelMinutes(cand.Target);
            if (minutes > 0.5) cand.Add("距離", -Tuning.DistancePerMinute * minutes);
        }

        public override string ToString() => Label;
    }

    /// <summary>寝る（住宅）。夜の時間帯と疲労で点数が上がる。終わるまで切り替えない。</summary>
    public sealed class SleepAction : ActionDef
    {
        public override ActionKind Kind => ActionKind.Sleep;
        public override string Label => "寝る";
        public override string DoingLabel => "睡眠中";
        public override double MinMinutes => 60;
        public override bool CanBeOutscored => false;

        public override Place TargetFor(Resident r, World w) => r.Home;

        public static bool IsNight(Resident r, double hour) => GameTime.InHourRange(hour, r.Traits.BedHour, r.Traits.WakeHour);

        public override void Score(DecisionContext c, Candidate cand)
        {
            var t = c.R.Traits;
            cand.Add("疲労", 1.1 * c.F * c.F);
            double hour = c.Hour;
            if (IsNight(c.R, hour)) cand.Add("夜", 0.55);
            else
            {
                double before = t.BedHour - hour;
                if (before < 0) before += 24;
                if (before <= 1.5) cand.Add("もうすぐ夜", 0.55 * (1 - before / 1.5));
                else cand.Add("昼間", -0.35);
            }
            if (c.H > 0.2) cand.Add("空腹", -0.45 * c.H * c.H);
            AddDistance(c, cand);
        }

        public override void Perform(DecisionContext c, double minutes)
        {
            var r = c.R;
            r.Hunger = Clamp(r.Hunger + Tuning.HungerSleep * minutes);
            r.Fatigue = Clamp(r.Fatigue - Tuning.FatigueSleepRecover * (0.8 + 0.4 * r.Traits.Stamina) * minutes);
        }

        /// <summary>起きている時間帯（起きる時刻から、寝る時刻の1.5時間前まで）。</summary>
        public static bool IsDaytime(Resident r, double hour) => GameTime.InHourRange(hour, r.Traits.WakeHour, r.Traits.BedHour - 1.5);

        public override string Completed(DecisionContext c)
        {
            if (c.R.Hunger >= 90) return "空腹で目が覚めた";
            if (IsDaytime(c.R, c.Hour) && c.R.Fatigue <= 25) return "朝になり、疲れが取れた";
            return null;
        }
    }

    /// <summary>家で食べる（住宅）。いつでも選べる。支度の時間がある。</summary>
    public sealed class EatHomeAction : ActionDef
    {
        public override ActionKind Kind => ActionKind.EatHome;
        public override string Label => "家で食べる";
        public override string DoingLabel => "食事中";
        /// <summary>食べ始めたら、満腹になるまで食べる（空腹が減ると点数も下がるため、点数で切り替えると食事の途中でやめてしまう）。</summary>
        public override bool CanBeOutscored => false;

        public override Place TargetFor(Resident r, World w) => r.Home;

        public override string Unavailable(DecisionContext c, Place target, out bool closedByHours)
        {
            closedByHours = false;
            return c.R.Hunger < c.Sim.Settings.MinHungerToEat ? "おなかが空いていない" : null;
        }

        public override void Score(DecisionContext c, Candidate cand)
        {
            cand.Add("空腹", 1.5 * c.H * c.H);
            cand.Add("支度の手間", -0.05);
            cand.Add("家が好き", 0.15 * (1 - c.R.Traits.Sociability));
            AddDistance(c, cand);
        }

        public override void Perform(DecisionContext c, double minutes)
        {
            var r = c.R;
            if (r.MinutesPerforming(c.Time) < Tuning.EatHomePrepMinutes)
                AwakeTick(r, minutes, Tuning.HungerAwake, 1.0);
            else
                r.Hunger = Clamp(r.Hunger - Tuning.EatHomeRate * minutes);
        }

        public override string Completed(DecisionContext c) => c.R.Hunger <= 8 ? "満腹になった" : null;
    }

    /// <summary>外食（飲食店）。営業時間の外は選べない（E3）。</summary>
    public sealed class EatOutAction : ActionDef
    {
        public override ActionKind Kind => ActionKind.EatOut;
        public override string Label => "外食";
        public override string DoingLabel => "外食中";
        /// <summary>食べ始めたら、満腹か閉店まで食べる（家で食べると同じ理由）。</summary>
        public override bool CanBeOutscored => false;

        public override Place TargetFor(Resident r, World w) => r.Restaurant ?? w.Restaurant; // B-2：住民ごとの店（B-1 では null で、街の1軒）

        /// <summary>
        /// 2026-12-08 塊E：いつもの店が閉まっている（定休日・営業時間の外）か雨の日は、開いている店のうち近い店へ。
        /// 店が1軒しかない街（B-1）では、前と同じ。
        /// </summary>
        public override Place TargetFor(DecisionContext c)
        {
            var pref = TargetFor(c.R, c.World);
            if (pref == null || c.World.Restaurants.Count <= 1) return pref;
            bool rain = c.Weather == WeatherKind.Rain;
            if (pref.IsOpen(c.Time) && !rain) return pref;
            if (!pref.IsOpen(c.Time)) c.Redirect = pref.Name + "は閉まっている（" + pref.Hours + "）";
            Place best = null; double bestMinutes = double.MaxValue;
            foreach (var p in c.World.Restaurants)
            {
                if (!p.IsOpen(c.Time)) continue;
                double m = c.TravelMinutes(p);
                if (m < bestMinutes) { bestMinutes = m; best = p; }
            }
            return best ?? pref;
        }

        public override string Unavailable(DecisionContext c, Place target, out bool closedByHours)
        {
            closedByHours = false;
            if (c.R.Hunger < c.Sim.Settings.MinHungerToEat) return "おなかが空いていない"; // B-2（B-1 は 0 で効かない）
            closedByHours = true;
            int left = target.Hours != null ? target.Hours.MinutesUntilClose(c.Time) : int.MaxValue;
            if (left <= 0) return target.Name + "は閉店中（" + target.Hours + "）";
            if (left < c.TravelMinutes(target) + 15) return target.Name + "はまもなく閉店";
            closedByHours = false;
            return null;
        }

        public override void Score(DecisionContext c, Candidate cand)
        {
            cand.Add("空腹", 1.5 * c.H * c.H);
            cand.Add("外食好き", 0.35 * c.R.Traits.Sociability);
            cand.Add("出かける手間", -0.08);
            if (c.Weather == WeatherKind.Rain) TownTuning.Distance(c, cand); else AddDistance(c, cand); // 2026-12-08 塊E：雨の日は距離の減点が2倍
        }

        public override void Perform(DecisionContext c, double minutes)
        {
            c.R.Hunger = Clamp(c.R.Hunger - Tuning.EatOutRate * minutes);
        }

        public override string Completed(DecisionContext c)
        {
            if (c.R.Hunger <= 5) return "満腹になった";
            if (!c.R.Target.IsOpen(c.Time)) return "閉店で店を出た";
            return null;
        }

        public override string Invalidated(DecisionContext c)
        {
            // 向かっている途中で閉まった（着いてから閉まった場合は Completed で食事を終える）
            if (c.R.Traveling && !c.R.Target.IsOpen(c.Time)) return c.R.Target.Name + "が閉まった";
            return null;
        }
    }

    /// <summary>働く（職場）。職場の開いている時間に、1日8時間まで。</summary>
    public sealed class WorkAction : ActionDef
    {
        public override ActionKind Kind => ActionKind.Work;
        public override string Label => "働く";
        public override string DoingLabel => "仕事中";
        public override double MinMinutes => 60;

        public override Place TargetFor(Resident r, World w) => r.Workplace;

        public override string Unavailable(DecisionContext c, Place target, out bool closedByHours)
        {
            closedByHours = false;
            if (c.R.IsChild) return "子ども（働かない）";
            if (c.R.WorkedMinutesToday >= Tuning.WorkMinutesPerDay) return "今日の分は終えた";
            closedByHours = true;
            if (target.Hours != null && target.Hours.IsClosedDay(c.Time)) return "今日は休み（" + target.Name + "は" + target.Hours.ClosedDaysText() + "が休み）"; // 2026-12-08 塊E
            if (!target.IsOpen(c.Time)) return target.Name + "は閉まっている（" + target.Hours + "）";
            closedByHours = false;
            return null;
        }

        public override void Score(DecisionContext c, Candidate cand)
        {
            double d = c.R.Traits.Diligence;
            double hour = c.Hour;
            if (hour >= 9 && hour < 17) cand.Add("勤務時間", 0.45 + 0.35 * d);
            else if (hour >= 7.5 && hour < 9) cand.Add("始業前", 0.15 + 0.45 * d);
            else if (hour >= 17 && hour < 19) cand.Add("終業後", -0.05 + 0.35 * d);
            else cand.Add("時間外", -0.5);
            cand.Add("残りの仕事", 0.25 * (1 - c.R.WorkedMinutesToday / Tuning.WorkMinutesPerDay));
            if (c.F > 0.1) cand.Add("疲労", -0.55 * c.F * c.F);
            if (c.H > 0.1) cand.Add("空腹", -0.6 * c.H * c.H);
            AddDistance(c, cand);
        }

        public override void Perform(DecisionContext c, double minutes)
        {
            AwakeTick(c.R, minutes, Tuning.HungerWork, Tuning.FatigueWorkFactor);
            c.R.WorkedMinutesToday += minutes;
            if (c.Sim.Settings.TownLife) c.R.Boredom = Clamp(c.R.Boredom + TownTuning.BoredomWork * minutes); // 2026-12-08 塊E（街の暮らしだけ）
        }

        public override string Completed(DecisionContext c)
        {
            if (c.R.WorkedMinutesToday >= Tuning.WorkMinutesPerDay) return "今日の分を終えた";
            if (!c.R.Target.IsOpen(c.Time)) return "職場が閉まる時刻";
            return null;
        }

        public override string Invalidated(DecisionContext c)
        {
            if (c.R.Traveling && !c.R.Target.IsOpen(c.Time)) return c.R.Target.Name + "が閉まった";
            return null;
        }
    }

    /// <summary>家でくつろぐ（住宅）。ほかにすることがないときの行動。少しずつ疲れが取れる。</summary>
    public sealed class RestAction : ActionDef
    {
        public override ActionKind Kind => ActionKind.Rest;
        public override string Label => "家でくつろぐ";
        public override string DoingLabel => "くつろぎ中";
        public override double MinMinutes => 20;
        /// <summary>ほかにすることがないときの行動なので、切り替えの余裕を小さくする。</summary>
        public override double SwitchMargin => 0.10;

        public override Place TargetFor(Resident r, World w) => r.Home;

        public override void Score(DecisionContext c, Candidate cand)
        {
            cand.Add("基本", 0.15);
            cand.Add("疲労", 0.40 * c.F);
            AddDistance(c, cand);
        }

        public override void Perform(DecisionContext c, double minutes)
        {
            var r = c.R;
            r.Hunger = Clamp(r.Hunger + Tuning.HungerRest * minutes);
            r.Fatigue = Clamp(r.Fatigue - Tuning.FatigueRestRecover * minutes);
            if (c.Sim.Settings.TownLife) r.Boredom = Clamp(r.Boredom + TownTuning.BoredomRest * minutes); // 2026-12-08 塊E（街の暮らしだけ）
        }
    }

    /// <summary>散歩（歩道の網の、離れた点をくじで選んで歩き、少し眺めて終わる）。日中だけ。</summary>
    public sealed class StrollAction : ActionDef
    {
        public const double LookMinutes = 10;
        public const double MinDistance = 5;

        public override ActionKind Kind => ActionKind.Stroll;
        public override string Label => "散歩";
        public override string DoingLabel => "散歩（眺めている）";
        public override double MinMinutes => 5;

        public override Place TargetFor(Resident r, World w) => null;

        public override string Unavailable(DecisionContext c, Place target, out bool closedByHours)
        {
            closedByHours = false;
            double hour = c.Hour;
            if (hour < 7 || hour >= 20) return "暗い時間（散歩は7:00～20:00）";
            return null;
        }

        public override void Score(DecisionContext c, Candidate cand)
        {
            double hoursSince = (c.Time - c.R.LastStrollEnd) / 3600.0;
            cand.Add("基本", 0.05);
            cand.Add("気分転換", 0.60 * c.R.Traits.Curiosity * Math.Min(1.0, hoursSince / 4.0));
            if (c.R.Boredom > 0) cand.Add("退屈", 0.4 * c.R.Boredom / 100.0); // 2026-12-08 塊E（B-1 では退屈は0のまま）
            if (c.Weather == WeatherKind.Rain) cand.Add("雨", -TownTuning.RainPenalty);
            if (c.R.IsChild && SchoolAction.SchoolTime(c.Time)) cand.Add("学校の時間", -1.0);
            if (c.F > 0.1) cand.Add("疲労", -0.30 * c.F);
            if (c.H > 0.1) cand.Add("空腹", -0.5 * c.H * c.H);
        }

        public override void Perform(DecisionContext c, double minutes)
        {
            AwakeTick(c.R, minutes, Tuning.HungerAwake, 1.0);
            c.R.Boredom = Clamp(c.R.Boredom - TownTuning.BoredomLeisureRecover * minutes); // 2026-12-08 塊E
        }

        public override string Completed(DecisionContext c) =>
            c.R.MinutesPerforming(c.Time) >= LookMinutes ? "散歩の行き先で眺め終えた" : null;
    }
}
