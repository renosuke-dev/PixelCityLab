using System;
using System.Collections.Generic;

namespace PixelCity.Behavior
{
    /// <summary>
    /// 街の暮らしで足した行動（2026-12-08 重さの対策と作り込みの見本 塊E）。今ある建物と場所（公園のベンチ、カフェの席、広場）を行き先にする。
    /// 新しい欲求は2つ：退屈（家でくつろぐ・働くと増え、出かけると減る）と、買い物の必要（1日に約50ずつ増え、買い物で減る）。
    /// 性格の効き方：好奇心→公園・散歩、外食好き→カフェ・人に会う、勤勉→働く（前と同じ）。
    /// 雨の日：公園・テラスの席・散歩の点数を下げ、店と外食は近い所を選びやすくする（距離の減点を2倍）。
    /// </summary>
    public static class TownTuning
    {
        public const double BoredomRest = 0.08, BoredomWork = 0.03, BoredomAwake = 0.02;
        public const double BoredomLeisureRecover = 1.0;
        public const double ShoppingNeedPerMinute = 0.035;
        public const double ShopMinutes = 20, ParkMinutes = 40, CafeMinutes = 40, MeetMinutes = 45;
        public const double RainPenalty = 0.6;

        public static double Bored(DecisionContext c) => c.R.Boredom / 100.0;
        public static bool Rain(DecisionContext c) => c.Weather == WeatherKind.Rain;
        public static bool Holiday(DecisionContext c) => GameTime.IsHoliday(c.Time);

        /// <summary>出かける行動の距離の減点（雨の日は2倍）。</summary>
        public static void Distance(DecisionContext c, Candidate cand)
        {
            if (cand.Target == null) return;
            double minutes = c.TravelMinutes(cand.Target);
            if (minutes > 0.5) cand.Add(Rain(c) ? "距離（雨）" : "距離", -Tuning.DistancePerMinute * minutes * (Rain(c) ? 2.0 : 1.0));
        }

        /// <summary>出かけている間の状態の変化（空腹・疲労は起きているときと同じ。退屈は減る）。</summary>
        public static void Leisure(DecisionContext c, double minutes, double fatigueFactor = 0.8)
        {
            var r = c.R;
            r.Hunger = Math.Min(100, r.Hunger + Tuning.HungerAwake * minutes);
            r.Fatigue = Math.Max(0, Math.Min(100, r.Fatigue + Tuning.FatigueAwake * fatigueFactor * Tuning.StaminaFactor(r) * minutes));
            r.Boredom = Math.Max(0, r.Boredom - BoredomLeisureRecover * minutes);
        }

        /// <summary>雨が、この行動を選んだあとに降り出したか（雨の中で選んだときは、雨を理由に終えない）。</summary>
        public static bool RainStartedSince(DecisionContext c) =>
            Rain(c) && c.Sim.Weather != null && c.Sim.Weather.At(c.R.ActionStart) != WeatherKind.Rain && c.R.MinutesPerforming(c.Time) >= 5;

        /// <summary>公園・カフェに、さっき行った（3時間で0になる減点。同じ所へ何度も通わないように）。</summary>
        public static void Recently(DecisionContext c, Candidate cand)
        {
            double hours = (c.Time - c.R.LastLeisureEnd) / 3600.0;
            if (hours < 3) cand.Add("さっき行った", -0.5 * (1 - hours / 3));
        }

        /// <summary>同じ点数の場所が並んだとき、住民ごとに好みを少し変える（種と住民の番号から決まる 0〜0.06）。</summary>
        public static double Taste(Resident r, Place p) => ((r.Id * 7919 + p.Id * 104729) % 1000) / 1000.0 * 0.06;
    }

    /// <summary>学校（子どもだけ。平日の 8:00〜15:00）。学校の建物はないので、家の中の扱い（画面では隠す）。</summary>
    public sealed class SchoolAction : ActionDef
    {
        public override ActionKind Kind => ActionKind.School;
        public override string Label => "学校";
        public override string DoingLabel => "学校（家の中の扱い）";
        public override bool CanBeOutscored => false;
        public override Place TargetFor(Resident r, World w) => r.Home;

        public static bool SchoolTime(long t) => !GameTime.IsHoliday(t) && GameTime.HourOfDay(t) >= 8 && GameTime.HourOfDay(t) < 15;

        public override string Unavailable(DecisionContext c, Place target, out bool closedByHours)
        {
            closedByHours = false;
            if (!c.R.IsChild) return "大人";
            if (GameTime.IsHoliday(c.Time)) return "休みの日";
            return SchoolTime(c.Time) ? null : "学校の時間の外（平日 8:00～15:00）";
        }

        public override void Score(DecisionContext c, Candidate cand) => cand.Add("学校の時間", 2.0);

        public override void Perform(DecisionContext c, double minutes) => AwakeTick(c.R, minutes, Tuning.HungerAwake, 1.0);

        public override string Completed(DecisionContext c) => SchoolTime(c.Time) ? null : "学校が終わった";
    }

    /// <summary>買い物（大きな店・パン屋・花屋・本屋）。開いている店のうち、距離と好みでいちばん良い店へ。</summary>
    public sealed class ShopAction : ActionDef
    {
        public override ActionKind Kind => ActionKind.Shop;
        public override string Label => "買い物";
        public override string DoingLabel => "買い物中";
        public override double MinMinutes => 10;

        public override Place TargetFor(Resident r, World w) => w.Shops.Count > 0 ? w.Shops[0] : null;

        public override Place TargetFor(DecisionContext c)
        {
            Place best = null; double bestScore = double.MinValue;
            foreach (var p in c.World.Shops)
            {
                if (!p.IsOpen(c.Time)) continue;
                double s = -c.TravelMinutes(p) * (TownTuning.Rain(c) ? 2.0 : 1.0) * Tuning.DistancePerMinute + TownTuning.Taste(c.R, p);
                if (s > bestScore) { bestScore = s; best = p; }
            }
            return best ?? TargetFor(c.R, c.World);
        }

        public override string Unavailable(DecisionContext c, Place target, out bool closedByHours)
        {
            closedByHours = false;
            if (c.R.IsChild) return "子ども";
            if (c.R.ShoppingNeed < 30) return "買う物がない";
            closedByHours = true;
            if (target == null || !target.IsOpen(c.Time)) return "開いている店がない";
            int left = target.Hours != null ? target.Hours.MinutesUntilClose(c.Time) : int.MaxValue;
            if (left < c.TravelMinutes(target) + 15) return target.Name + "はまもなく閉店";
            closedByHours = false;
            return null;
        }

        public override void Score(DecisionContext c, Candidate cand)
        {
            double n = c.R.ShoppingNeed / 100.0;
            cand.Add("買い物の必要", 1.0 * n * n);
            cand.Add("好奇心", 0.10 * c.R.Traits.Curiosity);
            if (c.F > 0.3) cand.Add("疲労", -0.4 * c.F * c.F);
            if (c.H > 0.4) cand.Add("空腹", -0.5 * c.H * c.H);
            TownTuning.Distance(c, cand);
        }

        public override void Perform(DecisionContext c, double minutes)
        {
            TownTuning.Leisure(c, minutes, 1.0);
            c.R.ShoppingNeed = Math.Max(0, c.R.ShoppingNeed - 3.0 * minutes);
        }

        public override string Completed(DecisionContext c)
        {
            if (c.R.MinutesPerforming(c.Time) >= TownTuning.ShopMinutes || c.R.ShoppingNeed <= 2) return "買い物を終えた";
            if (!c.R.Target.IsOpen(c.Time)) return "閉店で店を出た";
            return null;
        }

        public override string Invalidated(DecisionContext c) => c.R.Traveling && !c.R.Target.IsOpen(c.Time) ? c.R.Target.Name + "が閉まった" : null;
    }

    /// <summary>公園で過ごす（ベンチに座る・芝生の小道に立つ）。日中だけ。雨の日は選びにくい。</summary>
    public sealed class ParkAction : ActionDef
    {
        public override ActionKind Kind => ActionKind.Park;
        public override string Label => "公園で過ごす";
        public override string DoingLabel => "公園";
        public override double MinMinutes => 15;

        public override Place TargetFor(Resident r, World w) => w.Parks.Count > 0 ? w.Parks[0] : null;

        public override Place TargetFor(DecisionContext c)
        {
            Place best = null; double bestScore = double.MinValue;
            foreach (var p in c.World.Parks)
            {
                double s = -c.TravelMinutes(p) * Tuning.DistancePerMinute + TownTuning.Taste(c.R, p);
                if (s > bestScore) { bestScore = s; best = p; }
            }
            return best;
        }

        public override string Unavailable(DecisionContext c, Place target, out bool closedByHours)
        {
            closedByHours = false;
            if (target == null) return "公園がない";
            if (c.R.IsChild && SchoolAction.SchoolTime(c.Time)) return "学校の時間";
            double h = c.Hour;
            return h < 7 || h >= 19 ? "暗い時間（公園は7:00～19:00）" : null;
        }

        public override void Score(DecisionContext c, Candidate cand)
        {
            cand.Add("好奇心", 0.35 * c.R.Traits.Curiosity);
            cand.Add("退屈", 0.6 * TownTuning.Bored(c));
            if (TownTuning.Holiday(c)) cand.Add("休みの日", 0.12);
            if (c.R.IsChild) cand.Add("子ども", 0.2);
            TownTuning.Recently(c, cand);
            if (TownTuning.Rain(c)) cand.Add("雨", -TownTuning.RainPenalty);
            if (c.F > 0.4) cand.Add("疲労", -0.3 * c.F);
            if (c.H > 0.3) cand.Add("空腹", -0.5 * c.H * c.H);
            TownTuning.Distance(c, cand);
        }

        public override void Perform(DecisionContext c, double minutes) => TownTuning.Leisure(c, minutes, c.R.At != null && c.R.At.Sitting ? 0.2 : 0.8);

        public override string Completed(DecisionContext c)
        {
            if (c.R.MinutesPerforming(c.Time) >= TownTuning.ParkMinutes * (0.7 + 0.6 * c.R.Traits.Curiosity)) return "公園で過ごし終えた";
            if (c.Hour >= 19) return "暗くなった";
            if (TownTuning.RainStartedSince(c)) return "雨が降ってきた";
            return null;
        }
    }

    /// <summary>カフェで過ごす（テラスと屋上の席。食事とは別の、くつろぐ行動）。カフェの営業時間だけ。</summary>
    public sealed class CafeAction : ActionDef
    {
        public override ActionKind Kind => ActionKind.Cafe;
        public override string Label => "カフェで過ごす";
        public override string DoingLabel => "カフェ";
        public override double MinMinutes => 15;

        public override Place TargetFor(Resident r, World w) => w.CafeSeats.Count > 0 ? w.CafeSeats[0] : null;

        public override Place TargetFor(DecisionContext c)
        {
            Place best = null; double bestScore = double.MinValue;
            foreach (var p in c.World.CafeSeats)
            {
                double s = TownTuning.Taste(c.R, p) + (p.Elevation > 0 && !TownTuning.Rain(c) ? 0.02 : 0);
                if (s > bestScore) { bestScore = s; best = p; }
            }
            return best;
        }

        public override string Unavailable(DecisionContext c, Place target, out bool closedByHours)
        {
            closedByHours = false;
            if (target == null) return "カフェの席がない";
            if (c.R.IsChild) return "子ども";
            closedByHours = true;
            int left = target.Hours != null ? target.Hours.MinutesUntilClose(c.Time) : int.MaxValue;
            if (left <= 0) return target.Name + "は閉店中（" + target.Hours + "）";
            if (left < c.TravelMinutes(target) + 20) return target.Name + "はまもなく閉店";
            closedByHours = false;
            return null;
        }

        public override void Score(DecisionContext c, Candidate cand)
        {
            cand.Add("外食好き", 0.35 * c.R.Traits.Sociability);
            cand.Add("退屈", 0.5 * TownTuning.Bored(c));
            if (TownTuning.Holiday(c)) cand.Add("休みの日", 0.08);
            if (TownTuning.Rain(c)) cand.Add("雨（外の席）", -TownTuning.RainPenalty);
            TownTuning.Recently(c, cand);
            if (c.H > 0.4) cand.Add("空腹", -0.5 * c.H * c.H);
            if (c.F > 0.5) cand.Add("疲労", -0.2 * c.F);
            TownTuning.Distance(c, cand);
        }

        public override void Perform(DecisionContext c, double minutes) => TownTuning.Leisure(c, minutes, 0.2);

        public override string Completed(DecisionContext c)
        {
            if (c.R.MinutesPerforming(c.Time) >= TownTuning.CafeMinutes) return "カフェで過ごし終えた";
            if (!c.R.Target.IsOpen(c.Time)) return "閉店で席を立った";
            if (TownTuning.RainStartedSince(c)) return "雨が降ってきた";
            return null;
        }

        public override string Invalidated(DecisionContext c) => c.R.Traveling && !c.R.Target.IsOpen(c.Time) ? c.R.Target.Name + "が閉まった" : null;
    }

    /// <summary>
    /// 人に会う：知り合いの組（住民の割り当てのときに決める）が、その日の予定（時刻と場所）に合わせて、同じ場所へ行き、並んで立つか座る。
    /// 会話の中身は作らない。予定は MeetPlanner が日ごとに決める（休みの日は昼過ぎ、平日は夕方。雨の日はカフェの前）。
    /// </summary>
    public sealed class MeetAction : ActionDef
    {
        public override ActionKind Kind => ActionKind.Meet;
        public override string Label => "人に会う";
        public override string DoingLabel => "人に会っている";
        public override bool CanBeOutscored => false;
        public const double EarlyMinutes = 40, LateMinutes = 30, WaitMinutes = 30;

        public override Place TargetFor(Resident r, World w) => r.Meet?.Place;

        public override string Unavailable(DecisionContext c, Place target, out bool closedByHours)
        {
            closedByHours = false;
            var m = c.R.Meet;
            if (m == null || m.Day != GameTime.Day(c.Time)) return "今日は会う予定がない";
            if (m.Done) return "今日はもう会った";
            double dt = (m.Time - c.Time) / 60.0; // 分（正なら前）
            if (dt > EarlyMinutes + c.TravelMinutes(target)) return "約束の時刻（" + GameTime.Clock(m.Time) + "）はまだ先";
            if (dt < -LateMinutes) return "約束の時刻を過ぎた";
            if (target.Hours != null && !target.IsOpen(c.Time)) { closedByHours = true; return target.Name + "は閉まっている"; }
            return null;
        }

        public override void Score(DecisionContext c, Candidate cand)
        {
            cand.Add("約束", 1.1);
            cand.Add("外食好き", 0.2 * c.R.Traits.Sociability);
            if (c.H > 0.6) cand.Add("空腹", -0.6 * c.H * c.H);
            if (c.F > 0.6) cand.Add("疲労", -0.4 * c.F * c.F);
        }

        public override void Perform(DecisionContext c, double minutes) => TownTuning.Leisure(c, minutes, c.R.At != null && c.R.At.Sitting ? 0.2 : 0.8);

        public override string Completed(DecisionContext c)
        {
            var r = c.R; var m = r.Meet; var p = m.Partner;
            bool together = p.Action != null && p.Action.Kind == ActionKind.Meet && !p.Traveling && p.At == r.At;
            if (together)
            {
                if (m.TogetherSince < 0) m.TogetherSince = c.Time;
                if (c.Time - m.TogetherSince >= TownTuning.MeetMinutes * 60) { m.Done = true; return "会い終えた（" + p.Name + "）"; }
                return null;
            }
            if (r.MinutesPerforming(c.Time) >= WaitMinutes && m.TogetherSince < 0) { m.Done = true; return p.Name + "が来なかった"; }
            if (m.TogetherSince >= 0) { m.Done = true; return p.Name + "が帰った"; }
            return null;
        }
    }

    /// <summary>会う予定（1人分。組の2人は同じ時刻・同じ場所）。</summary>
    public sealed class MeetPlan
    {
        public int Day;
        public long Time;
        public Place Place;
        public Resident Partner;
        public bool Done;
        /// <summary>2人がそろった時刻（そろっていなければ −1）。</summary>
        public long TogetherSince = -1;
    }
}
