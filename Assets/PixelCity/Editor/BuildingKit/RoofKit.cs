using System;
using System.Reflection;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-18 建物の作りの仕組み：屋根まわり（種類ごと。ここは壁と違い、1つにまとめていない）。
    /// - 陸屋根（Flat）：軒の帯はここで作り、立ち上がり・笠木・屋上の箱・日よけ・看板・テラス・手すりは、CafeBuilder の処理を呼ぶ（CafeBuilder は変えない）。
    /// - 切妻（Gable）：瓦の段と棟瓦は HouseBuilder の処理を呼び（HouseBuilder は変えない）、軒の裏・鼻隠し・破風の板・煙突は、ここで作る。
    /// 呼ぶ先は非公開の処理なので、名前で探す（Call）。CafeBuilder・HouseBuilder の側で名前か引数が変わると、作るときに、その名前を書いた例外で止まる。
    /// </summary>
    public static class RoofKit
    {
        const float Dot = BuildingRules.Dot;

        static void Call(Type type, string name, params object[] args)
        {
            var m = type.GetMethod(name, BindingFlags.NonPublic | BindingFlags.Static);
            if (m == null) throw new MissingMethodException($"{type.Name}.{name} がない（名前が変わった？）。RoofKit の呼び方を直す");
            m.Invoke(null, args);
        }

        // ---- 陸屋根 ----

        /// <summary>陸屋根の建物の設定値（元の設定値の写しに、決まりの数字を入れた物）。アセットにしない（「カフェを再生成」は、CafeSpec のアセットを全部 CafeBuilder で作り直すため）。使い終わったら消す。</summary>
        public static CafeSpec FlatSpec(CafeSpec src, string name, BuildingRules r, Material rail)
        {
            var s = Object.Instantiate(src); s.name = name + "_Spec"; s.hideFlags = HideFlags.DontSave;
            s.recessDepth = r.glassRecess * Dot; s.doorRecessDepth = r.doorRecess * Dot; s.doorRevealWall = true;
            s.foundationOutset = r.foundationP * Dot; s.plinthHeight = r.plinthH * Dot; s.plinthProjection = r.plinthP * Dot;
            s.beltHeight = r.beltH * Dot; s.beltProjection = r.beltP * Dot; s.pilasterWidth = r.cornerW * Dot; s.pilasterProjection = r.cornerP * Dot;
            s.corniceProjection = r.corniceP * Dot; s.corniceHeight = r.corniceH * Dot; s.copingOverhang = r.copingP * Dot; s.copingThickness = r.copingH * Dot;
            s.parapetHeight = r.parapetH * Dot; s.parapetThickness = r.parapetT * Dot; s.roofDrop = r.roofDrop * Dot;
            s.awningThickness = r.awningT * Dot; s.awningArms = 0; s.awningFrame = true;
            s.signStandoff = r.signOff * Dot; s.signThickness = r.signT * Dot; s.railMaterial = rail;
            Fit(s, r);
            return s;
        }

        /// <summary>
        /// 決まりを当てると、ぶつかる・ずれる所を合わせる（カフェで見つけた物。どの陸屋根の建物でも使う）：
        /// ① 日よけの両端を、壁の端から awningEnd 以上内へ（角の柱にかからない）。側面の裏の角の側は、雨水の管を通すので awningEndPipe 以上。
        /// ② 屋上の箱を、笠木の内側の端から roofBoxGap 空くまで内へ。③ 屋上に置く物を、下げた床に合わせて下げる。④ テラスの左の端を、基礎の出より terraceInset 内へ。
        /// </summary>
        public static void Fit(CafeSpec s, BuildingRules r)
        {
            foreach (var a in s.awnings)
            {
                float len = a.wall == WallSide.Front || a.wall == WallSide.Back ? s.width : s.depth;
                a.start = Mathf.Max(a.start, (a.wall == WallSide.Left ? r.awningEndPipe : r.awningEnd) * Dot);
                a.end = Mathf.Min(a.end, len - (a.wall == WallSide.Right ? r.awningEndPipe : r.awningEnd) * Dot);
            }
            foreach (var b in s.roofBoxes)
            {
                float edge = s.parapetThickness + s.copingOverhang + r.roofBoxGap * Dot, mx = s.width * 0.5f - edge - b.size.x * 0.5f, mz = s.depth * 0.5f - edge - b.size.z * 0.5f;
                b.center = new Vector2(Mathf.Clamp(b.center.x, -mx, mx), Mathf.Clamp(b.center.y, -mz, mz));
            }
            foreach (var a in s.attachments) if (a.position.y > s.WallTop - 0.01f) a.position.y -= s.roofDrop;
            foreach (var f in s.forecourts) f.extendStart = s.foundationOutset - r.terraceInset * Dot;
        }

        /// <summary>陸屋根の屋根まわりと、日よけ・看板・テラス・ベランダ・屋上の手すり。</summary>
        public static void Flat(CafeSpec s, BuildingShell shell, PixelMeshBuilder b)
        {
            foreach (WallSide side in Enum.GetValues(typeof(WallSide))) WallKit.Band(shell, side, s.WallTop - s.corniceHeight, s.WallTop, s.corniceProjection, WallKit.Trim, b); // 軒の帯
            var t = typeof(CafeBuilder);
            Call(t, "BuildRoof", s, b);
            foreach (var a in s.awnings) Call(t, "BuildAwning", s, a, b);
            foreach (var g in s.signs) Call(t, "BuildSign", s, g, b);
            foreach (var f in s.forecourts) Call(t, "BuildForecourt", s, f, b);
            foreach (var c in s.balconies) Call(t, "BuildBalcony", s, c, b);
            if (s.roofRailing) Call(t, "BuildRoofRailing", s, b);
        }

        /// <summary>付ける物（屋上の客席、店先の台など）を、Prefab の子「付属_…」として置く。</summary>
        public static void Attachments(CafeSpec s, GameObject root) => Call(typeof(CafeBuilder), "Attach", s, root);

        // ---- 切妻 ----

        /// <summary>切妻の家の設定値（元の設定値の写しに、決まりの数字を入れた物）。アセットにしない（「住宅を再生成」は、HouseSpec のアセットを全部 HouseBuilder で作り直すため）。使い終わったら消す。</summary>
        public static HouseSpec GableSpec(HouseSpec src, string name, BuildingRules r)
        {
            var s = Object.Instantiate(src); s.name = name + "_Spec"; s.hideFlags = HideFlags.DontSave;
            s.eaveOverhang = r.eaveOut * Dot; s.vergeOverhang = r.vergeOut * Dot; s.foundationOutset = r.foundationP * Dot; s.recessDepth = r.glassRecess * Dot;
            return s;
        }

        /// <summary>勾配、屋根板の厚みを鉛直に直した値、棟（屋根板の下の面）の高さ。</summary>
        static (float pitch, float plate, float ridge) Frame(HouseSpec s) { float p = s.roofRise / (s.depth * 0.5f); return (p, s.roofThickness * Mathf.Sqrt(1f + p * p), s.WallTop + s.roofRise); }

        /// <summary>鼻隠しの上の端の高さ（軒先での、屋根板の上の面）。</summary>
        public static float FasciaTop(HouseSpec s, BuildingRules r) { var (pitch, plate, ridge) = Frame(s); return ridge - pitch * (s.depth * 0.5f + r.eaveOut * Dot) + plate; }

        /// <summary>切妻の屋根まわり。</summary>
        public static void Gable(HouseSpec s, BuildingRules r, PixelMeshBuilder b) { Tiles(s, b); Boards(s, r, b); if (s.chimney) Chimney(s, r, b); }

        /// <summary>
        /// 2026-12-23（街へ広げる その3）：L字の家の屋根まわり。翼は、本体と同じ勾配の切妻を 90°回して、本体の棟の下まで差し込む（HouseBuilder の L字と同じ考え方。谷は、2つの屋根の面の交わり）。
        /// 本体の表の軒の裏と鼻隠しは、翼の壁の所で切る。翼の軒の裏と鼻隠しは、本体の表の鼻隠しに突き当てて止める。破風の板は、翼の先だけ。
        /// </summary>
        public static void GableL(HouseSpec s, BuildingShell wing, BuildingRules r, PixelMeshBuilder b)
        {
            float half = wing.depth * 0.5f, L = wing.width, eave = r.eaveOut * Dot, verge = r.vergeOut * Dot; Tiles(s, b);
            Boards(s, r, b, new Cut { front = (wing.at.x - half, wing.at.x + half) }); if (s.chimney) Chimney(s, r, b);
            var w = Object.Instantiate(s); w.hideFlags = HideFlags.DontSave;
            try
            {
                w.wing = false; w.chimney = false; w.width = L; w.depth = wing.depth; w.roofRise = s.roofRise / (s.depth * 0.5f) * half;
                b.SetTransform(wing.BodyMatrix); Boards(w, r, b, new Cut { from = eave - L * 0.5f }); b.SetTransform(null);
                w.width = L + s.depth * 0.5f - verge; Tiles(w, b, wing.BodyMatrix * Matrix4x4.Translate(new Vector3((verge - s.depth * 0.5f) * 0.5f, 0f, 0f)));
            }
            finally { b.SetTransform(null); Object.DestroyImmediate(w); }
        }
        /// <summary>軒の板を切る所。front：表の軒の、この x の間を作らない。from：軒の板を、この x から始める（−x の破風は作らない）。</summary>
        sealed class Cut { public (float a, float b)? front; public float? from; }

        /// <summary>瓦の段と棟瓦：HouseBuilder の処理（BuildGableRoof）を別のメッシュに作らせ、瓦の面だけを写す（軒の裏・鼻隠し・破風は Boards で作る）。</summary>
        static void Tiles(HouseSpec s, PixelMeshBuilder b, Matrix4x4? to = null)
        {
            var tmp = new PixelMeshBuilder(8); Call(typeof(HouseBuilder), "BuildGableRoof", s, tmp);
            var m = new Mesh();
            try
            {
                tmp.WriteTo(m); var v = m.vertices; var n = m.normals; if (to.HasValue) for (int i = 0; i < v.Length; i++) { v[i] = to.Value.MultiplyPoint3x4(v[i]); n[i] = to.Value.MultiplyVector(n[i]); } var uv = m.uv; var t = m.GetTriangles(HouseBuilder.SubRoof);
                for (int i = 0; i < t.Length; i += 3) b.AddTriangleOrdered(WallKit.Roof, v[t[i]], v[t[i + 1]], v[t[i + 2]], uv[t[i]], uv[t[i + 1]], uv[t[i + 2]], n[t[i]], n[t[i + 1]], n[t[i + 2]]);
            }
            finally { Object.DestroyImmediate(m); }
        }

        /// <summary>軒の裏・鼻隠し・破風の板。屋根板の下の面は y＝棟の下端 − 勾配×|z|。破風の板の幅は、屋根の面に直角に測るので、鉛直には √(1+勾配²) 倍。</summary>
        static void Boards(HouseSpec s, BuildingRules r, PixelMeshBuilder b, Cut cut = null)
        {
            const int Board = WallKit.Trim;
            var (pitch, plate, ridge) = Frame(s); float hw = s.width * 0.5f, hd = s.depth * 0.5f, slope = Mathf.Sqrt(1f + pitch * pitch);
            float xo = hw + r.vergeOut * Dot, xi = xo - r.bargeT * Dot, zo = hd + r.eaveOut * Dot, zi = zo - r.fasciaT * Dot, H = r.bargeW * slope * Dot, T4 = r.bargeT * Dot;
            float Under(float z) => ridge - pitch * Mathf.Abs(z); float Top(float z) => Under(z) + plate;
            foreach (int sg in new[] { -1, 1 })
            {
                var dn = new Vector3(0f, -1f, -sg * pitch).normalized; float L = zi * slope;
                float x0 = cut?.from ?? -xi; var gap = sg < 0 ? cut?.front : null;
                foreach (var (xa, xb) in gap.HasValue ? new[] { (x0, gap.Value.a), (gap.Value.b, xi) } : new[] { (x0, xi) })
                {
                    b.AddQuad(Board, new Vector3(xa, Under(zi), sg * zi), new Vector3(xa, ridge, 0f), new Vector3(xb, ridge, 0f), new Vector3(xb, Under(zi), sg * zi),
                        new Vector2(xa, 0f), new Vector2(xa, L), new Vector2(xb, L), new Vector2(xb, 0f), dn); // 軒の裏（屋根の面に平行。鼻隠しと破風の板の内側）
                    WallKit.Box(b, Board, new Vector3(xa, Top(zo) - r.fasciaH * Dot, sg * zi), new Vector3(xb, Top(zo), sg * zo), BoxFaces.Front | BoxFaces.Back | BoxFaces.Bottom); // 鼻隠し
                }
                foreach (int sx in new[] { -1, 1 })
                {
                    if (sx < 0 && cut?.from != null) continue;
                    Vector3 V(float x, float y, float z) => new Vector3(sx * x, y, sg * z); Vector2 T(float z, float y) => new Vector2(z, y); var outN = new Vector3(sx, 0f, 0f);
                    b.AddQuad(Board, V(xo, Top(zo) - H, zo), V(xo, Top(zo), zo), V(xo, Top(0f), 0f), V(xo, Top(0f) - H, 0f), T(zo, Top(zo) - H), T(zo, Top(zo)), T(0f, Top(0f)), T(0f, Top(0f) - H), outN);      // 表
                    b.AddQuad(Board, V(xi, Top(zo) - H, zo), V(xi, Under(zo), zo), V(xi, ridge, 0f), V(xi, Top(0f) - H, 0f), T(zo, Top(zo) - H), T(zo, Under(zo)), T(0f, ridge), T(0f, Top(0f) - H), -outN);   // 裏（軒の裏より下へ出た分）
                    b.AddQuad(Board, V(xo, Top(zo) - H, zo), V(xo, Top(0f) - H, 0f), V(xi, Top(0f) - H, 0f), V(xi, Top(zo) - H, zo), T(0f, 0f), T(0f, zo), T(T4, zo), T(T4, 0f), dn);                          // 下
                    b.AddQuad(Board, V(xi, Top(zo) - H, zo), V(xi, Top(zo), zo), V(xo, Top(zo), zo), V(xo, Top(zo) - H, zo), T(xi, 0f), T(xi, H), T(xo, H), T(xo, 0f), new Vector3(0f, 0f, sg));          // 軒の側の端
                }
            }
        }

        /// <summary>煙突：本体（Chimney の材質）と笠石（ChimneyCap）、煙道の穴。</summary>
        static void Chimney(HouseSpec s, BuildingRules r, PixelMeshBuilder b)
        {
            var (_, plate, ridge) = Frame(s); const int Cap = WallKit.ChimneyCap;
            float half = s.chimneySize * 0.5f, y = Mathf.Ceil((ridge + plate + s.chimneyAboveRidge) * 16f) / 16f, cx = s.chimneyPosition.x, cz = s.chimneyPosition.y, e = half + r.chimneyCapP * Dot, y1 = y + r.chimneyCapH * Dot, f = s.flueSize * 0.5f;
            b.AddBox(WallKit.Chimney, new Vector3(cx - half, s.WallTop, cz - half), new Vector3(cx + half, y, cz + half), BoxFaces.Sides);
            b.AddBox(Cap, new Vector3(cx - e, y, cz - e), new Vector3(cx + e, y1, cz + e), BoxFaces.Sides | BoxFaces.Bottom);
            void TopRect(int sub, float x0, float x1, float z0, float z1, float yy) => b.AddRect(sub, new Vector3(x0, yy, z0), Vector3.right * (x1 - x0), Vector3.forward * (z1 - z0), new Vector2(x0, z0), Vector3.up);
            TopRect(Cap, cx - e, cx + e, cz - e, cz - f, y1); TopRect(Cap, cx - e, cx + e, cz + f, cz + e, y1); TopRect(Cap, cx - e, cx - f, cz - f, cz + f, y1); TopRect(Cap, cx + f, cx + e, cz - f, cz + f, y1);
            float rim = y1 - s.flueRimDepth, bottom = y1 - s.flueDepth;
            foreach (var (sub, ya, yb) in new[] { (WallKit.Flue, rim, y1), (WallKit.FlueDeep, bottom, rim) })
                foreach (var n in new[] { Vector3.forward, Vector3.back, Vector3.right, Vector3.left })
                { var q = Vector3.Cross(n, Vector3.up); b.AddRect(sub, new Vector3(cx, ya, cz) - n * f - q * f, q * (2f * f), Vector3.up * (yb - ya), new Vector2(0f, ya), n); }
            TopRect(WallKit.FlueDeep, cx - f, cx + f, cz - f, cz + f, bottom);
        }
    }
}
