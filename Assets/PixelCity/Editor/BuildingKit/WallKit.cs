using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-18 建物の作りの仕組み：壁を作る処理（陸屋根・切妻のどちらからも、これを呼ぶ）。BuildingShell（寸法と穴の位置）だけを受け取る。
    /// 作る物：基礎、壁の面（窓と入口の穴をあける）、穴の内側・ガラスと扉の面・窓台・入口の前の段、階の境の帯、腰の石の帯、妻の三角の壁と下の帯、角の柱（板）、窓の枠（W4）、扉の枠（G2）。
    /// 屋根まわりは RoofKit。
    /// </summary>
    public static class WallKit
    {
        /// <summary>材質の番号（サブメッシュ）。0〜14 は CafeBuilder と同じ（0〜5 は HouseBuilder とも同じ）。そのため、CafeBuilder の屋根の処理が、同じメッシュにそのまま足せる。</summary>
        public const int Wall = CafeBuilder.SubWall, Roof = CafeBuilder.SubRoof, Trim = CafeBuilder.SubTrim, Window = CafeBuilder.SubWindow, Door = CafeBuilder.SubDoor, Stone = CafeBuilder.SubStone,
            ShopWindow = CafeBuilder.SubShop, Awning = CafeBuilder.SubAwning, Sign = CafeBuilder.SubSign, Forecourt = CafeBuilder.SubForecourt, Line = CafeBuilder.SubLine, Balcony = CafeBuilder.SubBalcony,
            Rail = CafeBuilder.SubRail, BalconyDoor = CafeBuilder.SubBalconyDoor, Flue = 15, FlueDeep = 16, Chimney = 17, ChimneyCap = 18, Corner = 19, Belt = 20,
            Wall2 = 21, Glow = 22, Glass = 23, Subs = 31; // 2026-12-18 モダンな家：2つ目の壁の色、灯り、種類ごとの窓の絵（Glass＋種類の番号。8種類まで）
        /// <summary>絵を1枚そのまま貼る材質（繰り返さないので、倍率を付けない）。</summary>
        public static readonly int[] Pictures = { Window, Door, ShopWindow, Sign, BalconyDoor };

        const float Dot = BuildingRules.Dot;

        public static void Box(PixelMeshBuilder b, int sub, Vector3 p, Vector3 q, BoxFaces faces = BoxFaces.All) => b.AddBox(sub, Vector3.Min(p, q), Vector3.Max(p, q), faces);

        /// <summary>この番号の材質は、絵を1枚そのまま貼る物か。</summary>
        public static bool IsPicture(int sub) => sub >= Glass || Pictures.Contains(sub);

        /// <summary>基礎と、壁4面と、角。corner・belt：角の柱（板）と帯の材質の番号（ふつうは縁材と同じ）。箱を重ねた建物は、箱ごとにくり返す（基礎は、いちばん下の箱だけ）。</summary>
        public static void Build(BuildingShell s, PixelMeshBuilder b, int corner = Trim, int belt = Trim) { foreach (var x in s.Boxes) BuildBox(x, b, corner, belt); }

        static void BuildBox(BuildingShell s, PixelMeshBuilder b, int corner, int belt)
        {
            float hw = s.width * 0.5f, hd = s.depth * 0.5f, o = s.foundationP;
            if (s.ground == null) b.AddBox(Stone, new Vector3(-hw - o, 0f, -hd - o), new Vector3(hw + o, s.foundationHeight, hd + o), BoxFaces.Sides | BoxFaces.Top);
            if (s.wing) // 2026-12-23 L字の翼：本体の基礎に突き当たる所で止める
            {
                Vector3 p = s.ToBody(new Vector3(-hw + o, 0f, -hd - o)), q = s.ToBody(new Vector3(hw + o, s.foundationHeight, hd + o)); Box(b, Stone, p, q, BoxFaces.Sides | BoxFaces.Top);
            }
            foreach (WallSide side in Enum.GetValues(typeof(WallSide))) if (!(s.wing && side == WallSide.Left)) Face(s, side, b, belt);
            Corners(s, b, corner);
        }

        /// <summary>壁1面：穴の辺で升目に分けて、穴でない所だけ面を作る。続けて、穴・帯。</summary>
        public static void Face(BuildingShell s, WallSide side, PixelMeshBuilder b, int belt = Trim)
        {
            var w = s.Wall(side); float fy = s.foundationHeight, top = s.wallHigh; var ops = s.On(side).ToList(); bool gable = s.IsGableWall(side);
            // 2026-12-18：妻の壁の穴は、三角の中まで（ログハウスの妻の窓）。それ以外の壁は、今まで通り壁の上の端まで
            foreach (var o in ops.Where(o => o.s0 < 0f || o.s1 > w.length || o.y0 < fy || o.y1 > (gable ? s.wallTop + s.roofRise * (1f - Mathf.Abs(o.Center - w.length * 0.5f) / (w.length * 0.5f)) : s.wallTop))) Debug.LogWarning($"[PixelCity] 窓・入口が壁からはみ出しています: {side} {o.floor + 1}階 {o.kind} 中心{o.Center}");
            if (s.wallFace != null) s.wallFace(s, side, ops, b); // 2026-12-18 ログハウス：壁の面を差し替える
            else FlatFace(s, w, side, ops, gable, b);
            foreach (var o in ops) Opening(s, w, o, b);
            if (s.beltH > 0f) for (int f = 1; f < s.floors; f++) { float y = s.FloorY(f); Band(s, side, y - s.beltH * 0.5f, y + s.beltH * 0.5f, s.beltP, belt, b); }
            if (s.plinthH > 0f) Band(s, side, fy, fy + s.plinthH, s.plinthP, Stone, b);
            // 妻の三角の下の帯：中心は壁の上の端の高さ。両端は角の板の面まで（角の板がなければ、壁の角まで）
            if (gable && s.gableBandH > 0f)
            {
                float pp = s.cornerW > 0f ? s.cornerP : 0f;
                Box(b, belt, w.P(-pp, s.wallTop - s.gableBandH * 0.5f), w.P(w.length + pp, s.wallTop + s.gableBandH * 0.5f, s.gableBandP), BoxFaces.All & ~PixelMeshBuilder.FaceFor(-w.normal));
            }
        }

        /// <summary>今まで通りの平らな壁の面：穴の辺で升目に分けて、穴でない所だけ面を作る。妻の三角は1枚。</summary>
        static void FlatFace(BuildingShell s, BuildingShell.Face w, WallSide side, List<BuildingShell.Opening> ops, bool gable, PixelMeshBuilder b)
        {
            float fy = s.foundationHeight, top = s.wallHigh;
            var xs = new[] { 0f, w.length }.Concat(ops.SelectMany(o => new[] { o.s0, o.s1 })).Distinct().OrderBy(v => v).ToList();
            var ys = new[] { fy, top }.Concat(ops.SelectMany(o => new[] { o.y0, o.y1 })).Distinct().OrderBy(v => v).ToList();
            for (int i = 0; i + 1 < xs.Count; i++)
                for (int j = 0; j + 1 < ys.Count; j++)
                {
                    float sw = xs[i + 1] - xs[i], sh = ys[j + 1] - ys[j], cs = (xs[i] + xs[i + 1]) * 0.5f, cy = (ys[j] + ys[j + 1]) * 0.5f;
                    if (sw < 1e-5f || sh < 1e-5f || ops.Any(o => cs > o.s0 && cs < o.s1 && cy > o.y0 && cy < o.y1)) continue;
                    b.AddRect(s.wallSub, w.P(xs[i], ys[j]), w.right * sw, Vector3.up * sh, new Vector2(w.u + xs[i], ys[j]), w.normal);
                }
            if (gable)
                b.AddTriangle(Wall, w.P(0f, top), w.P(w.length * 0.5f, top + s.roofRise), w.P(w.length, top),
                    new Vector2(w.u, top), new Vector2(w.u + w.length * 0.5f, top + s.roofRise), new Vector2(w.u + w.length, top), w.normal);
        }

        /// <summary>壁に回す横の帯（y0〜y1、壁から p 出る）。窓・入口と重なる所は、1ドットあけて切る。表と裏は角の外まで、左右はその間（角で重ならない）。石の帯は、下の面を作らない（基礎の上にのる）。</summary>
        public static void Band(BuildingShell s, WallSide side, float y0, float y1, float p, int sub, PixelMeshBuilder b)
        {
            var w = s.Wall(side); bool full = side == WallSide.Front || side == WallSide.Back;
            float cur = full ? -p : 0f, end = full ? w.length + p : w.length; var segs = new List<(float a, float c)>();
            foreach (var o in s.On(side).Where(o => o.y1 > y0 && o.y0 < y1).OrderBy(o => o.s0)) { if (o.s0 - Dot > cur) segs.Add((cur, o.s0 - Dot)); cur = Mathf.Max(cur, o.s1 + Dot); }
            if (end > cur) segs.Add((cur, end));
            foreach (var (a, c) in segs.Where(x => x.c - x.a >= 2f * Dot))
                Box(b, sub, w.P(a, y0), w.P(c, y1, p), BoxFaces.All & ~PixelMeshBuilder.FaceFor(-w.normal) & (sub == Stone ? ~BoxFaces.Bottom : BoxFaces.All));
        }

        /// <summary>角の柱（板）4本：腰の石の帯の上から。</summary>
        public static void Corners(BuildingShell s, PixelMeshBuilder b, int sub = Trim)
        {
            if (s.cornerW <= 0f) return;
            float hw = s.width * 0.5f, hd = s.depth * 0.5f, pw = s.cornerW, pp = s.cornerP;
            foreach (var (sx, sz) in new[] { (-1, -1), (1, -1), (1, 1), (-1, 1) })
            {
                if (s.wing)
                {
                    if (sx > 0) Box(b, sub, s.ToBody(new Vector3(hw - pw, s.foundationHeight + s.plinthH, sz < 0 ? -hd - pp : hd - pw)), s.ToBody(new Vector3(hw + pp, s.cornerTop, sz < 0 ? -hd + pw : hd + pp)), BoxFaces.Sides);
                    continue;
                }
                b.AddBox(sub, new Vector3(s.at.x + (sx < 0 ? -hw - pp : hw - pw), s.foundationHeight + s.plinthH, s.at.y + (sz < 0 ? -hd - pp : hd - pw)), new Vector3(s.at.x + (sx < 0 ? -hw + pw : hw + pp), s.cornerTop, s.at.y + (sz < 0 ? -hd + pw : hd + pp)),
                    s.cornerCap ? BoxFaces.Sides | BoxFaces.Top : BoxFaces.Sides);
            }
        }

        /// <summary>穴1つ：内側の面（窓は縁材、入口の左右は外壁の素材）、ガラス・扉の面、窓台、入口の前の段。</summary>
        static void Opening(BuildingShell s, BuildingShell.Face w, BuildingShell.Opening o, PixelMeshBuilder b)
        {
            bool door = o.IsDoor; float width = o.s1 - o.s0, height = o.y1 - o.y0, e = s.sillE;
            Vector3 inward = -w.normal * (door ? s.doorRecess : s.recess); int side = door ? s.wallSub : Trim;
            if (!door) b.AddRect(Trim, w.P(o.s0, o.y0), w.right * width, inward, new Vector2(o.s0, 0f), Vector3.up);
            b.AddRect(Trim, w.P(o.s0, o.y1), w.right * width, inward, new Vector2(o.s0, 0f), Vector3.down);
            b.AddRect(side, w.P(o.s0, o.y0), inward, Vector3.up * height, new Vector2(0f, o.y0), w.right);
            b.AddRect(side, w.P(o.s1, o.y0), inward, Vector3.up * height, new Vector2(0f, o.y0), -w.right);
            int sub = o.style >= 0 ? Glass + o.style : door ? Door : o.kind == CafeOpeningKind.ShopWindow ? ShopWindow : o.kind == CafeOpeningKind.BalconyDoor ? BalconyDoor : Window;
            Vector3 p0 = w.P(o.s0, o.y0) + inward;
            b.AddQuad(sub, p0, p0 + Vector3.up * height, p0 + Vector3.up * height + w.right * width, p0 + w.right * width, Vector2.zero, Vector2.up, Vector2.one, Vector2.right, w.normal);
            var except = BoxFaces.All & ~PixelMeshBuilder.FaceFor(-w.normal);
            switch (o.kind)
            {
                case CafeOpeningKind.Window: Box(b, Trim, w.P(o.s0 - e, o.y0 - s.sillT), w.P(o.s1 + e, o.y0, s.sillP), except); break;
                case CafeOpeningKind.ShopWindow: Box(b, Trim, w.P(o.s0, o.y0 - s.shopSill), w.P(o.s1, o.y0, s.shopSill), except); break;
                case CafeOpeningKind.Door:
                    for (int k = 0; k < s.steps; k++) // 入口の前の段：上の段ほど壁に近い
                    {
                        float near = s.foundationP + s.stepDepth * k, y = s.foundationHeight * (s.steps - k) / s.steps, far = near + s.stepDepth;
                        Box(b, Stone, w.P(o.s0 - e, 0f, near), w.P(o.s1 + e, y, far), except & ~BoxFaces.Bottom & (s.treadJoint ? ~BoxFaces.Top : BoxFaces.All));
                        if (s.treadJoint) // 踏み面：奥の端を、石の絵の目地の行に合わせる
                            b.AddQuad(Stone, w.P(o.s0 - e, y, far), w.P(o.s0 - e, y, near), w.P(o.s1 + e, y, near), w.P(o.s1 + e, y, far),
                                new Vector2(w.u + o.s0 - e, Dot - s.stepDepth), new Vector2(w.u + o.s0 - e, Dot), new Vector2(w.u + o.s1 + e, Dot), new Vector2(w.u + o.s1 + e, Dot - s.stepDepth), Vector3.up);
                    }
                    break;
            }
        }

        /// <summary>窓の枠（W4）：frames に枠の表がある種類の窓の全部に付ける。サブメッシュは frames の順。</summary>
        public static void WindowFrames(BuildingShell s, IReadOnlyList<(CafeOpeningKind kind, WindowKit.Pattern pattern)> frames, PixelMeshBuilder b)
        {
            foreach (var x in s.Boxes) foreach (var o in x.openings.Where(o => o.style < 0))
                for (int i = 0; i < frames.Count; i++)
                    if (frames[i].kind == o.kind) { var w = x.Wall(o.wall); WindowKit.AddFrame(b, i, frames[i].pattern, w.P(o.s0, o.y0), w.right, w.normal, s.rules); }
        }

        /// <summary>2026-12-18 モダンな家：種類（style）を決めてある窓の枠。サブメッシュは first＋種類の番号。箱を重ねた建物の、全部の箱。</summary>
        public static void StyleFrames(BuildingShell s, IReadOnlyList<WindowKit.Style> styles, int first, PixelMeshBuilder b)
        {
            foreach (var x in s.Boxes) foreach (var o in x.openings.Where(o => o.style >= 0 && styles[o.style].pattern != null)) { var w = x.Wall(o.wall); WindowKit.AddFrame(b, first + o.style, styles[o.style].pattern, w.P(o.s0, o.y0), w.right, w.normal, s.rules); }
        }

        /// <summary>扉の枠（G2。左右と上。下は段の石なので付けない）：前の面と厚みは、窓の枠と同じ。幅は rules.doorFrameW。返り値：付けた数。</summary>
        public static int DoorFrames(BuildingShell s, PixelMeshBuilder b)
        {
            float f = s.rules.frameFront * Dot, k = (s.rules.frameFront + s.rules.frameThickness) * Dot, t = s.rules.doorFrameW * Dot; int n = 0;
            foreach (var o in s.openings.Where(o => o.IsDoor))
            {
                var w = s.Wall(o.wall); var front = PixelMeshBuilder.FaceFor(w.normal); n++;
                Box(b, 0, w.P(o.s0, o.y0, -f), w.P(o.s0 + t, o.y1, -k), front | PixelMeshBuilder.FaceFor(w.right));
                Box(b, 0, w.P(o.s1 - t, o.y0, -f), w.P(o.s1, o.y1, -k), front | PixelMeshBuilder.FaceFor(-w.right));
                Box(b, 0, w.P(o.s0 + t, o.y1 - t, -f), w.P(o.s1 - t, o.y1, -k), front | BoxFaces.Bottom);
            }
            return n;
        }
    }
}
