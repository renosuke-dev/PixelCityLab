using System.Collections.Generic;
using UnityEngine;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 街の形の候補（2026-12-08 見た目の上限テスト2 の塊C。指示 Docs/指示_Phase2_見た目の上限テスト2と街の形の候補_20261208.md）の、配置の設定値の形。
    /// 座標は StandardTown と同じ（1マス＝1unit＝4m、北が +Z、x・z は 0 から）。道路は「節（交差点・行き止まり・マップの端）」と、その間の折れ線で持つ。
    /// 自動で街を作る仕組みではなく、候補ごとの道路・広場・区域・カフェの位置は、それぞれのクラス（TownShapeLayouts）に書く。建物と自然物の並べ方だけを共通の処理（TownShapeBuilder）で決める（乱数の種は固定）。
    /// </summary>
    public enum ShapeRoadKind { Main, Narrow }
    public enum ShapeZone { None, Commercial, Industrial, Residential }
    public enum ShapeAreaKind { Plaza, Park, Parking, Field } // 2026-12-08 塊D：駐車場と畑を足した

    public class ShapeNode
    {
        public string name; public Vector2 p; public bool signal; public bool edge; // edge：マップの端（道をマップの外へ延ばす。交差点の円は作らない）
        public ShapeNode(string name, float x, float z, bool signal = false, bool edge = false) { this.name = name; p = new Vector2(x, z); this.signal = signal; this.edge = edge; }
    }

    public class ShapeRoad
    {
        public string name; public ShapeRoadKind kind; public int a, b; public List<Vector2> pts; public bool walkL = true, walkR = true; // L・R：a から b へ向かって左・右
        /// <summary>2026-12-10 海辺の町：車道の半分の幅を道ごとに決める（0 なら種類の値。これまでの候補は 0 のまま）。</summary>
        public float laneOverride;
        public float HalfLane => laneOverride > 0f ? laneOverride : kind == ShapeRoadKind.Main ? 1.0f : 0.625f; // 車道 8m・5m
        public float Side(bool left) => (left ? walkL : walkR) ? TownLayoutBase.Curb + TownLayoutBase.Walk : TownLayoutBase.Curb + 0.25f; // 歩道 2m＋縁石、または 1m の縁（石の帯）
        public float Band => HalfLane + Mathf.Max(Side(true), Side(false));
    }

    public class ShapeArea
    {
        public string name; public ShapeAreaKind kind; public List<Vector2> poly;
        public ShapeArea(string name, ShapeAreaKind kind, List<Vector2> poly) { this.name = name; this.kind = kind; this.poly = poly; }
        public bool Contains(Vector2 q)
        {
            bool inside = false;
            for (int i = 0, j = poly.Count - 1; i < poly.Count; j = i++)
                if ((poly[i].y > q.y) != (poly[j].y > q.y) && q.x < (poly[j].x - poly[i].x) * (q.y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x) inside = !inside;
            return inside;
        }
        public Vector2 Center { get { var c = Vector2.zero; foreach (var p in poly) c += p; return c / poly.Count; } }
    }

    /// <summary>通りの目線（人の目の高さ1.6m＝0.4）。位置 eye、向き yaw（0＝北）、少し下向き pitch。</summary>
    public struct ShapeEyeView { public string name; public Vector3 eye; public float yaw, pitch; public ShapeEyeView(string n, float x, float z, float yaw, float pitch = 2f) { name = n; eye = new Vector3(x, 0.4f, z); this.yaw = yaw; this.pitch = pitch; } }

    public abstract class TownShapeLayout
    {
        public abstract string Id { get; }
        public abstract string Title { get; }
        public string ScenePath => $"Assets/PixelCity/Scenes/Candidates/TownShape_{Id}.unity";
        public abstract float W { get; }
        public abstract float H { get; }
        public virtual int Seed => 20261208;
        public List<ShapeNode> nodes = new List<ShapeNode>();
        public List<ShapeRoad> roads = new List<ShapeRoad>();
        public List<ShapeArea> areas = new List<ShapeArea>();
        public abstract ShapeZone ZoneAt(Vector2 p);
        /// <summary>2026-12-08 塊D：交差点を円で作らず、車道の縁どうしをつなぐ形にする（T2 を直した物だけ）。</summary>
        public virtual bool Junctions => false;
        /// <summary>2026-12-09 塊C：行き止まりを円にせず、同じ幅のまま、まっすぐ終える（突き当たりに縁石と歩道か石の縁。T2c）。</summary>
        public virtual bool StraightDeadEnds => false;
        /// <summary>2026-12-09 塊C：街の外周に、木立・生け垣・畑・柵で囲った空き地を置く（T2c）。</summary>
        public virtual bool Outskirts => false;
        /// <summary>2026-12-08 塊D：建物を続けて並べる道の順（道の番号、左の側か）。空なら大通り→細い道。</summary>
        public List<(int road, bool left)> frontage = new List<(int, bool)>();
        /// <summary>カフェ：この道路の、この位置（a からの長さ）、この側に置く（角か広場に面する所）。</summary>
        public (int road, float s, bool left) cafe;
        /// <summary>バス停を置く道路と位置（2か所）。</summary>
        public List<(int road, float s, bool left)> busStops = new List<(int, float, bool)>();
        public List<ShapeEyeView> eyeViews = new List<ShapeEyeView>();
        public abstract void Define();

        // ---- 作るための小さな道具 ----
        protected int N(string name, float x, float z, bool signal = false, bool edge = false) { nodes.Add(new ShapeNode(name, x, z, signal, edge)); return nodes.Count - 1; }
        protected int Road(string name, ShapeRoadKind kind, int a, int b, bool walkL = true, bool walkR = true, params Vector2[] via)
        {
            var pts = new List<Vector2> { nodes[a].p }; pts.AddRange(via); pts.Add(nodes[b].p);
            roads.Add(new ShapeRoad { name = name, kind = kind, a = a, b = b, pts = Densify(pts, 1.0f), walkL = walkL, walkR = walkR });
            return roads.Count - 1;
        }
        /// <summary>なめらかな道（2次ベジェ。制御点 c）。</summary>
        protected int Curve(string name, ShapeRoadKind kind, int a, int b, Vector2 c, bool walkL = true, bool walkR = true)
        {
            var p0 = nodes[a].p; var p2 = nodes[b].p;
            var pts = new List<Vector2>();
            int n = Mathf.Max(8, Mathf.CeilToInt((Vector2.Distance(p0, c) + Vector2.Distance(c, p2)) / 0.75f));
            for (int i = 0; i <= n; i++) { float t = i / (float)n; pts.Add((1 - t) * (1 - t) * p0 + 2 * (1 - t) * t * c + t * t * p2); }
            roads.Add(new ShapeRoad { name = name, kind = kind, a = a, b = b, pts = pts, walkL = walkL, walkR = walkR });
            return roads.Count - 1;
        }
        /// <summary>円弧の道（中心 c、半径 r、角度 a0→a1 度、0＝+X、反時計回り）。</summary>
        protected int Arc(string name, ShapeRoadKind kind, int a, int b, Vector2 c, float r, float a0, float a1, bool walkL = true, bool walkR = true)
        {
            var pts = new List<Vector2>();
            int n = Mathf.Max(4, Mathf.CeilToInt(Mathf.Abs(a1 - a0) * Mathf.Deg2Rad * r / 0.75f));
            for (int i = 0; i <= n; i++) { float t = Mathf.Lerp(a0, a1, i / (float)n) * Mathf.Deg2Rad; pts.Add(c + new Vector2(Mathf.Cos(t), Mathf.Sin(t)) * r); }
            pts[0] = nodes[a].p; pts[pts.Count - 1] = nodes[b].p;
            roads.Add(new ShapeRoad { name = name, kind = kind, a = a, b = b, pts = pts, walkL = walkL, walkR = walkR });
            return roads.Count - 1;
        }
        static List<Vector2> Densify(List<Vector2> pts, float step)
        {
            var o = new List<Vector2> { pts[0] };
            for (int i = 1; i < pts.Count; i++)
            {
                int n = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(pts[i - 1], pts[i]) / step));
                for (int k = 1; k <= n; k++) o.Add(Vector2.Lerp(pts[i - 1], pts[i], k / (float)n));
            }
            return o;
        }
        protected static List<Vector2> Rect(float x0, float z0, float x1, float z1) => new List<Vector2> { new Vector2(x0, z0), new Vector2(x1, z0), new Vector2(x1, z1), new Vector2(x0, z1) };
        protected static List<Vector2> Circle(Vector2 c, float r, int n = 24) { var l = new List<Vector2>(); for (int i = 0; i < n; i++) { float t = i * Mathf.PI * 2f / n; l.Add(c + new Vector2(Mathf.Cos(t), Mathf.Sin(t)) * r); } return l; }
    }
}
