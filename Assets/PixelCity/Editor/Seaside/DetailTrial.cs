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
    /// 2026-12-23（指示：Phase 2 人の目線での描き込みの試し）：住宅 1棟（西岸の住宅 W08＝House03_Kit）・東口の門 C2・人の橋に、描き込みの版 PA・PB（住宅は PC も）を作り、キー 1 で切り替える。
    /// 今の物（P0。決まった作りの Prefab・まとめた版・門と橋の形・材質・絵）は、読むだけで、書き換えない。
    /// - PA：P0 の形をそのまま写し、面ごとに UV と材質だけを替える。細い部材は、幅に合う「帯」（縁の暗い線・木目・塗りのむら。pbt_strip_*）を、長さの向きに貼る。
    /// - PB：PA ＋ 形の細部（住宅：窓と扉の上の水切り・窓台の受け・帯の上の水切り・角の板の足・軒の裏の垂木。門：Blender の原型。橋：金具・ボルト・柱の頭・地覆）。
    /// - PC（住宅だけ）：前の建物の絵（M_C3_*）を、決まった作りの形に貼る。
    /// 絵は Pipeline/detail_trial/make_textures.py（原案は Codex）、門の形は Pipeline/blender/east_gate/east_gate_c2_detail.py。
    /// 町を作り直したとき（SeasideBuilder・キー T の置き直し）は、P0 の物が作り直されるので、メニューをもう一度呼ぶ。
    /// メニュー「PixelCity > 海辺の町（段2） > 描き込みの試しを置く（12-23。今の SeasideTown に）」。
    /// </summary>
    public static class DetailTrial
    {
        public const string RootName = "描き込みの試し（住宅 W08・東口の門・人の橋。キー 1）", HouseLabel = "西岸の住宅 W08", HouseKit = "House03_Kit", BridgeName = "人だけが渡る橋（噴水広場の東）";
        public const string TexSub = "DetailTrial", MatFolder = PixelAssetUtil.MaterialFolder + "/DetailTrial", ModelDir = PixelAssetUtil.ModelFolder + "/DetailTrial";
        const float Dot = 1f / PixelAssetUtil.DotsPerUnit;
        /// <summary>帯の置き場所（make_textures.py の layout と同じ。幅 → 下の行。H 横の部材、V 縦の部材）。</summary>
        static readonly int[] Wid = { 2, 3, 4, 6, 8, 10, 12, 16 }, RowH = { 0, 2, 5, 9, 15, 23, 33, 45 }, RowV = { 64, 66, 69, 73, 79, 87, 97, 109 };

        [MenuItem("PixelCity/海辺の町（段2）/描き込みの試しを置く（12-23。今の SeasideTown に）")] static void M() => Debug.Log("[PixelCity] " + Apply());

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
        static Func<Material, Rule> HouseRule(bool prev)
        {
            var made = new Dictionary<Material, Rule>();
            Rule Make(Material m)
            {
                Rule T(string n, float k = 1f) => new Rule { kind = Kind.Tile, mat = Load(n) ?? throw new InvalidOperationException("材質がない: " + n), scale = Vector2.one * k }; string hex = m.name.StartsWith("M_Part_Flat_") ? m.name.Substring(12) : null; uint c = hex != null ? Convert.ToUInt32(hex, 16) : 0;
                if (prev) return m.name switch
                { // 前の建物の絵：外壁・屋根・縁材・扉・レンガ・笠石・雨どい。窓は、形の枠と二重になるので、今の絵のまま
                    "M_S4E_HouseWall" => T("M_C3_WallWood"), "M_S4E_HouseRoof" => T("M_C3_Slate"), "M_S4E_HouseDoor" => T("M_C3_Door"), "M_S4E1_Brick" => T("M_C3_Brick"), "M_S4B_Trim" => T("M_C3_Trim"),
                    _ => WoodFlats.Contains(c) ? T("M_C3_Trim", 8f / 128f) : c == 0x7A8086 || c == 0x4C5257 ? T("M_C3_Paint_Gutter", 8f / 64f) : null,
                };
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

        static string House(string ver)
        {
            string name = HouseKit + "_" + ver; var go = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(BuildingKit.PrefabPath(HouseKit))); go.name = name; go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity); var rule = HouseRule(ver == "PC"); int extra = 0;
            try
            {
                if (ver == "PB") extra = HouseDetail(go);
                int k = 0; foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (r.name == "縁の線") continue; var f = r.GetComponent<MeshFilter>(); if (f.sharedMesh == null || r.sharedMaterials.All(m => rule(m) == null)) continue;
                    var m2 = Remap(f.sharedMesh, r.sharedMaterials, rule, out var ms); f.sharedMesh = Save(m2, $"{name}_{k++:00}"); r.sharedMaterials = ms;
                }
                PrefabUtility.SaveAsPrefabAsset(go, BuildingKit.PrefabPath(name));
            }
            finally { Object.DestroyImmediate(go); }
            return $"{ver}：足した三角形 {extra}、" + BuildingMerge.Build(name);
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
        static GameObject Gate(string ver, Transform parent, MeshFilter p0, List<string> log)
        {
            string dir = $"{ModelDir}/EastGate"; var tp = $"{PixelAssetUtil.TextureFolder}/{TexSub}/EastGateC2{ver}_Atlas.png"; var ti = (TextureImporter)AssetImporter.GetAtPath(tp);
            if (ti.wrapMode != TextureWrapMode.Clamp || ti.alphaSource != TextureImporterAlphaSource.None) { ti.wrapMode = TextureWrapMode.Clamp; ti.alphaSource = TextureImporterAlphaSource.None; ti.SaveAndReimport(); }
            var tex = Tex($"EastGateC2{ver}_Atlas"); if (PixelDensitySettings.Load().DotsPerUnitFor(tex) != 256) { PixelDensitySettings.Set(tex, 256); AssetDatabase.SaveAssetIfDirty(PixelDensitySettings.Load()); }
            Mesh Proto(string n)
            {
                string op = $"{dir}/EastGateC2{ver}_{n}.obj"; var mi = (ModelImporter)AssetImporter.GetAtPath(op) ?? throw new InvalidOperationException("形がない: " + op);
                if (!mi.isReadable || mi.importNormals != ModelImporterNormals.Import || Mathf.Abs(mi.globalScale - 0.25f) > 1e-6f || mi.materialImportMode != ModelImporterMaterialImportMode.None)
                { mi.globalScale = 0.25f; mi.useFileScale = true; mi.importNormals = ModelImporterNormals.Import; mi.importAnimation = mi.importCameras = mi.importLights = mi.importBlendShapes = false; mi.isReadable = true; mi.optimizeMeshPolygons = mi.optimizeMeshVertices = false; mi.meshCompression = ModelImporterMeshCompression.Off; mi.materialImportMode = ModelImporterMaterialImportMode.None; mi.SaveAndReimport(); }
                return AssetDatabase.LoadAllAssetsAtPath(op).OfType<Mesh>().First();
            }
            // 足の高さは、今の門の形（頂点）から読む：門の芯・ポール・車止めの、いちばん低い点
            var vs = p0.sharedMesh.vertices.Select(p0.transform.TransformPoint).ToArray(); double gx = Dan2EastSide.G4X, gz = SeasideCompact.EastGateZM;
            Matrix4x4 At(double x, double z, float r) { var q = Dan2NorthLink.W(x, 0, z); float y = vs.Where(p => new Vector2(p.x - q.x, p.z - q.z).magnitude < r).Min(p => p.y); return Matrix4x4.Translate(new Vector3(q.x, y, q.z)); }
            var mid = Dan2NorthLink.W(gx, 0, gz); float by = vs.Where(p => Mathf.Abs(p.x - mid.x) < 0.1f && Mathf.Abs(p.z - mid.z) < 0.9f).Min(p => p.y);
            var list = new List<CombineInstance>(); void Add(string n, Matrix4x4 m) => list.Add(new CombineInstance { mesh = Proto(n), transform = m });
            Add("Frame", Matrix4x4.Translate(new Vector3(mid.x, by, mid.z))); Add("Stone", list[0].transform); Add("Pole", At(Dan2EastSide.Gate2PoleX, gz + Dan2EastSide.Gate2PoleZ, 0.04f)); foreach (var z in Dan2EastSide.BollardZ) Add("Bollard", At(Dan2EastSide.Gate2BollardX, gz + z, 0.03f));
            var mesh = new Mesh(); mesh.CombineMeshes(list.ToArray(), true, true); var g = Child(parent, $"東口の門 C2 {ver}"); g.AddComponent<MeshFilter>().sharedMesh = Save(mesh, $"EastGateC2{ver}_Mesh"); g.AddComponent<MeshRenderer>().sharedMaterial = Mat($"M_PBT_EastGate{ver}", Load("M_Sea2_EastGate2Kit"), tex);
            log.Add($"門 {ver}：三角形 {g.GetComponent<MeshFilter>().sharedMesh.triangles.Length / 3}（今 {p0.sharedMesh.triangles.Length / 3}）"); return g;
        }

        // ================= 人の橋 =================
        static GameObject Bridge(string ver, Transform parent, MeshFilter p0, List<string> log)
        {
            Material deck = Mat("M_PBT_BridgeDeck", Load("M_Seaside1b_BridgeWoodDeck"), Tex("pbt_bridge_deck")), rail = Mat("M_PBT_BridgeRail", Load("M_Seaside1b_BridgeWoodRail"), Tex("pbt_bridge_rail")), stone = Mat("M_PBT_BridgeStone", Load("M_Seaside1b_BridgeStone"), Tex("pbt_bridge_stone"));
            var iron = Mat("M_PBT_BridgeIron", Load("M_Seaside1b_BridgeWoodRail"), Tex("pbt_strip_metal"), Tint(new Color32(0x4A, 0x46, 0x42, 255))); var pr = p0.GetComponent<MeshRenderer>();
            Rule R(Material m) => m.name.EndsWith("WoodDeck") ? new Rule { kind = Kind.Tile, mat = deck, scale = Vector2.one * 0.25f } : m.name.EndsWith("WoodRail") ? new Rule { kind = Kind.Strip, mat = rail, along = 0.25f } : m.name.EndsWith("Stone") ? new Rule { kind = Kind.Tile, mat = stone, scale = Vector2.one * 0.25f } : null;
            var mesh = Remap(p0.sharedMesh, pr.sharedMaterials, R, out var mats); int baseTris = mesh.triangles.Length / 3;
            if (ver == "PB")
            {
                var b = new PixelMeshBuilder(2); BridgeDetail(b); var dm = new Mesh(); b.WriteTo(dm); var dmats = new[] { pr.sharedMaterials.First(m => m.name.EndsWith("WoodRail")), iron }; dmats = b.KeepUsed(dmats); b.WriteTo(dm);
                var m2 = Remap(dm, dmats, m => new Rule { kind = Kind.Strip, mat = m == iron ? iron : rail }, out var ms2); var all = mats.Concat(ms2).Distinct().ToArray(); var parts = new List<CombineInstance>();
                foreach (var a in all) { var sub = new List<CombineInstance>(); for (int s = 0; s < mats.Length; s++) if (mats[s] == a) sub.Add(new CombineInstance { mesh = mesh, subMeshIndex = s }); for (int s = 0; s < ms2.Length; s++) if (ms2[s] == a) sub.Add(new CombineInstance { mesh = m2, subMeshIndex = s }); var q = new Mesh(); q.CombineMeshes(sub.ToArray(), true, false); parts.Add(new CombineInstance { mesh = q }); }
                var full = new Mesh(); full.CombineMeshes(parts.ToArray(), false, false); mesh = full; mats = all;
            }
            var g = Child(parent, $"人の橋 {ver}"); g.AddComponent<MeshFilter>().sharedMesh = Save(mesh, $"FootBridge{ver}_Mesh"); g.AddComponent<MeshRenderer>().sharedMaterials = mats; log.Add($"橋 {ver}：三角形 {g.GetComponent<MeshFilter>().sharedMesh.triangles.Length / 3}（今 {baseTris}）"); return g;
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
        public static string Apply()
        {
            SeasideCompact.On = true; SeasidePlan.Prepare(); var scene = EditorSceneManager.GetActiveScene(); if (scene.path != SeasideBuilder.ScenePath) throw new InvalidOperationException("SeasideTown を開いてから: " + scene.path); var log = new List<string>();
            foreach (var g in scene.GetRootGameObjects().Where(g => g.name == RootName).ToList()) { g.GetComponent<DetailTrialVersions>().Set(0); Object.DestroyImmediate(g); }
            foreach (var v in new[] { "PA", "PB", "PC" }) log.Add(House(v));
            var root = new GameObject(RootName); UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, scene); var kv = root.AddComponent<DetailTrialVersions>(); var all = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToList();
            var house = scene.GetRootGameObjects().First(g => g.name == SeasideKitBlock.RootName).transform.Cast<Transform>().First(t => t.name == HouseLabel); var hs = new List<GameObject>();
            foreach (var v in new[] { "PA", "PB", "PC" }) { var g = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(BuildingMerge.PrefabPath(HouseKit + "_" + v)), root.transform); g.name = $"{HouseLabel} {v}"; g.transform.SetPositionAndRotation(house.position, house.rotation); hs.Add(g); }
            var gate = all.First(t => t.name == Dan2EastSide.GateC2.rootName).Cast<Transform>().First(t => t.name == Dan2EastSide.GateC2.meshName); var bridge = all.First(t => t.name == BridgeName);
            var gs = new[] { "PA", "PB" }.Select(v => Gate(v, root.transform, gate.GetComponent<MeshFilter>(), log)).ToArray(); var bs = new[] { "PA", "PB" }.Select(v => Bridge(v, root.transform, bridge.GetComponent<MeshFilter>(), log)).ToArray();
            DetailTrialVersions.Item I(string n, Transform p, GameObject[] vs) => new DetailTrialVersions.Item { name = n, p0 = p.gameObject, hide = p.GetComponentsInChildren<Renderer>(true), versions = vs };
            kv.items = new[] { I("住宅 W08", house, hs.ToArray()), I("東口の門 C2", gate, gs), I("人の橋", bridge, bs) }; kv.Set(0); EditorUtility.SetDirty(kv);
            AssetDatabase.SaveAssets(); EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); return string.Join("\n", log);
        }
    }
}
