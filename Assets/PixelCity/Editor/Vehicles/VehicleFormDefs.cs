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
                    // 給油口のふた（角の丸い四角の継ぎ目。左右とも同じ位置）
                    c.Seam(r, 229, 47, 235, 47, 0, -1); c.Seam(r, 229, 55, 235, 55, 0, -1); c.Seam(r, 228, 48, 228, 54); c.Seam(r, 236, 48, 236, 54);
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
                var ws = c.R("WS"); c.Seam(ws, 12, 2, 50, 3, 0, 0); c.Seam(ws, 56, 2, 94, 3, 0, 0); // ワイパー
            };
            return v;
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
                    else { c.Seam(r, 237, 54, 243, 54, 0, -1); c.Seam(r, 237, 62, 243, 62, 0, -1); c.Seam(r, 236, 55, 236, 61); c.Seam(r, 244, 55, 244, 61); } // 給油口（右）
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
                var ws = c.R("WS"); c.Seam(ws, 12, 2, 50, 3, 0, 0); c.Seam(ws, 56, 2, 94, 3, 0, 0);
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
            v.parts.Add(Box(Role.Trim, "SOLID", -56, 34, 120, -38, 56, 170, "rim"));  // 燃料タンク（左）
            v.parts.Add(Box(Role.Bumper, "SOLID", -56, 30, 378, 56, 38, 381, "trim")); // 後ろの突入防止の棒
            Pair(v.parts, Role.Light, "BACK", 34, 52, 30, 38, 381, 382);        // 尾灯 18×8（棒の上）
            Pair(v.parts, Role.Trim, "SOLID", 38, 60, 46, 50, 238, 346, "trim");  // 泥よけ
            Pair(v.parts, Role.Trim, "SOLID", 48, 57, 31, 34, 18, 50, "rim");    // 乗り降りの段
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
                var ws = c.R("WS"); c.Seam(ws, 14, 2, 56, 3, 0, 0); c.Seam(ws, 64, 2, 106, 3, 0, 0);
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
            v.parts.Add(Box(Role.Trim, "SOLID", -40, 202, 230, 40, 215, 430, "rim")); // 屋根の上の冷房の箱
            v.mirror = new MirrorDef { s = -10, y = 136, h = 30, w = 9, d = 8, arm = 8, armH = 3, hang = true };
            v.draw = c =>
            {
                foreach (var n in new[] { "SIDE_L", "SIDE_R" })
                {
                    var r = c.R(n);
                    c.FillPaint(r, band, 80, 92);                                  // 窓の下の帯（クリーム色）
                    for (int x = -4; x < r.w + 4; x++) { c.Set(r, x, 79, Composer.Mul(c.Get(r, x, 79), 0.7f)); c.Set(r, x, 92, Composer.Mul(c.Get(r, x, 92), 1.1f)); }
                    if (n == "SIDE_L")
                    {
                        foreach (var (a0, a1) in new[] { (28f, 62f), (300f, 332f) })
                        {
                            float mid = (a0 + a1) * 0.5f; var gray = C(0x5A, 0x5E, 0x64);
                            for (int y = 22; y < 172; y++) { c.Set(r, Mathf.FloorToInt(mid), y, gray); c.Set(r, Mathf.FloorToInt(mid) - 1, y, gray); }
                            for (int x = Mathf.FloorToInt(a0); x < a1; x++) { c.Set(r, x, 100, gray); c.Set(r, x, 101, gray); c.Set(r, x, 140, gray); }
                        }
                    }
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
                c.Seam(ws, 20, 4, 70, 14, 0, 0); c.Seam(ws, 88, 14, 138, 4, 0, 0); // ワイパー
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
    }
}
