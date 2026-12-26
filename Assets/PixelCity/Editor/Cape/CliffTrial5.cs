using System;
using System.Collections.Generic;
using System.Linq;
using PixelCity.LookTest;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using K = PixelCity.EditorTools.DensitySample.K;
using P = PixelCity.EditorTools.CapePlan;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-26（指示：Phase 4 試し5。案56）：崖の割れ方。大きい割れ目（張り出し）→ 段 → かたまり → 欠け、の順に、平らな面で切り分ける。岩の立体と絵は RockFracture.cs。
    /// 局所の座標（ドット）：x＝縁に沿う、y＝高さ、z＝外。同じ種の数字なら、いつも同じ崖になる。
    /// </summary>
    public sealed class CliffFracture
    {
        readonly System.Random rng; readonly float top, bot; public readonly List<RockSolid> rocks = new List<RockSolid>(); int group; public readonly List<Vector2> pillars = new List<Vector2>(); // 幅、前への出方
        /// <summary>作り方の図のための、途中の段階：1 大きく割っただけ、2 小さく割った所まで、3 全部。ふだんは 3。</summary>
        readonly int stage; public CliffFracture(int seed, float top, float bot, int stage = 3) { rng = new System.Random(seed); this.top = top; this.bot = bot; this.stage = stage; }
        float R(float a, float b) => a + (float)rng.NextDouble() * (b - a); static float Rad(float d) => d * Mathf.Deg2Rad;

        /// <summary>辺（a→c、外の向き o。ドット）に、奥の壁・張り出し・手前の低い張り出しを並べる。corner0・corner1：その端が、出っぱった角（別の1本が立つので、あける）。</summary>
        public void Edge(Vector3 a, Vector3 c, Vector3 o, bool corner0, bool corner1)
        {
            var t = (c - a).normalized; float len = (c - a).magnitude, s = 0f;
            // ① 奥の壁：へこみの底になる、大きめの岩
            while (s < len) { float w = Mathf.Min(R(44f, 80f), len - s); if (len - s - w < 24f) w = len - s; Pillar(a + t * (s + w * 0.5f), t, o, w, R(0f, 5f), top, 0); s += w; }
            // ② 張り出し：幅は 0.6〜2.0（人の背丈＝1）。となりと、前への出方を 12ドット以上変える。間のへこみは 6〜28ドット
            s = corner0 ? R(40f, 48f) : R(0f, 6f); float end = corner1 ? len - R(40f, 48f) : len - 2f, last = -99f;
            while (end - s > 30f)
            {
                float w = Mathf.Min(33f + 70f * Mathf.Pow(R(0, 1), 1.4f), end - s); if (end - s - w < 34f) w = end - s; if (w > 108f) w *= 0.5f; float p; do p = R(17f, 62f); while (Mathf.Abs(p - last) < 12f); p = Mathf.Min(p, 16f + 0.85f * w); /* 細い物は、刃のように出さない */ last = p; float u = R(0, 1), drop = u < 0.42f ? 0.25f : u < 0.76f ? R(4f, 15f) : R(26f, 88f);
                Pillar(a + t * (s + w * 0.5f), t, o, w, p, top - drop, 1); s += w + (R(0, 1) < 0.38f ? R(17f, 28f) : R(6f, 13f));
            }
            // ③ 手前の低い張り出し：高さの 2〜6割。上の面が、棚になる
            s = corner0 ? 50f : 10f; while (s < end - 30f) { float w = R(46f, 80f); s += R(0f, 70f); if (s + w > end + 4f) break; Pillar(a + t * (s + w * 0.5f), t, o, w, R(56f, 78f), top * R(0.16f, 0.60f), 2); s += w + R(20f, 60f); }
            // ④ 海に落ちた岩
            for (int i = 0; i < 4; i++) Boulder(a + t * R(10f, len - 10f) + o * R(78f, 122f), t, o, R(9f, 21f));
        }

        /// <summary>張り出し1本。layer：0 奥の壁、1 張り出し、2 手前の低い張り出し。</summary>
        public void Pillar(Vector3 at, Vector3 t, Vector3 o, float W, float P0, float y1, int layer)
        {
            group++; if (layer > 0) pillars.Add(new Vector2(W, P0)); float lean = layer == 0 ? 0f : R(-0.06f, 0.06f), y = y1, prev = -99f, zc = -8f; Vector3 upN = Vector3.up; float upD = y1; bool first = true;
            while (y > bot + 1f)
            {
                // 段：高さ 56〜122。下の境は、少し傾ける。段ごとに、横へずらし、幅と出方を変える
                float h = R(56f, 122f); if (y - h < bot + 42f) h = y - bot; float yb = y - h, dep = top - (y + yb) * 0.5f, near = Mathf.Clamp01(1f - (yb - bot) / 100f); bool lastTier = yb <= bot + 1f;
                float wide = W * 0.5f * (layer == 0 ? 1f : R(0.88f, 1.08f) * (1f + 0.0008f * dep)), p = P0 + (layer == 0 ? R(-2f, 4f) : 0.05f * dep + near * near * R(5f, 17f) + R(-7f, 6f)); p = Mathf.Max(p, prev - 3f); prev = p; float x0 = layer == 0 ? 0f : lean * (y1 - y) + R(-6f, 6f);
                Vector3 dn = lastTier ? Vector3.up : new Vector3(R(-0.15f, 0.15f), 1f, R(-0.02f, 0.2f)).normalized; float dD = Vector3.Dot(dn, new Vector3(x0, yb, p));
                // 前の面：だ円に近い、角ばった形（3〜5面）
                var fr = new List<(Vector3 n, float d)>(); float[] ang = layer == 0 ? new[] { R(-13f, 13f) } : wide < 25f ? new[] { R(-82f, -70f), R(-40f, -14f), R(12f, 42f), R(68f, 82f) } : new[] { R(-80f, -66f), R(-54f, -34f), R(-20f, 2f), R(18f, 42f), R(60f, 80f) };
                foreach (float g in ang) { float sn = Mathf.Sin(Rad(g)), cs = Mathf.Cos(Rad(g)), q = p - zc, e = layer == 0 ? q : Mathf.Sqrt(wide * sn * wide * sn + q * cs * q * cs) * R(0.96f, 1.05f) * (1f + 0.09f * Mathf.Abs(Mathf.Sin(2f * Rad(g)))), la = R(0f, 0.09f); var n = new Vector3(sn * Mathf.Cos(la), Mathf.Sin(la), cs * Mathf.Cos(la)); fr.Add((n, e + Vector3.Dot(n, new Vector3(x0, (y + yb) * 0.5f, zc)))); }
                // 縦の割れ目：段ごとに、数・場所・傾きを変える（だから、上から下まで通らない）
                int nc = Mathf.Clamp(Mathf.RoundToInt(2f * wide / R(25f, 38f)), 1, 5); if (stage == 1) nc = 1; var side = new List<(Vector3 n, float d)>(); for (int i = 1; i < nc; i++) { float x = x0 - wide + 2f * wide * i / nc + R(-5f, 5f); var n = new Vector3(1f, R(-0.13f, 0.13f), R(-0.25f, 0.25f)).normalized; side.Add((n, Vector3.Dot(n, new Vector3(x, (y + yb) * 0.5f, p)))); }
                for (int c = 0; c < nc; c++)
                {
                    float cw = 2f * wide / nc, xc = x0 - wide + cw * (c + 0.5f), yy = y; Vector3 un = upN; float ud = upD; bool f1 = first;
                    while (true)
                    {
                        // 横の割れ目：列ごとに、別の高さ・別の傾き
                        float hh = Mathf.Clamp(cw * R(0.75f, 1.85f), 17f, 47f) * (layer == 0 ? 1.2f : 1f); bool end = yy - hh < yb + 13f || stage == 1; Vector3 ln = end ? dn : new Vector3(R(-0.17f, 0.17f), 1f, R(-0.02f, 0.22f)).normalized; float ld = end ? dD : Vector3.Dot(ln, new Vector3(xc, yy - hh, p));
                        var cell = RockSolid.Box(new Vector3(-240f, bot - 4f, -34f), new Vector3(240f, top + 2f, 240f)); bool ok = cell.Clip(un, ud, f1 ? RockSolid.Kind.Top : RockSolid.Kind.Cut) && cell.Clip(-ln, -ld, RockSolid.Kind.Cut); if (ok && c > 0) ok = cell.Clip(-side[c - 1].n, -side[c - 1].d, RockSolid.Kind.Cut); if (ok && c < nc - 1) ok = cell.Clip(side[c].n, side[c].d, RockSolid.Kind.Cut);
                        if (ok && layer == 0) ok = cell.Clip(Vector3.right, W * 0.5f, RockSolid.Kind.Cut) && cell.Clip(Vector3.left, W * 0.5f, RockSolid.Kind.Cut);
                        if (ok)
                        {
                            // 大きいかたまりの一部を、ななめに、もう1回割る
                            var parts = new List<RockSolid> { cell };
                            // 張り出しの横腹（両はしの列）：奥行きの向きにも割り、奥の方を引っこめる
                            RockSolid back = null; if (stage > 1 && layer > 0 && p > 30f && (c == 0 || c == nc - 1)) { float sg = nc == 1 ? 0f : c == 0 ? -1f : 1f; var n = new Vector3(sg * R(0.05f, 0.35f), R(-0.16f, 0.16f), -1f).normalized; float d = Vector3.Dot(n, new Vector3(xc, yy - hh * 0.5f, p * R(0.30f, 0.62f))); back = cell.Copy(); if (!cell.Clip(-n, -d, RockSolid.Kind.Cut)) { cell.f = back.f; back = null; } if (back != null && back.Clip(n, d, RockSolid.Kind.Cut)) parts.Add(back); }
                            if (stage > 1 && layer > 0 && cw > 25f && hh > 26f && R(0, 1) < 0.16f) { float g = Rad(R(30f, 60f) * (rng.Next(2) * 2 - 1)); var n = new Vector3(Mathf.Cos(g), Mathf.Sin(g), R(-0.15f, 0.15f)).normalized; float d = Vector3.Dot(n, new Vector3(xc + R(-4f, 4f), yy - hh * 0.5f + R(-4f, 4f), p)); var two = cell.Copy(); if (cell.Clip(n, d, RockSolid.Kind.Cut) && two.Clip(-n, -d, RockSolid.Kind.Cut)) parts.Add(two); }
                            foreach (var r in parts)
                            {
                                // かたまりごとに、前へ出す・引っこめる・少し回す。ときどき、1つ抜いて、くぼみにする
                                float u = R(0, 1), off = layer == 0 ? R(-3f, 3f) : u < 0.05f && !f1 && !end ? R(-19f, -11f) : u < 0.17f ? R(3f, 7f) : u < 0.32f ? R(-7f, -3f) : R(-2.5f, 2.5f); if (r == back) off = R(-9f, -1f); if (f1) off = Mathf.Max(off, -2f); if (stage < 3) off = 0f; var turn = Quaternion.Euler(R(-7f, 5f), R(-8f, 8f), 0f); bool live = true;
                                foreach (var (n, d) in fr) { var n2 = turn * n; var on = n * d; live &= r.Clip(n2, Vector3.Dot(n2, new Vector3(xc, yy - hh * 0.5f, 0f)) + (d - Vector3.Dot(n, new Vector3(xc, yy - hh * 0.5f, 0f))) + off, RockSolid.Kind.Front); if (!live) break; }
                                if (!live || !r.f.Any(q => q.kind == RockSolid.Kind.Front)) continue; var sz = r.Size; if (Mathf.Min(sz.x, sz.y) < 3f) continue; if (stage > 2) r.Weather(rng, layer == 0 ? 0.8f : 1f); r.deep = layer == 0; r.front = layer == 0 ? 0f : Mathf.Lerp(0.18f, 1f, Mathf.InverseLerp(p * 0.12f, p * 0.92f, r.f.Max(q => q.kind == RockSolid.Kind.Front || q.kind == RockSolid.Kind.Chip ? q.Mid.z : -99f))); r.group = group; r.Move(at, t, o); rocks.Add(r);
                            }
                        }
                        if (end) break; un = ln; ud = ld; yy -= hh; f1 = false;
                    }
                }
                upN = dn; upD = dD; y = yb; first = false;
            }
        }

        /// <summary>海に落ちた岩：玉を、でたらめな向きの面で削った形。</summary>
        void Boulder(Vector3 at, Vector3 t, Vector3 o, float r)
        {
            group++; var s = RockSolid.Box(Vector3.one * -r * 1.2f, Vector3.one * r * 1.2f); foreach (var a in s.f) a.kind = RockSolid.Kind.Front; for (int i = 0; i < 13; i++) { var n = new Vector3(R(-1, 1), R(-0.4f, 1), R(-1, 1)).normalized; s.Clip(n, r * R(0.72f, 1f), RockSolid.Kind.Front); }
            s.group = group; s.foot = true; s.Move(at + Vector3.up * R(-r * 0.45f, r * 0.1f), t, o); rocks.Add(s);
        }
    }

    /// <summary>試し5 のシーン：同じ「く」の字の土台に、今の崖（CapeCliff のまま）と、計算の崖。離れた所に、種を変えた例を3つ。岬のシーンと CapeCliff は変えない。</summary>
    public static class CliffTrial5
    {
        const float D = P.D, Up = P.Up; public const string ScenePath = "Assets/PixelCity/Scenes/Candidates/Cape_T5_Cliff.unity", Folder = PixelAssetUtil.ModelFolder + "/Cape_T5"; const string Tex = "Cape_T5/cape_t5_rock"; public const int Seed = 59; static readonly int[] Seeds = { Seed, 56, 57, 58 };
        /// <summary>土台の形（人の背丈＝1。r＝画面の右、f＝奥）。辺 0 と 1 が崖（5 ずつ、角は 120°）。</summary>
        public static readonly Vector2[] Foot = { new Vector2(-4.33f, 2.5f), new Vector2(0f, 0f), new Vector2(4.33f, 2.5f), new Vector2(4.33f, 5.6f), new Vector2(-4.33f, 5.6f) };
        static readonly Vector2 ManAt = new Vector2(1.15f, 1.5f), LowAt = new Vector2(-0.45f, -2.75f); public static Vector3 Off(int i) => P.R * (i * 40f); static readonly string[] Names = { "今の崖", "計算の崖", "種を変えた例 1", "種を変えた例 2", "種を変えた例 3" };

        [MenuItem("PixelCity/灯台の岬（Phase 4 段1）/試し5 崖の見本のシーンを作る")] static void M() => Debug.Log("[PixelCity] " + Build());
        public static string Build(int samples = 5) { string s; using (new CapeSaveGuard()) s = Scene(samples); return s + "\n" + CapeSaveGuard.Last; }

        /// <summary>計算の崖1つ：形（材質 0 岩、1 草、2 垂れる草）と絵。</summary>
        public static (PixelMeshBuilder b, RockSkin skin, CliffFracture cut) Make(int seed, string png, Vector2 grassUv, int stage = 3)
        {
            var c = new CliffFracture(seed, Up - 0.25f, -8f, stage); Vector3 W(int i) => P.W(Foot[i]) / D; Vector3 Out(int i) { var t = Foot[i + 1] - Foot[i]; return P.Dir(new Vector2(t.y, -t.x).normalized); }
            c.Edge(W(0), W(1), Out(0), false, true); c.Edge(W(1), W(2), Out(1), true, false); var on = (Out(0) + Out(1)).normalized; c.Pillar(W(1) - on * 14f, Vector3.Cross(Vector3.up, on) * (Vector3.Dot(Vector3.Cross(Vector3.up, on), W(2) - W(0)) > 0 ? 1f : -1f), on, 96f, 54f, Up - 0.25f, 1);
            bool Covered(Vector3 q) { if (q.y < -1.5f) return true; if (q.y > Up - 1f) return false; var v = new Vector2(Vector3.Dot(q, P.R), Vector3.Dot(q, P.F)) / P.Person; return P.Inside(Foot, v) && P.EdgeDist(Foot, v) > 2f / P.Person; }
            var b = new PixelMeshBuilder(3); b.SetUvScale(1, grassUv); var skin = new RockSkin(seed * 7 + 1, 0.25f); skin.Build(c.rocks, b, Covered, png); for (int i = 0; i < 2; i++) skin.Backing(b, W(i), W(i + 1), -6f, Up - 0.6f, Out(i)); Fringe(b, skin, seed); return (b, skin, c);
        }

        /// <summary>垂れる草：草の絵にした面の、外側の辺から下げる（今の崖と同じ絵）。</summary>
        internal static void Fringe(PixelMeshBuilder b, RockSkin skin, int seed, float push = 4.5f)
        {
            var rng = new System.Random(seed + 5); float u = 0; int id = -1, row = 0; foreach (var (a, c, e, rim, g) in skin.green)
            {
                if (g != id) { id = g; row = rng.Next(4); } float drop = rim ? 32f : 24f, l = (c - a).magnitude, v0 = 1f - row * 0.25f, v1 = v0 - drop / 128f; Vector3 lift = Vector3.up * 0.4f + e * 0.3f, dn = Vector3.down * drop + e * push; var n = (e + Vector3.up).normalized; b.AddQuad(2, (a + lift + dn) * D, (a + lift) * D, (c + lift) * D, (c + lift + dn) * D, new Vector2(u / 128f, v1), new Vector2(u / 128f, v0), new Vector2((u + l) / 128f, v0), new Vector2((u + l) / 128f, v1), n, n, n, n, e); u += l;
            }
        }

        /// <summary>裏の面が見える所：4方向（見下ろし 30°）と、3人称視点で、いちばん手前が裏の面になる画素を数える（0 なら、穴がない）。</summary>
        public static string Holes(int k) => Holes(Names[k], k, Views());
        public static string Holes(string name, int k, LookView[] vs)
        {
            const int W = 1280, H = 720; var tri = new List<(Vector3 a, Vector3 b, Vector3 c, bool cut)>(); foreach (var f in GameObject.Find(name).transform.GetComponentsInChildren<MeshFilter>()) { var r = f.GetComponent<MeshRenderer>(); if (r == null || f.sharedMesh == null) continue; var v = f.sharedMesh.vertices; var m = f.transform.localToWorldMatrix; for (int s = 0; s < f.sharedMesh.subMeshCount; s++) { bool cut = r.sharedMaterials[s].name.Contains("Fringe"); var t = f.sharedMesh.GetTriangles(s); for (int i = 0; i < t.Length; i += 3) tri.Add((m.MultiplyPoint3x4(v[t[i]]), m.MultiplyPoint3x4(v[t[i + 1]]), m.MultiplyPoint3x4(v[t[i + 2]]), cut)); } }
            for (float x = -8f; x < 8f; x += 0.5f) for (float y = -8f; y < 8f; y += 0.5f) { Vector3 o = Off(k) + new Vector3(x, 0, y), q = o + new Vector3(0, 0, 0.5f), r = o + new Vector3(0.5f, 0, 0.5f), t = o + new Vector3(0.5f, 0, 0); tri.Add((o, q, r, false)); tri.Add((o, r, t, false)); } // 海の面
            string log = $"{name}："; foreach (int q in k == 1 ? new[] { 1, 7, 8, 9, 3 } : new[] { 0, 10, 11, 12, 2 })
            {
                var vw = vs[q]; var rot = Quaternion.Euler(vw.pitch, vw.yaw, 0); var eye = vw.focus - rot * Vector3.forward * vw.distance; var inv = Quaternion.Inverse(rot); float px = H * 0.5f / Mathf.Tan(vw.fov * 0.5f * Mathf.Deg2Rad); var z = new float[W * H]; var back = new bool[W * H]; var who = new int[W * H]; int ti = 0;
                foreach (var t in tri) { ti++; if (t.cut) continue; Vector3 a = inv * (t.a - eye), b = inv * (t.b - eye), c = inv * (t.c - eye); if (a.z < 0.1f || b.z < 0.1f || c.z < 0.1f) continue; float ax = W * 0.5f + a.x / a.z * px, ay = H * 0.5f + a.y / a.z * px, bx = W * 0.5f + b.x / b.z * px, by = H * 0.5f + b.y / b.z * px, cx = W * 0.5f + c.x / c.z * px, cy = H * 0.5f + c.y / c.z * px, det = (bx - ax) * (cy - ay) - (cx - ax) * (by - ay); if (Mathf.Abs(det) < 1e-5f) continue; int x0 = Mathf.Max(0, (int)Mathf.Min(ax, Mathf.Min(bx, cx))), x1 = Mathf.Min(W - 1, (int)Mathf.Max(ax, Mathf.Max(bx, cx)) + 1), y0 = Mathf.Max(0, (int)Mathf.Min(ay, Mathf.Min(by, cy))), y1 = Mathf.Min(H - 1, (int)Mathf.Max(ay, Mathf.Max(by, cy)) + 1); for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) { float X = x + 0.5f, Y = y + 0.5f, u = ((bx - X) * (cy - Y) - (by - Y) * (cx - X)) / det, v = ((cx - X) * (ay - Y) - (cy - Y) * (ax - X)) / det, w = 1 - u - v; if (u < 0 || v < 0 || w < 0) continue; float d = u / a.z + v / b.z + w / c.z; if (d > z[y * W + x]) { z[y * W + x] = d; back[y * W + x] = det > 0; who[y * W + x] = ti - 1; } } }
                log += $" {vw.name} {back.Count(h => h)}画素／{z.Count(h => h > 0)}"; foreach (var g in Enumerable.Range(0, W * H).Where(h => back[h]).GroupBy(h => who[h]).OrderByDescending(g => g.Count()).Take(3)) { var t = tri[g.Key]; var n = Vector3.Cross(t.b - t.a, t.c - t.a).normalized; log += $"［{g.Count()} 画面 {g.First() % W},{H - g.First() / W} 高さ {(t.a.y + t.b.y + t.c.y) / 3f / D:F0} 向き {n:F1}］"; } log += "、";
            }
            return log + "\n";
        }

        /// <summary>数える（第6節）。どちらの崖も、同じ数え方：崖の面を前から見た出方の表（1ドットごと）を作り、溝・張り出しを読む。</summary>
        public static string Check(string[] names = null)
        {
            names = names ?? Names; string log = ""; for (int k = 0; k < 2; k++) log += Measure(names[k], GameObject.Find(names[k]).transform.Find("崖").GetComponent<MeshFilter>().sharedMesh); return log;
        }
        /// <summary>崖1つの形を計る（面の番号 0 が岩）。</summary>
        public static string Measure(string name, Mesh mesh)
        {
            string log = "";
            {
                var gapW = new List<float>(); var gapD = new List<float>(); var hollow = new List<float>(); var notch = new List<float>(); /* 試し5b で足した：へこみの深さ、波の帯のえぐれ */ var rim = new float[2]; var vs = mesh.vertices; int tri = 0; for (int s = 0; s < mesh.subMeshCount; s++) tri += (int)mesh.GetIndexCount(s) / 3; int grooves = 0, traces = 0; var wide = new List<float>(); var fwd = new List<float>(); float span = 0;
                for (int e = 0; e < 2; e++)
                {
                    Vector3 a = P.W(Foot[e]) / D, c = P.W(Foot[e + 1]) / D, t = (c - a).normalized; var tt = Foot[e + 1] - Foot[e]; var o = P.Dir(new Vector2(tt.y, -tt.x).normalized); int L = (int)(c - a).magnitude, H = (int)Up - 8; var z = new float[L * H]; for (int i = 0; i < z.Length; i++) z[i] = 0f; var tr = mesh.GetTriangles(0);
                    for (int i = 0; i < tr.Length; i += 3) { Vector3 Q(int n) { var p = vs[tr[i + n]] / D - a; return new Vector3(Vector3.Dot(p, t), p.y, Vector3.Dot(p, o)); } Vector3 p0 = Q(0), p1 = Q(1), p2 = Q(2); float ar = (p1.x - p0.x) * (p2.y - p0.y) - (p1.y - p0.y) * (p2.x - p0.x); if (Mathf.Abs(ar) < 1e-3f) continue; int x0 = Mathf.Max(0, (int)Mathf.Min(p0.x, Mathf.Min(p1.x, p2.x))), x1 = Mathf.Min(L - 1, (int)Mathf.Max(p0.x, Mathf.Max(p1.x, p2.x))), y0 = Mathf.Max(0, (int)Mathf.Min(p0.y, Mathf.Min(p1.y, p2.y))), y1 = Mathf.Min(H - 1, (int)Mathf.Max(p0.y, Mathf.Max(p1.y, p2.y))); for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) { float X = x + 0.5f, Y = y + 0.5f, u = ((p1.x - X) * (p2.y - Y) - (p1.y - Y) * (p2.x - X)) / ar, v = ((p2.x - X) * (p0.y - Y) - (p2.y - Y) * (p0.x - X)) / ar, w = 1 - u - v; if (u < -1e-4f || v < -1e-4f || w < -1e-4f) continue; float d = u * p0.z + v * p1.z + w * p2.z; if (d > z[y * L + x]) z[y * L + x] = d; } }
                    // 溝：左右 14ドット以内の両側が、5ドット以上前へ出ている所
                    var hit = new bool[L * H]; for (int y = 0; y < H; y++) { int from = -1; for (int x = 0; x <= L; x++) { bool gr = false; if (x < L) { float me = z[y * L + x], l = 0, r = 0; for (int q = 1; q <= 14; q++) { if (x - q >= 0) l = Mathf.Max(l, z[y * L + x - q] - me); if (x + q < L) r = Mathf.Max(r, z[y * L + x + q] - me); } gr = l >= 5f && r >= 5f; } if (gr && from < 0) from = x; if (!gr && from >= 0) { hit[y * L + (from + x - 1) / 2] = true; from = -1; } } }
                    var share = new float[L]; for (int x = 0; x < L; x++) { int n = 0; for (int y = 0; y < H; y++) { bool h = false; for (int q = -4; q <= 4 && !h; q++) if (x + q >= 0 && x + q < L) h = hit[y * L + x + q]; if (h) n++; } share[x] = n / (float)H; } for (int x = 0; x < L; x++) if (share[x] >= 0.9f) { traces++; x += 8; }
                    // 割れ目：左右 6ドット以内の両側より 1.5ドット以上へこむ、幅 8ドットまでの所の、幅と深さ
                    for (int y = 8; y < H; y += 4) { int from = -1; float deep = 0; for (int x = 0; x <= L; x++) { float dd = 0; if (x < L) { float me = z[y * L + x], l = 0, r = 0; for (int q = 1; q <= 6; q++) { if (x - q >= 0) l = Mathf.Max(l, z[y * L + x - q] - me); if (x + q < L) r = Mathf.Max(r, z[y * L + x + q] - me); } dd = Mathf.Min(l, r); } if (dd >= 1.5f) { if (from < 0) { from = x; deep = 0; } deep = Mathf.Max(deep, dd); } else if (from >= 0) { if (x - from <= 8) { gapW.Add(x - from); gapD.Add(deep); } from = -1; } } }
                    // へこみの深さ：溝の、低い方の側から見た深さ（左右 40ドットまで）。えぐれ：高さ 0.85〜1.1 の出方と、高さ 0.1〜0.4 の出方の差（どちらも真ん中の値）（海に落ちた岩が前にある列は、数えない）
                    for (int y = 20; y < H; y += 10) for (int x = 0; x < L; x++) if (hit[y * L + x]) { float l = 0, r = 0, me = z[y * L + x]; for (int q = 1; q <= 40; q++) { if (x - q >= 0) l = Mathf.Max(l, z[y * L + x - q]); if (x + q < L) r = Mathf.Max(r, z[y * L + x + q]); } hollow.Add((Mathf.Min(l, r) - me) / P.Person); }
                    for (int x = 4; x < L - 4; x++) { float up = Enumerable.Range(46, 14).Select(y => z[y * L + x]).OrderBy(v => v).ElementAt(7), lo = Enumerable.Range(5, 17).Select(y => z[y * L + x]).OrderBy(v => v).ElementAt(8); if (Enumerable.Range(5, 17).Max(y => z[y * L + x]) < up + 12f && up > 8f) notch.Add((up - lo) / P.Person); }
                    // 上の縁：前へ 8ドット以上出ている所の、いちばん高い所が、上の草地よりどれだけ低いか（列ごとの平均）
                    for (int x = 0; x < L; x++) { int y = H - 1; while (y > 0 && z[y * L + x] < 8f) y--; rim[e] += (H - 1 - y) / P.Person / L; }
                    // 張り出し：1ドットごとの高さの、溝と溝の間（幅と、いちばん前の出方）
                    for (int y = 20; y < H; y += 40) { int s0 = 0; for (int x = 1; x <= L; x++) if (x == L || hit[y * L + x]) { if (s0 > 0 && x < L && x - s0 >= 10) { wide.Add((x - s0) / P.Person); fwd.Add(Enumerable.Range(s0, x - s0).Max(q => z[y * L + q]) / P.Person); grooves++; } s0 = x; } }
                }
                wide.Sort(); fwd.Sort(); float M(List<float> l, float q) => l[(int)((l.Count - 1) * q)]; hollow.Sort(); notch.Sort(); gapW.Sort(); gapD.Sort(); log += $"{name}：三角形 {tri}、上から下まで（9割以上の高さで）まっすぐ通る溝 {traces}、溝と溝の間の幅 {M(wide, 0):F2}／{M(wide, .5f):F2}／{M(wide, 1):F2}、前への出方 {M(fwd, 0):F2}／{M(fwd, .5f):F2}／{M(fwd, 1):F2}（{wide.Count}か所）、へこみの深さ 10%・真ん中・90% {M(hollow, .1f):F2}／{M(hollow, .5f):F2}／{M(hollow, .9f):F2}、波の帯のえぐれ 10%・真ん中・90% {M(notch, .1f):F2}／{M(notch, .5f):F2}／{M(notch, .9f):F2}、上の縁の低さ 左の面 {rim[0]:F2}・右の面 {rim[1]:F2}、割れ目 {gapW.Count}か所 幅（ドット）真ん中・90% {M(gapW, .5f):F0}・{M(gapW, .9f):F0} 深さ {M(gapD, .5f):F1}・{M(gapD, .9f):F1}・{M(gapD, 1f):F1}\n";
            }
            return log;
        }

        internal static void People(Transform root)
        {
            foreach (var (n, at, y) in new[] { ("Person_Woman_A", ManAt, Up), ("Person_Man_A", LowAt, 10f) }) { var g = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/{n}.prefab")); g.transform.SetParent(root, false); g.transform.localPosition = P.W(at, y); g.transform.rotation = Quaternion.Euler(0, P.Yaw + 180f, 0); }
        }

        /// <summary>見本 i の、草と花の置き場所（上の草地と、崖の途中の棚）。試し5b でも、同じ決まりで使う。</summary>
        internal static string Scatter(List<(Vector3 p, K k, int v, float s, bool m)> cards, int i, List<(Vector3 p, Vector3 n, float depth)> ledges, List<Vector3> shelf)
        {
            string log = "";
            // 草と花：上の草地は、どの見本も同じ。崖の途中は、棚ごとに、岬と同じ割合（42%）で置く
            { var rng = new System.Random(77); float Rn(float a, float c) => a + (float)rng.NextDouble() * (c - a); var q0 = new Vector2(-4.33f, 0f); for (int j = 0; j < 420; j++) { var q = new Vector2(Rn(-4.33f, 4.33f), Rn(0f, 5.6f)); float a = Rn(0, 1), s = Rn(0, 1); int v = rng.Next(4); bool m = rng.Next(2) == 0; if (!P.Inside(Foot, q) || P.EdgeDist(Foot, q) < 0.1f || (q - ManAt).magnitude < 0.35f || Mathf.PerlinNoise(q.x * 0.7f + 31, q.y * 0.7f + 52) < 0.40f) continue; cards.Add((P.W(q, Up) + Off(i), a < 0.4f ? K.Tuft : a < 0.68f ? K.Flower : a < 0.92f ? K.Flower2 : K.Fern, v, a < 0.4f ? 0.4f + 0.12f * s : a < 0.92f ? 0.75f + 0.2f * s : 0.45f, m)); } }
            { var rng = new System.Random(78); float Rn(float a, float c) => a + (float)rng.NextDouble() * (c - a); int n = 0; foreach (var l in ledges) { if (Rn(0, 1) > 0.42f) continue; n++; cards.Add((l.p + Off(i), rng.NextDouble() < 0.35 ? K.Fern : K.Tuft, rng.Next(4), Rn(0.38f, 0.55f), rng.Next(2) == 0)); if (rng.Next(3) == 0) cards.Add((l.p + Off(i) + Vector3.up * D, K.Flower2, rng.Next(4), Rn(0.7f, 0.9f), rng.Next(2) == 0)); } foreach (var q in shelf) { if (Rn(0, 1) > 0.62f) continue; n++; double kind = rng.NextDouble(); bool fl = kind < 0.5; cards.Add((q * D + Off(i), fl ? (kind < 0.25 ? K.Flower : K.Flower2) : kind < 0.62 ? K.Fern : K.Tuft, rng.Next(4), fl ? Rn(0.7f, 0.95f) : Rn(0.38f, 0.5f), rng.Next(2) == 0)); } log += $"　棚の上の草 {n}\n"; }
            return log;
        }

        static string Scene(int samples)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew(); EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); DetailHouse.Folders(); string log = ""; string TexDir = PixelAssetUtil.TextureFolder + "/Cape_T5", MatDir = PixelAssetUtil.MaterialFolder + "/Cape_T5";
            foreach (var f in new[] { Folder, TexDir, MatDir }) if (!AssetDatabase.IsValidFolder(f)) AssetDatabase.CreateFolder(System.IO.Path.GetDirectoryName(f).Replace('\\', '/'), System.IO.Path.GetFileName(f));
            Material Load(string n) => AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/{n}.mat") ?? throw new InvalidOperationException("材質がない：" + n); Material rock = Load("Cape1/M_Cape_Rock"), grass = Load("M_Grass"), fringe = Load("Cape1/M_Cape_Fringe"), fence = Load("Cape1/M_Cape_Wood"), sea = Load("M_Sea_SeaWater"), stone = Load("Cape1/M_Cape_QuayWall"), pave = Load("Cape1/M_Cape_Paving"); var gs = PixelAssetUtil.UvScaleFor(grass);
            var st = DetailHouse.Open(ScenePath); GameObject Put(Transform root, string name, string file, PixelMeshBuilder b, Material[] mats, bool shadow = true) { var g = new GameObject(name); g.transform.SetParent(root, false); var used = b.KeepUsed(mats); g.AddComponent<MeshFilter>().sharedMesh = PixelAssetUtil.SaveMesh(b, $"{Folder}/{file}_Mesh.asset"); var r = g.AddComponent<MeshRenderer>(); r.sharedMaterials = used; r.shadowCastingMode = shadow ? ShadowCastingMode.On : ShadowCastingMode.Off; return g; }
            { var b = new PixelMeshBuilder(1); b.SetUvScale(0, PixelAssetUtil.UvScaleFor(sea)); const float E = 220f; b.AddRect(0, new Vector3(-E, 0, -E), Vector3.right * 2 * E, Vector3.forward * 2 * E, new Vector2(-E, -E), Vector3.up); Put(null, "海の面", "海の面", b, new[] { sea }, false); }
            var cards = new List<(Vector3 p, K k, int v, float s, bool m)>();
            for (int i = 0; i < samples; i++)
            {
                var root = new GameObject(Names[i]).transform; root.position = Off(i); List<(Vector3 p, Vector3 n, float depth)> ledges; var shelf = new List<Vector3>(); var t0 = sw.Elapsed.TotalSeconds;
                if (i == 0) { var c = new CapeCliff(20261226, gs); c.Around(Foot, Up, _ => P.RockFoot, new HashSet<int> { 2, 3, 4 }, 27f, 0.065f, new Dictionary<int, float>()); double t1 = sw.Elapsed.TotalSeconds; Put(root, "崖", "今の崖", c.b, new[] { rock, grass, fringe }); ledges = c.ledges; var bs = c.blockW.Zip(c.blockH, (a, h) => Mathf.Sqrt(a * h) / P.Person).OrderBy(v => v).ToList(); log += $"今の崖：かたまり {c.blocks}、柱 {c.columns}、大きさ {bs[0]:F2}／{bs[bs.Count / 2]:F2}／{bs[bs.Count - 1]:F2}、形を作る {t1 - t0:F2}秒\n"; }
                else
                {
                    int seed = Seeds[i - 1]; string tx = i == 1 ? Tex : $"{Tex}_s{i - 1}"; var (b, skin, cut) = Make(seed, $"{PixelAssetUtil.TextureFolder}/{tx}.png", gs); double t1 = sw.Elapsed.TotalSeconds; AssetDatabase.ImportAsset($"{PixelAssetUtil.TextureFolder}/{tx}.png"); var m = CornerBuilder.Lit("Cape_T5/M_Cape_T5_Rock" + (i == 1 ? "" : "_s" + (i - 1)), tx + ".png", Color.white, 0.1f); Put(root, "崖", Names[i], b, new[] { m, grass, fringe }); shelf = skin.shelf; ledges = skin.ledges.Where(l => l.depth >= 6f && l.area >= 50f).Select(l => (l.p * D + Vector3.up * 0f, l.n, l.depth)).ToList();
                    var bs = skin.size.Select(v => Mathf.Sqrt(v.x * v.y) / P.Person).OrderBy(v => v).ToList(); log += $"{skin.Tally}\n{Names[i]}（種 {seed}）：かたまり {cut.rocks.Count}（見える {bs.Count}）、張り出し {cut.pillars.Count} 幅 {cut.pillars.Min(v => v.x) / P.Person:F2}〜{cut.pillars.Max(v => v.x) / P.Person:F2} 出方 {cut.pillars.Min(v => v.y) / P.Person:F2}〜{cut.pillars.Max(v => v.y) / P.Person:F2}、大きさ {bs[0]:F2}／{bs[bs.Count / 2]:F2}／{bs[bs.Count - 1]:F2}、面 残した {skin.kept}・捨てた {skin.dropped}、絵 {skin.charts}枚 1024×{skin.height}、となりが同じ原案 {skin.samePic}（切り出す所も同じ {skin.sameNext}）、棚 {ledges.Count}、草の面 {skin.green.Count}、形と絵を作る {t1 - t0:F2}秒\n";
                }
                // 土台：上の草地、うしろの壁（どちらも、今の岩の絵）、足もとの台
                { var b = new PixelMeshBuilder(1); b.SetUvScale(0, gs); foreach (var (p, q, r) in P.Tris(Foot)) { Vector3 A = P.W(Foot[p], Up), B = P.W(Foot[q], Up), C = P.W(Foot[r], Up); b.AddTriangle(0, A, B, C, new Vector2(A.x, A.z), new Vector2(B.x, B.z), new Vector2(C.x, C.z), Vector3.up); } Put(root, "上の草地", "上の草地", b, new[] { grass }); }
                { var w = new CapeCliff(3, gs); for (int e = 2; e < 5; e++) { Vector2 a = Foot[e], c = Foot[(e + 1) % 5], t = (c - a).normalized; w.Wall(a, c, Up, -6f, new Vector2(t.y, -t.x)); } Put(root, "うしろの壁", "うしろの壁", w.b, new[] { rock }); }
                { var k = new Dan2Kit(pave, stone); k.b.SetTransform(Matrix4x4.TRS(P.W(LowAt), Quaternion.Euler(0, P.Yaw, 0), Vector3.one)); k.Box(0, new Vector3(-46f, 9.9f, -28f) * D, new Vector3(46f, 10f, 28f) * D, BoxFaces.Top); k.Box(1, new Vector3(-46f, -6f, -28f) * D, new Vector3(46f, 10f, 28f) * D, BoxFaces.Sides); k.b.SetTransform(null); Put(root, "足もとの台", "足もとの台", k.b, k.mats); }
                // 柵（岬と同じ：太い杭と、横木2本。縁から 0.17 内側）
                { var k = new Dan2Kit(fence); var rng = new System.Random(3); float Rn(float a, float c) => a + (float)rng.NextDouble() * (c - a); var line = new[] { P.Inset(Foot, 0, 0.17f), P.Inset(Foot, 1, 0.17f), P.Inset(Foot, 2, 0.17f) }; for (int s = 0; s < 2; s++) { Vector3 a = P.W(line[s], Up), c = P.W(line[s + 1], Up); int n = Mathf.RoundToInt((c - a).magnitude / D / 27f); var yaw = Quaternion.LookRotation((c - a).normalized); for (int j = s; j <= n; j++) { k.b.SetTransform(Matrix4x4.TRS(Vector3.Lerp(a, c, j / (float)n), yaw * Quaternion.Euler(0, Rn(-6, 6), 0), Vector3.one)); k.Box(0, new Vector3(-2.7f, -3f, -2.7f) * D, new Vector3(2.7f, 17f + Rn(-1f, 1.5f), 2.7f) * D); } k.b.SetTransform(null); foreach (float h in new[] { 7f, 13f }) for (int j = 0; j < n; j++) k.Beam(0, Vector3.Lerp(a, c, j / (float)n) + Vector3.up * ((h + Rn(-0.7f, 0.7f)) * D), Vector3.Lerp(a, c, (j + 1f) / n) + Vector3.up * ((h + Rn(-0.7f, 0.7f)) * D), 3f * D, 3.8f * D); } Put(root, "木の柵", "木の柵", k.b, new[] { fence }); }
                People(root);
                log += Scatter(cards, i, ledges, shelf);
            }
            DensitySample.Cards(new GameObject("草と花").transform, cards);
            DetailHouse.Lights(st, new GameObject[0], new Transform[0]); var vs = Views(); DetailHouse.Finish(st, vs); string gpu = BoardGpuStandard.Apply(ScenePath, true); DetailHouse.Finish(st, vs); return $"{log}{gpu}\n全部で {sw.Elapsed.TotalSeconds:F1}秒";
        }

        /// <summary>視点：0 今・1 計算（固定アングル）、2 今・3 計算（3人称視点の近さ）、4〜6 種を変えた例、7〜9 計算の崖を 90°ずつ回した所、10〜12 今の崖を 90°ずつ。</summary>
        static LookView[] Views() => Views(Names);
        internal static LookView[] Views(string[] Names)
        {
            float Dist(Vector3 a, Vector3 focus, float pitch, float fov, float want) { var rot = Quaternion.Euler(pitch, P.Yaw, 0); float px = 360f / Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad), lo = 0.5f, hi = 60f; float Y(Vector3 p, float d) { var q = Quaternion.Inverse(rot) * (p - (focus - rot * Vector3.forward * d)); return q.y / q.z * px; } for (int i = 0; i < 40; i++) { float d = (lo + hi) * 0.5f; if (Y(a + Vector3.up * (P.Person * D), d) - Y(a, d) > want) lo = d; else hi = d; } return lo; }
            var f0 = P.W(new Vector2(0f, 0f), Up * 0.44f); float d0 = Dist(P.W(new Vector2(0, -0.8f), Up * 0.5f), f0, P.Pitch, P.Fov, 40f); var low = P.W(LowAt, 10f); var f1 = low + Vector3.up * (2.1f * P.S) + P.F * (0.6f * P.S); float d1 = Dist(low, f1, 25f, 50f, 105f); var v = new List<LookView>();
            for (int i = 0; i < 2; i++) v.Add(new LookView { name = Names[i], focus = f0 + Off(i), yaw = P.Yaw, pitch = P.Pitch, distance = d0, fov = P.Fov }); for (int i = 0; i < 2; i++) v.Add(new LookView { name = Names[i] + " 近く", focus = f1 + Off(i), yaw = P.Yaw, pitch = 25f, distance = d1, fov = 50f }); for (int i = 2; i < 5; i++) v.Add(new LookView { name = Names[i], focus = f0 + Off(i), yaw = P.Yaw, pitch = P.Pitch, distance = d0, fov = P.Fov });
            foreach (int k in new[] { 1, 0 }) for (int i = 1; i < 4; i++) v.Add(new LookView { name = $"{Names[k]} {i * 90}°", focus = P.W(new Vector2(0, 2.8f), Up * 0.44f) + Off(k), yaw = P.Yaw + i * 90, pitch = P.Pitch, distance = d0, fov = P.Fov }); return v.ToArray();
        }
    }
}
