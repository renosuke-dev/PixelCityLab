using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-17 商店の作り（E1）を、3棟目（住宅。切妻の屋根・板張り）に当てる：House01_S4E。A は標準の街の住宅（灰青の屋根×板張り。変えない）。比べるためだけ。
    /// - HouseBuilder は変えない。HouseBuilder には、商店の決まり（入口だけ深いへこみ、階の境の帯、角の柱、腰の石の帯、破風の板）を入れる所がないので、壁と屋根まわりの形をここで作る。
    ///   瓦の段と棟瓦だけは、HouseBuilder の作り（BuildGableRoof）をそのまま呼んで使う。
    /// - 数字は、商店の決まり（Sample4Shop.Shape・Sample4ShopE.ShapeRules）と同じ物と、切妻のために決めた物（★）を、下の定数に並べた。単位はドット（1＝1/128マス＝3.125cm）。
    /// - 窓は Sample4Window（W4）、部品は BuildingParts の辞書（6種＋軒どい）。
    /// - 2026-12-17：角の板・帯の色・入口のへこみを変えた版（Sample4HouseK の K1〜K4・G1・G2・KG）も、同じ処理で作れるように、その数字だけを V にした（既定の値は E と同じ。E の形は変わらない）。
    /// メニュー「PixelCity > 作り込みの見本（4枚比べ） > 住宅の E を作る」。そのあと「… > 試験用のシーンを作る」。
    /// </summary>
    public static class Sample4HouseE
    {
        const float Dot = 1f / PixelAssetUtil.DotsPerUnit;
        public const string NameA = "House01_C3_BlueGray_Wood", Name = "House01_S4E";
        const string SrcSpec = PixelAssetUtil.ModelFolder + "/Detail3/" + NameA + "_Spec.asset";

        // ---- 商店と同じ数字 ----
        const float BeltH = 10, BeltP = 4, FoundP = 6, PlinthH = 12, PlinthP = 4, CapP = 6, CapH = 8;
        // ---- 切妻のために決めた数字（★） ----
        /// <summary>軒の出（壁から鼻隠しの前の面まで）。A は 24。軒どい 8 を足して、出っぱりの端は A と同じ 24。商店の「軒の帯 出12」から曲げた：雨水の集水器（壁から 16.5 まで）が軒の下に入る値。</summary>
        public const float EaveOut = 16;
        /// <summary>けらばの出（壁から破風の板の前の面まで）。軒の出と同じにして、角で鼻隠しと破風の板の面をそろえる。A は 24。</summary>
        public const float VergeOut = 16;
        /// <summary>鼻隠し：高さ 12（商店の軒の帯の高さ）・厚み 3。破風の板：幅 12（屋根の面に直角に測る。鉛直では 15）・厚み 4。どちらも、下の端が軒の裏より下へ出る（軒の裏が奥に見える）。</summary>
        const float FasciaH = 12, FasciaT = 3, BargeV = 15, BargeT = 4;
        /// <summary>軒どいの下の端の高さ（地面から）と長さ。</summary>
        const float GutterY = 196;

        const int Wall = 0, Roof = 1, Board = 2, Win = 3, Door = 4, Stone = 5, Flue = 6, FlueDeep = 7, Brick = 8, Cap = 9, Corner = 10, Belt = 11, Subs = 12;

        /// <summary>縁材の色（商店の縁材の石の色で、継ぎ目のない板の1色）。</summary>
        public const uint BoardRgb = 0xE0CEAE;

        /// <summary>版ごとに変える数字（2026-12-17。既定の値は E）。pilW・pilP：角の板の幅・出（幅 0 なら付けない）。corner・belt：角の板の色、帯（階の境・妻の三角の下）の色。doorRecess：入口のへこみ。doorFrame：扉の枠を形にして、壁の面の近くへ出す（窓 W4 と同じ、面から 1・厚み 3。幅 2）。</summary>
        public sealed class V
        {
            public string name, shortName, label; public float pilW = 12, pilP = 3, doorRecess = 24; public uint corner = BoardRgb, belt = BoardRgb; public bool doorFrame;
            public int CornerSub => corner == BoardRgb ? Board : Corner;
            public int BeltSub => belt == BoardRgb ? Board : belt == corner ? Corner : Belt;
        }

        [MenuItem("PixelCity/作り込みの見本（4枚比べ）/住宅の E を作る")]
        static void Menu() => Debug.Log("[PixelCity] " + BuildAll());

        public static string BuildAll()
        {
            var log = new List<string>(); var src = AssetDatabase.LoadAssetAtPath<HouseSpec>(SrcSpec);
            Picture(src.wallMaterial, "HouseWall", "wall_wood_s4e", Planks, log); Picture(src.roofMaterial, "HouseRoof", "roof_slate_s4e", Slates, log); Picture(src.doorMaterial, "HouseDoor", "door_house_s4e", DoorPic, log);
            log.Add(Build(new V { name = Name })); log.Insert(log.Count - 1, Count(NameA));
            return string.Join("\n", log);
        }

        /// <summary>E の材質（絵は BuildAll で作った物を使う）。</summary>
        static Material[] Mats(HouseSpec src, BuildingParts.PMats pm, V v)
        {
            var m = new Material[Subs];
            m[Wall] = Sample4Window.Mat("M_S4E_HouseWall"); m[Roof] = Sample4Window.Mat("M_S4E_HouseRoof"); m[Door] = Sample4Window.Mat("M_S4E_HouseDoor"); m[Win] = Sample4Window.SmallGlass;
            m[Board] = pm.Flat(BoardRgb); m[Corner] = pm.Flat(v.corner); m[Belt] = pm.Flat(v.belt); m[Stone] = src.stoneMaterial;
            m[Flue] = src.flueMaterial; m[FlueDeep] = src.flueDeepMaterial; m[Brick] = Sample4Window.Mat("M_S4E1_Brick"); m[Cap] = Sample4Window.Mat("M_S4B_Trim");
            return m;
        }

        /// <summary>設定値（A の写しに、E の数字を入れた物）。アセットにしない（「住宅を再生成」は HouseSpec のアセットを全部作り直すので、E が A の作りに戻るため）。使い終わったら消す。</summary>
        static HouseSpec Spec(HouseSpec src, string name)
        {
            var s = Object.Instantiate(src); s.name = name + "_Spec";
            s.eaveOverhang = EaveOut * Dot; s.vergeOverhang = VergeOut * Dot; s.foundationOutset = FoundP * Dot; s.recessDepth = Sample4Window.Recess * Dot;
            return s;
        }

        static PixelMeshBuilder Shape(HouseSpec s, Material[] mats, V v)
        {
            var b = new PixelMeshBuilder(Subs);
            for (int i = 0; i < Subs; i++) if (i != Win && i != Door) b.SetUvScale(i, PixelAssetUtil.UvScaleFor(mats[i]));
            Body(s, v, b); RoofTiles(s, b, mats[Roof]); RoofBoards(s, b); Chimney(s, b);
            return b;
        }

        /// <summary>本体の形だけを作る（保存しない。E の形が変わっていないかの確かめ用）。</summary>
        public static Mesh ShapeOnly(V v)
        {
            var src = AssetDatabase.LoadAssetAtPath<HouseSpec>(SrcSpec); var s = Spec(src, v.name);
            try { var mats = Mats(src, new BuildingParts.PMats { c3 = CornerC3.Materials() }, v); var b = Shape(s, mats, v); b.KeepUsed(mats); var m = new Mesh(); b.WriteTo(m); return m; }
            finally { Object.DestroyImmediate(s); }
        }

        /// <summary>1つの版を作る（本体・窓の枠・小物・縁の線・部品）。</summary>
        public static string Build(V v)
        {
            var c3 = CornerC3.Materials(); string F = Sample4Shop.Folder, name = v.name;
            var src = AssetDatabase.LoadAssetAtPath<HouseSpec>(SrcSpec);
            foreach (var p in new[] { $"{F}/{name}_Mesh.asset", $"{F}/{name}_Edges.asset", $"{F}/{name}_Small_Mesh.asset", $"{F}/{name}_DoorFrame_Mesh.asset" })
                if (AssetDatabase.LoadAssetAtPath<Object>(p) != null) AssetDatabase.DeleteAsset(p);
            var s = Spec(src, name);
            try
            {
                var pm = new BuildingParts.PMats { c3 = c3 }; var mats = Mats(src, pm, v); var b = Shape(s, mats, v); var used = b.KeepUsed(mats);
                string prefab = $"{PixelAssetUtil.PrefabFolder}/{name}.prefab";
                PixelAssetUtil.SavePrefab(prefab, PixelAssetUtil.SaveMesh(b, $"{F}/{name}_Mesh.asset"), used);

                var fb = new PixelMeshBuilder(1);
                foreach (var o in s.openings.Where(o => o.kind == OpeningKind.Window))
                { var w = WallOf(s, o.wall); var r = Rect(s, o); Sample4Window.AddFrame(fb, 0, Sample4Window.Small, w.P(r.s0, r.y0), w.right, w.normal); }
                int frames = Sample4Window.SaveFrames(fb, new[] { Sample4Window.SmallFrame }, name);
                if (v.doorFrame) DoorFrame(s, pm.Flat(FrameRgb), prefab, name);
                Small(s, c3, prefab, name);
                string edges = Sample4Shop.PartialEdges(name);

                var places = Places(s); foreach (var g in places.Where(p => p.key == "EaveGutter").Select(p => p.variant).Distinct()) if (AssetDatabase.LoadAssetAtPath<GameObject>($"{BuildingParts.PrefabFolder}/Part_EaveGutter_{g}.prefab") == null) BuildingParts.Prefab(pm, "EaveGutter", g);
                string attach = BuildingParts.Attach(null, AsCafe(s, v), prefab, places, out _, true);
                AssetDatabase.SaveAssets();
                return $"{Count(name)}\n{name}：{edges}、窓の枠 {frames}、{attach}";
            }
            finally { Object.DestroyImmediate(s); }
        }

        static string Count(string n)
        {
            var go = AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/{n}.prefab");
            int C(string prefix) => go.transform.Cast<Transform>().Where(t => t.name.StartsWith(prefix)).Sum(t => Sample4Shop.Triangles(t.gameObject));
            return $"{n}：三角形 {Sample4Shop.Triangles(go)}（うち 部品 {C("部品_")}、小物 {C("小物")}、雨どい {C("雨どい")}、縁の線 {C("縁の線")}、窓の枠 {C("窓の枠")}、扉の枠 {C("扉の枠")}）";
        }

        /// <summary>窓 W4 の枠の面の色（windowframe_cafe.png でいちばん広い色）。</summary>
        const uint FrameRgb = 0xE5DBC4;

        /// <summary>扉の枠（左右と上。下は段の石なので付けない）：前の面は壁から 1、厚み 3（窓 W4 と同じ）。幅 2（扉の絵の、はめ板とガラスにかからない幅）。</summary>
        static void DoorFrame(HouseSpec s, Material mat, string prefab, string name)
        {
            var b = new PixelMeshBuilder(1); float f = Sample4Window.FrameFront * Dot, k = (Sample4Window.FrameFront + Sample4Window.FrameThickness) * Dot, t = 2 * Dot;
            foreach (var o in s.openings.Where(o => o.kind == OpeningKind.Door))
            {
                var w = WallOf(s, o.wall); var r = Rect(s, o); var front = PixelMeshBuilder.FaceFor(w.normal);
                Box(b, 0, w.P(r.s0, r.y0, -f), w.P(r.s0 + t, r.y1, -k), front | PixelMeshBuilder.FaceFor(w.right));
                Box(b, 0, w.P(r.s1 - t, r.y0, -f), w.P(r.s1, r.y1, -k), front | PixelMeshBuilder.FaceFor(-w.right));
                Box(b, 0, w.P(r.s0 + t, r.y1 - t, -f), w.P(r.s1 - t, r.y1, -k), front | BoxFaces.Bottom);
            }
            Sample4Window.SetChild(prefab, "扉の枠", PixelAssetUtil.SaveMesh(b, $"{Sample4Shop.Folder}/{name}_DoorFrame_Mesh.asset"), new[] { mat });
        }

        // ---- 形：壁 ----

        struct WallF
        {
            public Vector3 origin, right, normal; public float length, u;
            public Vector3 P(float s, float y, float off = 0f) => origin + right * s + Vector3.up * y + normal * off;
        }

        struct R { public float s0, s1, y0, y1; }

        static WallF WallOf(HouseSpec s, WallSide side)
        {
            float w = s.width, d = s.depth, hw = w * 0.5f, hd = d * 0.5f;
            switch (side)
            {
                case WallSide.Front: return new WallF { origin = new Vector3(-hw, 0f, -hd), right = Vector3.right, normal = Vector3.back, length = w, u = 0f };
                case WallSide.Right: return new WallF { origin = new Vector3(hw, 0f, -hd), right = Vector3.forward, normal = Vector3.right, length = d, u = w };
                case WallSide.Back: return new WallF { origin = new Vector3(hw, 0f, hd), right = Vector3.left, normal = Vector3.forward, length = w, u = w + d };
                default: return new WallF { origin = new Vector3(-hw, 0f, hd), right = Vector3.back, normal = Vector3.left, length = d, u = 2f * w + d };
            }
        }

        static R Rect(HouseSpec s, OpeningSpec o)
        {
            bool door = o.kind == OpeningKind.Door; var size = door ? s.doorSize : s.windowSize;
            float y0 = s.foundationHeight + o.floor * s.floorHeight + (door ? 0f : s.windowSillHeight);
            return new R { s0 = o.center - size.x * 0.5f, s1 = o.center + size.x * 0.5f, y0 = y0, y1 = y0 + size.y };
        }

        static void Box(PixelMeshBuilder b, int sub, Vector3 p, Vector3 q, BoxFaces faces = BoxFaces.All) => b.AddBox(sub, Vector3.Min(p, q), Vector3.Max(p, q), faces);

        /// <summary>基礎（出 6）・壁・窓と扉の穴・腰の石の帯・階の境の帯・妻の三角の下の帯・角の板。</summary>
        static void Body(HouseSpec s, V v, PixelMeshBuilder b)
        {
            float hw = s.width * 0.5f, hd = s.depth * 0.5f, o = s.foundationOutset, fy = s.foundationHeight, top = s.WallTop, pp = v.pilW > 0f ? v.pilP * Dot : 0f, pw = v.pilW * Dot;
            b.AddBox(Stone, new Vector3(-hw - o, 0f, -hd - o), new Vector3(hw + o, fy, hd + o), BoxFaces.Sides | BoxFaces.Top);
            foreach (WallSide side in Enum.GetValues(typeof(WallSide)))
            {
                var w = WallOf(s, side); var ops = s.openings.Where(x => x.wall == side).Select(x => (o: x, r: Rect(s, x))).ToList();
                var xs = new[] { 0f, w.length }.Concat(ops.SelectMany(x => new[] { x.r.s0, x.r.s1 })).Distinct().OrderBy(v => v).ToList();
                var ys = new[] { fy, top }.Concat(ops.SelectMany(x => new[] { x.r.y0, x.r.y1 })).Distinct().OrderBy(v => v).ToList();
                for (int i = 0; i + 1 < xs.Count; i++)
                    for (int j = 0; j + 1 < ys.Count; j++)
                    {
                        float cs = (xs[i] + xs[i + 1]) * 0.5f, cy = (ys[j] + ys[j + 1]) * 0.5f;
                        if (ops.Any(x => cs > x.r.s0 && cs < x.r.s1 && cy > x.r.y0 && cy < x.r.y1)) continue;
                        b.AddRect(Wall, w.P(xs[i], ys[j]), w.right * (xs[i + 1] - xs[i]), Vector3.up * (ys[j + 1] - ys[j]), new Vector2(w.u + xs[i], ys[j]), w.normal);
                    }
                bool gable = side == WallSide.Left || side == WallSide.Right;
                if (gable)
                    b.AddTriangle(Wall, w.P(0f, top), w.P(w.length * 0.5f, top + s.roofRise), w.P(w.length, top),
                        new Vector2(w.u, top), new Vector2(w.u + w.length * 0.5f, top + s.roofRise), new Vector2(w.u + w.length, top), w.normal);
                foreach (var (op, r) in ops) Opening(s, v, w, op, r, b);
                var rects = ops.Select(x => x.r).ToList();
                // 帯：表と裏は角の外まで、左右はその間（商店の作りと同じ決まり）
                Band(w, rects, !gable, fy, fy + PlinthH * Dot, PlinthP * Dot, Stone, b);
                for (int f = 1; f < s.floors; f++) { float y = fy + f * s.floorHeight; Band(w, rects, !gable, y - BeltH * 0.5f * Dot, y + BeltH * 0.5f * Dot, BeltP * Dot, v.BeltSub, b); }
                // 妻の三角の下の帯★（階の境の帯と同じ 10・出 4。中心は壁の上の端の高さ。両端は角の板の面まで）
                if (gable) Box(b, v.BeltSub, w.P(-pp, top - BeltH * 0.5f * Dot), w.P(w.length + pp, top + BeltH * 0.5f * Dot, BeltP * Dot), BoxFaces.All & ~PixelMeshBuilder.FaceFor(-w.normal));
            }
            if (v.pilW > 0f) foreach (var (sx, sz) in new[] { (-1, -1), (1, -1), (1, 1), (-1, 1) })
            {
                float x0 = sx < 0 ? -hw - pp : hw - pw, x1 = sx < 0 ? -hw + pw : hw + pp, z0 = sz < 0 ? -hd - pp : hd - pw, z1 = sz < 0 ? -hd + pw : hd + pp;
                b.AddBox(v.CornerSub, new Vector3(x0, fy + PlinthH * Dot, z0), new Vector3(x1, top, z1), BoxFaces.Sides);
            }
        }

        static void Band(WallF w, List<R> openings, bool full, float y0, float y1, float p, int sub, PixelMeshBuilder b)
        {
            float cur = full ? -p : 0f, end = full ? w.length + p : w.length; var segs = new List<(float a, float c)>();
            foreach (var r in openings.Where(r => r.y1 > y0 && r.y0 < y1).OrderBy(r => r.s0)) { if (r.s0 - Dot > cur) segs.Add((cur, r.s0 - Dot)); cur = Mathf.Max(cur, r.s1 + Dot); }
            if (end > cur) segs.Add((cur, end));
            foreach (var (a, c) in segs) Box(b, sub, w.P(a, y0), w.P(c, y1, p), BoxFaces.All & ~PixelMeshBuilder.FaceFor(-w.normal) & (sub == Stone ? ~BoxFaces.Bottom : BoxFaces.All));
        }

        static void Opening(HouseSpec s, V v, WallF w, OpeningSpec o, R r, PixelMeshBuilder b)
        {
            bool door = o.kind == OpeningKind.Door; float width = r.s1 - r.s0, height = r.y1 - r.y0, e = s.sillExtension;
            Vector3 inward = -w.normal * (door ? v.doorRecess * Dot : s.recessDepth); int side = door ? Wall : Board; // 入口の内側の左右は、外壁の板（商店と同じ決まり）
            if (!door) b.AddRect(Board, w.P(r.s0, r.y0), w.right * width, inward, new Vector2(r.s0, 0f), Vector3.up);
            b.AddRect(Board, w.P(r.s0, r.y1), w.right * width, inward, new Vector2(r.s0, 0f), Vector3.down);
            b.AddRect(side, w.P(r.s0, r.y0), inward, Vector3.up * height, new Vector2(0f, r.y0), w.right);
            b.AddRect(side, w.P(r.s1, r.y0), inward, Vector3.up * height, new Vector2(0f, r.y0), -w.right);
            Vector3 p0 = w.P(r.s0, r.y0) + inward;
            b.AddQuad(door ? Door : Win, p0, p0 + Vector3.up * height, p0 + Vector3.up * height + w.right * width, p0 + w.right * width, Vector2.zero, Vector2.up, Vector2.one, Vector2.right, w.normal);
            var except = BoxFaces.All & ~PixelMeshBuilder.FaceFor(-w.normal);
            if (!door) { Box(b, Board, w.P(r.s0 - e, r.y0 - s.sillThickness), w.P(r.s1 + e, r.y0, s.sillProjection), except); return; }
            // 扉の前の段（今の住宅と同じ 2段・奥行き 16。基礎の出が増えた分だけ前へ）
            int steps = Mathf.Max(1, s.doorStepCount);
            for (int k = 0; k < steps; k++)
            {
                float near = s.foundationOutset + s.doorStepDepth * k, y = s.foundationHeight * (steps - k) / steps, far = near + s.doorStepDepth;
                Box(b, Stone, w.P(r.s0 - e, 0f, near), w.P(r.s1 + e, y, far), except & ~BoxFaces.Bottom & ~BoxFaces.Top);
                b.AddQuad(Stone, w.P(r.s0 - e, y, far), w.P(r.s0 - e, y, near), w.P(r.s1 + e, y, near), w.P(r.s1 + e, y, far), // 踏み面：奥の端を目地の行に（HouseBuilder と同じ）
                    new Vector2(w.u + r.s0 - e, Dot - s.doorStepDepth), new Vector2(w.u + r.s0 - e, Dot), new Vector2(w.u + r.s1 + e, Dot), new Vector2(w.u + r.s1 + e, Dot - s.doorStepDepth), Vector3.up);
            }
        }

        // ---- 形：屋根まわり ----

        /// <summary>瓦の段と棟瓦：HouseBuilder の作りをそのまま使う（BuildGableRoof を別のメッシュに作らせ、瓦の面だけを写す。軒の裏・鼻隠し・破風は、ここで作り直すので写さない）。</summary>
        static void RoofTiles(HouseSpec s, PixelMeshBuilder b, Material roof)
        {
            var tmp = new PixelMeshBuilder(8);
            typeof(HouseBuilder).GetMethod("BuildGableRoof", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, new object[] { s, tmp });
            var m = new Mesh();
            try
            {
                tmp.WriteTo(m); var v = m.vertices; var n = m.normals; var uv = m.uv; var t = m.GetTriangles(HouseBuilder.SubRoof);
                for (int i = 0; i < t.Length; i += 3) b.AddTriangleOrdered(Roof, v[t[i]], v[t[i + 1]], v[t[i + 2]], uv[t[i]], uv[t[i + 1]], uv[t[i + 2]], n[t[i]], n[t[i + 1]], n[t[i + 2]]);
            }
            finally { Object.DestroyImmediate(m); }
        }

        /// <summary>軒の裏・鼻隠し・破風の板★。屋根板の下の面は y＝棟の下端 − 勾配×|z|、上の面はその 10ドット上（厚み 8 を鉛直に直した値）。</summary>
        static void RoofBoards(HouseSpec s, PixelMeshBuilder b)
        {
            float hw = s.width * 0.5f, hd = s.depth * 0.5f, pitch = s.roofRise / hd, plate = s.roofThickness * Mathf.Sqrt(1f + pitch * pitch), ridge = s.WallTop + s.roofRise;
            float xo = hw + VergeOut * Dot, xi = xo - BargeT * Dot, zo = hd + EaveOut * Dot, zi = zo - FasciaT * Dot;
            float Under(float z) => ridge - pitch * Mathf.Abs(z); float Top(float z) => Under(z) + plate;
            foreach (int sg in new[] { -1, 1 })
            {
                var dn = new Vector3(0f, -1f, -sg * pitch).normalized; float L = zi * Mathf.Sqrt(1f + pitch * pitch);
                b.AddQuad(Board, new Vector3(-xi, Under(zi), sg * zi), new Vector3(-xi, ridge, 0f), new Vector3(xi, ridge, 0f), new Vector3(xi, Under(zi), sg * zi),
                    new Vector2(-xi, 0f), new Vector2(-xi, L), new Vector2(xi, L), new Vector2(xi, 0f), dn); // 軒の裏（屋根の面に平行。鼻隠しと破風の板の内側）
                Box(b, Board, new Vector3(-xi, Top(zo) - FasciaH * Dot, sg * zi), new Vector3(xi, Top(zo), sg * zo), BoxFaces.Front | BoxFaces.Back | BoxFaces.Bottom); // 鼻隠し
                foreach (int sx in new[] { -1, 1 })
                {
                    Vector3 V(float x, float y, float z) => new Vector3(sx * x, y, sg * z); Vector2 T(float z, float y) => new Vector2(z, y); float H = BargeV * Dot; var outN = new Vector3(sx, 0f, 0f);
                    b.AddQuad(Board, V(xo, Top(zo) - H, zo), V(xo, Top(zo), zo), V(xo, Top(0f), 0f), V(xo, Top(0f) - H, 0f), T(zo, Top(zo) - H), T(zo, Top(zo)), T(0f, Top(0f)), T(0f, Top(0f) - H), outN);      // 表
                    b.AddQuad(Board, V(xi, Top(zo) - H, zo), V(xi, Under(zo), zo), V(xi, ridge, 0f), V(xi, Top(0f) - H, 0f), T(zo, Top(zo) - H), T(zo, Under(zo)), T(0f, ridge), T(0f, Top(0f) - H), -outN);   // 裏（軒の裏より下へ出た分）
                    b.AddQuad(Board, V(xo, Top(zo) - H, zo), V(xo, Top(0f) - H, 0f), V(xi, Top(0f) - H, 0f), V(xi, Top(zo) - H, zo), T(0f, 0f), T(0f, zo), T(BargeT * Dot, zo), T(BargeT * Dot, 0f), dn);      // 下
                    b.AddQuad(Board, V(xi, Top(zo) - H, zo), V(xi, Top(zo), zo), V(xo, Top(zo), zo), V(xo, Top(zo) - H, zo), T(xi, 0f), T(xi, H), T(xo, H), T(xo, 0f), new Vector3(0f, 0f, sg));          // 軒の側の端
                }
            }
        }

        /// <summary>煙突：本体はレンガ（商店 E1 の材質）。笠石は、商店の笠木の決まり（出 6・厚み 8。A は 4・8）。煙道の穴は今と同じ。</summary>
        static void Chimney(HouseSpec s, PixelMeshBuilder b)
        {
            float pitch = s.roofRise / (s.depth * 0.5f), ridgeTop = s.WallTop + s.roofRise + s.roofThickness * Mathf.Sqrt(1f + pitch * pitch), half = s.chimneySize * 0.5f, y = Mathf.Ceil((ridgeTop + s.chimneyAboveRidge) * 16f) / 16f;
            float cx = s.chimneyPosition.x, cz = s.chimneyPosition.y, e = half + CapP * Dot, y1 = y + CapH * Dot, f = s.flueSize * 0.5f;
            b.AddBox(Brick, new Vector3(cx - half, s.WallTop, cz - half), new Vector3(cx + half, y, cz + half), BoxFaces.Sides);
            b.AddBox(Cap, new Vector3(cx - e, y, cz - e), new Vector3(cx + e, y1, cz + e), BoxFaces.Sides | BoxFaces.Bottom);
            void TopRect(int sub, float x0, float x1, float z0, float z1, float yy) => b.AddRect(sub, new Vector3(x0, yy, z0), Vector3.right * (x1 - x0), Vector3.forward * (z1 - z0), new Vector2(x0, z0), Vector3.up);
            TopRect(Cap, cx - e, cx + e, cz - e, cz - f, y1); TopRect(Cap, cx - e, cx + e, cz + f, cz + e, y1); TopRect(Cap, cx - e, cx - f, cz - f, cz + f, y1); TopRect(Cap, cx + f, cx + e, cz - f, cz + f, y1);
            float rim = y1 - s.flueRimDepth, bottom = y1 - s.flueDepth;
            foreach (var (sub, ya, yb) in new[] { (Flue, rim, y1), (FlueDeep, bottom, rim) })
                foreach (var n in new[] { Vector3.forward, Vector3.back, Vector3.right, Vector3.left })
                { var r = Vector3.Cross(n, Vector3.up); b.AddRect(sub, new Vector3(cx, ya, cz) - n * f - r * f, r * (2f * f), Vector3.up * (yb - ya), new Vector2(0f, ya), n); }
            TopRect(FlueDeep, cx - f, cx + f, cz - f, cz + f, bottom);
        }

        // ---- 小物（今の住宅にある物のうち、商店・カフェの E でも残した、雨だれと花台だけ） ----

        static void Small(HouseSpec s, CornerC3.Mats c3, string prefab, string name)
        {
            var mats = new[] { c3.Part("streaks"), c3.wood, c3.Part("flowerbox") }; var b = new PixelMeshBuilder(3); b.SetUvScale(1, PixelAssetUtil.UvScaleFor(c3.wood));
            foreach (var o in s.openings.Where(o => o.kind == OpeningKind.Window))
            {
                var w = WallOf(s, o.wall); float y0 = Rect(s, o).y0; int h = o.floor == 0 ? 20 : 32;
                PropMesh.Decal(b, 0, w.P(o.center, y0 - s.sillThickness - (h * 0.5f + 1f) * Dot, 0.5f * Dot), w.right * (16 * Dot), Vector3.up * (h * Dot), w.normal);
                if (!((o.wall == WallSide.Front && o.floor == 0) || (o.wall == WallSide.Left && o.floor == 1))) continue; // 花台は、今の住宅と同じ窓
                Box(b, 1, w.P(o.center - 15 * Dot, y0, s.sillProjection - 7 * Dot), w.P(o.center + 15 * Dot, y0 + 8 * Dot, s.sillProjection - 1 * Dot));
                PropMesh.Decal(b, 2, w.P(o.center, y0 + 7 * Dot, s.sillProjection - 0.5f * Dot), w.right * (32 * Dot), Vector3.up * (14 * Dot), w.normal);
            }
            Sample4Window.SetChild(prefab, "小物", PixelAssetUtil.SaveMesh(b, $"{Sample4Shop.Folder}/{name}_Small_Mesh.asset"), mats);
        }

        // ---- 部品 ----

        /// <summary>部品の辞書の取り付けと点検（CafeSpec 用）に渡す、住宅の壁の大きさと窓の位置。軒の帯は無いので、「壁の部品は 軒どいの下の端より下」を、軒の帯の高さ 20（下の端 188）に置きかえる（雨水の高さも 188 になり、今ある Prefab がそのまま使える）。</summary>
        static CafeSpec AsCafe(HouseSpec s, V v)
        {
            var c = ScriptableObject.CreateInstance<CafeSpec>(); c.hideFlags = HideFlags.DontSave;
            c.width = s.width; c.depth = s.depth; c.floors = s.floors; c.floorHeight = s.floorHeight; c.foundationHeight = s.foundationHeight; c.foundationOutset = FoundP * Dot;
            c.corniceHeight = 20 * Dot; c.beltHeight = BeltH * Dot; c.beltProjection = BeltP * Dot; c.pilasterWidth = v.pilW * Dot; c.pilasterProjection = v.pilP * Dot; c.plinthHeight = PlinthH * Dot; c.plinthProjection = PlinthP * Dot;
            c.windowSize = s.windowSize; c.windowSillHeight = s.windowSillHeight; c.doorSize = s.doorSize; c.sillThickness = s.sillThickness; c.sillProjection = s.sillProjection; c.sillExtension = s.sillExtension;
            c.awnings = new List<CafeAwning>(); c.roofBoxes = new List<CafeRoofBox>();
            c.openings = s.openings.Select(o => new CafeOpening { kind = o.kind == OpeningKind.Door ? CafeOpeningKind.Door : CafeOpeningKind.Window, wall = o.wall, floor = o.floor, center = o.center }).ToList();
            return c;
        }

        /// <summary>
        /// 部品を付ける所（★。理由は why）。壁の s は、外から見た左の端から。間口 2・奥行き 2。表に玄関（左寄り）。左の側面は、台所を裏寄りに、庭を表寄りに置いたと考えた。
        /// 切妻なので、雨水は軒のある表と裏（商店・カフェは側面）。室外機は屋上がないので、地面に置く（配管のカバーが腰の石の帯に届く、壁から 37 の所）。
        /// </summary>
        public static List<BuildingParts.Place> Places(HouseSpec s)
        {
            var L = new List<BuildingParts.Place>();
            void W(string key, WallSide wall, float sAlong, float y, string why, string variant = "", float off = 0f) => L.Add(new BuildingParts.Place { key = key, wall = wall, s = sAlong, y = y, why = why, variant = variant, off = off });
            float vy = s.foundationHeight + 1 * Dot, lampY = s.foundationHeight + s.doorSize.y + 2.25f * Dot, pipe = s.width - 25 * Dot; // 雨水：角から 25（商店の決まり）
            int len = Mathf.RoundToInt((s.width + 2f * VergeOut * Dot) / Dot), x = Mathf.RoundToInt((pipe - s.width * 0.5f) / Dot); string gutter = $"L{len}X{x}";
            W("EaveGutter", WallSide.Front, s.width * 0.5f, GutterY * Dot, "表の軒", gutter, EaveOut * Dot);
            W("RainPipe", WallSide.Front, pipe, 0f, "表の軒どいの水を、玄関と反対の角で下ろす");
            W("Lamp", WallSide.Front, 0.5f, lampY, "玄関の上（ひさしがないので付ける）");
            W("FoundationVent", WallSide.Front, 1.5f, vy, "居間の窓の下");
            W("RoofUnit", WallSide.Left, 0.42f, 0f, "屋上がないので、台所の外の地面に置く", "", (PlinthP + BuildingParts.RoofUnitPipeRun + BuildingParts.RoofUnitHalfDepth) * Dot);
            W("Vent", WallSide.Left, 0.375f, 83 * Dot, "1階の台所の天井の近く（裏寄り）");
            W("FoundationVent", WallSide.Left, 1.0f, vy, "窓の下");
            W("Faucet", WallSide.Left, 1.62f, 0f, "庭の水まき（表寄り。勝手口がないため）");
            W("FoundationVent", WallSide.Right, 1.0f, vy, "窓の下");
            W("EaveGutter", WallSide.Back, s.width * 0.5f, GutterY * Dot, "裏の軒", gutter, EaveOut * Dot);
            W("RainPipe", WallSide.Back, pipe, 0f, "裏の軒どいの水を、裏の角で下ろす");
            W("Vent", WallSide.Back, 1.0f, 163 * Dot, "2階の便所（窓の間）", "Round");
            W("FoundationVent", WallSide.Back, 1.5f, vy, "床下の通気");
            return L;
        }

        // ---- 絵（1つの材料は、1個・1枚ごとに1色。継ぎ目の線は、いちばん暗い色×0.7） ----

        static Material Picture(Material src, string key, string file, Func<Color32[], int, int, Color32[]> paint, List<string> log)
        {
            var tex = src.GetTexture("_BaseMap") as Texture2D; var px = LookTestP4Builder.ReadPixels(tex);
            return Sample4ShopE.Save(key, file, src, paint(px, tex.width, tex.height), tex, log, $"元は {Sample4Shop.Colors(px)}色");
        }

        static readonly Color32 Joint = new Color32(255, 0, 255, 255);

        /// <summary>継ぎ目の列を印（Joint）で塗ってから、商店のレンガと同じ塗り分け（Sample4Shop.Blocks）に渡し、継ぎ目の縦の線も、横の線と同じ暗い色にする。</summary>
        static Color32[] Paint(Color32[] px, int w, int h, int course, Func<int, int[]> joints, int hiEvery, float hiMix)
        {
            var m = (Color32[])px.Clone(); var row = new bool[h]; for (int y = 0; y < h; y++) row[y] = y % course == 0;
            for (int c = 0; c < h / course; c++) foreach (int x in joints(c)) for (int y = 1; y < course; y++) m[(c * course + y) * w + x] = Joint;
            var o = Sample4Shop.Blocks(m, w, h, row, p => p.r == 255 && p.g == 0 && p.b == 255, 4, hiEvery, hiMix, 0f, true);
            var line = o[0]; // 横の継ぎ目の行の色（いちばん暗い色×0.7）
            for (int i = 0; i < o.Length; i++) if (o[i].r == 255 && o[i].g == 0 && o[i].b == 255) o[i] = line;
            return o;
        }

        /// <summary>板張り（128×128。板の幅 8、継ぎ目は各段の下の1列）：縦の継ぎ目の位置は元の絵から読む（明るい列のとなりの暗い列）。1段に1本しかないので、もう1本を足し、板1枚を 48〜80ドットにする。灰色の板がある段は、絵の端で色が変わるので、そこを2本目にする。上の明るい列は 3枚に1枚・半分（レンガと同じ）。</summary>
        static Color32[] Planks(Color32[] px, int w, int h) => Paint(px, w, h, 8, c =>
        {
            var m = new float[w]; var hue = new float[w];
            for (int x = 0; x < w; x++) for (int y = 1; y < 8; y++) { var p = px[(c * 8 + y) * w + x]; m[x] += Sample4Shop.Lum(p); hue[x] += p.r - p.b; }
            int j = Enumerable.Range(1, w - 1).OrderByDescending(x => m[x - 1] - m[x]).First();
            bool gray = Mathf.Abs(hue.Take(j).DefaultIfEmpty().Average() - hue.Skip(j + 1).DefaultIfEmpty().Average()) > 100f;
            return new[] { j, gray ? 0 : (j + 48 + 16 * (c * 5 % 3)) % w };
        }, 3, 0.5f);

        /// <summary>屋根の瓦（256×256。1段 16、1枚 32。半枚ずつずらす）：1枚1色 4段。明るい列は付けない（瓦の端は、形の段と縁の線で出るため）。</summary>
        static Color32[] Slates(Color32[] px, int w, int h) => Paint(px, w, h, 16, c =>
        {
            float D(int off) { float s = 0f; for (int x = off; x < w; x += 32) for (int y = 2; y < 14; y++) s += Sample4Shop.Lum(px[(c * 16 + y) * w + x]); return s; }
            int o = D(0) < D(16) ? 0 : 16; return Enumerable.Range(0, w / 32).Select(k => k * 32 + o).ToArray();
        }, int.MaxValue, 1f);

        /// <summary>玄関の扉（32×64）：枠・欄間のガラス・木の部分・金物を先に分け、それぞれを元の絵の位置に、元の絵の色で引き直す（カフェの扉と同じ考え方）。</summary>
        static Color32[] DoorPic(Color32[] src, int w, int h)
        {
            Color32 C(uint v) => new Color32((byte)(v >> 16), (byte)(v >> 8), (byte)v, 255);
            Color32 cream = C(0xF2DEB9), L = C(0xA6704E), M = C(0x714026), D = C(0x5E3723), K = C(0x342217), brass = C(0xA2752E), gold = C(0xD7A44D), iron = C(0x2B2826), gl = C(0x8BABBF), gd = C(0x5C7387);
            var px = new Color32[w * h]; void Rect(int x0, int y0, int x1, int y1, Color32 c) { for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) px[(h - 1 - y) * w + x] = c; }
            Rect(0, 0, 31, 63, cream); Rect(1, 1, 30, 62, K); Rect(2, 2, 29, 7, gd);                                        // 枠、欄間のガラス
            for (int y = 2; y <= 7; y++) { Rect(2 + 0, y, 11 - y, y, gl); Rect(20 - y, y, 25 - y, y, gl); }                  // 空の映り込み（斜めの帯2本。元の絵と同じ向き）
            Rect(2, 9, 29, 58, M); Rect(2, 9, 29, 9, L);                                                                   // 扉の板（上の縁は明るい線）
            foreach (var (x0, y0, x1, y1) in new[] { (5, 11, 14, 30), (17, 11, 27, 30), (5, 38, 14, 56), (17, 38, 27, 56) }) // はめ板：上と左は暗い線、下と右は明るい線、中は1色
            { Rect(x0, y0, x1, y1, D); Rect(x0, y0, x1, y0, K); Rect(x0, y0, x0, y1, K); Rect(x0 + 1, y1, x1, y1, L); Rect(x1, y0 + 1, x1, y1, L); }
            Rect(10, 33, 21, 35, brass); Rect(10, 33, 21, 33, gold); Rect(28, 31, 29, 33, gold); Rect(28, 34, 29, 34, K);       // 郵便の口、取っ手
            Rect(1, 13, 3, 17, iron); Rect(1, 43, 3, 47, iron); Rect(2, 60, 29, 62, brass); Rect(2, 60, 29, 60, gold);          // 蝶番、足元の金の板
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { float f = y >= h - 2 ? 0.72f : x == 0 || x == w - 1 ? 0.86f : 1f; if (f < 1f) px[y * w + x] = Sample4Shop.Mul(px[y * w + x], f); } // くぼみの暗さ（商店と同じ）
            return px;
        }
    }
}
