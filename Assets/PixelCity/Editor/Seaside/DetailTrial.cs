using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PixelCity.Behavior;
using PixelCity.LookTest;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-23（指示：Phase 2 人の目線での描き込みの試し → 描き込み その2）：人の目線で見る面の描き込み。本人の決定で、住宅 W08（House03_Kit）と人の橋は PB（絵の描き込み ＋ 形の細部）。
    /// - 住宅：House03_Kit の面ごとに UV と材質を替え、細部（窓と扉の上の水切り・窓台の受け・帯の上の水切り・角の板の足・軒の裏の垂木）を足した Prefab（House03_Kit_PB）を作る。置くのは、ほかの決まった作りの建物と同じ（SeasideKitBlock.Block）。
    /// - 橋：橋の処理が作った形（FootBridge_Mesh）から PB の形を作り、シーンの橋に入れる（BridgeInChain。SeasideKitBlock.PlaceInChain が呼ぶ）。
    /// - 東口の門：版 4つ（今の門 C2 の PB → G1 → G2 → G3）を、キー「,」で切り替える（GateInChain。同じく PlaceInChain が呼ぶ。門 C2 がないときは、何もしない）。前の門の形（C2 の P0）は、点検の物差しに残し、描かない。
    /// - 金物・鉄の絵に、さび・塗りのはがれ・茶色のしみは、描かない。
    /// 絵は Pipeline/detail_trial/make_textures.py・make_textures2.py（原案は Codex）、門の形は Pipeline/blender/east_gate/east_gate_c2_detail.py（PB）・east_gate_g.py（G1〜G3）。
    /// メニュー「PixelCity > 海辺の町（段2） > 描き込み：橋の PB と東口の門の版を置く（12-23。今の SeasideTown に）」。
    /// </summary>
    public static class DetailTrial
    {
        public const string RootName = "東口の門の版（今の門・G1・G2・G3。キー ,）", HousePB = "House03_Kit_PB", HouseLabel = "西岸の住宅 W08", HouseKit = "House03_Kit", BridgeName = "人だけが渡る橋（噴水広場の東）";
        public const string TexSub = "DetailTrial", MatFolder = PixelAssetUtil.MaterialFolder + "/DetailTrial", ModelDir = PixelAssetUtil.ModelFolder + "/DetailTrial";
        const float Dot = 1f / PixelAssetUtil.DotsPerUnit;
        /// <summary>帯の置き場所（make_textures.py の layout と同じ。幅 → 下の行。H 横の部材、V 縦の部材）。</summary>
        static readonly int[] Wid = { 2, 3, 4, 6, 8, 10, 12, 16 }, RowH = { 0, 2, 5, 9, 15, 23, 33, 45 }, RowV = { 64, 66, 69, 73, 79, 87, 97, 109 };

        [MenuItem("PixelCity/海辺の町（段2）/描き込み：橋の PB と東口の門の版を置く（12-23。今の SeasideTown に）")] static void M() => Debug.Log("[PixelCity] " + Apply());

        // ================= 材質 =================
        static Texture2D Tex(string n) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{PixelAssetUtil.TextureFolder}/{TexSub}/{n}.png") ?? throw new InvalidOperationException("絵がない: " + n);
        static Material Load(string n, string sub = "") => AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/{sub}{n}.mat");
        static void Folder(string f) { if (AssetDatabase.IsValidFolder(f)) return; Folder(Path.GetDirectoryName(f).Replace('\\', '/')); AssetDatabase.CreateFolder(Path.GetDirectoryName(f).Replace('\\', '/'), Path.GetFileName(f)); }
        /// <summary>like の写しに、絵と色を入れた材質（あれば、中身を入れ直す）。</summary>
        static Material Mat(string name, Material like, Texture2D tex, Color? color = null)
        {
            Folder(MatFolder); string p = $"{MatFolder}/{name}.mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(p); bool isNew = m == null;
            if (isNew) m = new Material(like); else m.CopyPropertiesFromMaterial(like); m.name = name; var c = color ?? Color.white;
            m.SetTexture("_BaseMap", tex); m.SetTexture("_MainTex", tex); m.SetColor("_BaseColor", c); m.SetColor("_Color", c); UnityEditor.BaseShaderGUI.SetupMaterialBlendMode(m);
            if (isNew) AssetDatabase.CreateAsset(m, p); else EditorUtility.SetDirty(m); return m;
        }
        /// <summary>灰色の帯の絵の、いちばん多い段（0.90）が、元の 1色になるように掛ける色。</summary>
        static Color Tint(Color c) { float k = Mathf.GammaToLinearSpace(0.90f); var l = c.linear; return new Color(Mathf.Min(1, l.r / k), Mathf.Min(1, l.g / k), Mathf.Min(1, l.b / k), 1f).gamma; }

        // ================= UV の貼り替え =================
        enum Kind { Keep, Tile, Strip }
        /// <summary>1つの材質の替え方。Tile：UV に scale を掛ける。Strip：面ごとに幅に合う帯（wide は、幅 18ドットを超える面に貼る、くり返しの板の絵）。along：0 なら位置から、0 より大きいなら、元の UV の縦に掛けて長さの向きにする（反った橋の手すり）。</summary>
        sealed class Rule { public Kind kind; public Material mat, wide; public Vector2 scale = Vector2.one; public float along; }

        static Mesh Remap(Mesh src, Material[] mats, Func<Material, Rule> rule, out Material[] outMats)
        {
            var v = src.vertices; var n = src.normals; var uv = src.uv; if (uv.Length == 0) uv = new Vector2[v.Length];
            var ov = new List<Vector3>(); var on = new List<Vector3>(); var ou = new List<Vector2>(); var om = new List<Material>(); var ot = new List<List<int>>();
            int Sub(Material m) { int k = om.IndexOf(m); if (k < 0) { k = om.Count; om.Add(m); ot.Add(new List<int>()); } return k; }
            for (int s = 0; s < src.subMeshCount; s++)
            {
                var r = rule(mats[s]) ?? new Rule { mat = mats[s] }; var t = src.GetTriangles(s); var map = new Dictionary<int, int>();
                if (r.kind != Kind.Strip) { var o = ot[Sub(r.mat)]; foreach (int i in t) { if (!map.TryGetValue(i, out int j)) { map[i] = j = ov.Count; ov.Add(v[i]); on.Add(n[i]); ou.Add(r.kind == Kind.Tile ? Vector2.Scale(uv[i], r.scale) : uv[i]); } o.Add(j); } continue; }
                for (int i = 0; i < t.Length;)
                {
                    bool quad = i + 5 < t.Length && Vector3.Dot(n[t[i]], n[t[i + 3]]) > 0.9995f && Enumerable.Range(3, 3).Count(a => Enumerable.Range(0, 3).Any(b => (v[t[i + a]] - v[t[i + b]]).sqrMagnitude < 1e-10f)) == 2; int cnt = quad ? 6 : 3;
                    var id = Enumerable.Range(i, cnt).Select(k => t[k]).ToArray(); i += cnt; var nn = n[id[0]].normalized; var c = id.Aggregate(Vector3.zero, (a, k) => a + v[k]) / cnt;
                    // いちばん長い辺の向き（四角の対角線は除く：外の辺だけを見る）
                    var d = Vector3.right; float best = -1; for (int q = 0; q < cnt; q += 3) for (int e = 0; e < 3; e++) { int a = id[q + e], b = id[q + (e + 1) % 3]; if (quad && Shared(id, q, a, b, v)) continue; float l = (v[b] - v[a]).magnitude; if (l > best + 1e-5f) { best = l; d = (v[b] - v[a]) / l; } }
                    bool vert = Mathf.Abs(d.y) > 0.7f, level = Mathf.Abs(nn.y) > 0.7f; if ((vert ? d.y : Mathf.Abs(d.x) > Mathf.Abs(d.z) ? d.x : d.z) < 0) d = -d;
                    var w = Vector3.Cross(nn, d).normalized; if (Mathf.Abs(w.y) > 1e-3f ? w.y < 0 : w.x + w.z < 0) w = -w;
                    float w0 = id.Min(k => Vector3.Dot(v[k], w)), w1 = id.Max(k => Vector3.Dot(v[k], w)), dots = (w1 - w0) / Dot; int h = Mathf.Abs(Mathf.RoundToInt(w0 * 37f) * 31 + Mathf.RoundToInt(nn.x * 2 + nn.z * 5) * 17 + (vert ? Mathf.RoundToInt(c.x * 9) * 13 + Mathf.RoundToInt(c.z * 9) * 7 : 0)) % 128;
                    bool wide = dots > 18f && r.wide != null; int si = Enumerable.Range(0, Wid.Length).OrderBy(k => Mathf.Abs(Wid[k] - dots)).First(); float row = (vert || level ? RowV : RowH)[si]; var tr = ot[Sub(wide ? r.wide : r.mat)]; var seen = new Dictionary<int, int>();
                    foreach (int k in id)
                    {
                        if (!seen.TryGetValue(k, out int j))
                        {
                            seen[k] = j = ov.Count; ov.Add(v[k]); on.Add(n[k]); float u = (r.along > 0 ? uv[k].y * r.along : Vector3.Dot(v[k], d)) + h / 128f, q = Vector3.Dot(v[k], w);
                            ou.Add(wide ? new Vector2(u, q * 2f) : new Vector2(u, (row + 0.02f + (q - w0) / Mathf.Max(1e-6f, w1 - w0) * (Wid[si] - 0.04f)) / 128f));
                        }
                        tr.Add(j);
                    }
                }
            }
            var m = new Mesh { indexFormat = ov.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 }; m.SetVertices(ov); m.SetNormals(on); m.SetUVs(0, ou); m.subMeshCount = om.Count; for (int s = 0; s < om.Count; s++) m.SetTriangles(ot[s], s); m.RecalculateBounds();
            if (om.Any(x => x.IsKeywordEnabled("_NORMALMAP"))) m.RecalculateTangents(); outMats = om.ToArray(); return m;
        }
        /// <summary>四角（三角形 2つ）の、共有する辺（対角線）か。</summary>
        static bool Shared(int[] id, int q, int a, int b, Vector3[] v) { bool Has(int p) => Enumerable.Range(3 - q, 3).Any(k => (v[id[k]] - v[p]).sqrMagnitude < 1e-10f); return Has(a) && Has(b); }

        static Mesh Save(Mesh made, string file)
        {
            Folder(ModelDir); string p = $"{ModelDir}/{file}.asset"; made.name = file; var old = AssetDatabase.LoadAssetAtPath<Mesh>(p); if (old == null) { AssetDatabase.CreateAsset(made, p); return made; }
            old.Clear(); old.indexFormat = made.indexFormat; old.SetVertices(made.vertices); old.SetNormals(made.normals); if (made.tangents.Length > 0) old.SetTangents(made.tangents); old.SetUVs(0, made.uv); old.subMeshCount = made.subMeshCount; for (int s = 0; s < made.subMeshCount; s++) old.SetTriangles(made.GetTriangles(s), s);
            old.RecalculateBounds(); old.UploadMeshData(false); EditorUtility.SetDirty(old); Object.DestroyImmediate(made); return old;
        }

        // ================= 住宅 =================
        static readonly uint[] MetalFlats = { 0x7A8086, 0xA0A6AC, 0x4C5257, 0x8E8C86, 0xC4C0B4, 0x8C9092, 0xD2C9B0, 0xB4AC96, 0xA6A29A, 0xB4B8BA, 0xB0B4B6 }, WoodFlats = { 0xE0CEAE, 0xE5DBC4 };
        static Func<Material, Rule> HouseRule()
        {
            var made = new Dictionary<Material, Rule>();
            Rule Make(Material m)
            {
                string hex = m.name.StartsWith("M_Part_Flat_") ? m.name.Substring(12) : null; uint c = hex != null ? Convert.ToUInt32(hex, 16) : 0;
                Rule K(string n, string tex) => new Rule { mat = Mat(n, m, Tex(tex)) };
                Rule S(string k) => new Rule { kind = Kind.Strip, mat = Mat($"M_PBT_{k}_{hex}", m, Tex($"pbt_strip_{k.ToLowerInvariant()}"), Tint(m.GetColor("_BaseColor"))), wide = Mat($"M_PBT_{k}Planks_{hex}", m, Tex($"pbt_planks_{k.ToLowerInvariant()}"), Tint(m.GetColor("_BaseColor"))) };
                return m.name switch
                {
                    "M_S4E_HouseWall" => K("M_PBT_HouseWall", "pbt_house_wall"), "M_S4E_HouseRoof" => K("M_PBT_HouseRoof", "pbt_house_roof"), "M_S4E_HouseDoor" => K("M_PBT_HouseDoor", "door_pbt_house"), "M_S4E_CafeFrame_Window" => K("M_PBT_HouseFrame", "window_pbt_frame"),
                    _ => WoodFlats.Contains(c) ? S("Wood") : MetalFlats.Contains(c) ? S("Metal") : null,
                };
            }
            return m => { if (!made.TryGetValue(m, out var r)) made[m] = r = Make(m); return r; };
        }

        /// <summary>PB の住宅の Prefab（まとめる前と、まとめた版）を作る。</summary>
        public static string House()
        {
            string name = HousePB; var go = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(BuildingKit.PrefabPath(HouseKit))); go.name = name; go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity); var rule = HouseRule(); int extra;
            try
            {
                extra = HouseDetail(go);
                int k = 0; foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (r.name == "縁の線") continue; var f = r.GetComponent<MeshFilter>(); if (f.sharedMesh == null || r.sharedMaterials.All(m => rule(m) == null)) continue;
                    var m2 = Remap(f.sharedMesh, r.sharedMaterials, rule, out var ms); f.sharedMesh = Save(m2, $"{name}_{k++:00}"); r.sharedMaterials = ms;
                }
                PrefabUtility.SaveAsPrefabAsset(go, BuildingKit.PrefabPath(name));
            }
            finally { Object.DestroyImmediate(go); }
            return $"住宅 PB：足した三角形 {extra}、" + BuildingMerge.Build(name);
        }

        /// <summary>PB の住宅の細部（縁材と同じ 1色の材質で作り、あとの貼り替えで帯が付く）。寸法は、建物の寸法（BuildingShell）から取る。</summary>
        static int HouseDetail(GameObject go)
        {
            var def = KitTownHouses.Def(HouseKit); var pm = new BuildingParts.PMats { c3 = CornerC3.Materials() }; var b = new PixelMeshBuilder(2); const int Trim = 0, Brass = 1;
            try
            {
                foreach (var s in def.shell.Boxes)
                {
                    foreach (WallSide side in Enum.GetValues(typeof(WallSide)))
                    {
                        if (s.wing && side == WallSide.Left) continue; var w = s.Wall(side); var back = BoxFaces.All & ~PixelMeshBuilder.FaceFor(-w.normal);
                        foreach (var o in s.On(side))
                        {
                            float e = s.sillE, top = o.y1 + 5.5f * Dot; bool hit = s.beltH > 0f && Enumerable.Range(1, Mathf.Max(0, s.floors - 1)).Any(f => top > s.FloorY(f) - s.beltH * 0.5f && o.y1 < s.FloorY(f) + s.beltH * 0.5f) || !s.IsGableWall(side) && top > s.wallTop - 6 * Dot;
                            if (!hit) { WallKit.Box(b, Trim, w.P(o.s0 - e, o.y1), w.P(o.s1 + e, o.y1 + 4 * Dot, 2 * Dot), back); WallKit.Box(b, Trim, w.P(o.s0 - e - 2 * Dot, o.y1 + 4 * Dot), w.P(o.s1 + e + 2 * Dot, o.y1 + 5.5f * Dot, 4 * Dot), back); } // 上の額縁と水切り
                            if (o.kind == CafeOpeningKind.Window) foreach (float x in new[] { o.s0 + 1 * Dot, o.s1 - 4 * Dot }) WallKit.Box(b, Trim, w.P(x, o.y0 - s.sillT - 4 * Dot), w.P(x + 3 * Dot, o.y0 - s.sillT, s.sillP - 1 * Dot), back & ~BoxFaces.Top); // 窓台の受け
                            if (o.IsDoor) WallKit.Box(b, Brass, w.P(o.s1 - 5 * Dot, o.y0 + 29 * Dot, -s.doorRecess), w.P(o.s1 - 3 * Dot, o.y0 + 32 * Dot, -s.doorRecess + 2 * Dot), back); // 取っ手
                        }
                        if (s.beltH > 0f) for (int f = 1; f < s.floors; f++) { float y = s.FloorY(f) + s.beltH * 0.5f; WallKit.Band(s, side, y, y + 1.5f * Dot, s.beltP + 2 * Dot, Trim, b); } // 帯の上の水切り
                    }
                    // 角の板の足（1ドット太い）
                    float hw = s.width * 0.5f, hd = s.depth * 0.5f, pw = s.cornerW + Dot, pp = s.cornerP + Dot, y0 = s.foundationHeight + s.plinthH;
                    foreach (var (sx, sz) in new[] { (-1, -1), (1, -1), (1, 1), (-1, 1) }) { if (s.wing && sx < 0) continue; Vector3 a = new Vector3(sx < 0 ? -hw - pp : hw - pw, y0, sz < 0 ? -hd - pp : hd - pw), c = new Vector3(sx < 0 ? -hw + pw : hw + pp, y0 + 10 * Dot, sz < 0 ? -hd + pw : hd + pp); WallKit.Box(b, Trim, s.ToBody(a), s.ToBody(c), BoxFaces.Sides | BoxFaces.Top); }
                    // 軒の裏の垂木（幅 3・高さ 4、20ドットおき。壁から鼻隠しの裏まで）
                    var ru = def.rules; float pitch = s.roofRise / hd, ridge = s.wallTop + s.roofRise, z0 = hd, z1 = hd + (ru.eaveOut - ru.fasciaT) * Dot; b.SetTransform(s.BodyMatrix); var wing = s.wing ? null : def.shell.Boxes.FirstOrDefault(x => x.wing);
                    float from = s.wing ? ru.eaveOut * Dot - hw + 6 * Dot : -hw + 6 * Dot;
                    foreach (int sg in new[] { -1, 1 }) for (float x = from; x < hw - 3 * Dot; x += 20 * Dot)
                        {
                            if (wing != null && sg < 0 && Mathf.Abs(x - wing.at.x) < wing.depth * 0.5f + 6 * Dot) continue; float U(float z) => ridge - pitch * z; float xa = x - 1.5f * Dot, xb = x + 1.5f * Dot, h = 4 * Dot;
                            Vector3 P(float xx, float z, float dy) => new Vector3(xx, U(z) - dy, sg * z); var dn = new Vector3(0, -1, -sg * pitch).normalized;
                            b.AddQuadFacing(Trim, P(xa, z0, h), P(xa, z1, h), P(xb, z1, h), P(xb, z0, h), Vector2.zero, Vector2.up, Vector2.one, Vector2.right, dn);
                            foreach (var (xx, nx) in new[] { (xa, -1f), (xb, 1f) }) b.AddQuadFacing(Trim, P(xx, z0, h), P(xx, z1, h), P(xx, z1, 0), P(xx, z0, 0), Vector2.zero, Vector2.up, Vector2.one, Vector2.right, new Vector3(nx, 0, 0));
                        }
                    b.SetTransform(null);
                }
            }
            finally { b.SetTransform(null); def.Dispose(); }
            var mats = b.KeepUsed(new[] { pm.Flat(0xE0CEAE), pm.Flat(0xA2752E) }); var m = new Mesh(); b.WriteTo(m); var c2 = new GameObject("細部（PB）") { layer = go.layer }; c2.transform.SetParent(go.transform, false); c2.AddComponent<MeshFilter>().sharedMesh = Save(m, HouseKit + "_PB_Detail"); c2.AddComponent<MeshRenderer>().sharedMaterials = mats;
            return c2.GetComponent<MeshFilter>().sharedMesh.triangles.Length / 3;
        }

        // ================= 東口の門 =================
        /// <summary>門の版：名前（ファイルの頭）、石の形が別の OBJ か、灯りのガラスがあるか、画面の表示。</summary>
        public static readonly (string key, string stem, string label)[] GateVers =
        {
            ("PB", "EastGateC2PB", "今の門（石の台座・鉄の柱・骨組みの梁）"), ("G1", "EastGateG1", "G1 石の門柱と、箱形の梁"), ("G2", "EastGateG2", "G2 レンガの門柱と、鉄のアーチ"), ("G3", "EastGateG3", "G3 えんじと象牙色の板で包んだ門"),
        };
        static string GateDir => $"{ModelDir}/EastGate";
        static bool HasProto(string file) => File.Exists($"{GateDir}/{file}.obj");
        static Mesh Proto(string file)
        {
            string op = $"{GateDir}/{file}.obj"; var mi = (ModelImporter)AssetImporter.GetAtPath(op) ?? throw new InvalidOperationException("形がない: " + op);
            if (!mi.isReadable || mi.importNormals != ModelImporterNormals.Import || Mathf.Abs(mi.globalScale - 0.25f) > 1e-6f || mi.materialImportMode != ModelImporterMaterialImportMode.None)
            { mi.globalScale = 0.25f; mi.useFileScale = true; mi.importNormals = ModelImporterNormals.Import; mi.importAnimation = mi.importCameras = mi.importLights = mi.importBlendShapes = false; mi.isReadable = true; mi.optimizeMeshPolygons = mi.optimizeMeshVertices = false; mi.meshCompression = ModelImporterMeshCompression.Off; mi.materialImportMode = ModelImporterMaterialImportMode.None; mi.SaveAndReimport(); }
            return AssetDatabase.LoadAllAssetsAtPath(op).OfType<Mesh>().First();
        }
        /// <summary>門の版を 1つ置く。足の高さは、前の門の形（頂点）から読む：門の芯・ポール・車止めの、いちばん低い点。</summary>
        static GameObject Gate((string key, string stem, string label) ver, Transform parent, MeshFilter p0, List<string> log)
        {
            string tn = ver.stem + "_Atlas"; var ti = (TextureImporter)AssetImporter.GetAtPath($"{PixelAssetUtil.TextureFolder}/{TexSub}/{tn}.png") ?? throw new InvalidOperationException("絵がない: " + tn);
            if (ti.wrapMode != TextureWrapMode.Clamp || ti.alphaSource != TextureImporterAlphaSource.None) { ti.wrapMode = TextureWrapMode.Clamp; ti.alphaSource = TextureImporterAlphaSource.None; ti.SaveAndReimport(); }
            var tex = Tex(tn); if (PixelDensitySettings.Load().DotsPerUnitFor(tex) != 256) { PixelDensitySettings.Set(tex, 256); AssetDatabase.SaveAssetIfDirty(PixelDensitySettings.Load()); }
            var vs = p0.sharedMesh.vertices.Select(p0.transform.TransformPoint).ToArray(); double gx = Dan2EastSide.G4X, gz = SeasideCompact.EastGateZM;
            Matrix4x4 At(double x, double z, float r) { var q = Dan2NorthLink.W(x, 0, z); float y = vs.Where(p => new Vector2(p.x - q.x, p.z - q.z).magnitude < r).Min(p => p.y); return Matrix4x4.Translate(new Vector3(q.x, y, q.z)); }
            var mid = Dan2NorthLink.W(gx, 0, gz); float by = vs.Where(p => Mathf.Abs(p.x - mid.x) < 0.1f && Mathf.Abs(p.z - mid.z) < 0.9f).Min(p => p.y); var core = Matrix4x4.Translate(new Vector3(mid.x, by, mid.z));
            var list = new List<CombineInstance>(); void Add(string n, Matrix4x4 m) => list.Add(new CombineInstance { mesh = Proto($"{ver.stem}_{n}"), transform = m });
            Add("Frame", core); if (HasProto(ver.stem + "_Stone")) Add("Stone", core); Add("Pole", At(Dan2EastSide.Gate2PoleX, gz + Dan2EastSide.Gate2PoleZ, 0.04f)); foreach (var z in Dan2EastSide.BollardZ) Add("Bollard", At(Dan2EastSide.Gate2BollardX, gz + z, 0.03f));
            var mesh = new Mesh(); mesh.CombineMeshes(list.ToArray(), true, true); var mats = new List<Material> { Mat($"M_PBT_EastGate{ver.key}", Load("M_Sea2_EastGate2Kit"), tex) }; var g = Child(parent, "東口の門 " + ver.label);
            if (HasProto(ver.stem + "_Glass"))
            { // 灯りのガラスは、街灯と同じ光る材質（夜に点く）。その前に、玄関の灯りと同じ丸い光の板（本物の光源は足さない）
                var glass = new Mesh(); glass.CombineMeshes(new[] { new CombineInstance { mesh = Proto(ver.stem + "_Glass"), transform = core } }, true, true); mats.Add(AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/M_LampGlowD.mat"));
                var two = new Mesh(); two.CombineMeshes(new[] { new CombineInstance { mesh = mesh }, new CombineInstance { mesh = glass } }, false, false); mesh = two; Halos(g.transform, glass, mid, log);
            }
            g.AddComponent<MeshFilter>().sharedMesh = Save(mesh, ver.stem + "_Mesh"); g.AddComponent<MeshRenderer>().sharedMaterials = mats.ToArray();
            log.Add($"門 {ver.key}：三角形 {g.GetComponent<MeshFilter>().sharedMesh.triangles.Length / 3}（前の C2 {p0.sharedMesh.triangles.Length / 3}）"); return g;
        }
        const string GateHalo = "門の灯り";
        static void Halos(Transform parent, Mesh glass, Vector3 mid, List<string> log)
        {
            var glows = Object.FindFirstObjectByType<PropGlows>(FindObjectsInactive.Include); var m = AssetDatabase.LoadAssetAtPath<Material>("Assets/PixelCity/Materials/LookTest/M_PropGlowRound_C3.mat"); if (glows == null || m == null) { log.Add("門の灯り：光の板の材質がない"); return; }
            glows.items.RemoveAll(i => i.halo == null || i.kind == GateHalo); var vs = glass.vertices; int n = 0;
            foreach (var c in vs.GroupBy(v => (v.x > vs.Average(q => q.x), v.z > mid.z)))
            {
                var b = new Bounds(c.First(), Vector3.zero); foreach (var v in c) b.Encapsulate(v); var f = c.Key.Item1 ? Vector3.right : Vector3.left; var h = Child(parent, $"{GateHalo} {++n}"); h.transform.position = b.center + f * (b.extents.x + 0.02f); h.transform.localScale = Vector3.one * 0.30f;
                h.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx"); var r = h.AddComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off;
                r.enabled = false; glows.items.Add(new PropGlows.Item { kind = GateHalo, halo = r, color = PropGlowsC3.WarmCol * 0.6f, faceCamera = true, faceNormal = f });
            }
            EditorUtility.SetDirty(glows); log.Add($"門の灯り {n}");
        }

        // ================= 人の橋 =================
        /// <summary>人の橋に、PB の形と材質を入れる。元の形は、橋の処理（SeasideBridges）が保存した FootBridge_Mesh（書き換えない）。もう一度呼んでも、同じ結果になる。</summary>
        public static string BridgeInChain(UnityEngine.SceneManagement.Scene scene)
        {
            var t = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).FirstOrDefault(x => x.name == BridgeName); var src = AssetDatabase.LoadAssetAtPath<Mesh>($"{SeasideBuilder.Folder}/FootBridge_Mesh.asset"); if (t == null || src == null) return "人の橋がない";
            var p0Mats = new[] { "M_Seaside1b_BridgeWoodDeck", "M_Seaside1b_BridgeWoodRail", "M_Seaside1b_BridgeStone" }.Select(n => Load(n)).ToArray(); var pr = t.GetComponent<MeshRenderer>();
            // 元の材質の並び：いま PB の材質が入っているときは、前に作った形の並びから戻せないので、橋の処理と同じ順（使った順＝板・欄干・石）で読む
            var srcMats = pr.sharedMaterials.All(p0Mats.Contains) ? pr.sharedMaterials : p0Mats; if (srcMats.Length != src.subMeshCount) throw new InvalidOperationException("人の橋の材質の数が違う");
            Material deck = Mat("M_PBT_BridgeDeck", Load("M_Seaside1b_BridgeWoodDeck"), Tex("pbt_bridge_deck")), rail = Mat("M_PBT_BridgeRail", Load("M_Seaside1b_BridgeWoodRail"), Tex("pbt_bridge_rail")), stone = Mat("M_PBT_BridgeStone", Load("M_Seaside1b_BridgeStone"), Tex("pbt_bridge_stone"));
            var iron = Mat("M_PBT_BridgeIron", Load("M_Seaside1b_BridgeWoodRail"), Tex("pbt_strip_metal"), Tint(new Color32(0x4A, 0x46, 0x42, 255))); 
            Rule R(Material m) => m.name.EndsWith("WoodDeck") ? new Rule { kind = Kind.Tile, mat = deck, scale = Vector2.one * 0.25f } : m.name.EndsWith("WoodRail") ? new Rule { kind = Kind.Strip, mat = rail, along = 0.25f } : m.name.EndsWith("Stone") ? new Rule { kind = Kind.Tile, mat = stone, scale = Vector2.one * 0.25f } : null;
            var mesh = Remap(src, srcMats, R, out var mats); int baseTris = mesh.triangles.Length / 3;
            {
                var b = new PixelMeshBuilder(2); BridgeDetail(b); var dm = new Mesh(); b.WriteTo(dm); var dmats = new[] { srcMats.First(m => m.name.EndsWith("WoodRail")), iron }; dmats = b.KeepUsed(dmats); b.WriteTo(dm);
                var m2 = Remap(dm, dmats, m => new Rule { kind = Kind.Strip, mat = m == iron ? iron : rail }, out var ms2); var all = mats.Concat(ms2).Distinct().ToArray(); var parts = new List<CombineInstance>();
                foreach (var a in all) { var sub = new List<CombineInstance>(); for (int s = 0; s < mats.Length; s++) if (mats[s] == a) sub.Add(new CombineInstance { mesh = mesh, subMeshIndex = s }); for (int s = 0; s < ms2.Length; s++) if (ms2[s] == a) sub.Add(new CombineInstance { mesh = m2, subMeshIndex = s }); var q = new Mesh(); q.CombineMeshes(sub.ToArray(), true, false); parts.Add(new CombineInstance { mesh = q }); }
                var full = new Mesh(); full.CombineMeshes(parts.ToArray(), false, false); mesh = full; mats = all;
            }
            var pb = Save(mesh, "FootBridgePB_Mesh"); t.GetComponent<MeshFilter>().sharedMesh = pb; pr.sharedMaterials = mats; EditorUtility.SetDirty(pr); return $"人の橋 PB：三角形 {pb.triangles.Length / 3}（前 {baseTris}）";
        }
        /// <summary>PB の橋の細部：柱ごとに、上の手すりを巻く鉄の帯・中の手すりを留めるボルトの頭・足の金具・柱の頭の四角すい。床の両側に、低い地覆。柱の位置は、橋の処理（SeasideBridges1b.WoodenFoot）と同じ式。</summary>
        static void BridgeDetail(PixelMeshBuilder b)
        {
            SeasideBridges.Prepare(); var (C, D, L, hw) = SeasideBridges.FootBridge; var N = new Vector2(-D.y, D.x); Vector3 N3 = new Vector3(N.x, 0, N.y), D3 = new Vector3(D.x, 0, D.y);
            Vector3 P(float s, float off) { var q = C + D * s + N * off; return new Vector3(q.x, SeasideBridges.FootDeckY(s), q.y); }
            void Box(int sub, Vector3 c, float hd, float hn, float y0, float y1, bool top = true, bool bottom = true)
            {
                Vector3 A(float a, float n, float y) => c + D3 * a + N3 * n + Vector3.up * y;
                foreach (float sg in new[] { -1f, 1f }) { b.AddQuadFacing(sub, A(sg * hd, -hn, y0), A(sg * hd, -hn, y1), A(sg * hd, hn, y1), A(sg * hd, hn, y0), Vector2.zero, Vector2.up, Vector2.one, Vector2.right, D3 * sg); b.AddQuadFacing(sub, A(-hd, sg * hn, y0), A(-hd, sg * hn, y1), A(hd, sg * hn, y1), A(hd, sg * hn, y0), Vector2.zero, Vector2.up, Vector2.one, Vector2.right, N3 * sg); }
                if (top) b.AddQuadFacing(sub, A(-hd, -hn, y1), A(-hd, hn, y1), A(hd, hn, y1), A(hd, -hn, y1), Vector2.zero, Vector2.up, Vector2.one, Vector2.right, Vector3.up); if (bottom) b.AddQuadFacing(sub, A(-hd, -hn, y0), A(-hd, hn, y0), A(hd, hn, y0), A(hd, -hn, y0), Vector2.zero, Vector2.up, Vector2.one, Vector2.right, Vector3.down);
            }
            float rA = -L + 0.2f, rB = L - 0.2f; int n = Mathf.Max(2, Mathf.RoundToInt((rB - rA) / 0.6f));
            foreach (float sg in new[] { -1f, 1f })
            {
                float off = sg * (hw - 0.035f);
                for (int i = 0; i <= n; i++)
                {
                    var f = P(Mathf.Lerp(rA, rB, i / (float)n), off); Box(1, f, 0.0235f, 0.0235f, 0f, 0.030f, true, false); Box(1, f, 0.0235f, 0.0255f, 0.224f, 0.2655f, false); // 足の金具、上の手すりを巻く帯
                    Box(1, f - N3 * sg * 0.022f + Vector3.up * 0.12f, 0.0065f, 0.005f, -0.0065f, 0.0065f); // ボルトの頭（橋の内の側）
                    float t = 0.25f + 0.055f * 1.1f, r = 0.055f * 0.25f; var ap = f + Vector3.up * (t + 0.014f); var q = new[] { f + D3 * r + N3 * r, f - D3 * r + N3 * r, f - D3 * r - N3 * r, f + D3 * r - N3 * r }; for (int k = 0; k < 4; k++) { Vector3 a = q[k] + Vector3.up * t, c = q[(k + 1) % 4] + Vector3.up * t, nn = Vector3.Cross(c - a, ap - a).normalized; if (nn.y < 0) { nn = -nn; } b.AddTriangle(0, a, ap, c, Vector2.zero, Vector2.up, Vector2.right, nn); }
                }
                const int Seg = 16; for (int i = 0; i < Seg; i++) // 地覆（幅 4・高さ 5ドット）：内の面と上の面
                {
                    float s0 = Mathf.Lerp(-L, L, i / (float)Seg), s1 = Mathf.Lerp(-L, L, (i + 1f) / Seg), oi = sg * (hw - 0.035f - 0.016f), oo = sg * (hw - 0.035f + 0.016f), h = 5 * Dot; Vector3 a = P(s0, oi), c = P(s1, oi), e = P(s1, oo), g = P(s0, oo), u = Vector3.up * h, dn = Vector3.up * 0.004f;
                    b.AddQuadFacing(0, a - dn, a + u, c + u, c - dn, Vector2.zero, Vector2.up, Vector2.one, Vector2.right, -N3 * sg); b.AddQuadFacing(0, g - dn, g + u, e + u, e - dn, Vector2.zero, Vector2.up, Vector2.one, Vector2.right, N3 * sg); b.AddQuadFacing(0, a + u, g + u, e + u, c + u, Vector2.zero, Vector2.up, Vector2.one, Vector2.right, Vector3.up);
                }
            }
        }

        // ================= 置く =================
        static GameObject Child(Transform parent, string n) { var g = new GameObject(n); g.transform.SetParent(parent, false); return g; }
        /// <summary>東口の門の版を置く（門 C2 がシーンにないときは、何もしない）。はじめは、今の門（PB）。</summary>
        public static string GateInChain(UnityEngine.SceneManagement.Scene scene)
        {
            foreach (var g in scene.GetRootGameObjects().Where(g => g.name == RootName || g.name.StartsWith("描き込みの試し")).ToList()) Object.DestroyImmediate(g);
            var c2 = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).FirstOrDefault(t => t.name == Dan2EastSide.GateC2.rootName); if (c2 == null) return "東口の門 C2 がないので、門の版は置かない";
            var p0 = c2.Cast<Transform>().First(t => t.name == Dan2EastSide.GateC2.meshName); var pr = p0.GetComponent<MeshRenderer>(); pr.forceRenderingOff = false; pr.enabled = false; EditorUtility.SetDirty(pr); // 点検の物差し（位置と足の高さ）に残し、描かない
            var root = new GameObject(RootName); UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, scene); var log = new List<string>();
            var kv = root.AddComponent<KeyVersions>(); kv.title = "東口の門"; kv.key = UnityEngine.InputSystem.Key.Comma; kv.keyLabel = ","; kv.labelRow = 198;
            kv.versions = GateVers.Select(v => new KeyVersions.Version { label = v.label, show = new[] { Gate(v, root.transform, p0.GetComponent<MeshFilter>(), log) } }).ToArray(); kv.Set(0); EditorUtility.SetDirty(kv); return string.Join("\n", log);
        }

        public static string Apply()
        {
            SeasideCompact.On = true; SeasidePlan.Prepare(); var scene = EditorSceneManager.GetActiveScene(); if (scene.path != SeasideBuilder.ScenePath) throw new InvalidOperationException("SeasideTown を開いてから: " + scene.path);
            string log = BridgeInChain(scene) + "\n" + GateInChain(scene); AssetDatabase.SaveAssets(); EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); return log;
        }

        // ================= 点検 =================
        /// <summary>海辺の町の点検に足す行：PB の住宅と橋が入っているか、門の版ごとの、通れる幅・梁の下の高さ・扉との重なり・地面との差・柵とのすき間。</summary>
        public static void Rows(UnityEngine.SceneManagement.Scene scene, List<(string name, int n, string note)> rows)
        {
            var all = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToList(); var br = all.FirstOrDefault(t => t.name == BridgeName); var bm = br != null ? br.GetComponent<MeshFilter>().sharedMesh : null;
            rows.Add(("描き込み：人の橋に PB の形が入っていない", bm != null && bm.name == "FootBridgePB_Mesh" ? 0 : 1, bm == null ? "なし" : bm.name));
            var root = scene.GetRootGameObjects().FirstOrDefault(g => g.name == RootName); if (root == null) { rows.Add(("描き込み：東口の門の版がない", 1, "")); return; }
            var kv = root.GetComponent<KeyVersions>(); double gx = Dan2EastSide.G4X, gz = SeasideCompact.EastGateZM; var p0 = all.First(t => t.name == Dan2EastSide.GateC2.meshName); var pv = p0.GetComponent<MeshFilter>().sharedMesh.vertices.Select(p0.TransformPoint).ToArray();
            int bad = kv.versions.Sum(v => v.show.Count(g => g == null)) + (kv.versions.Length == GateVers.Length ? 0 : 1) + (p0.GetComponent<MeshRenderer>().enabled ? 1 : 0); var note = new List<string>(); int fit = 0;
            double postFace = (SeasideCompact.GateOuterHalf + SeasideCompact.GateGap) * 4, doorX = gx - Dan2EastSide.Gate2DoorDx.Min() + 0.0201; var g0 = Dan2NorthLink.W(gx, 0, gz); float by = pv.Where(p => Mathf.Abs(p.x - g0.x) < 0.1f && Mathf.Abs(p.z - g0.z) < 0.9f).Min(p => p.y);
            foreach (var v in kv.versions) foreach (var g in v.show.Where(g => g != null))
                {
                    var mf = g.GetComponent<MeshFilter>(); var m = mf.sharedMesh; var w = m.vertices.Select(q => { var p = mf.transform.TransformPoint(q); var (x, z) = Dan2NorthLink.Mm(new Vector2(p.x, p.z)); return (x: x - gx, h: (p.y - by) * 4.0, z: Math.Abs(z - gz)); }).ToArray(); var near = w.Where(p => Math.Abs(p.x) < 0.665).ToList();
                    double clear = near.Where(p => p.h < 4.09).Min(p => p.z), under = 9; var tr = m.triangles; for (int i = 0; i < tr.Length; i += 3) { var a = w[tr[i]]; var b = w[tr[i + 1]]; var c = w[tr[i + 2]]; if (Math.Max(Math.Abs(a.x), Math.Max(Math.Abs(b.x), Math.Abs(c.x))) < 0.665 && Math.Min(a.z, Math.Min(b.z, c.z)) < 2.74) under = Math.Min(under, Math.Min(a.h, Math.Min(b.h, c.h))); }
                    double west = near.Where(p => p.h < 2.2).Min(p => p.x) + gx - doorX, outer = near.Where(p => p.h < 0.9).Max(p => p.z), top = near.Max(p => p.h), foot = near.Min(p => p.h); bool ok = clear > 2.7499 && under > 4.099 && west > 0 && Math.Abs(postFace - outer) < 0.02 && foot < 0.001; if (!ok) fit++;
                    note.Add($"{v.label}：通れる幅の半分 {clear:F3}・梁の下 {under:F2}・扉まで {west * 100:F1}cm・柵の柱まで {(postFace - outer) * 100:F1}cm・足 {foot * 100:F1}cm・高さ {top:F2}m・三角形 {tr.Length / 3}");
                }
            rows.Add(("描き込み：東口の門の版の切り替え（コンマのキー）の中身がない・前の門が描かれている", bad, $"版 {kv.versions.Length}、今は「{kv.Label}」"));
            rows.Add(("描き込み：東口の門の版で、通れる幅 5.5m・梁の下 4.10m・扉・柵・地面と合わない物", fit, string.Join("、", note)));
        }
    }
}
