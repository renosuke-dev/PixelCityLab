using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using PixelCity.Behavior;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-10（指示：海辺の町 段1）：海辺の町の道の網を、街の形の候補の形（TownShapeLayout）にした物。交差点の形は、これまでの作り（ShapeJunction：円を作らず、車道の縁どうしを丸みでつなぐ）を使う。
    /// 道は JSON の中心の線（R1〜R4）と、★海へ下りる道（R5）。交差点で道を分ける（R1 は 5本、R2 は 2本）。
    /// </summary>
    public class SeasideShape : TownShapeLayout
    {
        public override string Id => "Seaside";
        public override string Title => "海辺の町（段1）";
        public override float W => (float)SeasideLayout.W;
        public override float H => (float)SeasideLayout.H;
        public override bool Junctions => true;
        public override ShapeZone ZoneAt(Vector2 p) => ShapeZone.Residential;
        public SeasideLayout S;
        /// <summary>道の番号 → 元の道の id（R1〜R5）。</summary>
        public readonly List<string> source = new List<string>();

        static Vector2 V(Vec2 p) => new Vector2((float)p.X, (float)p.Z);

        public override void Define()
        {
            source.Clear();
            foreach (var (name, p, kind) in SeasideLayout.Nodes) N(name, (float)p.X, (float)p.Z, signal: kind == "signal", edge: kind == "edge");
            int nW = 0, nJ1 = 1, nJ2 = 2, nJ3 = 3, nJ4 = 4, nE = 5, nJ5 = 6, nPark = 7, nSea = 8;
            int Near(List<Vec2> pts, Vector2 q) { int bi = 0; float bd = 1e9f; for (int i = 0; i < pts.Count; i++) { float d = Vector2.Distance(V(pts[i]), q); if (d < bd) { bd = d; bi = i; } } return bi; }
            void Add(string id, string name, int a, int b, List<Vector2> pts)
            {
                var (half, wl, wr) = SeasideLayout.RoadSpec(id);
                pts[0] = nodes[a].p; pts[pts.Count - 1] = nodes[b].p;
                // 端の点の近くに、ほとんど同じ点が残らないように
                if (pts.Count > 2 && Vector2.Distance(pts[0], pts[1]) < 0.25f) pts.RemoveAt(1);
                if (pts.Count > 2 && Vector2.Distance(pts[pts.Count - 1], pts[pts.Count - 2]) < 0.25f) pts.RemoveAt(pts.Count - 2);
                roads.Add(new ShapeRoad { name = name, kind = id == "R1" ? ShapeRoadKind.Main : ShapeRoadKind.Narrow, a = a, b = b, pts = pts, walkL = wl, walkR = wr, laneOverride = (float)half });
                source.Add(id);
            }
            var r1 = S.Road("R1").pts; var cuts = new[] { 0, Near(r1, nodes[nJ1].p), Near(r1, nodes[nJ2].p), Near(r1, nodes[nJ3].p), Near(r1, nodes[nJ4].p), r1.Count - 1 };
            var r1n = new[] { nW, nJ1, nJ2, nJ3, nJ4, nE };
            string[] r1names = { "海岸通り（西の端〜J1）", "海岸通り（J1〜J2）", "海岸通り（J2〜J3。車道の橋）", "海岸通り（J3〜J4）", "海岸通り（J4〜東の端）" };
            for (int i = 0; i < 5; i++) Add("R1", r1names[i], r1n[i], r1n[i + 1], r1.Skip(cuts[i]).Take(cuts[i + 1] - cuts[i] + 1).Select(V).ToList());
            var r2 = S.Road("R2").pts; int c5 = Near(r2, nodes[nJ5].p);
            Add("R2", "西岸の生活道路（J1〜J5）", nJ1, nJ5, r2.Take(c5 + 1).Select(V).ToList());
            Add("R2", "西岸の生活道路（J5〜J2）", nJ5, nJ2, r2.Skip(c5).Select(V).ToList());
            Add("R3", "東岸の生活道路（輪）", nJ3, nJ4, S.Road("R3").pts.Select(V).ToList());
            var r4 = S.Road("R4").pts.Select(V).Where(p => p.y < nodes[nPark].p.y - 0.3f).ToList(); r4.Add(nodes[nPark].p);
            Add("R4", "登山口への道", nJ5, nPark, r4);
            var r5 = new List<Vector2>(); var sm = SeasideLayout.SeaRoadM;
            for (int i = 0; i + 1 < sm.Length; i++) { var a = V(sm[i] * 0.25); var b = V(sm[i + 1] * 0.25); int n = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(a, b))); for (int k = 0; k < n; k++) r5.Add(Vector2.Lerp(a, b, k / (float)n)); }
            r5.Add(V(sm[sm.Length - 1] * 0.25));
            Add("R5", "海辺へ下りる道（★）", nJ2, nSea, r5);
        }
    }

    /// <summary>海辺の町の設計（道の網・建物の置き場・高さ）。エディタの作り方・設計図・点検が使う。</summary>
    public static class SeasidePlan
    {
        public static SeasideLayout L; public static SeasideElevation E; public static SeasideShape Shape; public static TownShapeBuilder.Built B;
        public sealed class Bldg
        {
            public string label, prefab, kind, lot; public Vector2 c, front, door, access; public float yaw, y; public ShapeOBB box; public Vector3 origin;
        }
        public static readonly List<Bldg> Buildings = new List<Bldg>();
        /// <summary>車道の橋の範囲（道の番号と、道の a からの長さ s0〜s1）。</summary>
        public static int BridgeRoad; public static float BridgeS0, BridgeS1;

        public static float UY(double m) => (float)SeasideElevation.UnityY(m);
        public static float Hr(float x, float z) => UY(E.RoadLand(x, z));
        public static float Hl(float x, float z) => UY(E.Land(x, z));
        public static float Hg(float x, float z) => UY(E.Ground(x, z));
        public static Vector2 V(Vec2 p) => new Vector2((float)p.X, (float)p.Z);

        public static void Prepare()
        {
            SetbackCount = 0;
            L = SeasideLayout.Parse(File.ReadAllText(SeasideLayout.JsonPath));
            E = new SeasideElevation(L);
            Shape = new SeasideShape { S = L };
            Shape.nodes.Clear(); Shape.roads.Clear(); Shape.areas.Clear(); Shape.Define();
            B = MakeBuilt(Shape);
            // 車道の橋：R1 の J2〜J3 の道の上で、JSON の橋の始まりと終わりの位置
            var br = L.Bridges.First(b => !b.foot); BridgeRoad = Shape.roads.FindIndex(r => r.name.Contains("車道の橋"));
            var poly = B.polys[BridgeRoad]; BridgeS0 = Project(poly, V(br.a)); BridgeS1 = Project(poly, V(br.b));
            if (BridgeS0 > BridgeS1) { var t = BridgeS0; BridgeS0 = BridgeS1; BridgeS1 = t; }
            PlanBuildings();
            if (SeasideCompact.On)
            {
                // ★2026-12-11 段1b 塊A-3：住宅を道の側へ寄せる（前庭 3m）。住宅の置き場（JSON の中心）を動かし、台を作り直すため海抜の関数を作り直す
                Setback = 0; foreach (var b in Buildings.Where(x => x.lot != null)) Setback += SetbackHouse(b);
                E = new SeasideElevation(L); PlanBuildings();
            }
        }

        /// <summary>段1b：寄せた住宅の数と、寄せた距離の合計（m）。</summary>
        public static float Setback; public static int SetbackCount;
        /// <summary>入口から表の向きへ、道の帯（歩道の外の縁）まで測り、前庭が 3m（0.75マス）より広ければ、その分だけ住宅の置き場を道へ寄せる。返り値：寄せた距離（m）。</summary>
        static float SetbackHouse(Bldg b)
        {
            float t = 0; bool hit = false;
            for (; t < 10f; t += 0.05f) if (RoadDist(b.door.x + b.front.x * t, b.door.y + b.front.y * t) <= 0.02f) { hit = true; break; }
            if (!hit || t <= 1.0f) return 0;
            float sh = t - 0.75f; var h = L.Houses.First(x => x.id == b.lot);
            h.center = h.center + new Vec2(b.front.x, b.front.y) * sh; SetbackCount++;
            return sh * 4;
        }

        public static float Project(ShapePoly poly, Vector2 q)
        {
            float best = 1e9f, bs = 0;
            for (int i = 1; i < poly.p.Count; i++)
            {
                var a = poly.p[i - 1]; var ab = poly.p[i] - a; float l2 = ab.sqrMagnitude; if (l2 < 1e-8f) continue;
                float t = Mathf.Clamp01(Vector2.Dot(q - a, ab) / l2); float d = (a + ab * t - q).sqrMagnitude;
                if (d < best) { best = d; bs = poly.s[i - 1] + Mathf.Sqrt(l2) * t; }
            }
            return bs;
        }

        /// <summary>TownShapeBuilder.Prepare と同じ組み立て（道の端を外へ延ばさない。交差点は ShapeJunction、行き止まりは丸くしない）。</summary>
        static TownShapeBuilder.Built MakeBuilt(SeasideShape S)
        {
            var B = new TownShapeBuilder.Built { L = S, rng = new System.Random(20261210) };
            int n = S.nodes.Count; B.degree = new int[n]; B.radius = new float[n];
            foreach (var r in S.roads) { B.degree[r.a]++; B.degree[r.b]++; }
            B.cut0 = new float[S.roads.Count]; B.cut1 = new float[S.roads.Count];
            for (int k = 0; k < S.roads.Count; k++) { var poly = new ShapePoly(new List<Vector2>(S.roads[k].pts)); B.polys.Add(poly); B.cut0[k] = 0; B.cut1[k] = poly.Length; }
            for (int i = 0; i < n; i++)
            {
                if (S.nodes[i].edge || B.degree[i] < 2) continue;
                var J = ShapeJunction.Make(B, i); B.junctions[i] = J;
                foreach (var a in J.arms) { if (a.atA) B.cut0[a.k] = a.cut; else B.cut1[a.k] = B.polys[a.k].Length - a.cut; }
                B.radius[i] = J.arms.Max(a => a.cut);
            }
            return B;
        }

        /// <summary>道の帯（車道＋歩道）の外の端からの距離（帯の中は 0。近くに道がなければ 99）。橋の上も帯に入れる。</summary>
        public static float RoadDist(float x, float z)
        {
            var q = new Vector2(x, z); float best = 99f;
            for (int k = 0; k < Shape.roads.Count; k++)
            {
                var r = Shape.roads[k]; var poly = B.polys[k]; float wl = r.HalfLane + r.Side(true), wr = r.HalfLane + r.Side(false);
                for (int j = 1; j < poly.p.Count; j++)
                {
                    var a = poly.p[j - 1]; var ab = poly.p[j] - a; float Ls = ab.magnitude; if (Ls < 1e-5f) continue;
                    if (Mathf.Abs(q.x - a.x) > Ls + 6 || Mathf.Abs(q.y - a.y) > Ls + 6) continue;
                    var d = ab / Ls; float t = Vector2.Dot(q - a, d); if (t < -0.6f || t > Ls + 0.6f) continue;
                    float lat = d.x * (q.y - a.y) - d.y * (q.x - a.x);
                    float o = lat >= 0 ? lat - wl : -lat - wr; float along = Mathf.Max(0f, Mathf.Max(-t, t - Ls));
                    best = Mathf.Min(best, Mathf.Max(0f, Mathf.Max(o, along)));
                }
            }
            foreach (var J in B.junctions.Values) { float r = J.arms.Max(a => a.cut) + 0.6f; float d = Vector2.Distance(q, J.c) - r; if (d < best && InJunction(J, q)) best = 0; }
            return best;
        }
        static bool InJunction(ShapeJunction J, Vector2 q)
        {
            var poly = new List<Vector2>();
            for (int i = 0; i < J.arms.Count; i++) { var A = J.arms[i]; var cr = J.corners[i]; poly.Add(J.c - A.n * (A.h + A.sideR) + A.d * A.cut); poly.Add(J.c + A.n * (A.h + A.sideL) + A.d * A.cut); if (cr.fillet) poly.Add(cr.outer); }
            bool inside = false;
            for (int a = 0, b = poly.Count - 1; a < poly.Count; b = a++) if ((poly[a].y > q.y) != (poly[b].y > q.y) && q.x < (poly[b].x - poly[a].x) * (q.y - poly[a].y) / (poly[b].y - poly[a].y) + poly[a].x) inside = !inside;
            return inside;
        }

        static float YawFacing(Vector2 front) => Mathf.Atan2(-front.x, -front.y) * Mathf.Rad2Deg;

        /// <summary>段1の人の道（JSON の walk・farm_path）の線までの距離（マス）。</summary>
        public static float PathDist(Vector2 q)
        {
            float best = 99f;
            foreach (var p in L.Paths.Where(SeasideLayout.Stage1Path))
                for (int i = 1; i < p.pts.Count; i++) { var a = V(p.pts[i - 1]); var ab = V(p.pts[i]) - a; float l2 = ab.sqrMagnitude; if (l2 < 1e-6f) continue; float t = Mathf.Clamp01(Vector2.Dot(q - a, ab) / l2); best = Mathf.Min(best, (q - (a + ab * t)).magnitude - (float)p.width * 0.5f); }
            return best;
        }

        /// <summary>★玄関の通路：入口から「道に出る位置」へ向かって、車道・歩道の帯、人の道、広場・駐車場に着くまで（16 マスまで）。学校の建物は、学校の敷地の入口の道（P16・P15）へ。着かなければ null。</summary>
        public static List<Vector2> FrontPath(Bldg b)
        {
            var pts = new List<Vector2> { b.door };
            if (b.kind == "学校")
            {
                // 2026-12-20（その3c-2）：P16 をなくした。学校の 3つの棟の玄関からは、校内の道（Dan2NorthLink.SchoolPaths。玄関から始まる）が受け持つので、玄関の通路は作らない
                if (SeasideCompact.On) return null;
                var p16 = L.Paths.First(p => p.id == "P16").pts.Select(V).ToList(); Vector2 best = p16[0]; float bd = 1e9f;
                foreach (var q in p16) { float d = Vector2.Distance(q, b.door); if (d < bd) { bd = d; best = q; } }
                pts.Add(b.door + b.front * 0.8f); pts.Add(best); return pts;
            }
            var dir = b.access - b.door; if (dir.sqrMagnitude < 1e-4f) dir = b.front; dir.Normalize();
            for (float t = 0.1f; t < 16f; t += 0.1f)
            {
                var q = b.door + dir * t;
                if (SeasideGround.RF.At(q.x, q.y) <= 0.02f || SeasideGround.RF.Paved(q.x, q.y) || PathDist(q) < 0.0f) { pts.Add(q); return pts; }
            }
            return null;
        }

        static Bldg Make(string label, string prefab, string kind, string lot, Vector2 c, Vector2 front, Vector2 access)
        {
            var go = AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/{prefab}.prefab");
            var local = StandardTownBuilder.LocalFootprint(go, 0f);
            float yaw = YawFacing(front); var q = Quaternion.Euler(0, yaw, 0);
            var ax3 = q * Vector3.right; var az3 = q * Vector3.forward; var ax = new Vector2(ax3.x, ax3.z); var az = new Vector2(az3.x, az3.z);
            var origin2 = c - ax * local.center.x - az * local.center.y;
            var pad = E.PadAt(c.x, c.y); float y = pad != null ? UY(pad.level) : Hl(c.x, c.y);
            return new Bldg { label = label, prefab = prefab, kind = kind, lot = lot, c = c, front = front, yaw = yaw, y = y, access = access,
                box = new ShapeOBB { c = c, ax = ax, az = az, hx = local.width * 0.5f, hz = local.height * 0.5f }, origin = new Vector3(origin2.x, y, origin2.y), door = c + front * (local.height * 0.5f) };
        }

        static readonly string[] WestHouses = { "House01_C3", "House02_C3", "House01_C3_RedBrown_Render", "House04_C3", "House01_C3_GreenGray_Brick", "House03_C3", "House01_C3_BlueGray_Render", "House02_C3_GreenGray_Wood",
                                                "House01_C3_RedBrown_Brick", "House04_C3", "House01_C3_GreenGray_Render", "House03_C3_RedBrown_Brick", "House01_C3_BlueGray_Wood", "House02_C3", "House01_C3_RedBrown_Wood", "House01_C3_GreenGray_Wood" };
        static readonly string[] EastHouses = { "House01_C3_GreenGray_Wood", "House02_C3_GreenGray_Wood", "House01_C3_BlueGray_Wood", "House04_C3", "House01_C3_RedBrown_Wood", "House02_C3", "House01_C3_GreenGray_Render", "House03_C3" };

        static void PlanBuildings()
        {
            Buildings.Clear(); int wi = 0, ei = 0;
            foreach (var h in L.Houses)
            {
                var c = V(h.center); var acc = V(h.access); var f = (acc - c).normalized;
                float r = (float)h.rotDeg * Mathf.Deg2Rad; var perp = new Vector2(-Mathf.Sin(r), Mathf.Cos(r)); var front = Vector2.Dot(perp, f) >= 0 ? perp : -perp; // 長い辺は JSON の向き、表は道の側
                bool apt = SeasideLayout.ApartmentLots.Contains(h.id);
                var east = SeasideCompact.On && Dan2Place.Ready ? Dan2Place.EastHouses : EastHouses; // 2026-12-11 段2 塊C：東岸は木造の住宅 8棟に入れ替える
                string pf = h.bank == "west" ? (apt ? "Apartment05_C3" : WestHouses[wi++ % WestHouses.Length]) : east[ei++ % east.Length];
                string kind = apt ? "アパート" : h.bank == "west" ? "西岸の住宅" : SeasideCompact.On && Dan2Place.Ready ? "東岸の木造の住宅" : "東岸の住宅（仮）";
                Buildings.Add(Make($"{kind} {h.id}", pf, kind, h.id, c, front, acc));
            }
            foreach (var b in SeasideLayout.Buildings)
            {
                float a = (float)b.frontDeg * Mathf.Deg2Rad; var front = new Vector2(Mathf.Cos(a), Mathf.Sin(a)); var c = V(b.cM * 0.25);
                Buildings.Add(Make(b.label, b.prefab, b.zone == "Industrial" ? "工場・倉庫" : "店", null, c, front, c + front * 6f));
            }
            // 2026-12-11 段2：新しい建物（商店・集会所・料金所・森の小屋・農具小屋・灯台と付属の建物・駐車場のトイレ）
            if (SeasideCompact.On && Dan2Place.Ready) foreach (var (label, pf, kind, c, front, access) in Dan2Place.Sites()) { var nb = Make(label, pf, kind, null, c, front, access); if (kind == "料金所") { nb.y = Dan2Remains.PlateY; nb.origin.y = nb.y; } Buildings.Add(nb); } // 2026-12-22：料金所は、石の台の上
            foreach (var b in SeasideLayout.School)
            {
                float a = (float)b.frontDeg * Mathf.Deg2Rad; var front = new Vector2(Mathf.Cos(a), Mathf.Sin(a)); var c = V(b.cM * 0.25);
                Buildings.Add(Make(b.label, b.prefab, "学校", null, c, front, c + front * 4f));
            }
        }

        public static float TrackHalfLen => (float)((SeasideLayout.TrackStraight * 0.5 + SeasideLayout.TrackInnerR + SeasideLayout.TrackLane * SeasideLayout.TrackLanes) / 4.0);
        /// <summary>トラックの線（内の縁から、レーンの線ごと）。中心 S04、長い向きは東西。点はマス。</summary>
        public static List<List<Vector2>> TrackLines()
        {
            var c = V(L.SiteOf("S04").pos); var res = new List<List<Vector2>>();
            for (int k = 0; k <= SeasideLayout.TrackLanes; k++)
            {
                float R = (float)(SeasideLayout.TrackInnerR + k * SeasideLayout.TrackLane) / 4f, half = (float)SeasideLayout.TrackStraight / 8f; var l = new List<Vector2>();
                for (int i = 0; i <= 48; i++) { float t = Mathf.PI * (-0.5f + i / 48f); l.Add(c + new Vector2(half + Mathf.Cos(t) * R, Mathf.Sin(t) * R)); }
                for (int i = 0; i <= 48; i++) { float t = Mathf.PI * (0.5f + i / 48f); l.Add(c + new Vector2(-half + Mathf.Cos(t) * R, Mathf.Sin(t) * R)); }
                l.Add(l[0]); res.Add(l);
            }
            return res;
        }
    }
}
