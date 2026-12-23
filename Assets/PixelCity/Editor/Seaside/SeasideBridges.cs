using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using PixelCity.Behavior;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-10（指示：海辺の町 段1 塊C-5・C-6）：橋。前回（NewTown_Sea の SeaTownRiver.BuildBridges）の作りを、海辺の町の 2本の橋（JSON の B1・B2）に合わせた物。
    /// - 車道の橋（海岸通り。★両側に歩道）：床は道の高さ（車道・縁石・歩道。道と同じ断面）、欄干（左右で同じ範囲）、親柱 4、橋げた 2、橋脚（川の中に 1）、両岸の橋台（石）。
    /// - 人だけが渡る橋（噴水広場の東。幅 5m）：敷石の床（両岸の川沿いの道の高さを、まっすぐつなぐ）、欄干、橋脚 2（護岸の上）、両岸の台。木の橋への作り替えは段2。
    /// </summary>
    public static class SeasideBridges
    {
        internal const float DeckRoad = -0.029f, DeckWalk = 0.004f, Dot = 1f / 128f;
        public const float DeckRoadY = DeckRoad, DeckWalkY = DeckWalk; // 点検が使う（床の車道・歩道の、道の高さからの差）
        public static readonly List<(string name, float leftA, float leftB, float rightA, float rightB)> Rails = new List<(string, float, float, float, float)>();
        public static (Vector2 c, Vector2 d, float halfLen, float halfWidth) RoadBridge, FootBridge;
        public static float FootY0, FootY1;

        public static void Prepare()
        {
            var poly = SeasidePlan.B.polys[SeasidePlan.BridgeRoad]; var r = SeasidePlan.Shape.roads[SeasidePlan.BridgeRoad];
            var a = poly.At(SeasidePlan.BridgeS0); var b = poly.At(SeasidePlan.BridgeS1);
            RoadBridge = ((a + b) * 0.5f, (b - a).normalized, (b - a).magnitude * 0.5f, r.HalfLane + Mathf.Max(r.Side(true), r.Side(false)));
            var fb = SeasidePlan.L.Bridges.First(x => x.foot); var fa = SeasidePlan.V(fb.a); var fbb = SeasidePlan.V(fb.b);
            FootBridge = ((fa + fbb) * 0.5f, (fbb - fa).normalized, (fbb - fa).magnitude * 0.5f, (float)fb.deckWidth * 0.5f);
            FootY0 = SeasidePlan.Hl(fa.x, fa.y) + 0.02f; FootY1 = SeasidePlan.Hl(fbb.x, fbb.y) + 0.02f;
        }

        /// <summary>欄干の左右の範囲（作るときと同じ式）。点検が使う。</summary>
        public static List<(string name, float leftA, float leftB, float rightA, float rightB)> RailRanges()
        {
            Prepare(); var l = new List<(string, float, float, float, float)>();
            float L1 = RoadBridge.halfLen; l.Add(("車道の橋", -L1 + 0.35f, L1 - 0.35f, -L1 + 0.35f, L1 - 0.35f));
            float L2 = FootBridge.halfLen; l.Add(("人の橋", -L2 + 0.2f, L2 - 0.2f, -L2 + 0.2f, L2 - 0.2f));
            return l;
        }

        /// <summary>段1b：車道の橋の橋脚の、流れの向きの半分の長さ（床の幅を、流れの向きに測る。泡の始まりにも使う）。</summary>
        public static float PierHalfAlong(Vector3 along) { Prepare(); var N = new Vector2(-RoadBridge.d.y, RoadBridge.d.x); return (RoadBridge.halfWidth + 0.25f) / Mathf.Max(0.35f, Mathf.Abs(Vector2.Dot(new Vector2(along.x, along.z), N))); }

        /// <summary>人の橋の床の高さ（両端の高さをまっすぐつなぐ）。</summary>
        public static float FootDeckY(float s)
        {
            if (!SeasideCompact.On) return Mathf.Lerp(FootY0, FootY1, Mathf.InverseLerp(-FootBridge.halfLen, FootBridge.halfLen, s));
            var q = FootBridge.c + FootBridge.d * Mathf.Clamp(s, -FootBridge.halfLen, FootBridge.halfLen); return SeasidePlan.UY(SeasidePlan.E.FootDeck(q.x, q.y)); // 段1b：海抜の関数の床（反り）
        }

        public static string Build(Transform parent, string folder)
        {
            Prepare(); Rails.Clear(); var E = SeasidePlan.E;
            Material M(string n) => AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/{n}.mat");
            var stone = M("M_C3_Stone"); var conc = CornerBuilder.Lit("M_C3_BridgeConcrete", $"{CornerC3.TexSub}/bridge_concrete_c3.png", Color.white, 0.1f);
            var railing = PixelAssetUtil.EnsureCutoutMaterial("M_C3_BridgeRailing", $"{CornerC3.TexSub}/part_bridge_railing_c3.png", 0.25f);
            var post = PixelAssetUtil.EnsureCutoutMaterial("M_C3_BridgePost", $"{CornerC3.TexSub}/part_bridge_post_c3.png", 0.25f);
            var road = M("M_C3_Road"); var sidewalk = M("M_C3_Sidewalk"); var curb = M("M_C3_Curb"); var paving = M("M_C3_Paving");
            var go = new GameObject("橋"); go.transform.SetParent(parent, false); var log = new List<string>();
            // ---- 車道の橋 ----
            {
                var (C, D, L, hw) = RoadBridge; var g = new SchoolC3.MB(); var N = new Vector2(-D.y, D.x); float rh = SeasidePlan.Shape.roads[SeasidePlan.BridgeRoad].HalfLane;
                bool c1b = SeasideCompact.On; float under = c1b ? -0.27f : -0.16f; var newelTops = new List<Vector3>();
                Vector3 P(float s, float off, float dy) { var q = C + D * s + N * off; return new Vector3(q.x, SeasidePlan.Hr(q.x, q.y) + dy, q.y); }
                int segs = Mathf.CeilToInt(2 * L / 0.25f);
                for (int i = 0; i < segs; i++)
                {
                    float s0 = -L + 2 * L * i / segs, s1 = -L + 2 * L * (i + 1) / segs;
                    void Q(Material m, float o0, float o1, float dy, Vector3 n) { int si = g.S(m); var a0 = P(s0, o0, dy); var a1 = P(s1, o0, dy); var a2 = P(s1, o1, dy); var a3 = P(s0, o1, dy); g.b.AddQuadFacing(si, a0, a1, a2, a3, new Vector2(a0.x, a0.z), new Vector2(a1.x, a1.z), new Vector2(a2.x, a2.z), new Vector2(a3.x, a3.z), n); }
                    Q(road, -rh, rh, DeckRoad, Vector3.up);
                    float cb = rh + TownLayoutBase.Curb;
                    Q(curb, rh, cb, DeckWalk, Vector3.up); Q(curb, -cb, -rh, DeckWalk, Vector3.up); Q(sidewalk, cb, hw, DeckWalk, Vector3.up); Q(sidewalk, -hw, -cb, DeckWalk, Vector3.up);
                    foreach (float sg in new[] { -1f, 1f })
                    {
                        int sc = g.S(curb); var c0 = P(s0, sg * rh, DeckWalk); var c1 = P(s1, sg * rh, DeckWalk); var c2 = P(s1, sg * rh, DeckRoad); var c3 = P(s0, sg * rh, DeckRoad);
                        g.b.AddQuadFacing(sc, c0, c1, c2, c3, new Vector2(s0, DeckWalk), new Vector2(s1, DeckWalk), new Vector2(s1, DeckRoad), new Vector2(s0, DeckRoad), new Vector3(-sg * N.x, 0, -sg * N.y));
                        int sk = g.S(c1b ? SeasideBridges1b.SteelWorn : conc); var a0 = P(s0, sg * hw, DeckWalk); var a1 = P(s1, sg * hw, DeckWalk); var a2 = P(s1, sg * hw, under); var a3 = P(s0, sg * hw, under); // 段1b：橋げたの側面を深く（鉄の塗装）
                        g.b.AddQuadFacing(sk, a0, a1, a2, a3, new Vector2(s0, a0.y), new Vector2(s1, a1.y), new Vector2(s1, a2.y), new Vector2(s0, a3.y), new Vector3(sg * N.x, 0, sg * N.y));
                    }
                    Q(conc, -hw, hw, under, Vector3.down);
                }
                float rA = -L + 0.35f, rB = L - 0.35f; int tiles = Mathf.Max(1, Mathf.RoundToInt((rB - rA) / (88 * Dot)));
                foreach (float sg in new[] { -1f, 1f })
                    for (int i = 0; i < tiles; i++)
                    {
                        float ta = Mathf.Lerp(rA, rB, (float)i / tiles), tb = Mathf.Lerp(rA, rB, (i + 1f) / tiles);
                        var pa = P(ta, sg * (hw - 0.02f), DeckWalk); var pb = P(tb, sg * (hw - 0.02f), DeckWalk); var mid = (pa + pb) * 0.5f; var right = pb - pa; var nn = new Vector3(sg * N.x, 0, sg * N.y);
                        g.Decal(railing, mid + Vector3.up * (18 * Dot), sg > 0 ? -right : right, Vector3.up * (36 * Dot), nn);
                        g.Decal(railing, mid + Vector3.up * (18 * Dot) - nn * (2 * Dot), sg > 0 ? right : -right, Vector3.up * (36 * Dot), -nn);
                    }
                Rails.Add(("車道の橋", rA, rB, rA, rB));
                foreach (float sg in new[] { -1f, 1f }) foreach (float se in new[] { rA - 0.12f, rB + 0.12f })
                    {
                        var p = P(se, sg * (hw + 0.06f), DeckWalk); var ax = new Vector3(D.x, 0, D.y); var ay = new Vector3(N.x, 0, N.y);
                        RotBox(g, c1b ? SeasideBridges1b.Stone : stone, new Vector3(p.x, 0, p.z), ax * (c1b ? 0.14f : 0.11f), ay * (c1b ? 0.14f : 0.11f), p.y - 0.3f, p.y + 0.5f); newelTops.Add(new Vector3(p.x, p.y + 0.5f, p.z)); // 段1b：親柱を太く
                        var nn = ax * Mathf.Sign(se); g.Decal(post, p + Vector3.up * 0.25f + nn * 0.115f, Vector3.Cross(Vector3.up, nn) * 0.22f, Vector3.up * 0.5f, nn);
                    }
                foreach (float og in new[] { -1f, 1f })
                {
                    var pa = P(-L, og * (hw - 0.35f), 0); var pb = P(L, og * (hw - 0.35f), 0); var cm = (pa + pb) * 0.5f; float yTop = Mathf.Min(pa.y, pb.y) - 0.16f;
                    RotBox(g, c1b ? SeasideBridges1b.Steel : conc, new Vector3(cm.x, 0, cm.z), new Vector3(D.x, 0, D.y) * L, new Vector3(N.x, 0, N.y) * 0.1f, yTop - 0.12f, yTop);
                }
                {
                    var (sc, _, _, _, _) = E.Nearest(C.x, C.y); var (cx, cz) = E.PointAt(sc); float bed = SeasidePlan.Hg((float)cx, (float)cz) - 0.15f;
                    var (rdx, rdz) = E.DirAt(sc); var along = new Vector3((float)rdx, 0, (float)rdz); var acr = new Vector3(-(float)rdz, 0, (float)rdx);
                    float top = P(0, 0, 0).y - 0.16f - 0.12f;
                    if (!c1b) RotBox(g, conc, new Vector3((float)cx, 0, (float)cz), along * 0.16f, acr * (hw * 0.9f / Mathf.Max(0.35f, Mathf.Abs(Vector2.Dot(new Vector2(acr.x, acr.z), N)))), bed, top);
                    else
                    {
                        // ★段1b：水切りの形の橋脚（流れの向きに長く、上流と下流が尖る）、橋の下の水面の影（網点）、橋脚の下流の白い泡
                        float lenAlong = PierHalfAlong(along);
                        SeasideBridges1b.Cutwater(g, new Vector3((float)cx, 0, (float)cz), along, acr, lenAlong, 0.13f, bed, P(0, 0, under).y - 0.01f);
                        log.Add($"水面の網点の影 {SeasideBridges1b.WaterShadow(g, C, D, L, hw)}面");
                        log.Add(SeasideBridges1b.RoadArch(g, (ss, oo, dd) => P(ss, oo, dd), C, D, L, hw, rh, DeckWalk, go.transform, folder));
                    }
                }
                foreach (float se in new[] { -1f, 1f })
                {
                    float s = se * (L - 0.15f); var pc = P(s, 0, 0);
                    float lo = float.MaxValue; for (float o = -hw - 0.2f; o <= hw + 0.2f; o += 0.1f) { var q = C + D * s + N * o; lo = Mathf.Min(lo, SeasidePlan.Hg(q.x, q.y)); }
                    RotBox(g, c1b ? SeasideBridges1b.Stone : stone, new Vector3(pc.x, 0, pc.z), new Vector3(D.x, 0, D.y) * 0.18f, new Vector3(N.x, 0, N.y) * (hw + 0.2f), lo - 0.2f, pc.y - 0.16f);
                }
                var (mesh, mats) = g.Save($"{folder}/RoadBridge_Mesh.asset");
                var bgo = new GameObject("車道の橋（海岸通り。歩道つき）"); bgo.transform.SetParent(go.transform, false); bgo.AddComponent<MeshFilter>().sharedMesh = mesh; bgo.AddComponent<MeshRenderer>().sharedMaterials = mats;
                if (c1b) log.Add($"親柱の灯り {SeasideBridges1b.NewelLamps(bgo.transform, newelTops)}");
                var (wsc, _, _, _, _) = E.Nearest(C.x, C.y); var (wl, _) = E.At(wsc);
                log.Add($"車道の橋：長さ {2 * L * 4:F0}m、幅 {2 * hw * 4:F1}m、床の下（橋げたの下）と水面の差 {(P(0, 0, -0.28f).y - SeasidePlan.UY(wl)) * 4:F1}m、欄干の絵 {tiles}枚×2");
            }
            // ---- 人だけが渡る橋 ----
            {
                var (C, D, L, hw) = FootBridge; var N = new Vector2(-D.y, D.x); var g = new SchoolC3.MB(); bool c1b = SeasideCompact.On;
                Vector3 P(float s, float off, float dy) { var q = C + D * s + N * off; return new Vector3(q.x, FootDeckY(s) + dy, q.y); }
                int segs = c1b ? 0 : Mathf.CeilToInt(2 * L / 0.5f); // 段1b：木の、反った橋（床・欄干は SeasideBridges1b）
                if (c1b) log.Add(SeasideBridges1b.WoodenFoot(g, (ss, oo, dd) => P(ss, oo, dd), C, D, L, hw));
                for (int i = 0; i < segs; i++)
                {
                    float s0 = -L + 2 * L * i / segs, s1 = -L + 2 * L * (i + 1) / segs;
                    int si = g.S(paving); var a0 = P(s0, -hw, 0); var a1 = P(s1, -hw, 0); var a2 = P(s1, hw, 0); var a3 = P(s0, hw, 0);
                    g.b.AddQuadFacing(si, a0, a1, a2, a3, new Vector2(a0.x, a0.z), new Vector2(a1.x, a1.z), new Vector2(a2.x, a2.z), new Vector2(a3.x, a3.z), Vector3.up);
                    foreach (float sg in new[] { -1f, 1f }) { int sk = g.S(conc); var b0 = P(s0, sg * hw, 0); var b1 = P(s1, sg * hw, 0); var b2 = P(s1, sg * hw, -0.1f); var b3 = P(s0, sg * hw, -0.1f); g.b.AddQuadFacing(sk, b0, b1, b2, b3, new Vector2(s0, b0.y), new Vector2(s1, b1.y), new Vector2(s1, b2.y), new Vector2(s0, b3.y), new Vector3(sg * N.x, 0, sg * N.y)); }
                    { int sk = g.S(conc); var b0 = P(s0, -hw, -0.1f); var b1 = P(s1, -hw, -0.1f); var b2 = P(s1, hw, -0.1f); var b3 = P(s0, hw, -0.1f); g.b.AddQuadFacing(sk, b0, b1, b2, b3, new Vector2(b0.x, b0.z), new Vector2(b1.x, b1.z), new Vector2(b2.x, b2.z), new Vector2(b3.x, b3.z), Vector3.down); }
                }
                float rA = -L + 0.2f, rB = L - 0.2f; int tiles = c1b ? 0 : Mathf.Max(1, Mathf.RoundToInt((rB - rA) / (88 * Dot)));
                foreach (float sg in new[] { -1f, 1f })
                    for (int i = 0; i < tiles; i++)
                    {
                        float ta = Mathf.Lerp(rA, rB, (float)i / tiles), tb = Mathf.Lerp(rA, rB, (i + 1f) / tiles);
                        var pa = P(ta, sg * (hw - 0.02f), 0); var pb = P(tb, sg * (hw - 0.02f), 0); var mid = (pa + pb) * 0.5f; var right = pb - pa; var nn = new Vector3(sg * N.x, 0, sg * N.y);
                        g.Decal(railing, mid + Vector3.up * (18 * Dot), sg > 0 ? -right : right, Vector3.up * (36 * Dot), nn);
                        g.Decal(railing, mid + Vector3.up * (18 * Dot) - nn * (2 * Dot), sg > 0 ? right : -right, Vector3.up * (36 * Dot), -nn);
                    }
                Rails.Add(("人の橋", rA, rB, rA, rB));
                // 橋脚 2（護岸の上の縁）と、両岸の台
                var (sAx, _, _, _, _) = E.Nearest(C.x, C.y); var (_, halfR) = E.At(sAx);
                foreach (float sg in new[] { -1f, 1f })
                {
                    float s = sg * ((float)halfR + 0.35f); var pc = P(s, 0, 0); float lo = SeasidePlan.Hg(pc.x, pc.z) - 0.2f;
                    RotBox(g, c1b ? SeasideBridges1b.Stone : conc, new Vector3(pc.x, 0, pc.z), new Vector3(D.x, 0, D.y) * 0.12f, new Vector3(N.x, 0, N.y) * (hw * 0.85f), lo, pc.y - (c1b ? 0.2f : 0.1f));
                }
                if (c1b) SeasideBridges1b.FootSteps(g, (ss, oo, dd) => P(ss, oo, dd), C, D, L, hw);
                foreach (float se in new[] { -1f, 1f }) { var pc = P(se * (L - 0.12f), 0, 0); float lo = Mathf.Min(SeasidePlan.Hg(pc.x, pc.z), pc.y) - 0.3f; RotBox(g, c1b ? SeasideBridges1b.Stone : stone, new Vector3(pc.x, 0, pc.z), new Vector3(D.x, 0, D.y) * 0.14f, new Vector3(N.x, 0, N.y) * (hw + 0.1f), lo, pc.y - 0.01f); }
                var (mesh, mats) = g.Save($"{folder}/FootBridge_Mesh.asset");
                var fgo = new GameObject("人だけが渡る橋（噴水広場の東）"); fgo.transform.SetParent(go.transform, false); fgo.AddComponent<MeshFilter>().sharedMesh = mesh; fgo.AddComponent<MeshRenderer>().sharedMaterials = mats;
                var (fw, _) = E.At(sAx);
                log.Add($"人だけが渡る橋：長さ {2 * L * 4:F0}m、幅 {2 * hw * 4:F1}m、床と水面の差 {(P(0, 0, -0.1f).y - SeasidePlan.UY(fw)) * 4:F1}m、床の坂 {Mathf.Abs(FootY1 - FootY0) / (2 * L) * 100:F1}%");
            }
            return string.Join("、", log);
        }

        static void RotBox(SchoolC3.MB g, Material m, Vector3 c, Vector3 a, Vector3 b, float y0, float y1)
        {
            int s = g.S(m); var p = new[] { c - a - b, c + a - b, c + a + b, c - a + b };
            for (int i = 0; i < 4; i++)
            {
                var p0 = p[i]; var p1 = p[(i + 1) % 4]; var n = ((p0 + p1) * 0.5f - c); n.y = 0; n.Normalize();
                float u0 = Vector3.Dot(p0, new Vector3(-n.z, 0, n.x)), u1 = Vector3.Dot(p1, new Vector3(-n.z, 0, n.x));
                g.b.AddQuadFacing(s, new Vector3(p0.x, y0, p0.z), new Vector3(p1.x, y0, p1.z), new Vector3(p1.x, y1, p1.z), new Vector3(p0.x, y1, p0.z), new Vector2(u0, y0), new Vector2(u1, y0), new Vector2(u1, y1), new Vector2(u0, y1), n);
            }
            g.b.AddQuadFacing(s, new Vector3(p[0].x, y1, p[0].z), new Vector3(p[1].x, y1, p[1].z), new Vector3(p[2].x, y1, p[2].z), new Vector3(p[3].x, y1, p[3].z), new Vector2(p[0].x, p[0].z), new Vector2(p[1].x, p[1].z), new Vector2(p[2].x, p[2].z), new Vector2(p[3].x, p[3].z), Vector3.up);
        }
    }
}
