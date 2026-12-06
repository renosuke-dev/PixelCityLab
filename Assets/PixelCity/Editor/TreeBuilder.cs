using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// TreeSpec（設定値）から樹木を作る。Phase 1の検証用で、汎用の樹木生成ツールではない。
    ///
    /// 作るもの
    /// - 「（設定値の名前）_Mesh.asset」：幹・枝（サブメッシュ0）と、葉の房の芯（サブメッシュ1）
    /// - 「（設定値の名前）_LeafCards_Mesh.asset」：葉の板（切り抜き）
    /// - Prefabs/ のPrefab：ルートに幹と芯、子の「LeafCards」に葉の板。葉の板は別の Renderer なので、
    ///   影を落とすかどうかを葉の板だけ切り替えられる（TreeSpec.leafCardsCastShadows）。
    ///
    /// 陰影：芯と葉の板の法線は「房の中心から外向き」。板の向きに関係なく房全体が球のように光る。
    /// 葉の板：芯の表面に、縦向きの板を外へ突き出すように差し込む（板の面は房の中心を通る）。
    ///   葉先だけが芯の輪郭から cardProtrusion だけ出る。絵は横に回さない（ドットの縦の並びを保つ）。
    /// </summary>
    public static class TreeBuilder
    {
        public const int SubBark = 0;
        public const int SubLeafCore = 1;
        public const string LeafCardsChildName = "LeafCards";

        const string DefaultSpecPath = PixelAssetUtil.ModelFolder + "/Tree01_Spec.asset";
        const float GoldenAngle = 137.50776f;

        [MenuItem("PixelCity/樹木を再生成")]
        public static void RegenerateAll()
        {
            var guids = AssetDatabase.FindAssets("t:TreeSpec", new[] { "Assets/PixelCity" });
            if (guids.Length == 0)
            {
                var created = ScriptableObject.CreateInstance<TreeSpec>();
                AssetDatabase.CreateAsset(created, DefaultSpecPath);
                guids = new[] { AssetDatabase.AssetPathToGUID(DefaultSpecPath) };
                Debug.Log($"[PixelCity] 樹木の設定値を作りました: {DefaultSpecPath}");
            }

            foreach (var guid in guids)
            {
                var spec = AssetDatabase.LoadAssetAtPath<TreeSpec>(AssetDatabase.GUIDToAssetPath(guid));
                var prefab = Build(spec);
                Debug.Log($"[PixelCity] 樹木を再生成しました: {AssetDatabase.GetAssetPath(prefab)}");
            }
            AssetDatabase.SaveAssets();
        }

        /// <summary>設定値1つ分の樹木を作り、Prefabを返す。</summary>
        public static GameObject Build(TreeSpec spec)
        {
            EnsureMaterials(spec);

            var body = new PixelMeshBuilder(2);
            // 幹・枝と房の芯は、テクスチャの画素数からUVの倍率を決め、1unit＝64ドットを保つ（93×93、110×110 など）。
            // 葉の板は、絵1枚（cardPictureSize）をセル1つに当てるので倍率は付けない。
            body.SetUvScale(SubBark, PixelAssetUtil.UvScaleFor(spec.barkMaterial));
            body.SetUvScale(SubLeafCore, PixelAssetUtil.UvScaleFor(spec.leafMaterial));
            var crown = Crown.From(spec);
            BuildTrunk(spec, body);
            foreach (var branch in spec.branches) BuildBranch(spec, branch, body);
            foreach (var cluster in spec.clusters) BuildCore(spec, cluster, crown, body);

            // 葉の板のサブメッシュ：0＝leafCardMaterial、1〜＝暗さの段（leafCardShadeMaterials。空なら1つだけ）
            var shadeMaterials = spec.leafCardShadeMaterials.FindAll(m => m != null);
            var cards = new PixelMeshBuilder(1 + shadeMaterials.Count);
            if (spec.leafCards)
            {
                for (int i = 0; i < spec.clusters.Count; i++) BuildCards(spec, spec.clusters[i], i, crown, cards);
            }

            string specPath = AssetDatabase.GetAssetPath(spec);
            string folder = Path.GetDirectoryName(specPath).Replace('\\', '/');
            string baseName = spec.name.EndsWith("_Spec") ? spec.name.Substring(0, spec.name.Length - 5) : spec.name;
            var bodyMesh = PixelAssetUtil.SaveMesh(body, $"{folder}/{baseName}_Mesh.asset");
            var cardMesh = PixelAssetUtil.SaveMesh(cards, $"{folder}/{baseName}_LeafCards_Mesh.asset");

            return PixelAssetUtil.SavePrefab($"{PixelAssetUtil.PrefabFolder}/{baseName}.prefab", bodyMesh,
                new[] { spec.barkMaterial, spec.leafMaterial },
                root =>
                {
                    root.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.On;

                    var child = root.transform.Find(LeafCardsChildName);
                    if (child == null)
                    {
                        child = new GameObject(LeafCardsChildName).transform;
                        child.SetParent(root.transform, false);
                    }
                    child.localPosition = Vector3.zero;
                    child.localRotation = Quaternion.identity;
                    child.localScale = Vector3.one;
                    child.gameObject.SetActive(spec.leafCards);

                    var filter = child.GetComponent<MeshFilter>();
                    if (filter == null) filter = child.gameObject.AddComponent<MeshFilter>();
                    var renderer = child.GetComponent<MeshRenderer>();
                    if (renderer == null) renderer = child.gameObject.AddComponent<MeshRenderer>();
                    filter.sharedMesh = cardMesh;
                    var cardMaterials = new List<Material> { spec.leafCardMaterial };
                    cardMaterials.AddRange(shadeMaterials);
                    renderer.sharedMaterials = cardMaterials.ToArray();
                    renderer.shadowCastingMode = spec.leafCardsCastShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                    renderer.receiveShadows = true;
                });
        }

        static void EnsureMaterials(TreeSpec spec)
        {
            bool changed = false;
            if (spec.barkMaterial == null) { spec.barkMaterial = PixelAssetUtil.EnsureLitMaterial("M_TreeBark", "tree_bark_01.png"); changed = true; }
            if (spec.leafMaterial == null) { spec.leafMaterial = PixelAssetUtil.EnsureLitMaterial("M_TreeLeaf", "tree_leaf_01.png"); changed = true; }
            if (spec.leafCardMaterial == null)
            {
                // つやは葉の芯にそろえる
                float smoothness = spec.leafMaterial.HasProperty("_Smoothness") ? spec.leafMaterial.GetFloat("_Smoothness") : 0.1f;
                spec.leafCardMaterial = PixelAssetUtil.EnsureCutoutMaterial("M_TreeLeafCard", "tree_leafcard_01.png", smoothness,
                    PixelTextureImporter.CardAlphaCutoff);
                changed = true;
            }
            if (changed) EditorUtility.SetDirty(spec);
        }

        // ---- 幹と枝 ----

        static void BuildTrunk(TreeSpec spec, PixelMeshBuilder b)
        {
            var rings = spec.trunk;
            float v = 0f;
            for (int k = 0; k + 1 < rings.Count; k++)
            {
                var a = rings[k];
                var c = rings[k + 1];
                var ca = new Vector3(a.offset.x, a.height, a.offset.y);
                var cc = new Vector3(c.offset.x, c.height, c.offset.y);
                float length = Vector3.Distance(ca, cc);
                AddPrismSegment(b, SubBark, ca, cc, a.radius, c.radius, Vector3.forward, spec.trunkSides, v, v + length);
                v += length;
            }
        }

        static void BuildBranch(TreeSpec spec, BranchSpec branch, PixelMeshBuilder b)
        {
            Vector3 start = TrunkCenterAt(spec, branch.startHeight);
            Vector3 dir = branch.tip - start;
            if (dir.sqrMagnitude < 1e-6f) return;
            // 枝の輪切りの基準の向き（枝の向きと水平な方向に直交）
            Vector3 reference = Vector3.Cross(dir.normalized, Vector3.up);
            if (reference.sqrMagnitude < 1e-4f) reference = Vector3.right;
            AddPrismSegment(b, SubBark, start, branch.tip, branch.baseRadius, branch.tipRadius, reference.normalized,
                spec.trunkSides, 0f, dir.magnitude);
        }

        /// <summary>幹の中心線上の、指定した高さの点。</summary>
        static Vector3 TrunkCenterAt(TreeSpec spec, float height)
        {
            var rings = spec.trunk;
            for (int k = 0; k + 1 < rings.Count; k++)
            {
                var a = rings[k];
                var c = rings[k + 1];
                if (height <= c.height || k + 2 == rings.Count)
                {
                    float t = Mathf.InverseLerp(a.height, c.height, height);
                    var off = Vector2.Lerp(a.offset, c.offset, t);
                    return new Vector3(off.x, height, off.y);
                }
            }
            return new Vector3(0f, height, 0f);
        }

        /// <summary>
        /// 角柱の側面1区間（a から c へ、半径 ra から rc へ細くなる）。法線は軸から外向き（丸く見せる）。
        /// UVは 1unit＝64ドット。u は周に沿った長さ、v は軸に沿った長さ。
        /// </summary>
        static void AddPrismSegment(PixelMeshBuilder b, int submesh, Vector3 a, Vector3 c, float ra, float rc,
            Vector3 reference, int sides, float v0, float v1)
        {
            Vector3 axis = (c - a).normalized;
            Vector3 x = Vector3.ProjectOnPlane(reference, axis);
            if (x.sqrMagnitude < 1e-6f) x = Vector3.ProjectOnPlane(Vector3.right, axis);
            x.Normalize();
            Vector3 y = Vector3.Cross(axis, x);

            float sideA = 2f * ra * Mathf.Sin(Mathf.PI / sides);
            float sideC = 2f * rc * Mathf.Sin(Mathf.PI / sides);
            for (int i = 0; i < sides; i++)
            {
                float t0 = 2f * Mathf.PI * i / sides;
                float t1 = 2f * Mathf.PI * (i + 1) / sides;
                Vector3 d0 = Mathf.Cos(t0) * x + Mathf.Sin(t0) * y;
                Vector3 d1 = Mathf.Cos(t1) * x + Mathf.Sin(t1) * y;
                Vector3 mid = (d0 + d1).normalized;
                b.AddQuad(submesh,
                    a + d0 * ra, c + d0 * rc, c + d1 * rc, a + d1 * ra,
                    new Vector2(i * sideA, v0), new Vector2(i * sideC, v1), new Vector2((i + 1) * sideC, v1), new Vector2((i + 1) * sideA, v0),
                    d0, d0, d1, d1, mid);
            }
        }

        // ---- 樹冠全体の楕円体（陰影の法線を寄せる先） ----

        struct Crown
        {
            public Vector3 center;
            public Vector3 radii;
            public float blend;

            public static Crown From(TreeSpec spec)
            {
                var c = new Crown { blend = Mathf.Clamp01(spec.crownNormalBlend), center = spec.crownCenter, radii = spec.crownRadii };
                if (c.radii.x > 1e-4f && c.radii.y > 1e-4f && c.radii.z > 1e-4f) return c;
                // 自動：房の芯の外接する箱（水平の回転は、最も長い半径を全方向にとって安全側に見積もる）
                var min = Vector3.positiveInfinity;
                var max = Vector3.negativeInfinity;
                foreach (var cl in spec.clusters)
                {
                    float h = Mathf.Max(cl.radii.x, cl.radii.z);
                    var ext = new Vector3(h, cl.radii.y, h);
                    min = Vector3.Min(min, cl.center - ext);
                    max = Vector3.Max(max, cl.center + ext);
                }
                if (spec.clusters.Count == 0) { min = Vector3.zero; max = Vector3.one; }
                c.center = (min + max) * 0.5f;
                c.radii = (max - min) * 0.5f;
                return c;
            }

            /// <summary>房ごとの法線 n（点 p）を、樹冠全体の楕円体の法線へ blend の割合だけ寄せる。</summary>
            public Vector3 Blend(Vector3 n, Vector3 p)
            {
                if (blend <= 0f) return n;
                Vector3 d = p - center;
                var g = new Vector3(d.x / (radii.x * radii.x), d.y / (radii.y * radii.y), d.z / (radii.z * radii.z));
                if (g.sqrMagnitude < 1e-8f) return n;
                Vector3 r = Vector3.Lerp(n.normalized, g.normalized, blend);
                return r.sqrMagnitude < 1e-8f ? n : r.normalized;
            }
        }

        // ---- 葉の房の芯 ----

        static void BuildCore(TreeSpec spec, LeafClusterSpec cl, Crown crown, PixelMeshBuilder b)
        {
            int rings = Mathf.Max(3, spec.coreRings);
            int segs = Mathf.Max(5, spec.coreSegments);
            var rot = Quaternion.Euler(0f, cl.yaw, 0f);

            // 単位球の格子点
            Vector3 Unit(int ri, int si)
            {
                float lat = -Mathf.PI * 0.5f + Mathf.PI * ri / rings;
                float lon = 2f * Mathf.PI * si / segs;
                return new Vector3(Mathf.Cos(lat) * Mathf.Cos(lon), Mathf.Sin(lat), Mathf.Cos(lat) * Mathf.Sin(lon));
            }

            for (int ri = 0; ri < rings; ri++)
            {
                for (int si = 0; si < segs; si++)
                {
                    Vector3 u00 = Unit(ri, si), u01 = Unit(ri, si + 1), u10 = Unit(ri + 1, si), u11 = Unit(ri + 1, si + 1);
                    if (ri != 0) AddCoreTriangle(spec, b, cl, crown, rot, u00, u01, u11);          // 南極の帯は三角形1つ
                    if (ri != rings - 1) AddCoreTriangle(spec, b, cl, crown, rot, u00, u11, u10);  // 北極の帯は三角形1つ
                }
            }
        }

        static void AddCoreTriangle(TreeSpec spec, PixelMeshBuilder b, LeafClusterSpec cl, Crown crown, Quaternion rot, Vector3 u0, Vector3 u1, Vector3 u2)
        {
            Vector3 p0 = EllipsoidPoint(cl, rot, u0), p1 = EllipsoidPoint(cl, rot, u1), p2 = EllipsoidPoint(cl, rot, u2);
            Vector3 n0 = EllipsoidNormal(cl, rot, p0), n1 = EllipsoidNormal(cl, rot, p1), n2 = EllipsoidNormal(cl, rot, p2);
            Vector3 face = (n0 + n1 + n2).normalized;
            Vector2 t0, t1, t2;
            if (spec.coreUvMapping == CoreUvMapping.AxisBox)
            {
                t0 = BoxUV(p0, face); t1 = BoxUV(p1, face); t2 = BoxUV(p2, face);
            }
            else
            {
                // 三角形の面そのものに貼る（どの向きの面も1unit＝64ドット）。原点は房の中心（隣の三角形との模様のずれを小さくする）
                Vector3 plane = Vector3.Cross(p1 - p0, p2 - p0);
                if (Vector3.Dot(plane, face) < 0f) plane = -plane;
                plane = plane.sqrMagnitude > 1e-12f ? plane.normalized : face;
                t0 = FaceUV(p0, plane, cl.center); t1 = FaceUV(p1, plane, cl.center); t2 = FaceUV(p2, plane, cl.center);
            }
            b.AddTriangle(SubLeafCore, p0, p1, p2, t0, t1, t2,
                crown.Blend(n0, p0), crown.Blend(n1, p1), crown.Blend(n2, p2), face);
        }

        /// <summary>
        /// 面の向き n の平面に、位置 p を写したUV（1unit＝64ドット）。絵の縦は真上を面に写した向き、
        /// 真上や真下を向いた面では +Z を写した向き。外から見て左右が反転しない向きにする。
        /// </summary>
        static Vector2 FaceUV(Vector3 p, Vector3 n, Vector3 origin)
        {
            Vector3 up = Vector3.ProjectOnPlane(Vector3.up, n);
            if (up.sqrMagnitude < 0.01f) up = Vector3.ProjectOnPlane(Vector3.forward, n);
            up.Normalize();
            Vector3 right = Vector3.Cross(n, up).normalized;
            Vector3 d = p - origin;
            return new Vector2(Vector3.Dot(d, right), Vector3.Dot(d, up));
        }

        static Vector3 EllipsoidPoint(LeafClusterSpec cl, Quaternion rot, Vector3 unit)
        {
            return cl.center + rot * Vector3.Scale(unit, cl.radii);
        }

        /// <summary>楕円体の、点 p での外向きの法線（房の中心から外向き）。</summary>
        static Vector3 EllipsoidNormal(LeafClusterSpec cl, Quaternion rot, Vector3 p)
        {
            Vector3 local = Quaternion.Inverse(rot) * (p - cl.center);
            Vector3 r2 = Vector3.Scale(cl.radii, cl.radii);
            var n = new Vector3(local.x / r2.x, local.y / r2.y, local.z / r2.z);
            if (n.sqrMagnitude < 1e-8f) n = Vector3.up;
            return (rot * n).normalized;
        }

        /// <summary>面の向きに近い軸で、位置からUVを付ける（1unit＝64ドット）。</summary>
        static Vector2 BoxUV(Vector3 p, Vector3 n)
        {
            float ax = Mathf.Abs(n.x), ay = Mathf.Abs(n.y), az = Mathf.Abs(n.z);
            if (ay >= ax && ay >= az) return new Vector2(p.x, p.z);
            if (ax >= az) return new Vector2(n.x > 0 ? p.z : -p.z, p.y);
            return new Vector2(n.z > 0 ? -p.x : p.x, p.y);
        }

        // ---- 葉の板 ----

        static void BuildCards(TreeSpec spec, LeafClusterSpec cl, int clusterIndex, Crown crown, PixelMeshBuilder b)
        {
            var rnd = new System.Random(spec.seed * 7919 + clusterIndex * 101);
            int count = cl.cardCount >= 0 ? cl.cardCount : spec.cardsPerCluster;
            float start = (float)rnd.NextDouble() * 360f;
            for (int i = 0; i < count; i++)
            {
                // 方位は黄金角ずつ回し、仰角は範囲を等分して少しずらす（らせん状に散らす）
                float azimuth = start + i * GoldenAngle;
                float t = (i + 0.2f + 0.6f * (float)rnd.NextDouble()) / count;
                float elevation = Mathf.Lerp(spec.cardElevationRange.x, spec.cardElevationRange.y, t);
                AddCard(spec, cl, crown, azimuth, elevation, rnd, b);
            }
            foreach (var extra in cl.extraCards) AddCard(spec, cl, crown, extra.x, extra.y, rnd, b);
        }

        /// <summary>
        /// 葉の板の暗さの段（サブメッシュの番号）。暗さの段のマテリアルが無ければ0。
        /// 樹冠の楕円体で、板の中心が中心より下にあるほど（shadeByLow）、楕円体の中心に近いほど（shadeByInner）暗い段にする。
        /// 下側：高さ ny（−1＝下端、+1＝上端）が0.3以上で0、−1で1。内側：楕円体の中での距離 ρ が0.9以上で0、0.4以下で1。
        /// 2つのうち大きいほうを段の数で等分する。
        /// </summary>
        static int ShadeLevel(TreeSpec spec, Crown crown, Vector3 p)
        {
            int levels = spec.leafCardShadeMaterials.FindAll(m => m != null).Count;
            if (levels == 0) return 0;
            Vector3 d = p - crown.center;
            var q = new Vector3(d.x / crown.radii.x, d.y / crown.radii.y, d.z / crown.radii.z);
            float low = Mathf.Clamp01((0.3f - q.y) / 1.3f) * spec.shadeByLow;
            float inner = Mathf.Clamp01((0.9f - q.magnitude) / 0.5f) * spec.shadeByInner;
            float score = Mathf.Max(low, inner);
            return Mathf.Min(levels, Mathf.FloorToInt(score * (levels + 1)));
        }

        /// <summary>方位（0°＝+Z、90°＝+X）と仰角の方向に、葉の板を1枚差し込む。</summary>
        static void AddCard(TreeSpec spec, LeafClusterSpec cl, Crown crown, float azimuth, float elevation, System.Random rnd, PixelMeshBuilder b)
        {
            var rot = Quaternion.Euler(0f, cl.yaw, 0f);
            Vector3 dir = Quaternion.Euler(-elevation, azimuth, 0f) * Vector3.forward;

            // 芯の表面の点と、そこでの外向きの法線
            Vector3 local = Quaternion.Inverse(rot) * dir;
            var scaled = new Vector3(local.x / cl.radii.x, local.y / cl.radii.y, local.z / cl.radii.z);
            Vector3 surface = cl.center + rot * (local / scaled.magnitude);
            Vector3 normal = EllipsoidNormal(cl, rot, surface);

            Vector3 horizontal = new Vector3(normal.x, 0f, normal.z);
            if (horizontal.sqrMagnitude < 1e-4f) horizontal = new Vector3(dir.x, 0f, dir.z);
            if (horizontal.sqrMagnitude < 1e-4f) horizontal = Vector3.forward;
            horizontal.Normalize();

            float picture = spec.cardPictureSize;
            float foliage = spec.cardFoliageRadius * picture; // 絵の中心から葉先までの長さ
            float protrusion = spec.cardProtrusion + ((float)rnd.NextDouble() * 2f - 1f) * spec.cardProtrusionJitter;
            float size = Mathf.Min(spec.cardSize, picture);

            Vector3 right, up, faceNormal, pictureCenter;
            Vector2 windowDir; // 板が絵より小さいときに使う部分の向き（絵の中心から見た、面の中の2次元の向き）
            if (spec.cardOrientation == LeafCardOrientation.Radial)
            {
                // 縦向きの板。面は「外向きの法線の水平成分」と「真上」を含む（房の中心を通る）
                right = horizontal;
                up = Vector3.up;
                faceNormal = Vector3.Cross(right, up);
                // 外向きの法線を、板の面の中の向きにする
                var n2 = new Vector2(Vector3.Dot(normal, right), Vector3.Dot(normal, up));
                if (n2.sqrMagnitude < 1e-6f) n2 = Vector2.up;
                n2.Normalize();
                Vector3 inPlaneNormal = (right * n2.x + up * n2.y).normalized;
                // 葉の範囲の端が、芯の表面から protrusion だけ外に出る位置
                pictureCenter = surface + inPlaneNormal * (protrusion - foliage);
                windowDir = n2;
            }
            else
            {
                // 面を外へ向けた板。絵の縦は、真上を板の面に写した向き（絵は外向きの軸のまわりに回さない）
                // 上半分の板（面が水平より上を向く板）は、面の向きが cardFacingMinElevation より下なら、方位を変えずに上へ傾ける（位置は変えない）。
                // 下半分の板は傾けない（傾けると、板の下半分が房の下へ垂れた平らな板に見えるため）
                faceNormal = normal;
                float facingElevation = Mathf.Asin(Mathf.Clamp(normal.y, -1f, 1f)) * Mathf.Rad2Deg;
                if (facingElevation >= 0f && facingElevation < spec.cardFacingMinElevation)
                {
                    float e = spec.cardFacingMinElevation * Mathf.Deg2Rad;
                    faceNormal = (horizontal * Mathf.Cos(e) + Vector3.up * Mathf.Sin(e)).normalized;
                }
                right = Vector3.Cross(Vector3.up, faceNormal);
                if (right.sqrMagnitude < 1e-4f) right = Vector3.Cross(Vector3.up, horizontal);
                right.Normalize();
                up = Vector3.Cross(faceNormal, right).normalized;
                // 板を芯の中へ沈める深さ：板を真横から見たとき、葉先が芯の輪郭から protrusion だけ出る深さ
                float r = Vector3.Distance(surface, cl.center);
                float reach = (r + protrusion) * (r + protrusion) - foliage * foliage;
                float depth = r - Mathf.Sqrt(Mathf.Max(reach, 0.04f * r * r)); // 房が小さすぎるときは中心の手前で止める
                pictureCenter = surface - normal * depth;
                float a = rnd.Next(8) * Mathf.PI * 0.25f;
                windowDir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            }

            // 板が絵より小さいときは、絵のうち windowDir の側の端の部分だけを使う（板の中心をその分ずらす）
            Vector2 windowOffset = windowDir * ((picture - size) * 0.5f);
            Vector3 center = pictureCenter + right * windowOffset.x + up * windowOffset.y;
            float h = size * 0.5f;

            // UV：絵の種類（横に並んだ何枚目か）と、左右の反転
            int variants = Mathf.Max(1, spec.cardVariants);
            int variant = rnd.Next(variants);
            bool mirror = rnd.Next(2) == 1;
            float cellW = 1f / variants;
            // 窓の範囲（絵の中の 0〜1）
            float wx0 = 0.5f + (windowOffset.x - h) / picture, wx1 = 0.5f + (windowOffset.x + h) / picture;
            float wy0 = 0.5f + (windowOffset.y - h) / picture, wy1 = 0.5f + (windowOffset.y + h) / picture;
            float U(float x) => (variant + (mirror ? 1f - x : x)) * cellW;

            Vector3 p0 = center - right * h - up * h;
            Vector3 p1 = center - right * h + up * h;
            Vector3 p2 = center + right * h + up * h;
            Vector3 p3 = center + right * h - up * h;
            b.AddQuad(ShadeLevel(spec, crown, center), p0, p1, p2, p3,
                new Vector2(U(wx0), wy0), new Vector2(U(wx0), wy1), new Vector2(U(wx1), wy1), new Vector2(U(wx1), wy0),
                crown.Blend(EllipsoidNormal(cl, rot, p0), p0), crown.Blend(EllipsoidNormal(cl, rot, p1), p1),
                crown.Blend(EllipsoidNormal(cl, rot, p2), p2), crown.Blend(EllipsoidNormal(cl, rot, p3), p3),
                faceNormal);
        }
    }
}
