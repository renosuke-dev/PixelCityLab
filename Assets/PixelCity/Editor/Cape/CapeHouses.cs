using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using P = PixelCity.EditorTools.CapePlan;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-31（指示：Phase 4 段2 その2 建物）：岬の家3軒・石の倉庫・低い建物。岬だけの建物で、標準の建物の作り（BuildingRules・BuildingKit）は使わない。
    /// - 場所・大きさ・向きは、割り付けの箱の表（Cape_Layout.txt の「共・建物」の行）。このファイルの Specs には、箱にない数字（扉・窓・瓦の段・煙突・壁の種類）だけを書く。
    /// - 長さはドット（1マス＝128ドット、1P＝54ドット）。建物の座標：x＝棟の向き、z＝奥、y＝高さ。表の面は −z。棟が前後の向きの建物（家3）は、左の妻（−x）が、固定アングルの正面になるように置く。
    /// - 壁に穴はあけない（窓・扉は、壁の前に出した枠と、その中の面）。4つの面・屋根・軒の裏に、絵を貼る。画面で 3画素（5ドット）より細くならないように、枠・桟・柱を 5ドットにしてある。
    /// - 絵は Pipeline/phase4_d2/make_textures.py（Cape1/cape_bld_*）。窓の明かりは、付属の建物と同じ材質（DetailHouse.LitGlass）。
    /// - 建物のまわり：足もとの草・花（草木の表 Cape_Plants.txt の「建物・」の行）、小石、扉の前の細い道（CapeTread）。建物の中の草は、置くときに外す（表の行は、そのまま）。
    /// メニュー「PixelCity > 灯台の岬（Phase 4 段1）> 1b」で建物の Prefab を作り、「2」で岬に入る。建物のない岬は「2l」。
    /// </summary>
    public static class CapeHouses
    {
        const float D = P.D, Per = P.Person;
        /// <summary>建物を入れるか（メニュー「2l」と、前の形の岬を作る「2b〜2k」では、false）。</summary>
        public static bool On = true;
        /// <summary>扉の開く所の高さ（ドット。0.8P）。</summary>
        public const float DoorHigh = 43.2f;

        // ================= 建物の数字 =================
        public enum Side { F, B, L, R }
        /// <summary>壁に付ける物。s＝壁のまん中から、見て右へ（ドット）、y＝下の端、w×h＝開く所の大きさ、nx・ny＝窓の割りの数。</summary>
        public sealed class Open { public char kind; public Side side; public float s, y, w, h, sill = 5.5f; /* 窓台の、壁からの出 */ public int nx, ny, pic; }
        static Open Win(Side d, float s, float y, float w, float h, int nx, int ny) => new Open { kind = 'w', side = d, s = s, y = y, w = w, h = h, nx = nx, ny = ny };
        /// <summary>窓台の出を小さくした窓（家と家の間など、せまい所に向いた面）。</summary>
        static Open Side1(Side d) { var o = Win(d, 0, 20, 20, 21, 2, 2); o.sill = 3.6f; return o; }
        static Open Low(Open o) { o.sill = 3.6f; return o; }
        static Open Arch(Side d, float s, float y, float w, float h) => new Open { kind = 'a', side = d, s = s, y = y, w = w, h = h };
        static Open Vent(Side d, float s, float y) => new Open { kind = 'v', side = d, s = s, y = y, w = 8, h = 7 };
        static Open Door(Side d, float s, int pic) => new Open { kind = 'd', side = d, s = s, y = 3, w = 24, h = DoorHigh, pic = pic };
        static Open Gate(Side d, float s, float w, float h) => new Open { kind = 'g', side = d, s = s, y = 1, w = w, h = h };
        public sealed class Spec { public string row, prefab, tile; public int wall; public float course, eaveOut, vergeOut, foot, footOut; public Vector3 chimney; public Open[] open; public float L, H, eave, top; }
        const int Plaster = 0, Boards = 1, Stone = 2;
        static Spec[] Specs() => new[]
        {
            new Spec { row = "家1", prefab = "Cape_House1", tile = "tile8_slate", course = 8, eaveOut = 5, vergeOut = 7, foot = 12, footOut = 3, chimney = new Vector3(30, 10, 107), open = new[] { Door(Side.F, -30, 0), Win(Side.F, 4, 20, 18, 21, 2, 2), Win(Side.F, 35, 20, 18, 21, 2, 2), Side1(Side.L), Side1(Side.R), Vent(Side.L, 0, 62), Vent(Side.R, 0, 62) } },
            new Spec { row = "家2", prefab = "Cape_House2", tile = "tile8_red", course = 8, eaveOut = 5, vergeOut = 7, foot = 12, footOut = 3, chimney = new Vector3(-28, 10, 107), open = new[] { Win(Side.F, -23, 20, 32, 21, 3, 2), Door(Side.F, 28, 1), Side1(Side.L), Side1(Side.R), Vent(Side.L, 0, 62), Vent(Side.R, 0, 62) } },
            new Spec { row = "家3", prefab = "Cape_House3", tile = "tile10_brown", course = 10, eaveOut = 5, vergeOut = 7, foot = 12, footOut = 3, chimney = new Vector3(8, -26, 103), open = new[] { Win(Side.L, -27, 20, 26, 21, 2, 2), Door(Side.L, 15, 0), Win(Side.F, 0, 20, 20, 21, 2, 2), Win(Side.B, 0, 20, 20, 21, 2, 2), Vent(Side.L, 0, 62), Vent(Side.R, 0, 62) } },
            new Spec { row = "石の倉庫", prefab = "Cape_Warehouse", tile = "tile11_dark", wall = Stone, course = 11, eaveOut = 6, vergeOut = 8, foot = 8, footOut = 3, chimney = new Vector3(56, 26, 168), open = new[] { Gate(Side.F, 0, 72, 66), Win(Side.F, -67, 27, 20, 27, 2, 2), Win(Side.F, 67, 27, 20, 27, 2, 2), Arch(Side.L, 0, 84, 26, 24), Low(Win(Side.L, 0, 30, 24, 24, 2, 2)), /* 段2 その3 D1：大きい扉を、左の妻から、広場に向いた表の面へ（本人の決定）。窓は、扉の両わき。左の妻には、上が丸い窓と、小さい窓 */ Win(Side.R, 0, 30, 24, 24, 2, 2), Win(Side.B, -30, 30, 24, 24, 2, 2), Win(Side.B, 44, 30, 24, 24, 2, 2) } },
            new Spec { row = "低い建物", prefab = "Cape_Shed", tile = "tile6_dark", wall = Boards, course = 6, eaveOut = 4, vergeOut = 5, foot = 17, footOut = 2, open = new[] { Door(Side.F, -24, 0), Win(Side.F, 20, 21, 20, 18, 2, 2), Win(Side.L, 0, 22, 16, 17, 2, 2) } }
        };

        /// <summary>箱の表の1行（建物だけ）。w・d・h・軒は、P から ドットへ直した物。</summary>
        public sealed class Lot { public Spec s; public string name; public Vector2 c; public float y, w, d, ang; public bool turn; Vector2 A => new Vector2(Mathf.Cos(ang * Mathf.Deg2Rad), Mathf.Sin(ang * Mathf.Deg2Rad));
            /// <summary>割り付けの場所 → 箱の中の場所（P。x＝横、y＝奥）。</summary>
            public Vector2 In(Vector2 q) { var e = q - c; return new Vector2(Vector2.Dot(e, A), Vector2.Dot(e, new Vector2(-A.y, A.x))); }
            public Vector2 At(float x, float z) => c + A * x + new Vector2(-A.y, A.x) * z;
            /// <summary>壁の外へ off（P）の線までの距離（中は負）。</summary>
            public float Out(Vector2 q) { var l = In(q); float x = Mathf.Abs(l.x) - w * 0.5f / Per, z = Mathf.Abs(l.y) - d * 0.5f / Per; return x > 0f && z > 0f ? new Vector2(x, z).magnitude : Mathf.Max(x, z); }
            public float Yaw => turn ? P.YawTo(A.x, A.y) : P.YawTo(A.y, -A.x);
            /// <summary>建物の座標（ドット）→ 割り付けの場所。</summary>
            public Vector2 Local(float x, float z) => turn ? At(-z / Per, x / Per) : At(x / Per, z / Per);
            public (Vector2 at, Vector2 outward) Foot(Side side, float along, float off) { var p = Frame(s, side, along, 0f, off); var q = Frame(s, side, along, 0f, off + 54f); Vector2 a = Local(p.x, p.z), b = Local(q.x, q.z); return (a, (b - a).normalized); }
        }
        static List<Lot> _lots;
        public static List<Lot> Lots
        {
            get
            {
                if (_lots != null) return _lots; float F(string v) => float.Parse(v, CultureInfo.InvariantCulture); var rows = File.ReadAllLines(CapeBuilder.Folder + "/Cape_Layout.txt").Where(l => l.StartsWith("共\t建物\t")).Select(l => l.Split('\t')).ToDictionary(c => c[2]); var o = new List<Lot>();
                foreach (var s in Specs()) { var c = rows[s.row]; bool turn = c[10] == "2"; float w = F(c[6]) * Per, d = F(c[7]) * Per; s.L = turn ? d : w; s.H = turn ? w : d; s.top = F(c[8]) * Per; s.eave = F(c[11]) * Per; o.Add(new Lot { s = s, name = s.row, c = new Vector2(F(c[3]), F(c[4])), y = F(c[5]), w = w, d = d, ang = F(c[9]), turn = turn }); }
                return _lots = o;
            }
        }

        // ================= 形 =================
        const int MWall = 0, MFoot = 1, MWood = 2, MTile = 3, MGlass = 4, MCap = 5, MBrick = 6, MDoor = 7, MBlack = 8, MQuoin = 9, MBoard = 10, Subs = 11;
        static Material Lit(string name, string tex, float r = 1f, float g = 1f, float b = 1f) => CornerBuilder.Lit("Cape1/M_Cape_Bld_" + name, tex, new Color(r, g, b), 0.1f);
        static Material[] Mats(Spec s)
        {
            var m = new Material[Subs]; m[MWall] = s.wall == Stone ? Lit("Stone", "Cape1/cape_bld_stone.png") : s.wall == Boards ? Lit("Boards", "Cape1/cape_bld_boards.png") : Lit("Plaster", "Cape1/cape_bld_plaster.png"); m[MFoot] = Lit("Stone", "Cape1/cape_bld_stone.png"); m[MWood] = Lit("Beam", "Cape1/cape_bld_beam.png"); m[MTile] = Lit("Roof_" + s.tile, $"Cape1/cape_bld_{s.tile}.png"); m[MGlass] = DetailHouse.LitGlass(); m[MCap] = Lit("Cap", "Cape1/cape_bld_cap.png");
            m[MBrick] = Lit("Brick", "DensitySample2/ds2_chimney_brick.png"); m[MBlack] = AssetDatabase.LoadAssetAtPath<Material>(PixelAssetUtil.MaterialFolder + "/M_Sea2_BlackMetal.mat"); m[MQuoin] = Lit("Quoin", "Cape1/cape_quaywall.png", 1f, 0.97f, 0.92f); m[MBoard] = m[MWood];
            var d = Lit("Doors", "Cape1/cape_bld_doors.png"); d.SetTexture("_EmissionMap", AssetDatabase.LoadAssetAtPath<Texture2D>(PixelAssetUtil.TextureFolder + "/Cape1/cape_bld_doors_glow.png")); d.SetColor("_EmissionColor", TownEffectsBuilder.GlowIntensity); d.EnableKeyword("_EMISSION"); d.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive; EditorUtility.SetDirty(d); m[MDoor] = d; return m;
        }

        /// <summary>壁の座標（side、まん中から右へ s、高さ y、外へ off）→ 建物の座標（ドット）。</summary>
        static Vector3 Frame(Spec b, Side side, float s, float y, float off) => side == Side.F ? new Vector3(s, y, -b.H * 0.5f - off) : side == Side.B ? new Vector3(-s, y, b.H * 0.5f + off) : side == Side.L ? new Vector3(-b.L * 0.5f - off, y, -s) : new Vector3(b.L * 0.5f + off, y, s);
        static Vector3 Normal(Side side) => side == Side.F ? Vector3.back : side == Side.B ? Vector3.forward : side == Side.L ? Vector3.left : Vector3.right;
        static Vector3 Right(Side side) => side == Side.F ? Vector3.right : side == Side.B ? Vector3.left : side == Side.L ? Vector3.back : Vector3.forward;

        sealed class Maker
        {
            readonly Spec b; public readonly PixelMeshBuilder m = new PixelMeshBuilder(Subs); readonly System.Random g; int plank;
            public Maker(Spec s, Material[] mats) { b = s; g = new System.Random(s.prefab.Sum(c => c) * 31); for (int i = 0; i < Subs; i++) if (i != MGlass && i != MDoor && i != MBlack && mats[i] != null) m.SetUvScale(i, PixelAssetUtil.UvScaleFor(mats[i])); }
            /// <summary>4点の面。点も UV も、ドット。</summary>
            public void Q(int sub, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector2 u0, Vector2 u1, Vector2 u2, Vector2 u3, Vector3 n) { float k = sub == MGlass || sub == MDoor || sub == MBlack ? 1f : D; m.AddQuadFacing(sub, p0 * D, p1 * D, p2 * D, p3 * D, u0 * k, u1 * k, u2 * k, u3 * k, n); }
            Vector3 A(Side side, float s, float y, float off) => Frame(b, side, s, y, off);

            /// <summary>壁に沿った箱（うしろの面は、なし）。木は、長い向きに木目が通るように、板1枚ぶんの絵を貼る。</summary>
            public void Block(int sub, Side side, float s0, float s1, float y0, float y1, float o0, float o1, bool ends = true, bool bottom = true)
            {
                Vector3 n = Normal(side), r = Right(side); bool wood = sub == MWood, tall = y1 - y0 >= s1 - s0; float k = wood ? 8f * (plank++ * 5 % 12) + 1.2f : 0f, sh = wood ? g.Next(96) : 0f;
                Vector2 U(float s, float y, float o, int face) { if (!wood) return face == 0 ? new Vector2(s, y) : face == 1 ? new Vector2(o + s, y) : new Vector2(s, y1 + o); float across = face == 0 ? (tall ? s - s0 : y - y0) : o - o0, along = tall ? (face == 2 ? s - s0 : y) : (face == 1 ? y - y0 : s); return new Vector2(k + Mathf.Min(across, 6.4f), along + sh); }
                Q(sub, A(side, s0, y0, o1), A(side, s0, y1, o1), A(side, s1, y1, o1), A(side, s1, y0, o1), U(s0, y0, o1, 0), U(s0, y1, o1, 0), U(s1, y1, o1, 0), U(s1, y0, o1, 0), n);
                if (ends) { Q(sub, A(side, s0, y0, o0), A(side, s0, y1, o0), A(side, s0, y1, o1), A(side, s0, y0, o1), U(s0, y0, o0, 1), U(s0, y1, o0, 1), U(s0, y1, o1, 1), U(s0, y0, o1, 1), -r); Q(sub, A(side, s1, y0, o0), A(side, s1, y1, o0), A(side, s1, y1, o1), A(side, s1, y0, o1), U(s1, y0, o0, 1), U(s1, y1, o0, 1), U(s1, y1, o1, 1), U(s1, y0, o1, 1), r); }
                Q(sub, A(side, s0, y1, o0), A(side, s0, y1, o1), A(side, s1, y1, o1), A(side, s1, y1, o0), U(s0, y1, o0, 2), U(s0, y1, o1, 2), U(s1, y1, o1, 2), U(s1, y1, o0, 2), Vector3.up); if (bottom) Q(sub, A(side, s0, y0, o0), A(side, s0, y0, o1), A(side, s1, y0, o1), A(side, s1, y0, o0), U(s0, y1, o0, 2), U(s0, y1, o1, 2), U(s1, y1, o1, 2), U(s1, y1, o0, 2), Vector3.down);
            }
            /// <summary>壁の前の、ななめの棒（妻の筋かい）。a→c は（s, y）。</summary>
            void Brace(Side side, Vector2 a, Vector2 c, float w, float off)
            {
                Vector2 t = (c - a).normalized, u = new Vector2(-t.y, t.x) * (w * 0.5f); float l = (c - a).magnitude, k = 8f * (plank++ * 5 % 12) + 1.2f; Vector3 V(Vector2 p, float o) => A(side, p.x, p.y, o); Q(MWood, V(a - u, off), V(a + u, off), V(c + u, off), V(c - u, off), new Vector2(k, 0), new Vector2(k + 6, 0), new Vector2(k + 6, l), new Vector2(k, l), Normal(side)); foreach (float q in new[] { -1f, 1f }) Q(MWood, V(a + u * q, 0), V(a + u * q, off), V(c + u * q, off), V(c + u * q, 0), new Vector2(k, 0), new Vector2(k + 2, 0), new Vector2(k + 2, l), new Vector2(k, l), (V(a + u * q, 0) - V(a, 0)).normalized);
            }
            void Sprite(Side side, float s0, float s1, float y0, float y1, float off, Rect px) { Vector2 T(float x, float y) => new Vector2((px.x + px.width * x) / 128f, 1f - (px.y + px.height * (1f - y)) / 128f); Q(MDoor, A(side, s0, y0, off), A(side, s0, y1, off), A(side, s1, y1, off), A(side, s1, y0, off), T(0, 0), T(0, 1), T(1, 1), T(1, 0), Normal(side)); }

            float Rise => b.top - 4f - Tv - b.eave; const float Tv = 4f; /// <summary>屋根の下の面の傾き（高さ÷奥行き）。</summary>
            float Pitch => Rise / (b.H * 0.5f);
            float Half(Side side) => (side == Side.L || side == Side.R ? b.H : b.L) * 0.5f;
            static bool Gable(Side s) => s == Side.L || s == Side.R; static readonly Side[] All = { Side.F, Side.B, Side.L, Side.R };

            public void Walls()
            {
                foreach (var d in All)
                {
                    float h = Half(d), sh = ((int)d) * 37f; Vector2 U(float s, float y) => new Vector2(s + sh, y); var n = Normal(d); const float from = 0f; Q(MWall, A(d, -h, from, 0), A(d, -h, b.eave, 0), A(d, h, b.eave, 0), A(d, h, from, 0), U(-h, from), U(-h, b.eave), U(h, b.eave), U(h, from), n);
                    if (Gable(d)) { float k = PixelScale; m.AddTriangle(MWall, A(d, -h, b.eave, 0) * D, A(d, 0, b.eave + Rise, 0) * D, A(d, h, b.eave, 0) * D, U(-h, b.eave) * k, U(0, b.eave + Rise) * k, U(h, b.eave) * k, n); }
                    // 土台：壁より前に出た石。扉の所は、あける
                    var cut = b.open.Where(o => o.side == d && (o.kind == 'd' || o.kind == 'g')).Select(o => (a: o.s - o.w * 0.5f - 5f, c: o.s + o.w * 0.5f + 5f)).OrderBy(o => o.a).ToList(); float at = -h - b.footOut; foreach (var (a, c) in cut) { Block(MFoot, d, at, a, -5f, b.foot, 0, b.footOut, true, false); at = c; } Block(MFoot, d, at, h + b.footOut, -5f, b.foot, 0, b.footOut, true, false);
                    if (b.wall == Stone)
                    {
                        // 角の大きい石：長い・短いを、交互に。となりの面とは、逆
                        int i = 0; for (float y = b.foot; y < b.eave - 3f; y += 12f, i++) { float w = (i % 2 == 0) == Gable(d) ? 17f : 10f, y1 = Mathf.Min(b.eave - 1f, y + 11.4f); foreach (int q in new[] { -1, 1 }) Block(MQuoin, d, q < 0 ? -h - 2f : h - w, q < 0 ? -h + w : h + 2f, y, y1, 0, 2f); }
                        continue;
                    }
                    // 木の柱と梁：角の柱、軒の梁。妻は、梁・まん中の束・筋かい
                    foreach (int q in new[] { -1, 1 }) Block(MWood, d, q < 0 ? -h - 1.8f : h - 5f, q < 0 ? -h + 5f : h + 1.8f, b.foot, b.eave - (Gable(d) ? 0f : 1f), 0, 1.8f, true, false); if (!Gable(d)) { Block(MWood, d, -h, h, b.eave - 5.5f, b.eave - 0.5f, 0, 1.6f, false); continue; }
                    Block(MWood, d, -h - 1.8f, h + 1.8f, b.eave - 3.2f, b.eave + 2.6f, 0, 2.2f); if (b.wall == Boards) continue; var v = b.open.FirstOrDefault(o => o.side == d && o.kind == 'v'); float vt = v != null ? v.y + v.h + 5f : b.eave; if (b.eave + Rise - 5f - vt > 3f) Block(MWood, d, -2.6f, 2.6f, vt, b.eave + Rise - 4f, 0, 1.8f, true, false); foreach (int q in new[] { -1, 1 }) Brace(d, new Vector2(q * h * 0.62f, b.eave + 2f), new Vector2(q * h * 0.30f, b.eave + Rise * 0.62f), 5f, 1.7f);
                }
            }
            static float PixelScale => D;

            public void Openings()
            {
                foreach (var o in b.open)
                {
                    var d = o.side; float a = o.s - o.w * 0.5f, c = o.s + o.w * 0.5f, y0 = o.y, y1 = o.y + o.h; const float F = 5f; // F：枠の太さ
                    void Pane(float s0, float s1, float ya, float yb) => Q(MGlass, A(d, s0, ya, 0.9f), A(d, s0, yb, 0.9f), A(d, s1, yb, 0.9f), A(d, s1, ya, 0.9f), new Vector2((s0 - a) / o.w, 0.12f + 0.62f * (ya - y0) / o.h), new Vector2((s0 - a) / o.w, 0.12f + 0.62f * (yb - y0) / o.h), new Vector2((s1 - a) / o.w, 0.12f + 0.62f * (yb - y0) / o.h), new Vector2((s1 - a) / o.w, 0.12f + 0.62f * (ya - y0) / o.h), Normal(d));
                    switch (o.kind)
                    {
                        case 'w':
                            Pane(a, c, y0, y1); { const float T = 5f, Th = 5.8f; float pw = (o.w - (o.nx - 1) * T) / o.nx, ph = (o.h - (o.ny - 1) * Th) / o.ny; /* 見下ろし 30° なので、横の桟は、縦の桟より太くしないと 3画素にならない */ for (int i = 1; i < o.nx; i++) { float s = a + i * pw + (i - 1) * T; Block(MWood, d, s, s + T, y0, y1, 0.9f, 2.4f); } for (int i = 1; i < o.ny; i++) { float y = y0 + i * ph + (i - 1) * Th; Block(MWood, d, a, c, y, y + Th, 0.9f, 2.2f); } }
                            foreach (var (s0, s1) in new[] { (a - F, a), (c, c + F) }) Block(MWood, d, s0, s1, y0, y1, 0, 3.4f); bool st = b.wall == Stone; Block(st ? MQuoin : MWood, d, a - F - 2f, c + F + 2f, y1, y1 + (st ? 7f : 5.8f), 0, st ? 3.6f : 4.2f); Block(st ? MQuoin : MWood, d, a - F - 2.5f, c + F + 2.5f, y0 - 5.8f, y0, 0, o.sill); break;
                        case 'v': Q(MBlack, A(d, a, y0, 0.8f), A(d, a, y1, 0.8f), A(d, c, y1, 0.8f), A(d, c, y0, 0.8f), Vector2.zero, Vector2.up, Vector2.one, Vector2.right, Normal(d)); foreach (var (s0, s1) in new[] { (a - F, a), (c, c + F) }) Block(MWood, d, s0, s1, y0, y1, 0, 2.6f); Block(MWood, d, a - F - 1f, c + F + 1f, y1, y1 + F, 0, 3f); Block(MWood, d, a - F - 1f, c + F + 1f, y0 - F, y0, 0, 3f); break;
                        case 'd':
                            Sprite(d, a, c, y0, y1, 1.0f, new Rect(o.pic == 0 ? 76 : 102, 0, 24, 44)); foreach (var (s0, s1) in new[] { (a - F, a), (c, c + F) }) Block(MWood, d, s0, s1, -2f, y1, 0, 3.8f, true, false); Block(MWood, d, a - F - 2f, c + F + 2f, y1, Mathf.Min(y1 + 5.8f, b.eave - 0.5f), 0, 4.6f); Block(MFoot, d, a - F - 1f, c + F + 1f, -5f, y0, 0, StepOut, true, false); break;
                        case 'g':
                            Sprite(d, a, c, y0, y1, 1.0f, new Rect(0, 0, 72, 66)); foreach (var (s0, s1) in new[] { (a - 7f, a), (c, c + 7f) }) Block(MWood, d, s0, s1, -2f, y1, 0, 3.6f, true, false); Block(MWood, d, a - 13f, c + 13f, y1, y1 + 8f, 0, 4.8f); Block(MFoot, d, a - 7f, c + 7f, -5f, y0, 0, 4f, true, false); break;
                        case 'a':
                        {
                            // 上が丸い窓：四角い所の上に、半円。まわりは石
                            float r = o.w * 0.5f, ys = y1 - r; const int N = 10; Vector2 E(int i, float q) { float t = Mathf.PI * i / N; return new Vector2(o.s - Mathf.Cos(t) * q, ys + Mathf.Sin(t) * q); } Vector2 T(Vector2 p) => new Vector2((p.x - a) / o.w, 0.12f + 0.62f * (p.y - y0) / o.h); Vector3 V(Vector2 p, float f) => A(d, p.x, p.y, f);
                            Pane(a, c, y0, ys); for (int i = 0; i < N; i++) { Vector2 c0 = new Vector2(o.s, ys), e0 = E(i, r), e1 = E(i + 1, r); m.AddTriangle(MGlass, V(c0, 0.9f) * D, V(e0, 0.9f) * D, V(e1, 0.9f) * D, T(c0), T(e0), T(e1), Normal(d)); }
                            Block(MWood, d, o.s - 2.5f, o.s + 2.5f, y0, y1, 0.9f, 2.4f); Block(MWood, d, a, c, ys - 2.9f, ys + 2.9f, 0.9f, 2.2f); foreach (var (s0, s1) in new[] { (a - 6f, a), (c, c + 6f) }) Block(MQuoin, d, s0, s1, y0, ys, 0, 3.4f); Block(MQuoin, d, a - 8.5f, c + 8.5f, y0 - F, y0, 0, 5.5f);
                            for (int i = 0; i < N; i++) { Vector2 i0 = E(i, r), i1 = E(i + 1, r), o0 = E(i, r + 6.5f), o1 = E(i + 1, r + 6.5f); float f = i % 2 == 0 ? 3.4f : 3.0f, u = i * 9f; Q(MQuoin, V(i0, f), V(o0, f), V(o1, f), V(i1, f), new Vector2(u, 13), new Vector2(u, 19.5f), new Vector2(u + 6, 19.5f), new Vector2(u + 6, 13), Normal(d)); var nn = V((o0 + o1) * 0.5f, 0) - V(new Vector2(o.s, ys), 0); Q(MQuoin, V(o0, 0), V(o0, f), V(o1, f), V(o1, 0), new Vector2(u, 13), new Vector2(u, 16), new Vector2(u + 6, 16), new Vector2(u + 6, 13), nn); Q(MQuoin, V(i0, 0.9f), V(i0, f), V(i1, f), V(i1, 0.9f), new Vector2(u, 13), new Vector2(u, 16), new Vector2(u + 6, 16), new Vector2(u + 6, 13), -nn); } break;
                        }
                    }
                }
            }
            public const float StepOut = 9f;

            /// <summary>屋根の瓦の段の数（下の面の、軒の先から棟まで）。</summary>
            public float Slope => (b.H * 0.5f + b.eaveOut) * Mathf.Sqrt(1f + Pitch * Pitch);
            public int Courses => Mathf.CeilToInt((Slope - 3f) / b.course);
            public void Roof()
            {
                float half = b.H * 0.5f, zo = half + b.eaveOut, xe = b.L * 0.5f + b.vergeOut, len = Slope; foreach (int q in new[] { -1, 1 }) // −1＝表（−z）
                {
                    Vector3 up = new Vector3(0, Pitch, -q).normalized, n = new Vector3(0, 1f, q * Pitch).normalized, edge = new Vector3(0, b.eave - b.eaveOut * Pitch, q * zo), Out = new Vector3(0, 0, q); float th = Tv * n.y; Vector3 V(float x, float p, float h) => edge + Vector3.right * x + up * p + n * h; float sh = q < 0 ? 0f : b.course * 3f;
                    // 軒の裏（壁の外だけ）と、妻の側の出
                    Vector2 W(float x, float p) => new Vector2(x * 0.5f, p); float pw = b.eaveOut * Mathf.Sqrt(1f + Pitch * Pitch); Q(MBoard, V(-xe, 0, 0), V(-xe, pw, 0), V(xe, pw, 0), V(xe, 0, 0), W(-xe, 0), W(-xe, pw), W(xe, pw), W(xe, 0), -n); foreach (int e in new[] { -1, 1 }) Q(MBoard, V(e * b.L * 0.5f, pw, 0), V(e * b.L * 0.5f, len, 0), V(e * xe, len, 0), V(e * xe, pw, 0), W(0, pw), W(0, len), W(16, len), W(16, pw), -n);
                    // 瓦：1段ずつ、下の端が 1.2 浮いた板
                    const float Lip = 1.2f; for (int i = 0; i * b.course < len - 0.5f; i++) { float p0 = i * b.course, p1 = Mathf.Min(len, p0 + b.course), c = b.course; Q(MTile, V(-xe, p0, th + Lip), V(-xe, p1, th), V(xe, p1, th), V(xe, p0, th + Lip), new Vector2(-xe + sh, i * c), new Vector2(-xe + sh, i * c + p1 - p0), new Vector2(xe + sh, i * c + p1 - p0), new Vector2(xe + sh, i * c), n); Q(MTile, V(-xe, p0, i == 0 ? 0 : th), V(-xe, p0, th + Lip), V(xe, p0, th + Lip), V(xe, p0, i == 0 ? 0 : th), new Vector2(-xe + sh, i * c + 2f), new Vector2(-xe + sh, i * c + 3f), new Vector2(xe + sh, i * c + 3f), new Vector2(xe + sh, i * c + 2f), Out - Vector3.up * 0.2f); }
                    // 軒の先の板（鼻隠し）、けらばの板（破風）と、けらばの瓦
                    float k = 8f * (3 + q) + 1.2f; Q(MWood, V(-xe, -0.4f, -3.6f), V(-xe, -0.4f, 1.6f), V(xe, -0.4f, 1.6f), V(xe, -0.4f, -3.6f), new Vector2(k, -xe), new Vector2(k + 5, -xe), new Vector2(k + 5, xe), new Vector2(k, xe), Out); Q(MWood, V(-xe, 1.8f, -3.6f), V(-xe, 1.8f, 0f), V(xe, 1.8f, 0f), V(xe, 1.8f, -3.6f), new Vector2(k, -xe), new Vector2(k + 5, -xe), new Vector2(k + 5, xe), new Vector2(k, xe), -Out); Q(MWood, V(-xe, -0.4f, -3.6f), V(-xe, 1.8f, -3.6f), V(xe, 1.8f, -3.6f), V(xe, -0.4f, -3.6f), new Vector2(k, -xe), new Vector2(k + 3, -xe), new Vector2(k + 3, xe), new Vector2(k, xe), Vector3.down);
                    foreach (int e in new[] { -1, 1 })
                    {
                        var ex = Vector3.right * e; void Bar(int sub, float x0, float x1, float p0, float p1, float h0, float h1, float u, float v) // 屋根の傾きに沿った箱（x0 が内、x1 が外）
                        {
                            Vector2 T(float a, float c) => sub == MWood ? new Vector2(u + Mathf.Min(a, 6.4f), v + c) : new Vector2(u + c, v + a); float w = Mathf.Abs(x1 - x0), t = h1 - h0; Q(sub, V(x1, p0, h0), V(x1, p0, h1), V(x1, p1, h1), V(x1, p1, h0), T(0, p0), T(t, p0), T(t, p1), T(0, p1), ex); Q(sub, V(x0, p0, h0), V(x0, p0, h1), V(x0, p1, h1), V(x0, p1, h0), T(0, p0), T(t, p0), T(t, p1), T(0, p1), -ex); Q(sub, V(x0, p0, h1), V(x1, p0, h1), V(x1, p1, h1), V(x0, p1, h1), T(0, p0), T(w, p0), T(w, p1), T(0, p1), n); Q(sub, V(x0, p0, h0), V(x1, p0, h0), V(x1, p1, h0), V(x0, p1, h0), T(0, p0), T(w, p0), T(w, p1), T(0, p1), -n); Q(sub, V(x0, p0, h0), V(x0, p0, h1), V(x1, p0, h1), V(x1, p0, h0), T(0, 0), T(t, 0), T(t, 2), T(0, 2), -up); Q(sub, V(x0, p1, h0), V(x0, p1, h1), V(x1, p1, h1), V(x1, p1, h0), T(0, 0), T(t, 0), T(t, 2), T(0, 2), up);
                        }
                        Bar(MWood, e * (xe - 2f), e * (xe + 0.6f), 0f, len, -3.5f, 2f, 8f * (5 + e) + 1.2f, 0f); int nCap = Mathf.CeilToInt((len - 2f) / b.course); for (int i = 0; i < nCap; i++) { float p0 = i * b.course - (i == 0 ? 1f : 0f), p1 = Mathf.Min(len, (i + 1) * b.course - 0.2f), lift = g.Next(3) * 0.35f; Bar(MCap, e * (xe - 5.2f), e * (xe + 1.8f), p0, p1, 1.6f, th + 3.4f + lift, 8f * g.Next(16) - p0, 8f * g.Next(2)); }
                    }
                }
                // 棟の瓦：9ドットの長さの箱（上が、少しせまい）
                float top = b.top, y0 = top - 7.5f, cx = -xe - 2f; int no = Mathf.RoundToInt((2f * xe + 4f) / 9f); float cl = (2f * xe + 4f) / no; for (int i = 0; i < no; i++) { float x0 = cx + i * cl, x1 = x0 + cl - 0.2f, y1 = top - (i % 2) * 0.7f, w0 = 6f, w1 = 3.6f, u = 8f * g.Next(16); Vector2 T(float x, float y) => new Vector2(u + x, y); foreach (int q in new[] { -1, 1 }) Q(MCap, new Vector3(x0, y0, q * w0), new Vector3(x0, y1, q * w1), new Vector3(x1, y1, q * w1), new Vector3(x1, y0, q * w0), T(0, 0), T(0, 7), T(cl, 7), T(cl, 0), new Vector3(0, 0.3f, q)); Q(MCap, new Vector3(x0, y1, -w1), new Vector3(x0, y1, w1), new Vector3(x1, y1, w1), new Vector3(x1, y1, -w1), T(0, 8), T(0, 15), T(cl, 15), T(cl, 8), Vector3.up); foreach (var (x, e) in new[] { (x0, -1), (x1, 1) }) Q(MCap, new Vector3(x, y0, -w0), new Vector3(x, y1, -w1), new Vector3(x, y1, w1), new Vector3(x, y0, w0), T(0, 0), T(0, 7), T(7, 7), T(7, 0), Vector3.right * e); }
            }

            public void Chimney()
            {
                if (b.chimney == Vector3.zero) return; float cx = b.chimney.x, cz = b.chimney.y, yt = b.chimney.z, w = b.wall == Stone ? 10f : 8f, yb = b.eave; int body = b.wall == Stone ? MQuoin : MBrick; void Box(int sub, float r, float r2, float a, float c, bool cap, bool under) { foreach (var (n, t) in new[] { (Vector3.back, Vector3.right), (Vector3.forward, Vector3.left), (Vector3.left, Vector3.back), (Vector3.right, Vector3.forward) }) { var o = new Vector3(cx, 0, cz) + n * r; Q(sub, o - t * r + Vector3.up * a, o - t * r + Vector3.up * c, o + t * r + Vector3.up * c, o + t * r + Vector3.up * a, new Vector2(-r, a), new Vector2(-r, c), new Vector2(r, c), new Vector2(r, a), n); if (r2 > 0) foreach (float y in under ? new[] { a, c } : new[] { c }) Q(sub, o - t * r + Vector3.up * y, new Vector3(cx, y, cz) + n * r2 - t * r2, new Vector3(cx, y, cz) + n * r2 + t * r2, o + t * r + Vector3.up * y, new Vector2(-r, y), new Vector2(-r2, y + r - r2), new Vector2(r2, y + r - r2), new Vector2(r, y), y == a ? Vector3.down : Vector3.up); } if (cap) Q(MBlack, new Vector3(cx - r2, c - 2.5f, cz - r2), new Vector3(cx - r2, c - 2.5f, cz + r2), new Vector3(cx + r2, c - 2.5f, cz + r2), new Vector3(cx + r2, c - 2.5f, cz - r2), Vector2.zero, Vector2.up, Vector2.one, Vector2.right, Vector3.up); }
                Box(body, w, 0, yb, yt - 5.5f, false, false); Box(body, w + 1.6f, w - 1f, yt - 9.5f, yt - 5.5f, false, true); Box(MCap, w + 3f, w - 3.6f, yt - 5.5f, yt, true, true); // 上の縁：太さ 5.5、幅 6.6
                foreach (var (n, t) in new[] { (Vector3.back, Vector3.right), (Vector3.forward, Vector3.left), (Vector3.left, Vector3.back), (Vector3.right, Vector3.forward) }) { float r2 = w - 3.6f; var o = new Vector3(cx, 0, cz) + n * r2; Q(MBlack, o - t * r2 + Vector3.up * (yt - 2.5f), o - t * r2 + Vector3.up * yt, o + t * r2 + Vector3.up * yt, o + t * r2 + Vector3.up * (yt - 2.5f), Vector2.zero, Vector2.up, Vector2.one, Vector2.right, -n); }
            }
        }

        [MenuItem("PixelCity/灯台の岬（Phase 4 段1）/1b 家3軒・石の倉庫・低い建物を作る")] static void M1b() { string s; using (new CapeSaveGuard()) { EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); s = BuildAll(); AssetDatabase.SaveAssets(); } Debug.Log("[PixelCity] " + s); }
        /// <summary>5つの建物の Prefab を作り直す。</summary>
        public static string BuildAll()
        {
            _lots = null; DetailHouse.Folders(); var sb = new StringBuilder("建物："); foreach (var l in Lots)
            {
                var s = l.s; var mats = Mats(s); var k = new Maker(s, mats); k.Walls(); k.Openings(); k.Roof(); k.Chimney(); var used = k.m.KeepUsed(mats); var mesh = PixelAssetUtil.SaveMesh(k.m, $"{CapeBuilder.Folder}/{s.prefab}_Mesh.asset"); PixelAssetUtil.SavePrefab($"{PixelAssetUtil.PrefabFolder}/{s.prefab}.prefab", mesh, used, root => { });
                sb.Append($"{l.name} 三角形 {mesh.triangles.Length / 3}・材質 {used.Length}・瓦の段 {k.Courses}（流れ {k.Slope:F0}ドット）、");
            }
            return sb.ToString();
        }

        // ================= 岬に置く =================
        public const string Pebbles = "建物の足もとの小石", Greens = "建物の足もとの草花";
        public static string ObjectName(Lot l) => l.name + " " + l.s.prefab;
        /// <summary>開いているシーンに、建物があるか。</summary>
        public static bool Here => GameObject.Find("建物/" + ObjectName(Lots[0])) != null;
        public static bool Own(string row) => row.StartsWith("建物・");

        public static string Put(Func<string, Transform> root, Action<string, int> count)
        {
            foreach (var l in Lots) { var g = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/{l.s.prefab}.prefab") ?? throw new InvalidOperationException("建物の Prefab がない（メニュー 1b を先に）：" + l.s.prefab)); g.name = ObjectName(l); g.transform.SetParent(root("建物"), false); g.transform.SetPositionAndRotation(P.W(l.c, l.y), Quaternion.Euler(0, l.Yaw, 0)); count("建物（段2 その2）", 1); }
            // 小石
            var mat = Lit("Stone", "Cape1/cape_bld_stone.png"); var b = new PixelMeshBuilder(1); b.SetUvScale(0, PixelAssetUtil.UvScaleFor(mat)); var rng = new System.Random(20261231); int n = 0; foreach (var (q, y, _) in Around(rng, 0.36f, 5f, 12f)) { float w = 3f + (float)rng.NextDouble() * 4f, h = w * 0.55f, t = w * 0.62f; b.SetTransform(Matrix4x4.TRS(P.W(q, y), Quaternion.Euler(0, rng.Next(360), 0), Vector3.one)); float u = rng.Next(128), v = rng.Next(16) * 8f; Vector2 T(float a, float c) => new Vector2(u + a, v + 1f + c) * D; Vector3 V(float a, float c, float e) => new Vector3(a, c, e) * D; var up = Vector3.up; for (int i = 0; i < 4; i++) { Quaternion r = Quaternion.Euler(0, i * 90, 0); b.AddQuad(0, r * V(-w * 0.5f, -1f, -w * 0.5f), r * V(-t * 0.5f, h, -t * 0.5f), r * V(t * 0.5f, h, -t * 0.5f), r * V(w * 0.5f, -1f, -w * 0.5f), T(0, 0), T(0, h), T(w, h), T(w, 0), up, up, up, up, r * Vector3.back + Vector3.up * 0.3f); } b.AddQuadFacing(0, V(-t * 0.5f, h, -t * 0.5f), V(-t * 0.5f, h, t * 0.5f), V(t * 0.5f, h, t * 0.5f), V(t * 0.5f, h, -t * 0.5f), T(0, 0), T(0, t), T(t, t), T(t, 0), Vector3.up); n++; }
            b.SetTransform(null); var o = new GameObject(Pebbles); o.transform.SetParent(root("草と花"), false); o.AddComponent<MeshFilter>().sharedMesh = PixelAssetUtil.SaveMesh(b, $"{CapeBuilder.Folder}/{Pebbles}_Mesh.asset"); o.AddComponent<MeshRenderer>().sharedMaterial = mat; count(Pebbles, n);
            return CapePlants.PutExtra(root, Greens, Own, Plan, root("崖").GetComponentsInChildren<MeshFilter>().Select(f => f.sharedMesh), count, e => !Blocked(e.Q, e.y)); // 表の行は、そのまま。扉の前と、扉の前の短い道に当たる行は、置かない（段2 その3）
        }

        /// <summary>建物の足もとの点：壁に沿って、gap（P）ほどの間で。扉の前・となりの建物とのせまい間は、除く。off0〜off1（ドット）＝土台の外への出。</summary>
        static IEnumerable<(Vector2 q, float y, float deg)> Around(System.Random g, float gap, float off0, float off1)
        {
            float R(float a, float b) => a + (float)g.NextDouble() * (b - a); foreach (var l in Lots) foreach (Side d in Enum.GetValues(typeof(Side)))
            {
                float h = (d == Side.L || d == Side.R ? l.s.H : l.s.L) * 0.5f; for (float s = -h + R(0f, gap * Per); s < h + 2f; s += gap * Per * R(0.55f, 1.45f)) { var (q, o) = l.Foot(d, s, l.s.footOut + R(off0, off1)); float deg = Mathf.Atan2(o.y, o.x) * Mathf.Rad2Deg; if (Free(q, l, 3f)) yield return (q, l.y, deg); }
            }
        }
        /// <summary>扉の前（左右 6ドット広く、前 0.6P）か、扉の前の短い道の上か。</summary>
        static bool Blocked(Vector2 q, float y) { foreach (var l in Lots) if (l.y == y) foreach (var o in l.s.open.Where(o => o.kind == 'd' || o.kind == 'g')) { var (a, n) = l.Foot(o.side, o.s, 0f); var e = q - a; float t = Vector2.Dot(e, n); if (t > -0.1f && t < 0.6f && Mathf.Abs(e.x * n.y - e.y * n.x) < (o.w * 0.5f + 6f) / Per) return true; } return y == P.Mid && Trails.Any(t => t.line.Any(p => (p - q).magnitude < 0.26f)); }
        /// <summary>足もとの草・石を置いてよい所か：扉の前（左右 9ドット広く、前 0.9P）、細い道、ほかの建物の近く（0.5P）、段の外は、だめ。</summary>
        static bool Free(Vector2 q, Lot own, float margin)
        {
            foreach (var l in Lots) { if (l != own && l.Out(q) < 0.55f) return false; foreach (var o in l.s.open.Where(o => o.kind == 'd' || o.kind == 'g')) { var (a, n) = l.Foot(o.side, o.s, 0f); var e = q - a; if (Vector2.Dot(e, n) < 0.9f && Vector2.Dot(e, n) > -0.1f && Mathf.Abs(e.x * n.y - e.y * n.x) < (o.w * 0.5f + 9f) / Per) return false; } }
            if (own.y == P.Mid) return P.EdgeDist(P.MidP, q) > 0.2f && Trails.All(t => t.line.All(p => (p - q).magnitude > 0.30f)); return P.Inside(P.QuayP, q) && P.EdgeDist(P.QuayP, q) > 0.3f;
        }
        /// <summary>足もとの草・花の行（草木の表に書く。乱数の種は固定）。</summary>
        static List<CapePlants.Row> Plan()
        {
            var g = new System.Random(20261231); var o = new List<CapePlants.Row>(); int i = 0; foreach (var (q, y, deg) in Around(g, 0.24f, 3f, 8f)) { bool quay = y == P.Quay; double u = g.NextDouble(); if (quay && u < 0.72) continue; double k = g.NextDouble(); string n = k < 0.62 ? "草" : k < 0.74 ? "しだ" : k < 0.86 ? "白い花" : "花"; o.Add(new CapePlants.Row { kind = "棚の株", name = "建物・" + n, r = q.x, f = q.y, y = y, a = deg, b = (float)g.NextDouble() * 0.7f, c = g.Next(4), d = g.Next(2), seed = 71000 + i++ }); } return o;
        }

        // ================= まわりの物が、建物をよける =================
        /// <summary>草を置かない所か（建物の中と、壁の外 4ドット）。</summary>
        public static bool NoPlant(Vector2 q, float y) { if (!On) return false; foreach (var l in Lots) if (l.y == y && l.Out(q) < (l.s.footOut + 4f) / Per) return true; return false; }
        /// <summary>歩けない所か：建物の土台の外まで。窓の所は、窓台の出まで。扉の前の石の段も。全部の面を窓台の出まで広げると、倉庫の右の角と岸壁の縁の間、家の裏が、通れなくなる。</summary>
        /// <summary>家1 と家2 の間（幅 0.48P）。</summary>
        static bool Alley(Vector2 q) { var a = Lots.First(l => l.name == "家1").In(q); var b = Lots.First(l => l.name == "家2").In(q); return a.x > 0f && b.x < 0f && a.x < 1.6f && b.x > -1.6f && a.y > -0.72f && a.y < 0.9f; }
        public static bool Solid(Vector2 q, float ground) { foreach (var l in Lots) { if (Mathf.Abs(ground - l.y) > 6f) continue; if (l.Out(q) < (l.s.footOut + (l.y > P.Quay + 1f && !Alley(q) ? 1.2f : 0f)) / Per) return true; /* 中の段の家は、1.2ドット広く（段2 その3b。土台に、体が 1ドットかかっていた）。岸壁（倉庫の右がせまい）と、家1 と家2 の間（段2 その4 D1。裏へ行く、ただ1つの道）は、そのまま */ foreach (var o in l.s.open) { bool win = o.kind == 'w' && o.sill > 4f; if (!win && o.kind != 'd') continue; var (a, n) = l.Foot(o.side, o.s, 0f); var e = q - a; float t = Vector2.Dot(e, n) * Per; if (t > 0f && t < (win ? o.sill + 0.5f : Maker.StepOut) && Mathf.Abs(e.x * n.y - e.y * n.x) * Per < o.w * 0.5f + (win ? 8f : 6f)) return true; } } return false; }
        /// <summary>扉の前の、人が立つ所（扉から off（P））と、扉へ向く角度（0＝奥、90＝右）。</summary>
        public static List<(string name, Vector2 at, float heading)> Doors(float off = 0.42f) => Lots.SelectMany(l => l.s.open.Where(o => o.kind == 'd' || o.kind == 'g').Select(o => { var (a, n) = l.Foot(o.side, o.s, off * Per); return (l.name, a, Mathf.Atan2(-n.x, -n.y) * Mathf.Rad2Deg); })).ToList();

        /// <summary>扉の前から、今ある道までの細い道（CapeTread が、ほかの細い道と同じ作りで張る）。</summary>
        public static CapeTread.Trail[] Trails => _trails ??= MakeTrails(); static CapeTread.Trail[] _trails;
        /// <summary>土の道の縁まで（P。道の中は負）。</summary>
        static float Road(Vector2 q) { float w = 9f; for (int i = 0; i < P.MidPaths.Length; i++) w = Mathf.Min(w, P.LineDist(RoadLine[i], q) - (i == 0 ? P.MainPath : 13f) / Per); return w; } static readonly Vector2[][] RoadLine = P.MidPaths.Select(l => P.Smooth(l, 0.15f).ToArray()).ToArray();
        /// <summary>段2 その3 D3：扉の前の石の段から、土の道まで、扉の正面へまっすぐ。道の縁から 0.15P 中まで入って終わる。</summary>
        static CapeTread.Trail[] MakeTrails() => new[] { "家1", "家2", "家3" }.Select(row => { var l = Lots.First(k => k.name == row); var o = l.s.open.First(k => k.kind == 'd'); var (a, n) = l.Foot(o.side, o.s, Maker.StepOut - 1f); float t = 0f; while (t < 4f && Road(a + n * t) > -0.15f) t += 0.02f; return CapeTread.Make($"{row} の扉 → 道", false, true, true, new[] { a, a + n * (t * 0.5f), a + n * t }); }).ToArray(); // 始まりは、石の段の下（丸い先は、付けない）
    }
}
