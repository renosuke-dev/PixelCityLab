using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace PixelCity.Behavior.Tests
{
    /// <summary>
    /// 2026-12-09 車の窓とミラー 塊B：高低差の候補（NewTown_G・NewTownLife_G）の道の橋の、欄干と親柱が左右でそろっていること（Edit Mode）。
    /// 橋のメッシュ（Art/Models/HeightsG/Bridge{n}_Mesh.asset）の頂点を、橋の向き（道の向き）s と横 t で測る。
    /// - 欄干の板：横の位置が ±(幅の半分 − 0.02)（表）と、そこから 2ドット内側（裏）の頂点。左と右の、s の最小と最大の差が 0.05マス以下。
    /// - 欄干の絵の区切り（板の端の s。絵の柱の位置）が、左右で同じ（差 0.05マス以下）。
    /// - 親柱：横の位置が ±(幅の半分 + 0.06) を中心とする 0.22 角の石の柱の頂点。両端それぞれで、左右の中心の s の差が 0.05マス以下。
    /// - 人だけが渡る橋（FootBridge_Mesh）：手すりの柱（x の向きに並ぶ）が、南と北で同じ x にあること。
    /// </summary>
    public partial class TownGTests
    {
        const string BridgeFolder = "Assets/PixelCity/Art/Models/HeightsG";
        const double MaxRailGap = 0.05;

        static (List<(float s, float t, float y)> rail, List<(float s, float t, float y)> post) BridgeParts(int n, (Vec2 c, Vec2 dir, double half, double width) br)
        {
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>($"{BridgeFolder}/Bridge{n}_Mesh.asset");
            Assert.That(mesh, Is.Not.Null, $"Bridge{n}_Mesh がない");
            float hw = (float)br.width; var C = new Vector2((float)br.c.X, (float)br.c.Z); var D = new Vector2((float)br.dir.X, (float)br.dir.Z); var N = new Vector2(-D.y, D.x);
            var rail = new List<(float, float, float)>(); var post = new List<(float, float, float)>();
            foreach (var p in mesh.vertices)
            {
                var q = new Vector2(p.x, p.z) - C; float s = Vector2.Dot(q, D), t = Vector2.Dot(q, N), at = Mathf.Abs(t);
                if (Mathf.Abs(at - (hw - 0.02f)) < 1e-3f || Mathf.Abs(at - (hw - 0.02f - 2f / 128f)) < 1e-3f) rail.Add((s, t, p.y));
                if (Mathf.Abs(at - (hw + 0.06f - 0.11f)) < 1e-3f || Mathf.Abs(at - (hw + 0.06f + 0.11f)) < 1e-3f) post.Add((s, t, p.y));
            }
            return (rail, post);
        }

        [Test]
        public void G_Bridges_RailingsAndPostsAreAlignedLeftAndRight()
        {
            var h = Heights(); int n = 0; double worst = 0;
            foreach (var br in h.Bridges)
            {
                n++;
                var (rail, post) = BridgeParts(n, br);
                Assert.That(rail.Count, Is.GreaterThan(0), $"橋{n}：欄干の板の頂点が見つからない");
                var right = rail.Where(r => r.t < 0).ToList(); var left = rail.Where(r => r.t > 0).ToList();
                double dStart = Math.Abs(right.Min(r => r.s) - left.Min(r => r.s)), dEnd = Math.Abs(right.Max(r => r.s) - left.Max(r => r.s));
                // 絵の区切り（板の端）の s の並び
                List<float> Cuts(List<(float s, float t, float y)> l) => l.Select(r => (float)Math.Round(r.s, 3)).Distinct().OrderBy(v => v).ToList();
                var cr = Cuts(right); var cl = Cuts(left);
                double dCut = cr.Count == cl.Count ? cr.Zip(cl, (a, b) => (double)Math.Abs(a - b)).DefaultIfEmpty(0).Max() : double.MaxValue;
                // 親柱：両端の、左右の柱の中心
                double dPost = 0; float mid = (rail.Min(r => r.s) + rail.Max(r => r.s)) * 0.5f;
                foreach (bool startEnd in new[] { true, false })
                {
                    var pr = post.Where(p => p.t < 0 && (p.s < mid) == startEnd).ToList(); var pl = post.Where(p => p.t > 0 && (p.s < mid) == startEnd).ToList();
                    Assert.That(pr.Count > 0 && pl.Count > 0, $"橋{n}：親柱の頂点が見つからない");
                    dPost = Math.Max(dPost, Math.Abs(pr.Average(p => p.s) - pl.Average(p => p.s)));
                }
                double heightGap = Math.Abs(right.Max(r => r.y) - left.Max(r => r.y));
                TestContext.WriteLine($"橋{n}：欄干 右 s {right.Min(r => r.s):F3}〜{right.Max(r => r.s):F3}、左 s {left.Min(r => r.s):F3}〜{left.Max(r => r.s):F3}（始まりの差 {dStart:F3}、終わりの差 {dEnd:F3}）、区切り 右 {cr.Count}・左 {cl.Count}（差の最大 {dCut:F3}）、親柱の差 {dPost:F3}、上の端の高さの差 {heightGap:F3}");
                worst = Math.Max(worst, Math.Max(Math.Max(dStart, dEnd), Math.Max(dCut, dPost)));
            }
            Assert.That(n, Is.GreaterThan(0));
            Assert.That(worst, Is.LessThanOrEqualTo(MaxRailGap));
        }

        [Test]
        public void G_FootBridge_HandrailPostsFaceEachOther()
        {
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>($"{BridgeFolder}/FootBridge_Mesh.asset");
            Assert.That(mesh, Is.Not.Null);
            const float zf = 12f, w = 0.35f, d = 1f / 128f;
            // 手すりの柱：高さ 0.24 の細い箱（x・z の幅 2ドット）。床の上の、柱の中心の x を南北で比べる
            var v = mesh.vertices;
            List<float> PostX(float side)
            {
                var xs = new List<float>();
                foreach (var p in v) if (Mathf.Abs(p.z - (zf + side) + d) < 1e-3f) xs.Add((float)Math.Round(p.x + d, 3));
                return xs.Distinct().OrderBy(x => x).ToList();
            }
            var south = PostX(-w); var north = PostX(w);
            TestContext.WriteLine($"人だけが渡る橋：南の柱の列 {south.Count}、北 {north.Count}");
            Assert.That(south.Count, Is.EqualTo(north.Count));
            for (int i = 0; i < south.Count; i++) Assert.That(Math.Abs(south[i] - north[i]), Is.LessThanOrEqualTo(MaxRailGap));
        }
    }
}
