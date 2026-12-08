using System;
using System.Collections.Generic;
using System.Text;

namespace PixelCity.Behavior
{
    public enum PlaceKind
    {
        Home,
        Work,
        Restaurant,
        // 2026-12-08 重さの対策と作り込みの見本 塊E：行き先としての場所（建物ではない）
        /// <summary>座る場所（公園と広場のベンチ、カフェのテラスと屋上の席）。</summary>
        Seat,
        /// <summary>公園の中の、立って過ごす場所。</summary>
        Park,
        /// <summary>バス停。</summary>
        BusStop,
    }

    /// <summary>営業時間（その日の 0:00 からの分の範囲の並び。日をまたぐ範囲は使わない）。</summary>
    public sealed class OpeningHours
    {
        readonly List<(int from, int to)> _ranges = new List<(int from, int to)>();
        /// <summary>休みの曜日（ビット。1＜＜0＝月 … 1＜＜6＝日）。2026-12-08 塊E。</summary>
        int _closedDays;

        public OpeningHours ClosedOn(params int[] weekdays) { foreach (var d in weekdays) _closedDays |= 1 << d; return this; }
        public bool HasClosedDays => _closedDays != 0;
        /// <summary>その日が休みの曜日か。</summary>
        public bool IsClosedDay(long t) => (_closedDays & (1 << GameTime.Weekday(t))) != 0;
        public string ClosedDaysText()
        {
            var names = new List<string>();
            for (int d = 0; d < 7; d++) if ((_closedDays & (1 << d)) != 0) names.Add(GameTime.WeekdayNames[d]);
            return string.Join("・", names);
        }

        public OpeningHours Add(int fromHour, int fromMinute, int toHour, int toMinute)
        {
            _ranges.Add((fromHour * 60 + fromMinute, toHour * 60 + toMinute));
            return this;
        }

        public bool IsOpen(long t) => MinutesUntilClose(t) > 0;

        /// <summary>閉まるまでの分。閉まっていれば 0。</summary>
        public int MinutesUntilClose(long t)
        {
            if (IsClosedDay(t)) return 0;
            int m = GameTime.MinuteOfDay(t);
            foreach (var r in _ranges)
                if (m >= r.from && m < r.to) return r.to - m;
            return 0;
        }

        /// <summary>次に開く時刻（その日の分）。今日はもう開かなければ -1。</summary>
        public int NextOpeningMinute(long t)
        {
            if (IsClosedDay(t)) return -1;
            int m = GameTime.MinuteOfDay(t);
            int best = -1;
            foreach (var r in _ranges)
                if (r.from > m && (best < 0 || r.from < best)) best = r.from;
            return best;
        }

        public override string ToString()
        {
            var sb = new StringBuilder();
            foreach (var r in _ranges)
            {
                if (sb.Length > 0) sb.Append("、");
                sb.Append(r.from / 60).Append(':').Append((r.from % 60).ToString("00"))
                  .Append('～').Append(r.to / 60).Append(':').Append((r.to % 60).ToString("00"));
            }
            if (_closedDays != 0) sb.Append("、休み：").Append(ClosedDaysText());
            return sb.ToString();
        }
    }

    /// <summary>
    /// 建物（住宅、職場、飲食店）。住民は建物の中には入らず、入口の前の決まった位置（席）に立つ。
    /// 灰色の箱の中に隠すと、画面で「今なにをしているか」が見えなくなるため。
    /// </summary>
    public sealed class Place
    {
        public int Id;
        public string Name;
        public PlaceKind Kind;
        public Vec2 Center;
        /// <summary>建物の大きさ（x、z、マス）。</summary>
        public Vec2 Size;
        public double Height;
        /// <summary>入口（建物の外側、歩道の網の点）。</summary>
        public int DoorNode;
        public Vec2 Door;
        /// <summary>入口から外へ向かう向き（長さ1）。</summary>
        public Vec2 Outward;
        /// <summary>営業時間。null は いつでも使える。</summary>
        public OpeningHours Hours;

        public bool IsOpen(long t) => Hours == null || Hours.IsOpen(t);

        // ---- 2026-12-08 塊E：行き先としての場所 ----
        /// <summary>買い物ができる（大きな店、パン屋、花屋、本屋）。</summary>
        public bool Shop;
        /// <summary>座る場所（席に座った絵で見せる）。Door は座る所の中心、Outward は座った人が向く向き。</summary>
        public bool Sitting;
        /// <summary>席の数と間隔（Seat、BusStop。0なら建物の入口の前の5つの立つ位置）。</summary>
        public int Seats;
        public double SeatSpacing = 0.18;
        /// <summary>席がテーブルを囲む（カフェの席）。座った人はテーブル（Door）の方を向く。</summary>
        public bool FaceCenter;
        /// <summary>地面からの高さ（屋上の席）。そこまでの最後の道のりは、建物の中の扱い（画面では隠す）。</summary>
        public double Elevation;
        /// <summary>入口の前の席の位置。席の番号は住民の番号から決める（同じ席に2人が立たないように）。</summary>
        public Vec2 SlotPosition(int slot)
        {
            if (Seats > 0)
            {
                // 座る場所・バス停：Door を中心に、Outward に直交する向きへ並ぶ（テーブルの席は Outward の向きの両側）
                var side = FaceCenter ? Outward : new Vec2(-Outward.Z, Outward.X);
                int k = ((slot % Seats) + Seats) % Seats;
                double o = FaceCenter ? (k % 2 == 0 ? -1 : 1) * SeatSpacing : (k - (Seats - 1) * 0.5) * SeatSpacing;
                return Door + side * o;
            }
            var along = new Vec2(-Outward.Z, Outward.X);
            double offset = ((slot % 5) - 2) * 0.32;
            return Door + Outward * 0.22 + along * offset;
        }

        public override string ToString() => Name;
    }
}
