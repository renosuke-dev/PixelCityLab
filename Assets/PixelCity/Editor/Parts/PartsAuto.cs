using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-18 建物の作りの仕組み：部品の置き場所を、壁の寸法と、窓・入口・日よけの位置から選ぶ（★）。人が決めるのは「どの面が道か」と「勝手口（なければ台所）はどの面か」。
    /// 決まり（Docs/決まり_建物の作り.md の「部品」の行）から求まる物は、その位置に。求まらない物（台所・便所の換気口、基礎の通気口、外の水道、室外機）は、
    /// 3棟で人が置いた位置にならった候補から始め、点検（BuildingParts.Check）にかからず、ほかの部品と重ならない所まで、壁に沿って 1ドットずつずらす。
    /// 知らない物：店先の台・屋上の客席など「付ける物」の位置、となりの建物。見て直すときは、返ってきた一覧を BuildingDef.places に入れて、数字を変える。
    /// </summary>
    public static class PartsAuto
    {
        const float Dot = BuildingRules.Dot;

        /// <summary>入口の灯りの、下の端の高さ。</summary>
        public static float LampY(BuildingShell s, BuildingShell.Opening door) => door.y1 + s.rules.lampAboveDoor * Dot;
        /// <summary>地面に置く室外機の、壁からの距離（配管のカバーが、腰の石の帯に届く）。</summary>
        public static float GroundUnitOff(BuildingShell s) => s.plinthP + (BuildingParts.RoofUnitPipeRun + BuildingParts.RoofUnitHalfDepth) * Dot;
        /// <summary>軒どい：長さは破風の板の外の面まで。水の出口を、雨水の管（壁に沿って pipe）の真上に合わせる。</summary>
        public static BuildingParts.Place Gutter(BuildingShell s, WallSide wall, float pipe, string why)
        {
            float len = s.Wall(wall).length; int L = Mathf.RoundToInt(len / Dot + 2f * s.rules.vergeOut), x = Mathf.RoundToInt((pipe - len * 0.5f) / Dot);
            return new BuildingParts.Place { key = "EaveGutter", wall = wall, s = len * 0.5f, y = s.gutterY, variant = $"L{L}X{x}", off = s.rules.eaveOut * Dot, why = why };
        }

        public static List<BuildingParts.Place> Places(BuildingShell s, WallSide[] streets, WallSide? service, List<string> log)
        {
            var L = new List<BuildingParts.Place>(); var r = s.rules; var sides = new[] { WallSide.Left, WallSide.Right };
            void Put(string key, WallSide wall, float want, float y, string why, int maxShift, string variant = "", float off = 0f)
            {
                for (int k = 0; k <= maxShift * 2; k++)
                {
                    var p = new BuildingParts.Place { key = key, wall = wall, s = want + (k % 2 == 1 ? -1 : 1) * ((k + 1) / 2) * Dot, y = y, why = why, variant = variant, off = off };
                    if (BuildingParts.Check(s, p).Any()) continue;
                    var a = BuildingParts.Range(s, p); const float g = 4 * Dot;
                    if (L.Where(q => !q.roof && q.wall == wall && q.key != "EaveGutter").Select(q => BuildingParts.Range(s, q)).Any(q => a.s1 > q.s0 - g && a.s0 < q.s1 + g && a.y1 > q.y0 - g && a.y0 < q.y1 + g)) continue;
                    L.Add(p); return;
                }
                log.Add($"自動では置けなかった：{BuildingParts.Get(key).label}（{wall}）");
            }
            float Len(WallSide w) => s.Wall(w).length;
            float FromBack(WallSide w, float d) => w == WallSide.Right ? Len(w) - d : d; // 側面の、裏の角から
            List<BuildingShell.Opening> Windows(WallSide w, int floor) => s.On(w).Where(o => !o.IsDoor && o.floor == floor).OrderBy(o => o.s0).ToList();

            // 勝手口の面：指定がなければ、道でない面のうち、入口のある面（裏から見る）。なければ、道でない側面。台所の面：勝手口が側面ならその面、裏なら、上の階の窓が多い側面
            var svc = service ?? new[] { WallSide.Back, WallSide.Left, WallSide.Right }.Where(w => !streets.Contains(w)).OrderBy(w => s.On(w).Any(o => o.IsDoor) ? 0 : w == WallSide.Back ? 2 : 1).DefaultIfEmpty(WallSide.Back).First();
            var kitchen = svc != WallSide.Back && svc != WallSide.Front ? svc : sides.OrderByDescending(w => Windows(w, s.floors - 1).Count).First();

            // 決まりから求まる物：雨水（軒どい）・入口の灯り
            if (s.Gable)
                foreach (var w in new[] { WallSide.Front, WallSide.Back })
                {
                    float a = r.rainFromCorner * Dot, b = Len(w) - a; var doors = s.On(w).Where(o => o.IsDoor).ToList();
                    float Near(float x) => doors.Count == 0 ? 0f : doors.Min(d => Mathf.Abs(d.Center - x));
                    float pipe = Near(a) > Near(b) ? a : b; L.Add(Gutter(s, w, pipe, "軒のある面")); Put("RainPipe", w, pipe, 0f, "入口から遠い角で下ろす", 0);
                }
            else foreach (var w in sides) Put("RainPipe", w, FromBack(w, r.rainFromCorner * Dot), 0f, "屋上の水を、裏の角で下ろす", 0);
            foreach (var o in s.openings.Where(o => o.IsDoor && o.floor == 0 && !s.awnings.Any(a => a.wall == o.wall && a.s0 < o.s1 && a.s1 > o.s0))) Put("Lamp", o.wall, o.Center, LampY(s, o), "入口の上（日よけがない）", 0);

            // 外の水道：勝手口の横（中ほどの側へ 64）。勝手口がなければ、台所の面の、裏と反対の端の近く
            var back = s.On(svc).FirstOrDefault(o => o.IsDoor && o.floor == 0);
            if (back != null) Put("Faucet", svc, back.Center + (back.Center < Len(svc) * 0.5f ? 64 : -64) * Dot, 0f, "勝手口の横", 48);
            else Put("Faucet", svc, svc == WallSide.Right ? 48 * Dot : Len(svc) - 48 * Dot, 0f, "庭の水まき（勝手口がない）", 48);

            // 室外機：屋上のいちばん広い空き（裏の立ち上がりの前）。屋上がなければ、台所の外の地面（裏寄り）
            if (s.Gable) Put("RoofUnit", kitchen, FromBack(kitchen, 54 * Dot), 0f, "台所の外の地面", 64, "", GroundUnitOff(s));
            else
            {
                float zh = BuildingParts.RoofUnitHalfDepth * Dot, z = s.depth * 0.5f - s.parapetT - BuildingParts.RoofUnitPipeRun * Dot - zh, half = BuildingParts.Get("RoofUnit").w * 0.5f * Dot, inner = s.width * 0.5f - s.parapetT - 8 * Dot;
                var cuts = s.roofBoxes.Where(q => Mathf.Abs(q.z - z) < q.d * 0.5f + zh + 8 * Dot).Select(q => (a: q.x - q.w * 0.5f - 8 * Dot, b: q.x + q.w * 0.5f + 8 * Dot)).OrderBy(c => c.a).ToList();
                cuts.Add((inner, inner)); float cur = -inner, best = 0f, bx = 0f;
                foreach (var (a, b) in cuts) { if (a - cur > best) { best = a - cur; bx = (a + cur) * 0.5f; } cur = Mathf.Max(cur, b); }
                if (best >= half * 2f) L.Add(new BuildingParts.Place { key = "RoofUnit", roof = true, x = bx, z = z, why = "屋上のいちばん広い空き" }); else log.Add("自動では置けなかった：室外機（屋上に空きがない）");
            }

            // 換気口：台所（四角。店は上の階、家は1階）と、便所（丸。裏の上の階）。窓と窓の間、窓が1つなら、裏の角と窓の間
            float upper = s.eaveBottom - 25 * Dot, lower = s.floors > 1 ? s.FloorY(1) - s.beltH * 0.5f - 24 * Dot : upper;
            float Between(WallSide w, int floor)
            {
                var o = Windows(w, floor); if (o.Count >= 2) return (o[0].Center + o[1].Center) * 0.5f;
                return o.Count == 1 ? (w == WallSide.Right ? (o[0].s1 + Len(w)) * 0.5f : o[0].s0 * 0.5f) : Len(w) * 0.5f;
            }
            int kf = s.Gable ? 0 : s.floors - 1;
            Put("Vent", kitchen, Between(kitchen, kf), kf == 0 ? lower : upper, "台所", 96);
            if (!streets.Contains(WallSide.Back)) Put("Vent", WallSide.Back, Between(WallSide.Back, s.floors - 1), upper, "便所", 96, "Round");

            // 基礎の通気口：1面に1つ。1階の、いちばん右の窓の下。窓がなければ、中ほど
            foreach (WallSide w in Enum.GetValues(typeof(WallSide)))
            {
                var o = Windows(w, 0).LastOrDefault();
                Put("FoundationVent", w, o != null ? o.Center : Len(w) * 0.5f, s.foundationHeight + 1 * Dot, o != null ? "窓の下" : "床下の通気", 128);
            }
            return L;
        }

        /// <summary>自動で選んだ位置と、人が決めた位置の比べ（同じ部品・同じ面ごとに、離れた長さ。ドット）。</summary>
        public static string Compare(List<BuildingParts.Place> auto, List<BuildingParts.Place> hand)
        {
            var rows = new List<string>(); int same = 0; var left = auto.ToList();
            foreach (var h in hand)
            {
                string at = h.roof ? "屋上" : h.wall.ToString();
                int i = left.FindIndex(a => a.key == h.key && a.roof == h.roof && (h.roof || a.wall == h.wall) && (a.variant ?? "") == (h.variant ?? ""));
                if (i < 0) { rows.Add($"{h.key} {at}：自動にはない"); continue; }
                var b = left[i]; left.RemoveAt(i); float ds = (h.roof ? b.x - h.x : b.s - h.s) / Dot, dy = (h.roof ? b.z - h.z : b.y - h.y) / Dot;
                if (Mathf.Abs(ds) <= 1.25f && Mathf.Abs(dy) <= 1.25f) same++; else rows.Add($"{h.key} {at}：横 {ds:+0.0;-0.0;0}・高さ {dy:+0.0;-0.0;0}");
            }
            rows.AddRange(left.Select(a => $"{a.key} {(a.roof ? "屋上" : a.wall.ToString())}：自動だけにある"));
            return $"人 {hand.Count}個のうち、自動が同じ所（1.25ドット以内）{same}個。違う所：{(rows.Count == 0 ? "なし" : string.Join("／", rows))}";
        }
    }
}
