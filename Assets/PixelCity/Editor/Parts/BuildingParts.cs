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

        public enum Mount { 壁, 腰の帯, 地面と壁, 屋上 }

        /// <summary>部品の決まり。大きさはドット（幅・高さ・壁からの出）。y は取り付ける面の下の端の、地面からの高さの範囲（マス）。</summary>
        public sealed class Def
        {
            public string key, label, pictures, rule;
            public Mount mount;
            public int w, h, outDots;
            public float minY, maxY;
        }

        public static readonly Def[] All =
        {
            new Def { key = "RainPipe", label = "雨水（集水器・縦どい・金具・足元の排水の口）", pictures = "part_rainhead（集水器の正面、切り抜き）", mount = Mount.地面と壁, w = 16, h = 0, outDots = 16,
                rule = "軒の帯の下の端から地面まで（高さは建物ごと。同じ高さなら同じメッシュ）。角の柱の横（角から 柱の幅＋10ドット）。管は壁から 7〜11ドット離す（帯・腰の帯・基礎の出 6ドットまでをよける）。金具は 32ドットおき。足元に排水の口（コンクリート）。窓・扉の上を通さない" },
            new Def { key = "Vent", label = "壁の換気口（四角いフード／丸いガラリ）", pictures = "part_vent_square・part_vent_round", mount = Mount.壁, w = 16, h = 16, outDots = 5, minY = 0.5f, maxY = 1.6f,
                rule = "台所（四角いフード）と便所・浴室（丸）の位置。2階の天井の近く（床から 0.5マス上まで）。窓と窓の間。1面に 1つまで" },
            new Def { key = "Meter", label = "電気のメーターの箱（上へ配管）", pictures = "part_meter", mount = Mount.壁, w = 12, h = 20, outDots = 5, minY = 0.25f, maxY = 0.4f,
                rule = "裏か側面の、人の手の届く高さ（箱の中心が地面から 1.5m＝0.375マス前後）。道から見える正面には付けない。1棟に 1つ" },
            new Def { key = "Faucet", label = "外の水道（蛇口と、コンクリートの受け）", pictures = "（形と塗装だけ）", mount = Mount.地面と壁, w = 20, h = 31, outDots = 18,
                rule = "裏か側面の、勝手口・搬入口の近く。受けは基礎の外（基礎の出 6ドットの建物用。地面に置く）。1棟に 1つ" },
            new Def { key = "Lamp", label = "入口の上の灯り（壁の台・腕・灯具・小さな屋根）", pictures = "part_lamp（正面の枠とガラス）。ガラスは M_LampGlowD（街灯と同じ時刻に光る）", mount = Mount.壁, w = 16, h = 17, outDots = 16, minY = 0.55f, maxY = 0.75f,
                rule = "扉の上の中央（灯具の下の端が、扉の上の端より 4ドット上）。日よけ・ひさしの下になる入口には付けない（ひさしの下の灯りを使う）。入口ごとに 1つ" },
            new Def { key = "Mailbox", label = "郵便受け", pictures = "part_mailbox", mount = Mount.壁, w = 16, h = 20, outDots = 6, minY = 0.25f, maxY = 0.35f,
                rule = "入口の横（扉の脇の壁、扉から 4ドット以上離す）、下の端が地面から 0.25〜0.35マス。表の入口に 1つ" },
            new Def { key = "FoundationVent", label = "基礎の通気口", pictures = "part_fvent", mount = Mount.腰の帯, w = 20, h = 8, outDots = 1,
                rule = "腰の帯（または基礎）の面に貼る。窓の下か、窓と窓の間。1面に 1〜2つ、間を 0.75マス以上あける。入口・管の足元にかけない" },
            new Def { key = "RoofUnit", label = "屋上の設備の箱（室外機のような箱と、2本の台）", pictures = "part_unit_front（正面）・part_unit_side（左右）", mount = Mount.屋上, w = 48, h = 36, outDots = 32,
                rule = "屋上の床の上。立ち上がりの内側から 8ドット以上、ほかの屋上の箱から 8ドット以上離す。正面（送風口）は、屋上の広い方へ向ける" },
        };

        public static Def Get(string key) => All.First(d => d.key == key);

        // ---- 材質 ----
        sealed class Kit
        {
            public readonly PixelMeshBuilder b = new PixelMeshBuilder(8);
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
        }

        public sealed class PMats
        {
            public CornerC3.Mats c3;
            public Material gutter, concrete, concreteDark, dark, green, lightBox, ventGray, metal, brass, glow;
            public readonly Dictionary<string, Material> pic = new Dictionary<string, Material>();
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
            // 絵：（元の切り出し、色の数、切り抜きか）
            var pics = new (string name, int k, bool cutout)[]
            {
                ("vent_square", 8, false), ("vent_round", 8, true), ("meter", 9, false), ("mailbox", 8, false), ("fvent", 6, false),
                ("unit_front", 10, false), ("unit_side", 8, false), ("lamp", 8, false), ("rainhead", 7, true),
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
                    int top = int.Parse(variant.Substring(1)); // 「H188」＝軒の帯の下の端（ドット）
                    // 集水器：上の広い箱（16×7）と下のすぼまる箱（8×7）。正面に切り抜きの絵（16×16）
                    k.Box(m.gutter, -8, top - 7, 0, 8, top, -12, BoxFaces.All & ~BoxFaces.Back);
                    k.Box(m.gutter, -4, top - 14, -4, 4, top - 7, -12, BoxFaces.All & ~BoxFaces.Back & ~BoxFaces.Top);
                    k.Pic(m.pic["rainhead"], new Vector3(0, top - 8, -12.5f), new Vector3(16, 0, 0), new Vector3(0, 16, 0), F);
                    // 縦どい（4ドット角）：壁から 7〜11ドット
                    k.Box(m.gutter, -2, 2, -7, 2, top - 14, -11, BoxFaces.Sides);
                    // 金具（32ドットおき。壁から管の前まで、管を巻く帯）
                    for (int y = 24; y < top - 24; y += 32) k.Box(m.gutter, -3, y, 0, 3, y + 2, -11.5f, BoxFaces.All & ~BoxFaces.Back);
                    // 足元の排水の口（コンクリート）と、口の暗い所
                    k.Box(m.concrete, -6, 0, -6, 6, 2, -15, BoxFaces.All & ~BoxFaces.Bottom & ~BoxFaces.Back);
                    k.Paint(m.concreteDark, new Vector3(-3.5f, 2.05f, -12.5f), new Vector3(7, 0, 0), new Vector3(0, 0, 4), Vector3.up);
                    break;
                }
                case "Vent":
                    if (variant == "Round")
                    {
                        // 丸いガラリ：縁の筒（2ドット）と、正面の丸い絵（切り抜き）
                        k.TubeZ(m.ventGray, new Vector3(0, 8, 0), 7.5f, 0f, -2f);
                        k.Disc(m.pic["vent_round"], new Vector3(0, 8, -2f), 8f, F);
                    }
                    else
                    {
                        // 四角いフード：上と左右は塗装、正面に羽板の絵、下は暗い口
                        k.Box(m.ventGray, -8, 0, 0, 8, 16, -5, BoxFaces.Left | BoxFaces.Right | BoxFaces.Top);
                        k.Box(m.concreteDark, -8, 0, 0, 8, 16, -5, BoxFaces.Bottom);
                        k.Pic(m.pic["vent_square"], new Vector3(0, 8, -5), new Vector3(16, 0, 0), new Vector3(0, 16, 0), F);
                    }
                    break;
                case "Meter":
                    k.Box(m.lightBox, -6, 0, 0, 6, 20, -5, BoxFaces.Left | BoxFaces.Right | BoxFaces.Top | BoxFaces.Bottom);
                    k.Pic(m.pic["meter"], new Vector3(0, 10, -5), new Vector3(12, 0, 0), new Vector3(0, 20, 0), F);
                    k.Box(m.metal, -1, 20, -1, 1, 44, -3, BoxFaces.Sides | BoxFaces.Top); // 上へ配管（2ドット角、24ドット）
                    break;
                case "Faucet":
                    k.Box(m.metal, -1.5f, 12, 0, 1.5f, 28, -3, BoxFaces.All & ~BoxFaces.Back); // 壁を立ち上がる管
                    k.Box(m.brass, -2, 25, -3, 2, 29, -9); // 蛇口
                    k.Box(m.brass, -1, 21, -7, 1, 25, -9, BoxFaces.Sides | BoxFaces.Bottom); // 吐水口
                    k.Box(m.dark, -3.5f, 29, -5, 3.5f, 30.5f, -7); // ハンドル
                    k.Box(m.concrete, -10, 0, -6, 10, 10, -18, BoxFaces.All & ~BoxFaces.Bottom & ~BoxFaces.Back); // 受け
                    k.Paint(m.concreteDark, new Vector3(-8, 10.05f, -8), new Vector3(16, 0, 0), new Vector3(0, 0, -8), Vector3.up); // 受けの中（暗い）
                    break;
                case "Lamp":
                    k.Box(m.dark, -4, 0, 0, 4, 10, -1.5f, BoxFaces.All & ~BoxFaces.Back); // 壁の台
                    k.Box(m.dark, -1, 4, -1.5f, 1, 6, -4, BoxFaces.Sides | BoxFaces.Top | BoxFaces.Bottom); // 腕
                    k.Box(m.dark, -6, -3, -4, 6, 13, -14, BoxFaces.Left | BoxFaces.Right | BoxFaces.Back | BoxFaces.Bottom); // 灯具（横と下は暗い金属）
                    k.Pic(m.pic["lamp"], new Vector3(0, 5, -14), new Vector3(12, 0, 0), new Vector3(0, 16, 0), F); // 正面の枠とガラス
                    k.Box(m.dark, -7.5f, 13, -2.5f, 7.5f, 15, -15.5f); // 屋根
                    k.Box(m.dark, -4, 15, -5, 4, 16.5f, -13, BoxFaces.All & ~BoxFaces.Bottom); // 屋根の上の段
                    if (m.glow != null) k.Paint(m.glow, new Vector3(-4, -0.5f, -14.3f), new Vector3(8, 0, 0), new Vector3(0, 11, 0), F); // ガラス（街灯と同じ時刻に光る）
                    break;
                case "Mailbox":
                    k.Box(m.green, -8, 0, 0, 8, 20, -6, BoxFaces.Left | BoxFaces.Right | BoxFaces.Top | BoxFaces.Bottom);
                    k.Pic(m.pic["mailbox"], new Vector3(0, 10, -6), new Vector3(16, 0, 0), new Vector3(0, 20, 0), F);
                    break;
                case "FoundationVent":
                    k.Pic(m.pic["fvent"], new Vector3(0, 4, -0.5f), new Vector3(20, 0, 0), new Vector3(0, 8, 0), F);
                    break;
                case "RoofUnit":
                    k.Box(m.dark, -22, 0, -12, 22, 4, -8); k.Box(m.dark, -22, 0, 8, 22, 4, 12); // 2本の台
                    k.Box(m.lightBox, -24, 4, -16, 24, 36, 16, BoxFaces.Top | BoxFaces.Back | BoxFaces.Bottom);
                    k.Pic(m.pic["unit_front"], new Vector3(0, 20, -16), new Vector3(48, 0, 0), new Vector3(0, 32, 0), F);
                    k.Pic(m.pic["unit_side"], new Vector3(-24, 20, 0), new Vector3(0, 0, -32), new Vector3(0, 32, 0), Vector3.left);
                    k.Pic(m.pic["unit_side"], new Vector3(24, 20, 0), new Vector3(0, 0, 32), new Vector3(0, 32, 0), Vector3.right);
                    break;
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
        /// </summary>
        public static string Attach(PMats m, CafeSpec spec, string buildingPrefab, List<Place> places, out int problems)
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
                    if (!cache.TryGetValue(ck, out var prefab)) cache[ck] = prefab = Prefab(m, p.key, variant);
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
                        float off = def.mount == Mount.腰の帯 ? (spec.plinthHeight > 0f ? spec.plinthProjection : spec.foundationOutset) : 0f;
                        go.transform.localPosition = w.P(p.s, p.y) + w.normal * off;
                        go.transform.localRotation = Quaternion.LookRotation(-w.normal, Vector3.up);
                    }
                    foreach (var issue in Check(spec, def, p, variant)) { log.AppendLine($"  ×{go.name}：{issue}"); problems++; }
                }
                PrefabUtility.SaveAsPrefabAsset(root, buildingPrefab);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            return $"部品 {places.Count}個（種類 {places.Select(p => p.key).Distinct().Count()}）、取り付けの点検で かかった所 {problems}件" + (problems > 0 ? "\n" + log : "");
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
            var w = Wall(s, p.wall);
            float half = def.w * 0.5f * D;
            float s0 = p.s - half, s1 = p.s + half, y0 = p.y, y1 = p.y + def.h * D;
            if (p.key == "RainPipe") { y0 = 0f; y1 = RainTop(s) * D; half = 8 * D; s0 = p.s - half; s1 = p.s + half; }
            if (p.key == "Lamp") y0 = p.y - 3 * D;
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
