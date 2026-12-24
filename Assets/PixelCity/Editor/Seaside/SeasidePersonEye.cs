using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using PixelCity.Behavior;
using PixelCity.LookTest;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-11（指示：海辺の町 段1b 塊D-5）：人物の目線の位置（地面から 1.5m、水平に近い向き）。つめた形だけ。
    /// 指示の 9か所（★位置と向きは、見通しと、手前をふさぐ物の少なさで決めた）。草は、この位置のまわり 1マスに生やさない（SeasideGrass）。
    /// </summary>
    public static class SeasidePersonEye
    {
        public const float Eye = 0.375f; // 1.5m
        static float Yaw(Vector2 d) => Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg;
        public static float WalkY(Vector2 p) => Mathf.Max(SeasidePlan.Hg(p.x, p.y), SeasidePlan.Hr(p.x, p.y) + 0.035f);

        /// <summary>★歩道の位置：前（向きの左右 40° の中）1.6 マス以内に街灯の柱があれば、道に沿って 0.8 マスずつ先へずらす（街灯が手前をふさがない）。</summary>
        static float ClearOfLamps(ShapePoly poly, float s, float off, float lo, float hi)
        {
            var lamps = SeasideProps.Lamps.Where(l => l != null).Select(l => new Vector2(l.transform.position.x, l.transform.position.z)).ToList();
            for (int k = 0; k < 8; k++)
            {
                var d = poly.Dir(s); var p = poly.At(s) + ShapePoly.Left(d) * off;
                if (!lamps.Any(l => (l - p).magnitude < 1.6f && Vector2.Angle(d, l - p) < 40f) && !lamps.Any(l => (l - p).magnitude < 0.5f)) return s;
                s = Mathf.Min(hi, s + 0.8f);
            }
            return s;
        }

        public static List<PersonEyeViews.Point> Points()
        {
            var L = SeasidePlan.L; var E = SeasidePlan.E; var S = SeasidePlan.Shape; var B = SeasidePlan.B; SeasideBridges.Prepare();
            var list = new List<PersonEyeViews.Point>();
            void Add(string n, Vector2 p, float y, float yaw, float pitch = 2f) => list.Add(new PersonEyeViews.Point { name = n, eye = new Vector3(p.x, y + Eye, p.y), yaw = yaw, pitch = pitch });
            Vector2 OnPath(string id, float t, out Vector2 dir)
            {
                var pts = L.Paths.First(x => x.id == id).pts.Select(SeasidePlan.V).ToList(); var poly = new ShapePoly(pts); float s = poly.Length * t; dir = poly.Dir(s); return poly.At(s);
            }
            // 1. 噴水広場（人の橋のほうを見る）
            {
                var st = L.SiteOf("S07"); var c = SeasidePlan.V(st.pos); var p = c + new Vector2((float)st.sx * 0.5f - 1.2f, 0.7f);
                Add("噴水広場（人の橋のほうを見る）", p, SeasidePlan.UY(E.PadAt(c.x, c.y).level), 90f);
            }
            // 2. 人の橋の上（川と東岸）：橋のいちばん高い所から、東岸と下流の川の間を見る
            {
                var (fc, fd, fl, fhw) = SeasideBridges.FootBridge; var (s, _, _, _, _) = E.Nearest(fc.x, fc.y); var (rdx, rdz) = E.DirAt(s);
                var rdir = new Vector2((float)rdx, (float)rdz); var nn = new Vector2(-fd.y, fd.x); float side = Mathf.Sign(Vector2.Dot(rdir, nn));
                var look = (fd + rdir * 0.35f).normalized; var p = fc - nn * (side * 0.22f); // ★欄干が手前をふさがないよう、見る側と反対へ寄って、橋の先（東岸）と下流の川の間を見る
                Add("人の橋の上（川と東岸）", p, SeasideBridges.FootDeckY(0), Yaw(look), 3f);
            }
            // 3. 車道の橋の歩道（アーチの下から、橋の先を見る）
            {
                var (rc, rd, rl, rhw) = SeasideBridges.RoadBridge; var n = new Vector2(-rd.y, rd.x); var p = rc + rd * (-(rl - 0.22f) * 0.375f) + n * (rhw - 0.28f); // ★アーチの足から離れた、吊り材の間
                Add("車道の橋の歩道", p, SeasidePlan.Hr(p.x, p.y) + SeasideBridges.DeckWalkY, Yaw(rd));
            }
            // 4. 海岸通りの歩道（J1〜J2。東へ）
            {
                int k = Enumerable.Range(0, S.roads.Count).First(i => S.roads[i].name.Contains("J1〜J2")); var poly = B.polys[k]; var r = S.roads[k];
                float s = ClearOfLamps(poly, Mathf.Lerp(B.cut0[k], B.cut1[k], 0.62f), r.HalfLane + 0.35f, B.cut0[k], B.cut1[k]); var d = poly.Dir(s); var p = poly.At(s) + ShapePoly.Left(d) * (r.HalfLane + 0.35f);
                Add("海岸通りの歩道", p, WalkY(p), Yaw(d));
            }
            // 5. 川沿いの道（西の川沿い。下流の車道の橋のほうへ）
            {
                var p = OnPath("P02", 0.45f, out var d); Add("川沿いの道（下流の車道の橋のほうへ）", p, SeasidePlan.Hg(p.x, p.y), Yaw(d));
            }
            // 6. 海辺の遊歩道（灯台のほうへ）
            {
                double best = double.MaxValue, bu = 0; for (double u = 0; u < E.CoastLength; u += 0.5) { var (q, _) = E.CoastAt(u); double dd = System.Math.Abs(q.X - 68); if (dd < best && q.Z > 0 && q.Z < SeasideLayout.H) { best = dd; bu = u; } }
                var (cq, inl) = E.CoastAt(bu); var (cq2, _) = E.CoastAt(bu - 2); var p = SeasidePlan.V(cq + inl * ((SeasideElevation.WallTop + SeasideElevation.PromIn) * 0.5));
                var along = (SeasidePlan.V(cq2) - SeasidePlan.V(cq)).normalized;
                Add("海辺の遊歩道（灯台のほうへ）", p, SeasidePlan.UY(SeasideElevation.PromLevel), Yaw(along));
            }
            // 7. 森の入口（登山口から森の中へ）
            {
                var r10 = SeasideTrail.Routes[0]; var p = SeasideTrail.At(r10, r10.Len * 0.6f, 0f, out var d); Add("森の入口（登山口から森へ）", p, SeasideTrail.Y(p.x, p.y), Yaw(d), -2f); /* 2026-12-24：山道の線と面の上に */ // ★小道を森の中まで入って、少し上向き
            }
            // 8. 東岸の輪（生活道路の歩道）
            {
                int k = Enumerable.Range(0, S.roads.Count).First(i => S.roads[i].name.Contains("輪")); var poly = B.polys[k]; var r = S.roads[k];
                float s = ClearOfLamps(poly, Mathf.Lerp(B.cut0[k], B.cut1[k], 0.25f), r.HalfLane + 0.35f, B.cut0[k], B.cut1[k]); var d = poly.Dir(s); var p = poly.At(s) + ShapePoly.Left(d) * (r.HalfLane + 0.35f); // ★建物の壁が手前に来ない所
                Add("東岸の輪（生活道路の歩道）", p, WalkY(p), Yaw(d));
            }
            // 9. 学校と競技場の前（共用入口の東から、西を見る）
            {
                var g = SeasidePlan.V(L.SiteOf("S05").pos); var p = g + new Vector2(3.0f, -2.5f); Add("学校と競技場の前", p, SeasidePlan.Hg(p.x, p.y), 315f); // ★夕方の日が正面に入らないよう、南東から北西（入口と校舎）を見る
            }
            return list;
        }

        /// <summary>シーンの NewTownViews と同じ物に PersonEyeViews を付けて、位置を入れる。</summary>
        public static string Setup(UnityEngine.SceneManagement.Scene scene)
        {
            var nv = Object.FindFirstObjectByType<NewTownViews>(); if (nv == null) return "人物の目線：NewTownViews がない";
            var pe = nv.GetComponent<PersonEyeViews>(); if (pe == null) pe = nv.gameObject.AddComponent<PersonEyeViews>();
            pe.rig = nv.rig; pe.volume = nv.volume; pe.points = Points().ToArray(); pe.current = -1; EditorUtility.SetDirty(pe);
            return $"人物の目線 {pe.points.Length}か所（I＝次、Shift+I＝前、Esc＝戻る）";
        }
    }
}
