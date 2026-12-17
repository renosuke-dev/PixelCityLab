using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-12 商店を仕上げる 塊B：建物の小さな部品の辞書（商店だけの作りにしない。ほかの建物でも使う）。
    /// 部品ごとに、①形（小さなメッシュ。Art/Models/Parts）、②絵（Codex の部品の表 parts-shop-codex-20261212 から Pipeline で切り出した bp_*.png を、
    /// D の絵の作り〔面ごとの色のまとまり、k平均で 6〜10色、3画素未満の点を吸収〕に直した part_*.png）、③取り付け方の決まり（Def）を、1組で持つ。
    /// - 部品の座標：原点＝取り付ける面（壁の面・腰の帯の面・屋上の床）の上の、部品の下の端の中央。+Y 上、−Z 外（壁から外へ）、+X 外から見て右。1ドット＝1/128マス。
    /// - 同じ部品は、同じ Prefab（Prefabs/Parts/Part_*.prefab。同じメッシュと同じ材質）を、建物の Prefab の子として置く（入れ子の Prefab）。
    /// - 取り付けるときに、決まりで点検する（Attach）：開口部・日よけにかからない、帯・角の柱・腰の帯・軒の帯に重ならない（重なると、部品の背が帯にめり込む）、屋上は立ち上がりの内側。
    /// 形と絵の分担：外形が変わる所・手前が奥を隠す所・影を落とす所は形（箱、管、金具、屋根）。羽板・格子・計器・鍵穴・縁の線は絵。
    /// </summary>
    public static class BuildingParts
    {
        const float D = 1f / PixelAssetUtil.DotsPerUnit;
        public const string MeshFolder = PixelAssetUtil.ModelFolder + "/Parts";
        public const string TexSub = "Parts";
        public const string TexFolder = PixelAssetUtil.TextureFolder + "/" + TexSub;
        public const string PrefabFolder = PixelAssetUtil.PrefabFolder + "/Parts";

        public enum Mount { 壁, 腰の帯, 地面と壁, 屋上, 軒先 }

        /// <summary>部品の決まり。大きさはドット（幅・高さ・壁からの出）。y は取り付ける面の下の端の、地面からの高さの範囲（マス）。</summary>
        public sealed class Def
        {
            public string key, label, pictures, rule;
            public Mount mount;
            public int w, h, outDots;
            public float minY, maxY;
        }

        /// <summary>2026-12-12 部品を直す：室外機の配管の、本体の裏の面から壁までの長さ（ドット）と、本体の奥行きの半分。</summary>
        public const int RoofUnitPipeRun = 24, RoofUnitHalfDepth = 9;

        /// <summary>
        /// 2026-12-12 部品を直す：使う部品は 6種（①雨水 ②換気口 ④外の水道 ⑤入口の上の灯り ⑦基礎の通気口 ⑧屋上の設備の箱）。
        /// ③メーターと⑥郵便受けは、使わない物として辞書に残す（本人の決定。作りは前のまま）。
        /// 6種は「何の部品か」を輪郭と大きな明暗で読ませるため、正面の絵をやめて、形と1色の材質（Flat）にした（室外機だけ、ファンの口と羽板をコードで描いた絵）。
        /// </summary>
        public static readonly Def[] All =
        {
            new Def { key = "RainPipe", label = "雨水（集水器・縦どい・金具・足元の排水の口）", pictures = "（形と1色の材質）", mount = Mount.地面と壁, w = 21, h = 0, outDots = 16,
                rule = "軒の帯の下の端から地面まで（高さは建物ごと。同じ高さなら同じメッシュ）。角の柱の横（角から 柱の幅＋10ドット）。管（8角、半径 2.5）の中心は壁から 9ドット（帯・腰の帯・基礎の出 6ドットまでをよける）。金具は 32ドットおき。足元に排水の口（コンクリート）。窓・扉の上を通さない" },
            new Def { key = "Vent", label = "壁の換気口（四角＝羽板とひさし／丸＝筒とふた）", pictures = "（形と1色の材質）", mount = Mount.壁, w = 22, h = 21, outDots = 6, minY = 0.5f, maxY = 1.6f,
                rule = "台所（四角）と便所・浴室（丸）の位置。2階の天井の近く（ひさしの上が軒の帯から 2ドット以上下）。窓と窓の間。1面に 1つまで" },
            new Def { key = "Meter", label = "電気のメーターの箱（上へ配管）（2026-12-12 から使わない）", pictures = "part_meter", mount = Mount.壁, w = 12, h = 20, outDots = 5, minY = 0.25f, maxY = 0.4f,
                rule = "裏か側面の、人の手の届く高さ（箱の中心が地面から 1.5m＝0.375マス前後）。道から見える正面には付けない。1棟に 1つ" },
            new Def { key = "Faucet", label = "外の水道（立水栓と、コンクリートの受け）", pictures = "（形と1色の材質）", mount = Mount.地面と壁, w = 22, h = 34, outDots = 20,
                rule = "裏か側面の、勝手口・搬入口の近く。受けと柱は基礎の外（基礎の出 6ドットの建物用。地面に置く）。1棟に 1つ" },
            new Def { key = "Lamp", label = "入口の上の灯り（壁の台・ガラスの灯具・笠）", pictures = "ガラスは M_LampGlowD（街灯と同じ時刻に光る）。ほかは1色の材質", mount = Mount.壁, w = 16, h = 22, outDots = 17, minY = 0.55f, maxY = 0.75f,
                rule = "扉の上の中央（壁の台の下の端が、扉の上の端より 2ドット以上上。上の端は階の境の帯より 2ドット以上下）。日よけ・ひさしの下になる入口には付けない（ひさしの下の灯りを使う）。入口ごとに 1つ" },
            new Def { key = "Mailbox", label = "郵便受け（2026-12-12 から使わない）", pictures = "part_mailbox", mount = Mount.壁, w = 16, h = 20, outDots = 6, minY = 0.25f, maxY = 0.35f,
                rule = "入口の横（扉の脇の壁、扉から 4ドット以上離す）、下の端が地面から 0.25〜0.35マス。表の入口に 1つ" },
            new Def { key = "FoundationVent", label = "基礎の通気口", pictures = "（形と1色の材質）", mount = Mount.腰の帯, w = 25, h = 10, outDots = 2,
                rule = "腰の帯（または基礎）の面に付ける（高さ 12ドット以上の帯）。窓の下か、窓と窓の間。1面に 1つ。入口・管の足元・店先の台の前にかけない" },
            new Def { key = "RoofUnit", label = "屋上の設備の箱（空調の室外機と、2本の台、配管）", pictures = "part_ac_front（正面のファンの口）・part_ac_side（左右の羽板）。コードで描く", mount = Mount.屋上, w = 44, h = 33, outDots = 18,
                rule = "屋上の床の上。立ち上がりの内側から 8ドット以上、ほかの屋上の箱から 8ドット以上離す。正面（ファンの口）は、屋上の広い方へ向ける。裏の面を、立ち上がりから 24ドット（配管の長さ）の所に置く。屋上のない建物では、壁から離して地面に置く（Place.off。2026-12-17）" },
            // 2026-12-17 住宅の E：切妻の屋根の軒に付ける（本人の指示の範囲で足した、ただ1つの部品）。作りは①雨水と同じ（同じ4色、金具は 32おき）
            new Def { key = "EaveGutter", label = "軒どい（樋・金具・集水器への管）", pictures = "（形と1色の材質）", mount = Mount.軒先, w = 0, h = 7, outDots = 8,
                rule = "切妻・寄棟の、軒のある面の鼻隠しの前。長さは、破風の板の外の面まで（variant の L）。上の縁は、瓦の端より 1ドット以上下。水の出口（variant の X。中央から右へのドット）を、①雨水の真上に合わせる。鼻隠しの前の面は、壁から 16（集水器の出より外）" },
        };

        public static Def Get(string key) => All.First(d => d.key == key);

        // ---- 材質 ----
        sealed class Kit
        {
            public readonly PixelMeshBuilder b = new PixelMeshBuilder(12);
            readonly List<Material> mats = new List<Material>();
            int Sub(Material m, bool pic)
            {
                int i = mats.IndexOf(m); if (i >= 0) return i;
                i = mats.Count; mats.Add(m); b.SetUvScale(i, pic ? Vector2.one : PixelAssetUtil.UvScaleFor(m)); return i;
            }
            /// <summary>箱（ドット）。</summary>
            public void Box(Material m, float x0, float y0, float z0, float x1, float y1, float z1, BoxFaces f = BoxFaces.All)
                => b.AddBox(Sub(m, false), new Vector3(Mathf.Min(x0, x1), Mathf.Min(y0, y1), Mathf.Min(z0, z1)) * D, new Vector3(Mathf.Max(x0, x1), Mathf.Max(y0, y1), Mathf.Max(z0, z1)) * D, f);
            /// <summary>絵を貼る長方形（中心・幅・高さはドット）。n：表の向き。</summary>
            public void Pic(Material m, Vector3 cDots, Vector3 rightDots, Vector3 upDots, Vector3 n) => PropMesh.Decal(b, Sub(m, true), cDots * D, rightDots * D, upDots * D, n);
            public void Disc(Material m, Vector3 cDots, float rDots, Vector3 n) => PropMesh.DiscDecal(b, Sub(m, true), cDots * D, rDots * D, Vector3.right, Vector3.up, n, 16);
            public void Paint(Material m, Vector3 o, Vector3 r, Vector3 u, Vector3 n) => b.AddRect(Sub(m, false), o * D, r * D, u * D, new Vector2(o.x, o.y) * D, n);
            /// <summary>Z の向きの管（丸の代わりに n 角。半径 r ドット、z0〜z1）。</summary>
            public void TubeZ(Material m, Vector3 cDots, float rDots, float z0, float z1, int n = 12)
            {
                int s = Sub(m, false);
                for (int i = 0; i < n; i++)
                {
                    float a0 = 2f * Mathf.PI * i / n, a1 = 2f * Mathf.PI * (i + 1) / n;
                    Vector3 d0 = new Vector3(Mathf.Cos(a0), Mathf.Sin(a0), 0f), d1 = new Vector3(Mathf.Cos(a1), Mathf.Sin(a1), 0f);
                    Vector3 p0 = (cDots + d0 * rDots) * D, p1 = (cDots + d1 * rDots) * D;
                    Vector3 q0 = new Vector3(p0.x, p0.y, z0 * D), q1 = new Vector3(p1.x, p1.y, z0 * D), q2 = new Vector3(p1.x, p1.y, z1 * D), q3 = new Vector3(p0.x, p0.y, z1 * D);
                    float u0 = rDots * D * a0, u1 = rDots * D * a1;
                    b.AddQuadFacing(s, q0, q1, q2, q3, new Vector2(u0, z0 * D), new Vector2(u1, z0 * D), new Vector2(u1, z1 * D), new Vector2(u0, z1 * D), (d0 + d1).normalized);
                }
            }
            public Material[] Mats => mats.ToArray();

            // ---- 2026-12-12 部品を直す：平らな色の面で、輪郭の分かる形を作る補助（ドット） ----
            static Vector2 UVp(Vector3 p, Vector3 n)
            {
                var a = new Vector3(Mathf.Abs(n.x), Mathf.Abs(n.y), Mathf.Abs(n.z));
                if (a.y >= a.x && a.y >= a.z) return new Vector2(p.x, p.z);
                return a.x >= a.z ? new Vector2(p.z, p.y) : new Vector2(p.x, p.y);
            }
            /// <summary>4点の面（ドット）。hint の側を表にする。</summary>
            public void Quad(Material m, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector3 hint)
            {
                int s = Sub(m, false);
                Vector3 a = p0 * D, q = p1 * D, c = p2 * D, d = p3 * D;
                b.AddQuadFacing(s, a, q, c, d, UVp(a, hint), UVp(q, hint), UVp(c, hint), UVp(d, hint), hint);
            }
            /// <summary>3点の面（ドット）。hint の側を表にする。</summary>
            public void Tri(Material m, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 hint)
            {
                int s = Sub(m, false);
                Vector3 a = p0 * D, q = p1 * D, c = p2 * D;
                var n = Vector3.Cross(q - a, c - a).normalized; if (Vector3.Dot(n, hint) < 0f) n = -n;
                b.AddTriangle(s, a, q, c, UVp(a, n), UVp(q, n), UVp(c, n), n);
            }
            /// <summary>縦の n 角柱（面ごとに平らな陰影。1つの面が −Z を向く）。中心 (cx, cz)、半径 r、y0〜y1。caps：上と下の面。</summary>
            public void PrismY(Material m, float cx, float cz, float r, float y0, float y1, int n, bool caps)
            {
                float a0 = -Mathf.PI * 0.5f - Mathf.PI / n;
                var c = new Vector3(cx, 0f, cz);
                for (int i = 0; i < n; i++)
                {
                    float t0 = a0 + 2f * Mathf.PI * i / n, t1 = a0 + 2f * Mathf.PI * (i + 1) / n;
                    var q0 = c + new Vector3(Mathf.Cos(t0), 0f, Mathf.Sin(t0)) * r;
                    var q1 = c + new Vector3(Mathf.Cos(t1), 0f, Mathf.Sin(t1)) * r;
                    var o = new Vector3(Mathf.Cos((t0 + t1) * 0.5f), 0f, Mathf.Sin((t0 + t1) * 0.5f));
                    Quad(m, q0 + Vector3.up * y0, q0 + Vector3.up * y1, q1 + Vector3.up * y1, q1 + Vector3.up * y0, o);
                    if (!caps) continue;
                    Tri(m, c + Vector3.up * y1, q0 + Vector3.up * y1, q1 + Vector3.up * y1, Vector3.up);
                    Tri(m, c + Vector3.up * y0, q0 + Vector3.up * y0, q1 + Vector3.up * y0, Vector3.down);
                }
            }
            /// <summary>壁に平行な n 角形の板（中心 c、z は c.z）。r0＞0 なら輪（内側の半径 r0）。</summary>
            public void RingZ(Material m, Vector3 c, float r0, float r1, int n, Vector3 normal)
            {
                for (int i = 0; i < n; i++)
                {
                    float t0 = 2f * Mathf.PI * i / n, t1 = 2f * Mathf.PI * (i + 1) / n;
                    Vector3 d0 = new Vector3(Mathf.Cos(t0), Mathf.Sin(t0), 0f), d1 = new Vector3(Mathf.Cos(t1), Mathf.Sin(t1), 0f);
                    if (r0 <= 0f) Tri(m, c, c + d0 * r1, c + d1 * r1, normal);
                    else Quad(m, c + d0 * r0, c + d0 * r1, c + d1 * r1, c + d1 * r0, normal);
                }
            }
            /// <summary>Z の向きの筒の一部（角度 a0〜a1、厚み rIn〜rOut、z0〜z1）：外の面・内の面・前の縁・両端の切り口。</summary>
            public void ArcZ(Material m, Vector3 c, float rIn, float rOut, float z0, float z1, float a0, float a1, int n)
            {
                Vector3 Z0 = new Vector3(0, 0, z0), Z1 = new Vector3(0, 0, z1), fwd = new Vector3(0, 0, Mathf.Sign(z1 - z0));
                for (int i = 0; i < n; i++)
                {
                    float t0 = a0 + (a1 - a0) * i / n, t1 = a0 + (a1 - a0) * (i + 1) / n;
                    Vector3 d0 = new Vector3(Mathf.Cos(t0), Mathf.Sin(t0), 0f), d1 = new Vector3(Mathf.Cos(t1), Mathf.Sin(t1), 0f), o = (d0 + d1).normalized;
                    Quad(m, c + d0 * rOut + Z0, c + d0 * rOut + Z1, c + d1 * rOut + Z1, c + d1 * rOut + Z0, o);
                    Quad(m, c + d0 * rIn + Z0, c + d0 * rIn + Z1, c + d1 * rIn + Z1, c + d1 * rIn + Z0, -o);
                    Quad(m, c + d0 * rIn + Z1, c + d0 * rOut + Z1, c + d1 * rOut + Z1, c + d1 * rIn + Z1, fwd);
                }
                foreach (var (a, hint) in new[] { (a0, new Vector3(Mathf.Sin(a0), -Mathf.Cos(a0), 0f)), (a1, new Vector3(-Mathf.Sin(a1), Mathf.Cos(a1), 0f)) })
                {
                    var d = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                    Quad(m, c + d * rIn + Z0, c + d * rOut + Z0, c + d * rOut + Z1, c + d * rIn + Z1, hint);
                }
            }
            /// <summary>厚みのある丸い板（傾けてよい）。c：中心、right・up：板の面の単位ベクトル、normal：表、t：厚み。</summary>
            public void Plate(Material m, Vector3 c, float r, Vector3 right, Vector3 up, Vector3 normal, float t, int n)
            {
                Vector3 f = c + normal * (t * 0.5f), k = c - normal * (t * 0.5f);
                for (int i = 0; i < n; i++)
                {
                    float t0 = 2f * Mathf.PI * i / n, t1 = 2f * Mathf.PI * (i + 1) / n;
                    Vector3 d0 = (right * Mathf.Cos(t0) + up * Mathf.Sin(t0)) * r, d1 = (right * Mathf.Cos(t1) + up * Mathf.Sin(t1)) * r;
                    Tri(m, f, f + d0, f + d1, normal); Tri(m, k, k + d0, k + d1, -normal);
                    Quad(m, f + d0, k + d0, k + d1, f + d1, (d0 + d1).normalized);
                }
            }
        }

        public sealed class PMats
        {
            public CornerC3.Mats c3;
            public Material gutter, concrete, concreteDark, dark, green, lightBox, ventGray, metal, brass, glow;
            public readonly Dictionary<string, Material> pic = new Dictionary<string, Material>();
            /// <summary>2026-12-12 部品を直す：1色の材質（白い 8×8 の絵 part_flat.png に色を掛ける。今の塗装の絵 paint_metal_c3 は細かい点があり、むらに見えたため）。</summary>
            public readonly Dictionary<string, Material> flat = new Dictionary<string, Material>();
            public Material Flat(uint rgb, float smooth = 0.2f)
            {
                string hex = rgb.ToString("X6");
                if (!flat.TryGetValue(hex, out var mat))
                    flat[hex] = mat = CornerBuilder.Lit("M_Part_Flat_" + hex, $"{TexSub}/part_flat.png", new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255), smooth);
                return mat;
            }
        }

        /// <summary>部品の絵（D の作り）を作り、材質を用意する。</summary>
        public static PMats Materials(CornerC3.Mats c3, List<string> log)
        {
            if (!AssetDatabase.IsValidFolder(TexFolder)) AssetDatabase.CreateFolder(PixelAssetUtil.TextureFolder, TexSub);
            var m = new PMats { c3 = c3 };
            m.gutter = c3.Paint(new Color32(0x5A, 0x5E, 0x62, 0xFF));
            m.concrete = c3.Paint(new Color32(0x8E, 0x8C, 0x86, 0xFF));
            m.concreteDark = c3.Paint(new Color32(0x56, 0x56, 0x52, 0xFF));
            m.dark = c3.Paint(new Color32(0x2A, 0x2C, 0x2E, 0xFF));
            m.green = c3.Paint(new Color32(0x3E, 0x5A, 0x48, 0xFF));
            m.lightBox = c3.Paint(new Color32(0xD0, 0xD0, 0xC8, 0xFF));
            m.ventGray = c3.Paint(new Color32(0xB4, 0xB6, 0xB2, 0xFF));
            m.metal = c3.Paint(new Color32(0x8A, 0x8C, 0x88, 0xFF));
            m.brass = c3.Paint(new Color32(0x9A, 0x84, 0x56, 0xFF));
            m.glow = AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/M_LampGlowD.mat");
            // 2026-12-12 部品を直す：1色の材質の白い絵と、室外機の2枚の絵（コードで描く。面ごとに 3〜5色、線は幅 2ドット以上、孤立した点なし）
            string flatPath = $"{TexFolder}/part_flat.png";
            if (AssetDatabase.LoadAssetAtPath<Texture2D>(flatPath) == null)
                Sample4Scene.WritePng(Enumerable.Repeat(new Color32(255, 255, 255, 255), 64).ToArray(), 8, 8, flatPath);
            foreach (var (name, px, w, h) in AcPictures())
            {
                string dst = $"{TexFolder}/part_{name}.png";
                Sample4Scene.WritePng(px, w, h, dst);
                var mat = CornerBuilder.Lit("M_Part_" + name, $"{TexSub}/part_{name}.png", Color.white, 0.2f);
                mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(dst)); EditorUtility.SetDirty(mat);
                m.pic[name] = mat;
                log.Add($"部品の絵 part_{name}.png（{w}×{h}、コードで描く）：色 {Sample4Shop.Colors(px)}");
            }
            // 絵：（元の切り出し、色の数、切り抜きか）。2026-12-12：使わなくなったメーターと郵便受けだけ（ほかの部品は、形と1色の材質に替えた）
            var pics = new (string name, int k, bool cutout)[]
            {
                ("meter", 9, false), ("mailbox", 8, false),
            };
            foreach (var (name, k, cutout) in pics)
            {
                string src = $"{TexFolder}/bp_{name}.png", dst = $"{TexFolder}/part_{name}.png";
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(src);
                if (tex == null) { log.Add($"部品の絵がない：{src}"); continue; }
                var px = LookTestP4Builder.ReadPixels(tex);
                int fixedN = 0;
                if (!cutout) px = FixKeyEdges(px, tex.width, tex.height, out fixedN);
                var outPx = Sample4Shop.Generic(px, tex.width, tex.height, k, false, 3, false);
                if (cutout) for (int i = 0; i < px.Length; i++) outPx[i].a = (byte)(px[i].a >= 128 ? 255 : 0);
                Sample4Scene.WritePng(outPx, tex.width, tex.height, dst, tex);
                string mn = "M_Part_" + name;
                var mat = cutout ? PixelAssetUtil.EnsureCutoutMaterial(mn, $"{TexSub}/part_{name}.png", 0.2f) : CornerBuilder.Lit(mn, $"{TexSub}/part_{name}.png", Color.white, 0.2f);
                mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(dst)); EditorUtility.SetDirty(mat);
                m.pic[name] = mat;
                log.Add($"部品の絵 part_{name}.png（{tex.width}×{tex.height}）：色 {Sample4Shop.Colors(px)} → {Sample4Shop.Colors(outPx)}{(fixedN > 0 ? $"、縁のマゼンタ {fixedN}画素を内側の色に" : "")}");
            }
            return m;
        }

        /// <summary>
        /// 室外機の絵（1画素＝1ドット）。正面 44×30：本体の色の上に、ファンの口（中心 30,15。半径 10.5 の暗い円の中に、太さ 2 の十字・半径 5.5〜7.5 の輪・半径 2.5 のハブ）。
        /// 半径 10.5〜12.5 は丸い枠の色（形の枠の下）。横 18×30：縁 3〜4 を残し、縦の羽板（暗い 2・明るい 2 の縞）。
        /// </summary>
        static IEnumerable<(string name, Color32[] px, int w, int h)> AcPictures()
        {
            Color32 body = new Color32(0xD6, 0xD3, 0xC9, 255), frame = new Color32(0x8C, 0x90, 0x92, 255), dark = new Color32(0x30, 0x34, 0x38, 255),
                    grille = new Color32(0x9C, 0xA0, 0xA2, 255), hub = new Color32(0x74, 0x78, 0x7C, 255), finDark = new Color32(0x5E, 0x62, 0x64, 255), finLight = new Color32(0xB2, 0xB0, 0xA8, 255);
            int w = 44, h = 30; var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float dx = x + 0.5f - 30f, dy = y + 0.5f - 15f, r = Mathf.Sqrt(dx * dx + dy * dy);
                    var c = body;
                    if (r < 12.5f) c = frame;
                    if (r < 10.5f)
                    {
                        c = dark;
                        if ((r >= 5.5f && r < 7.5f) || Mathf.Abs(dx) < 1f || Mathf.Abs(dy) < 1f) c = grille;
                        if (r < 2.5f) c = hub;
                    }
                    px[y * w + x] = c;
                }
            yield return ("ac_front", px, w, h);
            int sw = 18; var side = new Color32[sw * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < sw; x++)
                    side[y * sw + x] = x >= 3 && x < 15 && y >= 4 && y < 26 ? ((x - 3) % 4 < 2 ? finDark : finLight) : body;
            yield return ("ac_side", side, sw, h);
        }

        /// <summary>
        /// 不透明の絵の、外周 3画素の帯に残った背景のマゼンタ（切り出しの余白の混ざり）を、内側のいちばん近いマゼンタでない画素の色にする（上下左右とも）。
        /// 2026-12-12 塊A-4：店の窓の絵の左の端の線の原因（Pipeline の trimKey loose が「物が 5%以上ある列」を残すため、輪郭が斜め・丸い所でマゼンタが残り、色を抜かない読み取り〔key none〕で絵に混ざる）。
        /// </summary>
        public static Color32[] FixKeyEdges(Color32[] src, int w, int h, out int count)
        {
            var px = (Color32[])src.Clone(); count = 0;
            bool Mag(Color32 c) => c.r + c.b > 200 && c.r > 90 && c.b > 90 && c.g < 0.55f * Mathf.Min(c.r, c.b);
            for (int pass = 0; pass < 4; pass++)
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        int band = Mathf.Min(Mathf.Min(x, w - 1 - x), Mathf.Min(y, h - 1 - y));
                        if (band >= 3 || !Mag(px[y * w + x])) continue;
                        int dx = x < 3 ? 1 : x >= w - 3 ? -1 : 0, dy = y < 3 ? 1 : y >= h - 3 ? -1 : 0;
                        int nx = Mathf.Clamp(x + dx, 0, w - 1), ny = Mathf.Clamp(y + dy, 0, h - 1);
                        if (nx == x && ny == y) continue;
                        px[y * w + x] = px[ny * w + nx]; if (pass == 0) count++;
                    }
            return px;
        }

        // ---- 形 ----

        /// <summary>部品の Prefab を作る（あれば、メッシュと材質だけ入れ替える）。variant：形の違い（雨水の高さ、換気口の丸など）。</summary>
        public static GameObject Prefab(PMats m, string key, string variant = "")
        {
            if (!AssetDatabase.IsValidFolder(MeshFolder)) AssetDatabase.CreateFolder(PixelAssetUtil.ModelFolder, "Parts");
            if (!AssetDatabase.IsValidFolder(PrefabFolder)) AssetDatabase.CreateFolder(PixelAssetUtil.PrefabFolder, "Parts");
            string name = "Part_" + key + (string.IsNullOrEmpty(variant) ? "" : "_" + variant);
            string ppath = $"{PrefabFolder}/{name}.prefab";
            var k = new Kit();
            Vector3 F = Vector3.back; // 表（外）の向き
            switch (key)
            {
                case "RainPipe":
                {
                    // 2026-12-12 直し：集水器（上が広い箱）→ すぼまり（形の斜めの面）→ 8角の管（明るい面と暗い面）→ 太い金具の帯。全部1色の材質
                    int top = int.Parse(variant.Substring(1)); // 「H188」＝軒の帯の下の端（ドット）
                    var pipe = m.Flat(0x7A8086); var rim = m.Flat(0xA0A6AC); var band = m.Flat(0x4C5257); var hole = m.Flat(0x2A2B2C);
                    float h1 = top, h0 = top - 9, f1 = h0 - 8;
                    // 集水器の箱：幅 20、高さ 9、壁から 2〜16。上の 2ドットは明るい縁（0.5 外へ）。上の口の中は暗い
                    k.Box(pipe, -10, h0, -2, 10, h1 - 2, -16, BoxFaces.Front | BoxFaces.Left | BoxFaces.Right);
                    k.Box(rim, -10.5f, h1 - 2, -1.5f, 10.5f, h1, -16.5f, BoxFaces.All & ~BoxFaces.Back);
                    k.Quad(hole, new Vector3(-8.5f, h1 + 0.05f, -3.5f), new Vector3(8.5f, h1 + 0.05f, -3.5f), new Vector3(8.5f, h1 + 0.05f, -14.5f), new Vector3(-8.5f, h1 + 0.05f, -14.5f), Vector3.up);
                    // すぼまり：箱の下（20×14）から、管の太さ（5×5）へ、高さ 8
                    Vector3 a0 = new Vector3(-10, h0, -2), a1 = new Vector3(10, h0, -2), a2 = new Vector3(10, h0, -16), a3 = new Vector3(-10, h0, -16);
                    Vector3 b0 = new Vector3(-2.5f, f1, -6.5f), b1 = new Vector3(2.5f, f1, -6.5f), b2 = new Vector3(2.5f, f1, -11.5f), b3 = new Vector3(-2.5f, f1, -11.5f);
                    k.Quad(pipe, a3, a2, b2, b3, new Vector3(0, -0.6f, -1)); k.Quad(pipe, a0, a3, b3, b0, new Vector3(-1, -0.6f, 0)); k.Quad(pipe, a2, a1, b1, b2, new Vector3(1, -0.6f, 0));
                    // 縦どい：8角、半径 2.5（直径 約16cm）、中心は壁から 9（帯・基礎の出 6 より外）
                    k.PrismY(pipe, 0, -9, 2.5f, 3, f1 + 0.5f, 8, false);
                    // 金具：管より太い帯（半径 3.6、高さ 3、暗い色）と、壁への腕。32ドットおき
                    for (int y = 24; y < f1 - 12; y += 32) { k.PrismY(band, 0, -9, 3.6f, y, y + 3, 8, true); k.Box(band, -1, y + 0.5f, 0, 1, y + 2.5f, -6, BoxFaces.All & ~BoxFaces.Back); }
                    // 足元の排水の口（コンクリート）と、口の暗い所
                    k.Box(m.Flat(0x8E8C86), -6, 0, -4, 6, 3, -14, BoxFaces.All & ~BoxFaces.Bottom & ~BoxFaces.Back);
                    k.Quad(hole, new Vector3(-3.5f, 3.05f, -5.5f), new Vector3(3.5f, 3.05f, -5.5f), new Vector3(3.5f, 3.05f, -12.5f), new Vector3(-3.5f, 3.05f, -12.5f), Vector3.up);
                    break;
                }
                case "Vent":
                    if (variant == "Round")
                    {
                        // 2026-12-12 直し（2回目）：丸＝丸い枠（半径 7.5、枠の幅 2、出 2）の中に、四角と同じ外へ下がる羽板 3枚（3.5ドットおき）と、奥の暗い面。
                        // 上に半円のひさし（半径 8〜9、出 5）。1回目の「筒と、上を軸に開いた ふた」は、ふたが白い円盤に写り、換気口に読めなかった
                        var fr = m.Flat(0xB0B4B6); var sl = m.Flat(0xC8CCCC); var dk = m.Flat(0x26292C);
                        var c = new Vector3(0, 9, 0);
                        k.TubeZ(fr, c, 7.5f, 0f, -2f, 16); k.RingZ(fr, c + new Vector3(0, 0, -2f), 5.5f, 7.5f, 16, F);
                        k.RingZ(dk, c + new Vector3(0, 0, -0.3f), 0f, 5.5f, 16, F);
                        for (int i = 0; i < 3; i++)
                        {
                            float sb = c.y - 5.5f + 3.5f * i, ym = sb + 2.1f - c.y, hw = Mathf.Sqrt(5.5f * 5.5f - ym * ym) - 0.2f;
                            k.Quad(sl, new Vector3(-hw, sb + 3, -0.3f), new Vector3(hw, sb + 3, -0.3f), new Vector3(hw, sb + 2, -1.8f), new Vector3(-hw, sb + 2, -1.8f), new Vector3(0, 0.9f, -0.4f));
                            k.Quad(sl, new Vector3(-hw, sb + 2, -1.8f), new Vector3(hw, sb + 2, -1.8f), new Vector3(hw, sb + 1.2f, -1.8f), new Vector3(-hw, sb + 1.2f, -1.8f), F);
                            k.Quad(sl, new Vector3(-hw, sb + 1.2f, -1.8f), new Vector3(hw, sb + 1.2f, -1.8f), new Vector3(hw, sb + 2.2f, -0.3f), new Vector3(-hw, sb + 2.2f, -0.3f), new Vector3(0, -0.9f, 0.4f));
                        }
                        k.ArcZ(fr, c, 8f, 9f, 0f, -5f, 0f, Mathf.PI, 10);
                    }
                    else
                    {
                        // 2026-12-12 直し：四角＝枠（20×18、出 3）の中に、外へ下がる羽板 4枚（形。3.5ドットおき、明るい板 約2・暗いすき間 約1.5）と、上に ひさし（出 6、幅 22）
                        var fr = m.Flat(0xB4B8BA); var sl = m.Flat(0xC8CCCC); var dk = m.Flat(0x2A2D30);
                        k.Box(fr, -10, 0, 0, 10, 2, -3, BoxFaces.All & ~BoxFaces.Back); k.Box(fr, -10, 16, 0, 10, 18, -3, BoxFaces.All & ~BoxFaces.Back);
                        k.Box(fr, -10, 2, 0, -8, 16, -3, BoxFaces.Front | BoxFaces.Left | BoxFaces.Right); k.Box(fr, 8, 2, 0, 10, 16, -3, BoxFaces.Front | BoxFaces.Left | BoxFaces.Right);
                        k.Quad(dk, new Vector3(-8, 2, -0.3f), new Vector3(8, 2, -0.3f), new Vector3(8, 16, -0.3f), new Vector3(-8, 16, -0.3f), F);
                        for (int i = 0; i < 4; i++)
                        {
                            float sb = 2 + 3.5f * i;
                            k.Quad(sl, new Vector3(-8, sb + 3, -0.3f), new Vector3(8, sb + 3, -0.3f), new Vector3(8, sb + 2, -2.6f), new Vector3(-8, sb + 2, -2.6f), new Vector3(0, 0.9f, -0.4f)); // 上の面（外へ下がる）
                            k.Quad(sl, new Vector3(-8, sb + 2, -2.6f), new Vector3(8, sb + 2, -2.6f), new Vector3(8, sb + 1.2f, -2.6f), new Vector3(-8, sb + 1.2f, -2.6f), F);                     // 前の縁
                            k.Quad(sl, new Vector3(-8, sb + 1.2f, -2.6f), new Vector3(8, sb + 1.2f, -2.6f), new Vector3(8, sb + 2.2f, -0.3f), new Vector3(-8, sb + 2.2f, -0.3f), new Vector3(0, -0.9f, 0.4f)); // 下の面
                        }
                        Vector3 h0 = new Vector3(-11, 20, 0), h1 = new Vector3(11, 20, 0), h2 = new Vector3(11, 18.5f, -6), h3 = new Vector3(-11, 18.5f, -6), dn = Vector3.down;
                        k.Quad(fr, h0, h1, h2, h3, new Vector3(0, 1, -0.25f)); k.Quad(fr, h3, h2, h2 + dn, h3 + dn, F); k.Quad(fr, h0 + dn, h1 + dn, h2 + dn, h3 + dn, new Vector3(0, -1, 0.25f));
                        k.Quad(fr, h0, h3, h3 + dn, h0 + dn, Vector3.left); k.Quad(fr, h1, h2, h2 + dn, h1 + dn, Vector3.right);
                    }
                    break;
                case "Meter":
                    k.Box(m.lightBox, -6, 0, 0, 6, 20, -5, BoxFaces.Left | BoxFaces.Right | BoxFaces.Top | BoxFaces.Bottom);
                    k.Pic(m.pic["meter"], new Vector3(0, 10, -5), new Vector3(12, 0, 0), new Vector3(0, 20, 0), F);
                    k.Box(m.metal, -1, 20, -1, 1, 44, -3, BoxFaces.Sides | BoxFaces.Top); // 上へ配管（2ドット角、24ドット）
                    break;
                case "Faucet":
                {
                    // 2026-12-12 直し：立水栓。暗い柱（6×6、高さ 32＋頭）と、明るいコンクリートの受け（22×14、縁の厚み 2、中の床 4）、受けの中の排水の口。
                    // 蛇口は めっき（明るい）：柱の前から、横へ出る口（出 4）と下へ向く先、上の十字のハンドル（8×8）
                    var post = m.Flat(0x6A665F); var bs = m.Flat(0xA6A29A); var bin = m.Flat(0x86827A); var dk = m.Flat(0x2C2A28); var cr = m.Flat(0xA4ACB2, 0.35f);
                    k.Box(bs, -11, 0, -6, 11, 4, -20, BoxFaces.Front | BoxFaces.Left | BoxFaces.Right);
                    k.Box(bs, -11, 4, -18, 11, 10, -20, BoxFaces.All & ~BoxFaces.Bottom);
                    k.Box(bs, -11, 4, -6, 11, 10, -8, BoxFaces.All & ~BoxFaces.Bottom & ~BoxFaces.Back);
                    k.Box(bs, -11, 4, -8, -9, 10, -18, BoxFaces.Left | BoxFaces.Right | BoxFaces.Top); k.Box(bs, 9, 4, -8, 11, 10, -18, BoxFaces.Left | BoxFaces.Right | BoxFaces.Top);
                    k.Quad(bin, new Vector3(-9, 4, -8), new Vector3(9, 4, -8), new Vector3(9, 4, -18), new Vector3(-9, 4, -18), Vector3.up);
                    k.Quad(dk, new Vector3(-2, 4.05f, -14.5f), new Vector3(2, 4.05f, -14.5f), new Vector3(2, 4.05f, -17.5f), new Vector3(-2, 4.05f, -17.5f), Vector3.up);
                    k.Box(post, -3, 4, -6.5f, 3, 32, -12.5f, BoxFaces.All & ~BoxFaces.Bottom & ~BoxFaces.Top);
                    k.Box(post, -3.5f, 32, -6, 3.5f, 33.5f, -13);
                    k.Box(cr, -2, 22, -12.5f, 2, 26, -15.5f, BoxFaces.All & ~BoxFaces.Back);                  // 本体
                    k.Box(cr, -1, 22.5f, -15.5f, 1, 24.5f, -19.5f, BoxFaces.Left | BoxFaces.Right | BoxFaces.Top | BoxFaces.Front); // 横へ出る口
                    k.Box(cr, -1, 19.5f, -17.5f, 1, 22.5f, -19.5f, BoxFaces.Sides | BoxFaces.Bottom);           // 下へ向く先
                    k.Box(cr, -0.75f, 26, -13.25f, 0.75f, 29, -14.75f, BoxFaces.Sides);                       // 軸（2回目：ハンドルを 1 上げ、本体と離す）
                    k.Box(cr, -4.5f, 29, -13, 4.5f, 30.5f, -15); k.Box(cr, -1, 29, -9.5f, 1, 30.5f, -18.5f);  // 十字のハンドル（2回目：めっきの色を 0xD0D6DA→0xA4ACB2。1回目は白く飛び、形が読めなかった）
                    break;
                }
                case "Lamp":
                {
                    // 2026-12-12 直し：3つを、形と色で分ける。①壁の台（明るめの灰色、8×15、厚み 2。灯具の下から 6 出る）②ガラス（街灯と同じ M_LampGlowD。前と左右、9×8）と細い暗い枠
                    // ③笠（いちばん暗い色。ガラスより左右に 2.5・前に 2 広い、四角すいの屋根と頭の飾り）。灯具は腕で壁から 5 離す
                    // （2回目：1回目は台 7×10 が灯具の後ろに隠れ、正面から見えなかった）
                    // （3回目：2回目も台が灯具の陰で見えなかった。灯具を台の上で 2 上げ、ガラスを 9→8 にして、台を灯具の下に 6 見せる。台は幅 8・明るめの灰色）
                    var plate = m.Flat(0x7C8084); var fr = m.Flat(0x2C3034); var shade = m.Flat(0x1A1D20);
                    k.Box(plate, -4, 0, 0, 4, 15, -2, BoxFaces.All & ~BoxFaces.Back);              // 壁の台
                    k.Box(fr, -1, 10, -2, 1, 12, -5.5f, BoxFaces.Left | BoxFaces.Right | BoxFaces.Top | BoxFaces.Bottom); // 腕
                    k.Box(fr, -5, 6, -5, 5, 7.5f, -15);                                                   // 下の台
                    k.Box(fr, -5, 15.5f, -5, 5, 16.5f, -15, BoxFaces.All & ~BoxFaces.Top);                // 上の帯
                    foreach (var (x, z) in new[] { (-5f, -15f), (4f, -15f), (-5f, -6f), (4f, -6f) }) k.Box(fr, x, 7.5f, z, x + 1, 15.5f, z + 1, BoxFaces.Sides); // 角の細い枠
                    if (m.glow != null)
                    {
                        k.Paint(m.glow, new Vector3(-4.5f, 7.5f, -14.5f), new Vector3(9, 0, 0), new Vector3(0, 8, 0), F);
                        k.Paint(m.glow, new Vector3(-4.5f, 7.5f, -5.5f), new Vector3(0, 0, -9), new Vector3(0, 8, 0), Vector3.left);
                        k.Paint(m.glow, new Vector3(4.5f, 7.5f, -14.5f), new Vector3(0, 0, 9), new Vector3(0, 8, 0), Vector3.right);
                    }
                    k.Box(shade, -7.5f, 16.5f, -3.5f, 7.5f, 17.5f, -16.5f);                               // 笠の縁
                    Vector3 s0 = new Vector3(-7.5f, 17.5f, -3.5f), s1 = new Vector3(7.5f, 17.5f, -3.5f), s2 = new Vector3(7.5f, 17.5f, -16.5f), s3 = new Vector3(-7.5f, 17.5f, -16.5f);
                    Vector3 t0 = new Vector3(-2, 21, -8), t1 = new Vector3(2, 21, -8), t2 = new Vector3(2, 21, -12), t3 = new Vector3(-2, 21, -12);
                    k.Quad(shade, s3, s2, t2, t3, new Vector3(0, 1, -1)); k.Quad(shade, s0, s3, t3, t0, new Vector3(-1, 1, 0)); k.Quad(shade, s2, s1, t1, t2, new Vector3(1, 1, 0)); k.Quad(shade, s1, s0, t0, t1, new Vector3(0, 1, 1));
                    k.Quad(shade, t0, t1, t2, t3, Vector3.up);
                    k.Box(shade, -1, 21, -9, 1, 22, -11, BoxFaces.All & ~BoxFaces.Bottom);                 // 頭の飾り（高さ 1。上の端を 22 にして、階の境の帯から 2ドット以上離す）
                    break;
                }
                case "Mailbox":
                    k.Box(m.green, -8, 0, 0, 8, 20, -6, BoxFaces.Left | BoxFaces.Right | BoxFaces.Top | BoxFaces.Bottom);
                    k.Pic(m.pic["mailbox"], new Vector3(0, 10, -6), new Vector3(16, 0, 0), new Vector3(0, 20, 0), F);
                    break;
                case "FoundationVent":
                {
                    // 2026-12-12 直し：25×10（腰の帯 12 の中）。明るい枠（幅 2、出 2）・奥の暗い面・縦の格子 3本（幅 3、すき間 3、枠の前から 0.5 奥）を、形で分ける
                    var fr = m.Flat(0xC4C0B4); var bar = m.Flat(0x6C7072); var dk = m.Flat(0x1E2022);
                    k.Box(fr, -12.5f, 0, 0, 12.5f, 2, -2, BoxFaces.All & ~BoxFaces.Back); k.Box(fr, -12.5f, 8, 0, 12.5f, 10, -2, BoxFaces.All & ~BoxFaces.Back);
                    k.Box(fr, -12.5f, 2, 0, -10.5f, 8, -2, BoxFaces.Front | BoxFaces.Left | BoxFaces.Right); k.Box(fr, 10.5f, 2, 0, 12.5f, 8, -2, BoxFaces.Front | BoxFaces.Left | BoxFaces.Right);
                    k.Quad(dk, new Vector3(-10.5f, 2, -0.2f), new Vector3(10.5f, 2, -0.2f), new Vector3(10.5f, 8, -0.2f), new Vector3(-10.5f, 8, -0.2f), F);
                    foreach (float x in new[] { -7.5f, -1.5f, 4.5f }) k.Box(bar, x, 2, -0.2f, x + 3, 8, -1.5f, BoxFaces.Front | BoxFaces.Left | BoxFaces.Right);
                    break;
                }
                case "RoofUnit":
                {
                    // 2026-12-12 直し：空調の室外機。本体 44×30×18（台の上）、正面にファンの口（絵＋出 1.5 の丸い枠）、左右に縦の羽板の絵、上は1色。
                    // 台は 2本の暗い棒（高さ 3）。配管 1本：裏の面の右寄りから下りて、床の上を後ろへ 24ドット、壁（立ち上がり）を上がり、壁に入る所に四角いカバー
                    var body = m.Flat(0xD6D3C9); var ring = m.Flat(0x8C9092); var rail = m.Flat(0x3A3D40); var pipe = m.Flat(0xD2C9B0); var cap = m.Flat(0xB4AC96);
                    k.Box(rail, -21, 0, -7, 21, 3, -4); k.Box(rail, -21, 0, 4, 21, 3, 7);
                    k.Box(body, -22, 3, -9, 22, 33, 9, BoxFaces.Top | BoxFaces.Back | BoxFaces.Bottom);
                    k.Pic(m.pic["ac_front"], new Vector3(0, 18, -9), new Vector3(44, 0, 0), new Vector3(0, 30, 0), F);
                    k.Pic(m.pic["ac_side"], new Vector3(-22, 18, 0), new Vector3(0, 0, -18), new Vector3(0, 30, 0), Vector3.left);
                    k.Pic(m.pic["ac_side"], new Vector3(22, 18, 0), new Vector3(0, 0, 18), new Vector3(0, 30, 0), Vector3.right);
                    var fc = new Vector3(8, 18, 0);
                    k.TubeZ(ring, fc, 12.5f, -9f, -10.5f, 20); k.RingZ(ring, fc + new Vector3(0, 0, -10.5f), 10.5f, 12.5f, 20, F);
                    k.Box(pipe, 14, 2, 9, 18, 18, 13, BoxFaces.All & ~BoxFaces.Front & ~BoxFaces.Bottom);
                    k.Box(pipe, 14, 2, 13, 18, 6, RoofUnitPipeRun + 9, BoxFaces.Left | BoxFaces.Right | BoxFaces.Top | BoxFaces.Bottom);
                    k.Box(pipe, 14, 6, RoofUnitPipeRun + 5, 18, 21, RoofUnitPipeRun + 9, BoxFaces.Left | BoxFaces.Right | BoxFaces.Front);
                    k.Box(cap, 13, 20, RoofUnitPipeRun + 4, 19, 25, RoofUnitPipeRun + 9, BoxFaces.All & ~BoxFaces.Back);
                    break;
                }
                case "EaveGutter":
                {
                    // 2026-12-17：原点＝鼻隠しの前の面の上、樋の下の端の中央。断面は 幅 8・高さ 7（前の下の角は 2 の斜めの面）。前の上の縁は明るい帯、中は暗い面、金具は太い暗い帯（32おき）、
                    // 水の出口は、縦の管（8角、半径 2.5）から、斜めの四角い管（太さ 4.4）で、壁ぎわの集水器の口へ。色は①雨水と同じ
                    var mv = System.Text.RegularExpressions.Regex.Match(variant, "^L(\\d+)X(-?\\d+)$"); float hl = int.Parse(mv.Groups[1].Value) * 0.5f, gx = int.Parse(mv.Groups[2].Value);
                    var pipe = m.Flat(0x7A8086); var rim = m.Flat(0xA0A6AC); var band = m.Flat(0x4C5257); var hole = m.Flat(0x2A2B2C);
                    Vector3 P(float x, float y, float o) => new Vector3(x, y, -o);
                    k.Quad(pipe, P(-hl, 6, 8), P(hl, 6, 8), P(hl, 2, 8), P(-hl, 2, 8), F);
                    k.Quad(pipe, P(-hl, 2, 8), P(hl, 2, 8), P(hl, 0, 6), P(-hl, 0, 6), new Vector3(0, -1, -1));
                    k.Quad(pipe, P(-hl, 0, 6), P(hl, 0, 6), P(hl, 0, 0), P(-hl, 0, 0), Vector3.down);
                    k.Box(rim, -hl, 6, -6.5f, hl, 7, -8.5f);
                    k.Quad(hole, P(-hl, 5, 0), P(hl, 5, 0), P(hl, 5, 7), P(-hl, 5, 7), Vector3.up);
                    foreach (float e in new[] { -hl, hl })
                    {
                        var n = Vector3.right * Mathf.Sign(e);
                        k.Quad(pipe, P(e, 7, 0), P(e, 7, 8), P(e, 2, 8), P(e, 2, 0), n); k.Quad(pipe, P(e, 2, 0), P(e, 2, 8), P(e, 0, 6), P(e, 0, 0), n);
                    }
                    for (float x = -hl + 16; x <= hl - 16 + 0.1f; x += 32) if (Mathf.Abs(x - gx) > 5) k.Box(band, x - 1.5f, -0.5f, 0, x + 1.5f, 5.5f, -8.4f, BoxFaces.Front | BoxFaces.Left | BoxFaces.Right | BoxFaces.Bottom);
                    k.PrismY(pipe, gx, -4, 2.5f, -3, 0.5f, 8, false);
                    Vector3 q0 = P(gx, -1.5f, 5), q1 = P(gx, -9, -6), dir = (q1 - q0).normalized, up = Vector3.Cross(dir, Vector3.right).normalized * 2.2f, rt = Vector3.right * 2.2f;
                    foreach (var (u, v, n) in new[] { (up, rt, up), (up, rt, -up), (rt, up, rt), (rt, up, -rt) })
                    { var c = n.normalized * 2.2f; k.Quad(pipe, q0 + c - v, q0 + c + v, q1 + c + v, q1 + c - v, n); }
                    k.Quad(pipe, q0 + up - rt, q0 + up + rt, q0 - up + rt, q0 - up - rt, -dir);
                    break;
                }
                default: throw new System.ArgumentException("部品がない: " + key);
            }
            var mats = k.b.KeepUsed(k.Mats);
            string mpath = $"{MeshFolder}/{name}_Mesh.asset";
            if (AssetDatabase.LoadAssetAtPath<Object>(mpath) != null) AssetDatabase.DeleteAsset(mpath);
            var mesh = PixelAssetUtil.SaveMesh(k.b, mpath);
            var go = PixelAssetUtil.SavePrefab(ppath, mesh, mats);
            PartEdges(ppath, name);
            return AssetDatabase.LoadAssetAtPath<GameObject>(ppath);
        }

        /// <summary>部品の縁の線（D と同じ部分的な線）。</summary>
        static void PartEdges(string ppath, string name)
        {
            var root = PrefabUtility.LoadPrefabContents(ppath);
            try
            {
                var old = root.transform.Find("縁の線"); if (old != null) Object.DestroyImmediate(old.gameObject);
                var mf = root.GetComponent<MeshFilter>(); var mr = root.GetComponent<MeshRenderer>();
                var avgs = mr.sharedMaterials.Select(Sample4Shop.AvgColor).ToArray();
                var (mesh, mats) = LookTestP4Builder.EdgeLines(mf.sharedMesh, avgs, null, CornerC3.Variant, out int count, D, Sample4Shop.KeepPartial);
                string ep = $"{MeshFolder}/{name}_Edges.asset";
                if (AssetDatabase.LoadAssetAtPath<Object>(ep) != null) AssetDatabase.DeleteAsset(ep);
                if (mesh != null)
                {
                    AssetDatabase.CreateAsset(mesh, ep);
                    var child = new GameObject("縁の線"); child.transform.SetParent(root.transform, false);
                    child.AddComponent<MeshFilter>().sharedMesh = mesh;
                    var r = child.AddComponent<MeshRenderer>(); r.sharedMaterials = mats; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
                PrefabUtility.SaveAsPrefabAsset(root, ppath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        // ---- 取り付け ----

        /// <summary>取り付ける所1つ。壁の部品：wall・s（外から見た左の端からの位置）・y（部品の下の端の高さ）。屋上：x・z（建物の原点から）と yaw。</summary>
        public struct Place
        {
            public string key, variant, why;
            public WallSide wall; public float s, y;
            public bool roof; public float x, z, yaw;
            /// <summary>2026-12-17：壁の面から外へ離す長さ（マス）。地面に置く室外機と、鼻隠しの前の軒どいに使う。0 なら今まで通り。</summary>
            public float off;
        }

        struct WallF { public Vector3 origin, right, normal; public float length; public Vector3 P(float s, float y) => origin + right * s + Vector3.up * y; }

        static WallF Wall(CafeSpec s, WallSide side)
        {
            float hw = s.width * 0.5f, hd = s.depth * 0.5f;
            switch (side)
            {
                case WallSide.Front: return new WallF { origin = new Vector3(-hw, 0f, -hd), right = Vector3.right, normal = Vector3.back, length = s.width };
                case WallSide.Right: return new WallF { origin = new Vector3(hw, 0f, -hd), right = Vector3.forward, normal = Vector3.right, length = s.depth };
                case WallSide.Back: return new WallF { origin = new Vector3(hw, 0f, hd), right = Vector3.left, normal = Vector3.forward, length = s.width };
                default: return new WallF { origin = new Vector3(-hw, 0f, hd), right = Vector3.back, normal = Vector3.left, length = s.depth };
            }
        }

        /// <summary>雨水の部品の高さ（軒の帯の下の端、ドット）。</summary>
        public static int RainTop(CafeSpec s) => Mathf.RoundToInt((s.WallTop - s.corniceHeight) / D);

        /// <summary>
        /// 建物の Prefab に部品を取り付ける（子「部品_番号_名前」。前の部品は消す）。取り付けの前に、決まりで点検し、かかった所を返す（かかった部品も置く。点検の結果は報告に書く）。
        /// reuse（2026-12-17）：今ある部品の Prefab をそのまま使う（作り直さない。無い部品があれば止める。m は要らない）。
        /// </summary>
        public static string Attach(PMats m, CafeSpec spec, string buildingPrefab, List<Place> places, out int problems, bool reuse = false)
        {
            var log = new StringBuilder(); problems = 0;
            var root = PrefabUtility.LoadPrefabContents(buildingPrefab);
            try
            {
                for (int i = root.transform.childCount - 1; i >= 0; i--) { var ch = root.transform.GetChild(i); if (ch.name.StartsWith("部品_")) Object.DestroyImmediate(ch.gameObject); }
                var cache = new Dictionary<string, GameObject>();
                for (int i = 0; i < places.Count; i++)
                {
                    var p = places[i]; var def = Get(p.key);
                    string variant = p.key == "RainPipe" ? "H" + RainTop(spec) : (p.variant ?? "");
                    string ck = p.key + "_" + variant;
                    if (!cache.TryGetValue(ck, out var prefab)) cache[ck] = prefab = reuse ? Existing(p.key, variant) : Prefab(m, p.key, variant);
                    var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root.transform);
                    go.name = $"部品_{i:00}_{def.label.Split('（')[0]}";
                    if (p.roof)
                    {
                        go.transform.localPosition = new Vector3(p.x, spec.WallTop - spec.roofDrop, p.z);
                        go.transform.localRotation = Quaternion.Euler(0f, p.yaw, 0f);
                    }
                    else
                    {
                        var w = Wall(spec, p.wall);
                        float off = p.off + (def.mount == Mount.腰の帯 ? (spec.plinthHeight > 0f ? spec.plinthProjection : spec.foundationOutset) : 0f);
                        go.transform.localPosition = w.P(p.s, p.y) + w.normal * off;
                        go.transform.localRotation = Quaternion.LookRotation(-w.normal, Vector3.up);
                    }
                    foreach (var issue in Check(spec, def, p, variant)) { log.AppendLine($"  ×{go.name}：{issue}"); problems++; }
                    if (def.mount == Mount.軒先) // 2026-12-17 軒どい：水の出口の真下に、同じ面の①雨水があるか
                    {
                        float outlet = p.s + int.Parse(variant.Substring(variant.IndexOf('X') + 1)) * D;
                        if (!places.Any(q => q.key == "RainPipe" && q.wall == p.wall && Mathf.Abs(q.s - outlet) < 0.5f * D)) { log.AppendLine($"  ×{go.name}：水の出口の下に雨水がない"); problems++; }
                    }
                }
                PrefabUtility.SaveAsPrefabAsset(root, buildingPrefab);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            return $"部品 {places.Count}個（種類 {places.Select(p => p.key).Distinct().Count()}）、取り付けの点検で かかった所 {problems}件" + (problems > 0 ? "\n" + log : "");
        }

        /// <summary>今ある部品の Prefab（2026-12-17。2棟目からは作り直さずに使う）。</summary>
        static GameObject Existing(string key, string variant)
        {
            string path = $"{PrefabFolder}/Part_{key}{(string.IsNullOrEmpty(variant) ? "" : "_" + variant)}.prefab";
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (go == null) throw new System.InvalidOperationException("今ある部品の Prefab がない: " + path);
            return go;
        }

        /// <summary>取り付けの決まりの点検。壁の上の部品の範囲（s0〜s1、y0〜y1）と、開口部・日よけ・帯・角の柱・腰の帯・軒の帯の範囲を比べる。</summary>
        static IEnumerable<string> Check(CafeSpec s, Def def, Place p, string variant)
        {
            const float m = 2 * D;
            if (p.roof)
            {
                float hw = s.width * 0.5f - s.parapetThickness - 8 * D, hd = s.depth * 0.5f - s.parapetThickness - 8 * D;
                var ext = Quaternion.Euler(0f, p.yaw, 0f) * new Vector3(def.w * 0.5f * D, 0f, def.outDots * 0.5f * D);
                float ex = Mathf.Abs(ext.x), ez = Mathf.Abs(ext.z);
                if (Mathf.Abs(p.x) + ex > hw || Mathf.Abs(p.z) + ez > hd) yield return "屋上の立ち上がりの内側 8ドットより外";
                foreach (var b in s.roofBoxes)
                    if (Mathf.Abs(p.x - b.center.x) < ex + b.size.x * 0.5f + 8 * D && Mathf.Abs(p.z - b.center.y) < ez + b.size.z * 0.5f + 8 * D) yield return "屋上の箱から 8ドット以内";
                yield break;
            }
            if (def.mount == Mount.軒先) yield break; // 2026-12-17 軒どい：雨水との位置合わせは Attach で見る
            var w = Wall(s, p.wall);
            float half = def.w * 0.5f * D;
            float s0 = p.s - half, s1 = p.s + half, y0 = p.y, y1 = p.y + def.h * D;
            if (p.key == "RainPipe") { y0 = 0f; y1 = RainTop(s) * D; half = 10.5f * D; s0 = p.s - half; s1 = p.s + half; }
            if (p.key == "Meter") y1 = p.y + 44 * D;
            // 開口部（窓台の出・段も含める）
            foreach (var o in s.openings.Where(o => o.wall == p.wall))
            {
                var r = OpeningRect(s, o);
                float ra = r.s0 - s.sillExtension - m, rb = r.s1 + s.sillExtension + m, ry0 = r.y0 - s.sillThickness - m, ry1 = r.y1 + m;
                if (s1 > ra && s0 < rb && y1 > ry0 && y0 < ry1) yield return $"{o.floor + 1}階の{o.kind}にかかる";
            }
            // 壁の外周の帯
            if (s.pilasterWidth > 0f && (s0 < s.pilasterWidth + m || s1 > w.length - s.pilasterWidth - m)) yield return "角の柱にかかる";
            bool standoff = p.key == "RainPipe"; // 管は帯の前を通る（壁から 7ドット）
            float maxBand = Mathf.Max(s.beltProjection, Mathf.Max(s.plinthProjection, s.foundationOutset));
            if (standoff) { if (7 * D < maxBand - 1e-4f) yield return "管が帯・基礎の出より壁に近い"; }
            else if (def.mount == Mount.壁)
            {
                for (int f = 1; f < s.floors; f++)
                {
                    float by0 = s.foundationHeight + f * s.floorHeight - s.beltHeight * 0.5f, by1 = by0 + s.beltHeight;
                    if (s.beltHeight > 0f && y1 > by0 - m && y0 < by1 + m) yield return "階の境の帯にかかる";
                }
                if (y0 < s.foundationHeight + s.plinthHeight + m) yield return "腰の帯・基礎にかかる";
                if (y1 > s.WallTop - s.corniceHeight - m) yield return "軒の帯にかかる";
            }
            else if (def.mount == Mount.腰の帯)
            {
                float top = s.plinthHeight > 0f ? s.foundationHeight + s.plinthHeight : s.foundationHeight;
                float bottom = s.plinthHeight > 0f ? s.foundationHeight : 0f;
                if (y0 < bottom - 1e-4f || y1 > top + 1e-4f) yield return "腰の帯（基礎）の面からはみ出す";
            }
            // 日よけ
            foreach (var a in s.awnings.Where(a => a.wall == p.wall))
            {
                float ay1 = s.foundationHeight + s.awningTop + 3 * D, ay0 = ay1 - s.awningDrop - s.valanceHeight - 6 * D;
                if (s1 > a.start - m && s0 < a.end + m && y1 > ay0 && y0 < ay1) yield return "日よけにかかる";
            }
            // 壁の外（端から出る）
            if (s0 < 0f || s1 > w.length) yield return "壁の端から出る";
        }

        static (float s0, float s1, float y0, float y1) OpeningRectRaw(CafeSpec s, CafeOpening o)
        {
            float floorBase = s.foundationHeight + o.floor * s.floorHeight; Vector2 size; float y0;
            switch (o.kind)
            {
                case CafeOpeningKind.ShopWindow: size = s.shopWindowSize; y0 = floorBase + s.shopWindowSillHeight; break;
                case CafeOpeningKind.Door: size = s.doorSize; y0 = floorBase; break;
                case CafeOpeningKind.BalconyDoor: size = new Vector2(0.25f, 0.5f); y0 = floorBase; break;
                default: size = s.windowSize; y0 = floorBase + s.windowSillHeight; break;
            }
            return (o.center - size.x * 0.5f, o.center + size.x * 0.5f, y0, y0 + size.y);
        }

        struct R { public float s0, s1, y0, y1; }
        static R OpeningRect(CafeSpec s, CafeOpening o) { var t = OpeningRectRaw(s, o); return new R { s0 = t.s0, s1 = t.s1, y0 = t.y0, y1 = t.y1 }; }

        /// <summary>部品の三角形の数（縁の線を除く・含む）。</summary>
        public static (int body, int edges) Triangles(GameObject prefab)
        {
            int body = 0, edges = 0;
            foreach (var f in prefab.GetComponentsInChildren<MeshFilter>(true))
            {
                if (f.sharedMesh == null) continue; int t = f.sharedMesh.triangles.Length / 3;
                if (f.name == "縁の線") edges += t; else body += t;
            }
            return (body, edges);
        }
    }
}
