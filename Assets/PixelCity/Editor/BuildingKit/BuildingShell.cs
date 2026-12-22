using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-18 建物の作りの仕組み：建物1棟の、壁の寸法と、窓・入口・日よけの位置（単位はマス）。屋根の形や、元の設定値（CafeSpec・HouseSpec）の種類によらない。
    /// 壁を作る処理（WallKit）と、部品の取り付けと点検（BuildingParts）は、これだけを受け取って動く。新しい建物は、これを直接書いてもよい。
    /// </summary>
    public sealed class BuildingShell
    {
        /// <summary>壁1面の座標。外から見て左下が origin、右向きが right。u：外周に沿った絵の始まり（角で模様をつなぐ）。</summary>
        public struct Face
        {
            public Vector3 origin, right, normal; public float length, u;
            /// <summary>壁に沿って s、高さ y、壁の面から外へ off の点。</summary>
            public Vector3 P(float s, float y, float off = 0f) => origin + right * s + Vector3.up * y + normal * off;
        }

        /// <summary>窓・入口の穴（壁に沿って s0〜s1、地面から y0〜y1）。</summary>
        public sealed class Opening
        {
            public CafeOpeningKind kind; public WallSide wall; public int floor; public float s0, s1, y0, y1;
            public bool IsDoor => kind == CafeOpeningKind.Door;
            /// <summary>2026-12-18 モダンな家：この窓の種類（BuildingDef.styles の番号。絵と枠の表と枠の絵を、種類ごとに持つ）。-1 なら、今まで通り kind で決まる。</summary>
            public int style = -1;
            public float Center => (s0 + s1) * 0.5f;
        }

        /// <summary>壁の前に張り出す物（日よけ）の範囲。部品の点検に使う。</summary>
        public struct Cover { public WallSide wall; public float s0, s1, y0, y1; }
        /// <summary>屋上の箱（中心 x・z、幅 w、奥行き d）。</summary>
        public struct RoofBox { public float x, z, w, d; }

        public BuildingRules rules;
        public float width, depth, floorHeight, foundationHeight; public int floors;
        /// <summary>壁の上の端（屋根が始まる高さ）。wallHigh：壁の面の上の端（陸屋根は、立ち上がりの分だけ高い）。</summary>
        public float wallTop, wallHigh;
        /// <summary>切妻の高さ（壁の上の端から棟まで）。0 なら陸屋根。</summary>
        public float roofRise;
        public float foundationP, plinthH, plinthP, beltH, beltP, gableBandH, gableBandP, cornerW, cornerP;
        /// <summary>角の柱（板）の上の端。cornerCap：上の面を作るか（上に軒の帯が来る陸屋根だけ）。</summary>
        public float cornerTop; public bool cornerCap;
        public float recess, doorRecess;
        public float sillP, sillT, sillE, shopSill, stepDepth;
        /// <summary>入口の前の段の数。treadJoint：踏み面の奥の端を、石の絵の目地に合わせる（住宅。店は、箱の上の面のまま）。</summary>
        public int steps = 1; public bool treadJoint;
        /// <summary>壁に付く部品が使える高さの、上の限り（陸屋根は軒の帯の下の端、切妻は集水器の上の端）。雨水の管の高さにもなる。</summary>
        public float eaveBottom;
        /// <summary>軒どいの下の端（切妻だけ）。</summary>
        public float gutterY;
        /// <summary>屋上の床の高さ、立ち上がりの厚み（陸屋根だけ）。</summary>
        public float roofY, parapetT;
        public List<Opening> openings = new List<Opening>();
        public List<Cover> awnings = new List<Cover>();
        public List<RoofBox> roofBoxes = new List<RoofBox>();

        // ---- 2026-12-18 モダンな家：箱を重ねた形 ----
        /// <summary>箱の中心のずれ（x・z）。高さは、どの数字も地面から測る（上の箱は、foundationHeight＝下の箱の上の面）。</summary>
        public Vector2 at;
        /// <summary>上に重ねた箱（いちばん下の箱だけが持つ）。窓・枠・部品・点検は、箱ごとに同じ処理をくり返す。ground：いちばん下の箱（自分がそうなら空）。</summary>
        public readonly List<BuildingShell> upper = new List<BuildingShell>();
        public BuildingShell ground;
        // ---- 2026-12-23 街へ広げる その3：L字の翼 ----
        /// <summary>翼：下の箱の表（Front）の前に、90°回して付けた切妻の箱。中の座標は 棟＝x。回した後は、Right（妻）が建物の表、Front が左、Back が右。Left は下の箱に付く側なので、壁・角・基礎を作らない。</summary>
        public bool wing;
        /// <summary>この箱の中の座標 → 建物の座標。</summary>
        public Vector3 ToBody(Vector3 v) => new Vector3(at.x, 0f, at.y) + (wing ? new Vector3(v.z, v.y, -v.x) : v);
        /// <summary>同じことを、行列で（屋根の処理に渡す）。</summary>
        public Matrix4x4 BodyMatrix => Matrix4x4.TRS(new Vector3(at.x, 0f, at.y), wing ? Quaternion.Euler(0f, 90f, 0f) : Quaternion.identity, Vector3.one);
        /// <summary>壁の材質の番号（箱ごとに、壁の色を変えるとき）。</summary>
        public int wallSub = WallKit.Wall;
        /// <summary>
        /// 2026-12-18 ログハウス：壁の面を作る処理の差し替え口。空なら、今まで通りの平らな面（穴のない升目と、妻の三角1枚）。
        /// 入れると、壁1面の「面」だけをこの処理が作る（穴の内側・ガラス・枠・帯・角は、今まで通り WallKit が作る）。引数：この箱、どの面、穴の一覧、作る先。
        /// </summary>
        public System.Action<BuildingShell, WallSide, List<Opening>, PixelMeshBuilder> wallFace;

        /// <summary>全部の箱（下から）。箱が1つなら、自分だけ。</summary>
        public IReadOnlyList<BuildingShell> Boxes => ground != null ? ground.Boxes : new[] { this }.Concat(upper).ToList();
        public BuildingShell Box(int i) => Boxes[i];
        /// <summary>上に箱を重ねる。</summary>
        public BuildingShell Stack(BuildingShell u) { u.ground = this; upper.Add(u); return u; }
        /// <summary>箱 o の壁（side）が、この箱の同じ側の壁と、同じ面にあるか（面がそろって、下から上まで続いている）。</summary>
        public bool SamePlane(BuildingShell o, WallSide side) => o == this || o.wing == wing && Mathf.Abs(Vector3.Dot(o.Wall(side).origin - Wall(side).origin, Wall(side).normal)) < 1e-4f;
        /// <summary>箱 o の壁の左の端が、この箱の壁の左の端から、どれだけ右にあるか。</summary>
        public float Shift(BuildingShell o, WallSide side) => o == this ? 0f : Vector3.Dot(o.Wall(side).origin - Wall(side).origin, Wall(side).right);
        /// <summary>この側の壁と同じ面の箱のうち、いちばん上の箱（箱が1つなら自分）。</summary>
        public int Top(WallSide side) { var l = Boxes; int best = 0; for (int i = 1; i < l.Count; i++) if (SamePlane(l[i], side) && l[i].wallTop > l[best].wallTop) best = i; return best; }
        /// <summary>この側の壁と同じ面にある、全部の箱の穴（位置は、この箱の壁の左の端から）。</summary>
        public IEnumerable<Opening> OnPlane(WallSide side) => Boxes.Where(o => SamePlane(o, side)).SelectMany(o =>
        {
            float d = Shift(o, side);
            return o.On(side).Select(p => o == this ? p : new Opening { kind = p.kind, wall = p.wall, floor = p.floor, s0 = p.s0 + d, s1 = p.s1 + d, y0 = p.y0, y1 = p.y1, style = p.style });
        });

        public bool Gable => roofRise > 0f;
        public bool IsGableWall(WallSide side) => Gable && (side == WallSide.Left || side == WallSide.Right);
        public float FloorY(int floor) => foundationHeight + floor * floorHeight;
        public IEnumerable<Opening> On(WallSide side) => openings.Where(o => o.wall == side);

        public Face Wall(WallSide side)
        {
            if (wing) { var p = at; at = Vector2.zero; wing = false; var f = Wall(side); at = p; wing = true; f.origin = ToBody(f.origin); f.right = new Vector3(f.right.z, 0f, -f.right.x); f.normal = new Vector3(f.normal.z, 0f, -f.normal.x); return f; }
            float hw = width * 0.5f, hd = depth * 0.5f; var c = new Vector3(at.x, 0f, at.y);
            switch (side)
            {
                case WallSide.Front: return new Face { origin = c + new Vector3(-hw, 0f, -hd), right = Vector3.right, normal = Vector3.back, length = width, u = 0f };
                case WallSide.Right: return new Face { origin = c + new Vector3(hw, 0f, -hd), right = Vector3.forward, normal = Vector3.right, length = depth, u = width };
                case WallSide.Back: return new Face { origin = c + new Vector3(hw, 0f, hd), right = Vector3.left, normal = Vector3.forward, length = width, u = width + depth };
                default: return new Face { origin = c + new Vector3(-hw, 0f, hd), right = Vector3.back, normal = Vector3.left, length = depth, u = 2f * width + depth };
            }
        }

        /// <summary>穴を1つ足す（center：外から見た左の端から中心まで。sill：その階の床から下の端まで）。</summary>
        public void Add(CafeOpeningKind kind, WallSide wall, int floor, float center, Vector2 size, float sill, int style = -1)
        {
            float y0 = FloorY(floor) + sill;
            openings.Add(new Opening { kind = kind, wall = wall, floor = floor, s0 = center - size.x * 0.5f, s1 = center + size.x * 0.5f, y0 = y0, y1 = y0 + size.y, style = style });
        }

        /// <summary>陸屋根の建物の設定値から（数字は設定値に入っている物。決まりを当てた設定値は RoofKit.FlatSpec で作る）。</summary>
        public static BuildingShell From(CafeSpec s, BuildingRules rules = null)
        {
            var b = new BuildingShell
            {
                rules = rules, width = s.width, depth = s.depth, floors = s.floors, floorHeight = s.floorHeight, foundationHeight = s.foundationHeight, wallTop = s.WallTop, wallHigh = s.WallTop + s.parapetHeight,
                foundationP = s.foundationOutset, plinthH = s.plinthHeight, plinthP = s.plinthProjection, beltH = s.beltHeight, beltP = s.beltProjection,
                cornerW = s.pilasterWidth, cornerP = s.pilasterProjection, cornerTop = s.WallTop - s.corniceHeight, cornerCap = true,
                recess = s.recessDepth, doorRecess = s.doorRecessDepth > 0f ? s.doorRecessDepth : s.recessDepth,
                sillP = s.sillProjection, sillT = s.sillThickness, sillE = s.sillExtension, shopSill = s.shopSill, stepDepth = s.doorStepDepth,
                eaveBottom = s.WallTop - s.corniceHeight, roofY = s.WallTop - s.roofDrop, parapetT = s.parapetThickness,
            };
            foreach (var o in s.openings)
            {
                var (size, sill) = o.kind == CafeOpeningKind.ShopWindow ? (s.shopWindowSize, s.shopWindowSillHeight) : o.kind == CafeOpeningKind.Door ? (s.doorSize, 0f)
                    : o.kind == CafeOpeningKind.BalconyDoor ? (new Vector2(0.25f, 0.5f), 0f) : (s.windowSize, s.windowSillHeight);
                b.Add(o.kind, o.wall, o.floor, o.center, size, sill);
            }
            foreach (var a in s.awnings)
            {
                float top = s.foundationHeight + s.awningTop + 3 * BuildingRules.Dot;
                b.awnings.Add(new Cover { wall = a.wall, s0 = a.start, s1 = a.end, y1 = top, y0 = top - s.awningDrop - s.valanceHeight - 6 * BuildingRules.Dot });
            }
            foreach (var x in s.roofBoxes) b.roofBoxes.Add(new RoofBox { x = x.center.x, z = x.center.y, w = x.size.x, d = x.size.z });
            return b;
        }

        /// <summary>切妻の家の設定値から。大きさと窓の位置は設定値、作りの数字は rules。</summary>
        public static BuildingShell From(HouseSpec s, BuildingRules r)
        {
            const float D = BuildingRules.Dot;
            var b = new BuildingShell
            {
                rules = r, width = s.width, depth = s.depth, floors = s.floors, floorHeight = s.floorHeight, foundationHeight = s.foundationHeight, wallTop = s.WallTop, wallHigh = s.WallTop, roofRise = s.roofRise,
                foundationP = r.foundationP * D, plinthH = r.plinthH * D, plinthP = r.plinthP * D, beltH = r.beltH * D, beltP = r.beltP * D, gableBandH = r.gableBandH * D, gableBandP = r.gableBandP * D,
                cornerW = r.cornerW * D, cornerP = r.cornerP * D, cornerTop = s.WallTop, recess = r.glassRecess * D, doorRecess = r.doorRecess * D,
                sillP = s.sillProjection, sillT = s.sillThickness, sillE = s.sillExtension, stepDepth = s.doorStepDepth, steps = Mathf.Max(1, s.doorStepCount), treadJoint = true,
            };
            b.gutterY = RoofKit.FasciaTop(s, r) - r.gutterBelowFascia * D; b.eaveBottom = b.gutterY - r.rainBelowGutter * D; b.roofY = b.wallTop;
            foreach (var o in s.openings) { bool door = o.kind == OpeningKind.Door; b.Add(door ? CafeOpeningKind.Door : CafeOpeningKind.Window, o.wall, o.floor, o.center, door ? s.doorSize : s.windowSize, door ? 0f : s.windowSillHeight); }
            return b;
        }
    }
}
