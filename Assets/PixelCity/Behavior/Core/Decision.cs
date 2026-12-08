using System.Collections.Generic;
using System.Text;

namespace PixelCity.Behavior
{
    /// <summary>点数の内訳の1項目（例：「空腹 +0.62」）。</summary>
    public readonly struct ScoreTerm
    {
        public readonly string Label;
        public readonly double Value;

        public ScoreTerm(string label, double value)
        {
            Label = label;
            Value = value;
        }

        public override string ToString() => Label + (Value >= 0 ? "+" : "") + Value.ToString("0.00");
    }

    /// <summary>行動の候補1つと、その点数。</summary>
    public sealed class Candidate
    {
        public readonly ActionDef Action;
        public readonly Place Target;
        public readonly List<ScoreTerm> Terms = new List<ScoreTerm>();
        public double Total;
        /// <summary>選べない理由（選べるときは null）。</summary>
        public string UnavailableReason;
        /// <summary>選べない理由が「営業時間の外」か。E3 の印に使う。</summary>
        public bool ClosedByHours;
        /// <summary>いつもの行き先が閉まっていて、別の行き先にした（理由。なければ null）。E3 の印（2026-12-08 塊E）。</summary>
        public string ClosedRedirect;

        public Candidate(ActionDef action, Place target)
        {
            Action = action;
            Target = target;
        }

        public bool Available => UnavailableReason == null;

        public void Add(string label, double value)
        {
            Terms.Add(new ScoreTerm(label, value));
            Total += value;
        }

        /// <summary>「外食 0.81（空腹+0.62 外食好き+0.27 距離-0.08）」の形。</summary>
        public string Describe(bool withTerms = true)
        {
            var sb = new StringBuilder();
            sb.Append(Action.Label).Append(' ').Append(Total.ToString("0.00"));
            if (withTerms && Terms.Count > 0)
            {
                sb.Append("（");
                for (int i = 0; i < Terms.Count; i++)
                {
                    if (i > 0) sb.Append(' ');
                    sb.Append(Terms[i]);
                }
                sb.Append("）");
            }
            return sb.ToString();
        }

        /// <summary>内訳のうち、絶対値の大きいものから n 個（画面の短い理由に使う）。</summary>
        public string TopTerms(int n)
        {
            var sorted = new List<ScoreTerm>(Terms);
            sorted.Sort((a, b) => System.Math.Abs(b.Value).CompareTo(System.Math.Abs(a.Value)));
            var sb = new StringBuilder();
            for (int i = 0; i < sorted.Count && i < n; i++)
            {
                if (i > 0) sb.Append(' ');
                sb.Append(sorted[i]);
            }
            return sb.ToString();
        }
    }

    /// <summary>なぜ判断したか。</summary>
    public enum DecisionTrigger
    {
        /// <summary>シミュレーションの開始。</summary>
        Start,
        /// <summary>前の行動が終わった。</summary>
        Completed,
        /// <summary>行き先が使えなくなった（閉店など）。</summary>
        TargetUnavailable,
        /// <summary>続けている行動より、はっきり点数の高い行動が出てきた。</summary>
        Outscored,
    }

    /// <summary>判断1回の記録。行動を選び直したときだけ作る（続けると決めた考えは記録しない）。</summary>
    public sealed class Decision
    {
        public long Time;
        public Resident Resident;
        public string Where;
        public DecisionTrigger Trigger;
        public string TriggerDetail;
        public ActionDef Previous;
        public Candidate Chosen;
        public List<Candidate> Candidates;
        public double Hunger;
        public double Fatigue;
        /// <summary>選んだ行動の行き先までの道のり（マス）。その場で始めたときは 0。</summary>
        public double RouteLength;

        /// <summary>営業時間の外で選べなかった候補のうち、開いていれば一番だったもの（なければ null）。E3 の印。</summary>
        public Candidate ClosedWinner
        {
            get
            {
                Candidate bestAll = null;
                foreach (var c in Candidates)
                    if (bestAll == null || c.Total > bestAll.Total) bestAll = c;
                return bestAll != null && !bestAll.Available && bestAll.ClosedByHours ? bestAll : null;
            }
        }

        public bool Switched => Previous != Chosen.Action;

        public string TriggerText
        {
            get
            {
                switch (Trigger)
                {
                    case DecisionTrigger.Start: return "開始";
                    case DecisionTrigger.Completed: return "終わった：" + TriggerDetail;
                    case DecisionTrigger.TargetUnavailable: return "中断：" + TriggerDetail;
                    case DecisionTrigger.Outscored: return "切り替え：" + TriggerDetail;
                }
                return "";
            }
        }
    }
}
