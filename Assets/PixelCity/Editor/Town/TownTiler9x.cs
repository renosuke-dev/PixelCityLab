using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using PixelCity.Dev;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 試験用の 9倍の街（2026-12-08 重さの対策と作り込みの見本 塊B。合格基準 C3 の参考の計測。合否はつけない）。
    /// StandardTown の複製 Scenes/StandardTown_9x.unity を作り、街の物を、1つ分の升（間隔30×30、街の 29.875×29.625 を真ん中に置いた範囲）に切り取る：
    /// - 地面と道路の線（街の外へ −55〜85 まで延びている）は、三角形を升の範囲に切り取った別のメッシュに替える（Art/Models/Test/）。
    /// - 建物・設備・自然物・草などは、位置が升の外の物を消す（街の外の芝生の木など）。
    /// - 再生を始めたときに、TownTiler（Scripts/Dev）が、3×3 に並べた写しを作る（シーンには1つ分だけ保存する）。
    /// StandardTown（標準のシーン）は変えない。
    /// </summary>
    public static class TownTiler9x
    {
        public const string ScenePath = "Assets/PixelCity/Scenes/StandardTown_9x.unity";
        const string MeshFolder = "Assets/PixelCity/Art/Models/Test";
        public static readonly Vector2 Pitch = new Vector2(30f, 30f);

        [MenuItem("PixelCity/試験/9倍の街を作る（StandardTown を 3×3 に並べる。重さの参考）")]
        static void Menu() => Debug.Log(Build());

        public static string Build(int count = 3)
        {
            var L = StandardTownBuilder.Town;
            var log = new List<string>();
            TownLabBuilder.CopySceneKeepGuid(L.ScenePath, ScenePath);
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            // 升の範囲（ワールド座標の x・z）
            var tile = new Rect(-(Pitch.x - L.Width) * 0.5f, -(Pitch.y - L.Depth) * 0.5f, Pitch.x, Pitch.y);
            if (!AssetDatabase.IsValidFolder(MeshFolder)) AssetDatabase.CreateFolder("Assets/PixelCity/Art/Models", "Test");

            var roots = new List<GameObject>();
            foreach (var root in scene.GetRootGameObjects())
            {
                bool content = root.GetComponentsInChildren<Renderer>(true).Length > 0 || root.GetComponentsInChildren<PixelBillboards>(true).Length > 0
                               || root.GetComponentsInChildren<PersonBillboard>(true).Length > 0; // 人物の板は Renderer を持たない
                if (!content || root.GetComponentInChildren<Camera>(true) != null) continue;
                roots.Add(root);
                int removed = 0, clipped = 0;
                Clip(root.transform, tile, ref removed, ref clipped, root.name);
                log.Add($"{root.name}：升の外の物 {removed}個を消した、メッシュ {clipped}個を切り取った");
            }

            var tiler = new GameObject("9倍の街（再生のときに並べる）").AddComponent<TownTiler>();
            tiler.roots = roots.ToArray();
            tiler.pitch = Pitch;
            tiler.countX = tiler.countZ = count;
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            log.Add($"保存：{ScenePath}（並べる物 {roots.Count}、{count}×{count}、間隔 {Pitch}、升 x {tile.xMin}〜{tile.xMax}、z {tile.yMin}〜{tile.yMax}）");
            return string.Join("\n", log);
        }

        static bool Inside(Vector3 p, Rect tile) => p.x >= tile.xMin && p.x < tile.xMax && p.z >= tile.yMin && p.z < tile.yMax;

        static bool IsLeaf(Transform t) =>
            PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject) || t.GetComponent<Renderer>() != null || t.GetComponent<LODGroup>() != null
            || t.GetComponent<PixelBillboards>() != null || t.GetComponent<ParticleSystem>() != null || t.childCount == 0;

        /// <summary>入れ物なら子を順に見る。物なら、升の外なら消す。升からはみ出す大きなメッシュは切り取る。</summary>
        static void Clip(Transform t, Rect tile, ref int removed, ref int clipped, string rootName)
        {
            var mf = t.GetComponent<MeshFilter>();
            if (mf != null && mf.sharedMesh != null)
            {
                var b = t.GetComponent<Renderer>().bounds;
                if (b.size.x > Pitch.x || b.size.z > Pitch.y) // 地面・道路の線など、升より大きい物
                {
                    mf.sharedMesh = ClipMesh(mf.sharedMesh, t.localToWorldMatrix, tile, $"{MeshFolder}/{mf.sharedMesh.name}_9x.asset");
                    clipped++;
                    return;
                }
            }
            if (t.parent != null && IsLeaf(t))
            {
                if (!Inside(t.position, tile)) { Remove(t.gameObject); removed++; }
                return;
            }
            for (int i = t.childCount - 1; i >= 0; i--) Clip(t.GetChild(i), tile, ref removed, ref clipped, rootName);
        }

        static void Remove(GameObject go)
        {
            if (PrefabUtility.IsPartOfPrefabInstance(go) && !PrefabUtility.IsOutermostPrefabInstanceRoot(go))
                PrefabUtility.UnpackPrefabInstance(PrefabUtility.GetOutermostPrefabInstanceRoot(go), PrefabUnpackMode.OutermostRoot, InteractionMode.AutomatedAction);
            Object.DestroyImmediate(go);
        }

        /// <summary>
        /// 三角形を、升の範囲（x・z）に切り取る。三角形の頂点の x・z を範囲に押し込み、UV はもとの三角形の上の位置から求め直す
        /// （地面は軸にそろった四角を2つの三角形に分けた物なので、押し込むと、範囲の中の四角になる）。範囲の外に丸ごとある三角形は捨てる。
        /// </summary>
        static Mesh ClipMesh(Mesh src, Matrix4x4 toWorld, Rect tile, string path)
        {
            var toLocal = toWorld.inverse;
            var v = src.vertices; var n = src.normals; var uv = src.uv; var tan = src.tangents;
            bool hasN = n.Length == v.Length, hasUv = uv.Length == v.Length, hasT = tan.Length == v.Length;
            var ov = new List<Vector3>(); var on = new List<Vector3>(); var ouv = new List<Vector2>(); var ot = new List<Vector4>();
            var subs = new List<int>[src.subMeshCount];
            for (int s = 0; s < src.subMeshCount; s++)
            {
                subs[s] = new List<int>();
                var tris = src.GetTriangles(s);
                for (int k = 0; k < tris.Length; k += 3)
                {
                    int i0 = tris[k], i1 = tris[k + 1], i2 = tris[k + 2];
                    Vector3 w0 = toWorld.MultiplyPoint3x4(v[i0]), w1 = toWorld.MultiplyPoint3x4(v[i1]), w2 = toWorld.MultiplyPoint3x4(v[i2]);
                    if (Mathf.Max(w0.x, w1.x, w2.x) <= tile.xMin || Mathf.Min(w0.x, w1.x, w2.x) >= tile.xMax
                        || Mathf.Max(w0.z, w1.z, w2.z) <= tile.yMin || Mathf.Min(w0.z, w1.z, w2.z) >= tile.yMax) continue;
                    var q = new[] { Clamp(w0, tile), Clamp(w1, tile), Clamp(w2, tile) };
                    if (Vector3.Cross(q[1] - q[0], q[2] - q[0]).sqrMagnitude < 1e-12f) continue;
                    int start = ov.Count;
                    for (int m = 0; m < 3; m++)
                    {
                        var bc = Barycentric(q[m], w0, w1, w2);
                        ov.Add(toLocal.MultiplyPoint3x4(q[m]));
                        if (hasN) on.Add(n[i0]);
                        if (hasUv) ouv.Add(uv[i0] * bc.x + uv[i1] * bc.y + uv[i2] * bc.z);
                        if (hasT) ot.Add(tan[i0]);
                    }
                    subs[s].Add(start); subs[s].Add(start + 1); subs[s].Add(start + 2);
                }
            }
            var mesh = new Mesh { name = src.name + "_9x", indexFormat = ov.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(ov);
            if (hasN) mesh.SetNormals(on);
            if (hasUv) mesh.SetUVs(0, ouv);
            if (hasT) mesh.SetTangents(ot);
            mesh.subMeshCount = subs.Length;
            for (int s = 0; s < subs.Length; s++) mesh.SetTriangles(subs[s], s);
            mesh.RecalculateBounds();
            var old = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (old != null) { EditorUtility.CopySerialized(mesh, old); Object.DestroyImmediate(mesh); return old; }
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        static Vector3 Clamp(Vector3 p, Rect tile) => new Vector3(Mathf.Clamp(p.x, tile.xMin, tile.xMax), p.y, Mathf.Clamp(p.z, tile.yMin, tile.yMax));

        /// <summary>三角形 a,b,c の平面の上の点 p の重心座標（三角形の外の点でも、そのまま延ばした値）。</summary>
        static Vector3 Barycentric(Vector3 p, Vector3 a, Vector3 b, Vector3 c)
        {
            Vector3 v0 = b - a, v1 = c - a, v2 = p - a;
            float d00 = Vector3.Dot(v0, v0), d01 = Vector3.Dot(v0, v1), d11 = Vector3.Dot(v1, v1), d20 = Vector3.Dot(v2, v0), d21 = Vector3.Dot(v2, v1);
            float den = d00 * d11 - d01 * d01;
            if (Mathf.Abs(den) < 1e-20f) return new Vector3(1f, 0f, 0f);
            float y = (d11 * d20 - d01 * d21) / den, z = (d00 * d21 - d01 * d20) / den;
            return new Vector3(1f - y - z, y, z);
        }
    }
}
