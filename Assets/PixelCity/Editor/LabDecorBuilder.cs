using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// LabDecorSpec（設定値）から GraphicsLab の草の房と小花を作る。検証シーン専用。
    /// 全部を1つのメッシュ（サブメッシュ0＝草、1＝花）にまとめ、Prefabs/LabDecor.prefab にする。
    /// 置き直しは、設定値を変えてメニュー「PixelCity/草花を再配置」を1回実行する。
    ///
    /// 陰影：法線はすべて真上（地面と同じ）。下の芝生と同じ明るさになる。
    /// 影：受けるが、落とさない（LabDecorSpec.castShadows）。
    /// </summary>
    public static class LabDecorBuilder
    {
        public const int SubGrass = 0;
        public const int SubFlower = 1;

        const string SpecPath = PixelAssetUtil.ModelFolder + "/LabDecor_Spec.asset";
        const string MeshPath = PixelAssetUtil.ModelFolder + "/LabDecor_Mesh.asset";
        const string PrefabPath = PixelAssetUtil.PrefabFolder + "/LabDecor.prefab";

        [MenuItem("PixelCity/草花を再配置")]
        public static void Regenerate()
        {
            var spec = AssetDatabase.LoadAssetAtPath<LabDecorSpec>(SpecPath);
            if (spec == null)
            {
                spec = ScriptableObject.CreateInstance<LabDecorSpec>();
                AssetDatabase.CreateAsset(spec, SpecPath);
                Debug.Log($"[PixelCity] 草花の設定値を作りました: {SpecPath}");
            }
            var prefab = Build(spec);
            AssetDatabase.SaveAssets();
            Debug.Log($"[PixelCity] 草花を再配置しました: {AssetDatabase.GetAssetPath(prefab)}");
        }

        public static GameObject Build(LabDecorSpec spec)
        {
            EnsureMaterials(spec);

            var b = new PixelMeshBuilder(2);
            var rnd = new System.Random(spec.seed * 7919);
            int placed = 0, flowers = 0;
            foreach (var area in spec.areas)
            {
                for (int i = 0; i < area.count; i++)
                {
                    Vector2 xz = Sample(area, rnd);
                    float yaw = (float)rnd.NextDouble() * 180f; // 十字なので 0〜180° で全方向
                    bool flower = rnd.NextDouble() < area.flowerRatio;
                    if (Excluded(spec, xz)) continue;
                    // 花の株は「花の板＋草の板」、草の株は「草の板2枚」
                    AddCard(spec, b, xz, yaw, flower ? SubFlower : SubGrass, rnd);
                    AddCard(spec, b, xz, yaw + 90f, SubGrass, rnd);
                    placed++;
                    if (flower) flowers++;
                }
            }

            var mesh = PixelAssetUtil.SaveMesh(b, MeshPath);
            var prefab = PixelAssetUtil.SavePrefab(PrefabPath, mesh, new[] { spec.grassMaterial, spec.flowerMaterial },
                root =>
                {
                    var renderer = root.GetComponent<MeshRenderer>();
                    renderer.shadowCastingMode = spec.castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                    renderer.receiveShadows = true;
                });
            Debug.Log($"[PixelCity] 草花：{placed}株（うち花 {flowers}株）");
            return prefab;
        }

        static void EnsureMaterials(LabDecorSpec spec)
        {
            // つやは下の芝生（M_Grass）にそろえる
            var lawn = AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/M_Grass.mat");
            float smoothness = lawn != null && lawn.HasProperty("_Smoothness") ? lawn.GetFloat("_Smoothness") : 0.1f;
            bool changed = false;
            if (spec.grassMaterial == null)
            {
                spec.grassMaterial = PixelAssetUtil.EnsureCutoutMaterial("M_GrassTuft", "grass_tuft_01.png", smoothness, PixelTextureImporter.CardAlphaCutoff);
                changed = true;
            }
            if (spec.flowerMaterial == null)
            {
                spec.flowerMaterial = PixelAssetUtil.EnsureCutoutMaterial("M_Flower", "flower_01.png", smoothness, PixelTextureImporter.CardAlphaCutoff);
                changed = true;
            }
            if (changed) EditorUtility.SetDirty(spec);
        }

        static Vector2 Sample(DecorArea area, System.Random rnd)
        {
            if (area.shape == DecorAreaShape.Ring)
            {
                // 面積が均一になるように半径を選ぶ
                float r0 = area.innerRadius, r1 = area.outerRadius;
                float r = Mathf.Sqrt(Mathf.Lerp(r0 * r0, r1 * r1, (float)rnd.NextDouble()));
                float a = (float)rnd.NextDouble() * Mathf.PI * 2f;
                return area.center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
            }
            return new Vector2(
                Mathf.Lerp(area.min.x, area.max.x, (float)rnd.NextDouble()),
                Mathf.Lerp(area.min.y, area.max.y, (float)rnd.NextDouble()));
        }

        static bool Excluded(LabDecorSpec spec, Vector2 xz)
        {
            foreach (var rect in spec.exclusions)
                if (rect.Contains(xz)) return true;
            return false;
        }

        /// <summary>縦向きの板1枚。下端が地面。UVは絵の種類（横に並んだ何枚目か）と左右の反転を選ぶ。</summary>
        static void AddCard(LabDecorSpec spec, PixelMeshBuilder b, Vector2 xz, float yaw, int submesh, System.Random rnd)
        {
            int variants = Mathf.Max(1, submesh == SubFlower ? spec.flowerVariants : spec.grassVariants);
            int variant = rnd.Next(variants);
            bool mirror = rnd.Next(2) == 1;
            float u0 = (float)variant / variants, u1 = (float)(variant + 1) / variants;
            if (mirror) (u0, u1) = (u1, u0);

            Vector3 right = Quaternion.Euler(0f, yaw, 0f) * Vector3.right * (spec.cardWidth * 0.5f);
            Vector3 up = Vector3.up * spec.cardHeight;
            var basePoint = new Vector3(xz.x, 0f, xz.y);
            Vector3 p0 = basePoint - right, p1 = basePoint - right + up, p2 = basePoint + right + up, p3 = basePoint + right;
            Vector3 n = Vector3.up;
            b.AddQuad(submesh, p0, p1, p2, p3,
                new Vector2(u0, 0f), new Vector2(u0, 1f), new Vector2(u1, 1f), new Vector2(u1, 0f),
                n, n, n, n, Vector3.Cross(right, up));
        }
    }
}
