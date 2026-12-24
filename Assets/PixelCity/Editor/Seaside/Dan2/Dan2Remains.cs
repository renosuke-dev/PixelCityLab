using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using PixelCity.Behavior;
using PixelCity.LookTest;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-22（指示：段2の感想の残りの直し）：⑤ 空き地の柵・「売地」の板・郵便受けを道の外へ、② 料金所を道の縁へ、⑥ 灯台を道からずらす、⑦ 見る位置を足す。
    /// - 位置の決め方は、ここと Dan2Place.Sites・SeasideCompact（道）の1か所ずつ。町を作り直す処理（SeasideBuilder）と、今のシーンに当てる処理（メニュー）が、同じ関数を使う。
    /// - 地形（台）は動かさない。料金所は、坂の上なので、C# で作る石の台（上は敷石）に載せる。
    /// </summary>
    public static class Dan2Remains
    {
        const float U = 0.25f; // 1m（マス）

        // ================= ⑤ 空き地の区画と柵 =================
        /// <summary>★道の帯（車道＋歩道）の外の線と、柵の線の間（マス。0.15＝0.6m。決まり「道の端と柵の間 0.5m 以上」＋柱の半分）。</summary>
        public const float LotRoadGap = 0.15f;
        /// <summary>道に面さない側の、区画の縁と柵の線の間（前と同じ 0.3マス）。</summary>
        const float LotInset = 0.3f;
        /// <summary>道の側の、まん中の入口（柵を空ける幅。前と同じ 2マス＝8m）。</summary>
        const float LotGate = 2.0f;

        /// <summary>空き地の柵の線（区画の向きの座標。u＝ax、v＝az。中心 c から）と、縮めた区画の大きさ（マス）。道の側＝v0（−az）。</summary>
        public sealed class LotShape
        {
            public string id; public Vector2 c, ax, az; public float u0, u1, v0, v1; public float w, d; public bool cutU0, cutU1, cutV0, cutV1; public float w0, d0;
            public Vector2 P(float u, float v) => c + ax * u + az * v;
        }
        static List<LotShape> lots; static SeasideLayout lotsOf;
        /// <summary>今の区画の柵の線の四角の中で、縁のどこも道の帯から LotRoadGap 以上離れる、いちばん広い四角（0.05マスおき）。</summary>
        public static List<LotShape> LotShapes()
        {
            if (lots != null && lotsOf == SeasidePlan.L) return lots;
            var res = new List<LotShape>(); const float g = 0.05f;
            foreach (var lot in SeasidePlan.L.Lots)
            {
                float r = (float)lot.rotDeg * Mathf.Deg2Rad; var ax = new Vector2(Mathf.Cos(r), Mathf.Sin(r)); var az = new Vector2(-ax.y, ax.x); var c = SeasidePlan.V(lot.center);
                var acc = (SeasidePlan.V(lot.access) - c).normalized; if (Vector2.Dot(az, acc) > 0) { ax = -ax; az = -az; } // 道の側を −az にそろえる
                int nu = Mathf.RoundToInt(((float)lot.sx - 2 * LotInset) / g), nv = Mathf.RoundToInt(((float)lot.sz - 2 * LotInset) / g); float hu = nu * g * 0.5f, hv = nv * g * 0.5f;
                var sum = new int[nu + 2, nv + 2]; // 道に近すぎる点の数の、累積
                for (int i = 0; i <= nu; i++) for (int j = 0; j <= nv; j++)
                    {
                        var q = c + ax * (-hu + i * g) + az * (-hv + j * g); int bad = SeasidePlan.RoadDist(q.x, q.y) < LotRoadGap ? 1 : 0;
                        sum[i + 1, j + 1] = bad + sum[i, j + 1] + sum[i + 1, j] - sum[i, j];
                    }
                int lim = Mathf.RoundToInt(2.4f / g); float best = 0; (int, int, int, int) b = (0, nu, 0, nv); // 1辺を縮めるのは 2.4マスまで（数の上限）
                for (int a = 0; a <= lim; a++) for (int e = nu; e >= nu - lim; e--) for (int p = 0; p <= lim; p++)
                        {
                            int f = nv; // 奥の側は縮めない
                            if (sum[e + 1, f + 1] - sum[a, f + 1] - sum[e + 1, p] + sum[a, p] > 0) continue;
                            float area = (e - a) * (f - p); if (area > best) { best = area; b = (a, e, p, f); }
                        }
                var s = new LotShape { id = lot.id, c = c, ax = ax, az = az, u0 = -hu + b.Item1 * g, u1 = -hu + b.Item2 * g, v0 = -hv + b.Item3 * g, v1 = -hv + b.Item4 * g, w0 = (float)lot.sx, d0 = (float)lot.sz };
                s.cutU0 = b.Item1 > 0; s.cutU1 = b.Item2 < nu; s.cutV0 = b.Item3 > 0; s.cutV1 = false;
                // 縮めた側の区画の縁は、道の帯の外の線（柵の線の LotRoadGap 外）
                s.w = s.u1 - s.u0 + (s.cutU0 ? LotRoadGap : LotInset) + (s.cutU1 ? LotRoadGap : LotInset); s.d = s.v1 - s.v0 + (s.cutV0 ? LotRoadGap : LotInset) + LotInset;
                res.Add(s);
            }
            lots = res; lotsOf = SeasidePlan.L; return res;
        }

        static GameObject Pf(string n) => AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/{n}.prefab");

        /// <summary>空き地の柵を置く（部品の実際の長さで並べ、角の柱を閉じる。競技場の柵と同じ並べ方。道の側のまん中は入口）。</summary>
        public static string LotFences(Transform parent)
        {
            int n = 0; var notes = new List<string>();
            foreach (var s in LotShapes())
            {
                var k = new[] { s.P(s.u0, s.v0), s.P(s.u1, s.v0), s.P(s.u1, s.v1), s.P(s.u0, s.v1) };
                for (int e = 0; e < 4; e++)
                {
                    var a = k[e]; var d = k[(e + 1) % 4] - a; float L = d.magnitude; d /= L; var left = new Vector2(-d.y, d.x);
                    var spans = e == 0 ? new[] { (0f, (L - LotGate) * 0.5f), ((L + LotGate) * 0.5f, L) } : new[] { (0f, L) };
                    foreach (var (s0, s1) in spans)
                    {
                        if (s1 - s0 < 0.5f) continue; var (n2, n1, n075, scale) = SeasideCompact.FillFence(s1 - s0); float x = s0; bool first = s0 == 0f;
                        foreach (float pl in Enumerable.Repeat(2f, n2).Concat(Enumerable.Repeat(1f, n1)).Concat(Enumerable.Repeat(0.75f, n075)))
                        {
                            float len = pl * (float)scale; var p0 = a + d * x + (first ? (d + left) * (float)SeasideCompact.CornerShift : Vector2.zero); var p1 = a + d * (x + len);
                            float y = 0; for (int i = 0; i <= 4; i++) { var q = Vector2.Lerp(p0, p1, i / 4f); y += SeasideGround.TerrainY(q.x, q.y) / 5f; }
                            var go = (GameObject)PrefabUtility.InstantiatePrefab(Pf(pl == 2f ? "Fence01_200_C3" : pl == 1f ? "Fence01_100_C3" : "Fence01_075_C3"), parent); go.name = $"増設の候補 {s.id} の柵";
                            go.transform.SetPositionAndRotation(new Vector3(p0.x, y, p0.y), Quaternion.Euler(0, Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg - 90f, 0)); go.transform.localScale = new Vector3((float)scale, 1f, 1f);
                            x += len; first = false; n++;
                        }
                    }
                }
                notes.Add($"{s.id} {s.w0 * 4:F1}×{s.d0 * 4:F1}m → {s.w * 4:F1}×{s.d * 4:F1}m");
            }
            return $"増設の候補の柵 {n}（区画：{string.Join("、", notes)}）";
        }

        /// <summary>「売地」の板の位置と向き：入口の端の近く、柵の線の 0.3マス内。表は道の側。</summary>
        public static (Vector2 p, float yaw) LotBoard(string id) { var s = LotShapes().First(l => l.id == id); return (s.P((s.u0 + s.u1) * 0.5f + LotGate * 0.5f - 0.25f, s.v0 + 0.3f), Mathf.Atan2(s.az.x, s.az.y) * Mathf.Rad2Deg); }

        /// <summary>郵便受け：道の帯の外の線まで 0.09マス（36cm）より近いときだけ、家の側（back の向き）へ下げる。</summary>
        public static Vector2 MailboxPos(Vector2 p, Vector2 back) { for (int i = 0; i < 40 && SeasidePlan.RoadDist(p.x, p.y) < 0.09f; i++) p += back * 0.02f; return p; }

        // ================= ② 料金所 =================
        /// <summary>★料金所の置き方（登山口への道の終わりの手前）：バーの線の所の道の中心 p、進む向き d（駐車場へ）、右 r。右（東）＝入る車の運転席（右ハンドル）の側。</summary>
        public static (Vector2 p, Vector2 d, Vector2 r) TollFrame
        {
            get
            {
                int k = SeasidePlan.Shape.roads.FindIndex(x => x.name == "登山口への道"); var poly = SeasidePlan.B.polys[k]; float s = poly.Length - 1.95f;
                var d = (poly.At(s + 0.9f) - poly.At(s - 1.3f)).normalized; return (poly.At(s), d, new Vector2(d.y, -d.x));
            }
        }
        // 2026-12-22（その2）：本人「車に乗りながら、お金を渡すので、もう少し道路側に」。★直し方はア：料金所の所だけ、道の縁の帯（幅 1.25m）の上に、縁石で囲んだ石の島を、車道の縁まで出して、小屋と遮断機の柱を載せる。
        // 島の面は、道の坂に沿わせる（道の縁の帯の 5cm 上）。小屋の下だけ、水平の石の台。
        /// <summary>小屋の中心の、バーからの距離（マス。手前が負。★止まれの線に止まった車の運転席の横）と、料金を受け取る台の先から車道の縁まで（0.12＝48cm。0.10 では、道が曲がるので、屋根の角が車道の上へ 3cm 出た）、台の先の、小屋の中心からの出っぱり。</summary>
        const float BoothAlong = -1.0f, BoothGap = 0.12f; public const float TrayOut = 0.32f;
        const float IslA0 = -1.6f, IslA1 = 0.12f, IslIn = 0.004f, IslOut = 1.0f, IslLift = 0.0145f, PostGap = 0.15f, StopAlong = -0.42f, StopShift = 0.12f, FeeAlong = -1.95f, FeeSide = 1.4f;
        /// <summary>バーの縞の数（1本 0.1マス＝40cm。縞の間隔は変えない）：島の上の柱から、車道の向こうの縁の先（約 20cm）まで。柱を寄せたので 17 → 14（6.8m → 5.6m）。</summary>
        public const int BarStripes = 14;
        static ShapePoly TollPoly => SeasidePlan.B.polys[SeasidePlan.Shape.roads.FindIndex(x => x.name == "登山口への道")];
        public static float TollHalf => SeasidePlan.Shape.roads.First(x => x.name == "登山口への道").HalfLane;
        static float TollS => TollPoly.Length - 1.95f;
        /// <summary>道に沿った点：バーから a 手前・先、道の中心から右へ off。</summary>
        static Vector2 TP(float a, float off) { var q = TollPoly; float s = TollS + a; return q.At(s) - ShapePoly.Left(q.Dir(s)) * off; }
        static float IslY(Vector2 q) => SeasidePlan.Hr(q.x, q.y) + IslLift;
        /// <summary>小屋の原点（形の中心）。表（−z）が車道を向く。</summary>
        public static Vector2 BoothO => TP(BoothAlong, TollHalf + BoothGap + TrayOut);
        public static Vector2 TollFront { get { var q = TollPoly; return ShapePoly.Left(q.Dir(TollS + BoothAlong)); } }
        static Vector2 BoothAlongDir => new Vector2(TollFront.y, -TollFront.x);
        public static Vector2 TollC
        {
            get
            {
                var lf = StandardTownBuilder.LocalFootprint(Pf("Sea2_TollBooth"), 0f); var q = Quaternion.LookRotation(new Vector3(-TollFront.x, 0, -TollFront.y)); var w = q * new Vector3(lf.center.x, 0, lf.center.y); return BoothO + new Vector2(w.x, w.z); // 置く関数は、建物の範囲の中心で置く
            }
        }
        public static Vector2 TollAccess => TP(BoothAlong, 0f);
        /// <summary>小屋の下の石の台の上の高さ：台の範囲の島の面の、いちばん高い所。</summary>
        public static float PlateY { get { float y = -99; var o = BoothO; var u = BoothAlongDir; var v = -TollFront; foreach (float a in new[] { -PlU, PlU }) foreach (float b in new[] { -PlF, PlB }) y = Mathf.Max(y, IslY(o + u * a + v * b)); return y + 0.002f; } }
        const float PlU = 0.36f, PlF = 0.29f, PlB = 0.42f;
        static bool OnBase(Vector2 q, float m = 0) { var w = q - BoothO; float a = Vector2.Dot(w, BoothAlongDir), b = Vector2.Dot(w, -TollFront); return Mathf.Abs(a) < PlU + m && b > -PlF - m && b < PlB + m; }
        /// <summary>島の範囲（小屋の足元の点検・草・小物が使う）。</summary>
        public static bool OnPlate(Vector2 q, float m = 0) { var py = TollPoly; float s = SeasidePlan.Project(py, q), off = -Vector2.Dot(q - py.At(s), ShapePoly.Left(py.Dir(s))); float a = s - TollS; return a > IslA0 - m && a < IslA1 + m && off > TollHalf - m && off < TollHalf + IslOut + m; }
        /// <summary>車道の面の中か（縁の帯は含まない）。</summary>
        public static bool InCarriage(Vector2 q) { for (int k = 0; k < SeasidePlan.B.polys.Count; k++) { var py = SeasidePlan.B.polys[k]; float s = SeasidePlan.Project(py, q); if (s > 0 && s < py.Length && (py.At(s) - q).magnitude < SeasidePlan.Shape.roads[k].HalfLane) return true; } return false; }
        const string PlateName = "料金所の石の台", StopName = "白線（止まれの線・料金所）", PostName = "遮断機の柱", ArmName = "遮断機の棒（段4で動かす）", FeeName = "料金の板";

        /// <summary>料金所のまわり（石の島と台・遮断機・料金の板・止まれの線）。小屋は SeasidePlan.Buildings。</summary>
        public static string TollProps(Transform parent, Dan2Buildings.M m)
        {
            var (p, d, r) = TollFrame; float top = PlateY, h = TollHalf; float yawD = Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg; Material Mt(string n) => AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/{n}.mat");
            // 石の島：縁石（幅 0.0625）で囲み、中は敷石。面は道の坂に沿う。側面は、車道の面・まわりの地面より下まで
            var kp = new Dan2Kit(Mt("M_C3_Curb"), Mt("M_C3_Paving"), m.c3.stone); const float C = 0.0625f; const int N = 22; var offs = new[] { h + IslIn, h + IslIn + C, h + IslOut * 0.5f, h + IslOut - C, h + IslOut };
            var al = new List<float> { IslA0, IslA0 + C }; for (int i = 1; i < N; i++) al.Add(Mathf.Lerp(IslA0 + C, IslA1 - C, i / (float)N)); al.Add(IslA1 - C); al.Add(IslA1);
            Vector3 Q(float a, float o, float dy = 0) { var q = TP(a, o); return new Vector3(q.x, IslY(q) + dy, q.y); } const float deep = 0.09f;
            for (int i = 0; i + 1 < al.Count; i++)
            {
                float a = al[i], b = al[i + 1]; bool end = i == 0 || i == al.Count - 2;
                for (int j = 0; j + 1 < offs.Length; j++)
                {
                    bool curb = end || j == 0 || j == offs.Length - 2; var v0 = Q(a, offs[j]); var v1 = Q(b, offs[j]); var v2 = Q(b, offs[j + 1]); var v3 = Q(a, offs[j + 1]); Vector2 W(Vector3 v) => new Vector2(v.x, v.z);
                    if (!curb) kp.b.AddQuadFacing(1, v0, v1, v2, v3, W(v0), W(v1), W(v2), W(v3), Vector3.up);
                    else if (end) kp.b.AddQuadFacing(0, v0, v1, v2, v3, new Vector2(offs[j], 0), new Vector2(offs[j], b - a), new Vector2(offs[j + 1], b - a), new Vector2(offs[j + 1], 0), Vector3.up);
                    else kp.b.AddQuadFacing(0, v0, v1, v2, v3, new Vector2(a, 0), new Vector2(b, 0), new Vector2(b, C), new Vector2(a, C), Vector3.up);
                }
                foreach (float o in new[] { offs[0], offs[4] }) { var mid = TP((a + b) * 0.5f, 1f) - TP((a + b) * 0.5f, 0f); var nn = new Vector3(mid.x, 0, mid.y) * (o == offs[0] ? -1 : 1); kp.b.AddQuadFacing(0, Q(a, o, -deep), Q(b, o, -deep), Q(b, o), Q(a, o), new Vector2(a, -deep), new Vector2(b, -deep), new Vector2(b, 0), new Vector2(a, 0), nn); }
            }
            foreach (float a in new[] { IslA0, IslA1 }) for (int j = 0; j + 1 < offs.Length; j++) { var t = TP(a + 0.05f, h) - TP(a - 0.05f, h); kp.b.AddQuadFacing(0, Q(a, offs[j], -deep), Q(a, offs[j + 1], -deep), Q(a, offs[j + 1]), Q(a, offs[j]), new Vector2(offs[j], -deep), new Vector2(offs[j + 1], -deep), new Vector2(offs[j + 1], 0), new Vector2(offs[j], 0), new Vector3(t.x, 0, t.y).normalized * (a == IslA0 ? -1 : 1)); }
            // 小屋の下の、水平の石の台（坂の下の側で、約 20cm 見える）
            var o3 = BoothO; float low = 99; foreach (float a in new[] { -PlU, PlU }) low = Mathf.Min(low, IslY(o3 + BoothAlongDir * a)); kp.b.SetTransform(Matrix4x4.TRS(new Vector3(o3.x, 0, o3.y), Quaternion.LookRotation(new Vector3(-TollFront.x, 0, -TollFront.y)), Vector3.one));
            kp.Box(2, new Vector3(-PlU, low - 0.03f, -PlF), new Vector3(PlU, top, PlB)); kp.b.SetTransform(null);
            Dan2Place.Save(parent, kp, PlateName, $"{SeasideBuilder.Folder}/Dan2_TollPlate_Mesh.asset");
            // 遮断機：柱は島の上（車道の縁から柱の面まで 40cm）、バーは道と直角に、西へ
            Transform Put(string pf, string label, Vector2 q, float y, float yaw) { var g = (GameObject)PrefabUtility.InstantiatePrefab(Pf(pf), parent); g.name = label; g.transform.SetPositionAndRotation(new Vector3(q.x, y, q.y), Quaternion.Euler(0, yaw, 0)); return g.transform; }
            var post = TP(0, h + PostGap); float py = IslY(post) - 0.004f; Put("Sea2_BarrierPost", PostName, post, py, yawD); Put("Sea2_BarrierArm", ArmName, post, py, Mathf.Atan2(r.y, -r.x) * Mathf.Rad2Deg); // 棒は +x へのびる形。+x を −r（西）へ
            var fee = FeeP; Put("Sea2_FeeBoard", FeeName, fee, SeasideGround.TerrainY(fee.x, fee.y), yawD); // 表（−z）が、来る車を向く。★小屋の手前・道から離れた側（運転席から見て、小屋の窓の右に写る）
            // 止まれの線（前と同じ長さ 3.6m・幅）。★小屋の側へ 48cm 寄せた。道の面に沿って 10に分ける
            var k = new Dan2Kit(Mt("M_RoadPaint") ?? m.white); var rr = p + d * StopAlong + r * StopShift;
            for (int i = 0; i < 10; i++) { var a = rr + r * (-0.45f + 0.09f * i); var b = rr + r * (-0.45f + 0.09f * (i + 1)); var mid = (a + b) * 0.5f; k.Strip(0, a, b, 0.09f, SeasidePlan.Hr(mid.x, mid.y) + SeasideGround.RoadY + 0.004f); }
            Dan2Place.Save(parent, k, StopName, $"{SeasideBuilder.Folder}/Dan2_StopLine_Mesh.asset", false);
            return $"料金所：道の右（東）の縁の石の島の上、台の先から車道の縁まで {BoothGap * 4:F2}m、バー {BarStripes * 0.4f:F1}m";
        }
        /// <summary>坂の上の小物：近く（±0.5マス、外向きに 0.5マスまで、向き 0・90度）の候補から、足元の 5点の地面の高さのずれが、いちばん小さい所へ置く。</summary>
        static void SettleProp(Transform t)
        {
            var src = PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject); var he = AirPropsPlace.HalfExtents(src != null ? src.name : t.name); var p0 = t.position; var r0 = t.rotation; float best = 99; var bp = p0; var br = r0; var o = new Vector3(-TollFront.x, 0, -TollFront.y); var u = new Vector3(BoothAlongDir.x, 0, BoothAlongDir.y);
            for (int k = 0; k < 2; k++) for (int i = -5; i <= 5; i++) for (int j = 0; j <= 5; j++)
            {
                var q = p0 + u * (i * 0.1f) + o * (j * 0.1f); var rot = Quaternion.Euler(0, k * 90, 0) * r0; q.y = SeasideGround.TerrainY(q.x, q.z); float worst = 0; bool bad = false;
                foreach (var c in new[] { new Vector3(he.x, 0, he.z), new Vector3(-he.x, 0, he.z), new Vector3(he.x, 0, -he.z), new Vector3(-he.x, 0, -he.z) }) { var w = q + rot * (c * 0.9f); if (OnPlate(new Vector2(w.x, w.z), 0.03f)) bad = true; worst = Mathf.Max(worst, Mathf.Abs(SeasideGround.TerrainY(w.x, w.z) - q.y)); }
                float cost = worst + 0.002f * (Mathf.Abs(i) + j); if (!bad && cost < best) { best = cost; bp = q; br = rot; }
            }
            t.SetPositionAndRotation(bp, br);
        }
        static Vector2 FeeP => TP(FeeAlong, FeeSide);
        /// <summary>★駐車場の南の車止め 6つ（0.75マスおき）。いちばん西が道の縁石にかかっていたので、列ごと東へ 0.45マス（1.8m）。</summary>
        /// <summary>車止めの数（登山口の駐車場の区画 1つに 1つ）。</summary>
        public const int WheelStops = 10;
        /// <summary>車止め：2026-12-24 に、南の縁から、区画の頭（北の縁の側）へ。前の車輪のすぐ前（車・バンの車輪の前の端 +0.425 と、低い前の下の面 0.039 の間に、高さ 0.035 で入る）。</summary>
        public static Vector2 WheelStop(int i) { var s = SeasidePlan.L.SiteOf("S11"); const float sw = 0.625f; return SeasidePlan.V(s.pos) + new Vector2((i + 0.5f - WheelStops * 0.5f) * sw, (float)s.sz * 0.5f - 0.265f); }

        // ================= ⑦ 見る位置 =================
        /// <summary>★斜め上のそろった組：俯角 30°、画角 30°、距離 30マス（120m）。向きは 45°の倍数。</summary>
        public const float ObPitch = 30f, ObFov = 30f, ObDist = 30f;
        public const string ObPrefix = "（N）斜め上 30°：";
        public static readonly (string name, Vector2 f, float yaw)[] Oblique =
        {
            ("広場", new Vector2(76.5f, 68.5f), 45f), ("商店の前の通り", new Vector2(66f, 67f), 315f), ("西岸の住宅", new Vector2(63f, 83.5f), 45f),
            ("東岸の住宅", new Vector2(118f, 54f), 315f), ("灯台と河口", new Vector2(52f, 20f), 45f), ("競技場", new Vector2(26.5f, 61f), 135f),
        };
        public static LookView ObView(int i) { var (n, f, yaw) = Oblique[i]; return new LookView { name = ObPrefix + n, focus = new Vector3(f.x, SeasidePlan.Hg(f.x, f.y) + 0.3f, f.y), yaw = yaw, pitch = ObPitch, distance = ObDist, fov = ObFov }; }

        /// <summary>★人の目線の 4か所（目の高さ 1.5m。歩道か人の道の上）。</summary>
        public static List<PersonEyeViews.Point> EyePoints()
        {
            var L = SeasidePlan.L; var res = new List<PersonEyeViews.Point>();
            void Add(string n, Vector2 p, float yaw, float pitch) => res.Add(new PersonEyeViews.Point { name = n, eye = new Vector3(p.x, SeasidePersonEye.WalkY(p) + SeasidePersonEye.Eye, p.y), yaw = yaw, pitch = pitch });
            Add("商店の前（広場の道から、花屋とカフェを見る）", new Vector2(76.0f, 67.35f), 270f, 0f);
            Add("西岸の住宅の中の道（歩道）", SideWalk("西岸の生活道路（J1〜J5）", new Vector2(54.5f, 83.8f), out var d), Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg, 1f);
            Add("共同畑（東の農道から）", new Vector2(138.8f, 50.0f), 250f, 4f);
            Add("灯台の足もと（海の側の道から）", new Vector2(48.6f, 18.0f), 36f, -14f);
            return res;
        }
        static Vector2 SideWalk(string road, Vector2 near, out Vector2 dir) { int k = SeasidePlan.Shape.roads.FindIndex(r => r.name == road); var poly = SeasidePlan.B.polys[k]; float s = SeasidePlan.Project(poly, near); dir = poly.Dir(s); return poly.At(s) + ShapePoly.Left(dir) * (SeasidePlan.Shape.roads[k].HalfLane + 0.35f); }

        /// <summary>見る位置を足す：N の終わりに斜め上 6、I の終わりに人の目線 4。もう足してあれば、同じ場所で入れ替える。今ある位置の番号と中身は変えない。</summary>
        public static string AddViews()
        {
            var v = Object.FindFirstObjectByType<NewTownViews>(); if (v == null) return "位置の切り替え：なし"; var list = v.views.ToList();
            for (int i = 0; i < Oblique.Length; i++) { var w = ObView(i); int at = list.FindIndex(x => x.name == w.name); if (at >= 0) list[at] = w; else list.Add(w); }
            v.views = list.ToArray(); Array.Resize(ref v.targets, v.views.Length); var dd = v.defaultDof.Take(v.views.Length).ToList(); while (dd.Count < v.views.Length) dd.Add(PersonDof.なし); v.defaultDof = dd.ToArray(); EditorUtility.SetDirty(v);
            var pe = Object.FindFirstObjectByType<PersonEyeViews>(); int pn = 0;
            if (pe != null) { var pts = pe.points.Take(Array.FindIndex(pe.points, x => x.name.StartsWith("競技場")) + 1).Concat(EyePoints()).ToList(); // 競技場（10）のあとが、足した 4か所
                pe.points = pts.ToArray(); pn = pts.Count; EditorUtility.SetDirty(pe); }
            return $"見る位置：N {v.views.Length}（斜め上 {Oblique.Length}）、I {pn}（人の目線 4）";
        }

        // ================= 点検 =================
        /// <summary>形の三角形を約 24cm（0.06マス）おきの点にする（その9 と同じ細かさ）。</summary>
        static IEnumerable<Vector3> Points(Transform t)
        {
            foreach (var mf in t.GetComponentsInChildren<MeshFilter>())
            {
                if (mf.sharedMesh == null || mf.name.Contains("光の輪")) continue; var vs = mf.sharedMesh.vertices; var ix = mf.sharedMesh.triangles; for (int i = 0; i < vs.Length; i++) vs[i] = mf.transform.TransformPoint(vs[i]);
                for (int i = 0; i < ix.Length; i += 3)
                {
                    Vector3 a = vs[ix[i]], b = vs[ix[i + 1]], c = vs[ix[i + 2]]; int n = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max((a - b).magnitude, Mathf.Max((b - c).magnitude, (c - a).magnitude)) / 0.06f), 1, 60);
                    for (int p = 0; p <= n; p++) for (int q = 0; q <= n - p; q++) yield return a + (b - a) * ((float)p / n) + (c - a) * ((float)q / n);
                }
            }
        }
        /// <summary>人の道の帯（端は平ら）の中へ入っている深さ（マス。0 以下なら外）。</summary>
        public static float InPath(Vector2 q, out string id)
        {
            float best = -99; id = "";
            foreach (var p in SeasidePlan.L.Paths.Where(SeasideLayout.Stage1Path))
                for (int i = 1; i < p.pts.Count; i++)
                {
                    var a = SeasidePlan.V(p.pts[i - 1]); var ab = SeasidePlan.V(p.pts[i]) - a; float L = ab.magnitude; if (L < 1e-5f) continue; ab /= L; float t = Vector2.Dot(q - a, ab); if (t < 0 || t > L) continue;
                    float dep = (float)p.width * 0.5f - Mathf.Abs(ab.x * (q.y - a.y) - ab.y * (q.x - a.x)); dep = Mathf.Min(dep, i == 1 ? t : 99, i == p.pts.Count - 1 ? L - t : 99); if (dep > best) { best = dep; id = p.id; }
                }
            return best;
        }
        public static void Rows(UnityEngine.SceneManagement.Scene scene, List<(string name, int n, string note)> rows, List<Collider> roads)
        {
            var all = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>()).ToList();
            var items = all.Where(t => t.name.StartsWith("増設の候補") && t.name.EndsWith("の柵") || t.name.StartsWith("売地の板") || t.name == "郵便受け").ToList(); var bad = new List<string>();
            foreach (var t in items)
                if (Points(t).Any(w => roads.Any(c => c.bounds.Contains(new Vector3(w.x, c.bounds.center.y, w.z)) && c.Raycast(new Ray(new Vector3(w.x, 60f, w.z), Vector3.down), out var h, 140f) && w.y > h.point.y + 0.01f))) bad.Add($"{t.name}({t.position.x:F1} {t.position.z:F1})");
            rows.Add(("空き地の柵・板・郵便受けが、車道・歩道の上にある", bad.Count, $"数えた物 {items.Count}（柵 {items.Count(t => t.name.EndsWith("の柵"))}・板 {items.Count(t => t.name.StartsWith("売地"))}・郵便受け {items.Count(t => t.name == "郵便受け")}）、道の形 {roads.Count} " + string.Join(" ", bad.Take(6))));
            var lh = all.Where(t => t.parent != null && (t.parent.name == "建物" || t.parent.name == SeasideKitBlock.RootName) && t.name.StartsWith("灯台")).ToList(); int on = 0; var note = new List<string>();
            foreach (var t in lh)
            {
                float dep = -99; string id = ""; foreach (var w in Points(t)) { if (w.y > t.position.y + 0.5f) continue; float dd = InPath(new Vector2(w.x, w.z), out var i2); if (dd > dep) { dep = dd; id = i2; } }
                if (dep > 0.0025f) on++; note.Add($"{t.name}：{(dep > 0.0025f ? $"{id} に {dep * 4:F2}m かかる" : "かからない")}"); // 1cm まで（道の端が土台に接する所）
            }
            rows.Add(("灯台・付属の建物が、人の道の上にある", on + (lh.Count == 2 ? 0 : 1), string.Join("、", note)));
        }

        // ================= 今のシーンに当てる =================
        static (UnityEngine.SceneManagement.Scene scene, Transform root, Transform top, List<Transform> all) Open()
        {
            SeasideCompact.On = true; SeasidePlan.Prepare(); SeaTownBuilder.InitMaterials(); SeasideGround.BuildField(); SeasideBridges.Prepare();
            var scene = EditorSceneManager.GetActiveScene(); if (scene.path != SeasideBuilder.ScenePath) scene = EditorSceneManager.OpenScene(SeasideBuilder.ScenePath, OpenSceneMode.Single);
            var root = scene.GetRootGameObjects().First(g => g.name == SeasideBuilder.Root).transform; var top = root.Find("段2の設備（2026-12-11）");
            return (scene, root, top, scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToList());
        }
        static void SaveAll(UnityEngine.SceneManagement.Scene s) { EditorSceneManager.MarkSceneDirty(s); EditorSceneManager.SaveScene(s); AssetDatabase.SaveAssets(); }
        /// <summary>草の板を、ある範囲だけ抜く。</summary>
        internal static int CutGrass(UnityEngine.SceneManagement.Scene scene, Func<Vector2, bool> hit)
        {
            var g = scene.GetRootGameObjects().FirstOrDefault(x => x.name == SeasideGrass.RootName); if (g == null) return 0; int n = 0;
            foreach (var pb in g.GetComponentsInChildren<PixelBillboards>(true)) { int n0 = pb.cards.Count; var keep = pb.cards.Where(c => { var w = pb.transform.TransformPoint(c.position); return !hit(new Vector2(w.x, w.z)); }).ToList(); if (keep.Count == n0) continue; pb.cards = keep; n += n0 - keep.Count; EditorUtility.SetDirty(pb); }
            return n;
        }

        [MenuItem("PixelCity/海辺の町（段2）/感想の残りの直し ⑤ 空き地の柵（12-22。今の SeasideTown に）")] static void M5() => Debug.Log("[PixelCity] " + Apply5());
        [MenuItem("PixelCity/海辺の町（段2）/感想の残りの直し ② 料金所（12-22。今の SeasideTown に）")] static void M2() => Debug.Log("[PixelCity] " + Apply2());
        [MenuItem("PixelCity/海辺の町（段2）/感想の残りの直し ⑥ 灯台（12-22。今の SeasideTown に）")] static void M6() => Debug.Log("[PixelCity] " + Apply6());
        [MenuItem("PixelCity/海辺の町（段2）/感想の残りの直し ⑦ 見る位置（12-22。今の SeasideTown に）")] static void M7() => Debug.Log("[PixelCity] " + Apply7());

        public static string Apply5()
        {
            var (scene, root, top, all) = Open(); var old = all.Where(t => t.name.StartsWith("増設の候補") && t.name.EndsWith("の柵")).ToList(); var parent = old[0].parent; int n0 = old.Count; foreach (var t in old) Object.DestroyImmediate(t.gameObject);
            var log = $"前の柵 {n0} → " + LotFences(parent); int bi = 0, mb = 0;
            var ids = new[] { "F01", "F02", "F03", "F04" };
            foreach (var t in all.Where(t => t != null && t.name == "売地の板（★）").ToList()) { var id = ids.OrderBy(i => (SeasidePlan.V(SeasidePlan.L.Lots.First(l => l.id == i).center) - new Vector2(t.position.x, t.position.z)).sqrMagnitude).First(); var (p, yaw) = LotBoard(id); t.SetPositionAndRotation(new Vector3(p.x, SeasideGround.TerrainY(p.x, p.y), p.y), Quaternion.Euler(0, yaw, 0)); bi++; }
            foreach (var t in all.Where(t => t != null && t.name == "郵便受け").ToList())
            {
                var q = new Vector2(t.position.x, t.position.z); var f3 = t.rotation * Vector3.forward; var p = MailboxPos(q, new Vector2(f3.x, f3.z)); if ((p - q).magnitude < 0.001f) continue; // 表は −z（道の側）。+z が家の側
                t.position = new Vector3(p.x, SeasidePlan.Hg(p.x, p.y), p.y); mb++; log += $"、郵便受け ({q.x:F1}, {q.y:F1}) を {(p - q).magnitude * 4:F2}m 下げた";
            }
            SaveAll(scene); return log + $"、板 {bi}、動かした郵便受け {mb}";
        }

        public static string Apply2()
        {
            var log = new List<string> { Dan2Buildings.BarrierArm(Dan2Buildings.Mats()), Dan2Buildings.TollBooth(Dan2Buildings.Mats()) }; var (scene, root, top, all) = Open(); // 型紙を先に保存する（あとだと、集めた一覧の中の棒が無効になる）
            var b = SeasidePlan.Buildings.First(x => x.prefab == "Sea2_TollBooth"); var g = all.First(t => t.name == b.label); var oldM = g.localToWorldMatrix;
            g.SetPositionAndRotation(b.origin, Quaternion.Euler(0, b.yaw, 0)); var map = g.localToWorldMatrix * oldM.inverse; int props = 0;
            // 小屋のまわりの足元の小物（自転車・室外機・じょうろ）は、小屋といっしょに動かす（S1・S2 の両方の組）。小屋の後ろ（通る所）に来る物は、島の外へ
            foreach (var t in all.Where(t => t.parent != null && t.parent.name.StartsWith("足元の小物") && (oldM.inverse.MultiplyPoint3x4(t.position)).magnitude < 1.0f)) { var lp = oldM.inverse.MultiplyPoint3x4(t.position); if (lp.z > 0.3f) lp.z = 0.85f; t.SetPositionAndRotation(g.localToWorldMatrix.MultiplyPoint3x4(lp), map.rotation * t.rotation); var q = t.position; var q2 = new Vector2(q.x, q.z); q.y = OnPlate(q2) ? IslY(q2) : SeasideGround.TerrainY(q.x, q.z); t.position = q; if (!OnPlate(q2)) SettleProp(t); props++; }
            foreach (var n in new[] { PlateName, StopName, PostName, ArmName, FeeName }) foreach (var t in top.Cast<Transform>().Where(t => t.name == n).ToList()) Object.DestroyImmediate(t.gameObject);
            log.Add(TollProps(top, Dan2Buildings.Mats()) + $"、小物 {props}"); int i2 = 0;
            foreach (var t in top.Cast<Transform>().Where(t => t.name == "車止め").OrderBy(t => t.position.x)) { var p = WheelStop(i2++); t.position = new Vector3(p.x, SeasideTrail.LotY, p.y); }
            log.Add(Entry(root)); var fee = FeeP;
            log.Add($"車止め {i2}、草 {CutGrass(scene, q => OnPlate(q, 0.06f) || (q - fee).magnitude < 0.2f)}"); SaveAll(scene); return string.Join("、", log);
        }
        internal static string Entry(Transform root) { var e = root.GetComponentsInChildren<Transform>(true).First(t => t.name == "玄関の通路（敷石）"); return Dan2NorthLink.Swap(e.parent, e.name, t => SeasidePlace.EntryPaths(t, SeasideBuilder.Folder)); }

        public static string Apply6()
        {
            var (scene, root, top, all) = Open(); int f = 0; foreach (var t in all.Where(t => t.name == "灯台の柵").ToList()) { Object.DestroyImmediate(t.gameObject); f++; }
            var log = new List<string> { $"灯台の柵 {f} をなくした" }; var c = Dan2Place.LighthouseC;
            foreach (var b in SeasidePlan.Buildings.Where(x => x.kind == "灯台")) { var g = all.First(t => t != null && t.name == b.label); var p0 = g.position; g.SetPositionAndRotation(b.origin, Quaternion.Euler(0, b.yaw, 0)); log.Add($"{b.label} を {(g.position - p0).magnitude * 4:F2}m 動かした"); }
            var net = root.Find("道と橋"); log.Add(Dan2NorthLink.Swap(net, "人の道（西岸の敷石・東岸の砂利・あぜ道の土）", t => SeasideRoads.BuildPaths(t, SeasideBuilder.Folder))); log.Add(Entry(root)); int pr = 0;
            foreach (var t in all.Where(t => t != null && t.parent != null && t.parent.name.StartsWith("足元の小物") && (new Vector2(t.position.x, t.position.z) - c).magnitude < 3.5f).ToList()) { Object.DestroyImmediate(t.gameObject); pr++; } // ClearS2 と同じ決まり（灯台のまわりに、生活の小物を置かない）
            log.Add($"小物 {pr} を外した、草 {CutGrass(scene, q => (q - c).magnitude < 0.95f || SeasidePlan.Buildings.Any(b => b.kind == "灯台" && b.box.Contains(q)) || InPath(q, out _) > -0.1f && (q - c).magnitude < 3f)}"); SaveAll(scene); return string.Join("、", log);
        }

        public static string Apply7()
        {
            var (scene, root, top, all) = Open(); var log = AddViews(); var eyes = EyePoints().Select(e => new Vector2(e.eye.x, e.eye.z)).ToList();
            log += $"、目線のまわり 1マスの草 {CutGrass(scene, q => eyes.Any(e => (e - q).magnitude < 1.0f))}"; SaveAll(scene); return log;
        }
    }
}
