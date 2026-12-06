using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// HouseSpec（設定値）から住宅の形を作る。Phase 1の住宅1軒分の作りで、汎用の建物エディターではない。
    /// 生成したメッシュは「（設定値の名前）_Mesh.asset」に上書きし、Prefabs/ のPrefabを更新する。
    /// サブメッシュの順番：0 外壁、1 屋根、2 縁材、3 窓、4 ドア、5 石材（基礎と玄関の踏み段）。Prefabのマテリアルもこの順。
    /// </summary>
    public static class HouseBuilder
    {
        public const int SubWall = 0;
        public const int SubRoof = 1;
        public const int SubTrim = 2;
        public const int SubWindow = 3;
        public const int SubDoor = 4;
        public const int SubStone = 5;
        const int SubmeshCount = 6;

        /// <summary>壁1面の座標系。外から見て左下が origin、右向きが right。</summary>
        struct Wall
        {
            public Vector3 origin;
            public Vector3 right;
            public Vector3 normal;
            public float length;
            public float uOffset; // 外周に沿ったUVの開始位置（角でレンガの模様をつなぐため）

            public Vector3 Point(float s, float y) => origin + right * s + Vector3.up * y;
        }

        /// <summary>壁の上の長方形（s：壁に沿った位置、y：高さ）。</summary>
        struct WallRect
        {
            public float s0, s1, y0, y1;

            public bool Contains(float s, float y) => s > s0 && s < s1 && y > y0 && y < y1;
        }

        /// <summary>屋根の寸法から求める値。</summary>
        struct RoofFrame
        {
            public float pitch;     // 勾配（高さ÷水平距離）
            public float cos;       // 屋根面の傾きの cos
            public float thickness; // 屋根板の厚みを鉛直方向に直した値
            public float ridgeBottom;
            public float RidgeTop => ridgeBottom + thickness;

            public static RoofFrame From(HouseSpec s)
            {
                var f = new RoofFrame();
                f.pitch = s.roofRise / (s.depth * 0.5f);
                f.cos = 1f / Mathf.Sqrt(1f + f.pitch * f.pitch);
                f.thickness = s.roofThickness / f.cos;
                f.ridgeBottom = s.WallTop + s.roofRise;
                return f;
            }
        }

        [MenuItem("PixelCity/住宅を再生成")]
        public static void RegenerateAll()
        {
            var guids = AssetDatabase.FindAssets("t:HouseSpec", new[] { "Assets/PixelCity" });
            if (guids.Length == 0)
            {
                Debug.LogWarning("[PixelCity] HouseSpec が見つかりません");
                return;
            }

            foreach (var guid in guids)
            {
                var spec = AssetDatabase.LoadAssetAtPath<HouseSpec>(AssetDatabase.GUIDToAssetPath(guid));
                var prefab = Build(spec);
                Debug.Log($"[PixelCity] 住宅を再生成しました: {AssetDatabase.GetAssetPath(prefab)}");
            }
            AssetDatabase.SaveAssets();
        }

        /// <summary>設定値1つ分の住宅を作り、Prefabを返す。</summary>
        public static GameObject Build(HouseSpec spec)
        {
            if (spec.roofShape != RoofShape.Gable)
                throw new NotSupportedException($"未対応の屋根の形です: {spec.roofShape}");

            if (spec.stoneMaterial == null)
            {
                spec.stoneMaterial = PixelAssetUtil.EnsureLitMaterial("M_StoneBlock", "stone_block_02_hi.png");
                EditorUtility.SetDirty(spec);
            }

            var b = new PixelMeshBuilder(SubmeshCount);
            // タイル素材（外壁・煙突のレンガ、屋根の瓦、縁材、石材）は、テクスチャの画素数からUVの倍率を決め、1unit＝128ドット（標準）を保つ。
            // 縦と横で画素数が違う画像（112×128 など）は、縦横で別の倍率になる。窓とドアは部品の大きさ＝画像の大きさなので倍率を付けない。
            b.SetUvScale(SubWall, PixelAssetUtil.UvScaleFor(spec.wallMaterial));
            b.SetUvScale(SubRoof, PixelAssetUtil.UvScaleFor(spec.roofMaterial));
            b.SetUvScale(SubTrim, PixelAssetUtil.UvScaleFor(spec.trimMaterial));
            b.SetUvScale(SubStone, PixelAssetUtil.UvScaleFor(spec.stoneMaterial));
            BuildFoundation(spec, b);
            foreach (WallSide side in Enum.GetValues(typeof(WallSide))) BuildWall(spec, side, b);
            BuildGableRoof(spec, b);
            if (spec.chimney) BuildChimney(spec, b);

            string specPath = AssetDatabase.GetAssetPath(spec);
            string folder = Path.GetDirectoryName(specPath).Replace('\\', '/');
            string baseName = spec.name.EndsWith("_Spec") ? spec.name.Substring(0, spec.name.Length - 5) : spec.name;
            var mesh = PixelAssetUtil.SaveMesh(b, $"{folder}/{baseName}_Mesh.asset");
            var materials = new[] { spec.wallMaterial, spec.roofMaterial, spec.trimMaterial, spec.windowMaterial, spec.doorMaterial, spec.stoneMaterial };
            return PixelAssetUtil.SavePrefab($"{PixelAssetUtil.PrefabFolder}/{baseName}.prefab", mesh, materials);
        }

        static Wall GetWall(HouseSpec s, WallSide side)
        {
            float hw = s.width * 0.5f;
            float hd = s.depth * 0.5f;
            switch (side)
            {
                case WallSide.Front:
                    return new Wall { origin = new Vector3(-hw, 0f, -hd), right = Vector3.right, normal = Vector3.back, length = s.width, uOffset = 0f };
                case WallSide.Right:
                    return new Wall { origin = new Vector3(hw, 0f, -hd), right = Vector3.forward, normal = Vector3.right, length = s.depth, uOffset = s.width };
                case WallSide.Back:
                    return new Wall { origin = new Vector3(hw, 0f, hd), right = Vector3.left, normal = Vector3.forward, length = s.width, uOffset = s.width + s.depth };
                default:
                    return new Wall { origin = new Vector3(-hw, 0f, hd), right = Vector3.back, normal = Vector3.left, length = s.depth, uOffset = 2f * s.width + s.depth };
            }
        }

        static WallRect OpeningRect(HouseSpec s, OpeningSpec o)
        {
            float floorBase = s.foundationHeight + o.floor * s.floorHeight;
            Vector2 size = o.kind == OpeningKind.Door ? s.doorSize : s.windowSize;
            float y0 = o.kind == OpeningKind.Door ? floorBase : floorBase + s.windowSillHeight;
            return new WallRect { s0 = o.center - size.x * 0.5f, s1 = o.center + size.x * 0.5f, y0 = y0, y1 = y0 + size.y };
        }

        static void BuildFoundation(HouseSpec s, PixelMeshBuilder b)
        {
            float o = s.foundationOutset;
            var min = new Vector3(-s.width * 0.5f - o, 0f, -s.depth * 0.5f - o);
            var max = new Vector3(s.width * 0.5f + o, s.foundationHeight, s.depth * 0.5f + o);
            b.AddBox(SubStone, min, max, BoxFaces.Sides | BoxFaces.Top);
        }

        static void BuildWall(HouseSpec s, WallSide side, PixelMeshBuilder b)
        {
            var w = GetWall(s, side);
            float bottom = s.foundationHeight;
            float top = s.WallTop;

            var openings = new List<(OpeningSpec spec, WallRect rect)>();
            foreach (var o in s.openings.Where(o => o.wall == side))
            {
                var r = OpeningRect(s, o);
                if (r.s0 < 0f || r.s1 > w.length || r.y0 < bottom || r.y1 > top)
                    Debug.LogWarning($"[PixelCity] 開口部が壁からはみ出しています: {side} {o.floor}階 {o.kind} 中心{o.center}");
                openings.Add((o, r));
            }

            // 開口部の辺で壁を格子に分け、穴でないところだけ面を作る
            var xs = new List<float> { 0f, w.length };
            var ys = new List<float> { bottom, top };
            foreach (var (_, r) in openings)
            {
                xs.Add(Mathf.Clamp(r.s0, 0f, w.length));
                xs.Add(Mathf.Clamp(r.s1, 0f, w.length));
                ys.Add(Mathf.Clamp(r.y0, bottom, top));
                ys.Add(Mathf.Clamp(r.y1, bottom, top));
            }
            xs = xs.Distinct().OrderBy(v => v).ToList();
            ys = ys.Distinct().OrderBy(v => v).ToList();

            for (int i = 0; i < xs.Count - 1; i++)
            {
                for (int j = 0; j < ys.Count - 1; j++)
                {
                    float sw = xs[i + 1] - xs[i];
                    float sh = ys[j + 1] - ys[j];
                    if (sw < 1e-5f || sh < 1e-5f) continue;
                    float cs = (xs[i] + xs[i + 1]) * 0.5f;
                    float cy = (ys[j] + ys[j + 1]) * 0.5f;
                    if (openings.Any(o => o.rect.Contains(cs, cy))) continue;
                    b.AddRect(SubWall, w.Point(xs[i], ys[j]), w.right * sw, Vector3.up * sh,
                        new Vector2(w.uOffset + xs[i], ys[j]), w.normal);
                }
            }

            // 妻側（Left・Right）は屋根の下に三角形の壁を足す
            if (side == WallSide.Left || side == WallSide.Right)
            {
                float peak = top + s.roofRise;
                b.AddTriangle(SubWall,
                    w.Point(0f, top), w.Point(w.length * 0.5f, peak), w.Point(w.length, top),
                    new Vector2(w.uOffset, top), new Vector2(w.uOffset + w.length * 0.5f, peak), new Vector2(w.uOffset + w.length, top),
                    w.normal);
            }

            foreach (var (o, r) in openings) BuildOpening(s, w, o, r, b);
        }

        static void BuildOpening(HouseSpec s, Wall w, OpeningSpec o, WallRect r, PixelMeshBuilder b)
        {
            float d = s.recessDepth;
            Vector3 inward = -w.normal * d;
            float width = r.s1 - r.s0;
            float height = r.y1 - r.y0;

            // へこみの内側の面（窓の奥行き）。ドアの下は基礎の上面がそのまま見えるので作らない
            if (o.kind == OpeningKind.Window)
                b.AddRect(SubTrim, w.Point(r.s0, r.y0), w.right * width, inward, new Vector2(r.s0, 0f), Vector3.up);
            b.AddRect(SubTrim, w.Point(r.s0, r.y1), w.right * width, inward, new Vector2(r.s0, 0f), Vector3.down);
            b.AddRect(SubTrim, w.Point(r.s0, r.y0), inward, Vector3.up * height, new Vector2(0f, r.y0), w.right);
            b.AddRect(SubTrim, w.Point(r.s1, r.y0), inward, Vector3.up * height, new Vector2(0f, r.y0), -w.right);

            // 窓・ドアの絵。部品の大きさ＝画像の大きさなので、UVは0〜1をそのまま使う
            int sub = o.kind == OpeningKind.Door ? SubDoor : SubWindow;
            Vector3 p0 = w.Point(r.s0, r.y0) + inward;
            b.AddQuad(sub,
                p0, p0 + Vector3.up * height, p0 + Vector3.up * height + w.right * width, p0 + w.right * width,
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f),
                w.normal);

            BoxFaces exceptWallSide = BoxFaces.All & ~PixelMeshBuilder.FaceFor(-w.normal);
            float e = s.sillExtension;
            if (o.kind == OpeningKind.Window)
            {
                // 窓台
                Vector3 a = w.Point(r.s0 - e, r.y0 - s.sillThickness) + w.normal * s.sillProjection;
                Vector3 c = w.Point(r.s1 + e, r.y0);
                b.AddBox(SubTrim, Vector3.Min(a, c), Vector3.Max(a, c), exceptWallSide);
            }
            else
            {
                // ドアの前の段（基礎の外側から始め、基礎の上面と重ならないようにする）。
                // 上の段ほど壁に近い。段の高さは基礎の高さを段の数で等分し、1段ごとに doorStepDepth だけ前へ出す
                int steps = Mathf.Max(1, s.doorStepCount);
                for (int k = 0; k < steps; k++)
                {
                    float top = s.foundationHeight * (steps - k) / steps;
                    float near = s.foundationOutset + s.doorStepDepth * k;
                    Vector3 a = w.Point(r.s0 - e, 0f) + w.normal * near;
                    Vector3 c = w.Point(r.s1 + e, top) + w.normal * (near + s.doorStepDepth);
                    b.AddBox(SubStone, Vector3.Min(a, c), Vector3.Max(a, c), exceptWallSide & ~BoxFaces.Bottom & ~BoxFaces.Top);
                    AddTread(b, w, r.s0 - e, r.s1 + e, top, near, near + s.doorStepDepth);
                }
            }
        }

        /// <summary>
        /// 踏み面（段の上面）。石積みの絵（stone_block_02_hi）は石1段が16ドット（0.125unit）で、各段の一番下の行が目地。
        /// 位置からUVを付けると、目地の線が踏み面の途中に半端に出るため、
        /// 踏み面の奥（壁側）の端が目地の行になるように貼る（奥行き0.125unit＝16ドットなら、石1段がちょうど踏み面に収まる）。
        /// </summary>
        static void AddTread(PixelMeshBuilder b, Wall w, float s0, float s1, float y, float nearWall, float farWall)
        {
            const float dot = 1f / PixelAssetUtil.DotsPerUnit;
            float vBack = dot;                        // 奥の端の行＝0行目（目地）
            float vFront = vBack - (farWall - nearWall);
            Vector3 frontL = w.Point(s0, y) + w.normal * farWall, frontR = w.Point(s1, y) + w.normal * farWall;
            Vector3 backL = w.Point(s0, y) + w.normal * nearWall, backR = w.Point(s1, y) + w.normal * nearWall;
            b.AddQuad(SubStone, frontL, backL, backR, frontR,
                new Vector2(w.uOffset + s0, vFront), new Vector2(w.uOffset + s0, vBack),
                new Vector2(w.uOffset + s1, vBack), new Vector2(w.uOffset + s1, vFront),
                Vector3.up);
        }

        static void BuildGableRoof(HouseSpec s, PixelMeshBuilder b)
        {
            var f = RoofFrame.From(s);
            float hw = s.width * 0.5f;
            float hd = s.depth * 0.5f;
            float x0 = -hw - s.vergeOverhang;
            float x1 = hw + s.vergeOverhang;
            float zEave = hd + s.eaveOverhang;
            float yEave = s.WallTop - s.eaveOverhang * f.pitch; // 軒先での屋根板の下面
            float slopeLength = zEave / f.cos;
            Vector3 lift = Vector3.up * f.thickness;

            for (int sign = -1; sign <= 1; sign += 2) // -1：表側（-Z）、+1：裏側（+Z）
            {
                float ze = sign * zEave;
                Vector3 topNormal = new Vector3(0f, 1f, sign * f.pitch).normalized;
                var eaveL = new Vector3(x0, yEave, ze);
                var eaveR = new Vector3(x1, yEave, ze);
                var ridgeL = new Vector3(x0, f.ridgeBottom, 0f);
                var ridgeR = new Vector3(x1, f.ridgeBottom, 0f);

                // 外から見て右向きにUの値が増えるようにする（表側は +X、裏側は -X）
                float U(float x) => -sign * x;

                // 屋根の上面（瓦）。V は軒先から棟へ向かう屋根面上の距離
                b.AddQuad(SubRoof, eaveL + lift, ridgeL + lift, ridgeR + lift, eaveR + lift,
                    new Vector2(U(x0), 0f), new Vector2(U(x0), slopeLength), new Vector2(U(x1), slopeLength), new Vector2(U(x1), 0f),
                    topNormal);
                // 軒裏
                b.AddQuad(SubTrim, eaveL, ridgeL, ridgeR, eaveR,
                    new Vector2(x0, 0f), new Vector2(x0, slopeLength), new Vector2(x1, slopeLength), new Vector2(x1, 0f),
                    -topNormal);
                // 軒先の小口（鼻隠し）
                b.AddQuad(SubTrim, eaveL, eaveL + lift, eaveR + lift, eaveR,
                    new Vector2(U(x0), yEave), new Vector2(U(x0), yEave + f.thickness), new Vector2(U(x1), yEave + f.thickness), new Vector2(U(x1), yEave),
                    new Vector3(0f, 0f, sign));
                // 妻側の小口（破風）
                foreach (float x in new[] { x0, x1 })
                {
                    var ea = new Vector3(x, yEave, ze);
                    var ri = new Vector3(x, f.ridgeBottom, 0f);
                    b.AddQuad(SubTrim, ea, ea + lift, ri + lift, ri,
                        new Vector2(ze, yEave), new Vector2(ze, yEave + f.thickness), new Vector2(0f, f.RidgeTop), new Vector2(0f, f.ridgeBottom),
                        new Vector3(Mathf.Sign(x), 0f, 0f));
                }
            }

            // 棟の上の部材。破風の面と重ならないよう、両端を 1/64unit（1マス128ドットで2ドット）外へ出す
            float c = s.ridgeCapSize * 0.5f;
            const float px = 1f / 64f;
            b.AddBox(SubRoof, new Vector3(x0 - px, f.RidgeTop - c, -c), new Vector3(x1 + px, f.RidgeTop + c, c), BoxFaces.All & ~BoxFaces.Bottom);
        }

        static void BuildChimney(HouseSpec s, PixelMeshBuilder b)
        {
            var f = RoofFrame.From(s);
            float half = s.chimneySize * 0.5f;
            float topY = Mathf.Ceil((f.RidgeTop + s.chimneyAboveRidge) * 16f) / 16f; // 4ドット単位に切り上げ
            Vector2 c = s.chimneyPosition;

            // 下端は屋根の中（外壁の上端）から始める
            b.AddBox(SubWall, new Vector3(c.x - half, s.WallTop, c.y - half), new Vector3(c.x + half, topY, c.y + half), BoxFaces.Sides);
            // 笠石
            const float lip = 0.03125f;
            b.AddBox(SubTrim, new Vector3(c.x - half - lip, topY, c.y - half - lip), new Vector3(c.x + half + lip, topY + 0.0625f, c.y + half + lip));
        }
    }
}
