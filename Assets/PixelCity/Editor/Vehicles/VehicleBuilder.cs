using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 車の形を作る（2026-12-08 まとめ作業 塊C）。設定値（Art/Models/Vehicles/（名前）_Spec.asset：VehicleSpec）から、
    /// メッシュ（Art/Models/Vehicles/（名前）_Mesh.asset）と Prefab（Prefabs/（名前）.prefab）を作る。
    /// 設定値の中身は、このクラスの Fill… に書く（作り直せるように）。メニュー「PixelCity > 車を再生成（コードの値で上書き）」。
    /// 絵は計算で描いた色（塗装の絵 paint_base_01 に色を掛けたマテリアル）。1マス128ドットの絵のまま貼る。
    /// 前は +Z。左側通行なので、バスの乗り口は左の横（−X）。
    /// </summary>
    public static class VehicleBuilder
    {
        const float Dot = 1f / PixelAssetUtil.DotsPerUnit;
        public const string Folder = PixelAssetUtil.ModelFolder + "/Vehicles";

        // サブメッシュ
        const int Body = 0, Cabin = 1, Glass = 2, Tire = 3, Hub = 4, Trim = 5, Head = 6, Tail = 7, Plate = 8, Stripe = 9, Cargo = 10;

        /// <summary>置く車の一覧：Prefab の名前と、設定値の作り方。乗用車は1つの形に色が4通り。</summary>
        public static readonly (string name, Action<VehicleSpec> fill)[] Catalog =
        {
            ("Car01_Red", s => Sedan(s, new Color32(0xB0, 0x3C, 0x34, 0xFF))),
            ("Car01_Blue", s => Sedan(s, new Color32(0x3A, 0x5A, 0x8C, 0xFF))),
            ("Car01_White", s => Sedan(s, new Color32(0xE0, 0xDE, 0xD6, 0xFF))),
            ("Car01_Silver", s => Sedan(s, new Color32(0x9A, 0x9E, 0xA4, 0xFF))),
            ("Van01", Van),
            ("Truck01", Truck),
            ("Bus01", Bus),
        };

        /// <summary>乗用車：長さ4.5m（144ドット）、幅1.75m（56ドット）、高さ1.5m（48ドット）。</summary>
        static void Sedan(VehicleSpec s, Color c)
        {
            s.kind = VehicleKind.Sedan; s.bodyColor = c;
            s.size = new Vector3(56 * Dot, 48 * Dot, 144 * Dot);
            s.body = new Vector2(6 * Dot, 24 * Dot);
            s.cabinBottom = new Vector2(-44 * Dot, 28 * Dot); s.cabinTop = new Vector2(-32 * Dot, 8 * Dot);
            s.cabinHalfWidth = new Vector2(26 * Dot, 23 * Dot);
            s.wheel = new Vector3(10 * Dot, 6 * Dot, 88 * Dot);
            s.windowFrame = new Vector3(2 * Dot, 3 * Dot, 3 * Dot);
            s.sidePillars = new[] { 0.46f };
        }

        /// <summary>バン（店の配達）：長さ4.75m（152ドット）、幅1.75m、高さ2.0m（64ドット）。箱形の客室。横の窓は前のドアだけ。白に緑の帯。</summary>
        static void Van(VehicleSpec s)
        {
            s.kind = VehicleKind.Van; s.bodyColor = new Color32(0xE4, 0xE2, 0xD8, 0xFF);
            s.size = new Vector3(56 * Dot, 64 * Dot, 152 * Dot);
            s.body = new Vector2(6 * Dot, 26 * Dot);
            s.cabinBottom = new Vector2(-76 * Dot, 52 * Dot); s.cabinTop = new Vector2(-75 * Dot, 34 * Dot);
            s.cabinHalfWidth = new Vector2(27 * Dot, 26 * Dot);
            s.wheel = new Vector3(10 * Dot, 6 * Dot, 96 * Dot);
            s.windowFrame = new Vector3(4 * Dot, 4 * Dot, 3 * Dot);
            s.sidePillars = new[] { 0.7f }; s.panelSides = true;
            s.stripe = true; s.stripeColor = new Color32(0x4A, 0x7A, 0x5A, 0xFF);
        }

        /// <summary>トラック（2トン、荷台は箱）：長さ6.0m（192ドット）、幅2.0m（64ドット）、高さ2.75m（88ドット）。青い運転台、銀色の荷台。</summary>
        static void Truck(VehicleSpec s)
        {
            s.kind = VehicleKind.Truck; s.bodyColor = new Color32(0x3E, 0x6A, 0x9A, 0xFF);
            s.size = new Vector3(64 * Dot, 88 * Dot, 192 * Dot);
            s.body = new Vector2(10 * Dot, 36 * Dot);
            s.cabinBottom = new Vector2(44 * Dot, 94 * Dot); s.cabinTop = new Vector2(44 * Dot, 86 * Dot);
            s.cabinHalfWidth = new Vector2(31 * Dot, 30 * Dot);
            s.wheel = new Vector3(12 * Dot, 8 * Dot, 116 * Dot);
            s.windowFrame = new Vector3(4 * Dot, 6 * Dot, 3 * Dot);
            s.sidePillars = new float[0]; s.panelSides = false;
            s.size.y = 72 * Dot;                                          // 運転台の屋根
            s.cargo = new Vector3(-96 * Dot, 40 * Dot, 88 * Dot);         // 荷台の箱：後ろの端、前の端、上の高さ
        }

        /// <summary>バス：長さ11m（352ドット）、幅2.5m（80ドット）、高さ3.0m（96ドット）。下が緑、窓のまわりが生成りの2色。左の前に乗り口。</summary>
        static void Bus(VehicleSpec s)
        {
            s.kind = VehicleKind.Bus; s.bodyColor = new Color32(0x4A, 0x7A, 0x5A, 0xFF); s.cabinColor = new Color32(0xE6, 0xE0, 0xCC, 0xFF);
            s.size = new Vector3(80 * Dot, 96 * Dot, 352 * Dot);
            s.body = new Vector2(8 * Dot, 40 * Dot);
            s.wheel = new Vector3(14 * Dot, 8 * Dot, 224 * Dot);
            s.windowFrame = new Vector3(8 * Dot, 0f, 4 * Dot);
            s.door = new Vector2(152 * Dot, 32 * Dot); // 左の前の角（運転席は右の前）
        }

        [MenuItem("PixelCity/車を再生成（コードの値で上書き）")]
        public static void Menu() => Debug.Log("[PixelCity] " + BuildAll());

        public static string BuildAll()
        {
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder(PixelAssetUtil.ModelFolder, "Vehicles");
            var log = new List<string>();
            foreach (var (name, fill) in Catalog)
            {
                string path = $"{Folder}/{name}_Spec.asset";
                var spec = AssetDatabase.LoadAssetAtPath<VehicleSpec>(path);
                var fresh = ScriptableObject.CreateInstance<VehicleSpec>();
                fill(fresh);
                if (spec == null) { fresh.name = name + "_Spec"; AssetDatabase.CreateAsset(fresh, path); spec = fresh; }
                else { EditorUtility.CopySerialized(fresh, spec); spec.name = name + "_Spec"; UnityEngine.Object.DestroyImmediate(fresh); EditorUtility.SetDirty(spec); }
                log.Add(Build(spec, name));
            }
            AssetDatabase.SaveAssets();
            return string.Join("\n", log);
        }

        static Material[] Materials(VehicleSpec s)
        {
            string Hex(Color c) => ColorUtility.ToHtmlStringRGB(c);
            var cabin = s.cabinColor.a > 0f ? s.cabinColor : s.bodyColor;
            return new[]
            {
                StreetPropsBuilder.Paint($"M_CarPaint_{Hex(s.bodyColor)}", s.bodyColor, 0.45f),
                StreetPropsBuilder.Paint($"M_CarPaint_{Hex(cabin)}", cabin, 0.45f),
                StreetPropsBuilder.Paint("M_CarGlass", new Color32(0x3A, 0x48, 0x58, 0xFF), 0.7f),
                StreetPropsBuilder.Paint("M_CarTire", new Color32(0x2C, 0x2C, 0x2E, 0xFF), 0.1f),
                StreetPropsBuilder.Paint("M_PaintSilver", new Color32(0xA4, 0xA6, 0xA8, 0xFF), 0.35f),
                StreetPropsBuilder.Paint("M_CarTrim", new Color32(0x3C, 0x3E, 0x42, 0xFF), 0.3f),
                StreetPropsBuilder.Paint("M_CarHeadlight", new Color32(0xEE, 0xEA, 0xD2, 0xFF), 0.6f),
                StreetPropsBuilder.Paint("M_CarTaillight", new Color32(0xB8, 0x30, 0x2C, 0xFF), 0.5f),
                StreetPropsBuilder.Paint("M_CarPlate", new Color32(0xE4, 0xE4, 0xDC, 0xFF), 0.2f),
                StreetPropsBuilder.Paint($"M_CarPaint_{Hex(s.stripeColor)}", s.stripeColor, 0.45f),
                StreetPropsBuilder.Paint($"M_CarPaint_{Hex(s.cargoColor)}", s.cargoColor, 0.35f),
            };
        }

        public static string Build(VehicleSpec s, string name)
        {
            var mats = Materials(s);
            var b = new PixelMeshBuilder(mats.Length);
            for (int i = 0; i < mats.Length; i++) b.SetUvScale(i, PixelAssetUtil.UvScaleFor(mats[i]));
            if (s.kind == VehicleKind.Bus) BuildBus(b, s); else BuildCar(b, s);
            mats = b.KeepUsed(mats);
            var mesh = PixelAssetUtil.SaveMesh(b, $"{Folder}/{name}_Mesh.asset");
            var prefab = PixelAssetUtil.SavePrefab($"{PixelAssetUtil.PrefabFolder}/{name}.prefab", mesh, mats);
            return $"{AssetDatabase.GetAssetPath(prefab)}（三角形 {mesh.triangles.Length / 3}）";
        }

        // ---- 部品 ----
        static void Box(PixelMeshBuilder b, int sub, Vector3 min, Vector3 max, BoxFaces f = BoxFaces.All) => b.AddBox(sub, Vector3.Min(min, max), Vector3.Max(min, max), f);

        /// <summary>面の上に貼る長方形（面から0.25ドット浮かせる）。normal の側を表に。</summary>
        static void Decal(PixelMeshBuilder b, int sub, Vector3 a, Vector3 c, Vector3 normal)
        {
            // a・c は対角の2点（面の上）。normal に垂直な2つの向きに分ける
            var n = normal.normalized; var off = n * (0.25f * Dot);
            Vector3 u = Mathf.Abs(n.y) > 0.9f ? Vector3.right : Vector3.up, v = Vector3.Cross(n, u).normalized;
            u = Vector3.Cross(v, n).normalized;
            var d = c - a; float du = Vector3.Dot(d, u), dv = Vector3.Dot(d, v);
            Vector3 p0 = a + off, p1 = a + u * du + off, p2 = a + u * du + v * dv + off, p3 = a + v * dv + off;
            b.AddQuadFacing(sub, p0, p1, p2, p3, new Vector2(Vector3.Dot(a, v), Vector3.Dot(a, u)), new Vector2(Vector3.Dot(a, v), Vector3.Dot(a, u) + du),
                new Vector2(Vector3.Dot(a, v) + dv, Vector3.Dot(a, u) + du), new Vector2(Vector3.Dot(a, v) + dv, Vector3.Dot(a, u)), n);
        }

        /// <summary>タイヤ（X に沿う10角柱）と、外側のホイール（銀色の円板）。center はタイヤの中心、side は外の向き（±1）。</summary>
        static void Wheel(PixelMeshBuilder b, Vector3 center, float r, float w, float side)
        {
            const int n = 10;
            Vector3 a = center - Vector3.right * (w * 0.5f), c = center + Vector3.right * (w * 0.5f);
            for (int i = 0; i < n; i++)
            {
                float t0 = 2f * Mathf.PI * (i + 0.5f) / n, t1 = 2f * Mathf.PI * (i + 1.5f) / n;
                Vector3 d0 = new Vector3(0f, Mathf.Cos(t0), Mathf.Sin(t0)), d1 = new Vector3(0f, Mathf.Cos(t1), Mathf.Sin(t1));
                b.AddQuadFacing(Tire, a + d0 * r, c + d0 * r, c + d1 * r, a + d1 * r, new Vector2(0f, 0f), new Vector2(w, 0f), new Vector2(w, r), new Vector2(0f, r), d0 + d1);
                foreach (var (p, dir) in new[] { (a, -1f), (c, 1f) })
                    b.AddTriangle(Tire, p, p + d0 * r, p + d1 * r, Vector2.zero, new Vector2(d0.z, d0.y) * r, new Vector2(d1.z, d1.y) * r, Vector3.right * dir);
            }
            var hubC = (side > 0f ? c : a) + Vector3.right * side * (0.3f * Dot);
            PropMesh.Disc(b, Hub, hubC, r * 0.55f, Vector3.forward, Vector3.up, Vector3.right * side, 8);
        }

        // ---- 乗用車・バン・トラック ----
        static void BuildCar(PixelMeshBuilder b, VehicleSpec s)
        {
            float hw = s.size.x * 0.5f, H = s.size.y, hl = s.size.z * 0.5f, y0 = s.body.x, y1 = s.body.y;
            bool truck = s.kind == VehicleKind.Truck;
            float bodyBack = truck ? s.cabinBottom.x - 2 * Dot : -hl;
            // 車体（下の箱）
            Box(b, Body, new Vector3(-hw, y0, bodyBack), new Vector3(hw, y1, hl), BoxFaces.All);
            // 車体の下（タイヤのあいだの暗い所）と、トラックの台枠
            Box(b, Trim, new Vector3(-hw + 4 * Dot, 2 * Dot, -hl + 8 * Dot), new Vector3(hw - 4 * Dot, y0, hl - 8 * Dot), BoxFaces.Sides);
            if (truck) Box(b, Trim, new Vector3(-hw + 6 * Dot, y0 + 2 * Dot, -hl + 2 * Dot), new Vector3(hw - 6 * Dot, y0 + 10 * Dot, bodyBack + Dot), BoxFaces.All);
            // バンパー（前・後ろ）
            Box(b, Trim, new Vector3(-hw + Dot, y0, hl), new Vector3(hw - Dot, y0 + 6 * Dot, hl + 2 * Dot));
            Box(b, Trim, new Vector3(-hw + Dot, y0, -hl - 2 * Dot), new Vector3(hw - Dot, y0 + 6 * Dot, -hl));
            // 前の面：ライト2つ、格子、ナンバー
            float fz = hl, ly0 = y1 - 9 * Dot, ly1 = y1 - 4 * Dot;
            foreach (float sx in new[] { -1f, 1f })
                Decal(b, Head, new Vector3(sx * (hw - 3 * Dot), ly0, fz), new Vector3(sx * (hw - 13 * Dot), ly1, fz), Vector3.forward);
            Decal(b, Trim, new Vector3(-(hw - 15 * Dot), ly0, fz), new Vector3(hw - 15 * Dot, ly1, fz), Vector3.forward);
            Decal(b, Plate, new Vector3(-6 * Dot, y0 + 7 * Dot, hl + 2 * Dot), new Vector3(6 * Dot, y0 + 11 * Dot, hl + 2 * Dot), Vector3.forward);
            // 後ろの面：ライト2つ、ナンバー（トラックは荷台の後ろ）
            float bz = truck ? s.cargo.x : -hl, by1 = truck ? s.body.x + 22 * Dot : y1 - 4 * Dot;
            foreach (float sx in new[] { -1f, 1f })
                Decal(b, Tail, new Vector3(sx * (hw - 2 * Dot), by1 - 6 * Dot, bz), new Vector3(sx * (hw - 10 * Dot), by1, bz), Vector3.back);
            Decal(b, Plate, new Vector3(-6 * Dot, y0 + 7 * Dot, bz - (truck ? 0f : 2 * Dot)), new Vector3(6 * Dot, y0 + 11 * Dot, bz - (truck ? 0f : 2 * Dot)), Vector3.back);
            // 横：ドアの継ぎ目の線、帯（バン）
            foreach (float sx in new[] { -1f, 1f })
            {
                var nrm = Vector3.right * sx;
                foreach (float z in DoorSeams(s))
                    Decal(b, Trim, new Vector3(sx * hw, y0 + 4 * Dot, z), new Vector3(sx * hw, y1 - 2 * Dot, z + Dot), nrm);
                if (s.stripe)
                    Decal(b, Stripe, new Vector3(sx * hw, y1 - 10 * Dot, -hl), new Vector3(sx * hw, y1 - 5 * Dot, hl), nrm);
            }
            // 客室
            CabinShell(b, s, hw);
            // ミラー
            foreach (float sx in new[] { -1f, 1f })
            {
                float x0 = sx * (s.cabinHalfWidth.x + Dot), x1 = sx * (s.cabinHalfWidth.x + 5 * Dot), z = s.cabinBottom.y - 4 * Dot;
                Box(b, Body, new Vector3(x0, y1 + 5 * Dot, z - 3 * Dot), new Vector3(x1, y1 + 9 * Dot, z));
            }
            // トラックの荷台の箱：銀色の箱、後ろの扉の線（縦2本）と、下の縁
            if (truck)
            {
                float cz0 = s.cargo.x, cz1 = s.cargo.y, cy0 = y0 + 10 * Dot, cy1 = s.cargo.z;
                Box(b, Cargo, new Vector3(-hw, cy0, cz0), new Vector3(hw, cy1, cz1), BoxFaces.All);
                Decal(b, Trim, new Vector3(-Dot, cy0 + 2 * Dot, cz0), new Vector3(Dot, cy1 - 2 * Dot, cz0), Vector3.back);
                foreach (float sx in new[] { -1f, 1f })
                {
                    Decal(b, Trim, new Vector3(sx * hw, cy0, cz0), new Vector3(sx * hw, cy0 + 3 * Dot, cz1), Vector3.right * sx);
                    Decal(b, Trim, new Vector3(sx * hw, cy1 - 3 * Dot, cz0), new Vector3(sx * hw, cy1, cz1), Vector3.right * sx);
                }
            }
            // タイヤ
            float r = s.wheel.x, w = s.wheel.y, wb = s.wheel.z, xw = hw - w * 0.5f + Dot;
            foreach (float sz in new[] { -1f, 1f })
                foreach (float sx in new[] { -1f, 1f })
                    Wheel(b, new Vector3(sx * xw, r, sz * wb * 0.5f + (truck ? -10 * Dot : 0f)), r, w, sx);
        }

        static IEnumerable<float> DoorSeams(VehicleSpec s)
        {
            if (s.kind == VehicleKind.Truck) return new[] { s.cabinBottom.x + 4 * Dot };
            float zb = s.cabinBottom.x, zf = s.cabinBottom.y;
            if (s.kind == VehicleKind.Van) return new[] { Mathf.Lerp(zb, zf, s.sidePillars[0]) - 2 * Dot, zf - 2 * Dot };
            return new[] { zf - 2 * Dot, Mathf.Lerp(zb, zf, s.sidePillars.Length > 0 ? s.sidePillars[0] : 0.5f), zb + 4 * Dot };
        }

        /// <summary>
        /// 客室：下の面（車体の上、z cabinBottom、半幅 cabinHalfWidth.x）から屋根（z cabinTop、半幅 cabinHalfWidth.y）までの、前後が斜めの形。
        /// 横・前・後ろの面は、下の縁・ガラス・上の縁に分け、ガラスは柱を残して窓にする。
        /// </summary>
        static void CabinShell(PixelMeshBuilder b, VehicleSpec s, float hw)
        {
            float y1 = s.body.y, H = s.size.y, g0 = y1 + s.windowFrame.y, g1 = H - s.windowFrame.x, p = s.windowFrame.z;
            float T(float y) => (y - y1) / (H - y1);
            float Zb(float y) => Mathf.Lerp(s.cabinBottom.x, s.cabinTop.x, T(y));
            float Zf(float y) => Mathf.Lerp(s.cabinBottom.y, s.cabinTop.y, T(y));
            float Xh(float y) => Mathf.Lerp(s.cabinHalfWidth.x, s.cabinHalfWidth.y, T(y));
            Vector3 Pt(float side, float z01, float y) => new Vector3(side * Xh(y), y, Mathf.Lerp(Zb(y), Zf(y), z01));
            float U(float y, float dz) => dz / Mathf.Max(1e-4f, Zf(y) - Zb(y)); // 長さ dz を、その高さでの割合に

            // 横の面
            foreach (float sd in new[] { -1f, 1f })
            {
                var hint = new Vector3(sd, 0f, 0f);
                void Q(int sub, float u0, float u1, float ya, float yb, float ua0 = -1f, float ua1 = -1f)
                {
                    // 下の高さ ya での u0〜u1、上の高さ yb での u0〜u1（ua0・ua1 があれば上はそれ）
                    float t0 = ua0 < 0f ? u0 : ua0, t1 = ua1 < 0f ? u1 : ua1;
                    var A = Pt(sd, u0, ya); var B = Pt(sd, u1, ya); var C = Pt(sd, t1, yb); var D = Pt(sd, t0, yb);
                    b.AddQuadFacing(sub, A, B, C, D, new Vector2(A.z, A.y), new Vector2(B.z, B.y), new Vector2(C.z, C.y), new Vector2(D.z, D.y), hint);
                }
                Q(Cabin, 0f, 1f, y1, g0);
                Q(Cabin, 0f, 1f, g1, H);
                // ガラスの帯：後ろの柱、窓、（柱、窓）…、前の柱
                var cuts = new List<float> { 0f };
                foreach (var f in s.sidePillars ?? new float[0]) cuts.Add(f);
                cuts.Add(1f);
                for (int i = 0; i + 1 < cuts.Count; i++)
                {
                    float a0 = cuts[i], a1 = cuts[i + 1];
                    // この区間の両端に、柱の太さの半分（端は柱の太さ）を残す
                    float m0 = i == 0 ? p : p * 0.5f, m1 = i + 2 == cuts.Count ? p : p * 0.5f;
                    float ga0 = a0 + U(g0, m0), ga1 = a1 - U(g0, m1), gb0 = a0 + U(g1, m0), gb1 = a1 - U(g1, m1);
                    bool glass = !s.panelSides || i + 2 == cuts.Count;
                    Q(Cabin, a0, ga0, g0, g1, a0, gb0);
                    Q(glass ? Glass : Cabin, ga0, ga1, g0, g1, gb0, gb1);
                    Q(Cabin, ga1, a1, g0, g1, gb1, a1);
                }
            }
            // 前の面（窓）と後ろの面
            foreach (var (front, hint) in new[] { (true, Vector3.forward), (false, Vector3.back) })
            {
                Vector3 E(float side, float y) => new Vector3(side * Xh(y), y, front ? Zf(y) : Zb(y));
                void F(int sub, float xa0, float xa1, float ya, float yb, float xb0, float xb1)
                {
                    var A = E(1f, ya); A.x = xa0; var B = E(1f, ya); B.x = xa1; var C = E(1f, yb); C.x = xb1; var D = E(1f, yb); D.x = xb0;
                    var n = Vector3.Cross(B - A, D - A); if (Vector3.Dot(n, hint) < 0f) n = -n;
                    b.AddQuadFacing(sub, A, B, C, D, new Vector2(A.x, A.y), new Vector2(B.x, B.y), new Vector2(C.x, C.y), new Vector2(D.x, D.y), hint + Vector3.up * 0.3f);
                }
                F(Cabin, -Xh(y1), Xh(y1), y1, g0, -Xh(g0), Xh(g0));
                F(Cabin, -Xh(g1), Xh(g1), g1, H, -Xh(H), Xh(H));
                bool win = front || s.kind != VehicleKind.Truck;
                float pa = Xh(g0) - p, pb = Xh(g1) - p;
                F(Cabin, -Xh(g0), -pa, g0, g1, -Xh(g1), -pb);
                F(win ? Glass : Cabin, -pa, pa, g0, g1, -pb, pb);
                F(Cabin, pa, Xh(g0), g0, g1, pb, Xh(g1));
            }
            // 屋根
            Vector3 r0 = new Vector3(-Xh(H), H, Zb(H)), r1 = new Vector3(Xh(H), H, Zb(H)), r2 = new Vector3(Xh(H), H, Zf(H)), r3 = new Vector3(-Xh(H), H, Zf(H));
            b.AddQuadFacing(Cabin, r0, r1, r2, r3, new Vector2(r0.x, r0.z), new Vector2(r1.x, r1.z), new Vector2(r2.x, r2.z), new Vector2(r3.x, r3.z), Vector3.up);
        }

        // ---- バス ----
        static void BuildBus(PixelMeshBuilder b, VehicleSpec s)
        {
            float hw = s.size.x * 0.5f, H = s.size.y, hl = s.size.z * 0.5f, y0 = s.body.x, y1 = s.body.y;
            float wy0 = 48 * Dot, wy1 = H - 16 * Dot; // 窓の帯
            // 下（緑）と上（生成り）の箱、屋根の縁
            Box(b, Body, new Vector3(-hw, y0, -hl), new Vector3(hw, y1, hl), BoxFaces.Sides | BoxFaces.Bottom);
            Box(b, Cabin, new Vector3(-hw, y1, -hl), new Vector3(hw, H, hl), BoxFaces.Sides | BoxFaces.Top);
            Box(b, Trim, new Vector3(-hw + 4 * Dot, H, -hl + 12 * Dot), new Vector3(hw - 4 * Dot, H + 4 * Dot, -hl + 60 * Dot)); // 屋根の上の冷房の箱
            Box(b, Trim, new Vector3(-hw + 4 * Dot, 2 * Dot, -hl + 8 * Dot), new Vector3(hw - 4 * Dot, y0, hl - 8 * Dot), BoxFaces.Sides);
            Box(b, Trim, new Vector3(-hw + Dot, y0, hl), new Vector3(hw - Dot, y0 + 8 * Dot, hl + 3 * Dot));
            Box(b, Trim, new Vector3(-hw + Dot, y0, -hl - 3 * Dot), new Vector3(hw - Dot, y0 + 8 * Dot, -hl));
            // 横の窓：柱（4ドット）を残して、約1.2mおき。左（−X）の前は乗り口（下から窓の上までのガラスの扉）
            foreach (float sx in new[] { -1f, 1f })
            {
                var n = Vector3.right * sx; float x = sx * hw;
                float zStart = -hl + 12 * Dot, zEnd = hl - 40 * Dot, step = 38 * Dot;
                for (float z = zStart; z + step <= zEnd + 1e-4f; z += step)
                {
                    float za = z + 2 * Dot, zc = z + step - 2 * Dot;
                    if (sx < 0f && za < s.door.x + s.door.y * 0.5f && zc > s.door.x - s.door.y * 0.5f) continue;
                    Decal(b, Glass, new Vector3(x, wy0, za), new Vector3(x, wy1, zc), n);
                }
                // 運転席の横の窓（右の前だけ。左の前は乗り口）
                if (sx > 0f) Decal(b, Glass, new Vector3(x, wy0, hl - 36 * Dot), new Vector3(x, wy1, hl - 6 * Dot), n);
                // 帯（窓の下の緑の線）
                Decal(b, Body, new Vector3(x, wy0 - 6 * Dot, -hl), new Vector3(x, wy0 - 3 * Dot, hl), n);
            }
            // 乗り口（左の前）：ガラスの扉と、枠
            float d0 = s.door.x - s.door.y * 0.5f, d1 = s.door.x + s.door.y * 0.5f;
            Decal(b, Trim, new Vector3(-hw, y0 + 2 * Dot, d0 - 2 * Dot), new Vector3(-hw, wy1 + 2 * Dot, d1 + 2 * Dot), Vector3.left);
            Decal(b, Glass, new Vector3(-hw - 0.25f * Dot, y0 + 4 * Dot, d0), new Vector3(-hw - 0.25f * Dot, wy1, s.door.x - 0.5f * Dot), Vector3.left);
            Decal(b, Glass, new Vector3(-hw - 0.25f * Dot, y0 + 4 * Dot, s.door.x + 0.5f * Dot), new Vector3(-hw - 0.25f * Dot, wy1, d1), Vector3.left);
            // 前：大きな窓、行き先の表示（暗い板）、ライト、ナンバー
            Decal(b, Glass, new Vector3(-hw + 4 * Dot, 36 * Dot, hl), new Vector3(hw - 4 * Dot, wy1, hl), Vector3.forward);
            Decal(b, Trim, new Vector3(-hw + 10 * Dot, wy1 + 2 * Dot, hl), new Vector3(hw - 10 * Dot, H - 3 * Dot, hl), Vector3.forward);
            foreach (float sx in new[] { -1f, 1f })
                Decal(b, Head, new Vector3(sx * (hw - 4 * Dot), y0 + 12 * Dot, hl), new Vector3(sx * (hw - 14 * Dot), y0 + 18 * Dot, hl), Vector3.forward);
            Decal(b, Plate, new Vector3(-7 * Dot, y0 + 9 * Dot, hl + 3 * Dot), new Vector3(7 * Dot, y0 + 14 * Dot, hl + 3 * Dot), Vector3.forward);
            // 後ろ：小さな窓、ライト、ナンバー
            Decal(b, Glass, new Vector3(-hw + 14 * Dot, wy0 + 8 * Dot, -hl), new Vector3(hw - 14 * Dot, wy1, -hl), Vector3.back);
            foreach (float sx in new[] { -1f, 1f })
                Decal(b, Tail, new Vector3(sx * (hw - 3 * Dot), y0 + 14 * Dot, -hl), new Vector3(sx * (hw - 11 * Dot), y0 + 26 * Dot, -hl), Vector3.back);
            Decal(b, Plate, new Vector3(-7 * Dot, y0 + 9 * Dot, -hl - 3 * Dot), new Vector3(7 * Dot, y0 + 14 * Dot, -hl - 3 * Dot), Vector3.back);
            // タイヤ
            float r = s.wheel.x, w = s.wheel.y, wb = s.wheel.z, xw = hw - w * 0.5f + Dot;
            foreach (float zc in new[] { wb * 0.5f + 10 * Dot, -wb * 0.5f + 10 * Dot })
                foreach (float sx in new[] { -1f, 1f })
                    Wheel(b, new Vector3(sx * xw, r, zc), r, w, sx);
        }
    }
}
