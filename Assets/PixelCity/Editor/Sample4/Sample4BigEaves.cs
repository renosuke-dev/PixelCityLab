using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-18 大きな出っぱり（軒・けらば・ひさし）を深くした版。比べるためだけ。決定版と、決まりの数字（BuildingRules）は変えない（版は With の写し）。
    /// - 住宅（決定版 House01_Kit が元）：D1 軒 20・けらば 22（ログハウスと同じ）、D2 軒・けらば 28、D3 玄関のひさし（軒とけらばは決定版のまま）、D4 組み合わせ（Claude Code が選んだ物）。
    ///   軒どいは、軒先と一緒に動く（PartsAuto.Gutter が軒の出を読む）。D3・D4 は、玄関の灯りを、ひさしの右へ移す（扉の上は、ひさしと重なる）。
    /// - 商店（決定版 Sea2_Shop_Kit が元）：C1 軒の帯の出 20、C2 軒の帯の出 28 と持ち送り（帯の下の小さい支えの列）。笠木は、軒の帯と同じだけ前へ。
    /// 壁・窓・帯・角・部品・色は、決定版のまま。メニュー「PixelCity > 作り込みの見本（4枚比べ） > 大きな出っぱりの版（住宅 D1〜D4・商店 C1・C2）を作る」。
    /// </summary>
    public static class Sample4BigEaves
    {
        const float Dot = BuildingRules.Dot;

        public static readonly (string name, string shortName, string label)[] HouseVersions =
        {
            ("House01_KitD1", "D1", "D1（決定版の軒 16→20・けらば 16→22）"),
            ("House01_KitD2", "D2", "D2（決定版の軒・けらば 16→28）"),
            ("House01_KitD3", "D3", "D3（決定版に、玄関のひさし。軒・けらばは 16 のまま）"),
            ("House01_KitD4", "D4", "D4（D1 の軒・けらば＋D3 のひさし）"),
        };
        public static readonly (string name, string shortName, string label)[] ShopVersions =
        {
            ("Sea2_Shop_KitC1", "C1", "C1（決定版の軒の帯の出 12→20・笠木 6→14）"),
            ("Sea2_Shop_KitC2", "C2", "C2（決定版の軒の帯の出 12→28・笠木 6→22、持ち送り）"),
        };

        /// <summary>D4 の組み合わせ（★ D1〜D3 を測って選んだ物。理由は報告）。</summary>
        public const float D4Eave = 20, D4Verge = 22; public const bool D4Canopy = true;

        // ---- 玄関のひさし（D3・D4。★）：出 28、幅は扉の枠の外から左右に 10、厚み 4、勾配 0.25（前へ下がる）。板の下の面（壁の側）は、扉の上の端から 14 上 ----
        public const float CanopyOut = 28, CanopySide = 10, CanopyT = 4, CanopyPitch = 0.25f, CanopyGap = 14;
        /// <summary>支え（三角の板）：幅 4、壁に沿って 16、板の下に沿って 20。ひさしの両端から 3 内。</summary>
        public const float BraceW = 4, BraceH = 16, BraceOut = 20, BraceIn = 3;
        /// <summary>灯りの新しい位置：ひさしの右の端から 14 右（灯りの中心）、扉の上の端から 26 下（灯りの下の端）。</summary>
        public const float LampRight = 14, LampDown = 26;

        // ---- 持ち送り（C2。★）：幅 6、軒の帯の下に 2段（上 出 22・高 5、下 出 12・高 7）。角から 44 以上内（角の柱と雨水の管を避ける）、約 32 おき ----
        public const float BracketW = 6, BracketTopOut = 22, BracketTopH = 5, BracketLowOut = 12, BracketLowH = 7, BracketEnd = 44, BracketPitch = 32;

        [MenuItem("PixelCity/作り込みの見本（4枚比べ）/大きな出っぱりの版（住宅 D1〜D4・商店 C1・C2）を作る")]
        static void Menu() => Debug.Log("[PixelCity] " + BuildAll());

        public static string BuildAll() => string.Join("\n", HouseVersions.Select(v => BuildingKit.Build(HouseDef(v.name))).Concat(ShopVersions.Select(v => BuildingKit.Build(ShopDef(v.name)))));

        public static BuildingDef HouseDef(string name) => FitVents(HouseDefRaw(name));
        static BuildingDef HouseDefRaw(string name)
        {
            var w = BuildingRules.WoodHouse;
            switch (name)
            {
                case "House01_KitD1": return DecidedBuildings.HouseDef(name, w.With(r => { r.eaveOut = 20; r.vergeOut = 22; }));
                case "House01_KitD2": return DecidedBuildings.HouseDef(name, w.With(r => { r.eaveOut = 28; r.vergeOut = 28; }));
                case "House01_KitD3": return WithCanopy(DecidedBuildings.HouseDef(name, w));
                case "House01_KitD4": { var d = DecidedBuildings.HouseDef(name, w.With(r => { r.eaveOut = D4Eave; r.vergeOut = D4Verge; })); return D4Canopy ? WithCanopy(d) : d; }
                default: throw new System.ArgumentException("住宅の版にない名前: " + name);
            }
        }

        public static BuildingDef ShopDef(string name)
        {
            var b = BuildingRules.BrickShop;
            switch (name)
            {
                case "Sea2_Shop_KitC1": return DecidedBuildings.ShopDef(name, b.With(r => { r.corniceP = 20; r.copingP = 14; }));
                case "Sea2_Shop_KitC2":
                {
                    var d = DecidedBuildings.ShopDef(name, b.With(r => { r.corniceP = 28; r.copingP = 22; }));
                    var roof = d.roof; var s = d.shell; d.roof = m => { roof(m); Brackets(s, m); };
                    return d;
                }
                default: throw new System.ArgumentException("商店の版にない名前: " + name);
            }
        }

        /// <summary>
        /// 軒が深いと、軒どいが下がり、壁の部品を置ける高さの上の限り（集水器の上の端＝eaveBottom）も下がる（軒 20 で 3、28 で 9 ドット）。
        /// 限りから 2 ドット以内にかかる壁の換気口（裏の2階）だけを、かからない高さまで下げる（取り付けの点検を 0件にする。ほかの部品は動かさない）。
        /// </summary>
        static BuildingDef FitVents(BuildingDef d)
        {
            var s = d.shell; float h = BuildingParts.Get("Vent").h;
            d.places = d.places.Select(p =>
            {
                if (p.key != "Vent") return p;
                float top = s.eaveBottom / Dot - 2f; if (p.y / Dot + h <= top + 1e-3f) return p;
                p.y = Mathf.FloorToInt(top - h + 1e-3f) * Dot; p.why += "（2026-12-18 軒が深い版：集水器の上の端より下へ下げた）"; return p;
            }).ToList();
            return d;
        }

        /// <summary>玄関のひさしを足し、玄関の灯りを、ひさしの右へ移す。</summary>
        static BuildingDef WithCanopy(BuildingDef d)
        {
            var roof = d.roof; var s = d.shell; d.roof = m => { roof(m); Canopy(s, m); };
            var door = s.openings.First(o => o.IsDoor && o.wall == WallSide.Front); float fw = s.rules.doorFrameW * Dot;
            d.places = d.places.Select(p =>
            {
                if (p.key != "Lamp") return p;
                p.s = door.s1 + fw + (CanopySide + LampRight) * Dot; p.y = door.y1 - LampDown * Dot;
                p.why = "玄関の右（扉の上は、ひさしと重なるため。2026-12-18 D3）"; return p;
            }).ToList();
            return d;
        }

        /// <summary>ひさしの範囲（壁に沿って s0〜s1、壁の側の上の面の高さ y0）。</summary>
        public static (float s0, float s1, float y0) CanopyRange(BuildingShell s)
        {
            var door = s.openings.First(o => o.IsDoor && o.wall == WallSide.Front); float fw = s.rules.doorFrameW * Dot;
            return (door.s0 - fw - CanopySide * Dot, door.s1 + fw + CanopySide * Dot, door.y1 + (CanopyGap + CanopyT) * Dot);
        }

        /// <summary>玄関のひさし：片流れの薄い板（上の面は屋根の材質、下の面と端は縁材）と、三角の支え2つ（縁材）。</summary>
        static void Canopy(BuildingShell s, PixelMeshBuilder b)
        {
            var w = s.Wall(WallSide.Front); var (s0, s1, y0) = CanopyRange(s);
            float D = CanopyOut * Dot, t = CanopyT * Dot, pitch = CanopyPitch, yf = y0 - pitch * D, slope = Mathf.Sqrt(1f + pitch * pitch);
            Vector3 P(float sa, float d, float y) => w.P(sa, y, d);
            Vector3 up = (Vector3.up + w.normal * pitch).normalized;
            Vector2 RU(float sa, float d) => new Vector2(sa, (D - d) * slope); // 屋根の絵：u は壁に沿って、v は前の端から上へ
            b.AddQuad(WallKit.Roof, P(s0, D, yf), P(s0, 0f, y0), P(s1, 0f, y0), P(s1, D, yf), RU(s0, D), RU(s0, 0f), RU(s1, 0f), RU(s1, D), up);
            b.AddQuad(WallKit.Trim, P(s0, D, yf - t), P(s0, 0f, y0 - t), P(s1, 0f, y0 - t), P(s1, D, yf - t), new Vector2(s0, 0f), new Vector2(s0, D), new Vector2(s1, D), new Vector2(s1, 0f), -up);
            b.AddRect(WallKit.Trim, P(s0, D, yf - t), w.right * (s1 - s0), Vector3.up * t, new Vector2(s0, yf - t), w.normal); // 前の端
            foreach (float sg in new[] { -1f, 1f })
            {
                float sa = sg < 0f ? s0 : s1; var n = w.right * sg;
                b.AddQuad(WallKit.Trim, P(sa, 0f, y0 - t), P(sa, 0f, y0), P(sa, D, yf), P(sa, D, yf - t), new Vector2(0f, y0 - t), new Vector2(0f, y0), new Vector2(D, yf), new Vector2(D, yf - t), n);
                // 支え：壁の側の上（板の下の面）、壁の側の下、板の下に沿った外の端
                float c = sg < 0f ? s0 + (BraceIn + BraceW * 0.5f) * Dot : s1 - (BraceIn + BraceW * 0.5f) * Dot, hw = BraceW * 0.5f * Dot, yt = y0 - t, out_ = BraceOut * Dot, yo = yt - pitch * out_, yb = yt - BraceH * Dot;
                foreach (float k in new[] { -1f, 1f })
                    b.AddTriangle(WallKit.Trim, P(c + k * hw, 0f, yt), P(c + k * hw, 0f, yb), P(c + k * hw, out_, yo), new Vector2(0f, yt), new Vector2(0f, yb), new Vector2(out_, yo), w.right * k);
                var hyp = Vector3.Cross(w.right, P(c, out_, yo) - P(c, 0f, yb)).normalized; if (Vector3.Dot(hyp, w.normal - Vector3.up) < 0f) hyp = -hyp;
                b.AddQuad(WallKit.Trim, P(c - hw, 0f, yb), P(c - hw, out_, yo), P(c + hw, out_, yo), P(c + hw, 0f, yb), new Vector2(c - hw, 0f), new Vector2(c - hw, out_), new Vector2(c + hw, out_), new Vector2(c + hw, 0f), hyp);
            }
        }

        /// <summary>持ち送り（C2）：4面とも、軒の帯の下に、角から BracketEnd 以上内で、約 BracketPitch おき。上と後ろの面は作らない（帯と壁に付く）。</summary>
        static void Brackets(BuildingShell s, PixelMeshBuilder b)
        {
            float y1 = s.eaveBottom;
            foreach (WallSide side in System.Enum.GetValues(typeof(WallSide)))
            {
                var w = s.Wall(side); float a = BracketEnd * Dot, e = w.length - a; int n = Mathf.FloorToInt((e - a) / (BracketPitch * Dot)) + 1; float step = n > 1 ? (e - a) / (n - 1) : 0f;
                var faces = PixelMeshBuilder.FaceFor(w.normal) | PixelMeshBuilder.FaceFor(w.right) | PixelMeshBuilder.FaceFor(-w.right) | BoxFaces.Bottom; float hw = BracketW * 0.5f * Dot;
                for (int i = 0; i < n; i++)
                {
                    float c = n > 1 ? a + step * i : w.length * 0.5f;
                    WallKit.Box(b, WallKit.Trim, w.P(c - hw, y1 - BracketTopH * Dot, 0f), w.P(c + hw, y1, BracketTopOut * Dot), faces);
                    WallKit.Box(b, WallKit.Trim, w.P(c - hw, y1 - (BracketTopH + BracketLowH) * Dot, 0f), w.P(c + hw, y1 - BracketTopH * Dot, BracketLowOut * Dot), faces);
                }
            }
        }
    }
}
