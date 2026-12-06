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
    }

    /// <summary>営業時間（その日の 0:00 からの分の範囲の並び。日をまたぐ範囲は使わない）。</summary>
    public sealed class OpeningHours
    {
        readonly List<(int from, int to)> _ranges = new List<(int from, int to)>();

        public OpeningHours Add(int fromHour, int fromMinute, int toHour, int toMinute)
        {
            _ranges.Add((fromHour * 60 + fromMinute, toHour * 60 + toMinute));
            return this;
        }

        public bool IsOpen(long t) => MinutesUntilClose(t) > 0;

        /// <summary>閉まるまでの分。閉まっていれば 0。</summary>
        public int MinutesUntilClose(long t)
        {
            int m = GameTime.MinuteOfDay(t);
            foreach (var r in _ranges)
                if (m >= r.from && m < r.to) return r.to - m;
            return 0;
        }

        /// <summary>次に開く時刻（その日の分）。今日はもう開かなければ -1。</summary>
        public int NextOpeningMinute(long t)
        {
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

        /// <summary>入口の前の席の位置。席の番号は住民の番号から決める（同じ席に2人が立たないように）。</summary>
        public Vec2 SlotPosition(int slot)
        {
            var along = new Vec2(-Outward.Z, Outward.X);
            double offset = ((slot % 5) - 2) * 0.32;
            return Door + Outward * 0.22 + along * offset;
        }

        public override string ToString() => Name;
    }
}
