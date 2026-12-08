using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace PixelCity.Behavior
{
    /// <summary>
    /// シミュレーションを決まった日数だけ動かし、判断の記録と、E2〜E4 の確認に使う数をまとめる。
    /// テストと、行動の記録（Docs/B-1_行動の記録_*.md）の両方がこれを使う。
    /// </summary>
    public sealed class BehaviorRecord
    {
        /// <summary>E2 とみなす「同じ時刻」の幅（分）。</summary>
        public const int SameTimeWindowMinutes = 10;
        /// <summary>E4 で「短すぎる行動」とみなす長さ（分）。</summary>
        public const int ShortActionMinutes = 10;

        public sealed class E2Scene
        {
            public Decision A;
            public Decision B;
        }

        public sealed class DayStats
        {
            public string Resident;
            public int Day;
            public int Decisions;
            public int Switches;
            public int Outscored;
            public int Interrupted;
            public int ShortActions;
            public int ABA;
            public double LongestGapMinutes;
            public double Walked;
            public readonly Dictionary<ActionKind, double> MinutesByAction = new Dictionary<ActionKind, double>();
        }

        public readonly Simulation Sim;
        public readonly int Days;
        public readonly long EndTime;
        public readonly List<Decision> Decisions;
        public readonly List<E2Scene> E2 = new List<E2Scene>();
        public readonly List<Decision> E3 = new List<Decision>();
        public readonly List<DayStats> Stats = new List<DayStats>();
        /// <summary>移動中なのに位置が変わらなかった回数（E4：止まったまま動かない）。</summary>
        public int StuckSteps;

        public BehaviorRecord(SimulationSettings settings, int days) : this(LabLayout.CreateSimulation(settings), days, null) { }

        /// <summary>B-2（2026-12-08）：作ってあるシミュレーションを、step（null なら Sim.Step）で days 日分進めて記録する。街の車も一緒に進めるときに使う。</summary>
        public BehaviorRecord(Simulation sim, int days, System.Action step)
        {
            Days = days;
            Sim = sim;
            EndTime = GameTime.SecondsPerDay * days;
            if (step == null) step = Sim.Step;

            var last = new Vec2[Sim.Residents.Count];
            var wasTraveling = new bool[Sim.Residents.Count];
            while (Sim.Time < EndTime)
            {
                for (int i = 0; i < last.Length; i++)
                {
                    last[i] = Sim.Residents[i].Position;
                    wasTraveling[i] = Sim.Residents[i].Traveling;
                }
                step();
                for (int i = 0; i < last.Length; i++)
                {
                    // 前の計算から移動中だったのに、位置が変わっていなければ「止まっている」
                    var r = Sim.Residents[i];
                    if (r.Bus == BusPhase.Waiting || r.Bus == BusPhase.Riding) continue; // バス停で待つ・乗っている（2026-12-08 塊E）
                    if (wasTraveling[i] && r.Traveling && Vec2.Distance(last[i], r.Position) < 1e-9) StuckSteps++;
                }
            }
            Decisions = Sim.Log;
            FindE2();
            FindE3();
            ComputeStats();
        }

        public static BehaviorRecord Run(ulong seed, int days) => new BehaviorRecord(new SimulationSettings { Seed = seed }, days);

        void FindE2()
        {
            for (int i = 0; i < Decisions.Count; i++)
            {
                var a = Decisions[i];
                if (a.Where == "移動中") continue;
                for (int j = i + 1; j < Decisions.Count; j++)
                {
                    var b = Decisions[j];
                    if (b.Time - a.Time > SameTimeWindowMinutes * 60) break;
                    if (b.Resident == a.Resident || b.Where != a.Where) continue;
                    if (b.Chosen.Action == a.Chosen.Action) continue;
                    E2.Add(new E2Scene { A = a, B = b });
                }
            }
        }

        void FindE3()
        {
            foreach (var d in Decisions)
                if (d.ClosedWinner != null || d.Trigger == DecisionTrigger.TargetUnavailable || d.Chosen.ClosedRedirect != null) E3.Add(d); // 2026-12-08 塊E：いつもの店が閉まっていて、別の店へ
        }

        public bool IsE2(Decision d) => E2.Any(s => s.A == d || s.B == d);
        public bool IsE3(Decision d) => E3.Contains(d);

        /// <summary>判断ごとの行動の長さ（分）。次の判断まで（最後は記録の終わりまで）。</summary>
        public double DurationMinutes(Decision d)
        {
            int index = Decisions.IndexOf(d);
            for (int i = index + 1; i < Decisions.Count; i++)
                if (Decisions[i].Resident == d.Resident) return (Decisions[i].Time - d.Time) / 60.0;
            return (EndTime - d.Time) / 60.0;
        }

        void ComputeStats()
        {
            foreach (var r in Sim.Residents)
            {
                var mine = Decisions.Where(d => d.Resident == r).ToList();
                for (int day = 1; day <= Days; day++)
                {
                    long dayStart = GameTime.At(day, 0);
                    long dayEnd = dayStart + GameTime.SecondsPerDay;
                    var s = new DayStats { Resident = r.Name, Day = day };
                    var today = mine.Where(d => d.Time >= dayStart && d.Time < dayEnd).ToList();
                    s.Decisions = today.Count;
                    s.Switches = today.Count(d => d.Switched);
                    s.Outscored = today.Count(d => d.Trigger == DecisionTrigger.Outscored);
                    s.Interrupted = today.Count(d => d.Trigger == DecisionTrigger.TargetUnavailable);

                    // 行動の長さ・空白・A→B→A は、その日に始まった判断で数える
                    long prev = dayStart;
                    foreach (var d in today)
                    {
                        s.LongestGapMinutes = Math.Max(s.LongestGapMinutes, (d.Time - prev) / 60.0);
                        prev = d.Time;
                        double dur = DurationMinutes(d);
                        if (dur < ShortActionMinutes && d.Trigger != DecisionTrigger.Start) s.ShortActions++;
                    }
                    s.LongestGapMinutes = Math.Max(s.LongestGapMinutes, (Math.Min(dayEnd, EndTime) - prev) / 60.0);

                    for (int i = 0; i + 2 < mine.Count; i++)
                    {
                        var a = mine[i];
                        var b = mine[i + 1];
                        var c = mine[i + 2];
                        if (a.Time < dayStart || a.Time >= dayEnd) continue;
                        if (a.Chosen.Action == c.Chosen.Action && b.Chosen.Action != a.Chosen.Action && (c.Time - a.Time) <= 30 * 60)
                            s.ABA++;
                    }

                    // 行動ごとの時間（その日の範囲に切り取る）
                    for (int i = 0; i < mine.Count; i++)
                    {
                        long from = mine[i].Time;
                        long to = i + 1 < mine.Count ? mine[i + 1].Time : EndTime;
                        long a = Math.Max(from, dayStart);
                        long b = Math.Min(to, dayEnd);
                        if (b <= a) continue;
                        var kind = mine[i].Chosen.Action.Kind;
                        s.MinutesByAction.TryGetValue(kind, out double m);
                        s.MinutesByAction[kind] = m + (b - a) / 60.0;
                    }
                    Stats.Add(s);
                }
            }
        }

        /// <summary>判断の結果だけを並べた文字列（E6：同じ種で同じになるかを比べる）。</summary>
        public string Fingerprint()
        {
            var sb = new StringBuilder();
            foreach (var d in Decisions)
            {
                sb.Append(d.Time).Append('|').Append(d.Resident.Id).Append('|').Append(d.Chosen.Action.Kind)
                  .Append('|').Append(d.Chosen.Target != null ? d.Chosen.Target.Name : "node" + d.Resident.TargetNode)
                  .Append('|').Append(d.Chosen.Total.ToString("R", CultureInfo.InvariantCulture)).Append('\n');
            }
            foreach (var r in Sim.Residents)
                sb.Append(r.Name).Append('@').Append(r.Position).Append(' ').Append(r.Hunger.ToString("R", CultureInfo.InvariantCulture))
                  .Append(' ').Append(r.Fatigue.ToString("R", CultureInfo.InvariantCulture)).Append('\n');
            return sb.ToString();
        }

        // ------------------------------------------------------------------
        // 文章（Markdown）

        static string Mark(BehaviorRecord rec, Decision d)
        {
            string m = "";
            if (rec.IsE2(d)) m += "【E2】";
            if (rec.IsE3(d)) m += "【E3】";
            return m;
        }

        static string Short(Decision d)
        {
            string target = d.Chosen.Target != null ? d.Chosen.Target.Name : "歩道";
            return d.Chosen.Action.Label + "（" + target + "）";
        }

        public string ToMarkdown(string title, string generatedBy)
        {
            var sb = new StringBuilder();
            sb.AppendLine("# " + title);
            sb.AppendLine();
            sb.AppendLine("- 作成：" + generatedBy);
            sb.AppendLine("- 条件：乱数の種 " + Sim.Settings.Seed + "、ゲーム内の " + Days + "日分（1日目 0:00 から " + Days + "日目 24:00 まで）。" +
                          "考える間隔 " + Sim.Settings.ThinkIntervalSeconds + "秒（ゲーム内）、1回の計算で " + Sim.Settings.StepSeconds + "秒進める。歩く速さ 1分あたり " + Sim.Settings.WalkSpeed + "マス。");
            sb.AppendLine("- 同じ種で作り直すと、同じ内容になります（E6。テスト `SameSeed_GivesSameDecisions` で確認）。");
            sb.AppendLine("- 開始の状態：全員が家で寝ている。空腹（25〜40）と疲労（45〜60）の初期値は、種から決める。");
            sb.AppendLine("- 営業時間：" + string.Join("、", Sim.World.Places.Where(p => p.Hours != null).Select(p => p.Name + " " + p.Hours)) + "。住宅はいつでも。");
            sb.AppendLine("- 印：【E2】＝同じ場所で" + SameTimeWindowMinutes + "分以内に、別の住民が別の行動を選んだ場面。" +
                          "【E3】＝店（または職場）が閉まっていたため、開いていれば一番だった行動を選べなかった場面、または向かう途中で閉まって選び直した場面。");
            sb.AppendLine("- 点数の見方：候補ごとに「合計（内訳）」。内訳の名前と式は `Assets/PixelCity/Behavior/Core/Actions.cs`。" +
                          "選べなかった候補は ×、その点数は「開いていれば」の値。");
            sb.AppendLine();

            sb.AppendLine("## 住民");
            sb.AppendLine();
            sb.AppendLine("| 名前 | 家 | 性格 | 寝る時間帯 | 特徴 |");
            sb.AppendLine("| --- | --- | --- | --- | --- |");
            for (int i = 0; i < Sim.Residents.Count; i++)
            {
                var r = Sim.Residents[i];
                var spec = LabLayout.Residents[i];
                sb.AppendLine("| " + r.Name + " | " + r.Home.Name + " | " + r.Traits.Describe() + " | " +
                              HourText(r.Traits.BedHour) + "～" + HourText(r.Traits.WakeHour) + " | " + spec.Note + " |");
            }
            sb.AppendLine();

            sb.AppendLine("## 要約：1日の流れ");
            sb.AppendLine();
            sb.AppendLine("時刻は行動を選んだ時刻（移動の時間を含む）。");
            sb.AppendLine();
            sb.AppendLine("| 住民 | 日 | 流れ |");
            sb.AppendLine("| --- | --- | --- |");
            foreach (var r in Sim.Residents)
                for (int day = 1; day <= Days; day++)
                {
                    long dayStart = GameTime.At(day, 0);
                    var parts = Decisions.Where(d => d.Resident == r && d.Time >= dayStart && d.Time < dayStart + GameTime.SecondsPerDay)
                        .Select(d => GameTime.Clock(d.Time) + " " + Short(d) + Mark(this, d));
                    sb.AppendLine("| " + r.Name + " | " + day + "日目 | " + string.Join(" → ", parts) + " |");
                }
            sb.AppendLine();

            sb.AppendLine("## E2：性格や状態の違いで、行動が分かれた場面");
            sb.AppendLine();
            if (E2.Count == 0) sb.AppendLine("なし。");
            else
            {
                sb.AppendLine("| 時刻 | 場所 | 住民と選んだ行動（空腹・疲労） | 決め手 |");
                sb.AppendLine("| --- | --- | --- | --- |");
                foreach (var s in E2)
                {
                    sb.AppendLine("| " + GameTime.Format(s.A.Time) + "／" + GameTime.Clock(s.B.Time) + " | " + s.A.Where + " | " +
                                  Who(s.A) + "<br>" + Who(s.B) + " | " + Contrast(s.A, s.B) + " |");
                }
            }
            sb.AppendLine();

            sb.AppendLine("## E3：店や職場が閉まっていて、別の行動を選んだ場面");
            sb.AppendLine();
            if (E3.Count == 0) sb.AppendLine("なし。");
            else
            {
                sb.AppendLine("| 時刻 | 住民 | 開いていれば選んだ行動 | 実際に選んだ行動 |");
                sb.AppendLine("| --- | --- | --- | --- |");
                foreach (var d in E3)
                {
                    var w = d.ClosedWinner;
                    string wanted = w != null ? w.Action.Label + " " + w.Total.ToString("0.00") + "（" + w.UnavailableReason + "）"
                                              : "（" + d.TriggerText + "）";
                    sb.AppendLine("| " + GameTime.Format(d.Time) + " | " + d.Resident.Name + " | " + wanted + " | " +
                                  d.Chosen.Action.Label + " " + d.Chosen.Total.ToString("0.00") + " |");
                }
            }
            sb.AppendLine();

            sb.AppendLine("## E4：切り替えの回数（1日あたり）");
            sb.AppendLine();
            sb.AppendLine("判断＝行動を選んだ回数。切り替え＝前と違う行動を選んだ回数。割り込み＝続けている行動より" +
                          "はっきり高い点数の行動が出て切り替えた回数。短い行動＝" + ShortActionMinutes + "分未満で終わった行動。" +
                          "A→B→A＝30分以内に元の行動へ戻った回数。最長の空白＝次の判断までの最長の時間（寝ている時間を含む）。");
            sb.AppendLine();
            sb.AppendLine("| 住民 | 日 | 判断 | 切り替え | 割り込み | 閉店で中断 | 短い行動 | A→B→A | 最長の空白 | 歩いた距離（マス） | 時間の使い方 |");
            sb.AppendLine("| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |");
            foreach (var s in Stats)
            {
                string use = string.Join("、", s.MinutesByAction.OrderByDescending(kv => kv.Value)
                    .Select(kv => Sim.GetAction(kv.Key).Label + GameTime.Duration(kv.Value)));
                sb.AppendLine("| " + s.Resident + " | " + s.Day + "日目 | " + s.Decisions + " | " + s.Switches + " | " + s.Outscored + " | " +
                              s.Interrupted + " | " + s.ShortActions + " | " + s.ABA + " | " + GameTime.Duration(s.LongestGapMinutes) + " | " +
                              WalkedOn(s) + " | " + use + " |");
            }
            sb.AppendLine();
            sb.AppendLine("- 移動中に位置が変わらなかった計算の回数：" + StuckSteps + "（0なら、歩いている途中で止まった住民はいない）。");
            sb.AppendLine("- 考えた回数（続けると決めた分を含む）：" + Sim.ThinkCount + "回。そのうち行動を選び直したのは " + Decisions.Count + "回。");
            sb.AppendLine();

            sb.AppendLine("## 判断の記録（すべて）");
            sb.AppendLine();
            foreach (var d in Decisions)
            {
                sb.AppendLine("### " + GameTime.Format(d.Time) + "　" + d.Resident.Name + " → " + Short(d) + Mark(this, d));
                sb.AppendLine();
                sb.AppendLine("- きっかけ：" + d.TriggerText + "。場所：" + d.Where + "。空腹 " + d.Hunger.ToString("0") + "、疲労 " + d.Fatigue.ToString("0") + "。");
                foreach (var c in d.Candidates.OrderByDescending(c => c.Total))
                {
                    string head = c == d.Chosen ? "**選んだ** " : c.Available ? "" : "× ";
                    string tail = c.Available ? "" : "　← " + c.UnavailableReason;
                    sb.AppendLine("  - " + head + c.Describe() + tail);
                }
                sb.AppendLine();
            }
            return sb.ToString();
        }

        double WalkedOnDay(string resident, int day)
        {
            // 歩いた距離は日ごとに分けて持っていないため、行動ごとの道のりから数える
            double total = 0;
            foreach (var d in Decisions)
            {
                if (d.Resident.Name != resident || GameTime.Day(d.Time) != day) continue;
                total += d.RouteLength;
            }
            return total;
        }

        string WalkedOn(DayStats s) => WalkedOnDay(s.Resident, s.Day).ToString("0");

        static string Who(Decision d) =>
            d.Resident.Name + "：" + d.Chosen.Action.Label + "（空腹" + d.Hunger.ToString("0") + "・疲労" + d.Fatigue.ToString("0") + "）";

        /// <summary>2人の判断で、点数の差がいちばん大きかった内訳の項目を示す。</summary>
        static string Contrast(Decision a, Decision b)
        {
            string Top(Decision d) => d.Chosen.Action.Label + "：" + d.Chosen.TopTerms(2);
            return d2(a.Resident.Name, Top(a)) + "<br>" + d2(b.Resident.Name, Top(b));
            string d2(string n, string t) => n + "の " + t;
        }

        static string HourText(double hour)
        {
            int h = (int)hour;
            int m = (int)Math.Round((hour - h) * 60);
            if (m == 60) { h++; m = 0; }
            return (h % 24) + ":" + m.ToString("00");
        }
    }
}
