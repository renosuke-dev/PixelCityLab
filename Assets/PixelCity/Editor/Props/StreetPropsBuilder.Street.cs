using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 塊E：街の設備（2026-12-07 建物と設備）。原点はどれも、地面の上の置く位置。表（標識の面、自動販売機の表など）は −Z を向く。
    /// E1 街灯（StreetLamp01）、E2 ベンチ（Bench01）、E3 木の柵（Fence01_長さ）、E4 郵便ポスト（PostBox01）、E5 自動販売機（Vending01）、
    /// E6 バス停（BusStop01）、E7 信号機（TrafficSignal01_Green・_Red。腕は +X へ出る）、E8 道路標識（RoadSignCircle01・RoadSignTriangle01）、
    /// E9 消火栓（Hydrant01）、E10 ゴミ箱（TrashBin01）。
    /// 街灯の灯具は、光って見える素材（M_LampGlow。発光の色を光のにじみで見せる）にする。本物の光源は置かない。
    /// 撮影の光（LightPresets）では、昼は発光を消し、夕方と夜は付ける。
    /// </summary>
    public static partial class StreetPropsBuilder
    {
        public const string LampGlowMaterial = "M_LampGlow";

        static Material Mat(string name) => AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/{name}.mat");

        /// <summary>街灯の灯具の、光って見える素材（発光あり。色は spec.lampEmission）。無ければ作る。</summary>
        public static Material LampGlow(StreetPropsSpec s)
        {
            string path = $"{PixelAssetUtil.MaterialFolder}/{LampGlowMaterial}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m != null) return m;
            m = PixelAssetUtil.EnsureLitMaterial(LampGlowMaterial, "paint_base_01.png", new Color(1f, 0.93f, 0.8f));
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", s.lampEmission);
            // URP（この版）は、globalIlluminationFlags に AnyEmissive が無いと、読み込み直しのときに _EMISSION を外す。焼き込みはしないので RealtimeEmissive
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            // 発光のキーワード（_EMISSION）を付ける
            m.SetKeyword(new UnityEngine.Rendering.LocalKeyword(m.shader, "_EMISSION"), true);
            EditorUtility.SetDirty(m);
            return m;
        }

        static bool EnsureStreetMaterials(StreetPropsSpec s)
        {
            LampGlow(s);
            Paint("M_PaintWhite", new Color32(0xE2, 0xE2, 0xDE, 0xFF));
            Paint("M_PaintPostRed", new Color32(0xB8, 0x3A, 0x2E, 0xFF), 0.35f);
            Paint("M_PaintBinGreen", new Color32(0x3F, 0x5A, 0x4A, 0xFF));
            Paint("M_PaintSignalGray", new Color32(0x86, 0x8C, 0x84, 0xFF));
            Paint("M_PaintSilver", new Color32(0xA4, 0xA6, 0xA8, 0xFF), 0.35f);
            Paint("M_PaintLightGray", new Color32(0xC4, 0xC6, 0xC4, 0xFF));
            // 2026-12-07 の直し：信号の灯りは、点いている色（光って見える素材）と、消えている色（暗い色）
            Glow("M_LampGreenOn", new Color32(0x4C, 0xD0, 0x96, 0xFF), new Color(0.25f, 1.1f, 0.65f));
            Glow("M_LampRedOn", new Color32(0xE8, 0x5A, 0x48, 0xFF), new Color(1.3f, 0.28f, 0.2f));
            Paint("M_LampGreenOff", new Color32(0x2C, 0x46, 0x3C, 0xFF), 0.5f);
            Paint("M_LampYellowOff", new Color32(0x5A, 0x4C, 0x2C, 0xFF), 0.5f);
            Paint("M_LampRedOff", new Color32(0x4E, 0x2C, 0x2A, 0xFF), 0.5f);
            PixelAssetUtil.EnsureLitMaterial("M_SignRoadSpeed", "sign_road_speed_01.png");
            PixelAssetUtil.EnsureLitMaterial("M_SignRoadTriangle02", "sign_road_triangle_02.png");
            PixelAssetUtil.EnsureLitMaterial("M_SignBusStop02", "sign_busstop_02.png");
            Paint("M_LampGreen", new Color32(0x38, 0xA8, 0x78, 0xFF), 0.5f);
            Paint("M_LampYellow", new Color32(0xE2, 0xAE, 0x3E, 0xFF), 0.5f);
            Paint("M_LampRed", new Color32(0xCC, 0x4A, 0x3E, 0xFF), 0.5f);
            PixelAssetUtil.EnsureLitMaterial("M_SignVending", "sign_vending_01.png");
            PixelAssetUtil.EnsureLitMaterial("M_SignRoadCircle", "sign_road_circle_01.png");
            PixelAssetUtil.EnsureLitMaterial("M_SignRoadTriangle", "sign_road_triangle_01.png");
            PixelAssetUtil.EnsureLitMaterial("M_SignBusStop", "sign_busstop_01.png");
            PixelAssetUtil.EnsureLitMaterial("M_WallWood", "wall_wood_01.png");
            return false;
        }

        static PixelMeshBuilder New(params Material[] mats)
        {
            var b = new PixelMeshBuilder(mats.Length);
            for (int i = 0; i < mats.Length; i++)
            {
                var tex = mats[i] != null ? mats[i].GetTexture("_BaseMap") : null;
                if (tex != null && tex.wrapMode == TextureWrapMode.Repeat) b.SetUvScale(i, PixelAssetUtil.UvScaleFor(mats[i]));
            }
            return b;
        }

        static List<string> BuildStreet(StreetPropsSpec s)
        {
            var charcoal = s.poleMaterial; var wood = Mat("M_WallWood");
            var log = new List<string>();
            var m = new[] { charcoal, LampGlow(s) };
            log.Add(Save("StreetLamp01", Lamp(s, New(m)), m));
            m = new[] { wood, charcoal };
            log.Add(Save("Bench01", BenchInto(s, New(m), Vector3.zero), m));
            foreach (float len in s.fenceLengths)
            {
                m = new[] { wood };
                log.Add(Save($"Fence01_{Mathf.RoundToInt(len * 100):000}", Fence(s, New(m), len), m));
            }
            m = new[] { Mat("M_PaintPostRed"), charcoal };
            log.Add(Save("PostBox01", PostBox(s, New(m)), m));
            m = new[] { Mat("M_PaintWhite"), Mat("M_SignVending"), charcoal };
            log.Add(Save("Vending01", Vending(s, New(m)), m));
            m = new[] { charcoal, Mat("M_SignBusStop02"), Mat("M_PaintLightGray"), wood };
            log.Add(Save("BusStop01", BusStop(s, New(m)), m));
            // 信号機：青が点いた物と、赤が点いた物（切り替えは作らない）
            m = new[] { Mat("M_PaintSignalGray"), Mat("M_LampGreenOn"), Mat("M_LampYellowOff"), Mat("M_LampRedOff"), charcoal };
            log.Add(Save("TrafficSignal01_Green", Signal(s, New(m)), m));
            m = new[] { Mat("M_PaintSignalGray"), Mat("M_LampGreenOff"), Mat("M_LampYellowOff"), Mat("M_LampRedOn"), charcoal };
            log.Add(Save("TrafficSignal01_Red", Signal(s, New(m)), m));
            m = new[] { Mat("M_PaintSilver"), Mat("M_SignRoadSpeed") }; // 丸の標識は、最高速度40に描き変えた（2026-12-07 の直し）
            log.Add(Save("RoadSignCircle01", RoadSign(s, New(m), false), m));
            m = new[] { Mat("M_PaintSilver"), Mat("M_SignRoadTriangle02") };
            log.Add(Save("RoadSignTriangle01", RoadSign(s, New(m), true), m));
            m = new[] { Mat("M_PaintPostRed"), charcoal };
            log.Add(Save("Hydrant01", Hydrant(s, New(m)), m));
            m = new[] { Mat("M_PaintBinGreen"), charcoal };
            log.Add(Save("TrashBin01", Bin(s, New(m)), m));
            log.AddRange(BuildFlowerProps(s));
            return log;
        }

        // E1 街灯：台（8角柱）、柱、灯具の下の受け、光るガラスの箱、かさ（2段）と、てっぺんの飾り
        static PixelMeshBuilder Lamp(StreetPropsSpec s, PixelMeshBuilder b)
        {
            float post = s.lampPost; Vector2 g = s.lampGlass;
            PropMesh.Cylinder(b, 0, Vector3.zero, 5 * Dot, 4 * Dot, 8 * Dot, 8);
            PropMesh.Cylinder(b, 0, Vector3.up * 8 * Dot, 2 * Dot, 1.5f * Dot, post - 12 * Dot, 8, false);
            PropMesh.BoxOnGround(b, 0, Vector3.up * (post - 4 * Dot), new Vector3(10 * Dot, 4 * Dot, 10 * Dot), BoxFaces.All);
            PropMesh.BoxOnGround(b, 1, Vector3.up * post, new Vector3(g.x, g.y, g.x), BoxFaces.All);
            PropMesh.BoxOnGround(b, 0, Vector3.up * (post + g.y), new Vector3(g.x + 6 * Dot, 3 * Dot, g.x + 6 * Dot), BoxFaces.All);
            PropMesh.BoxOnGround(b, 0, Vector3.up * (post + g.y + 3 * Dot), new Vector3(g.x - 2 * Dot, 3 * Dot, g.x - 2 * Dot));
            PropMesh.BoxOnGround(b, 0, Vector3.up * (post + g.y + 6 * Dot), new Vector3(2 * Dot, 4 * Dot, 2 * Dot));
            return b;
        }

        // E2 ベンチ：座面の板3枚と背もたれの板2枚（木）、両わきの脚（金属の板）と背もたれの柱
        static PixelMeshBuilder BenchInto(StreetPropsSpec s, PixelMeshBuilder b, Vector3 at, int woodSub = 0, int metalSub = 1)
        {
            float L = s.bench.x, h = s.bench.y, d = s.bench.z, t = 2 * Dot;
            foreach (float z in new[] { -6 * Dot, 0f, 6 * Dot })
                PropMesh.BoxOnGround(b, woodSub, at + new Vector3(0f, h - t, z), new Vector3(L, t, 4 * Dot), BoxFaces.All);
            foreach (float y in new[] { h + 3 * Dot, h + 9 * Dot })
                PropMesh.BoxOnGround(b, woodSub, at + new Vector3(0f, y, d * 0.5f + Dot), new Vector3(L, 4 * Dot, t), BoxFaces.All);
            foreach (int sx in new[] { -1, 1 })
            {
                float x = sx * (L * 0.5f - 4 * Dot);
                PropMesh.BoxOnGround(b, metalSub, at + new Vector3(x, 0f, 0f), new Vector3(t, h - t, d), BoxFaces.Sides | BoxFaces.Top);
                PropMesh.BoxOnGround(b, metalSub, at + new Vector3(x, h - t, d * 0.5f + Dot), new Vector3(t, s.benchBack + t, t), BoxFaces.All & ~BoxFaces.Bottom);
            }
            return b;
        }

        // E3 木の柵：柱（4ドット角、fencePostSpacing ごと）、横木2本、縦の板（4ドット幅、すき間4ドット）。原点は左の端、+X へ長さ len
        static PixelMeshBuilder Fence(StreetPropsSpec s, PixelMeshBuilder b, float len)
        {
            float hp = s.fenceHeight.y, hb = s.fenceHeight.x;
            int posts = Mathf.Max(1, Mathf.RoundToInt(len / s.fencePostSpacing));
            for (int i = 0; i <= posts; i++)
                PropMesh.BoxOnGround(b, 0, new Vector3(len * i / posts, 0f, 0f), new Vector3(4 * Dot, hp, 4 * Dot));
            foreach (float y in new[] { 7 * Dot, 19 * Dot })
                PropMesh.BoxOnGround(b, 0, new Vector3(len * 0.5f, y, 3 * Dot), new Vector3(len, 4 * Dot, 2 * Dot), BoxFaces.All);
            for (float x = 6 * Dot; x < len - 4 * Dot; x += 8 * Dot)
                PropMesh.BoxOnGround(b, 0, new Vector3(x, 0f, -1 * Dot), new Vector3(4 * Dot, hb, 2 * Dot));
            return b;
        }

        // E4 郵便ポスト：台（濃い色）、赤い丸い胴、上の丸み、差し入れ口
        static PixelMeshBuilder PostBox(StreetPropsSpec s, PixelMeshBuilder b)
        {
            float r = s.postBox.x, h = s.postBox.y;
            PropMesh.Cylinder(b, 1, Vector3.zero, r + Dot, r + Dot, 4 * Dot, 12);
            PropMesh.Cylinder(b, 0, Vector3.up * 4 * Dot, r, r, h, 12, false);
            PropMesh.Cylinder(b, 0, Vector3.up * (4 * Dot + h), r, r * 0.5f, 4 * Dot, 12);
            PropMesh.Box(b, 1, new Vector3(0f, 4 * Dot + h - 8 * Dot, -r), new Vector3(6 * Dot, 2 * Dot, 2 * Dot));
            return b;
        }

        // E5 自動販売機：台、白い箱（表の面は絵）、上のふち
        static PixelMeshBuilder Vending(StreetPropsSpec s, PixelMeshBuilder b)
        {
            Vector3 v = s.vending; float baseH = 4 * Dot;
            PropMesh.BoxOnGround(b, 2, Vector3.zero, new Vector3(v.x - 2 * Dot, baseH, v.z - 2 * Dot));
            PropMesh.BoxOnGround(b, 0, Vector3.up * baseH, v, BoxFaces.All & ~BoxFaces.Bottom & ~BoxFaces.Front);
            PropMesh.Decal(b, 1, new Vector3(0f, baseH + v.y * 0.5f, -v.z * 0.5f), Vector3.right * v.x, Vector3.up * v.y, Vector3.back);
            PropMesh.BoxOnGround(b, 2, Vector3.up * (baseH + v.y), new Vector3(v.x + 2 * Dot, 2 * Dot, v.z + 2 * Dot));
            return b;
        }

        // E6 バス停：標識の柱と丸い標識（左）、屋根（柱2本、後ろの板、薄い屋根）、ベンチ
        static PixelMeshBuilder BusStop(StreetPropsSpec s, PixelMeshBuilder b)
        {
            Vector3 sh = s.busShelter; float hw = sh.x * 0.5f, hd = sh.z * 0.5f;
            // 屋根の柱（後ろの2本）と後ろの板、屋根
            foreach (int sx in new[] { -1, 1 })
                PropMesh.BoxOnGround(b, 0, new Vector3(sx * (hw - 2 * Dot), 0f, hd - 2 * Dot), new Vector3(4 * Dot, sh.y, 4 * Dot), BoxFaces.Sides);
            PropMesh.BoxOnGround(b, 2, new Vector3(0f, 20 * Dot, hd - 2 * Dot), new Vector3(sh.x - 8 * Dot, 40 * Dot, 2 * Dot), BoxFaces.All);
            PropMesh.BoxOnGround(b, 2, new Vector3(0f, sh.y, 0f), new Vector3(sh.x + 4 * Dot, 4 * Dot, sh.z + 8 * Dot), BoxFaces.All);
            PropMesh.BoxOnGround(b, 0, new Vector3(0f, sh.y - 2 * Dot, -hd - 4 * Dot), new Vector3(sh.x + 4 * Dot, 2 * Dot, 2 * Dot), BoxFaces.All);
            // ベンチ（屋根の下、後ろ寄り）。木はこのメッシュの3番、金属は0番
            BenchInto(s, b, new Vector3(0f, 0f, 2 * Dot), 3, 0);
            // 標識の柱と丸い標識（屋根の左の外。2026-12-07 まとめ作業 A-2：屋根の端から8ドット離した。前は屋根の縁に板が重なっていた）
            float px = -hw - 2 * Dot - s.busSign.y - 8 * Dot, ph = s.busSign.x, r = s.busSign.y;
            PropMesh.Cylinder(b, 0, new Vector3(px, 0f, 0f), 4 * Dot, 3 * Dot, 4 * Dot, 8);
            PropMesh.Cylinder(b, 0, new Vector3(px, 4 * Dot, 0f), 1.5f * Dot, 1.5f * Dot, ph - 4 * Dot, 6);
            PropMesh.DiscDecal(b, 1, new Vector3(px, ph, -2 * Dot), r, Vector3.right, Vector3.up, Vector3.back);
            PropMesh.Disc(b, 0, new Vector3(px, ph, -Dot), r, Vector3.right, Vector3.up, Vector3.forward);
            return b;
        }

        // E7 信号機：台、柱、+X へ出る腕（来る車から見て左の歩道の角に立て、車道の上へ出す）、灯器の箱（表は −Z）、左から青・黄・赤の丸い灯りとひさし
        static PixelMeshBuilder Signal(StreetPropsSpec s, PixelMeshBuilder b)
        {
            float H = s.signalPole.x, arm = s.signalPole.y; Vector3 hd = s.signalHead;
            PropMesh.Cylinder(b, 0, Vector3.zero, 5 * Dot, 4 * Dot, 6 * Dot, 8);
            PropMesh.Cylinder(b, 0, Vector3.up * 6 * Dot, 3 * Dot, 2.5f * Dot, H - 6 * Dot, 8);
            PropMesh.Box(b, 0, new Vector3(arm * 0.5f, H - 6 * Dot, 0f), new Vector3(arm, 3 * Dot, 3 * Dot));
            var c = new Vector3(arm - hd.x * 0.5f, H - 6 * Dot - hd.y * 0.5f - 2 * Dot, 0f);
            PropMesh.Box(b, 0, c, hd);
            int[] subs = { 1, 2, 3 };
            for (int i = 0; i < 3; i++)
            {
                var lc = c + new Vector3((i - 1) * 14 * Dot, 0f, -hd.z * 0.5f - 0.5f * Dot);
                PropMesh.Disc(b, subs[i], lc, 5 * Dot, Vector3.right, Vector3.up, Vector3.back, 12);
                PropMesh.Box(b, 4, lc + new Vector3(0f, 6 * Dot, -2 * Dot), new Vector3(12 * Dot, 1 * Dot, 4 * Dot));
            }
            return b;
        }

        // E8 道路標識：柱（銀色）と、丸か三角の板（表は −Z、裏は銀色）
        static PixelMeshBuilder RoadSign(StreetPropsSpec s, PixelMeshBuilder b, bool triangle)
        {
            float H = s.roadSign.x, sz = s.roadSign.y;
            PropMesh.Cylinder(b, 0, Vector3.zero, 2f * Dot, 2f * Dot, H + sz, 8); // 柱は4ドット（2026-12-07 の直しで3ドットから太くした）
            float z = -2 * Dot;
            if (!triangle)
            {
                var c = new Vector3(0f, H + sz * 0.5f, z);
                PropMesh.DiscDecal(b, 1, c, sz * 0.5f, Vector3.right, Vector3.up, Vector3.back);
                PropMesh.Disc(b, 0, c + Vector3.forward * 0.5f * Dot, sz * 0.5f, Vector3.right, Vector3.up, Vector3.forward);
            }
            else
            {
                float top = H + sz, h = sz * 0.866f;
                Vector3 tl = new Vector3(-sz * 0.5f, top, z), tr = new Vector3(sz * 0.5f, top, z), bt = new Vector3(0f, top - h, z);
                b.AddTriangle(1, tl, tr, bt, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 0f), Vector3.back);
                var off = Vector3.forward * 0.5f * Dot;
                b.AddTriangle(0, tl + off, tr + off, bt + off, Vector2.zero, Vector2.right, Vector2.up, Vector3.forward);
            }
            return b;
        }

        // E9 消火栓：台の輪、赤い胴、上のふた、両わきの口
        static PixelMeshBuilder Hydrant(StreetPropsSpec s, PixelMeshBuilder b)
        {
            float r = s.hydrant.x, h = s.hydrant.y;
            PropMesh.Cylinder(b, 0, Vector3.zero, r + 2 * Dot, r + 2 * Dot, 2 * Dot, 10);
            PropMesh.Cylinder(b, 0, Vector3.up * 2 * Dot, r, r, h - 6 * Dot, 10, false);
            PropMesh.Cylinder(b, 0, Vector3.up * (h - 4 * Dot), r + Dot, r * 0.5f, 4 * Dot, 10);
            PropMesh.Cylinder(b, 1, Vector3.up * h, 1.5f * Dot, 1.5f * Dot, 2 * Dot, 6);
            foreach (int sx in new[] { -1, 1 })
                PropMesh.Box(b, 0, new Vector3(sx * (r + 2 * Dot), h * 0.55f, 0f), new Vector3(4 * Dot, 4 * Dot, 4 * Dot));
            return b;
        }

        // E10 ゴミ箱：緑の丸い胴、上の縁（濃い色）と、口の暗い面
        static PixelMeshBuilder Bin(StreetPropsSpec s, PixelMeshBuilder b)
        {
            float r = s.bin.x, h = s.bin.y;
            PropMesh.Cylinder(b, 1, Vector3.zero, r - Dot, r - Dot, 2 * Dot, 12);
            PropMesh.Cylinder(b, 0, Vector3.up * 2 * Dot, r - Dot, r, h - 4 * Dot, 12, false);
            PropMesh.Cylinder(b, 1, Vector3.up * (h - 2 * Dot), r + Dot, r + Dot, 2 * Dot, 12, false);
            for (int i = 0; i < 12; i++)
            {
                float a0 = 2f * Mathf.PI * i / 12, a1 = 2f * Mathf.PI * (i + 1) / 12;
                Vector3 d0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)), d1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
                Vector3 T = Vector3.up * h;
                b.AddQuad(1, T + d0 * (r - 2 * Dot), T + d0 * (r + Dot), T + d1 * (r + Dot), T + d1 * (r - 2 * Dot), Vector2.zero, Vector2.up, Vector2.one, Vector2.right, Vector3.up);
            }
            PropMesh.Disc(b, 1, Vector3.up * (h - 3 * Dot), r - 2 * Dot, Vector3.right, Vector3.forward, Vector3.up, 12);
            return b;
        }

        // ---- 2026-12-07 建物と設備の直し ----

        /// <summary>光って見える素材（信号の点いている灯りなど）。無ければ作る。URP（この版）は RealtimeEmissive が無いと発光のキーワードを外すので付ける。</summary>
        static Material Glow(string name, Color baseColor, Color emission)
        {
            string path = $"{PixelAssetUtil.MaterialFolder}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m != null) return m;
            m = Paint(name, baseColor, 0.5f);
            m.SetColor("_EmissionColor", emission);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            m.SetKeyword(new UnityEngine.Rendering.LocalKeyword(m.shader, "_EMISSION"), true);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>
        /// 花屋の店先の花（2026-12-07 の直し。絵柄仕様 第5章「店は、外から何の店かが分かる物を置く」）。
        /// FlowerStand01：3段の木の花台（幅64×奥行き32ドット、段の高さ6・14・22ドット）に、花の株の板（flower_bed_02）を3株ずつ。
        /// FlowerBuckets01：銀色のバケツ3つ（半径6・高さ14ドット）に、花の株の板を2株ずつ。
        /// 花の株の板は、草花と同じ PixelBillboards（縦軸のまわりにカメラを向く板。風で揺れる。L1 では描かない）を、子「花」に置く。
        /// </summary>
        static List<string> BuildFlowerProps(StreetPropsSpec s)
        {
            var log = new List<string>();
            var wood = Mat("M_WallWood"); var silver = Mat("M_PaintSilver");
            var flower = Mat("M_FlowerBed02");
            const float card = 0.21875f;
            // 花台
            var b = New(wood);
            float[] h = { 6 * Dot, 14 * Dot, 22 * Dot }; float[] z0 = { -16 * Dot, -6 * Dot, 4 * Dot }, z1 = { -6 * Dot, 4 * Dot, 16 * Dot };
            for (int k = 0; k < 3; k++) PropMesh.BoxOnGround(b, 0, new Vector3(0f, 0f, (z0[k] + z1[k]) * 0.5f), new Vector3(64 * Dot, h[k], z1[k] - z0[k]));
            var cards = new List<(Vector3 p, int v)>();
            for (int k = 0; k < 3; k++) for (int i = 0; i < 3; i++) cards.Add((new Vector3((i - 1) * 20 * Dot + (k == 1 ? 4 * Dot : 0f), h[k], (z0[k] + z1[k]) * 0.5f), (i + k * 2) % 4));
            log.Add(SaveWithFlowers("FlowerStand01", b, new[] { wood }, flower, cards, card));
            // バケツ
            b = New(silver);
            var cards2 = new List<(Vector3 p, int v)>();
            for (int i = 0; i < 3; i++)
            {
                var c = new Vector3((i - 1) * 18 * Dot, 0f, (i % 2) * 4 * Dot);
                PropMesh.Cylinder(b, 0, c, 5 * Dot, 6 * Dot, 14 * Dot, 10, true);
                cards2.Add((c + new Vector3(-2 * Dot, 14 * Dot, 0f), i % 4));
                cards2.Add((c + new Vector3(2 * Dot, 14 * Dot, Dot), (i + 2) % 4));
            }
            log.Add(SaveWithFlowers("FlowerBuckets01", b, new[] { silver }, flower, cards2, card));
            return log;
        }

        static string SaveWithFlowers(string name, PixelMeshBuilder b, Material[] mats, Material flower, List<(Vector3 p, int v)> cards, float size)
        {
            mats = b.KeepUsed(mats);
            var mesh = PixelAssetUtil.SaveMesh(b, $"{MeshFolder}/{name}_Mesh.asset");
            var prefab = PixelAssetUtil.SavePrefab($"{PixelAssetUtil.PrefabFolder}/{name}.prefab", mesh, mats, root =>
            {
                // 子「花」があれば使い回す（作り直すたびに Prefab の中の番号が変わらないように）
                var found = root.transform.Find("花");
                var go = found != null ? found.gameObject : new GameObject("花");
                if (found == null) go.transform.SetParent(root.transform, false);
                var list = new List<PixelBillboards.Card>();
                var min = Vector3.positiveInfinity; var max = Vector3.negativeInfinity;
                foreach (var (p, v) in cards)
                {
                    float u0 = v / 4f, u1 = (v + 1) / 4f;
                    list.Add(new PixelBillboards.Card { position = p, size = new Vector2(size, size), uvRect = new Vector4(u0, 0f, u1, 1f), normal = Vector3.up, material = 0, phase = Mathf.Repeat(p.x * 0.37f + p.z * 0.61f, 1f) });
                    min = Vector3.Min(min, p - new Vector3(size, 0f, size)); max = Vector3.Max(max, p + new Vector3(size, size, size));
                }
                var bb = go.GetComponent<PixelBillboards>();
                if (bb == null) bb = go.AddComponent<PixelBillboards>(); // Unity の null 判定（エディタでは見かけの null が返ることがある）
                bb.facing = PixelBillboards.FacingMode.VerticalAxis;
                bb.pivot = PixelBillboards.PivotMode.Bottom;
                bb.cards = list;
                bb.materials = new[] { flower };
                bb.drawWithRenderer = false;
                bb.castShadows = UnityEngine.Rendering.ShadowCastingMode.On;
                bb.receiveShadows = true;
                bb.depthBulge = 0.6f;
                bb.grid = 4;
                bb.hideBelowPixelsPerUnit = 56f;
                bb.windSwayDots = 0f; bb.windGroupDots = 0f; bb.windAmplitudeDots = 0f;
                bb.localBounds = new Bounds((min + max) * 0.5f, max - min + Vector3.one * 0.1f);
            });
            return $"{AssetDatabase.GetAssetPath(prefab)}（三角形 {mesh.triangles.Length / 3}、花の板 {cards.Count}枚）";
        }
    }
}
