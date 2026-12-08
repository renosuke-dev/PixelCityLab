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
        const int Body = 0, Cabin = 1, Glass = 2, Tire = 3, Hub = 4, Trim = 5, Head = 6, Tail = 7, Plate = 8, Stripe = 9, Cargo = 10, Grille = 11;
        /// <summary>0〜1 で貼る（1マス128ドットで繰り返さない）サブメッシュ（作り込みの見本だけ）。</summary>
        static readonly int[] WholeSubs = { Hub, Head, Tail, Plate, Grille };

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
            s.windowFrame = new Vector3(4 * Dot, 3 * Dot, 3 * Dot); // 2026-12-08 塊C：上の縁 2→4ドット（屋根と窓のつなぎ目の丸みの半径）
            s.sidePillars = new[] { 0.46f };
            s.cornerRadius = 6 * Dot; s.edgeRadius = 4 * Dot; s.roofCrown = 2 * Dot;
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
            s.windowFrame = new Vector3(6 * Dot, 4 * Dot, 3 * Dot);
            s.sidePillars = new[] { 0.7f }; s.panelSides = true;
            s.cornerRadius = 8 * Dot; s.edgeRadius = 4 * Dot; s.roofCrown = 1.5f * Dot; // 2026-12-08 塊C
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
            s.windowFrame = new Vector3(6 * Dot, 6 * Dot, 3 * Dot);
            s.sidePillars = new float[0]; s.panelSides = false;
            s.cornerRadius = 6 * Dot; s.edgeRadius = 4 * Dot; s.roofCrown = 1 * Dot; // 2026-12-08 塊C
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
            s.door = new Vector2(148 * Dot, 32 * Dot); // 左の前の角（運転席は右の前）。2026-12-08 塊C：角の丸みにかからないよう 152→148
            s.cornerRadius = 10 * Dot; s.edgeRadius = 4 * Dot; s.roofCrown = 2 * Dot;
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
            if (s.detail)
            {
                // 2026-12-08 塊D：作り込みの見本の絵（Pipeline のレシピ car_*、paint_metal_02）
                Material D(string n, string tex, Color c, float smooth)
                {
                    var m = PixelAssetUtil.EnsureLitMaterial(n, tex, c);
                    m.SetFloat("_Smoothness", smooth); EditorUtility.SetDirty(m);
                    return m;
                }
                return new[]
                {
                    D($"M_CarPaintD_{Hex(s.bodyColor)}", "car_paint_02.png", s.bodyColor, 0.5f),
                    D($"M_CarPaintD_{Hex(cabin)}", "car_paint_02.png", cabin, 0.5f),
                    D("M_CarGlassD", "car_glass_02.png", Color.white, 0.75f),
                    D("M_CarTireD", "car_tire_01.png", Color.white, 0.1f),
                    D("M_CarHubD", "car_hub_01.png", Color.white, 0.4f),
                    D("M_CarTrimD", "paint_metal_02.png", new Color32(0x3C, 0x3E, 0x42, 0xFF), 0.3f),
                    D("M_CarHeadD", "car_head_01.png", Color.white, 0.6f),
                    D("M_CarTailD", "car_tail_01.png", Color.white, 0.5f),
                    D("M_CarPlateD", "car_plate_01.png", Color.white, 0.2f),
                    StreetPropsBuilder.Paint($"M_CarPaint_{Hex(s.stripeColor)}", s.stripeColor, 0.45f),
                    StreetPropsBuilder.Paint($"M_CarPaint_{Hex(s.cargoColor)}", s.cargoColor, 0.35f),
                    D("M_CarGrilleD", "car_grille_01.png", Color.white, 0.3f),
                };
            }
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
                StreetPropsBuilder.Paint("M_CarTrim", new Color32(0x3C, 0x3E, 0x42, 0xFF), 0.3f), // 格子（作り込みの見本でないときは使わない）
            };
        }

        // 2026-12-08 見た目の上限テスト2 A-4：丸めの段の数（VehicleSpec.cornerSteps・edgeSteps。既定 3・2 は塊C の形と同じ）
        static int _corner = 3, _edge = 2;

        public static string Build(VehicleSpec s, string name)
        {
            _corner = Mathf.Max(1, s.cornerSteps); _edge = Mathf.Max(1, s.edgeSteps);
            var mats = Materials(s);
            var b = new PixelMeshBuilder(mats.Length);
            for (int i = 0; i < mats.Length; i++)
                if (!s.detail || Array.IndexOf(WholeSubs, i) < 0) b.SetUvScale(i, PixelAssetUtil.UvScaleFor(mats[i]));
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

        /// <summary>
        /// タイヤ（X に沿う多角柱。2026-12-08 塊C で10角→16角）と、外側のホイール（銀色の円板）。center はタイヤの中心、side は外の向き（±1）。
        /// タイヤの側面の法線は頂点ごと（丸く見える）。
        /// </summary>
        static void Wheel(PixelMeshBuilder b, Vector3 center, float r, float w, float side, int n = 16, bool detail = false)
        {
            Vector3 a = center - Vector3.right * (w * 0.5f), c = center + Vector3.right * (w * 0.5f);
            for (int i = 0; i < n; i++)
            {
                float t0 = 2f * Mathf.PI * (i + 0.5f) / n, t1 = 2f * Mathf.PI * (i + 1.5f) / n;
                Vector3 d0 = new Vector3(0f, Mathf.Cos(t0), Mathf.Sin(t0)), d1 = new Vector3(0f, Mathf.Cos(t1), Mathf.Sin(t1));
                float u0 = r * t0, u1 = r * t1; // 周りに沿った長さ（ドットが引き伸ばされない）
                VehicleShapes.Quad(b, Tire, a + d0 * r, c + d0 * r, c + d1 * r, a + d1 * r,
                    new Vector2(0f, u0), new Vector2(w, u0), new Vector2(w, u1), new Vector2(0f, u1), d0, d0, d1, d1);
                foreach (var (p, dir) in new[] { (a, -1f), (c, 1f) })
                    b.AddTriangle(Tire, p, p + d0 * r, p + d1 * r, Vector2.zero, new Vector2(d0.z, d0.y) * r, new Vector2(d1.z, d1.y) * r, Vector3.right * dir);
            }
            var hubC = (side > 0f ? c : a) + Vector3.right * side * (0.3f * Dot);
            if (detail) PropMesh.DiscDecal(b, Hub, hubC, r * 0.6f, Vector3.forward * -side, Vector3.up, Vector3.right * side, 12);
            else PropMesh.Disc(b, Hub, hubC, r * 0.55f, Vector3.forward, Vector3.up, Vector3.right * side, 12);
        }

        /// <summary>バンパー：車体の角と同じ中心の丸い角で、角を回り込む低い帯（前なら z の前の端、後ろなら後ろの端）。</summary>
        static void Bumper(PixelMeshBuilder b, float hw, float zEnd, bool front, float rc, float y0, float height)
        {
            float r = rc + Dot, z0 = front ? zEnd - 2f * r - Dot : zEnd - Dot, z1 = front ? zEnd + Dot : zEnd + 2f * r + Dot;
            var slices = new List<VehicleShapes.Slice>
            {
                new VehicleShapes.Slice(y0, hw + Dot, z0, z1, r),
                new VehicleShapes.Slice(y0 + height, hw + Dot, z0, z1, r),
            };
            VehicleShapes.Loft(b, slices, i => Trim, _corner, Trim, Trim);
        }

        // ---- 乗用車・バン・トラック ----
        static void BuildCar(PixelMeshBuilder b, VehicleSpec s)
        {
            float hw = s.size.x * 0.5f, H = s.size.y, hl = s.size.z * 0.5f, y0 = s.body.x, y1 = s.body.y;
            float rc = s.cornerRadius, re = s.edgeRadius;
            bool truck = s.kind == VehicleKind.Truck;
            float bodyBack = truck ? s.cabinBottom.x - 2 * Dot : -hl;
            // 車体（下の箱）：四隅と上の縁を丸め、下の縁は2ドットの面取り
            VehicleShapes.Loft(b, VehicleShapes.RoundedBox(y0, y1, hw, bodyBack, hl, rc, re, _edge, 2 * Dot), i => Body, _corner, Body, Trim);
            // 車体の下（タイヤのあいだの暗い所）と、トラックの台枠
            Box(b, Trim, new Vector3(-hw + 4 * Dot, 2 * Dot, -hl + 8 * Dot), new Vector3(hw - 4 * Dot, y0 + Dot, hl - 8 * Dot), BoxFaces.Sides);
            if (truck) Box(b, Trim, new Vector3(-hw + 6 * Dot, y0 + 2 * Dot, -hl + 2 * Dot), new Vector3(hw - 6 * Dot, y0 + 10 * Dot, bodyBack + 4 * Dot), BoxFaces.All);
            // バンパー（前・後ろ。角を回り込む）。トラックの後ろは台枠の端の箱
            Bumper(b, hw, hl, true, rc, y0, 6 * Dot);
            if (truck) Box(b, Trim, new Vector3(-hw + Dot, y0, -hl - 2 * Dot), new Vector3(hw - Dot, y0 + 6 * Dot, -hl));
            else Bumper(b, hw, -hl, false, rc, y0, 6 * Dot);
            // 前の面（平らな所＝角の丸みの内側）：ライト2つ、格子、ナンバー
            float flat = hw - rc;
            float fz = hl, ly0 = y1 - re - 5 * Dot, ly1 = y1 - re;
            if (s.detail)
            {
                // 作り込みの見本：ライト 12×8、格子 16×8、ナンバー 12×4 ドット（絵と同じドット数で貼る）
                float dy0 = y1 - s.edgeRadius - 8 * Dot, dy1 = y1 - s.edgeRadius;
                foreach (float sx in new[] { -1f, 1f })
                    DecalWhole(b, Head, new Vector3(sx * (flat - 13 * Dot), dy0, fz), new Vector3(sx * (flat - Dot), dy1, fz), Vector3.forward);
                DecalWhole(b, Grille, new Vector3(-8 * Dot, dy0, fz), new Vector3(8 * Dot, dy1, fz), Vector3.forward);
                DecalWhole(b, Plate, new Vector3(-6 * Dot, y0 + 7 * Dot, hl + Dot), new Vector3(6 * Dot, y0 + 11 * Dot, hl + Dot), Vector3.forward);
            }
            else
            {
                foreach (float sx in new[] { -1f, 1f })
                    Decal(b, Head, new Vector3(sx * (flat - Dot), ly0, fz), new Vector3(sx * (flat - 10 * Dot), ly1, fz), Vector3.forward);
                Decal(b, Trim, new Vector3(-(flat - 12 * Dot), ly0, fz), new Vector3(flat - 12 * Dot, ly1, fz), Vector3.forward);
                Decal(b, Plate, new Vector3(-6 * Dot, y0 + 7 * Dot, hl + Dot), new Vector3(6 * Dot, y0 + 11 * Dot, hl + Dot), Vector3.forward);
            }
            // 後ろの面：ライト2つ、ナンバー（トラックは荷台の後ろ）
            float cargoR = 4 * Dot;
            float bz = truck ? s.cargo.x : -hl, by1 = truck ? s.body.x + 22 * Dot : y1 - re, bflat = truck ? hw - cargoR : flat;
            if (s.detail && !truck)
            {
                foreach (float sx in new[] { -1f, 1f })
                    DecalWhole(b, Tail, new Vector3(sx * (bflat - 13 * Dot), by1 - 8 * Dot, bz), new Vector3(sx * (bflat - Dot), by1, bz), Vector3.back);
                DecalWhole(b, Plate, new Vector3(-6 * Dot, y0 + 7 * Dot, bz - Dot), new Vector3(6 * Dot, y0 + 11 * Dot, bz - Dot), Vector3.back);
            }
            else
            {
                foreach (float sx in new[] { -1f, 1f })
                    Decal(b, Tail, new Vector3(sx * (bflat - Dot), by1 - 6 * Dot, bz), new Vector3(sx * (bflat - 8 * Dot), by1, bz), Vector3.back);
                Decal(b, Plate, new Vector3(-6 * Dot, y0 + 7 * Dot, bz - (truck ? 0f : Dot)), new Vector3(6 * Dot, y0 + 11 * Dot, bz - (truck ? 0f : Dot)), Vector3.back);
            }
            // 横：ドアの継ぎ目の線、帯（バン）。上の縁の丸みより下だけ
            foreach (float sx in new[] { -1f, 1f })
            {
                var nrm = Vector3.right * sx;
                foreach (float z in DoorSeams(s))
                    Decal(b, Trim, new Vector3(sx * hw, y0 + 4 * Dot, z), new Vector3(sx * hw, y1 - re - Dot, z + Dot), nrm);
                if (s.stripe)
                    Decal(b, Stripe, new Vector3(sx * hw, y1 - 10 * Dot, -hl + rc), new Vector3(sx * hw, y1 - 5 * Dot, hl - rc), nrm);
            }
            // 客室
            CabinShell(b, s, hw);
            // ミラー：客室の横の面の、前の柱の根もと（2026-12-08 塊C：客室の面に1ドット埋めて付ける。前の窓より後ろ）
            foreach (float sx in new[] { -1f, 1f })
            {
                float ym = y1 + 5 * Dot, tCab = (ym + 2 * Dot - y1) / (H - y1);
                float xc = Mathf.Lerp(s.cabinHalfWidth.x, s.cabinHalfWidth.y, tCab), zc = Mathf.Lerp(s.cabinBottom.y, s.cabinTop.y, tCab);
                float rcab = Mathf.Max(2 * Dot, rc - (hw - s.cabinHalfWidth.x));
                float x0 = sx * (xc - Dot), x1 = sx * (xc + 4 * Dot), z1 = zc - rcab - Dot, z0 = z1 - 3 * Dot;
                Box(b, Body, new Vector3(x0, ym, z0), new Vector3(x1, ym + 4 * Dot, z1));
            }
            // トラックの荷台の箱：四隅と上の縁を丸めた銀色の箱、後ろの扉の線（縦）と、横の上下の縁
            if (truck)
            {
                float cz0 = s.cargo.x, cz1 = s.cargo.y, cy0 = y0 + 10 * Dot, cy1 = s.cargo.z, ce = 3 * Dot;
                VehicleShapes.Loft(b, VehicleShapes.RoundedBox(cy0, cy1, hw, cz0, cz1, cargoR, ce, _edge, 0f), i => Cargo, _corner, Cargo, Trim);
                Decal(b, Trim, new Vector3(-Dot, cy0 + 2 * Dot, cz0), new Vector3(Dot, cy1 - ce - Dot, cz0), Vector3.back);
                foreach (float sx in new[] { -1f, 1f })
                {
                    Decal(b, Trim, new Vector3(sx * hw, cy0, cz0 + cargoR), new Vector3(sx * hw, cy0 + 3 * Dot, cz1 - cargoR), Vector3.right * sx);
                    Decal(b, Trim, new Vector3(sx * hw, cy1 - ce - 3 * Dot, cz0 + cargoR), new Vector3(sx * hw, cy1 - ce, cz1 - cargoR), Vector3.right * sx);
                }
            }
            // タイヤ
            float r = s.wheel.x, w = s.wheel.y, wb = s.wheel.z, xw = hw - w * 0.5f + Dot;
            foreach (float sz in new[] { -1f, 1f })
                foreach (float sx in new[] { -1f, 1f })
                    Wheel(b, new Vector3(sx * xw, r, sz * wb * 0.5f + (truck ? -10 * Dot : 0f)), r, w, sx, s.tireSides, s.detail);
            if (s.detail) DetailCar(b, s);
        }

        static IEnumerable<float> DoorSeams(VehicleSpec s)
        {
            if (s.kind == VehicleKind.Truck) return new[] { s.cabinBottom.x + 4 * Dot };
            float zb = s.cabinBottom.x, zf = s.cabinBottom.y;
            if (s.kind == VehicleKind.Van) return new[] { Mathf.Lerp(zb, zf, s.sidePillars[0]) - 2 * Dot, zf - 2 * Dot };
            return new[] { zf - 2 * Dot, Mathf.Lerp(zb, zf, s.sidePillars.Length > 0 ? s.sidePillars[0] : 0.5f), zb + 4 * Dot };
        }

        /// <summary>
        /// 客室（2026-12-08 塊C で作り直し）：車体の上の面（z cabinBottom、半幅 cabinHalfWidth.x）から屋根（z cabinTop、半幅 cabinHalfWidth.y）までの、
        /// 前後が斜めの形を、四隅を丸めた輪切りで作る。窓の上の縁（windowFrame.x）の高さで、屋根へ向けて四分円で内側へ丸め、屋根のまん中を roofCrown だけ持ち上げる。
        /// 窓（ガラス）は、客室の平らな面（四隅の丸みの内側）に、柱を残して貼る（面から0.25ドット浮かせる）。
        /// </summary>
        static void CabinShell(PixelMeshBuilder b, VehicleSpec s, float hw)
        {
            float y1 = s.body.y, H = s.size.y, rr = s.windowFrame.x, g0 = y1 + s.windowFrame.y, g1 = H - rr, p = s.windowFrame.z;
            float T(float y) => (y - y1) / (H - y1);
            float Zb(float y) => Mathf.Lerp(s.cabinBottom.x, s.cabinTop.x, T(y));
            float Zf(float y) => Mathf.Lerp(s.cabinBottom.y, s.cabinTop.y, T(y));
            float Xh(float y) => Mathf.Lerp(s.cabinHalfWidth.x, s.cabinHalfWidth.y, T(y));
            // 客室の四隅の丸み：車体の角と同じ中心（車体より細い分だけ小さく）。最小2ドット
            float rcab = Mathf.Max(2 * Dot, s.cornerRadius - (hw - s.cabinHalfWidth.x));
            VehicleShapes.Slice At(float y) => new VehicleShapes.Slice(y, Xh(y), Zb(y), Zf(y), rcab);

            var slices = new List<VehicleShapes.Slice> { At(y1 - s.edgeRadius), At(y1) }; // 下は車体の中へ埋める（車体の上の縁の丸みとのすき間をなくす）
            VehicleShapes.AddTopRoundingSlanted(slices, At, g1, rr, _edge);
            VehicleShapes.Loft(b, slices, i => Cabin, _corner, Cabin, -1, s.roofCrown);

            // 横の窓
            float off = 0.25f * Dot;
            foreach (float sd in new[] { -1f, 1f })
            {
                // 横の平らな面の法線（下の縁と、窓の上の縁の高さの2点から）
                var n = Vector3.Cross(new Vector3(sd * (Xh(g1) - Xh(y1)), g1 - y1, 0f), Vector3.forward * sd).normalized;
                if (n.x * sd < 0f) n = -n;
                float L(float y) => Mathf.Max(1e-4f, Zf(y) - Zb(y) - 2f * rcab);
                Vector3 Pt(float u, float y) => new Vector3(sd * Xh(y), y, Mathf.Lerp(Zb(y) + rcab, Zf(y) - rcab, u)) + n * off;
                var cuts = new List<float> { 0f };
                foreach (var f in s.sidePillars ?? new float[0]) cuts.Add(f);
                cuts.Add(1f);
                for (int i = 0; i + 1 < cuts.Count; i++)
                {
                    if (s.panelSides && i + 2 != cuts.Count) continue; // バン：前のドアの窓だけ
                    float a0 = cuts[i], a1 = cuts[i + 1];
                    float m0 = i == 0 ? p : p * 0.5f, m1 = i + 2 == cuts.Count ? p : p * 0.5f;
                    float ga0 = a0 + m0 / L(g0), ga1 = a1 - m1 / L(g0), gb0 = a0 + m0 / L(g1), gb1 = a1 - m1 / L(g1);
                    if (ga1 <= ga0 || gb1 <= gb0) continue;
                    var A = Pt(ga0, g0); var B = Pt(ga1, g0); var C = Pt(gb1, g1); var D = Pt(gb0, g1);
                    b.AddQuadFacing(Glass, A, B, C, D, new Vector2(A.z, A.y), new Vector2(B.z, B.y), new Vector2(C.z, C.y), new Vector2(D.z, D.y), n);
                    if (s.detail) RubberFrame(b, A, B, C, D, n);
                }
            }
            // 前の窓と後ろの窓（トラックの後ろは窓なし）
            foreach (bool front in new[] { true, false })
            {
                if (!front && s.kind == VehicleKind.Truck) continue;
                float sz = front ? 1f : -1f;
                float Z(float y) => front ? Zf(y) : Zb(y);
                var n = Vector3.Cross(Vector3.right, new Vector3(0f, g1 - y1, Z(g1) - Z(y1)));
                if (n.z * sz < 0f) n = -n;
                n.Normalize();
                Vector3 E(float x, float y) => new Vector3(x, y, Z(y)) + n * off;
                float pa = Xh(g0) - rcab - p, pb = Xh(g1) - rcab - p;
                var A = E(-pa, g0); var B = E(pa, g0); var C = E(pb, g1); var D = E(-pb, g1);
                b.AddQuadFacing(Glass, A, B, C, D, new Vector2(A.x, A.y), new Vector2(B.x, B.y), new Vector2(C.x, C.y), new Vector2(D.x, D.y), n);
                if (s.detail) RubberFrame(b, A, B, C, D, n);
            }
        }

        // ---- 作り込みの見本（2026-12-08 塊D。VehicleSpec.detail が ON のときだけ） ----

        /// <summary>面の上に貼る長方形（面から0.25ドット浮かせる）。絵を 0〜1 で、外から見て左下が (0,0) になる向きで貼る。</summary>
        static void DecalWhole(PixelMeshBuilder b, int sub, Vector3 a, Vector3 c, Vector3 normal)
        {
            var n = normal.normalized; var off = n * (0.25f * Dot);
            Vector3 right = Vector3.Cross(n, Vector3.up).normalized, up = Vector3.up; // 外から見た右（縦の面）
            Vector3 lo = Vector3.Min(a, c), hi = Vector3.Max(a, c);
            float r0 = Mathf.Min(Vector3.Dot(a, right), Vector3.Dot(c, right)), r1 = Mathf.Max(Vector3.Dot(a, right), Vector3.Dot(c, right));
            float depth = Vector3.Dot(a, n);
            Vector3 P(float r, float y) => right * r + up * y + n * depth + off;
            b.AddQuadFacing(sub, P(r0, lo.y), P(r1, lo.y), P(r1, hi.y), P(r0, hi.y), new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f), n);
        }

        /// <summary>窓のゴムの縁：ガラスの四角（A・B・C・D、面から0.25ドット）の裏に、まわりへ1ドット大きい暗い四角（0.15ドット）。</summary>
        static void RubberFrame(PixelMeshBuilder b, Vector3 A, Vector3 B, Vector3 C, Vector3 D, Vector3 n)
        {
            var center = (A + B + C + D) * 0.25f; var back = -n * (0.1f * Dot);
            Vector3 Grow(Vector3 p) { var d = p - center; var dir = d.normalized; return p + dir * (1.2f * Dot) + back; }
            var a = Grow(A); var bb = Grow(B); var c = Grow(C); var d2 = Grow(D);
            b.AddQuadFacing(Trim, a, bb, c, d2, new Vector2(a.z, a.y), new Vector2(bb.z, bb.y), new Vector2(c.z, c.y), new Vector2(d2.z, d2.y), n);
        }

        /// <summary>
        /// 乗用車の作り込み：タイヤまわりの暗い縁（タイヤの上の半円。タイヤより2ドット大きい）、ドアの取っ手（3×1ドット）、
        /// 横の細い線（車体の下のほう）、ボンネットとトランクの継ぎ目（上の面に1ドットの線）。
        /// </summary>
        static void DetailCar(PixelMeshBuilder b, VehicleSpec s)
        {
            float hw = s.size.x * 0.5f, hl = s.size.z * 0.5f, y0 = s.body.x, y1 = s.body.y, rc = s.cornerRadius, re = s.edgeRadius, r = s.wheel.x;
            foreach (float sx in new[] { -1f, 1f })
            {
                var n = Vector3.right * sx; float x = sx * hw + sx * 0.2f * Dot;
                // タイヤまわりの暗い縁（車体の横の面の、タイヤの上の半円）
                foreach (float sz in new[] { -1f, 1f })
                {
                    var c = new Vector3(x, r, sz * s.wheel.z * 0.5f);
                    const int seg = 10; float R = r + 2.5f * Dot;
                    for (int i = 0; i < seg; i++)
                    {
                        float a0 = Mathf.PI * i / seg, a1 = Mathf.PI * (i + 1) / seg;
                        Vector3 p0 = c + new Vector3(0f, Mathf.Sin(a0), Mathf.Cos(a0)) * R, p1 = c + new Vector3(0f, Mathf.Sin(a1), Mathf.Cos(a1)) * R;
                        p0.y = Mathf.Max(p0.y, y0); p1.y = Mathf.Max(p1.y, y0);
                        var cc = c; cc.y = Mathf.Max(c.y, y0);
                        b.AddTriangle(Trim, cc, p0, p1, new Vector2(cc.z, cc.y), new Vector2(p0.z, p0.y), new Vector2(p1.z, p1.y), n);
                    }
                }
                // ドアの取っ手
                foreach (float z in DoorSeams(s).Take(2))
                    Decal(b, Trim, new Vector3(sx * hw, y1 - re - 4 * Dot, z - 5 * Dot), new Vector3(sx * hw, y1 - re - 3 * Dot, z - 2 * Dot), n);
                // 横の細い線
                Decal(b, Trim, new Vector3(sx * hw, y0 + 7 * Dot, -hl + rc + 2 * Dot), new Vector3(sx * hw, y0 + 8 * Dot, hl - rc - 2 * Dot), n);
            }
            // ボンネットとトランクの継ぎ目（上の面。左右の線と、前の縁から少し内側の横の線）
            float yt = y1 + 0.25f * Dot, xi = hw - re - 2 * Dot;
            foreach (float sx in new[] { -1f, 1f })
            {
                Decal(b, Trim, new Vector3(sx * xi, yt, s.cabinBottom.y + Dot), new Vector3(sx * (xi - Dot), yt, hl - re - 2 * Dot), Vector3.up);
                Decal(b, Trim, new Vector3(sx * xi, yt, -hl + re + 2 * Dot), new Vector3(sx * (xi - Dot), yt, s.cabinBottom.x - Dot), Vector3.up);
            }
            Decal(b, Trim, new Vector3(-xi, yt, hl - re - 2 * Dot), new Vector3(xi, yt, hl - re - 3 * Dot), Vector3.up);
            Decal(b, Trim, new Vector3(-xi, yt, -hl + re + 2 * Dot), new Vector3(xi, yt, -hl + re + 3 * Dot), Vector3.up);
        }

        // ---- バス ----
        static void BuildBus(PixelMeshBuilder b, VehicleSpec s)
        {
            float hw = s.size.x * 0.5f, H = s.size.y, hl = s.size.z * 0.5f, y0 = s.body.x, y1 = s.body.y, rc = s.cornerRadius, re = s.edgeRadius;
            float wy0 = 48 * Dot, wy1 = H - 16 * Dot; // 窓の帯
            // 殻：四隅と屋根の縁を丸めた箱。下（緑）と上（生成り）を y1 で分ける。屋根はわずかに丸める
            var shell = VehicleShapes.RoundedBox(y0, H, hw, -hl, hl, rc, re, _edge, 2 * Dot, y1);
            VehicleShapes.Loft(b, shell, i => shell[i + 1].y <= y1 + 1e-5f ? Body : Cabin, _corner, Cabin, Trim, s.roofCrown);
            Box(b, Trim, new Vector3(-hw + 6 * Dot, H - re, -hl + 12 * Dot), new Vector3(hw - 6 * Dot, H + 4 * Dot, -hl + 60 * Dot)); // 屋根の上の冷房の箱
            Box(b, Trim, new Vector3(-hw + 4 * Dot, 2 * Dot, -hl + 8 * Dot), new Vector3(hw - 4 * Dot, y0 + Dot, hl - 8 * Dot), BoxFaces.Sides);
            Bumper(b, hw, hl, true, rc, y0, 8 * Dot);
            Bumper(b, hw, -hl, false, rc, y0, 8 * Dot);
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
                // 運転席の横の窓（右の前だけ。左の前は乗り口）。角の丸みの手前まで
                if (sx > 0f) Decal(b, Glass, new Vector3(x, wy0, hl - 36 * Dot), new Vector3(x, wy1, hl - rc - Dot), n);
                // 帯（窓の下の緑の線）
                Decal(b, Body, new Vector3(x, wy0 - 6 * Dot, -hl + rc), new Vector3(x, wy0 - 3 * Dot, hl - rc), n);
            }
            // 乗り口（左の前）：ガラスの扉と、枠
            float d0 = s.door.x - s.door.y * 0.5f, d1 = s.door.x + s.door.y * 0.5f;
            Decal(b, Trim, new Vector3(-hw, y0 + 2 * Dot, d0 - 2 * Dot), new Vector3(-hw, wy1 + 2 * Dot, d1 + 2 * Dot), Vector3.left);
            Decal(b, Glass, new Vector3(-hw - 0.25f * Dot, y0 + 4 * Dot, d0), new Vector3(-hw - 0.25f * Dot, wy1, s.door.x - 0.5f * Dot), Vector3.left);
            Decal(b, Glass, new Vector3(-hw - 0.25f * Dot, y0 + 4 * Dot, s.door.x + 0.5f * Dot), new Vector3(-hw - 0.25f * Dot, wy1, d1), Vector3.left);
            // 前：大きな窓、行き先の表示（暗い板）、ライト、ナンバー（どれも角の丸みの内側）
            float flat = hw - rc;
            Decal(b, Glass, new Vector3(-flat + Dot, 36 * Dot, hl), new Vector3(flat - Dot, wy1, hl), Vector3.forward);
            Decal(b, Trim, new Vector3(-flat + 6 * Dot, wy1 + 2 * Dot, hl), new Vector3(flat - 6 * Dot, H - re - Dot, hl), Vector3.forward);
            foreach (float sx in new[] { -1f, 1f })
                Decal(b, Head, new Vector3(sx * (flat - Dot), y0 + 12 * Dot, hl), new Vector3(sx * (flat - 11 * Dot), y0 + 18 * Dot, hl), Vector3.forward);
            Decal(b, Plate, new Vector3(-7 * Dot, y0 + 9 * Dot, hl + Dot), new Vector3(7 * Dot, y0 + 14 * Dot, hl + Dot), Vector3.forward);
            // 後ろ：小さな窓、ライト、ナンバー
            Decal(b, Glass, new Vector3(-hw + 14 * Dot, wy0 + 8 * Dot, -hl), new Vector3(hw - 14 * Dot, wy1, -hl), Vector3.back);
            foreach (float sx in new[] { -1f, 1f })
                Decal(b, Tail, new Vector3(sx * (flat - Dot), y0 + 14 * Dot, -hl), new Vector3(sx * (flat - 9 * Dot), y0 + 26 * Dot, -hl), Vector3.back);
            Decal(b, Plate, new Vector3(-7 * Dot, y0 + 9 * Dot, -hl - Dot), new Vector3(7 * Dot, y0 + 14 * Dot, -hl - Dot), Vector3.back);
            // タイヤ
            float r = s.wheel.x, w = s.wheel.y, wb = s.wheel.z, xw = hw - w * 0.5f + Dot;
            foreach (float zc in new[] { wb * 0.5f + 10 * Dot, -wb * 0.5f + 10 * Dot })
                foreach (float sx in new[] { -1f, 1f })
                    Wheel(b, new Vector3(sx * xw, r, zc), r, w, sx, s.tireSides);
        }
    }
}
