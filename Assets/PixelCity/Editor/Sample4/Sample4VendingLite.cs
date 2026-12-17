using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-17 自動販売機（軽い形＋ラッピング）：AIの形（Vending01_AI_T3）を見本に、見栄えに効く所だけをコードで作った軽い形に、Codex の平らな絵を貼る。比べるためだけ（Sample4_Town だけに置く）。
    /// - 形：1つのメッシュ（Vending01_Lite）。柄違いは、同じメッシュに、別の絵と材質（Vending01_Lite_柄の名前）。
    /// - 絵：Pipeline/blender/vending_lite_wrap.py（bash から動かす）が作る 256×192 の1枚。割り付けは Pipeline/blender/vending_lite_layout.json（絵の側と同じ物を読む）。
    /// - 今の自動販売機（Vending01_C3）と、AIの形（Vending01_AI_T3）の物は変えない。光の作り（PropGlowsC3）は使わない。窓の中は、材質を分けてある。
    /// </summary>
    public static class Sample4VendingLite
    {
        public const string MeshName = "Vending01_Lite", Name = "Vending01_Lite_Wave";
        const string LayoutPath = "Pipeline/blender/vending_lite_layout.json";
        const string Folder = "Props"; // Art/Models/Props、Art/Textures/Props
        /// <summary>材質のつや（AIの形と同じ値。Sample4Vending.Slots）。</summary>
        static readonly float[] Smooth = { 0.25f, 0.25f, 0.35f, 0.45f };

        [Serializable] sealed class LayoutRect { public string name = ""; public float x = 0, y = 0, w = 0, h = 0; }
        [Serializable] sealed class Layout { public int width = 0, height = 0; public LayoutRect[] rects = null; }

        [MenuItem("PixelCity/作り込みの見本（4枚比べ）/自動販売機（軽い形＋ラッピング）の Prefab を作る")]
        static void Menu() => Debug.Log("[PixelCity] " + Build());

        public static VendingLiteShape Shape(VendingLiteShape.Opt opt = null)
        {
            var lay = JsonUtility.FromJson<Layout>(File.ReadAllText(LayoutPath));
            return new VendingLiteShape(opt ?? new VendingLiteShape.Opt(), lay.rects.ToDictionary(r => r.name, r => new Rect(r.x, r.y, r.w, r.h)), lay.width, lay.height);
        }

        /// <summary>メッシュ・材質・Prefab を作る。name：柄の名前まで付いた Prefab の名前（絵は Art/Textures/Props/name.png）。</summary>
        public static string Build(string name = Name)
        {
            string texRel = $"{Folder}/{name}.png", tp = PixelAssetUtil.TextureFolder + "/" + texRel;
            AssetDatabase.Refresh(); AssetDatabase.ImportAsset(tp, ImportAssetOptions.ForceUpdate);
            var ti = (TextureImporter)AssetImporter.GetAtPath(tp);
            if (ti.wrapMode != TextureWrapMode.Clamp) { ti.wrapMode = TextureWrapMode.Clamp; ti.SaveAndReimport(); }
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(tp);
            PixelDensitySettings.Set(tex, BlenderCars.DotsPerUnit);
            var mats = VendingLiteShape.Slots.Select((s, i) => CornerBuilder.Lit($"M_{name}_{s}", texRel, Color.white, Smooth[i])).ToArray();
            var shape = Shape();
            var mesh = PixelAssetUtil.SaveMesh(shape.b, $"{PixelAssetUtil.ModelFolder}/{Folder}/{MeshName}.asset");
            PixelAssetUtil.SavePrefab($"{PixelAssetUtil.PrefabFolder}/{name}.prefab", mesh, mats);
            AssetDatabase.SaveAssets();
            var b = mesh.bounds;
            return string.Join("\n", new[]
            {
                $"Prefab：{PixelAssetUtil.PrefabFolder}/{name}.prefab、絵 {tex.width}×{tex.height} {tex.filterMode}・ミップ {tex.mipmapCount}・ミップの寄せ {tex.mipMapBias}",
                $"  外枠（m）：幅 {b.size.x * 4f:F4}・高さ {b.size.y * 4f:F4}・奥行き {b.size.z * 4f:F4}（ふたを除くと {VendingLiteShape.BodyD * VendingLiteShape.Dot * 4f:F4}）、頂点 {mesh.vertexCount}",
                $"  三角形 {mesh.triangles.Length / 3}：{string.Join("・", shape.partNames.Select(p => p + " " + shape.partTris[p]))}",
                $"  材質（三角形）：{string.Join("・", VendingLiteShape.Slots.Select((s, i) => s + " " + mesh.GetTriangles(i).Length / 3))}",
                $"  点検：{VehicleShell2.CheckMesh(mesh).Text}",
            });
        }
    }

    /// <summary>自動販売機の軽い形の組み立て。座標はドット（1m＝64ドット）：x＝本体の左の端から右へ 0〜69、h＝地面から上へ（本体は 6〜124）、d＝本体の正面から奥へ 0〜50（負は手前へ出る）。</summary>
    public sealed class VendingLiteShape
    {
        /// <summary>1ドットの長さ（マス）。1m＝64ドット、1マス＝4m。</summary>
        public const float Dot = 1f / 256f;
        public const float BodyW = 69f, BodyD = 50f, LegH = 6f, Top = 124f;

        /// <summary>★塩梅（角の数）。既定値が、2026-12-17 に近景の画素の差で決めた数（Docs/報告_20261217.md の値段の表）。増やす・減らすときは、ここだけ替える。</summary>
        public sealed class Opt
        {
            /// <summary>縦の角の丸み：前の2本・後ろの2本の、分ける数（0＝直角、1＝斜めの面1枚）。</summary>
            public int frontCorner = 1, rearCorner = 1;
            /// <summary>窓の枠の角の分ける数（0＝直角、1＝斜めの面1枚、2＝2枚）。</summary>
            public int frameCorner = 2;
            /// <summary>丸いボタンの角の数（0＝作らない）、脚の角の数、硬貨の入口の丸い輪の角の数（0＝絵だけ）。</summary>
            public int button = 6, leg = 4, coinRing = 0;
        }

        public const int Paint = 0, Trim = 1, Window = 2, Metal = 3;
        public static readonly string[] Slots = { "Paint", "Trim", "Window", "Metal" };
        public readonly PixelMeshBuilder b = new PixelMeshBuilder(4);
        public readonly List<string> partNames = new List<string>();
        public readonly Dictionary<string, int> partTris = new Dictionary<string, int>();
        readonly Dictionary<string, Rect> rects; readonly float tw, th; readonly Opt o; string part;

        public VendingLiteShape(Opt opt, Dictionary<string, Rect> layout, float texW, float texH) { o = opt; rects = layout; tw = texW; th = texH; Build(); }

        void Part(string n) { part = n; if (!partTris.ContainsKey(n)) { partTris[n] = 0; partNames.Add(n); } }
        static Vector3 P(float x, float h, float d) => new Vector3((x - BodyW * 0.5f) * Dot, h * Dot, (d - BodyD * 0.5f) * Dot);
        static Vector3 N(float x, float h, float d) => new Vector3(x, h, d).normalized;
        Vector2 Uv(string r, float u, float v) { var q = rects[r]; return new Vector2((q.x + u) / tw, (q.y + v) / th); }

        void Quad(int s, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector2 a, Vector2 c, Vector2 d, Vector2 e, Vector3 hint) { b.AddQuadFacing(s, p0, p1, p2, p3, a, c, d, e, hint); partTris[part] += 2; }
        /// <summary>平らな多角形（1つ目の点から扇に分ける）。</summary>
        void Fan(int s, IList<Vector3> p, IList<Vector2> uv, Vector3 n) { for (int i = 1; i + 1 < p.Count; i++) { b.AddTriangle(s, p[0], p[i], p[i + 1], uv[0], uv[i], uv[i + 1], n); partTris[part]++; } }
        /// <summary>側面の帯の1枚（縁に沿った長さ × 奥行き の大きさで、r の長方形の中央を切り取る）。</summary>
        void Wall(int s, string r, Vector3 a0, Vector3 a1, Vector3 c1, Vector3 c0, Vector3 hint)
        {
            float len = (a1 - a0).magnitude / Dot, wid = (c0 - a0).magnitude / Dot; var q = rects[r];
            float u = Mathf.Max(0f, (q.width - len) * 0.5f), v = Mathf.Max(0f, (q.height - wid) * 0.5f);
            Quad(s, a0, a1, c1, c0, Uv(r, u, v), Uv(r, u + len, v), Uv(r, u + len, v + wid), Uv(r, u, v + wid), hint);
        }

        /// <summary>長方形の輪郭（左下から反時計回り。角を cut ドットで seg 枚に分けて丸める）。</summary>
        static List<Vector2> RoundRect(float x0, float y0, float x1, float y1, float cut, int seg)
        {
            var l = new List<Vector2>();
            if (seg == 0) { l.Add(new Vector2(x0, y0)); l.Add(new Vector2(x1, y0)); l.Add(new Vector2(x1, y1)); l.Add(new Vector2(x0, y1)); return l; }
            void Arc(float cx, float cy, float a0) { for (int i = 0; i <= seg; i++) { float a = (a0 + 90f * i / seg) * Mathf.Deg2Rad; l.Add(new Vector2(cx + Mathf.Cos(a) * cut, cy + Mathf.Sin(a) * cut)); } }
            Arc(x0 + cut, y0 + cut, 180f); Arc(x1 - cut, y0 + cut, 270f); Arc(x1 - cut, y1 - cut, 0f); Arc(x0 + cut, y1 - cut, 90f);
            return l;
        }
        static List<Vector2> Ngon(float cx, float cy, float r, int n) => Enumerable.Range(0, n).Select(i => { float a = (-90f + 180f / n + 360f * i / n) * Mathf.Deg2Rad; return new Vector2(cx + Mathf.Cos(a) * r, cy + Mathf.Sin(a) * r); }).ToList();

        /// <summary>正面に付く板：輪郭（x, h）を、d1 から手前の d0 へ押し出す（裏の面は作らない。本体の面に接する）。絵は r の長方形を、輪郭の外枠の左下に合わせる。</summary>
        void Plate(int s, string r, int ws, string wr, List<Vector2> q, float d0, float d1, Vector2 at)
        {
            Fan(s, q.Select(v => P(v.x, v.y, d0)).ToList(), q.Select(v => Uv(r, v.x - at.x, v.y - at.y)).ToList(), Vector3.back);
            for (int i = 0; i < q.Count; i++)
            {
                var a = q[i]; var c = q[(i + 1) % q.Count]; var e = c - a; var n = new Vector3(e.y, -e.x, 0f).normalized;
                if (n.y < -0.99f) continue; // 真下を向いた縁は作らない（目の高さ 1.5m より下の物なので、どこからも見えない）
                Wall(ws, wr, P(a.x, a.y, d0), P(c.x, c.y, d0), P(c.x, c.y, d1), P(a.x, a.y, d1), n);
            }
        }

        void Build()
        {
            const float f = 0.64f;               // 部品の出っ張り 10mm（AIの形と同じ）
            float w = 3f, cut = w / Mathf.Sqrt(2f); // 縦の角：斜めの面の幅を3ドット（絵の格子に合う）＝角から 33mm（AIの形は半径 30mm）
            // ---- 本体 ----
            Part("本体（箱・縦の角の丸み・上の面）");
            float cf = o.frontCorner > 0 ? cut : 0f, cr = o.rearCorner > 0 ? cut : 0f;
            const float wx0 = 6f, wx1 = 51f, wh0 = 63f, wh1 = 118f, tx0 = 7f, tx1 = 50f, th0 = 22f, th1 = 34f;
            {
                // 正面：窓と取り出し口の穴をあけた1枚（頂点を共有して、継ぎ目にすき間を作らない）。14枚
                float l = cf, r = BodyW - cf;
                Vector2[] O = { new Vector2(l, LegH), new Vector2(r, LegH), new Vector2(r, Top), new Vector2(l, Top) };
                Vector2[] W = { new Vector2(wx0, wh0), new Vector2(wx1, wh0), new Vector2(wx1, wh1), new Vector2(wx0, wh1) };
                Vector2[] T = { new Vector2(tx0, th0), new Vector2(tx1, th0), new Vector2(tx1, th1), new Vector2(tx0, th1) };
                void F(params Vector2[] q) => Fan(Paint, q.Select(v => P(v.x, v.y, 0f)).ToList(), q.Select(v => Uv("WrapF", v.x, v.y - LegH)).ToList(), Vector3.back);
                F(O[3], W[3], W[0], T[3], T[0], O[0]); F(O[2], O[1], T[1], T[2], W[1], W[2]);
                F(O[3], O[2], W[2], W[3]); F(O[0], T[0], T[1], O[1]); F(W[0], W[1], T[2], T[3]);
                void Side(string rc, Func<float, float, Vector3> pos, float u0, float u1, Vector3 n) =>
                    Quad(Paint, pos(u0, LegH), pos(u0, Top), pos(u1, Top), pos(u1, LegH), Uv(rc, u0, 0f), Uv(rc, u0, Top - LegH), Uv(rc, u1, Top - LegH), Uv(rc, u1, 0f), n);
                Side("WrapL", (u, h) => P(0f, h, BodyD - u), cr, BodyD - cf, Vector3.left);
                Side("WrapR", (u, h) => P(BodyW, h, u), cf, BodyD - cr, Vector3.right);
                Side("WrapB", (u, h) => P(BodyW - u, h, BodyD), cr, BodyW - cr, Vector3.forward);
                // 縦の角：前の2本は前の絵、後ろの2本は後ろの絵の、端の列の続きを貼る（長さに合わせる）。法線は、となりの平らな面へなめらかにつなぐ
                void Corner(string rc, float cx, float cd, float a0, int seg, bool leftEnd, float width)
                {
                    if (seg == 0) return; float step = 2f * cut * Mathf.Sin(Mathf.PI / 4f / seg), total = step * seg;
                    for (int i = 0; i < seg; i++)
                    {
                        Vector3 D(int k) { float a = (a0 + 90f * k / seg) * Mathf.Deg2Rad; return new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)); }
                        Vector3 n0 = D(i), n1 = D(i + 1); Vector3 q0 = P(cx, 0f, cd) + n0 * cut * Dot, q1 = P(cx, 0f, cd) + n1 * cut * Dot;
                        // 角は、外から見て左→右（面の絵と同じ向き）に並べる。leftEnd：面の左の端の角（絵は cut−total 〜 cut）
                        float u0 = leftEnd ? cut - total + step * i : width - cut + step * i, u1 = u0 + step, H = Top - LegH;
                        Vector3 lo = Vector3.up * LegH * Dot, hi = Vector3.up * Top * Dot;
                        b.AddQuad(Paint, q0 + lo, q0 + hi, q1 + hi, q1 + lo, Uv(rc, u0, 0f), Uv(rc, u0, H), Uv(rc, u1, H), Uv(rc, u1, 0f), n0, n0, n1, n1, (n0 + n1).normalized); partTris[part] += 2;
                    }
                }
                // a0：外から見て左の端の向き（度。x＝右、z＝奥）。前の左：左(180)→前(270)。前の右：前(270)→右(360)。後ろの絵の左の端＝右後ろの角：右(0)→奥(90)。後ろの絵の右の端＝左後ろの角：奥(90)→左(180)
                Corner("WrapF", cut, cut, 180f, o.frontCorner, true, BodyW);
                Corner("WrapF", BodyW - cut, cut, 270f, o.frontCorner, false, BodyW);
                Corner("WrapB", BodyW - cut, BodyD - cut, 0f, o.rearCorner, true, BodyW);
                Corner("WrapB", cut, BodyD - cut, 90f, o.rearCorner, false, BodyW);
                // 上の面（角の丸みに合わせた多角形）
                var t = new List<Vector2>();
                void Arc(float cx, float cd, float a0, int seg, Vector2 sharp) { if (seg == 0) { t.Add(sharp); return; } for (int i = 0; i <= seg; i++) { float a = (a0 + 90f * i / seg) * Mathf.Deg2Rad; t.Add(new Vector2(cx + Mathf.Cos(a) * cut, cd + Mathf.Sin(a) * cut)); } }
                Arc(cut, cut, 180f, o.frontCorner, new Vector2(0f, 0f)); Arc(BodyW - cut, cut, 270f, o.frontCorner, new Vector2(BodyW, 0f));
                Arc(BodyW - cut, BodyD - cut, 0f, o.rearCorner, new Vector2(BodyW, BodyD)); Arc(cut, BodyD - cut, 90f, o.rearCorner, new Vector2(0f, BodyD));
                Fan(Paint, t.Select(v => P(v.x, Top, v.y)).ToList(), t.Select(v => Uv("WrapT", v.x, v.y)).ToList(), Vector3.up);
            }
            // ---- 窓の枠と、引っ込んだ中の面 ----
            Part("窓の枠と、引っ込んだ中の面");
            {
                var outer = RoundRect(3f, 60f, 54f, 121f, 2.5f, o.frameCorner); var inner = RoundRect(wx0, wh0, wx1, wh1, 1.2f, o.frameCorner); const float back = 1f; // 中の面は、本体の正面から 15.6mm 奥（枠の前から 25.6mm。AIの形と同じ）
                Vector2 U(Vector2 v) => Uv("Window", v.x - 3f, v.y - 60f);
                for (int i = 0; i < outer.Count; i++)
                {
                    int j = (i + 1) % outer.Count; Vector2 a = outer[i], c = outer[j], p = inner[i], q = inner[j];
                    Quad(Trim, P(a.x, a.y, -f), P(p.x, p.y, -f), P(q.x, q.y, -f), P(c.x, c.y, -f), U(a), U(p), U(q), U(c), Vector3.back);
                    var n = new Vector3((c - a).y, -(c - a).x, 0f).normalized;
                    if (n.y > -0.99f) Wall(Trim, "Dark", P(a.x, a.y, -f), P(c.x, c.y, -f), P(c.x, c.y, 0f), P(a.x, a.y, 0f), n);
                    var m = -new Vector3((q - p).y, -(q - p).x, 0f).normalized;
                    Wall(Trim, "Dark", P(p.x, p.y, -f), P(q.x, q.y, -f), P(q.x, q.y, back), P(p.x, p.y, back), m);
                }
                Fan(Window, inner.Select(v => P(v.x, v.y, back)).ToList(), inner.Select(U).ToList(), Vector3.back);
            }
            // ---- 取り出し口 ----
            Part("取り出し口のくぼみ");
            {
                const float z = 6f; // 奥行き 94mm（AIの形は 190mm。中は暗い）
                Quad(Trim, P(tx0, th0, z), P(tx0, th1, z), P(tx1, th1, z), P(tx1, th0, z), Uv("Cavity", 0, 0), Uv("Cavity", 0, th1 - th0), Uv("Cavity", 43, th1 - th0), Uv("Cavity", 43, 0), Vector3.back);
                Quad(Trim, P(tx0, th0, 0), P(tx0, th0, z), P(tx1, th0, z), P(tx1, th0, 0), Uv("Cavity", 0, 0), Uv("Cavity", 0, z), Uv("Cavity", 43, z), Uv("Cavity", 43, 0), Vector3.up);
                foreach (var (x, n) in new[] { (tx0, Vector3.right), (tx1, Vector3.left) })
                    Quad(Trim, P(x, th0, 0), P(x, th1, 0), P(x, th1, z), P(x, th0, z), Uv("Cavity", 0, 0), Uv("Cavity", 0, th1 - th0), Uv("Cavity", z, th1 - th0), Uv("Cavity", z, 0), n);
            }
            Part("取り出し口のふた");
            {
                // 長さ8ドット、下の端が手前へ 4.8ドット（75mm。AIの形は 76mm）。板の厚み 1.5ドット。閉じた板（裏と上の縁がないと、真横の低い所から、板の内側が見えた）
                float x0 = 8f, x1 = 49f; Vector2 a = new Vector2(32.6f, 0f), c = a + new Vector2(-6.4f, -4.8f), t = new Vector2(-0.9f, 1.2f); Vector2 a2 = a + t, c2 = c + t;
                Quad(Paint, P(x0, c.x, c.y), P(x0, a.x, a.y), P(x1, a.x, a.y), P(x1, c.x, c.y), Uv("Lid", 0, 0), Uv("Lid", 0, 8), Uv("Lid", 41, 8), Uv("Lid", 41, 0), N(0, 0.6f, -0.8f));
                Quad(Paint, P(x0, c2.x, c2.y), P(x0, c.x, c.y), P(x1, c.x, c.y), P(x1, c2.x, c2.y), Uv("LidEdge", 0, 0), Uv("LidEdge", 0, 1.5f), Uv("LidEdge", 41, 1.5f), Uv("LidEdge", 41, 0), N(0, -0.8f, -0.6f));
                Quad(Paint, P(x0, a.x, a.y), P(x0, a2.x, a2.y), P(x1, a2.x, a2.y), P(x1, a.x, a.y), Uv("LidEdge", 0, 0), Uv("LidEdge", 0, 1.5f), Uv("LidEdge", 41, 1.5f), Uv("LidEdge", 41, 0), N(0, 0.8f, 0.6f));
                Quad(Paint, P(x0, c2.x, c2.y), P(x0, a2.x, a2.y), P(x1, a2.x, a2.y), P(x1, c2.x, c2.y), Uv("Lid", 0, 0), Uv("Lid", 0, 8), Uv("Lid", 41, 8), Uv("Lid", 41, 0), N(0, -0.6f, 0.8f));
                foreach (var (x, n) in new[] { (x0, Vector3.left), (x1, Vector3.right) })
                    Quad(Paint, P(x, c.x, c.y), P(x, a.x, a.y), P(x, a2.x, a2.y), P(x, c2.x, c2.y), Uv("LidEdge", 0, 0), Uv("LidEdge", 8, 0), Uv("LidEdge", 8, 1.5f), Uv("LidEdge", 0, 1.5f), n);
            }
            // ---- 脚 ----
            Part("脚 4本");
            foreach (float cx in new[] { 5.5f, 63.5f }) foreach (float cd in new[] { 6.5f, 43.5f })
            {
                int n = o.leg; float r = n == 4 ? 2.5f * Mathf.Sqrt(2f) : 2.7f;
                for (int i = 0; i < n; i++)
                {
                    float a0 = -90f - 180f / n + 360f * i / n, a1 = a0 + 360f / n; Vector3 D(float a) => new Vector3(Mathf.Cos(a * Mathf.Deg2Rad), 0f, Mathf.Sin(a * Mathf.Deg2Rad));
                    Vector3 n0 = D(a0), n1 = D(a1), m = (n0 + n1).normalized, q0 = P(cx, 0f, cd) + n0 * r * Dot, q1 = P(cx, 0f, cd) + n1 * r * Dot, up = Vector3.up * LegH * Dot; float len = (q1 - q0).magnitude / Dot, u = (6f - len) * 0.5f;
                    if (n == 4) { n0 = n1 = m; }
                    b.AddQuad(Trim, q0, q0 + up, q1 + up, q1, Uv("Leg", u, 0), Uv("Leg", u, 6), Uv("Leg", u + len, 6), Uv("Leg", u + len, 0), n0, n0, n1, n1, m); partTris[part] += 2;
                }
            }
            // ---- 正面の小さい部品 ----
            if (o.button > 0)
            {
                Part("丸いボタン 7つ"); const float r = 1.35f;
                foreach (var c in new[] { 10.5f, 17.5f, 24.5f, 31.5f, 38.5f, 45.5f }.Select(x => new Vector2(x, 57.5f)).Append(new Vector2(63f, 72f)))
                    Plate(Metal, "Button", Metal, "MetalEdge", Ngon(c.x, c.y, r, o.button), -f, 0f, c - new Vector2(1.5f, 1.5f));
            }
            Part("お札の入口"); Plate(Trim, "Bill", Trim, "Dark", RoundRect(44f, 48f, 51f, 55f, 0f, 0), -f, 0f, new Vector2(44f, 48f));
            Part("硬貨の入口");
            Plate(Trim, "Coin", Trim, "Dark", new List<Vector2> { new Vector2(53f, 49f), new Vector2(61f, 49f), new Vector2(64f, 52f), new Vector2(64f, 55f), new Vector2(62f, 57f), new Vector2(53f, 57f) }, -f, 0f, new Vector2(53f, 49f));
            if (o.coinRing > 0) Plate(Metal, "Button", Metal, "MetalEdge", Ngon(61.5f, 54.5f, 1.5f, o.coinRing), -f - 0.32f, -f, new Vector2(60f, 53f));
            Part("右の横長のボタン"); Plate(Metal, "Plate", Metal, "MetalEdge", RoundRect(58f, 62f, 65f, 65f, 0f, 0), -f, 0f, new Vector2(58f, 62f));
            Part("右下の返却口"); Plate(Trim, "Return", Trim, "Dark", RoundRect(58f, 24f, 64f, 30f, 0f, 0), -f, 0f, new Vector2(58f, 24f));
        }
    }
}
