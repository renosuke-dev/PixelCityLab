using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-09 空気感と地面 塊C：建物の足元の小物（新しく作る 12種）。絵は Codex の原案から整形した物（Art/Textures/Air/prop_*_air.png）。
    /// 作りは絵柄仕様の第5節：直方体に絵を貼っただけにしない（脚・縁・上の面の物・すき間を形で作る）、街角の距離で何か分かる大きさ（★実物の約1.3〜1.5倍）、縁の線（CornerC3.Edges）。
    /// 1つの Prefab の根に、1つのメッシュ（絵ごとにサブメッシュ）。影は落とす。夜は光らない。
    /// 部品の箱の面には、絵の中の長方形（ドットの範囲）を貼る（R(x0,y0,x1,y1)。y は絵の上から）。
    /// </summary>
    public static class AirProps
    {
        const float Dot = 1f / 128f;
        public const string Folder = PixelAssetUtil.ModelFolder + "/AirGround";
        public sealed class Spec { public string name, label; public string[] tex; public Func<Spec, PixelMeshBuilder, string> build; public Vector3 size; }

        static Texture2D Tex(string t) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{PixelAssetUtil.TextureFolder}/Air/{t}.png");
        static Material Mat(string t) => PixelAssetUtil.EnsureCutoutMaterial($"M_Air_{t}", $"Air/{t}.png", 0.15f);

        // 絵の中の長方形（ドット。y は上から）→ UV
        struct Rr { public float u0, v0, u1, v1; }
        static Rr R(Texture2D t, float x0, float y0, float x1, float y1) => new Rr { u0 = x0 / t.width, u1 = x1 / t.width, v0 = 1f - y1 / t.height, v1 = 1f - y0 / t.height };

        /// <summary>向きのある長方形の面（左下 p、右 right、上 up）に、絵の長方形を貼る。normal の側が表。</summary>
        static void Face(PixelMeshBuilder b, int sub, Vector3 p, Vector3 right, Vector3 up, Rr r, Vector3 normal)
            => b.AddQuad(sub, p, p + up, p + up + right, p + right, new Vector2(r.u0, r.v0), new Vector2(r.u0, r.v1), new Vector2(r.u1, r.v1), new Vector2(r.u1, r.v0), normal);

        /// <summary>箱（下の面の中心 c、大きさ s。ドット）の5面（底なし）に、前・横・上の絵の長方形を貼る。前は −z（道の側を −z に置く）。</summary>
        static void BoxArt(PixelMeshBuilder b, int sub, Vector3 c, Vector3 s, Rr front, Rr side, Rr top, int sideSub = -1, Rr? back = null, int topSub = -1)
        {
            c *= Dot; s *= Dot; float hx = s.x * 0.5f, hz = s.z * 0.5f; int ss = sideSub < 0 ? sub : sideSub; int ts = topSub < 0 ? sub : topSub;
            Face(b, sub, c + new Vector3(-hx, 0, -hz), Vector3.right * s.x, Vector3.up * s.y, front, Vector3.back);
            Face(b, sub, c + new Vector3(hx, 0, hz), Vector3.left * s.x, Vector3.up * s.y, back ?? front, Vector3.forward);
            Face(b, ss, c + new Vector3(hx, 0, -hz), Vector3.forward * s.z, Vector3.up * s.y, side, Vector3.right);
            Face(b, ss, c + new Vector3(-hx, 0, hz), Vector3.back * s.z, Vector3.up * s.y, side, Vector3.left);
            Face(b, ts, c + new Vector3(-hx, s.y, -hz), Vector3.right * s.x, Vector3.forward * s.z, top, Vector3.up);
        }

        /// <summary>切り抜きの板と、絵で輪郭を描いた丸い面を入れる、縁の線を付けないメッシュ（Build の間だけ）。
        /// 切り抜きの板の外枠に縁の線を付けると、絵のまわりに黒い四角の枠が出るため（2026-12-09 の近くの画像で確認）。</summary>
        static PixelMeshBuilder _noEdge;

        /// <summary>両面の立てた板（切り抜きの絵。中心の下 c、幅 w・高さ h（ドット）、向き right）。縁の線を付けないメッシュに入れる。</summary>
        static void Card(PixelMeshBuilder b, int sub, Vector3 c, Vector3 right, float w, float h, Rr r)
        {
            if (_noEdge != null) b = _noEdge;
            c *= Dot; var rr = right.normalized * (w * Dot); var up = Vector3.up * (h * Dot); var n = Vector3.Cross(up, rr).normalized;
            Face(b, sub, c - rr * 0.5f, rr, up, r, -n);
            Face(b, sub, c + rr * 0.5f, -rr, up, new Rr { u0 = r.u1, u1 = r.u0, v0 = r.v0, v1 = r.v1 }, n);
        }

        /// <summary>まわりの筒・円すい（中心の下 c、下の半径 r0・上の半径 r1、高さ h、角 n。ドット）。絵は前から投影する：
        /// 絵の横の位置 u ＝ cu ＋ x／texW（x は中心からの横のずれ）、縦は v0〜v1。後ろの半周は前の絵の鏡。</summary>
        static void Round(PixelMeshBuilder b, int sub, Vector3 c, float r0, float r1, float h, int n, float cu, float texW, float v0, float v1)
        {
            for (int i = 0; i < n; i++)
            {
                float a0 = i * Mathf.PI * 2f / n, a1 = (i + 1) * Mathf.PI * 2f / n;
                Vector3 P(float a, float r, float y) => (c + new Vector3(Mathf.Sin(a) * r, y, -Mathf.Cos(a) * r)) * Dot;
                float U(float a, float r) => cu + Mathf.Sin(a) * r / texW;
                var nn = new Vector3(Mathf.Sin((a0 + a1) * 0.5f), (r0 - r1) / Mathf.Max(h, 0.01f), -Mathf.Cos((a0 + a1) * 0.5f)).normalized;
                b.AddQuad(sub, P(a0, r0, 0), P(a0, r1, h), P(a1, r1, h), P(a1, r0, 0),
                    new Vector2(U(a0, r0), v0), new Vector2(U(a0, r1), v1), new Vector2(U(a1, r1), v1), new Vector2(U(a1, r0), v0), nn);
            }
        }

        /// <summary>絵の長方形（ドット。y は上から）の中で、いちばん暗い不透明な画素の中心の uv（筒のふたの色に使う）。</summary>
        static Vector2 Darkest(Texture2D t, int x0, int y0, int x1, int y1)
        {
            var px = PixelCity.EditorTools.LookTestP4Builder.ReadPixels(t); int best = -1; float bl = 9f; Vector2 uv = new Vector2(0.5f, 0.5f);
            for (int y = y0; y < y1; y++) for (int x = x0; x < x1; x++)
            {
                int i = (t.height - 1 - y) * t.width + x; if (i < 0 || i >= px.Length || px[i].a < 128) continue;
                float l = (px[i].r * 0.3f + px[i].g * 0.59f + px[i].b * 0.11f) / 255f; if (l < bl) { bl = l; best = i; uv = new Vector2((x + 0.5f) / t.width, 1f - (y + 0.5f) / t.height); }
            }
            return uv;
        }

        /// <summary>上向きの丸いふた（中心 c、半径 r、角 n。ドット）。絵の1点（uv）の色で塗る。</summary>
        static void Disc(PixelMeshBuilder b, int sub, Vector3 c, float r, int n, Vector2 uv)
        {
            for (int i = 0; i < n; i++)
            {
                float a0 = i * Mathf.PI * 2f / n, a1 = (i + 1) * Mathf.PI * 2f / n;
                var p0 = (c + new Vector3(Mathf.Sin(a0) * r, 0, -Mathf.Cos(a0) * r)) * Dot; var p1 = (c + new Vector3(Mathf.Sin(a1) * r, 0, -Mathf.Cos(a1) * r)) * Dot;
                b.AddTriangle(sub, c * Dot, p1, p0, uv, uv, uv, Vector3.up);
            }
        }

        public static readonly Spec[] Specs =
        {
            // 2026-12-10 塊B：壁ぎわに止めた自転車（★真横の絵の両面の板 56×36ドット ＋ ハンドルの横の棒 16ドット。板は壁に沿わせる。Codex の原案から）
            new Spec { name = "Prop_Bicycle_Air", label = "壁ぎわの自転車", tex = new[] { "prop_bicycle_air" }, size = new Vector3(56, 36, 16), build = (s, b) =>
            {
                var t = Tex(s.tex[0]); var all = R(t, 0, 0, t.width, t.height);
                Card(b, 0, Vector3.zero, Vector3.right, t.width, t.height, all);
                var d = Darkest(t, 0, 0, t.width, t.height); var dr = new Rr { u0 = d.x, u1 = d.x, v0 = d.y, v1 = d.y };
                BoxArt(b, 0, new Vector3(-t.width * 0.5f + 14f, t.height - 4f, 0f), new Vector3(2f, 2f, 16f), dr, dr, dr); // ハンドル（絵の左＝前の上）
                return "両面の板＋ハンドルの棒";
            } },
            // ★基準の1種：A型の立て看板（店の前。街角でいちばん目に入る）。板 28×40ドット（約 0.9×1.25m）を、上で合わせた2枚の板に
            new Spec { name = "Prop_Aboard_Air", label = "立て看板", tex = new[] { "prop_aboard_air" }, size = new Vector3(28, 38, 14), build = (s, b) =>
            {
                var t = Tex(s.tex[0]); var all = R(t, 0, 0, t.width, t.height); float lean = 9f * Mathf.Deg2Rad; float h = t.height;
                foreach (float side in new[] { -1f, 1f })
                {
                    // 下の端は z＝±7ドット、上の端は z＝±1ドット（2枚が上で合う）
                    var bottom = new Vector3(-t.width * 0.5f, 0f, side * 7f) * Dot; var up = new Vector3(0f, h * Mathf.Cos(lean), -side * h * Mathf.Sin(lean)) * Dot; var right = Vector3.right * t.width * Dot;
                    var n = Vector3.Cross(up, right).normalized * (side < 0 ? 1f : -1f);
                    // 外の面（絵）と、内の面（裏。同じ絵を左右反転）
                    if (side < 0) { Face(b, 0, bottom, right, up, all, -n); Face(b, 0, bottom + right, -right, up, new Rr { u0 = all.u1, u1 = all.u0, v0 = all.v0, v1 = all.v1 }, n); }
                    else { Face(b, 0, bottom + right, -right, up, all, -n); Face(b, 0, bottom, right, up, new Rr { u0 = all.u1, u1 = all.u0, v0 = all.v0, v1 = all.v1 }, n); }
                }
                return "2枚の板（上で合わせる）";
            } },
            new Spec { name = "Prop_Planter_Air", label = "プランター", tex = new[] { "prop_planter_air" }, size = new Vector3(40, 28, 12), build = (s, b) =>
            {
                var t = Tex(s.tex[0]); float pot = 12f; // 絵の下 12ドットが鉢、上が花と葉
                var potR = R(t, 2, t.height - pot, t.width - 2, t.height); var potSide = R(t, t.width - 14, t.height - pot, t.width - 2, t.height); var leaf = R(t, 8, 4, 20, 10);
                BoxArt(b, 0, new Vector3(0, 0, 0), new Vector3(t.width - 4, pot, 12), potR, potSide, leaf);
                var flower = R(t, 0, 0, t.width, t.height - pot + 2);
                // 花の板は1枚（2枚を前後に並べると、すき間から後ろの花が二重に見えるため）
                Card(b, 0, new Vector3(0, pot - 2, 0), Vector3.right, t.width, t.height - pot + 2, flower);
                return "鉢の箱＋花の板1枚";
            } },
            new Spec { name = "Prop_UmbrellaStand_Air", label = "傘立て", tex = new[] { "prop_umbrella_air" }, size = new Vector3(16, 32, 16), build = (s, b) =>
            {
                // 筒は12角（8角だと角に縁の線が付き、かごのように見えた）。絵は前から投影。上に暗いふた（中が地面に抜けないように）
                var t = Tex(s.tex[0]); float can = 17f; float r = 6f;
                Round(b, 0, Vector3.zero, r, r, can, 12, 0.5f, t.width, 0f, can / t.height);
                Disc(b, 0, new Vector3(0, can - 1f, 0), r - 0.5f, 12, Darkest(t, 2, (int)(t.height - can), t.width - 2, (int)(t.height - can) + 4));
                var umb = R(t, 0, 0, t.width, t.height - can + 3);
                Card(b, 0, new Vector3(0, can - 3, 0), Vector3.right, t.width, t.height - can + 3, umb); // 傘の板は1枚（十字だと斜めから二重に見えるため）
                return "12角の筒＋傘の板1枚";
            } },
            new Spec { name = "Prop_Boxes_Air", label = "配達の箱", tex = new[] { "prop_boxes_air" }, size = new Vector3(32, 28, 14), build = (s, b) =>
            {
                var t = Tex(s.tex[0]); float W = t.width, H = t.height; float lowH = H * 0.5f;
                var low = R(t, 0, H - lowH, W, H); var lowSide = R(t, W * 0.15f, H - lowH, W * 0.45f, H); var flat = R(t, W * 0.1f, H - lowH * 0.6f, W * 0.3f, H - lowH * 0.3f);
                BoxArt(b, 0, Vector3.zero, new Vector3(W, lowH, 14), low, lowSide, flat);
                var a = R(t, 1, 0, W * 0.47f, H - lowH); var c = R(t, W * 0.5f, 1, W - 1, H - lowH);
                BoxArt(b, 0, new Vector3(-W * 0.25f, lowH, -1), new Vector3(W * 0.46f, H - lowH, 10), a, R(t, 3, 4, 10, H - lowH - 2), flat);
                BoxArt(b, 0, new Vector3(W * 0.25f, lowH, 1), new Vector3(W * 0.46f, H - lowH - 1, 10), c, R(t, W * 0.6f, 4, W * 0.7f, H - lowH - 2), flat);
                return "箱3つ（下に大きい箱、上に2つ）";
            } },
            new Spec { name = "Prop_AirCon_Air", label = "室外機", tex = new[] { "prop_acfront_air", "prop_acside_air" }, size = new Vector3(36, 28, 12), build = (s, b) =>
            {
                var f = Tex(s.tex[0]); var sd = Tex(s.tex[1]); float legs = 3f;
                var front = R(f, 0, 0, f.width, f.height - legs); var side = R(sd, 0, 0, sd.width, sd.height - legs); var top = R(f, 2, 1, f.width - 2, 3);
                BoxArt(b, 0, new Vector3(0, legs, 0), new Vector3(f.width, f.height - legs, sd.width), front, side, top, 1);
                foreach (float x in new[] { -f.width * 0.35f, f.width * 0.35f }) BoxArt(b, 0, new Vector3(x, 0, 0), new Vector3(3, legs, sd.width - 2), R(f, 4, f.height - legs, 7, f.height), R(f, 4, f.height - legs, 7, f.height), R(f, 4, f.height - legs, 7, f.height));
                return "箱（前と横の絵）＋脚2本";
            } },
            new Spec { name = "Prop_WateringCan_Air", label = "じょうろとバケツ", tex = new[] { "prop_wateringcan_air" }, size = new Vector3(32, 20, 12), build = (s, b) =>
            {
                // じょうろは切り抜きの板1枚（絵の左 21ドット）。バケツは12角の筒（絵の右 11ドット、高さ 16）を前から投影し、取っ手は板、中は暗いふた。
                // 前の作り（板3枚を前後と横に）は、すき間から後ろの板が二重に見えた
                var t = Tex(s.tex[0]); float W = t.width, H = t.height; float bx0 = 21f, bx1 = W, bucketH = 16f; float bc = (bx0 + bx1) * 0.5f, br = (bx1 - bx0) * 0.5f;
                Card(b, 0, new Vector3((bx0 * 0.5f) - W * 0.5f - 1f, 0, -1f), Vector3.right, bx0, H, R(t, 0, 0, bx0, H));
                var bcen = new Vector3(bc - W * 0.5f, 0, 1f);
                Round(b, 0, bcen, br, br, bucketH, 12, bc / W, W, 0f, bucketH / H);
                Disc(b, 0, bcen + new Vector3(0, bucketH - 1f, 0), br - 0.5f, 12, Darkest(t, (int)bx0, (int)(H - bucketH), (int)bx1, (int)(H - bucketH) + 3));
                Card(b, 0, bcen + new Vector3(0, bucketH, 0), Vector3.right, bx1 - bx0, H - bucketH, R(t, bx0, 0, bx1, H - bucketH));
                return "じょうろの板＋バケツの12角の筒（取っ手の板）";
            } },
            new Spec { name = "Prop_Laundry_Air", label = "物干しスタンド", tex = new[] { "prop_laundry_air" }, size = new Vector3(48, 40, 16), build = (s, b) =>
            {
                var t = Tex(s.tex[0]); var all = R(t, 0, 0, t.width, t.height);
                Card(b, 0, Vector3.zero, Vector3.right, t.width, t.height, all);
                // 脚（横から見て A の形の2本の棒）
                foreach (float x in new[] { -t.width * 0.45f, t.width * 0.45f })
                    foreach (float z in new[] { -6f, 6f })
                    {
                        var foot = new Vector3(x, 0, z) * Dot; var topP = new Vector3(x, t.height * 0.85f, 0) * Dot; var d = (topP - foot); var w = Vector3.right * Dot;
                        b.AddQuadFacing(0, foot - w, topP - w, topP + w, foot + w, new Vector2(all.u0, all.v0), new Vector2(all.u0, all.v0), new Vector2(all.u0, all.v0), new Vector2(all.u0, all.v0), new Vector3(0, 0, Mathf.Sign(z)));
                    }
                return "干し物の板＋脚4本";
            } },
            new Spec { name = "Prop_GarbageStation_Air", label = "ごみ置き場", tex = new[] { "prop_garbage_air" }, size = new Vector3(48, 28, 20), build = (s, b) =>
            {
                var t = Tex(s.tex[0]); float W = t.width, H = t.height, wall = H * 0.45f;
                var front = R(t, 0, 0, W, H); var net = R(t, W * 0.3f, 2, W * 0.6f, H * 0.35f); var fence = R(t, 0, H - wall, 10, H);
                BoxArt(b, 0, Vector3.zero, new Vector3(W, H, 20), front, R(t, 0, 0, 14, H), net);
                return "囲いの箱（前の絵、上は網）";
            } },
            new Spec { name = "Prop_Mailboxes_Air", label = "集合郵便受け", tex = new[] { "prop_mailbox_air" }, size = new Vector3(32, 28, 10), build = (s, b) =>
            {
                var t = Tex(s.tex[0]); float legs = 4f;
                var front = R(t, 0, 0, t.width, t.height - legs); var metal = R(t, 1, 1, 4, t.height - legs - 1);
                BoxArt(b, 0, new Vector3(0, legs, 0), new Vector3(t.width, t.height - legs, 10), front, metal, R(t, 2, 0, t.width - 2, 2));
                foreach (float x in new[] { -t.width * 0.4f, t.width * 0.4f }) BoxArt(b, 0, new Vector3(x, 0, 0), new Vector3(3, legs, 6), metal, metal, metal);
                return "扉の並んだ箱＋脚2本";
            } },
            new Spec { name = "Prop_Pallet_Air", label = "パレット", tex = new[] { "prop_palletside_air", "prop_pallettop_air" }, size = new Vector3(40, 12, 36), build = (s, b) =>
            {
                var sd = Tex(s.tex[0]); var tp = Tex(s.tex[1]);
                BoxArt(b, 0, Vector3.zero, new Vector3(sd.width, sd.height, tp.height), R(sd, 0, 0, sd.width, sd.height), R(sd, 0, 0, tp.height, sd.height), R(tp, 0, 0, tp.width, tp.height), -1, null, 1);
                // 上の面だけ別の絵（上から見た板）
                return "低い箱（横と上の絵）";
            } },
            new Spec { name = "Prop_Drum_Air", label = "ドラム缶", tex = new[] { "prop_drumside_air", "prop_drumtop_air" }, size = new Vector3(24, 32, 24), build = (s, b) =>
            {
                var sd = Tex(s.tex[0]); var tp = Tex(s.tex[1]); int n = 12; float r = sd.width * 0.5f, h = sd.height;
                for (int i = 0; i < n; i++)
                {
                    float a0 = i * Mathf.PI * 2f / n, a1 = (i + 1) * Mathf.PI * 2f / n;
                    var p0 = new Vector3(Mathf.Sin(a0) * r, 0, -Mathf.Cos(a0) * r) * Dot; var p1 = new Vector3(Mathf.Sin(a1) * r, 0, -Mathf.Cos(a1) * r) * Dot;
                    // 前の半周に絵の横幅をそのまま、後ろの半周は鏡に
                    float f0 = (Mathf.Cos(a0 - Mathf.PI) + 1f) * 0.5f, f1 = (Mathf.Cos(a1 - Mathf.PI) + 1f) * 0.5f;
                    float uA = Mathf.Lerp(0f, 1f, 0.5f + Mathf.Sin(a0) * 0.5f), uB = Mathf.Lerp(0f, 1f, 0.5f + Mathf.Sin(a1) * 0.5f);
                    var nn = ((p0 + p1) * 0.5f).normalized;
                    b.AddQuad(0, p0, p0 + Vector3.up * h * Dot, p1 + Vector3.up * h * Dot, p1, new Vector2(uA, 0), new Vector2(uA, 1), new Vector2(uB, 1), new Vector2(uB, 0), nn);
                }
                for (int i = 0; i < n; i++)
                {
                    float a0 = i * Mathf.PI * 2f / n, a1 = (i + 1) * Mathf.PI * 2f / n; var c = new Vector3(0, h, 0) * Dot;
                    var p0 = c + new Vector3(Mathf.Sin(a0) * r, 0, -Mathf.Cos(a0) * r) * Dot; var p1 = c + new Vector3(Mathf.Sin(a1) * r, 0, -Mathf.Cos(a1) * r) * Dot;
                    Vector2 U(Vector3 p) => new Vector2(0.5f + (p.x - c.x) / (2f * r * Dot), 0.5f + (p.z - c.z) / (2f * r * Dot));
                    b.AddTriangle(1, c, p1, p0, U(c), U(p1), U(p0), Vector3.up);
                }
                return "12角の筒（横の絵）＋ふた（上の絵）";
            } },
            new Spec { name = "Prop_Cone_Air", label = "三角コーン", tex = new[] { "prop_cone_air" }, size = new Vector3(16, 24, 16), build = (s, b) =>
            {
                var t = Tex(s.tex[0]); float baseH = 3f, H = t.height;
                BoxArt(b, 0, Vector3.zero, new Vector3(t.width, baseH, t.width), R(t, 0, H - baseH, t.width, H), R(t, 0, H - baseH, t.width, H), R(t, 1, H - baseH, t.width - 1, H - baseH + 1));
                // 円すいは12角（8角だと角に縁の線が付き、かごのように見えた）。絵は前から投影（高さごとに絵の幅に合わせる。前の作りは、
                // 上の細い所でも絵の広い幅を貼ったので、透明な所が多く、縁の線だけが見えた）。絵の円すいの幅：下（行 19）半幅 6、上（行 0）半幅 1
                float r0 = 6f, r1 = 0.9f;
                Round(b, 0, new Vector3(0, baseH, 0), r0, r1, H - baseH, 12, 0.5f, t.width, baseH / H, 1f);
                return "台の箱＋12角の円すい（絵を前から投影）";
            } },
        };

        /// <summary>Prefab を作る（名前 → ログ）。</summary>
        public static string Build(Spec s)
        {
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder(PixelAssetUtil.ModelFolder, "AirGround");
            var b = new PixelMeshBuilder(s.tex.Length);
            _noEdge = new PixelMeshBuilder(s.tex.Length);
            string how; PixelMeshBuilder cards;
            try { how = s.build(s, b); } finally { cards = _noEdge; _noEdge = null; }
            var mats = s.tex.Select(Mat).ToArray();
            var mesh = PixelAssetUtil.SaveMesh(b, $"{Folder}/{s.name}_Mesh.asset");
            string prefabPath = $"{PixelAssetUtil.PrefabFolder}/{s.name}.prefab";
            PixelAssetUtil.SavePrefab(prefabPath, mesh, mats);
            AssetDatabase.SaveAssets();
            string e = CornerC3.Edges(s.name);
            // 縁の線を付けない部分（切り抜きの板）を、子「切り抜きの板」に
            var tmp = new Mesh(); cards.WriteTo(tmp); int cardTris = tmp.triangles.Length / 3; UnityEngine.Object.DestroyImmediate(tmp);
            string cardPath = $"{Folder}/{s.name}_Cards.asset";
            var root = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                var old = root.transform.Find("切り抜きの板"); if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);
                if (cardTris > 0)
                {
                    var cm = PixelAssetUtil.SaveMesh(cards, cardPath);
                    var child = new GameObject("切り抜きの板"); child.transform.SetParent(root.transform, false);
                    child.AddComponent<MeshFilter>().sharedMesh = cm;
                    var mr = child.AddComponent<MeshRenderer>(); mr.sharedMaterials = mats; // 影は落とす（C-2 の 7）
                }
                else if (AssetDatabase.LoadAssetAtPath<Mesh>(cardPath) != null) AssetDatabase.DeleteAsset(cardPath);
                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            AssetDatabase.SaveAssets();
            return $"{s.label}（{s.name}）：{how}、三角形 {mesh.triangles.Length / 3 + cardTris}（うち縁の線を付けない切り抜きの板 {cardTris}）、{e}";
        }

        [MenuItem("PixelCity/空気感と地面（2026-12-09）/足元の小物の Prefab を作る（塊C）")]
        public static void Menu() => Debug.Log("[PixelCity] " + string.Join("\n", Specs.Select(Build)));
    }
}
