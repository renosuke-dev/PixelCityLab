using UnityEngine;

namespace PixelCity
{
    /// <summary>
    /// 2026-12-09：街の「今の時刻」（時）を、1か所で決める。校舎の時計（SchoolClock）、遠くのかすみ・空中の粒・色調整の候補が使う。
    /// 上から順に：①撮影の光の時刻（ShotHour。エディタの LightPresets が、朝・昼・夕方・夜の光を当てる間だけ入れる）、
    /// ②街の暮らし（TownTimeOfDay の時刻）、③静止の街のシーンの光の時刻（TownSunLight.hour。夕方 16:30）。
    /// </summary>
    public static class TownClock
    {
        public static float? ShotHour;

        public static float Hour()
        {
            if (ShotHour.HasValue) return ShotHour.Value;
            if (Application.isPlaying)
            {
                var tod = SceneFind.First<PixelCity.Behavior.TownTimeOfDay>(); // 2026-12-11 軽くする：再生中は答えを覚える（SceneFind）
                if (tod != null && tod.driver != null && tod.driver.Town != null) return tod.Hour;
            }
            var mark = TownSunLight.Find();
            return mark != null ? mark.hour : TownSun.EveningHour;
        }
    }
}
