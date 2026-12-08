using System.Collections.Generic;

namespace PixelCity.Behavior
{
    /// <summary>性格。どれも 0〜1。点数のどこに効くかは Actions.cs の各行動に書いてある。</summary>
    public sealed class Personality
    {
        /// <summary>勤勉さ：働くことの点数を上げる。早く出勤し、遅くまで残る。</summary>
        public double Diligence;
        /// <summary>外食好き：外食の点数を上げ、家で食べる点数を下げる。</summary>
        public double Sociability;
        /// <summary>体力：疲れのたまり方を遅くし、眠りで早く回復する。</summary>
        public double Stamina;
        /// <summary>好奇心：散歩の点数を上げる。</summary>
        public double Curiosity;
        /// <summary>夜型：寝る時刻と起きる時刻を遅らせる（1で約2時間）。</summary>
        public double NightOwl;

        /// <summary>夜（眠る時間帯）の始まり（時）。</summary>
        public double BedHour => 22.5 + 1.5 * NightOwl;
        /// <summary>夜（眠る時間帯）の終わり（時）。</summary>
        public double WakeHour => 6.0 + 2.0 * NightOwl;

        public string Describe() =>
            "勤勉" + Diligence.ToString("0.0") + "・外食好き" + Sociability.ToString("0.0") + "・体力" + Stamina.ToString("0.0") +
            "・好奇心" + Curiosity.ToString("0.0") + "・夜型" + NightOwl.ToString("0.0");
    }

    /// <summary>歩く道のり。点の並びと、それぞれの点の網の番号（網の外の点は -1）。</summary>
    public sealed class Route
    {
        public readonly List<Vec2> Points = new List<Vec2>();
        public readonly List<int> Nodes = new List<int>();
        int _segment;
        double _along;

        public void Add(Vec2 point, int node)
        {
            if (Points.Count > 0 && Vec2.Distance(Points[Points.Count - 1], point) < 1e-6) return;
            Points.Add(point);
            Nodes.Add(node);
        }

        public bool Arrived => _segment >= Points.Count - 1;
        /// <summary>最後の区間を歩いているか（屋上の席へ上がる途中を、建物の中の扱いにするため。2026-12-08 塊E）。</summary>
        public bool OnLastSegment => Points.Count >= 2 && _segment >= Points.Count - 2;

        public double TotalLength
        {
            get
            {
                double l = 0;
                for (int i = 1; i < Points.Count; i++) l += Vec2.Distance(Points[i - 1], Points[i]);
                return l;
            }
        }

        /// <summary>道のりに沿って distance だけ進み、今の位置を返す。</summary>
        public Vec2 Advance(double distance)
        {
            while (!Arrived && distance > 0)
            {
                double segLength = Vec2.Distance(Points[_segment], Points[_segment + 1]);
                double left = segLength - _along;
                if (distance < left)
                {
                    _along += distance;
                    distance = 0;
                }
                else
                {
                    distance -= left;
                    _segment++;
                    _along = 0;
                }
            }
            return Position;
        }

        public Vec2 Position
        {
            get
            {
                if (Points.Count == 0) return default;
                if (Arrived) return Points[Points.Count - 1];
                double segLength = Vec2.Distance(Points[_segment], Points[_segment + 1]);
                return segLength <= 0 ? Points[_segment] : Vec2.Lerp(Points[_segment], Points[_segment + 1], _along / segLength);
            }
        }

        /// <summary>途中で行き先を変えるとき、最初に向かう網の点（今いる線の先の点、なければ手前の点）。</summary>
        public int RejoinNode
        {
            get
            {
                if (Points.Count == 0) return -1;
                if (Arrived) return Nodes[Nodes.Count - 1];
                if (Nodes[_segment + 1] >= 0) return Nodes[_segment + 1];
                return Nodes[_segment];
            }
        }
    }

    /// <summary>住民1人の状態。</summary>
    public sealed class Resident
    {
        public int Id;
        public string Name;
        public Place Home;
        public Place Workplace;
        /// <summary>外食に行く店（B-2。null なら World.Restaurant。B-1 では使わない）。</summary>
        public Place Restaurant;
        public Personality Traits;
        public Rng Rng;

        /// <summary>空腹（0＝満腹、100＝とても空腹）。</summary>
        public double Hunger;
        /// <summary>疲労（0＝元気、100＝とても疲れている）。</summary>
        public double Fatigue;

        // ---- 2026-12-08 重さの対策と作り込みの見本 塊E ----
        /// <summary>退屈（0〜100）。家でくつろぐ・働くと増え、出かけると減る。</summary>
        public double Boredom;
        /// <summary>買い物の必要（0〜100）。1日に約50ずつ増え、買い物で減る。</summary>
        public double ShoppingNeed;
        /// <summary>子ども（働かない。平日の 8:00〜15:00 は学校＝家の中の扱い）。</summary>
        public bool IsChild;
        /// <summary>知り合い（会う予定の相手の候補）。</summary>
        public readonly List<Resident> Friends = new List<Resident>();
        /// <summary>今日の会う予定（なければ null）。</summary>
        public MeetPlan Meet;
        /// <summary>バスに乗る途中の段階（乗らないときは None）。</summary>
        public BusPhase Bus;
        public int BusFrom = -1, BusTo = -1;
        public long BusWaitSince;
        /// <summary>バスに乗った回数（記録用）。</summary>
        public int BusRides;

        // ---- 現在の目的 ----
        public ActionDef Action;
        /// <summary>行動をする場所（散歩では null）。</summary>
        public Place Target;
        /// <summary>散歩の行き先（網の点の番号）。散歩以外では -1。</summary>
        public int TargetNode = -1;
        public bool Traveling;
        public Route Route;
        /// <summary>今いる建物（移動中、散歩の行き先では null）。</summary>
        public Place At;
        /// <summary>建物の外で立っている網の点（散歩の行き先）。建物にいるときや移動中は -1。</summary>
        public int AtNode = -1;
        public Vec2 Position;

        /// <summary>今の行動を選んだ時刻。</summary>
        public long ActionStart;
        /// <summary>今の行動を、行き先で始めた時刻（移動中は -1）。</summary>
        public long PerformStart = -1;
        /// <summary>今の行動を選んだときの判断。画面の「理由」に出す。</summary>
        public Decision LastDecision;

        // ---- 行動の結果として残るもの ----
        public double WorkedMinutesToday;
        public int WorkDay;
        public long LastStrollEnd = long.MinValue / 2;
        /// <summary>公園・カフェで過ごし終えた時刻（2026-12-08 塊E）。</summary>
        public long LastLeisureEnd = long.MinValue / 2;
        public long NextThink;

        // ---- 記録用の数 ----
        public double WalkedDistance;

        public double MinutesPerforming(long now) => PerformStart < 0 ? 0 : (now - PerformStart) / 60.0;

        /// <summary>網の上で、今の位置にいちばん近い出発点。</summary>
        public int OriginNode(WalkGraph graph)
        {
            int n = -1;
            if (Traveling && Route != null) n = Route.RejoinNode;
            else if (At != null) n = At.DoorNode;
            else if (AtNode >= 0) n = AtNode;
            // 2026-12-08 塊E：道のりに網の点がない（同じ入口の席どうしを移るとき）ときは、いちばん近い網の点
            return n >= 0 ? n : graph.Nearest(Position);
        }

        /// <summary>画面に出す「今なにをしているか」。</summary>
        public string StatusText
        {
            get
            {
                if (Action == null) return "（考え中）";
                if (Traveling) return Action.Label + "（" + (Target != null ? Target.Name + "へ" : "") + "移動中）";
                return Action.DoingLabel + (At != null ? "（" + At.Name + "）" : "");
            }
        }

        public override string ToString() => Name;
    }
}

namespace PixelCity.Behavior
{
    /// <summary>バスに乗る途中の段階（2026-12-08 塊E）。ToStop：乗るバス停へ歩く、Waiting：バス停で待つ、Riding：乗っている（画面では隠す）。</summary>
    public enum BusPhase { None, ToStop, Waiting, Riding }
}
