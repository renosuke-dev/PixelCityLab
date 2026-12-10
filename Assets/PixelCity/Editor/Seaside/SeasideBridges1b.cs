using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using PixelCity.Behavior;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-11（指示：海辺の町 段1b 塊B）：橋に立体感（つめた形だけ。段1の形の橋は変えない）。
    /// - 車道の橋（海岸通り）：★本人の決定の「① 鉄のアーチ」。車道の両側（縁石の上）に弓なりの鉄のアーチ、縦の吊り材 7本、アーチの上の横の梁 3本、
    ///   アーチの足の受け。橋げたの側面を深く（鉄の塗装）、水切りの形の橋脚、欄干の柱（頭の飾り）と手すり、親柱の灯り（光の輪）、橋の下の水面の影（網点）と、橋脚の下流の白い泡。
    ///   床の反りは海抜の関数（SeasideElevation.BridgeCamber）。
    /// - 人の橋：木の、反った橋（太鼓橋のゆるい形。床の高さは SeasideElevation.FootDeck）。木の床板、木の欄干（柱・上と中の手すり・柱の頭）、床の下の木の桁、石の橋脚と橋台。
    /// 絵は Codex の原案から作った橋の素材（Art/Textures/Seaside1b/br_*。1m＝32ドット）。
    /// </summary>
    public static class SeasideBridges1b
    {
        const string Tex = "Seaside1b";
        static Material Lit(string n, string tex, float sm = 0.2f) => CornerBuilder.Lit(n, $"{Tex}/{tex}.png", Color.white, sm);
        public static Material Steel => Lit("M_Seaside1b_BridgeSteel", "br_steel", 0.35f);
        public static Material SteelWorn => Lit("M_Seaside1b_BridgeSteelWorn", "br_steel_worn", 0.3f);
        public static Material SteelBar => Lit("M_Seaside1b_BridgeSteelBar", "br_steel_bar", 0.35f);
        public static Material WoodDeck => Lit("M_Seaside1b_BridgeWoodDeck", "br_wood_deck", 0.15f);
        public static Material WoodRail => Lit("M_Seaside1b_BridgeWoodRail", "br_wood_rail", 0.15f);
        public static Material Stone => Lit("M_Seaside1b_BridgeStone", "br_stone", 0.1f);
        public static Material Pier => Lit("M_Seaside1b_BridgePier", "br_pier", 0.15f);

        /// <summary>a → b の、四角い断面の梁（side＝横の向き。w＝横の幅、h＝縦の幅）。UV はマス（絵の大きさは材料が決める）。</summary>
        public static void Beam(SchoolC3.MB g, Material m, Vector3 a, Vector3 b, Vector3 side, float w, float h)
        {
            var t = (b - a); float len = t.magnitude; if (len < 1e-5f) return; t /= len;
            side = (side - t * Vector3.Dot(side, t)).normalized; var up = Vector3.Cross(t, side).normalized; if (up.y < 0) up = -up;
            Sweep(g, m, new List<Vector3> { a, b }, new List<Vector3> { side, side }, new List<Vector3> { up, up }, w, h, true);
        }

        /// <summary>点の列に沿った、四角い断面の管（断面は、横 side・上 up の向き）。caps：両端をふさぐ。絵の縦を、長さの向きに貼る。</summary>
        public static void Sweep(SchoolC3.MB g, Material m, List<Vector3> p, List<Vector3> side, List<Vector3> up, float w, float h, bool caps)
        {
            int si = g.S(m); float acc = 0;
            Vector3[] Ring(int i) { var s = side[i] * (w * 0.5f); var u = up[i] * (h * 0.5f); return new[] { p[i] - s - u, p[i] + s - u, p[i] + s + u, p[i] - s + u }; }
            float[] perim = { 0, w, w + h, 2 * w + h, 2 * (w + h) };
            for (int i = 0; i + 1 < p.Count; i++)
            {
                var r0 = Ring(i); var r1 = Ring(i + 1); float l = (p[i + 1] - p[i]).magnitude;
                for (int k = 0; k < 4; k++)
                {
                    int k2 = (k + 1) % 4; var n = ((r0[k] + r0[k2]) * 0.5f - p[i]).normalized;
                    g.b.AddQuadFacing(si, r0[k], r1[k], r1[k2], r0[k2], new Vector2(perim[k], acc), new Vector2(perim[k], acc + l), new Vector2(perim[k + 1], acc + l), new Vector2(perim[k + 1], acc), n); // 絵の縦＝長さの向き（木目・筋が長さに沿う）
                }
                acc += l;
            }
            if (!caps) return;
            foreach (int e in new[] { 0, p.Count - 1 })
            {
                var r = Ring(e); var n = e == 0 ? (p[0] - p[1]).normalized : (p[e] - p[e - 1]).normalized;
                g.b.AddQuadFacing(si, r[0], r[1], r[2], r[3], new Vector2(0, 0), new Vector2(w, 0), new Vector2(w, h), new Vector2(0, h), n);
            }
        }

        /// <summary>縦の柱（四角。頭に小さな飾り）。</summary>
        static void Post(SchoolC3.MB g, Material m, Vector3 foot, float top, float w, Vector3 side, float cap)
        {
            Beam(g, m, foot, new Vector3(foot.x, top, foot.z), side, w, w);
            if (cap > 0) { Beam(g, m, new Vector3(foot.x, top, foot.z), new Vector3(foot.x, top + cap * 0.6f, foot.z), side, cap, cap); Beam(g, m, new Vector3(foot.x, top + cap * 0.6f, foot.z), new Vector3(foot.x, top + cap * 1.1f, foot.z), side, cap * 0.5f, cap * 0.5f); }
        }

        /// <summary>網点の影の材料（暗い水の色の、1ドットの規則的な網点。河口の混ざる水と同じベイヤーの並び。標準の密度で貼る）。</summary>
        static Material ShadowMat(int dens)
        {
            string rel = $"{Tex}/br_shadow_d{dens}.png", path = $"{PixelAssetUtil.TextureFolder}/{rel}";
            if (!System.IO.File.Exists(path))
            {
                int[] bayer = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 }; var t = new Texture2D(32, 32, TextureFormat.RGBA32, false); var px = new Color32[32 * 32];
                for (int y = 0; y < 32; y++) for (int x = 0; x < 32; x++) px[y * 32 + x] = bayer[(y % 4) * 4 + (x % 4)] < Mathf.RoundToInt(dens * 16 / 100f) ? new Color32(14, 24, 30, 255) : new Color32(14, 24, 30, 0);
                t.SetPixels32(px); System.IO.File.WriteAllBytes(path, t.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(t); AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                var ti = (TextureImporter)AssetImporter.GetAtPath(path); if (!ti.alphaIsTransparency || ti.wrapMode != TextureWrapMode.Repeat) { ti.alphaIsTransparency = true; ti.wrapMode = TextureWrapMode.Repeat; ti.SaveAndReimport(); }
            }
            var m = PixelAssetUtil.EnsureCutoutMaterial($"M_Seaside1b_BridgeShadow_d{dens}", rel, 0.5f, 0.5f);
            m.SetFloat("_ReceiveShadows", 0f); m.EnableKeyword("_RECEIVE_SHADOWS_OFF"); EditorUtility.SetDirty(m); return m;
        }

        // ================= 車道の橋（鉄のアーチ） =================
        public static string RoadArch(SchoolC3.MB g, Func<float, float, float, Vector3> P, Vector2 C, Vector2 D, float L, float hw, float rh, float deckWalk, Transform parent, string folder)
        {
            var N = new Vector2(-D.y, D.x); var N3 = new Vector3(N.x, 0, N.y); var D3 = new Vector3(D.x, 0, D.y);
            float Ls = L - 0.22f, H = 2.0f, aw = 0.075f, ah = 0.095f; var log = new List<string>();
            float ArchY(float s, float off) => P(s, off, deckWalk).y + 0.05f + H * (1 - (s / Ls) * (s / Ls));
            int hangers = 0;
            foreach (float sg in new[] { -1f, 1f })
            {
                float off = sg * (rh + 0.045f);
                var pts = new List<Vector3>(); var sides = new List<Vector3>(); var ups = new List<Vector3>();
                for (int i = 0; i <= 32; i++)
                {
                    float s = -Ls + 2 * Ls * i / 32f; var q = P(s, off, 0); var pt = new Vector3(q.x, ArchY(s, off), q.z);
                    pts.Add(pt); sides.Add(N3);
                }
                for (int i = 0; i < pts.Count; i++) { var tng = (pts[Math.Min(pts.Count - 1, i + 1)] - pts[Math.Max(0, i - 1)]).normalized; ups.Add(Vector3.Cross(tng, N3).normalized * (Vector3.Cross(tng, N3).y < 0 ? -1 : 1)); }
                Sweep(g, Steel, pts, sides, ups, aw, ah, true);
                // アーチの足の受け（鉄の箱）
                foreach (float se in new[] { -Ls, Ls }) { var q = P(se, off, deckWalk); Beam(g, SteelWorn, q, q + Vector3.up * 0.12f, D3, 0.16f, 0.12f); }
                // 吊り材 7本
                for (int k = 1; k <= 7; k++)
                {
                    float s = -Ls + 2 * Ls * k / 8f; var foot = P(s, off, deckWalk); float top = ArchY(s, off) - ah * 0.4f;
                    Beam(g, SteelBar, foot, new Vector3(foot.x, top, foot.z), N3, 0.024f, 0.024f); hangers++;
                }
            }
            // アーチの上の横の梁 3本（車が通る高さの上）
            foreach (float f in new[] { -0.42f, 0f, 0.42f })
            {
                float s = f * Ls; var a = P(s, -(rh + 0.045f), 0); var b = P(s, rh + 0.045f, 0); float y = ArchY(s, rh) - 0.02f;
                Beam(g, Steel, new Vector3(a.x, y, a.z), new Vector3(b.x, y, b.z), D3, 0.055f, 0.06f);
            }
            // 欄干：柱（頭の飾り）と手すり（外の縁）
            int posts = 0; float rA = -L + 0.35f, rB = L - 0.35f;
            foreach (float sg in new[] { -1f, 1f })
            {
                float off = sg * (hw - 0.03f); int n = Mathf.Max(2, Mathf.RoundToInt((rB - rA) / 0.7f));
                var rail = new List<Vector3>(); var rs = new List<Vector3>(); var ru = new List<Vector3>();
                for (int i = 0; i <= n; i++)
                {
                    float s = Mathf.Lerp(rA, rB, i / (float)n); var foot = P(s, off, deckWalk);
                    Post(g, SteelBar, foot, foot.y + 0.27f, 0.032f, D3, 0.05f); posts++;
                }
                for (int i = 0; i <= 24; i++) { float s = Mathf.Lerp(rA, rB, i / 24f); var q = P(s, off, deckWalk); rail.Add(q + Vector3.up * 0.265f); rs.Add(N3); ru.Add(Vector3.up); }
                Sweep(g, Steel, rail, rs, ru, 0.04f, 0.026f, true);
            }
            log.Add($"鉄のアーチ 2（高さ {H * 4:F0}m）、吊り材 {hangers}、横の梁 3、欄干の柱 {posts}");
            return string.Join("、", log);
        }

        /// <summary>親柱の灯り（灯りの箱と、光の輪の交差した板 2枚）。</summary>
        public static int NewelLamps(Transform parent, List<Vector3> tops)
        {
            var glow = AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/M_LampGlowD.mat");
            var halo = AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/LookTest/M_LampHalo_C3.mat");
            var root = new GameObject("親柱の灯り（段1b）"); root.transform.SetParent(parent, false); int n = 0;
            var quad = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            foreach (var t in tops)
            {
                var lamp = GameObject.CreatePrimitive(PrimitiveType.Cube); UnityEngine.Object.DestroyImmediate(lamp.GetComponent<Collider>());
                lamp.name = "灯り"; lamp.transform.SetParent(root.transform, false); lamp.transform.position = t + Vector3.up * 0.07f; lamp.transform.localScale = new Vector3(0.09f, 0.13f, 0.09f);
                if (glow != null) lamp.GetComponent<MeshRenderer>().sharedMaterial = glow;
                if (halo != null)
                    foreach (float yaw in new[] { 0f, 90f })
                    {
                        var h = new GameObject("光の輪"); h.transform.SetParent(root.transform, false); h.transform.position = t + Vector3.up * 0.07f; h.transform.rotation = Quaternion.Euler(0, yaw, 0); h.transform.localScale = Vector3.one * 0.55f;
                        h.AddComponent<MeshFilter>().sharedMesh = quad; var mr = h.AddComponent<MeshRenderer>(); mr.sharedMaterial = halo; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    }
                n++;
            }
            return n;
        }

        /// <summary>水切りの形の橋脚（流れの向き along に長く、上流と下流が尖る）。</summary>
        public static void Cutwater(SchoolC3.MB g, Vector3 c, Vector3 along, Vector3 across, float halfLen, float halfThick, float y0, float y1)
        {
            int si = g.S(Pier); float tip = halfThick * 1.4f;
            var pl = new[] { c - along * halfLen, c - along * (halfLen - tip) - across * halfThick, c + along * (halfLen - tip) - across * halfThick, c + along * halfLen, c + along * (halfLen - tip) + across * halfThick, c - along * (halfLen - tip) + across * halfThick };
            float acc = 0;
            for (int i = 0; i < pl.Length; i++)
            {
                var a = pl[i]; var b = pl[(i + 1) % pl.Length]; float l = Vector3.Distance(a, b); var n = Vector3.Cross(Vector3.up, b - a).normalized; if (Vector3.Dot(n, (a + b) * 0.5f - c) < 0) n = -n;
                g.b.AddQuadFacing(si, new Vector3(a.x, y0, a.z), new Vector3(b.x, y0, b.z), new Vector3(b.x, y1, b.z), new Vector3(a.x, y1, a.z), new Vector2(acc, y0), new Vector2(acc + l, y0), new Vector2(acc + l, y1), new Vector2(acc, y1), n); acc += l;
            }
            for (int i = 1; i + 1 < pl.Length; i++) g.b.AddQuadFacing(si, new Vector3(pl[0].x, y1, pl[0].z), new Vector3(pl[i].x, y1, pl[i].z), new Vector3(pl[i + 1].x, y1, pl[i + 1].z), new Vector3(pl[i + 1].x, y1, pl[i + 1].z), new Vector2(pl[0].x, pl[0].z), new Vector2(pl[i].x, pl[i].z), new Vector2(pl[i + 1].x, pl[i + 1].z), new Vector2(pl[i + 1].x, pl[i + 1].z), Vector3.up);
        }

        /// <summary>★橋の下の水面の影（網点）：床の真下は 50%、床の外の縁の 1m は 25%。川の水面の中だけ（水面の高さに沿う）。白い泡は川の水面（SeasideWater）の今の作り。</summary>
        public static int WaterShadow(SchoolC3.MB g, Vector2 C, Vector2 D, float L, float hw)
        {
            var E = SeasidePlan.E; var N = new Vector2(-D.y, D.x); int n = 0; const float st = 0.25f;
            foreach (var (dens, o0, o1) in new[] { (50, -hw, hw), (25, -hw - 0.25f, -hw), (25, hw, hw + 0.25f) })
            {
                int si = g.S(ShadowMat(dens)); float y0 = dens == 50 ? 0.010f : 0.008f;
                for (float s = -L; s < L - 1e-4f; s += st)
                    for (float o = o0; o < o1 - 1e-4f; o += st)
                    {
                        float s1 = Mathf.Min(L, s + st), oo1 = Mathf.Min(o1, o + st); var cc = C + D * ((s + s1) * 0.5f) + N * ((o + oo1) * 0.5f);
                        var (rs, rd, _, _, _) = E.Nearest(cc.x, cc.y); var (_, rh) = E.At(rs); if (Mathf.Abs((float)rd) > rh - 0.02) continue;
                        Vector3 V(float a, float b) { var q = C + D * a + N * b; var (qs, _, _, _, _) = E.Nearest(q.x, q.y); var (w, _) = E.At(qs); return new Vector3(q.x, SeasidePlan.UY(w) + y0, q.y); }
                        var v0 = V(s, o); var v1 = V(s1, o); var v2 = V(s1, oo1); var v3 = V(s, oo1);
                        g.b.AddQuadFacing(si, v0, v1, v2, v3, new Vector2(v0.x, v0.z), new Vector2(v1.x, v1.z), new Vector2(v2.x, v2.z), new Vector2(v3.x, v3.z), Vector3.up); n++;
                    }
            }
            return n;
        }

        /// <summary>人の橋のたもとの石の段（2段。床の端から外へ）。</summary>
        public static void FootSteps(SchoolC3.MB g, Func<float, float, float, Vector3> P, Vector2 C, Vector2 D, float L, float hw)
        {
            var E = SeasidePlan.E; var N3 = new Vector3(-D.y, 0, D.x); var D3 = new Vector3(D.x, 0, D.y);
            foreach (float se in new[] { -1f, 1f })
            {
                var end = P(se * L, 0, 0); var ground = C + D * (se * (L + 0.25f)); float gy = SeasidePlan.Hl(ground.x, ground.y), rise = end.y - gy;
                for (int k = 0; k < 2; k++)
                {
                    float top = gy + rise * (2 - k) / 3f; var c = end + D3 * se * (0.07f + 0.13f * k);
                    float lo = Mathf.Min(SeasidePlan.Hg(c.x, c.z), gy) - 0.05f;
                    var a = D3 * 0.065f; var b = N3 * (hw + 0.02f); int si = g.S(Stone); var cc = new Vector3(c.x, 0, c.z);
                    var p = new[] { cc - a - b, cc + a - b, cc + a + b, cc - a + b };
                    for (int i = 0; i < 4; i++) { var p0 = p[i]; var p1 = p[(i + 1) % 4]; var nn = Vector3.Cross(Vector3.up, p1 - p0).normalized; if (Vector3.Dot(nn, (p0 + p1) * 0.5f - cc) < 0) nn = -nn; float u0 = Vector3.Dot(p0, new Vector3(-nn.z, 0, nn.x)), u1 = Vector3.Dot(p1, new Vector3(-nn.z, 0, nn.x)); g.b.AddQuadFacing(si, new Vector3(p0.x, lo, p0.z), new Vector3(p1.x, lo, p1.z), new Vector3(p1.x, top, p1.z), new Vector3(p0.x, top, p0.z), new Vector2(u0, lo), new Vector2(u1, lo), new Vector2(u1, top), new Vector2(u0, top), nn); }
                    g.b.AddQuadFacing(si, new Vector3(p[0].x, top, p[0].z), new Vector3(p[1].x, top, p[1].z), new Vector3(p[2].x, top, p[2].z), new Vector3(p[3].x, top, p[3].z), new Vector2(p[0].x, p[0].z), new Vector2(p[1].x, p[1].z), new Vector2(p[2].x, p[2].z), new Vector2(p[3].x, p[3].z), Vector3.up);
                }
            }
        }

        // ================= 人の橋（木の、反った橋） =================
        public static string WoodenFoot(SchoolC3.MB g, Func<float, float, float, Vector3> P, Vector2 C, Vector2 D, float L, float hw)
        {
            var N = new Vector2(-D.y, D.x); var N3 = new Vector3(N.x, 0, N.y); var D3 = new Vector3(D.x, 0, D.y);
            int segs = Mathf.CeilToInt(2 * L / 0.25f);
            // 床板（板は橋を横切る向き。絵の横＝橋の幅、縦＝橋の長さ）と、床の縁の側面
            int sd = g.S(WoodDeck), sr = g.S(WoodRail); float acc = 0;
            for (int i = 0; i < segs; i++)
            {
                float s0 = -L + 2 * L * i / segs, s1 = -L + 2 * L * (i + 1) / segs; float l = (P(s1, 0, 0) - P(s0, 0, 0)).magnitude;
                var a0 = P(s0, -hw, 0); var a1 = P(s1, -hw, 0); var a2 = P(s1, hw, 0); var a3 = P(s0, hw, 0);
                g.b.AddQuadFacing(sd, a0, a1, a2, a3, new Vector2(0, acc), new Vector2(0, acc + l), new Vector2(2 * hw, acc + l), new Vector2(2 * hw, acc), Vector3.up);
                foreach (float sg in new[] { -1f, 1f }) { var b0 = P(s0, sg * hw, 0); var b1 = P(s1, sg * hw, 0); var b2 = P(s1, sg * hw, -0.07f); var b3 = P(s0, sg * hw, -0.07f); g.b.AddQuadFacing(sr, b0, b1, b2, b3, new Vector2(0, acc), new Vector2(0, acc + l), new Vector2(0.07f, acc + l), new Vector2(0.07f, acc), sg * N3); }
                { var b0 = P(s0, -hw, -0.07f); var b1 = P(s1, -hw, -0.07f); var b2 = P(s1, hw, -0.07f); var b3 = P(s0, hw, -0.07f); g.b.AddQuadFacing(sr, b0, b1, b2, b3, new Vector2(0, acc), new Vector2(0, acc + l), new Vector2(2 * hw, acc + l), new Vector2(2 * hw, acc), Vector3.down); }
                acc += l;
            }
            // 床の下の木の桁 2本（反りに沿って）
            foreach (float sg in new[] { -1f, 1f })
            {
                var pts = new List<Vector3>(); var sides = new List<Vector3>(); var ups = new List<Vector3>();
                for (int i = 0; i <= 24; i++) { float s = Mathf.Lerp(-L + 0.05f, L - 0.05f, i / 24f); pts.Add(P(s, sg * (hw - 0.12f), -0.12f)); sides.Add(N3); ups.Add(Vector3.up); }
                Sweep(g, WoodRail, pts, sides, ups, 0.08f, 0.1f, true);
            }
            // 欄干：木の柱（頭の飾り）、上と中の手すり
            int posts = 0; float rA = -L + 0.2f, rB = L - 0.2f;
            foreach (float sg in new[] { -1f, 1f })
            {
                float off = sg * (hw - 0.035f); int n = Mathf.Max(2, Mathf.RoundToInt((rB - rA) / 0.6f));
                for (int i = 0; i <= n; i++) { float s = Mathf.Lerp(rA, rB, i / (float)n); var foot = P(s, off, 0); Post(g, WoodRail, foot, foot.y + 0.25f, 0.04f, D3, 0.055f); posts++; }
                foreach (float hgt in new[] { 0.245f, 0.12f })
                {
                    var rail = new List<Vector3>(); var rs = new List<Vector3>(); var ru = new List<Vector3>();
                    for (int i = 0; i <= 32; i++) { float s = Mathf.Lerp(rA, rB, i / 32f); rail.Add(P(s, off, 0) + Vector3.up * hgt); rs.Add(N3); ru.Add(Vector3.up); }
                    Sweep(g, WoodRail, rail, rs, ru, hgt > 0.2f ? 0.045f : 0.03f, hgt > 0.2f ? 0.035f : 0.025f, true);
                }
            }
            return $"木の反った橋（中央の反り {SeasideElevation.FootArchM:F1}m）、床板、桁 2、欄干の柱 {posts}、手すり 4";
        }
    }
}
