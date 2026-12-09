using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace PixelCity.EditorTools
{
    /// <summary>箱のどの面を作るか。Front は -Z、Back は +Z、Left は -X、Right は +X。</summary>
    [Flags]
    public enum BoxFaces
    {
        None = 0,
        Front = 1,
        Back = 2,
        Left = 4,
        Right = 8,
        Top = 16,
        Bottom = 32,
        Sides = Front | Back | Left | Right,
        All = Sides | Top | Bottom,
    }

    /// <summary>
    /// メッシュを組み立てる補助。
    /// UVは「1unit＝1.0」で付ける（倍率なしなら、1unitにテクスチャ1枚）。マテリアルのTilingは(1,1)のまま使う前提。
    /// タイル素材を使う部品は、SetUvScale で倍率（PixelAssetUtil.UvScaleFor）を指定すると、1unit＝128ドット（標準）が保たれる。
    /// 面のUVは面の位置から求めるので、同じ平面上の面どうしは模様がつながる。
    /// </summary>
    public class PixelMeshBuilder
    {
        readonly List<Vector3> _vertices = new List<Vector3>();
        readonly List<Vector3> _normals = new List<Vector3>();
        readonly List<Vector2> _uvs = new List<Vector2>();
        readonly List<int>[] _triangles;
        readonly Vector2[] _uvScales;

        public PixelMeshBuilder(int submeshCount)
        {
            _triangles = new List<int>[submeshCount];
            _uvScales = new Vector2[submeshCount];
            for (int i = 0; i < submeshCount; i++)
            {
                _triangles[i] = new List<int>();
                _uvScales[i] = Vector2.one;
            }
        }

        /// <summary>
        /// この部品（サブメッシュ）に、これから追加する面のUVの倍率を決める（既定は(1,1)）。
        /// 例：256×256の画像なら 128÷256 にすると、1unitに128ドットが入る。
        /// </summary>
        public void SetUvScale(int submesh, Vector2 scale) => _uvScales[submesh] = scale;

        // 2026-12-07 建物と設備：これから追加する面を動かす変換（既定はなし）。L字の家の、向きの違う翼を同じ作りで足すため
        Matrix4x4? _xf;
        public void SetTransform(Matrix4x4? m) => _xf = m;
        Vector3 Xp(Vector3 p) => _xf.HasValue ? _xf.Value.MultiplyPoint3x4(p) : p;
        Vector3 Xn(Vector3 n) => _xf.HasValue ? _xf.Value.MultiplyVector(n) : n;

        /// <summary>4点の面を追加する。p0→p1→p2→p3 は面の外周の順。normal の側を表にする。</summary>
        public void AddQuad(int submesh, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3,
            Vector2 uv0, Vector2 uv1, Vector2 uv2, Vector2 uv3, Vector3 normal)
        {
            p0 = Xp(p0); p1 = Xp(p1); p2 = Xp(p2); p3 = Xp(p3);
            normal = Xn(normal).normalized;
            int i = _vertices.Count;
            var s = _uvScales[submesh];
            _vertices.Add(p0); _vertices.Add(p1); _vertices.Add(p2); _vertices.Add(p3);
            _uvs.Add(uv0 * s); _uvs.Add(uv1 * s); _uvs.Add(uv2 * s); _uvs.Add(uv3 * s);
            for (int k = 0; k < 4; k++) _normals.Add(normal);

            var tris = _triangles[submesh];
            // Unityは「表から見て時計回り」が表。外積が normal と同じ向きなら時計回り。
            if (Vector3.Dot(Vector3.Cross(p1 - p0, p2 - p0), normal) >= 0f)
            {
                tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
                tris.Add(i); tris.Add(i + 2); tris.Add(i + 3);
            }
            else
            {
                tris.Add(i); tris.Add(i + 2); tris.Add(i + 1);
                tris.Add(i); tris.Add(i + 3); tris.Add(i + 2);
            }
        }

        /// <summary>
        /// 平らな4点の面を追加する。法線は点から求め（p0→p1 と p0→p3 の外積）、hint の側を表にする。
        /// 向きが斜めで、法線を手で求めにくい面（棟瓦の重なりの面など）に使う。
        /// </summary>
        public void AddQuadFacing(int submesh, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3,
            Vector2 uv0, Vector2 uv1, Vector2 uv2, Vector2 uv3, Vector3 hint)
        {
            var n = Vector3.Cross(p1 - p0, p3 - p0);
            if (n.sqrMagnitude < 1e-14f) n = Vector3.Cross(p2 - p1, p0 - p1);
            n = n.normalized;
            if (Vector3.Dot(n, hint) < 0f) n = -n;
            AddQuad(submesh, p0, p1, p2, p3, uv0, uv1, uv2, uv3, n);
        }

        /// <summary>
        /// 4点の面を、頂点ごとの法線を指定して追加する。表裏は faceNormal の側を表にする
        /// （陰影に使う法線と、面の向きを別にしたいとき。葉の房を球のように光らせる場合など）。
        /// </summary>
        public void AddQuad(int submesh, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3,
            Vector2 uv0, Vector2 uv1, Vector2 uv2, Vector2 uv3,
            Vector3 n0, Vector3 n1, Vector3 n2, Vector3 n3, Vector3 faceNormal)
        {
            int i = _vertices.Count;
            AddQuad(submesh, p0, p1, p2, p3, uv0, uv1, uv2, uv3, faceNormal);
            _normals[i] = Xn(n0).normalized;
            _normals[i + 1] = Xn(n1).normalized;
            _normals[i + 2] = Xn(n2).normalized;
            _normals[i + 3] = Xn(n3).normalized;
        }

        /// <summary>
        /// 2026-12-09 塊B（車）：点の並びのまま、表裏の判定をしないで追加する（p0→p1→p2 の外積の側が表）。
        /// ゆがんだ四角形では、面ごとの外積の判定が、となりの面と食い違うことがあるため、並びで表裏を決めたいときに使う。
        /// </summary>
        public void AddQuadOrdered(int submesh, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3,
            Vector2 uv0, Vector2 uv1, Vector2 uv2, Vector2 uv3, Vector3 n0, Vector3 n1, Vector3 n2, Vector3 n3)
        {
            int i = _vertices.Count;
            var s = _uvScales[submesh];
            _vertices.Add(Xp(p0)); _vertices.Add(Xp(p1)); _vertices.Add(Xp(p2)); _vertices.Add(Xp(p3));
            _uvs.Add(uv0 * s); _uvs.Add(uv1 * s); _uvs.Add(uv2 * s); _uvs.Add(uv3 * s);
            _normals.Add(Xn(n0).normalized); _normals.Add(Xn(n1).normalized); _normals.Add(Xn(n2).normalized); _normals.Add(Xn(n3).normalized);
            var tris = _triangles[submesh];
            tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
            tris.Add(i); tris.Add(i + 2); tris.Add(i + 3);
        }

        /// <summary>AddQuadOrdered の3点の版。</summary>
        public void AddTriangleOrdered(int submesh, Vector3 p0, Vector3 p1, Vector3 p2, Vector2 uv0, Vector2 uv1, Vector2 uv2, Vector3 n0, Vector3 n1, Vector3 n2)
        {
            int i = _vertices.Count;
            var s = _uvScales[submesh];
            _vertices.Add(Xp(p0)); _vertices.Add(Xp(p1)); _vertices.Add(Xp(p2));
            _uvs.Add(uv0 * s); _uvs.Add(uv1 * s); _uvs.Add(uv2 * s);
            _normals.Add(Xn(n0).normalized); _normals.Add(Xn(n1).normalized); _normals.Add(Xn(n2).normalized);
            var tris = _triangles[submesh];
            tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
        }

        /// <summary>3点の面を、頂点ごとの法線を指定して追加する。表裏は faceNormal の側を表にする。</summary>
        public void AddTriangle(int submesh, Vector3 p0, Vector3 p1, Vector3 p2,
            Vector2 uv0, Vector2 uv1, Vector2 uv2,
            Vector3 n0, Vector3 n1, Vector3 n2, Vector3 faceNormal)
        {
            int i = _vertices.Count;
            AddTriangle(submesh, p0, p1, p2, uv0, uv1, uv2, faceNormal);
            _normals[i] = Xn(n0).normalized;
            _normals[i + 1] = Xn(n1).normalized;
            _normals[i + 2] = Xn(n2).normalized;
        }

        /// <summary>3点の面を追加する。</summary>
        public void AddTriangle(int submesh, Vector3 p0, Vector3 p1, Vector3 p2,
            Vector2 uv0, Vector2 uv1, Vector2 uv2, Vector3 normal)
        {
            p0 = Xp(p0); p1 = Xp(p1); p2 = Xp(p2);
            normal = Xn(normal).normalized;
            int i = _vertices.Count;
            var s = _uvScales[submesh];
            _vertices.Add(p0); _vertices.Add(p1); _vertices.Add(p2);
            _uvs.Add(uv0 * s); _uvs.Add(uv1 * s); _uvs.Add(uv2 * s);
            for (int k = 0; k < 3; k++) _normals.Add(normal);

            var tris = _triangles[submesh];
            if (Vector3.Dot(Vector3.Cross(p1 - p0, p2 - p0), normal) >= 0f)
            {
                tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
            }
            else
            {
                tris.Add(i); tris.Add(i + 2); tris.Add(i + 1);
            }
        }

        /// <summary>
        /// 長方形の面を追加する。origin は表から見た左下、right と up は辺のベクトル。
        /// UVは左下が uvOrigin で、辺の長さ（unit）だけ増える。
        /// </summary>
        public void AddRect(int submesh, Vector3 origin, Vector3 right, Vector3 up, Vector2 uvOrigin, Vector3 normal)
        {
            float w = right.magnitude;
            float h = up.magnitude;
            AddQuad(submesh,
                origin, origin + up, origin + up + right, origin + right,
                uvOrigin, uvOrigin + new Vector2(0f, h), uvOrigin + new Vector2(w, h), uvOrigin + new Vector2(w, 0f),
                normal);
        }

        /// <summary>
        /// 軸にそろった箱を追加する。UVは面ごとに位置から付け、表から見て左右が反転しない向きにする。
        /// </summary>
        public void AddBox(int submesh, Vector3 min, Vector3 max, BoxFaces faces = BoxFaces.All)
        {
            Vector3 size = max - min;
            if ((faces & BoxFaces.Front) != 0)
                AddRect(submesh, new Vector3(min.x, min.y, min.z), Vector3.right * size.x, Vector3.up * size.y,
                    new Vector2(min.x, min.y), Vector3.back);
            if ((faces & BoxFaces.Back) != 0)
                AddRect(submesh, new Vector3(max.x, min.y, max.z), Vector3.left * size.x, Vector3.up * size.y,
                    new Vector2(-max.x, min.y), Vector3.forward);
            if ((faces & BoxFaces.Right) != 0)
                AddRect(submesh, new Vector3(max.x, min.y, min.z), Vector3.forward * size.z, Vector3.up * size.y,
                    new Vector2(min.z, min.y), Vector3.right);
            if ((faces & BoxFaces.Left) != 0)
                AddRect(submesh, new Vector3(min.x, min.y, max.z), Vector3.back * size.z, Vector3.up * size.y,
                    new Vector2(-max.z, min.y), Vector3.left);
            if ((faces & BoxFaces.Top) != 0)
                AddRect(submesh, new Vector3(min.x, max.y, min.z), Vector3.right * size.x, Vector3.forward * size.z,
                    new Vector2(min.x, min.z), Vector3.up);
            if ((faces & BoxFaces.Bottom) != 0)
                AddRect(submesh, new Vector3(min.x, min.y, max.z), Vector3.right * size.x, Vector3.back * size.z,
                    new Vector2(min.x, -max.z), Vector3.down);
        }

        /// <summary>
        /// 面のないサブメッシュを外し、残ったサブメッシュに対応するマテリアルの配列を返す（2026-12-07 建物と設備）。
        /// 部品の種類が多い建物（使わない部品がある）で、空のサブメッシュとマテリアルを Prefab に残さないため。
        /// </summary>
        public Material[] KeepUsed(Material[] materials)
        {
            var keep = new List<int>();
            for (int i = 0; i < _triangles.Length; i++) if (_triangles[i].Count > 0) keep.Add(i);
            if (keep.Count == _triangles.Length) return materials;
            var tris = new List<int>[keep.Count];
            var result = new Material[keep.Count];
            for (int k = 0; k < keep.Count; k++) { tris[k] = _triangles[keep[k]]; result[k] = materials[keep[k]]; }
            _kept = tris;
            return result;
        }

        List<int>[] _kept;

        /// <summary>方向に対応する箱の面。</summary>
        public static BoxFaces FaceFor(Vector3 direction)
        {
            if (direction.x > 0.5f) return BoxFaces.Right;
            if (direction.x < -0.5f) return BoxFaces.Left;
            if (direction.z > 0.5f) return BoxFaces.Back;
            if (direction.z < -0.5f) return BoxFaces.Front;
            if (direction.y > 0.5f) return BoxFaces.Top;
            return BoxFaces.Bottom;
        }

        /// <summary>組み立てた内容を mesh に書き込む（中身は置き換える）。</summary>
        public void WriteTo(Mesh mesh)
        {
            mesh.Clear();
            mesh.indexFormat = _vertices.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetVertices(_vertices);
            mesh.SetNormals(_normals);
            mesh.SetUVs(0, _uvs);
            var triangles = _kept ?? _triangles;
            mesh.subMeshCount = triangles.Length;
            for (int i = 0; i < triangles.Length; i++) mesh.SetTriangles(triangles[i], i);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
        }
    }

    /// <summary>生成物の保存の補助。再生成しても既存アセットを上書きし、GUIDと参照を保つ。</summary>
    public static class PixelAssetUtil
    {
        public const string TextureFolder = "Assets/PixelCity/Art/Textures";
        public const string ModelFolder = "Assets/PixelCity/Art/Models";
        public const string MaterialFolder = "Assets/PixelCity/Materials";
        public const string PrefabFolder = "Assets/PixelCity/Prefabs";

        /// <summary>1unit（1マス）あたりのドット数の標準（2026-12-07 Phase 1の締めで64→128。1mあたり32ドット）。</summary>
        public const int DotsPerUnit = 128;

        /// <summary>
        /// マテリアルのテクスチャ（_BaseMap）の画素数から、1unitに指定のドット数が入るUVの倍率を求める。
        /// ドット数は PixelDensitySettings のテクスチャごとの指定（一覧にないものは設定の既定値＝128）。
        /// 128ドットなら、128×128は(1,1)、256×256は(0.5, 0.5)。テクスチャが無いときは(1,1)。
        /// </summary>
        public static Vector2 UvScaleFor(Material material)
        {
            var texture = material != null ? material.GetTexture("_BaseMap") : null;
            if (texture == null)
            {
                Debug.LogWarning($"[PixelCity] UVの倍率を決めるテクスチャがありません: {(material != null ? material.name : "(マテリアルなし)")}");
                return Vector2.one;
            }
            var settings = PixelDensitySettings.Load();
            float dots = settings != null ? settings.DotsPerUnitFor(texture) : DotsPerUnit;
            return new Vector2(dots / texture.width, dots / texture.height);
        }

        /// <summary>メッシュアセットを作る。既にあれば中身だけ書き換える。</summary>
        public static Mesh SaveMesh(PixelMeshBuilder builder, string path)
        {
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            bool isNew = mesh == null;
            if (isNew) mesh = new Mesh();
            mesh.name = Path.GetFileNameWithoutExtension(path);
            builder.WriteTo(mesh);
            if (isNew) AssetDatabase.CreateAsset(mesh, path);
            else EditorUtility.SetDirty(mesh);
            return mesh;
        }

        /// <summary>
        /// MeshFilter と MeshRenderer を持つPrefabを作る。既にあれば、メッシュとマテリアルだけ差し替える
        /// （Prefabに後から足した部品や設定は残る）。
        /// </summary>
        public static GameObject SavePrefab(string prefabPath, Mesh mesh, Material[] materials,
            Action<GameObject> configure = null)
        {
            bool exists = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath) != null;
            GameObject root = exists
                ? PrefabUtility.LoadPrefabContents(prefabPath)
                : new GameObject(Path.GetFileNameWithoutExtension(prefabPath));
            try
            {
                var filter = root.GetComponent<MeshFilter>();
                if (filter == null) filter = root.AddComponent<MeshFilter>();
                var renderer = root.GetComponent<MeshRenderer>();
                if (renderer == null) renderer = root.AddComponent<MeshRenderer>();
                filter.sharedMesh = mesh;
                renderer.sharedMaterials = materials;
                configure?.Invoke(root);
                return PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            }
            finally
            {
                if (exists) PrefabUtility.UnloadPrefabContents(root);
                else UnityEngine.Object.DestroyImmediate(root);
            }
        }

        /// <summary>
        /// 標準のURP Litマテリアルを用意する。無ければ作り、テクスチャを割り当てる。
        /// 既にあるマテリアルは変更しない（手で調整した値を壊さないため）。
        /// </summary>
        public static Material EnsureLitMaterial(string materialName, string textureFileName) =>
            EnsureLitMaterial(materialName, textureFileName, Color.white);

        /// <summary>
        /// 色（Base Color）を掛けた標準のURP Litマテリアルを用意する。無ければ作る。既にあるものは変更しない。
        /// 今あるテクスチャを使い回して、別の色の部品（煙道の内側の暗い色など）を作るため。
        /// </summary>
        public static Material EnsureLitMaterial(string materialName, string textureFileName, Color baseColor)
        {
            string path = $"{MaterialFolder}/{materialName}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null) return material;

            var shader = Shader.Find("Universal Render Pipeline/Lit");
            material = new Material(shader) { name = materialName };
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TextureFolder}/{textureFileName}");
            if (texture == null) Debug.LogWarning($"[PixelCity] テクスチャが見つかりません: {TextureFolder}/{textureFileName}");
            material.SetTexture("_BaseMap", texture);
            material.SetTexture("_MainTex", texture);
            material.SetColor("_BaseColor", baseColor);
            material.SetFloat("_Metallic", 0f);
            material.SetFloat("_Smoothness", 0.1f); // つやを抑える（ドット絵の色を光の反射で白く飛ばさないため）
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        /// <summary>
        /// 絵を貼った板（葉・草・花）用の URP Lit マテリアルを用意する。無ければ作る。既にあるものは変更しない。
        /// 切り抜き（Alpha Clipping、Threshold＝cutoff）、両面表示（Render Face＝Both）。半透明の重ね描きはしない。
        /// smoothness は、板を重ねる相手（芝生・葉の芯）のマテリアルにそろえる。
        /// </summary>
        public static Material EnsureCutoutMaterial(string materialName, string textureFileName, float smoothness, float cutoff = 0.5f)
        {
            string path = $"{MaterialFolder}/{materialName}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null) return material;

            var shader = Shader.Find("Universal Render Pipeline/Lit");
            material = new Material(shader) { name = materialName };
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TextureFolder}/{textureFileName}");
            if (texture == null) Debug.LogWarning($"[PixelCity] テクスチャが見つかりません: {TextureFolder}/{textureFileName}");
            material.SetTexture("_BaseMap", texture);
            material.SetTexture("_MainTex", texture);
            material.SetColor("_BaseColor", Color.white);
            material.SetFloat("_Metallic", 0f);
            material.SetFloat("_Smoothness", smoothness);
            material.SetFloat("_AlphaClip", 1f);
            material.SetFloat("_Cutoff", cutoff);
            material.SetFloat("_Cull", (float)CullMode.Off);
            // Inspectorで設定を変えたときと同じ処理で、キーワード・描画順・Alpha To Coverage を設定する
            BaseShaderGUI.SetMaterialKeywords(material, UnityEditor.Rendering.Universal.ShaderGUI.LitGUI.SetMaterialKeywords);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }
    }
}
