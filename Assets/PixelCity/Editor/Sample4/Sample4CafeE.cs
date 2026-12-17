using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-17 商店の作り（E1）を、2棟目（角のカフェ）に当てる：カフェの E（Cafe01_S4E）。A は今の標準のカフェ（Cafe01_C3）のまま（変えない）。比べるためだけ。
    /// - 形の作り（CafeBuilder）は変えない。商店 E1 の決まり（Sample4Shop.Shape・Sample4ShopE.ShapeRules）を設定値に当て、カフェだけの所を Fit で合わせる。
    /// - 絵：レンガ・縁材・窓は商店 E1 と同じ材質を使う（元の絵が同じ）。扉・店の窓・日よけはカフェの絵を、枠・縞を先に分けてから、商店と同じまとめ方で直す。
    /// - 部品：辞書（BuildingParts）の6種の、今ある Prefab を使う（作り直さない）。
    /// メニュー「PixelCity > 作り込みの見本（4枚比べ） > カフェの E を作る」。そのあと「… > 試験用のシーンを作る」。
    /// </summary>
    public static class Sample4CafeE
    {
        const float Dot = 1f / PixelAssetUtil.DotsPerUnit;
        public const string NameA = "Cafe01_C3", Name = "Cafe01_S4E";
        const string SrcSpec = CornerC3.MeshFolder + "/Cafe01_C3_Spec.asset";

        [MenuItem("PixelCity/作り込みの見本（4枚比べ）/カフェの E を作る")]
        static void Menu() => Debug.Log("[PixelCity] " + BuildAll());

        public static string BuildAll()
        {
            var log = new List<string>();
            var c3 = CornerC3.Materials();
            var src = AssetDatabase.LoadAssetAtPath<CafeSpec>(SrcSpec);
            // 前の形のメッシュは消してから作る（読み込み済みのメッシュに上書きすると、描画に古い形が残ることがある）
            string F = Sample4Shop.Folder;
            foreach (var p in new[] { $"{F}/{Name}_Mesh.asset", $"{F}/{Name}_Edges.asset", $"{CornerC3.MeshFolder}/{Name}_Parts_Mesh.asset" })
                if (AssetDatabase.LoadAssetAtPath<Object>(p) != null) AssetDatabase.DeleteAsset(p);
            string path = $"{F}/{Name}_Spec.asset";
            var s = AssetDatabase.LoadAssetAtPath<CafeSpec>(path);
            if (s == null) { s = ScriptableObject.CreateInstance<CafeSpec>(); AssetDatabase.CreateAsset(s, path); }
            EditorUtility.CopySerialized(src, s); s.name = Name + "_Spec";

            Sample4Shop.Shape(s, c3);     // 商店の決まり：へこみ・入口・軒の帯・笠木・階の境の帯・角の柱・日よけの厚み
            Sample4ShopE.ShapeRules(s);   // 商店の決まり：立ち上がり・屋上の床・足元の2段・日よけの金具
            Fit(s);                       // カフェだけの所

            s.wallMaterial = M("M_S4E1_Brick"); s.trimMaterial = M("M_S4B_Trim"); s.windowMaterial = M("M_S4B_Window"); // 元の絵が商店と同じなので、商店 E1 の材質をそのまま
            s.doorMaterial = Picture(src.doorMaterial, "CafeDoor", "door_cafe_s4e", DoorPic, log);
            s.shopWindowMaterial = Picture(src.shopWindowMaterial, "CafeShopWindow", "window_cafe_s4e", WindowPic, log);
            s.awningMaterial = Picture(src.awningMaterial, "CafeAwning", "awning_cafe_s4e", AwningPic, log);
            EditorUtility.SetDirty(s);

            CafeBuilder.Build(s);
            string prefabPath = $"{PixelAssetUtil.PrefabFolder}/{Name}.prefab";
            RemapAttachments(prefabPath, c3);
            // 小物：雨だれ・花台・吊り看板（今のカフェにある物）。換気口は辞書の部品にする。吊り看板は、日よけの端と重なっていたので、右の角の柱へ移し、階の境の帯の上へ上げる
            float beltTop = s.foundationHeight + s.floorHeight + s.beltHeight * 0.5f;
            int small = CornerC3.CafeParts(s, Name, c3, true, false, s.width - s.pilasterWidth * 0.5f, beltTop + 21 * Dot);
            string edges = Sample4Shop.PartialEdges(Name);
            string attach = BuildingParts.Attach(null, s, prefabPath, Places(s), out _, true);
            AssetDatabase.SaveAssets();

            foreach (var n in new[] { NameA, Name })
            {
                var go = AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/{n}.prefab");
                log.Add($"{n}：三角形 {Sample4Shop.Triangles(go)}（うち 部品 {Count(go, "部品_")}、付ける物 {Count(go, "付属_")}、小物 {Count(go, "小物")}、縁の線 {Count(go, "縁の線")}）");
            }
            log.Add($"{Name}：今の小物 {small}、{edges}、{attach}");
            return string.Join("\n", log);
        }

        static Material M(string name) => AssetDatabase.LoadAssetAtPath<Material>($"{Sample4Scene.MatFolder}/{name}.mat");

        /// <summary>建物の Prefab の、名前が prefix で始まる子の三角形の数。</summary>
        static int Count(GameObject go, string prefix) => go.transform.Cast<Transform>().Where(t => t.name.StartsWith(prefix)).Sum(t => Sample4Shop.Triangles(t.gameObject));

        // ---- カフェだけの絵（扉・店の窓・日よけ） ----

        static Material Picture(Material src, string key, string file, System.Func<Color32[], int, int, Color32[]> paint, List<string> log)
        {
            var tex = src.GetTexture("_BaseMap") as Texture2D;
            var px = LookTestP4Builder.ReadPixels(tex);
            return Sample4ShopE.Save(key, file, src, paint(px, tex.width, tex.height), tex, log, $"元は {Sample4Shop.Colors(px)}色");
        }

        /// <summary>絵に、左上から数えた位置で長方形を塗る道具。枠の緑は、元の絵の緑の画素を明るさで4つに分けた中央値（L 明るい・M 中・D 暗い・K いちばん暗い）。</summary>
        sealed class Pic
        {
            public readonly Color32[] px; readonly int w, h;
            public readonly Color32 L, M, D, K;
            public Pic(Color32[] src, int w, int h)
            {
                this.w = w; this.h = h; px = (Color32[])src.Clone();
                var green = src.Where(c => c.g >= c.r - 4 && c.g > c.b + 6).ToList();
                Color32 Tone(float lo, float hi)
                {
                    var l = green.Where(c => Sample4Shop.Lum(c) > lo && Sample4Shop.Lum(c) <= hi).OrderBy(Sample4Shop.Lum).ToList();
                    return l.Count == 0 ? new Color32(0, 0, 0, 255) : l[l.Count / 2];
                }
                L = Tone(110f, 255f); M = Tone(68f, 110f); D = Tone(38f, 68f); K = Tone(0f, 38f); if (K.g == 0) K = Sample4Shop.Mul(D, 0.6f);
            }
            public void Rect(int x0, int y0, int x1, int y1, Color32 c) { for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) px[(h - 1 - y) * w + x] = c; }
            /// <summary>はめ板：上と左は暗い線、下と右は明るい線、中は1色。</summary>
            public void Panel(int x0, int y0, int x1, int y1) { Rect(x0, y0, x1, y1, M); Rect(x0, y0, x1, y0, K); Rect(x0, y0, x0, y1, K); Rect(x0 + 1, y1, x1, y1, L); Rect(x1, y0 + 1, x1, y1, L); }
            /// <summary>ガラスの中（x0〜x1、y0〜y1）だけで色をまとめる（k 色、minSize 未満の点を吸収）。bars：先に となりの列で埋めておく桟の列（左の端、右の端）。</summary>
            public void Glass(int x0, int y0, int x1, int y1, int k, int minSize, params (int a, int b)[] bars)
            {
                int gw = x1 - x0 + 1, gh = y1 - y0 + 1; var g = new Color32[gw * gh];
                for (int y = 0; y < gh; y++)
                    for (int x = 0; x < gw; x++)
                    {
                        int sx = x + x0; foreach (var (a, b) in bars) if (sx >= a && sx <= b) { sx = sx - a <= b - sx ? a - 1 : b + 1; break; }
                        g[y * gw + x] = px[(h - 1 - (y1 - y)) * w + sx];
                    }
                g = Sample4Shop.Generic(g, gw, gh, k, false, minSize, false);
                for (int y = 0; y < gh; y++) for (int x = 0; x < gw; x++) px[(h - 1 - (y1 - y)) * w + x + x0] = g[y * gw + x];
            }
            /// <summary>くぼみの暗さ（商店の窓・扉と同じ：上の2列 0.72、左右の1列 0.86）。</summary>
            public Color32[] Recess()
            {
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        float f = y >= h - 2 ? 0.72f : (x == 0 || x == w - 1) ? 0.86f : 1f;
                        if (f < 1f) px[y * w + x] = Sample4Shop.Mul(px[y * w + x], f);
                    }
                return px;
            }
        }

        /// <summary>
        /// 店の窓（96×64）：枠とガラスを分けて直す（★。商店と同じ Generic を絵の全体に当てると、緑の枠と、ガラスの中の暗い色が同じまとまりになり、桟が途切れたため）。
        /// 枠・桟・腰のはめ板は、元の絵と同じ位置に、緑4色の線と面で引き直す。ガラスの中は 18色。
        /// </summary>
        static Color32[] WindowPic(Color32[] src, int w, int h)
        {
            var p = new Pic(src, w, h);
            p.Glass(3, 3, 92, 46, 18, 4, (31, 33), (63, 64));
            p.Rect(0, 0, 95, 0, p.L); p.Rect(0, 1, 95, 1, p.M); p.Rect(0, 2, 95, 2, p.K);                    // 上の枠
            p.Rect(0, 1, 0, 63, p.L); p.Rect(1, 1, 1, 63, p.M); p.Rect(2, 2, 2, 46, p.K);                    // 左の枠
            p.Rect(93, 2, 93, 46, p.K); p.Rect(94, 1, 94, 63, p.M); p.Rect(95, 1, 95, 63, p.D);              // 右の枠
            p.Rect(31, 3, 31, 46, p.D); foreach (int x in new[] { 32, 63 }) { p.Rect(x, 3, x, 46, p.M); p.Rect(x + 1, 3, x + 1, 46, p.K); } // 桟2本（左は元の絵と同じ3列）
            p.Rect(2, 47, 93, 47, p.L); p.Rect(2, 48, 93, 49, p.M); p.Rect(2, 50, 93, 50, p.D); p.Rect(2, 51, 93, 62, p.M); // 下の枠と腰
            p.Panel(5, 52, 46, 59); p.Panel(50, 52, 91, 59);
            p.Rect(0, 63, 95, 63, p.D);
            return p.Recess();
        }

        /// <summary>入口の扉（32×64）：店の窓と同じ分け方。ガラスは 10色（取っ手の金色はガラスの範囲に入っている）。</summary>
        static Color32[] DoorPic(Color32[] src, int w, int h)
        {
            var p = new Pic(src, w, h);
            p.Glass(4, 11, 28, 45, 10, 4); p.Glass(4, 3, 28, 7, 4, 4);
            p.Rect(0, 0, 31, 0, p.L); p.Rect(0, 1, 31, 1, p.M); p.Rect(2, 2, 29, 2, p.D);
            p.Rect(0, 1, 0, 63, p.D); p.Rect(1, 1, 1, 63, p.M); p.Rect(2, 2, 2, 62, p.D); p.Rect(3, 3, 3, 45, p.D);
            p.Rect(29, 2, 29, 62, p.L); p.Rect(30, 1, 30, 63, p.M); p.Rect(31, 1, 31, 63, p.D);
            p.Rect(3, 8, 28, 8, p.D); p.Rect(3, 9, 29, 9, p.L); p.Rect(3, 10, 28, 10, p.D);                   // 欄間の下の横木
            p.Rect(3, 46, 29, 46, p.L); p.Rect(3, 47, 28, 62, p.M); p.Panel(4, 48, 27, 60);                   // 腰のはめ板
            p.Rect(0, 63, 31, 63, p.D);
            return p.Recess();
        }

        /// <summary>日よけ（128×128）：縦の列ごとに1色（赤かクリーム。★。4色にまとめると、赤が2色のまだらに分かれ、縞の境がぎざぎざになったため）。色は、それぞれの画素の中央値。</summary>
        static Color32[] AwningPic(Color32[] src, int w, int h)
        {
            bool Red(Color32 c) => c.r - c.g > 70;
            Color32 Mid(bool red) { var l = src.Where(c => Red(c) == red).OrderBy(Sample4Shop.Lum).ToList(); return l[l.Count / 2]; }
            Color32 r = Mid(true), cream = Mid(false); var o = new Color32[src.Length];
            for (int x = 0; x < w; x++)
            {
                int n = 0; for (int y = 0; y < h; y++) if (Red(src[y * w + x])) n++;
                for (int y = 0; y < h; y++) o[y * w + x] = n * 2 > h ? r : cream;
            }
            return o;
        }

        /// <summary>
        /// カフェだけの所（★。1ドット＝3.125cm）。商店の決まりを当てると、ぶつかる・ずれる所を合わせる：
        /// ① 日よけ：角の柱（幅 12）にかからないように、両端を壁の端から 16ドット以上内へ（表の右の端 −8、左の側面の表側の端 −8）。
        ///    左の側面の裏側の端は、雨水の管を通すために 8ドット縮めた（店の窓の両端から 8ドットずつ外で、左右がそろう）。
        /// ② 屋上の階段の小屋：厚くなった立ち上がりと笠木に食い込むので、笠木の内側の端から 4ドット空くまで内へ寄せる（前と同じ空き）。
        /// ③ 屋上の客席（テーブル・パラソル）：下げた屋上の床に合わせて下げる。
        /// ④ 前のテラス（敷石）の左の端：広げた基礎の出より 1ドット内に。
        /// 点検の口は付けない（階段の小屋がある）。看板は屋根の縁の上なので「壁から 4」は使わない。
        /// </summary>
        static void Fit(CafeSpec s)
        {
            foreach (var a in s.awnings)
            {
                if (a.wall == WallSide.Front) { a.start = 16 * Dot; a.end = s.width - 16 * Dot; }
                else if (a.wall == WallSide.Left) { a.start = 40 * Dot; a.end = s.depth - 16 * Dot; }
            }
            foreach (var b in s.roofBoxes)
            {
                float edge = s.parapetThickness + s.copingOverhang + 4 * Dot;
                float mx = s.width * 0.5f - edge - b.size.x * 0.5f, mz = s.depth * 0.5f - edge - b.size.z * 0.5f;
                b.center = new Vector2(Mathf.Clamp(b.center.x, -mx, mx), Mathf.Clamp(b.center.y, -mz, mz));
            }
            foreach (var a in s.attachments) if (a.position.y > s.WallTop - 0.01f) a.position.y -= s.roofDrop;
            foreach (var f in s.forecourts) f.extendStart = s.foundationOutset - 1 * Dot;
        }

        /// <summary>屋上の客席の色を、今のカフェ（Cafe01_C3）と同じにする（CornerC3.Cafe と同じ差し替え）。</summary>
        internal static void RemapAttachments(string path, CornerC3.Mats c3)
        {
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                foreach (Transform t in root.transform)
                {
                    if (!t.name.StartsWith("付属_")) continue;
                    foreach (var r in t.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        var mats = r.sharedMaterials; bool changed = false;
                        for (int i = 0; i < mats.Length; i++) { var nm = CornerC3.Remap(c3, mats[i]); if (nm != mats[i]) { mats[i] = nm; changed = true; } }
                        if (changed) r.sharedMaterials = mats;
                    }
                }
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        /// <summary>
        /// 部品を付ける所（★。理由は why）。壁の s は、外から見た左の端から（表：左の角、右の側面：表の角、裏：右の裏の角、左の側面：裏の角から）。
        /// 間口 2.5・奥行き 2.25。表と左の側面が道（店の窓と日よけ）。裏に勝手口。右の側面は、となりの住宅の側で入口がない。
        /// </summary>
        public static List<BuildingParts.Place> Places(CafeSpec s)
        {
            var L = new List<BuildingParts.Place>();
            void W(string key, WallSide wall, float sAlong, float y, string why, string variant = "") => L.Add(new BuildingParts.Place { key = key, wall = wall, s = sAlong, y = y, why = why, variant = variant });
            float vy = s.foundationHeight + 1 * Dot;                              // 基礎の通気口：腰の帯の中
            float lampY = s.foundationHeight + s.doorSize.y + 2.25f * Dot;       // 灯り：扉の上の端より 2.25ドット上
            float upper = s.foundationHeight + s.floorHeight;                    // 2階の床
            const float corner = 25 * Dot;                                       // 雨水：角から 25ドット（角の柱 12＋すき間 2.5＋集水器の半分 10.5）
            // 表（道・テラス）
            W("FoundationVent", WallSide.Front, 2.0f, vy, "右の店の窓の下");
            // 左の側面（道）
            W("RainPipe", WallSide.Left, corner, 0f, "屋上の水を、裏の角で下ろす");
            W("FoundationVent", WallSide.Left, 0.75f, vy, "裏寄りの店の窓の下");
            W("Vent", WallSide.Left, 0.8125f, upper + 0.46f, "2階の客席の換気（窓の間）");
            // 右の側面（となりの住宅の側。入口がないので灯りはなし）
            W("RainPipe", WallSide.Right, s.depth - corner, 0f, "屋上の水を、裏の角で下ろす");
            W("FoundationVent", WallSide.Right, 0.5f, vy, "床下の通気");
            // 裏（勝手口）
            W("Lamp", WallSide.Back, 0.5f, lampY, "勝手口の上");
            W("Faucet", WallSide.Back, 1.0f, 0f, "勝手口の横");
            W("Vent", WallSide.Back, 1.25f, upper + 0.47f, "2階の便所（窓の間）", "Round");
            W("FoundationVent", WallSide.Back, 2.0f, vy, "床下の通気");
            // 屋上：室外機（階段の小屋と、裏の席の間。配管は裏の立ち上がりへ）
            float unitZ = s.depth * 0.5f - s.parapetThickness - (BuildingParts.RoofUnitPipeRun + BuildingParts.RoofUnitHalfDepth) * Dot;
            L.Add(new BuildingParts.Place { key = "RoofUnit", roof = true, x = 0.15f, z = unitZ, yaw = 0f, why = "裏の立ち上がりの前、階段の小屋と客席の間" });
            return L;
        }
    }
}
