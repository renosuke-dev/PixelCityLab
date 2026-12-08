using System;

namespace PixelCity.Behavior
{
    public enum WeatherKind { Sunny, Cloudy, Rain }

    /// <summary>
    /// 天気（2026-12-08 重さの対策と作り込みの見本 塊E）。日ごとに、乱数の種で決まる（同じ種なら同じ天気）。
    /// 1日の天気：晴れ 45%・くもり 27%・雨 28%。35% の日は、10:00〜17:00 のどこかで別の天気に変わる。
    /// Override に値を入れると、その天気に固定する（画面のキーで切り替える）。
    /// </summary>
    public sealed class WeatherPlan
    {
        readonly ulong _seed;
        public WeatherKind? Override;

        public WeatherPlan(ulong seed) { _seed = seed; }

        public readonly struct Day
        {
            public readonly WeatherKind First, Second;
            public readonly double ChangeHour;
            public Day(WeatherKind a, double h, WeatherKind b) { First = a; ChangeHour = h; Second = b; }
            public override string ToString() => ChangeHour < 24 ? $"{Name(First)}→{Name(Second)}（{(int)ChangeHour}:{(int)((ChangeHour % 1) * 60):00}）" : Name(First);
        }

        public Day ForDay(int day)
        {
            var rng = new Rng(Rng.DeriveSeed(_seed, 7000 + (ulong)day));
            var a = Pick(rng);
            bool change = rng.NextDouble() < 0.35;
            double hour = change ? 10 + Math.Floor(rng.Range(0.0, 7.0) * 2) / 2 : 24;
            var b = a;
            if (change) { b = Pick(rng); if (b == a) b = a == WeatherKind.Rain ? WeatherKind.Cloudy : WeatherKind.Rain; }
            return new Day(a, hour, b);
        }

        static WeatherKind Pick(Rng r)
        {
            double x = r.NextDouble();
            return x < 0.45 ? WeatherKind.Sunny : x < 0.72 ? WeatherKind.Cloudy : WeatherKind.Rain;
        }

        /// <summary>その時刻の天気（Override があればそれ）。</summary>
        public WeatherKind At(long t)
        {
            if (Override.HasValue) return Override.Value;
            var d = ForDay(GameTime.Day(t));
            return GameTime.HourOfDay(t) < d.ChangeHour ? d.First : d.Second;
        }

        public static string Name(WeatherKind k) => k == WeatherKind.Sunny ? "晴れ" : k == WeatherKind.Cloudy ? "くもり" : "雨";
    }
}
