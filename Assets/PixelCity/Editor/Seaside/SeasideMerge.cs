using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-11（海辺の町を軽くする 塊B）：動かない物（建物・学校・設備・住宅のまわり・町の木の幹・足元の小物 S2）を、
    /// 区画（Chunk マス角）ごと・マテリアルごとに、1つのメッシュにまとめる。
    /// ★試した結果（2026-12-11）：描く物 1,572 → 1,053、画像の差 0%、fps の差なし（L1 41.1→41.1〜42.1、L2 59.8→59.4〜59.6。ぶれの範囲）。
    /// 効き目がなかったので、作り直し（SeasideBuilder）には入れていない。描く回数がつかえるようになったら、Build を呼ぶ。
    /// - まとめた形は、元の物の「持ち主」（スクリプトから参照されている、いちばん近い親。なければシーンのいちばん上の物）の子に置く。
    ///   キーで入り・切りする親（足元の小物 S2 など）の中に置くので、一緒に消える。元の MeshRenderer は切る（オブジェクトは残す）。
    /// - まとめない物：スクリプトから参照されている物（光の輪、信号の灯、時計の針、芯など）、Transform・MeshFilter・MeshRenderer 以外の
    ///   部品が付く物とその子、車（車を止める所）・人物、板（PixelBillboards）、半透明のマテリアル、MaterialPropertyBlock を持つ物、
    ///   実行時に作る物（DontSave）、読めないメッシュ。
    /// - 頂点は、持ち主の座標に直して入れる（向きを裏返す大きさのときは、三角形の向きを直す）。法線は逆転置行列で直す。
    /// </summary>
    public static class SeasideMerge
    {
        public const float Chunk = 32f;
        public const string MergedName = "まとめた形";
        static readonly string[] Roots = { "建物", "学校（今の校舎と体育館）", "設備", "住宅のまわり（段1b）", "自然物", "空気感（標準。2026-12-10）" };

        public static string Build(UnityEngine.SceneManagement.Scene scene, string folder)
        {
            string meshFolder = folder + "/Merged";
            if (!AssetDatabase.IsValidFolder(meshFolder)) AssetDatabase.CreateFolder(folder, "Merged");
            // スクリプトから参照されている物（GameObject・Transform・Renderer・MeshFilter）
            var referenced = new HashSet<GameObject>();
            foreach (var root in scene.GetRootGameObjects())
                foreach (var mb in root.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (mb == null) continue;
                    var so = new SerializedObject(mb); var it = so.GetIterator();
                    while (it.NextVisible(true))
                    {
                        if (it.propertyType != SerializedPropertyType.ObjectReference || it.objectReferenceValue == null) continue;
                        var o = it.objectReferenceValue;
                        if (o is GameObject g) referenced.Add(g); else if (o is Component c && !(o is MonoBehaviour)) referenced.Add(c.gameObject);
                    }
                }
            var groups = new Dictionary<(Transform owner, int cx, int cz, Material mat, ShadowCastingMode sh, bool recv, int layer, uint rl), List<(MeshRenderer r, Mesh mesh, int sub)>>();
            var used = new List<MeshRenderer>(); int skipped = 0; var why = new Dictionary<string, int>();
            void Skip(string reason) { skipped++; why.TryGetValue(reason, out var n); why[reason] = n + 1; }
            foreach (var rootName in Roots)
            {
                var root = scene.GetRootGameObjects().FirstOrDefault(g => g.name == rootName); if (root == null) continue;
                foreach (var r in root.GetComponentsInChildren<MeshRenderer>(false))
                {
                    var go = r.gameObject;
                    if (!r.enabled) continue;
                    if ((go.hideFlags & HideFlags.DontSave) != 0) { Skip("実行時に作る物"); continue; }
                    if (referenced.Contains(go)) { Skip("スクリプトから参照"); continue; }
                    if (go.GetComponents<Component>().Any(c => c == null || !(c is Transform || c is MeshFilter || c is MeshRenderer))) { Skip("ほかの部品が付く"); continue; }
                    bool bad = false; Transform owner = null;
                    for (var t = go.transform.parent; t != null; t = t.parent)
                    {
                        if (t.name.StartsWith("車を止める所") || t.name.StartsWith("人物") || t.GetComponent<LODGroup>() != null || t.GetComponent<PixelBillboards>() != null) { bad = true; break; }
                        if (owner == null && referenced.Contains(t.gameObject)) owner = t;
                        // 親に付くスクリプト（風・時計・車の部品など）があれば、その子はまとめない（持ち主の参照で入り・切りする物は除く）
                        if (owner == null && t.GetComponents<MonoBehaviour>().Any(m => m != null)) { bad = true; break; }
                    }
                    if (bad) { Skip("動く物・板・スクリプトの付く親の中"); continue; }
                    if (owner == null) owner = root.transform;
                    var mf = go.GetComponent<MeshFilter>(); var mesh = mf != null ? mf.sharedMesh : null;
                    if (mesh == null || !mesh.isReadable) { Skip("メッシュがない・読めない"); continue; }
                    if (r.HasPropertyBlock()) { Skip("MaterialPropertyBlock"); continue; }
                    var mats = r.sharedMaterials;
                    if (mats.Length == 0 || mats.Any(m => m == null || m.renderQueue >= 2500 || m.shader == null || m.shader.name.Contains("BoardGpu") || m.shader.name.Contains("SG_PixelWindLit"))) { Skip("半透明・板・風のマテリアル"); continue; }
                    if (mesh.subMeshCount < mats.Length) { Skip("面の数が合わない"); continue; }
                    var c3 = r.bounds.center; int cx = Mathf.FloorToInt(c3.x / Chunk), cz = Mathf.FloorToInt(c3.z / Chunk);
                    for (int s = 0; s < mats.Length; s++)
                    {
                        var key = (owner, cx, cz, mats[s], r.shadowCastingMode, r.receiveShadows, go.layer, r.renderingLayerMask);
                        if (!groups.TryGetValue(key, out var list)) groups[key] = list = new List<(MeshRenderer, Mesh, int)>();
                        list.Add((r, mesh, s));
                    }
                    used.Add(r);
                }
            }
            // まとめる
            int made = 0, verts = 0, n = 0;
            var containers = new Dictionary<Transform, Transform>();
            foreach (var kv in groups.OrderBy(k => k.Key.owner.name).ThenBy(k => k.Key.cx).ThenBy(k => k.Key.cz).ThenBy(k => k.Key.mat.name))
            {
                var (owner, cx, cz, mat, sh, recv, layer, rl) = kv.Key;
                if (!containers.TryGetValue(owner, out var box))
                {
                    var old = owner.Find(MergedName); if (old != null) Object.DestroyImmediate(old.gameObject);
                    box = new GameObject(MergedName).transform; box.SetParent(owner, false); containers[owner] = box;
                }
                var toOwner = owner.worldToLocalMatrix;
                var v = new List<Vector3>(); var nr = new List<Vector3>(); var tg = new List<Vector4>(); var uv0 = new List<Vector2>(); var uv1 = new List<Vector2>(); var col = new List<Color>(); var tri = new List<int>();
                bool hasTan = kv.Value.All(e => e.mesh.HasVertexAttribute(VertexAttribute.Tangent)), hasUv1 = kv.Value.All(e => e.mesh.HasVertexAttribute(VertexAttribute.TexCoord1)), hasCol = kv.Value.All(e => e.mesh.HasVertexAttribute(VertexAttribute.Color));
                foreach (var (r, mesh, s) in kv.Value)
                {
                    var m = toOwner * r.transform.localToWorldMatrix; var nm = m.inverse.transpose; bool flip = m.determinant < 0f;
                    var mv = mesh.vertices; var mn = mesh.normals; var mt = hasTan ? mesh.tangents : null; var mu = mesh.uv; var mu1 = hasUv1 ? mesh.uv2 : null; var mc = hasCol ? mesh.colors : null;
                    var idx = mesh.GetTriangles(s); var remap = new Dictionary<int, int>();
                    for (int i = 0; i < idx.Length; i += 3)
                    {
                        int a = idx[i], b = idx[i + 1], c = idx[i + 2];
                        if (flip) { int tmp = b; b = c; c = tmp; }
                        foreach (var q in new[] { a, b, c })
                        {
                            if (!remap.TryGetValue(q, out var o))
                            {
                                o = v.Count; remap[q] = o;
                                v.Add(m.MultiplyPoint3x4(mv[q]));
                                nr.Add(mn.Length > q ? nm.MultiplyVector(mn[q]).normalized : Vector3.up);
                                if (hasTan) { var t4 = mt[q]; var t3 = m.MultiplyVector(new Vector3(t4.x, t4.y, t4.z)).normalized; tg.Add(new Vector4(t3.x, t3.y, t3.z, flip ? -t4.w : t4.w)); }
                                uv0.Add(mu.Length > q ? mu[q] : Vector2.zero);
                                if (hasUv1) uv1.Add(mu1[q]);
                                if (hasCol) col.Add(mc[q]);
                            }
                            tri.Add(o);
                        }
                    }
                }
                var merged = new Mesh { name = $"Merged_{owner.name}_{cx}_{cz}_{mat.name}", indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                merged.SetVertices(v); merged.SetNormals(nr); if (hasTan) merged.SetTangents(tg); merged.SetUVs(0, uv0); if (hasUv1) merged.SetUVs(1, uv1); if (hasCol) merged.SetColors(col);
                merged.SetTriangles(tri, 0); merged.RecalculateBounds();
                string path = $"{meshFolder}/Merged_{n++:0000}.asset";
                AssetDatabase.CreateAsset(merged, path);
                var mgo = new GameObject($"{MergedName}（{cx},{cz}・{mat.name}）") { layer = layer };
                mgo.transform.SetParent(box, false);
                mgo.AddComponent<MeshFilter>().sharedMesh = merged;
                var mr = mgo.AddComponent<MeshRenderer>(); mr.sharedMaterial = mat; mr.shadowCastingMode = sh; mr.receiveShadows = recv; mr.renderingLayerMask = rl;
                var first = kv.Value[0].r; mr.lightProbeUsage = first.lightProbeUsage; mr.reflectionProbeUsage = first.reflectionProbeUsage; mr.staticShadowCaster = first.staticShadowCaster; mr.allowOcclusionWhenDynamic = first.allowOcclusionWhenDynamic;
                made++; verts += v.Count;
            }
            foreach (var r in used) r.enabled = false;
            return $"まとめる：元の描く物 {used.Count} → まとめた形 {made}（区画 {Chunk:F0}マス、頂点 {verts:N0}）、まとめない物 {skipped}（" + string.Join("、", why.OrderByDescending(w => w.Value).Select(w => $"{w.Key} {w.Value}")) + "）";
        }
    }
}
