using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using static PixelCity.EditorTools.VehicleForm;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-10 塊A：形を正にした車の数字（★）。1ドット＝約1.56cm（1m＝64ドット）。s は前の端からの長さ。
    /// 大きさは、現実の小型の車に合わせた：乗用車 4.38×1.69×1.44m（ホイールベース 2.59m）、バン 4.50×1.69×1.91m、
    /// トラック（運転席が前の2トン車）6.00×1.88×2.48m、路線バス 10.0×2.47×3.19m。
    /// </summary>
    public static class VehicleFormDefs
    {
        static string Old(string kind, string tint) => $"{PixelAssetUtil.TextureFolder}/Vehicles/{kind}_c2{(tint != null ? "_" + tint : "")}_side.png";
        static Color32 C(int r, int g, int b) => new Color32((byte)r, (byte)g, (byte)b, 255);
        static void Both(Body b, params (float, float)[] g) { foreach (var x in g) { b.glassL.Add(x); b.glassR.Add(x); } }
        static void BothTrim(Body b, params (float, float)[] g) { foreach (var x in g) { b.trimL.Add(x); b.trimR.Add(x); } }
        static PartBox Box(Role role, string proj, float x0, float y0, float s0, float x1, float y1, float s1, string solid = null) => new PartBox { role = role, proj = proj, min = new Vector3(x0, y0, s0), max = new Vector3(x1, y1, s1), solid = solid };
        static void Pair(List<PartBox> l, Role role, string proj, float x0, float x1, float y0, float y1, float s0, float s1, string solid = null) { l.Add(Box(role, proj, x0, y0, s0, x1, y1, s1, solid)); l.Add(Box(role, proj, -x1, y0, s0, -x0, y1, s1, solid)); }

        // ================= 乗用車 =================
        public static Def Sedan(string name, Color32 paint, string tint)
        {
            var v = new Def { name = name, kind = "car_sedan", L = 280, W = 108, H = 92, paint = paint, label = "乗用車（形を正）", oldSide = Old("car_sedan", tint) };
            var b = new Body
            {
                s0 = 0, s1 = 280,
                yb = new Curve(0, 15, 22, 12, 30, 10, 250, 10, 262, 13, 280, 16),
                // 肩：前のバンパーの段（0〜3、高さ34）→ 鼻先 46 → ボンネット → 前の窓の下 58（80）→ 窓の下の線 → 後ろの窓の下 62（238）→ トランク → 後ろの面（277）→ 後ろのバンパーの段 36
                S = new Curve(0, 34, 2.99f, 34, 3, 46, 30, 52, 80, 58, 238, 62, 274, 61, 276.99f, 61, 277, 36, 280, 36),
                // 窓の上の端：前の窓 80→131（屋根の前の端）、屋根 131〜200、後ろの窓 200→238
                G = new Curve(0, 34, 2.99f, 34, 3, 46, 30, 52, 80, 58, 131, 86, 200, 86, 238, 62, 274, 61, 276.99f, 61, 277, 36, 280, 36),
                crown = new Curve(0, 0, 2.99f, 0, 3, 1.5f, 80, 2, 131, 3, 200, 3, 238, 1.5f, 276.99f, 1, 277, 0, 280, 0),
                hw = Curve.Const(54),
                rocker = Curve.Const(21), bumperTop = new Curve(0, 34, 140, 34, 140.01f, 36, 280, 36),
                cornerF = 12, cornerR = 10, shoulderIn = 3, shoulderDrop = 3, tumble = 0.36f, roofCorner = 4,
                wshield = (80, 131), rwin = (200, 238), bumperF = 30, bumperR = 256, step = 3,
                roofCornerAt = new Curve(0, 0, 2.99f, 0, 3, 4, 276.99f, 4, 277, 0, 280, 0),
            };
            Both(b, (80, 166), (172, 214)); BothTrim(b, (166, 172));
            v.bodies.Add(b);
            v.axles.Add(new Axle { s = 58, r = 19, width = 12, archR = 22 }); v.axles.Add(new Axle { s = 224, r = 19, width = 12, archR = 22 });
            Pair(v.parts, Role.Light, "FRONT", 18, 44, 35, 45, 2, 3);           // 前照灯 26×10
            v.parts.Add(Box(Role.Bumper, "FRONT", -16, 35, 2.5f, 16, 44, 3));   // グリル 32×9
            Pair(v.parts, Role.Light, "BACK", 24, 46, 46, 58, 277, 278);        // 尾灯 22×12
            v.mirror = new MirrorDef { s = 84, y = 58, h = 9, w = 12, d = 6, arm = 3, armH = 3 };
            v.draw = c =>
            {
                var handle = Part("ca_handle", 8, 3, C(200, 206, 212));
                foreach (var n in new[] { "SIDE_L", "SIDE_R" })
                {
                    var r = c.R(n);
                    c.Seam(r, 82, 21, 82, 56); c.Seam(r, 169, 21, 169, 56); c.Seam(r, 207, 37, 207, 56); c.Seam(r, 83, 21, 206, 21, 0, -1);
                    c.Blit(r, handle, 150, 51); c.Blit(r, handle, 196, 51);
                    for (int s = 84; s < 206; s++) { c.Set(r, s, 37, Composer.Mul(c.Get(r, s, 37), 1.15f)); c.Set(r, s, 36, new Color32(0x26, 0x28, 0x2C, 255)); c.Set(r, s, 35, new Color32(0x1E, 0x20, 0x24, 255)); } // ドアの横の黒いモール
                    // 給油口のふた：2026-12-10 塊A2 で、左の側面だけに、部品の絵で描く（detail）
                }
                var top = c.R("TOP"); float hm = v.W * 0.5f;
                c.Seam(top, 76, hm - 44, 76, hm + 44); c.Seam(top, 8, hm - 46, 75, hm - 46, 0, 1); c.Seam(top, 8, hm + 46, 75, hm + 46, 0, -1);   // ボンネット
                c.Seam(top, 242, hm - 44, 242, hm + 44); c.Seam(top, 243, hm - 45, 274, hm - 45, 0, 1); c.Seam(top, 243, hm + 45, 274, hm + 45, 0, -1); // トランク
                var f = c.R("FRONT");
                var head = Part("sa_head", 26, 10, C(216, 224, 228)); c.Blit(f, head, 10, 35); c.Blit(f, head, 72, 35, true);
                c.Blit(f, Part("sa_grille", 32, 9, C(30, 32, 36)), 38, 35);
                c.Blit(f, Part("ca_intake", 44, 6, C(30, 32, 36)), 32, 16); c.Blit(f, Part("ca_plate", 22, 11, C(232, 232, 224)), 43, 23);
                var bk = c.R("BACK");
                var tail = Part("sa_tail", 22, 12, C(176, 40, 40)); c.Blit(bk, tail, 8, 46); c.Blit(bk, tail, 78, 46, true);
                c.Blit(bk, Part("ca_plate", 22, 11, C(232, 232, 224)), 43, 38);
                c.Seam(bk, 31, 50, 77, 50, 0, -1); // トランクのふたの下の端
                // ワイパー：2026-12-10 塊A2 で、部品の絵で描く（detail）
            };
            // ---- 2026-12-10 塊A2：描き込み（形はそのまま） ----
            v.wheelSprite = "wh_sedan"; v.treadSprite = "wh_tread";
            v.parts.Add(Box(Role.Trim, "SOLID", -3, 88, 190, 3, 93, 203, "trim"));      // 屋根のアンテナ（小さなひれ）
            v.parts.Add(Box(Role.Trim, "SOLID", -30, 11, 274, -22, 16, 282, "chrome")); // 排気管（右の後ろ。後ろから見て左）
            In(v, "FRONT", "in_dash", 100, 12, 0, 57, 94, 100, 12); In(v, "FRONT", "in_wheel_f", 24, 12, 26, 65, 112, 26, 12); In(v, "FRONT", "in_mirror", 16, 6, 0, 81, 133, 16, 6);
            InPair(v, "FRONT", "in_seat_f", 30, 24, 26, 70, 158, 30, 24); InPair(v, "FRONT", "in_seat_f", 30, 24, 30, 67, 214, 28, 20, 0.75f);
            In(v, "BACK", "in_rseat_b", 96, 18, 0, 66, 220, 96, 18); InPair(v, "BACK", "in_seat_f", 30, 24, 26, 70, 162, 30, 24, 0.8f); In(v, "BACK", "in_mirror", 16, 6, 0, 81, 133, 16, 6);
            InPair(v, "SIDE", "in_seat_s", 22, 28, 26, 66, 152, 22, 28); InPair(v, "SIDE", "in_rseat_s", 24, 18, 30, 66, 212, 24, 18);
            In(v, "SIDE", "in_wheel_f", 24, 12, 20, 66, 114, 6, 20); InSolidPair(v, 44, 56, 94, 26, 10);
            v.detail = c =>
            {
                CommonDetail(c, v, chromeBelt: false);
                var fuel = Part("dt_fuel", 9, 9, C(220, 220, 216)); var l = c.R("SIDE_L");
                VehicleFormDetail.BlitScaled(c, l, fuel, 228, 47, 9, 9, false, VehicleFormDetail.PaintTint(v.paint, fuel)); // 給油口（左）
                Flaps(c, v, 6, 9, rearOnly: true);
                var top = c.R("TOP"); float hm = v.W * 0.5f;
                VehicleFormDetail.BlitAcross(c, top, Part("dt_cowl", 100, 6, C(30, 32, 36)), 74, hm - 50, 6, 100); // 前の窓の付け根の格子
                c.Set(top, 70, Mathf.FloorToInt(hm - 14), C(30, 32, 36)); c.Set(top, 70, Mathf.FloorToInt(hm + 14), C(30, 32, 36)); // 洗浄液の口
                var f = c.R("FRONT");
                var fb = Part("dt_fbumper", 96, 20, C(220, 220, 216)); VehicleFormDetail.BlitScaled(c, f, fb, 7, 14, 96, 20, false, VehicleFormDetail.PaintTint(v.paint, fb));
                var fog = Part("dt_fog", 10, 6, C(200, 206, 210)); c.Blit(f, fog, 12, 20); c.Blit(f, fog, 88, 20, true);
                c.Blit(f, Part("ca_plate", 22, 11, C(232, 232, 224)), 43, 23);
                VehicleFormDetail.Frame(c, f, 9, 34, 36, 45, 0.6f); VehicleFormDetail.Frame(c, f, 71, 34, 98, 45, 0.6f); VehicleFormDetail.HLineColor(c, f, 38, 70, 34, C(0xB0, 0xB6, 0xBC)); // ライトの縁、グリルの下のめっき
                var bk = c.R("BACK");
                var rb = Part("dt_rbumper", 96, 20, C(220, 220, 216)); VehicleFormDetail.BlitScaled(c, bk, rb, 7, 15, 96, 20, false, VehicleFormDetail.PaintTint(v.paint, rb));
                c.Blit(bk, Part("ca_plate", 22, 11, C(232, 232, 224)), 43, 38);
                VehicleFormDetail.HLineColor(c, bk, 31, 78, 53, C(0xB0, 0xB6, 0xBC)); VehicleFormDetail.HLine(c, bk, 31, 78, 52, 0.7f); // トランクのめっきの帯
                var ws = c.R("WS"); var wp = Part("dt_wiper", 44, 5, C(30, 32, 36)); c.Blit(ws, wp, 10, 1); c.Blit(ws, wp, 56, 1);
                var rw = c.R("RW"); VehicleFormDetail.HLineColor(c, rw, 46, 64, rw.h - 6, C(0x9A, 0x22, 0x22)); // 後ろの窓の上の、ブレーキの灯り
            };
            return v;
        }

        // ================= スポーツ寄りの4ドアの乗用車（2026-12-10 塊B。試しに足す。標準の街には入れない） =================
        /// <summary>
        /// 低くて幅の広い、スポーツ寄りの4ドアの乗用車（一般的な型。実在の車種の形、エンブレム、車名、メーカー名は写さない）。
        /// 今の乗用車（4.38×1.69×1.44m）と比べて：長さ 4.59m、幅 1.84m（車輪のまわりの張り出しを含む。張り出しのない所 1.75m）、高さ 1.38m。
        /// 長く前へ下がるボンネット（鼻先 0.64m → 前の窓の下 0.86m）と空気の取り入れ口のふくらみ、大きく開いた下のグリル、鋭い形のライト、
        /// 後ろへゆるく下がる屋根（1.31 → 1.28m）、トランクの上の羽根、左右2本ずつの排気管、大きめのホイール（半径 0.32m）とうすいタイヤ。
        /// </summary>
        public static Def Sport(string name, Color32 paint)
        {
            var v = new Def { name = name, kind = "car_sport", L = 294, W = 118, H = 88, paint = paint, label = "スポーツ寄りの乗用車（形を正）" };
            var b = new Body
            {
                s0 = 0, s1 = 294,
                yb = new Curve(0, 14, 22, 11, 30, 9, 264, 9, 272, 12, 294, 15),
                S = new Curve(0, 30, 2.99f, 30, 3, 41, 30, 47, 95, 55, 240, 59, 288, 60, 290.99f, 60, 291, 33, 294, 33),
                G = new Curve(0, 30, 2.99f, 30, 3, 41, 30, 47, 95, 55, 140, 84, 190, 82, 240, 59, 288, 60, 290.99f, 60, 291, 33, 294, 33),
                crown = new Curve(0, 0, 2.99f, 0, 3, 1.5f, 95, 2.5f, 140, 3, 190, 3, 240, 2, 290.99f, 1, 291, 0, 294, 0),
                hw = Curve.Const(56),
                flare = new Curve(0, 0, 26, 0, 40, 3, 82, 3, 96, 0, 194, 0, 208, 3, 254, 3, 268, 0, 294, 0),
                rocker = Curve.Const(19), bumperTop = new Curve(0, 30, 147, 30, 147.01f, 33, 294, 33),
                cornerF = 12, cornerR = 10, shoulderIn = 3, shoulderDrop = 3, tumble = 0.42f, roofCorner = 4,
                wshield = (95, 140), rwin = (190, 240), bumperF = 30, bumperR = 268, step = 3,
                roofCornerAt = new Curve(0, 0, 2.99f, 0, 3, 4, 290.99f, 4, 291, 0, 294, 0),
            };
            Both(b, (95, 178), (184, 226)); BothTrim(b, (178, 184));
            v.bodies.Add(b);
            v.axles.Add(new Axle { s = 60, r = 20.5f, width = 14, archR = 23.5f }); v.axles.Add(new Axle { s = 231, r = 20.5f, width = 14, archR = 23.5f });
            Pair(v.parts, Role.Light, "FRONT", 20, 50, 33, 41, 2, 3);              // 前照灯（鋭い形。絵 30×9）
            v.parts.Add(Box(Role.Bumper, "FRONT", -28, 12, -0.5f, 28, 29, 0));      // 大きく開いた下のグリル（絵 56×18）
            Pair(v.parts, Role.Light, "BACK", 24, 52, 50, 58, 291, 292);            // 尾灯（細長い。絵 28×9）
            v.parts.Add(Box(Role.Paint, "TOP", -15, 49, 52, 15, 55.5f, 78, "paint")); // ボンネットの空気の取り入れ口のふくらみ（上の面に絵）
            v.parts.Add(Box(Role.Trim, "FRONT", -13, 51, 51.5f, 13, 54.5f, 52));     // その口（前の面に絵）
            v.parts.Add(Box(Role.Trim, "SOLID", -50, 65, 280, 50, 67, 288, "trim")); // トランクの上の羽根（リアスポイラー）
            Pair(v.parts, Role.Trim, "SOLID", 34, 37, 59, 65.5f, 282, 286, "trim"); // 羽根の支柱
            Pair(v.parts, Role.Trim, "SOLID", 32, 46, 11, 16, 291, 297, "chrome");  // 排気管（左右。後ろから見ると2本ずつ＝絵）
            v.mirror = new MirrorDef { s = 99, y = 55, h = 8, w = 12, d = 6, arm = 3, armH = 3 };
            v.wheelSprite = "wh_sport"; v.treadSprite = "wh_tread_s";
            In(v, "FRONT", "in_dash", 100, 12, 0, 53, 108, 100, 12); In(v, "FRONT", "in_wheel_f", 24, 12, 26, 61, 125, 26, 12); In(v, "FRONT", "in_mirror", 16, 6, 0, 80, 136, 16, 6);
            InPair(v, "FRONT", "in_seat_f", 30, 24, 26, 64, 168, 30, 24); InPair(v, "FRONT", "in_seat_f", 30, 24, 28, 62, 222, 28, 20, 0.75f);
            In(v, "BACK", "in_rseat_b", 96, 18, 0, 62, 228, 96, 18); InPair(v, "BACK", "in_seat_f", 30, 24, 26, 64, 170, 30, 24, 0.8f); In(v, "BACK", "in_mirror", 16, 6, 0, 80, 136, 16, 6);
            InPair(v, "SIDE", "in_seat_s", 22, 28, 26, 62, 160, 22, 28); InPair(v, "SIDE", "in_rseat_s", 24, 18, 30, 61, 218, 24, 18);
            In(v, "SIDE", "in_wheel_f", 24, 12, 20, 62, 126, 6, 20); InSolidPair(v, 44, 54, 108, 26, 10);
            v.draw = c =>
            {
                var handle = Part("ca_handle", 8, 3, C(200, 206, 212));
                foreach (var n in new[] { "SIDE_L", "SIDE_R" })
                {
                    var r = c.R(n);
                    c.Seam(r, 97, 21, 97, 55); c.Seam(r, 181, 21, 181, 57); c.Seam(r, 224, 44, 224, 58); c.Seam(r, 98, 21, 223, 21, 0, -1);
                    c.Blit(r, handle, 158, 50); c.Blit(r, handle, 204, 51);
                    VehicleFormDetail.BlitScaled(c, r, Part("sp_sidevent", 12, 8, C(30, 32, 36)), 84, 30, 11, 7); // 前輪の後ろの空気の出口
                }
                var top = c.R("TOP"); float hm = v.W * 0.5f;
                c.Seam(top, 91, hm - 46, 91, hm + 46); c.Seam(top, 8, hm - 48, 90, hm - 48, 0, 1); c.Seam(top, 8, hm + 48, 90, hm + 48, 0, -1); // ボンネット
                c.Seam(top, 244, hm - 45, 244, hm + 45); c.Seam(top, 245, hm - 46, 288, hm - 46, 0, 1); c.Seam(top, 245, hm + 46, 288, hm + 46, 0, -1); // トランク
                var f = c.R("FRONT");
                var head = Part("sp_head", 30, 9, C(216, 224, 228)); VehicleFormDetail.BlitScaled(c, f, head, 9, 33, 30, 8); VehicleFormDetail.BlitScaled(c, f, head, 79, 33, 30, 8, true);
                VehicleFormDetail.BlitScaled(c, f, Part("sp_grille", 56, 18, C(20, 21, 24)), 31, 12, 56, 17);
                var vent = Part("sp_vent", 14, 10, C(20, 21, 24)); VehicleFormDetail.BlitScaled(c, f, vent, 12, 14, 14, 10); VehicleFormDetail.BlitScaled(c, f, vent, 92, 14, 14, 10, true);
                c.Blit(f, Part("ca_plate", 22, 11, C(232, 232, 224)), 48, 16);
                VehicleFormDetail.BlitScaled(c, f, Part("sp_scoop_f", 30, 5, C(20, 21, 24)), 46, 51, 26, 4);
                var bk = c.R("BACK");
                var tail = Part("sp_tail", 28, 9, C(176, 40, 40)); VehicleFormDetail.BlitScaled(c, bk, tail, 7, 50, 28, 8); VehicleFormDetail.BlitScaled(c, bk, tail, 83, 50, 28, 8, true);
                c.Blit(bk, Part("ca_plate", 22, 11, C(232, 232, 224)), 48, 37);
                VehicleFormDetail.BlitScaled(c, bk, Part("sp_diffuser", 60, 8, C(20, 21, 24)), 29, 12, 60, 8);
                var ex = Part("sp_exhaust", 16, 7, C(180, 186, 192)); VehicleFormDetail.BlitScaled(c, bk, ex, 11, 11, 16, 7); VehicleFormDetail.BlitScaled(c, bk, ex, 91, 11, 16, 7, true);
                c.Seam(bk, 22, 59, 96, 59, 0, -1); // トランクのふたの下の端
            };
            v.detail = c =>
            {
                CommonDetail(c, v, chromeBelt: false);
                var rr = c.R("SIDE_R"); var fuel = Part("dt_fuel", 9, 9, C(220, 220, 216));
                VehicleFormDetail.BlitScaled(c, rr, fuel, 250, 50, 9, 9, false, VehicleFormDetail.PaintTint(v.paint, fuel)); // ★給油口（右）
                var top = c.R("TOP"); float hm = v.W * 0.5f;
                VehicleFormDetail.BlitAcross(c, top, Part("dt_cowl", 100, 6, C(30, 32, 36)), 90, hm - 50, 5, 100);
                var sc = Part("sp_scoop_t", 24, 34, C(220, 220, 216)); VehicleFormDetail.BlitScaled(c, top, sc, 52, hm - 15, 26, 30, false, VehicleFormDetail.PaintTint(v.paint, sc)); // ふくらみの上の面
                var f = c.R("FRONT"); VehicleFormDetail.HLine(c, f, 6, 112, 30, 1.2f); VehicleFormDetail.HLine(c, f, 6, 112, 29, 0.6f); // バンパーの段
                var ws = c.R("WS"); var wp = Part("dt_wiper", 44, 5, C(30, 32, 36)); c.Blit(ws, wp, 12, 1); c.Blit(ws, wp, 60, 1);
                var rw = c.R("RW"); VehicleFormDetail.HLineColor(c, rw, 50, 68, rw.h - 6, C(0x9A, 0x22, 0x22));
            };
            return v;
        }

        /// <summary>スポーツ寄りの乗用車（2色。★青と白）。</summary>
        public static List<Def> SportAll() => new() { Sport("Sport01_C3_Blue", C(36, 76, 148)), Sport("Sport01_C3_White", C(228, 230, 228)) };

        public static string BuildSport()
        {
            var log = new List<string>(); foreach (var d in SportAll()) log.Add(VehicleForm.Build(d));
            AssetDatabase.SaveAssets(); return string.Join("\n", log);
        }

        [MenuItem("PixelCity/車/スポーツ寄りの乗用車を作る（2026-12-10 塊B。試し。標準の街には入れない）")]
        public static void MenuBuildSport() => Debug.Log("[PixelCity] " + BuildSport());

        // ---- 2026-12-10 塊A2：車内の板、共通の描き込み ----
        static void In(Def v, string view, string sprite, int sw, int sh, float x, float y, float s, float w, float h, float dark = 1f) => v.interior.Add(new VehicleFormDetail.InItem(view, sprite, sw, sh, x, y, s, w, h, dark));
        static void InPair(Def v, string view, string sprite, int sw, int sh, float x, float y, float s, float w, float h, float dark = 1f) { In(v, view, sprite, sw, sh, x, y, s, w, h, dark); In(v, view, sprite, sw, sh, -x, y, s, w, h, dark); }
        /// <summary>横から見たダッシュボード（暗い色の板。左右の窓の近く）。</summary>
        static void InSolidPair(Def v, float x, float y, float s, float w, float h) { foreach (var sx in new[] { -1f, 1f }) v.interior.Add(new VehicleFormDetail.InItem("SIDE", null, 1, 1, sx * x, y, s, w, h) { solid = C(64, 66, 70) }); }

        /// <summary>どの車にも：窓の下のモール。</summary>
        static void CommonDetail(Composer c, Def v, bool chromeBelt)
        {
            foreach (var b in v.bodies) if (b.region != "BOX_") foreach (var n in new[] { "SIDE_L", "SIDE_R" }) VehicleFormDetail.BeltMolding(c, c.R(b.region + n), chromeBelt);
        }

        /// <summary>屋根の補強の筋：車の幅の向きの、明るい線と暗い線の組（間隔 step）。</summary>
        static void Ribs(Composer c, Region top, int s0, int s1, int step, float hm, int halfW)
        {
            for (int s = s0; s < s1; s += step)
                for (int y = Mathf.FloorToInt(hm - halfW); y < Mathf.CeilToInt(hm + halfW); y++)
                {
                    c.Set(top, s, y, Composer.Mul(c.Get(top, s, y), 1.14f)); c.Set(top, s + 1, y, Composer.Mul(c.Get(top, s + 1, y), 0.8f));
                }
        }

        /// <summary>泥よけ：車輪のアーチの後ろの、下の端。</summary>
        static void Flaps(Composer c, Def v, int w, int h, bool rearOnly)
        {
            var flap = Part("dt_flap", 8, 12, C(30, 32, 36)); var b = v.bodies[0];
            for (int i = 0; i < v.axles.Count; i++)
            {
                var a = v.axles[i]; if (!a.arch || (rearOnly && i == 0)) continue;
                float R = a.archR > 0 ? a.archR : a.r + 3f, s = a.s + R + 0.5f; if (s + w > b.s1) continue;
                int yb = Mathf.FloorToInt(b.yb.At(s));
                foreach (var n in new[] { "SIDE_L", "SIDE_R" }) VehicleFormDetail.BlitScaled(c, c.R(n), flap, s, yb, w, h);
            }
        }

        // ================= バン =================
        public static Def Van(string name, Color32 paint)
        {
            var v = new Def { name = name, kind = "car_van", L = 288, W = 108, H = 122, paint = paint, label = "バン（形を正）", oldSide = Old("car_van", null) };
            var b = new Body
            {
                s0 = 0, s1 = 288,
                yb = new Curve(0, 16, 24, 12, 264, 12, 288, 16),
                S = new Curve(0, 34, 2.99f, 34, 3, 52, 40, 66, 284.99f, 68, 285, 34, 288, 34),
                G = new Curve(0, 34, 2.99f, 34, 3, 52, 40, 66, 70, 114, 282, 116, 284.99f, 68, 285, 34, 288, 34),
                T = new Curve(0, 34, 2.99f, 34, 3, 52, 40, 66, 70, 116, 282, 118, 284.99f, 68, 285, 34, 288, 34),
                crown = new Curve(0, 0, 2.99f, 0, 3, 1, 40, 1, 70, 2, 282, 2, 284.99f, 1, 285, 0),
                hw = Curve.Const(54), rocker = Curve.Const(22), bumperTop = Curve.Const(34),
                cornerF = 10, cornerR = 4, shoulderIn = 3, shoulderDrop = 3, tumble = 0.06f, roofCorner = 4,
                wshield = (40, 70), rwin = (282, 284.99f), bumperF = 28, bumperR = 270, step = 3,
                roofCornerAt = new Curve(0, 0, 2.99f, 0, 3, 4, 284.99f, 4, 285, 0, 288, 0),
            };
            Both(b, (40, 92), (98, 172), (178, 272)); BothTrim(b, (92, 98), (172, 178));
            v.bodies.Add(b);
            v.axles.Add(new Axle { s = 52, r = 19, width = 12, archR = 22 }); v.axles.Add(new Axle { s = 228, r = 19, width = 12, archR = 22 });
            Pair(v.parts, Role.Light, "FRONT", 22, 44, 37, 51, 2, 3);          // 前照灯 22×14
            v.parts.Add(Box(Role.Bumper, "FRONT", -18, 40, 2.5f, 18, 50, 3));  // グリル 36×10
            Pair(v.parts, Role.Light, "BACK", 42, 52, 40, 66, 285, 286);       // 尾灯 10×26
            v.mirror = new MirrorDef { s = 44, y = 66, h = 11, w = 13, d = 7, arm = 4, armH = 3 };
            v.draw = c =>
            {
                var handle = Part("ca_handle", 8, 3, C(200, 206, 212));
                foreach (var n in new[] { "SIDE_L", "SIDE_R" })
                {
                    var r = c.R(n);
                    c.Seam(r, 41, 40, 41, 65); c.Seam(r, 95, 23, 95, 65); c.Seam(r, 75, 23, 174, 23, 0, -1); c.Seam(r, 175, 23, 175, 65);
                    c.Blit(r, handle, 80, 59); c.Blit(r, handle, 102, 59);
                    if (n == "SIDE_L") c.Seam(r, 176, 66, 271, 66, 0, -1); // スライドドアのレール（左の側面。日本のバンは左がスライドドア）
                    // 給油口（右）：2026-12-10 塊A2 で、部品の絵で描く（detail）
                }
                var top = c.R("TOP"); float hm = v.W * 0.5f; c.Seam(top, 37, hm - 44, 37, hm + 44);
                var f = c.R("FRONT");
                var head = Part("va_head", 22, 14, C(216, 224, 228)); c.Blit(f, head, 10, 37); c.Blit(f, head, 76, 37, true);
                c.Blit(f, Part("va_grille", 36, 10, C(30, 32, 36)), 36, 40);
                c.Blit(f, Part("ca_intake", 44, 6, C(30, 32, 36)), 32, 16); c.Blit(f, Part("ca_plate", 22, 11, C(232, 232, 224)), 43, 23);
                var bk = c.R("BACK");
                var tail = Part("va_tail", 10, 26, C(176, 40, 40)); c.Blit(bk, tail, 2, 40); c.Blit(bk, tail, 96, 40, true);
                c.Blit(bk, Part("ca_plate", 22, 11, C(232, 232, 224)), 43, 42); c.Blit(bk, handle, 50, 58);
                c.Seam(bk, 6, 36, 6, 67); c.Seam(bk, 102, 36, 102, 67); c.Seam(bk, 7, 36, 101, 36, 0, -1); // 後ろの扉
            };
            // ---- 2026-12-10 塊A2：描き込み（形はそのまま） ----
            v.wheelSprite = "wh_van"; v.treadSprite = "wh_tread";
            v.parts.Add(Box(Role.Trim, "SOLID", -32, 12, 284, -24, 17, 290, "chrome")); // 排気管
            In(v, "FRONT", "in_dash", 100, 12, 0, 68, 52, 100, 12); In(v, "FRONT", "in_wheel_f", 24, 12, 26, 78, 66, 26, 13); In(v, "FRONT", "in_mirror", 16, 6, 0, 110, 72, 16, 6);
            InPair(v, "FRONT", "in_seat_f", 30, 24, 26, 86, 96, 30, 24); InPair(v, "FRONT", "in_seat_f", 30, 24, 30, 84, 160, 30, 22, 0.8f);
            InPair(v, "SIDE", "in_seat_s", 22, 28, 26, 82, 88, 22, 28); InPair(v, "SIDE", "in_seat_s", 22, 28, 30, 80, 160, 22, 26); InPair(v, "SIDE", "in_rseat_s", 24, 18, 30, 80, 238, 24, 18);
            In(v, "SIDE", "in_wheel_f", 24, 12, 20, 78, 68, 6, 20); InSolidPair(v, 44, 66, 54, 24, 10);
            In(v, "BACK", "in_rseat_b", 96, 18, 0, 82, 246, 96, 18); InPair(v, "BACK", "in_seat_f", 30, 24, 26, 84, 166, 30, 22, 0.75f);
            v.detail = c =>
            {
                CommonDetail(c, v, chromeBelt: false);
                var rr = c.R("SIDE_R"); var fuel = Part("dt_fuel", 9, 9, C(220, 220, 216));
                VehicleFormDetail.BlitScaled(c, rr, fuel, 236, 54, 9, 9, false, VehicleFormDetail.PaintTint(v.paint, fuel)); // 給油口（右）
                var l = c.R("SIDE_L"); // スライドドアのレール（2ドットの暗い溝と、めっきの縁）
                VehicleFormDetail.HLineColor(c, l, 176, 272, 66, C(0x1E, 0x20, 0x24)); VehicleFormDetail.HLineColor(c, l, 176, 272, 65, C(0x2A, 0x2C, 0x30)); VehicleFormDetail.HLine(c, l, 176, 272, 67, 1.15f);
                Flaps(c, v, 6, 10, rearOnly: false);
                var top = c.R("TOP"); float hm = v.W * 0.5f;
                VehicleFormDetail.BlitAcross(c, top, Part("dt_cowl", 100, 6, C(30, 32, 36)), 34, hm - 50, 5, 100);
                for (int s = 74; s < 280; s++) { c.Set(top, s, Mathf.FloorToInt(hm - 47), Composer.Mul(c.Get(top, s, Mathf.FloorToInt(hm - 47)), 0.75f)); c.Set(top, s, Mathf.FloorToInt(hm + 46), Composer.Mul(c.Get(top, s, Mathf.FloorToInt(hm + 46)), 0.75f)); } // 屋根の雨どい
                Ribs(c, top, 84, 276, 16, hm, 40); // 屋根の補強の筋（屋根のふくらみの明暗）
                var f = c.R("FRONT");
                var fb = Part("dt_fbumper", 96, 20, C(220, 220, 216)); VehicleFormDetail.BlitScaled(c, f, fb, 7, 15, 96, 19, false, VehicleFormDetail.PaintTint(v.paint, fb));
                var fog = Part("dt_fog", 10, 6, C(200, 206, 210)); c.Blit(f, fog, 12, 21); c.Blit(f, fog, 88, 21, true);
                c.Blit(f, Part("ca_plate", 22, 11, C(232, 232, 224)), 43, 23);
                VehicleFormDetail.Frame(c, f, 9, 36, 32, 51, 0.6f); VehicleFormDetail.Frame(c, f, 75, 36, 98, 51, 0.6f);
                var bk = c.R("BACK");
                var rb = Part("dt_rbumper", 96, 20, C(220, 220, 216)); VehicleFormDetail.BlitScaled(c, bk, rb, 7, 15, 96, 19, false, VehicleFormDetail.PaintTint(v.paint, rb));
                VehicleFormDetail.HLineColor(c, bk, 30, 78, 54, C(0xB0, 0xB6, 0xBC)); VehicleFormDetail.HLine(c, bk, 30, 78, 53, 0.7f); // 跳ね上げ扉のめっきの帯
                c.Blit(bk, Part("ca_plate", 22, 11, C(232, 232, 224)), 43, 42);
                var ws = c.R("WS"); var wp = Part("dt_wiper", 44, 5, C(30, 32, 36)); c.Blit(ws, wp, 10, 1); c.Blit(ws, wp, 56, 1);
                var rw = c.R("RW"); VehicleFormDetail.BlitScaled(c, rw, wp, 40, 1, 30, 4); // 後ろのワイパー
            };
            return v;
        }

        // ================= トラック（運転席が前の端、箱の荷台） =================
        public static Def Truck(string name, Color32 cab)
        {
            var v = new Def { name = name, kind = "car_truck", L = 384, W = 120, H = 159, paint = cab, label = "トラック（形を正）", oldSide = Old("car_truck", null) };
            var b = new Body
            {
                s0 = 0, s1 = 100,
                yb = new Curve(0, 28, 100, 30),
                S = new Curve(0, 44, 2.99f, 44, 3, 86, 100, 86),
                G = new Curve(0, 44, 2.99f, 44, 3, 86, 14, 132, 100, 134),
                T = new Curve(0, 44, 2.99f, 44, 3, 86, 14, 134, 100, 136),
                crown = new Curve(0, 0, 2.99f, 0, 3, 0.5f, 14, 2, 100, 2),
                hw = Curve.Const(58), rocker = Curve.Const(34), bumperTop = Curve.Const(44),
                cornerF = 6, cornerR = 2, shoulderIn = 2, shoulderDrop = 2, tumble = 0.05f, roofCorner = 4,
                wshield = (3, 14), bumperF = 12, step = 3,
                roofCornerAt = new Curve(0, 0, 2.99f, 0, 3, 4, 100, 4),
            };
            Both(b, (3, 64));
            v.bodies.Add(b);
            var box = new Body
            {
                region = "BOX_", s0 = 106, s1 = 384,
                yb = Curve.Const(62), S = Curve.Const(158), G = Curve.Const(158), crown = Curve.Const(0), hw = Curve.Const(60),
                rocker = Curve.Const(62), bumperTop = Curve.Const(62),
                cornerF = 2, cornerR = 2, shoulderIn = 1, shoulderDrop = 1, tumble = 0f, roofCorner = 1.5f, step = 6,
            };
            v.bodies.Add(box);
            v.axles.Add(new Axle { s = 54, r = 22, width = 14, archR = 25 });
            v.axles.Add(new Axle { s = 262, r = 22, width = 20, dual = true, arch = false });
            v.axles.Add(new Axle { s = 322, r = 22, width = 20, dual = true, arch = false });
            Pair(v.parts, Role.Light, "FRONT", 34, 54, 46, 58, 2, 3);           // 前照灯 20×12
            v.parts.Add(Box(Role.Bumper, "FRONT", -28, 60, 2.5f, 28, 78, 3));   // 通気口のパネル 56×18
            Pair(v.parts, Role.Under, "SOLID", 24, 32, 40, 62, 14, 380, "under"); // 車台の枠
            v.parts.Add(Box(Role.Trim, "SIDE", -56, 34, 120, -38, 56, 170, "rim"));   // 燃料タンク（左）。2026-12-10 塊A2：横の面に部品の絵（荷台の区画の、箱の下の空いた所に描く）
            v.parts.Add(Box(Role.Bumper, "SOLID", -56, 30, 378, 56, 38, 381, "trim")); // 後ろの突入防止の棒
            Pair(v.parts, Role.Light, "BACK", 34, 52, 30, 38, 381, 382);        // 尾灯 18×8（棒の上）
            Pair(v.parts, Role.Trim, "SOLID", 38, 60, 46, 50, 238, 346, "trim");  // 泥よけ
            Pair(v.parts, Role.Trim, "SIDE", 48, 57, 31, 34, 18, 50, "trim");    // 乗り降りの段。2026-12-10 塊A2：横の面に部品の絵
            v.mirror = new MirrorDef { s = 4, y = 100, h = 26, w = 8, d = 6, arm = 12, armH = 3, hang = true };
            v.draw = c =>
            {
                var handle = Part("ca_handle", 8, 3, C(200, 206, 212));
                foreach (var n in new[] { "SIDE_L", "SIDE_R" })
                {
                    var r = c.R(n);
                    c.Seam(r, 16, 36, 16, 85); c.Seam(r, 66, 36, 66, 85); c.Seam(r, 17, 36, 65, 36, 0, -1);
                    c.Blit(r, handle, 56, 79);
                }
                var f = c.R("FRONT");
                var head = Part("tr_head", 20, 12, C(216, 224, 228)); c.Blit(f, head, 6, 46); c.Blit(f, head, 94, 46, true);
                c.Blit(f, Part("tr_grille", 56, 18, C(30, 32, 36)), 32, 60);
                c.Blit(f, Part("ca_plate", 22, 11, C(232, 232, 224)), 49, 31);
                // 荷台：上と下の枠（暗い帯）、柱、後ろの扉
                foreach (var n in new[] { "BOX_SIDE_L", "BOX_SIDE_R" })
                {
                    var r = c.R(n);
                    for (int y = 62; y < 66; y++) for (int x = -4; x < r.w + 4; x++) c.Set(r, x, y, Composer.Mul(c.Get(r, x, y), 0.72f));
                    for (int y = 154; y < 159; y++) for (int x = -4; x < r.w + 4; x++) c.Set(r, x, y, Composer.Mul(c.Get(r, x, y), 0.8f));
                    for (int k = 1; k < 6; k++) { float s = k * 278f / 6f; c.Seam(r, s, 66, s, 153); }
                }
                var bb = c.R("BOX_BACK");
                c.Seam(bb, 60, 64, 60, 156); c.Seam(bb, 3, 64, 3, 156); c.Seam(bb, 117, 64, 117, 156); c.Seam(bb, 4, 155, 116, 155, 0, -1);
                var latch = Part("tr_latch", 6, 56, C(200, 206, 212));
                foreach (var u in new[] { 14, 46, 68, 100 }) c.Blit(bb, latch, u, 82);
                var tail = Part("tr_tail", 18, 8, C(176, 40, 40)); c.Blit(bb, tail, 8, 30); c.Blit(bb, tail, 94, 30, true);
                c.Blit(bb, Part("ca_plate", 22, 11, C(232, 232, 224)), 49, 66);
            };
            // ---- 2026-12-10 塊A2：描き込み（形はそのまま。箱の荷台なので「あおり」はなく、代わりに箱の下の枠のフックを描く★） ----
            v.wheelSprite = "wh_truck_f"; v.wheelSprite2 = "wh_truck_r"; v.treadSprite = "wh_tread";
            box.tileSoft = 0.6f; // ★荷台のアルミの絵の縦の筋を弱める（前回、斜め上から細かい縦の筋の模様に見えた）
            In(v, "FRONT", "in_dash", 100, 12, 0, 86, 22, 112, 14); In(v, "FRONT", "in_wheel_f", 24, 12, 30, 96, 30, 32, 14); In(v, "FRONT", "in_mirror", 16, 6, 0, 126, 16, 14, 5);
            InPair(v, "FRONT", "in_seat_f", 30, 24, 30, 106, 62, 34, 28); In(v, "FRONT", "in_seat_f", 30, 24, 0, 100, 64, 26, 22, 0.9f);
            InPair(v, "SIDE", "in_seat_s", 22, 28, 30, 104, 58, 24, 30); In(v, "SIDE", "in_wheel_f", 24, 12, 22, 98, 30, 6, 22); InSolidPair(v, 50, 86, 20, 24, 12);
            v.detail = c =>
            {
                CommonDetail(c, v, chromeBelt: false);
                var step = Part("tb_step", 14, 8, C(30, 32, 36));
                foreach (var n in new[] { "SIDE_L", "SIDE_R" }) { var r = c.R(n); for (int s = 18; s < 50; s += 16) VehicleFormDetail.BlitScaled(c, r, step, s, 29, 16, 6); }
                var bl = c.R("BOX_SIDE_L"); VehicleFormDetail.BlitScaled(c, bl, Part("tb_tank", 50, 22, C(184, 188, 192)), 120 - 106, 34, 50, 22); // 燃料タンク
                var rail = Part("tb_rail", 48, 8, C(168, 172, 176)); var refl = Part("tb_reflector", 8, 5, C(156, 32, 32));
                foreach (var n in new[] { "BOX_SIDE_L", "BOX_SIDE_R" })
                {
                    var r = c.R(n);
                    for (int x = -4; x < r.w + 4; x++) for (int y = 62; y < 70; y++) c.Set(r, x, y, rail.Wrap(x, y - 62)); // 箱の下の枠とフック
                    for (int x = -4; x < r.w + 4; x++) { c.Set(r, x, 70, Composer.Mul(c.Get(r, x, 70), 0.7f)); c.Set(r, x, 154, Composer.Mul(c.Get(r, x, 154), 1.12f)); }
                    for (int s = 40; s < r.w - 20; s += 70) c.Blit(r, refl, s, 72); // 横の反射板
                }
                var bt = c.R("BOX_TOP"); for (int s = 10; s < bt.w - 4; s += 23) c.Seam(bt, s, -2, s, bt.h + 2); // 箱の屋根の補強の筋
                Ribs(c, c.R("TOP"), 18, 96, 12, v.W * 0.5f, 46); // 運転台の屋根の筋
                var bb = c.R("BOX_BACK");
                c.Blit(bb, refl, 6, 64); c.Blit(bb, refl, 106, 64); // 後ろの反射板
                foreach (var y in new[] { 78, 112, 146 }) { c.Rect(bb, 1, y, 4, y + 4, new Color32(0x50, 0x54, 0x58, 255)); c.Rect(bb, 116, y, 119, y + 4, new Color32(0x50, 0x54, 0x58, 255)); } // 扉の蝶番
                var f = c.R("FRONT");
                c.FillPaint(f, new Color32(116, 120, 124, 255), 29, 44, -4, f.w + 4); // バンパー（灰色の塗装）
                VehicleFormDetail.HLine(c, f, -4, f.w + 4, 43, 1.18f); VehicleFormDetail.HLine(c, f, -4, f.w + 4, 29, 0.6f);
                var fog = Part("dt_fog", 10, 6, C(200, 206, 210)); c.Blit(f, fog, 14, 34); c.Blit(f, fog, 96, 34, true);
                c.Blit(f, Part("ca_plate", 22, 11, C(232, 232, 224)), 49, 31);
                VehicleFormDetail.Frame(c, f, 5, 45, 26, 58, 0.6f); VehicleFormDetail.Frame(c, f, 93, 45, 114, 58, 0.6f);
                var ws = c.R("WS"); var wp = Part("dt_wiper", 44, 5, C(30, 32, 36)); VehicleFormDetail.BlitScaled(c, ws, wp, 12, 1, 50, 5); VehicleFormDetail.BlitScaled(c, ws, wp, 62, 1, 50, 5);
            };
            return v;
        }

        // ================= 路線バス =================
        public static Def Bus(string name, Color32 body, Color32 band)
        {
            var v = new Def { name = name, kind = "car_bus", L = 640, W = 158, H = 204, paint = body, label = "路線バス（形を正）", oldSide = Old("car_bus", null) };
            var b = new Body
            {
                s0 = 0, s1 = 640,
                yb = new Curve(0, 24, 30, 20, 610, 20, 640, 28),
                S = new Curve(0, 34, 2.99f, 34, 3, 58, 64, 58, 66, 96, 634.99f, 96, 635, 36, 640, 36),
                // 左（扉の側）：前の扉 28〜62、中の扉 300〜332 は、窓の下の端が床の近くまで下がる
                SL = new Curve(0, 34, 2.99f, 34, 3, 58, 28, 58, 28.01f, 22, 62, 22, 62.01f, 58, 64, 58, 66, 96, 300, 96, 300.01f, 22, 332, 22, 332.01f, 96, 634.99f, 96, 635, 36, 640, 36),
                G = new Curve(0, 34, 2.99f, 34, 3, 58, 10, 172, 632, 172, 634.99f, 140, 635, 36, 640, 36),
                T = new Curve(0, 34, 2.99f, 34, 3, 58, 10, 172, 16, 196, 632, 196, 634.99f, 140, 635, 36, 640, 36),
                crown = new Curve(0, 0, 10, 0, 16, 3, 632, 3, 634.99f, 0, 640, 0),
                hw = Curve.Const(79), rocker = Curve.Const(26), bumperTop = new Curve(0, 34, 320, 34, 320.01f, 36, 640, 36),
                cornerF = 8, cornerR = 6, shoulderIn = 2, shoulderDrop = 2, tumble = 0.03f, roofCorner = 8,
                wshield = (3, 10), rwin = (632, 634.99f), bumperF = 40, bumperR = 600, step = 4,
                roofCornerAt = new Curve(0, 0, 2.99f, 0, 3, 8, 634.99f, 8, 635, 0, 640, 0),
            };
            var wins = new[] { (68f, 124f), (128f, 184f), (188f, 244f), (248f, 296f), (336f, 392f), (396f, 452f), (456f, 512f), (516f, 572f), (576f, 628f) };
            foreach (var w in wins) { b.glassL.Add(w); b.glassR.Add(w); }
            b.glassL.Add((3, 28)); b.glassL.Add((28, 62)); b.glassL.Add((300, 332));
            b.glassR.Add((3, 64)); b.glassR.Add((300, 332));
            BothTrim(b, (64, 68), (124, 128), (184, 188), (244, 248), (296, 300), (332, 336), (392, 396), (452, 456), (512, 516), (572, 576));
            b.trimL.Add((62, 64));
            v.bodies.Add(b);
            v.axles.Add(new Axle { s = 150, r = 25, width = 16, archR = 29 }); v.axles.Add(new Axle { s = 480, r = 25, width = 22, dual = true, archR = 29 });
            Pair(v.parts, Role.Light, "FRONT", 50, 72, 40, 52, 2, 3);           // 前照灯 22×12
            Pair(v.parts, Role.Light, "BACK", 64, 74, 60, 90, 635, 636);        // 尾灯 10×30
            v.parts.Add(Box(Role.Bumper, "BACK", -30, 50, 635, 30, 74, 635.5f)); // 機関部の格子 60×24
            v.parts.Add(Box(Role.Trim, "TOP", -40, 202, 230, 40, 215, 430, "rim")); // 屋根の上の冷房の箱（2026-12-10 塊A2：上の面に部品の絵。屋根の区画の、箱の下の隠れる所に描く）
            v.mirror = new MirrorDef { s = -10, y = 136, h = 30, w = 9, d = 8, arm = 8, armH = 3, hang = true };
            v.draw = c =>
            {
                foreach (var n in new[] { "SIDE_L", "SIDE_R" })
                {
                    var r = c.R(n);
                    c.FillPaint(r, band, 80, 92);                                  // 窓の下の帯（クリーム色）
                    for (int x = -4; x < r.w + 4; x++) { c.Set(r, x, 79, Composer.Mul(c.Get(r, x, 79), 0.7f)); c.Set(r, x, 92, Composer.Mul(c.Get(r, x, 92), 1.1f)); }
                    // 扉：2026-12-10 塊A2 で、部品の絵で描く（detail）
                }
                var f = c.R("FRONT");
                var head = Part("bu_head", 22, 12, C(216, 224, 228)); c.Blit(f, head, 7, 40); c.Blit(f, head, 129, 40, true);
                c.Blit(f, Part("ca_plate", 22, 11, C(232, 232, 224)), 68, 36);
                c.Blit(f, Part("bu_sign", 60, 12, C(20, 21, 24)), 49, 178);
                var bk = c.R("BACK");
                var tail = Part("bu_tail", 10, 30, C(176, 40, 40)); c.Blit(bk, tail, 5, 60); c.Blit(bk, tail, 143, 60, true);
                c.Blit(bk, Part("bu_grille", 60, 24, C(140, 144, 148)), 49, 50);
                c.Blit(bk, Part("ca_plate", 22, 11, C(232, 232, 224)), 68, 80);
                c.FillPaint(bk, band, 96, 104); // 後ろの帯
                var ws = c.R("WS"); var pil = new Color32(0x1E, 0x20, 0x24, 255);
                for (int y = -4; y < ws.h + 4; y++) for (int x = 77; x < 82; x++) c.Set(ws, x, y, pil); // 前の窓の中央の柱
                for (int x = -4; x < ws.w + 4; x++) for (int y = 60; y < 63; y++) c.Set(ws, x, y, pil);  // 前の窓の上下の境（上は行き先の表示の下の窓）
            };
            // ---- 2026-12-10 塊A2：描き込み（形はそのまま） ----
            v.wheelSprite = "wh_bus_f"; v.wheelSprite2 = "wh_bus_r"; v.treadSprite = "wh_tread";
            In(v, "FRONT", "in_dash", 100, 12, 0, 88, 22, 150, 16); In(v, "FRONT", "in_wheel_f", 24, 12, 50, 104, 32, 36, 14);
            In(v, "FRONT", "in_seat_f", 30, 24, 50, 116, 60, 36, 32); v.interior.Add(new VehicleFormDetail.InItem("FRONT", null, 1, 1, 12, 96, 50, 14, 34) { solid = C(70, 72, 76) }); // 運転席、運賃箱
            foreach (var s in new[] { 150f, 230f, 380f, 460f }) InPair(v, "FRONT", "in_seat_f", 30, 24, 50, 66, s, 34, 34, 0.85f);
            foreach (var s in new[] { 100f, 160f, 220f, 380f, 440f, 500f, 560f }) InPair(v, "SIDE", "in_bus_strap", 56, 16, 28, 160, s, 56, 16);
            foreach (var s in new[] { 96f, 230f, 270f, 360f, 410f, 530f, 580f }) InPair(v, "SIDE", "in_bus_seat_s", 40, 30, 62, 74, s, 40, 30);
            In(v, "SIDE", "in_seat_s", 22, 28, 50, 114, 58, 26, 32);
            v.detail = c =>
            {
                CommonDetail(c, v, chromeBelt: false);
                var l = c.R("SIDE_L");
                VehicleFormDetail.BlitScaled(c, l, Part("bu_door_f", 34, 142, C(30, 32, 36)), 28, 22, 34, 150, false, VehicleFormDetail.KeepGlass);
                VehicleFormDetail.BlitScaled(c, l, Part("bu_door_m", 32, 142, C(30, 32, 36)), 300, 22, 32, 150, false, VehicleFormDetail.KeepGlass);
                VehicleFormDetail.BlitScaled(c, l, Part("bu_sign", 60, 12, C(20, 21, 24)), 72, 150, 48, 10); // 横の行き先の表示（前の扉のうしろの窓）
                var topw = Part("bu_topwin", 52, 12, C(30, 32, 36)); var hatch = Part("bu_hatch", 48, 22, C(220, 220, 216));
                var wins = new[] { (68f, 124f), (128f, 184f), (188f, 244f), (248f, 296f), (336f, 392f), (396f, 452f), (456f, 512f), (516f, 572f), (576f, 628f) };
                foreach (var n in new[] { "SIDE_L", "SIDE_R" })
                {
                    var r = c.R(n);
                    foreach (var (a, b) in wins) { if (n == "SIDE_L" && a == 68f) continue; VehicleFormDetail.BlitScaled(c, r, topw, a + 1, 156, b - a - 2, 14, false, VehicleFormDetail.KeepGlass); } // 窓の上の小窓
                    foreach (var s in n == "SIDE_L" ? new[] { 192f, 246f, 346f, 400f, 532f, 584f } : new[] { 192f, 246f, 300f, 346f, 400f, 532f, 584f })
                        VehicleFormDetail.BlitScaled(c, r, hatch, s, 28, 44, 20, false, VehicleFormDetail.PaintTint(v.paint, hatch)); // 車体の下の点検ぶた
                }
                var top = c.R("TOP"); float hm = v.W * 0.5f;
                VehicleFormDetail.BlitScaled(c, top, Part("bu_ac", 200, 80, C(216, 218, 216)), 230, hm - 40, 200, 80); // 冷房の箱の上の面
                VehicleFormDetail.Frame(c, top, 520, Mathf.FloorToInt(hm - 24), 566, Mathf.FloorToInt(hm + 24), 0.6f); VehicleFormDetail.Frame(c, top, 521, Mathf.FloorToInt(hm - 23), 565, Mathf.FloorToInt(hm + 23), 1.1f); // 屋根の点検口
                for (int s = 16; s < 632; s++) { c.Set(top, s, Mathf.FloorToInt(hm - 70), Composer.Mul(c.Get(top, s, Mathf.FloorToInt(hm - 70)), 0.75f)); c.Set(top, s, Mathf.FloorToInt(hm + 69), Composer.Mul(c.Get(top, s, Mathf.FloorToInt(hm + 69)), 0.75f)); } // 雨どい
                var f = c.R("FRONT");
                c.FillPaint(f, new Color32(64, 68, 72, 255), 24, 35, -4, f.w + 4); VehicleFormDetail.HLine(c, f, -4, f.w + 4, 34, 1.2f); // 前のバンパー（暗い灰色）
                c.Blit(f, Part("ca_plate", 22, 11, C(232, 232, 224)), 68, 36);
                VehicleFormDetail.Frame(c, f, 6, 39, 29, 52, 0.6f); VehicleFormDetail.Frame(c, f, 128, 39, 151, 52, 0.6f);
                var ws = c.R("WS"); var wp = Part("dt_wiper", 44, 5, C(30, 32, 36)); VehicleFormDetail.BlitScaled(c, ws, wp, 16, 2, 58, 6); VehicleFormDetail.BlitScaled(c, ws, wp, 86, 2, 58, 6, true);
            };
            return v;
        }

        // ================= 一覧と、作り直しの入口 =================
        /// <summary>標準の街と街の暮らしが使う7台（Prefab の名前は今のまま。中身を形を正にした車に入れ替える）。</summary>
        public static List<Def> All() => new()
        {
            Sedan("Car01_C3_Red", C(170, 64, 52), "red"), Sedan("Car01_C3_Blue", C(56, 88, 140), "blue"),
            Sedan("Car01_C3_White", C(222, 222, 212), "white"), Sedan("Car01_C3_Silver", C(152, 156, 158), "silver"),
            Van("Van01_C3", C(44, 108, 74)), Truck("Truck01_C3", C(52, 120, 82)), Bus("Bus01_C3", C(54, 118, 86), C(236, 226, 196)),
        };

        public const string Backup = "_20261210";

        /// <summary>直す前の車（7台）を、_20261210 の名前で残す（Prefab と、メッシュ・ドアミラーのメッシュの写し。マテリアルと絵は共用）。すでにあれば何もしない。</summary>
        public static string KeepOld()
        {
            var log = new List<string>();
            foreach (var d in All())
            {
                string src = $"{PixelAssetUtil.PrefabFolder}/{d.name}.prefab", dst = $"{PixelAssetUtil.PrefabFolder}/{d.name}{Backup}.prefab";
                if (AssetDatabase.LoadAssetAtPath<GameObject>(dst) != null) { log.Add($"{d.name}{Backup}：既にある"); continue; }
                string mSrc = $"{VehicleShell.MeshFolder}/{d.name}_Mesh.asset", mDst = $"{VehicleShell.MeshFolder}/{d.name}{Backup}_Mesh.asset";
                string mmSrc = $"{VehicleShell.MeshFolder}/{d.name}_Mirror_Mesh.asset", mmDst = $"{VehicleShell.MeshFolder}/{d.name}{Backup}_Mirror_Mesh.asset";
                AssetDatabase.CopyAsset(mSrc, mDst); bool hasMirror = File.Exists(mmSrc) && AssetDatabase.CopyAsset(mmSrc, mmDst);
                AssetDatabase.CopyAsset(src, dst);
                var root = PrefabUtility.LoadPrefabContents(dst);
                try
                {
                    root.GetComponent<MeshFilter>().sharedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(mDst);
                    var ch = root.transform.Find(MirrorChild);
                    if (ch != null && hasMirror) ch.GetComponent<MeshFilter>().sharedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(mmDst);
                    PrefabUtility.SaveAsPrefabAsset(root, dst);
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
                log.Add($"{d.name} → {d.name}{Backup}（メッシュ{(hasMirror ? "・ドアミラー" : "")}を写した）");
            }
            AssetDatabase.SaveAssets();
            return string.Join("\n", log);
        }

        public static string BuildAll(string only = null)
        {
            var log = new List<string>();
            foreach (var d in All()) if (only == null || d.name == only) log.Add(VehicleForm.Build(d));
            AssetDatabase.SaveAssets();
            return string.Join("\n", log);
        }

        [MenuItem("PixelCity/車/形を正にした車を作る（2026-12-10 塊A。直す前の車を _20261210 で残してから、_C3 の7台を作り直す）")]
        public static void MenuBuild() { Debug.Log("[PixelCity] " + KeepOld()); Debug.Log("[PixelCity] " + BuildAll()); }

        public const string BackupB = "_20261210b";

        /// <summary>
        /// 2026-12-10 塊A2：描き込む前の、形を正にした車（7台）を、_20261210b の名前で残す。
        /// Prefab、メッシュ、ドアミラーのメッシュ、1台1枚の絵、面の役割ごとのマテリアル（絵を写しに付け替える）を写す。すでにあれば何もしない。
        /// </summary>
        public static string KeepFormCopy(string suffix = BackupB)
        {
            var log = new List<string>();
            foreach (var d in All())
            {
                string n = d.name, dst = $"{PixelAssetUtil.PrefabFolder}/{n}{suffix}.prefab";
                if (AssetDatabase.LoadAssetAtPath<GameObject>(dst) != null) { log.Add($"{n}{suffix}：既にある"); continue; }
                string tex = $"{FormFolder}/{n}_form.png", texDst = $"{FormFolder}/{n}{suffix}_form.png";
                if (!AssetDatabase.CopyAsset(tex, texDst)) throw new System.Exception("絵を写せません: " + tex);
                var texCopy = AssetDatabase.LoadAssetAtPath<Texture2D>(texDst); PixelDensitySettings.Set(texCopy, Dpu);
                string mSrc = $"{MeshFolder}/{n}_Form_Mesh.asset", mDst = $"{MeshFolder}/{n}{suffix}_Form_Mesh.asset";
                string mmSrc = $"{MeshFolder}/{n}_Form_Mirror_Mesh.asset", mmDst = $"{MeshFolder}/{n}{suffix}_Form_Mirror_Mesh.asset";
                AssetDatabase.CopyAsset(mSrc, mDst); bool hasMirror = File.Exists(mmSrc) && AssetDatabase.CopyAsset(mmSrc, mmDst);
                // マテリアル：元の名前 → 写しの名前
                var map = new Dictionary<Material, Material>();
                var src = AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/{n}.prefab");
                foreach (var mr in src.GetComponentsInChildren<MeshRenderer>(true))
                    foreach (var m in mr.sharedMaterials)
                    {
                        if (m == null || map.ContainsKey(m)) continue;
                        string mp = AssetDatabase.GetAssetPath(m), mpDst = $"{PixelAssetUtil.MaterialFolder}/{m.name.Replace(n + "_Form", n + suffix + "_Form")}.mat";
                        if (mp == mpDst || !AssetDatabase.CopyAsset(mp, mpDst)) throw new System.Exception("マテリアルを写せません: " + mp);
                        var mc = AssetDatabase.LoadAssetAtPath<Material>(mpDst); mc.SetTexture("_BaseMap", texCopy); mc.SetTexture("_MainTex", texCopy); EditorUtility.SetDirty(mc);
                        map[m] = mc;
                    }
                AssetDatabase.CopyAsset($"{PixelAssetUtil.PrefabFolder}/{n}.prefab", dst);
                var root = PrefabUtility.LoadPrefabContents(dst);
                try
                {
                    root.GetComponent<MeshFilter>().sharedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(mDst);
                    var ch = root.transform.Find(MirrorChild);
                    if (ch != null && hasMirror) ch.GetComponent<MeshFilter>().sharedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(mmDst);
                    foreach (var mr in root.GetComponentsInChildren<MeshRenderer>(true)) mr.sharedMaterials = mr.sharedMaterials.Select(m => m != null && map.TryGetValue(m, out var mc) ? mc : m).ToArray();
                    PrefabUtility.SaveAsPrefabAsset(root, dst);
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
                log.Add($"{n} → {n}{suffix}（メッシュ{(hasMirror ? "・ドアミラー" : "")}・絵・マテリアル {map.Count}）");
            }
            AssetDatabase.SaveAssets();
            return string.Join("\n", log);
        }

        [MenuItem("PixelCity/車/車の描き込みを増やす（2026-12-10 塊A2。描き込む前の車を _20261210b で残してから、_C3 の7台を作り直す）")]
        public static void MenuBuildDetail() { Debug.Log("[PixelCity] " + KeepFormCopy()); Debug.Log("[PixelCity] " + BuildAll()); }
    }
}
