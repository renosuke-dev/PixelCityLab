namespace PixelCity.Behavior
{
    /// <summary>
    /// ゲーム内の時刻。1日目の 0:00 からの経過秒（整数）で持つ。小数で持たないのは、何日進めても誤差が出ないようにするため。
    /// </summary>
    public static class GameTime
    {
        public const long SecondsPerMinute = 60;
        public const long SecondsPerHour = 3600;
        public const long SecondsPerDay = 86400;

        /// <summary>何日目か（1日目から数える）。</summary>
        public static int Day(long t) => (int)(t / SecondsPerDay) + 1;

        /// <summary>その日の 0:00 からの分。</summary>
        public static int MinuteOfDay(long t) => (int)((t % SecondsPerDay) / SecondsPerMinute);

        /// <summary>その日の時（小数。12.5 は 12:30）。</summary>
        public static double HourOfDay(long t) => (t % SecondsPerDay) / (double)SecondsPerHour;

        public static long At(int day, int hour, int minute = 0) =>
            (day - 1) * SecondsPerDay + hour * SecondsPerHour + minute * SecondsPerMinute;

        /// <summary>「12:05」の形。</summary>
        public static string Clock(long t)
        {
            int m = MinuteOfDay(t);
            return (m / 60).ToString("00") + ":" + (m % 60).ToString("00");
        }

        /// <summary>「1日目 12:05」の形。</summary>
        public static string Format(long t) => Day(t) + "日目 " + Clock(t);

        // ---- 曜日（2026-12-08 重さの対策と作り込みの見本 塊E）。1日目＝月曜 ----
        public static readonly string[] WeekdayNames = { "月", "火", "水", "木", "金", "土", "日" };

        /// <summary>曜日（0＝月 … 5＝土、6＝日）。1日目が月曜。</summary>
        public static int Weekday(long t) => (Day(t) - 1) % 7;

        /// <summary>休みの日（土・日）。</summary>
        public static bool IsHoliday(long t) => Weekday(t) >= 5;

        /// <summary>「1日目（月） 12:05」の形。</summary>
        public static string FormatWithWeekday(long t) => Day(t) + "日目（" + WeekdayNames[Weekday(t)] + "） " + Clock(t);

        /// <summary>分を「1時間5分」「25分」の形にする。</summary>
        public static string Duration(double minutes)
        {
            int m = (int)System.Math.Round(minutes);
            if (m < 60) return m + "分";
            return (m / 60) + "時間" + (m % 60 == 0 ? "" : (m % 60) + "分");
        }

        /// <summary>時（小数）が [from, to) に入るか。to が from より小さいときは日をまたぐ範囲とみなす。</summary>
        public static bool InHourRange(double hour, double from, double to)
        {
            if (from <= to) return hour >= from && hour < to;
            return hour >= from || hour < to;
        }
    }
}
