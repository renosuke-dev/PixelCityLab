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
    /// サブメッシュの順番：0 外壁、1 屋根（瓦の段・棟瓦）、2 縁材、3 窓、4 ドア、5 石材（基礎と玄関の踏み段）、
    /// 6 煙道の内側の上の帯、7 煙道の奥・チムニーポットの内側、8 チムニーポット。Prefabのマテリアルもこの順。
    /// </summary>
    public static class HouseBuilder
    {
        public const int SubWall = 0;
        public const int SubRoof = 1;
        public const int SubTrim = 2;
        public const int SubWindow = 3;
        public const int SubDoor = 4;
        public const int SubStone = 5;
        public const int SubFlue = 6;
        public const int SubFlueDeep = 7;
        public const int SubPot = 8;
        const int SubmeshCount = 9;

        const float Dot = 1f / PixelAssetUtil.DotsPerUnit;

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
            // 2026-12-07 煙突の煙道とチムニーポット。今あるテクスチャに色を掛けて使う（新しい絵は作らない）
            if (spec.flueMaterial == null)
            {
                spec.flueMaterial = PixelAssetUtil.EnsureLitMaterial("M_ChimneyFlue", "wall_brick_02_hi.png", new Color(0.30f, 0.30f, 0.30f));
                EditorUtility.SetDirty(spec);
            }
            if (spec.flueDeepMaterial == null)
            {
                spec.flueDeepMaterial = PixelAssetUtil.EnsureLitMaterial("M_ChimneyFlueDeep", "wall_brick_02_hi.png", new Color(0.08f, 0.08f, 0.08f));
                EditorUtility.SetDirty(spec);
            }
            if (spec.potMaterial == null)
            {
                spec.potMaterial = PixelAssetUtil.EnsureLitMaterial("M_ChimneyPot", "trim_02.png", new Color(0.72f, 0.47f, 0.36f));
                EditorUtility.SetDirty(spec);
            }

            var b = new PixelMeshBuilder(SubmeshCount);
            // タイル素材（外壁・煙突のレンガ、屋根の瓦、縁材、石材）は、テクスチャの画素数からUVの倍率を決め、1unit＝128ドット（標準）を保つ。
            // 縦と横で画素数が違う画像（112×128 など）は、縦横で別の倍率になる。窓とドアは部品の大きさ＝画像の大きさなので倍率を付けない。
            b.SetUvScale(SubWall, PixelAssetUtil.UvScaleFor(spec.wallMaterial));
            b.SetUvScale(SubRoof, PixelAssetUtil.UvScaleFor(spec.roofMaterial));
            b.SetUvScale(SubTrim, PixelAssetUtil.UvScaleFor(spec.trimMaterial));
            b.SetUvScale(SubStone, PixelAssetUtil.UvScaleFor(spec.stoneMaterial));
            b.SetUvScale(SubFlue, PixelAssetUtil.UvScaleFor(spec.flueMaterial));
            b.SetUvScale(SubFlueDeep, PixelAssetUtil.UvScaleFor(spec.flueDeepMaterial));
            b.SetUvScale(SubPot, PixelAssetUtil.UvScaleFor(spec.potMaterial));
            BuildFoundation(spec, b);
            foreach (WallSide side in Enum.GetValues(typeof(WallSide))) BuildWall(spec, side, b);
            BuildGableRoof(spec, b);
            if (spec.chimney) BuildChimney(spec, b);

            string specPath = AssetDatabase.GetAssetPath(spec);
            string folder = Path.GetDirectoryName(specPath).Replace('\\', '/');
            string baseName = spec.name.EndsWith("_Spec") ? spec.name.Substring(0, spec.name.Length - 5) : spec.name;
            var mesh = PixelAssetUtil.SaveMesh(b, $"{folder}/{baseName}_Mesh.asset");
            var materials = new[] { spec.wallMaterial, spec.roofMaterial, spec.trimMaterial, spec.windowMaterial, spec.doorMaterial, spec.stoneMaterial,
                spec.flueMaterial, spec.flueDeepMaterial, spec.potMaterial };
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

                // 屋根の上面は、屋根板（下地）の上にのせる瓦の段（2026-12-07。前は瓦の絵を貼った1枚の面）
                BuildTileCourses(s, b, sign, new Vector3(0f, yEave + f.thickness, ze), topNormal, f, x0, x1, slopeLength);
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

            // 棟瓦（2026-12-07。前は棟の上の角材）。瓦の段と同じだけ破風より外へ出す
            BuildRidgeTiles(s, f, b, x0 - s.tileOverhang, x1 + s.tileOverhang);
        }

        /// <summary>
        /// 瓦の段。屋根板（下地）の上面の上に、段ごとの板をのせる。
        /// 各段は、下の端（軒側）が tileThickness＋tileLift、上の端（棟側）が tileThickness の高さで、
        /// 上の段の下の端の下へ潜る形になる（段の境目に、瓦の端の面と陰ができる）。
        /// 段の境目は、瓦の絵の段の境目（各段の一番下の隙間の行）に合わせる：V＝軒先の瓦の端からの、屋根面に沿った距離。
        /// 軒先と妻側では、瓦を下地より tileOverhang だけ外へ出し、端の面（瓦の厚みと段の形）を作る。
        /// origin：軒先での下地の上面（X＝0）、nB：下地の上面の法線。
        /// </summary>
        static void BuildTileCourses(HouseSpec s, PixelMeshBuilder b, int sign, Vector3 origin, Vector3 nB, RoofFrame f,
            float x0, float x1, float slopeLength)
        {
            Vector3 d = new Vector3(0f, f.pitch, -sign).normalized; // 屋根面に沿って棟へ向かう向き
            float L = Mathf.Max(s.tileCourse, 0.01f);
            float h = Mathf.Max(s.tileLift, 0f);
            float tb = Mathf.Max(s.tileThickness, 0f);
            float o = Mathf.Max(s.tileOverhang, 0f);
            float xa = x0 - o, xb = x1 + o;
            float s0 = -o;          // 軒先の瓦の端（下地の端より o だけ外）
            float sEnd = slopeLength; // 棟の線
            Vector3 P(float x, float sAlong, float n) => origin + Vector3.right * x + d * sAlong + nB * n;
            float U(float x) => -sign * x;
            float V(float sAlong) => sAlong - s0;
            // 段の上面の法線。本当の傾き（下地より少しゆるい）から、屋根の面の向きへ tileNormalToRoof だけ寄せる
            Vector3 nCourse = Vector3.Slerp((nB * L + d * h).normalized, nB, Mathf.Clamp01(s.tileNormalToRoof));

            float lastTop = tb;
            for (int k = 0; s0 + k * L < sEnd - 1e-5f; k++)
            {
                float sk = s0 + k * L;
                float sk1 = Mathf.Min(sk + L, sEnd);
                float nLo = tb + h;                           // 下の端の高さ
                float nHi = tb + h * (1f - (sk1 - sk) / L);   // 上の端の高さ（いちばん上の段が途中で終わるときは高め）
                lastTop = nHi;

                // 上面
                b.AddQuad(SubRoof, P(xa, sk, nLo), P(xa, sk1, nHi), P(xb, sk1, nHi), P(xb, sk, nLo),
                    new Vector2(U(xa), V(sk)), new Vector2(U(xa), V(sk1)), new Vector2(U(xb), V(sk1)), new Vector2(U(xb), V(sk)), nCourse);

                // 瓦の端（段の下の端の面。軒側を向く）。絵はその段の1行目から上（隙間の行の上）を使い、縦の継ぎ目で1枚ずつに見せる
                float nBelow = k == 0 ? 0f : tb;
                float vr0 = V(sk) + Dot, vr1 = vr0 + (nLo - nBelow);
                b.AddQuad(SubRoof, P(xa, sk, nBelow), P(xa, sk, nLo), P(xb, sk, nLo), P(xb, sk, nBelow),
                    new Vector2(U(xa), vr0), new Vector2(U(xa), vr1), new Vector2(U(xb), vr1), new Vector2(U(xb), vr0), -d);

                // 妻側の端の面。V は上面と同じにして、段の並びが端にも出るようにする
                foreach (var (x, side) in new[] { (xa, -1f), (xb, 1f) })
                {
                    b.AddQuad(SubRoof, P(x, sk, 0f), P(x, sk, nLo), P(x, sk1, nHi), P(x, sk1, 0f),
                        new Vector2(0f, V(sk)), new Vector2(nLo, V(sk)), new Vector2(nHi, V(sk1)), new Vector2(0f, V(sk1)),
                        Vector3.right * side);
                }
            }

            // 棟側の端（棟瓦の下に隠れる）
            b.AddQuad(SubRoof, P(xa, sEnd, 0f), P(xa, sEnd, lastTop), P(xb, sEnd, lastTop), P(xb, sEnd, 0f),
                new Vector2(U(xa), V(sEnd)), new Vector2(U(xa), V(sEnd) + lastTop), new Vector2(U(xb), V(sEnd) + lastTop), new Vector2(U(xb), V(sEnd)), d);
            // 下地より外へ出した瓦の裏（軒先と、妻側の左右）
            b.AddQuad(SubRoof, P(xa, s0, 0f), P(xa, 0f, 0f), P(xb, 0f, 0f), P(xb, s0, 0f),
                new Vector2(U(xa), V(s0)), new Vector2(U(xa), V(0f)), new Vector2(U(xb), V(0f)), new Vector2(U(xb), V(s0)), -nB);
            foreach (var (xi, xo) in new[] { (x0, xa), (x1, xb) })
            {
                b.AddQuad(SubRoof, P(xo, 0f, 0f), P(xo, sEnd, 0f), P(xi, sEnd, 0f), P(xi, 0f, 0f),
                    new Vector2(U(xo), V(0f)), new Vector2(U(xo), V(sEnd)), new Vector2(U(xi), V(sEnd)), new Vector2(U(xi), V(0f)), -nB);
            }
        }

        /// <summary>
        /// 棟瓦。山形（頂部から左右へ下がる斜面と、その縁から下へ垂れる厚み）の瓦を、棟に沿って1枚ずつ並べる。
        /// 棟の長さを ridgeTileLength に近い同じ長さで等分する。各瓦は -X 側の端を ridgeTileLift だけ持ち上げ、
        /// 前の瓦の上に重なる形にする（端の面が1枚ずつの区切りに見える）。
        /// 絵は瓦の絵の奇数段（縦の継ぎ目が、16で割った余り15の列）の1〜15行目を使い、継ぎ目が各瓦の +X 側の端に来るようにする。
        /// 1枚ごとに絵の列をずらし、瓦ごとの色の違いを出す。
        /// </summary>
        static void BuildRidgeTiles(HouseSpec s, RoofFrame f, PixelMeshBuilder b, float xa, float xb)
        {
            float hw = s.ridgeTileWidth * 0.5f;
            float tileTop = (Mathf.Max(s.tileThickness, 0f) + Mathf.Max(s.tileLift, 0f)) / f.cos; // 瓦の段のいちばん高い所（鉛直）
            float ySkirt = f.RidgeTop - f.pitch * hw;          // 縁から垂れる部分の下端（下地の上面。瓦の段の中に埋まる）
            float yEdge = ySkirt + tileTop;                      // 斜面の下の縁（瓦の段の上にのる）
            float yApex = Mathf.Max(f.RidgeTop + s.ridgeTileHeight, yEdge + Dot);
            int count = Mathf.Max(1, Mathf.RoundToInt((xb - xa) / Mathf.Max(s.ridgeTileLength, 0.01f)));
            float len = (xb - xa) / count;
            float lift = Mathf.Max(s.ridgeTileLift, 0f);
            float uL = 16f * Dot;

            for (int i = 0; i < count; i++)
            {
                float xs = xa + i * len, xe = xs + len;
                int course = 2 * (i % 8) + 1;
                float u0 = 16f * ((i * 5) % 16) * Dot;
                float vEdge = (16f * course + 1f) * Dot, vApex = (16f * course + 15f) * Dot;
                Vector2 Uv(float x, float v) => new Vector2(u0 + (x - xs) / len * uL, v);
                // 端の面の絵：Z を横、高さを縦に
                Vector2 Ue(float z, float y) => new Vector2(u0 + (z + hw) / (2f * hw) * uL, vEdge + (y - ySkirt));

                for (int sd = -1; sd <= 1; sd += 2)
                {
                    float z = sd * hw;
                    var a0 = new Vector3(xs, yEdge + lift, z); var a1 = new Vector3(xs, yApex + lift, 0f);
                    var e1 = new Vector3(xe, yApex, 0f); var e0 = new Vector3(xe, yEdge, z);
                    // 斜面
                    b.AddQuadFacing(SubRoof, a0, a1, e1, e0, Uv(xs, vEdge), Uv(xs, vApex), Uv(xe, vApex), Uv(xe, vEdge), new Vector3(0f, 1f, sd));
                    // 縁から下へ垂れる部分（棟瓦の厚み）
                    var c0 = new Vector3(xs, ySkirt, z); var c1 = new Vector3(xe, ySkirt, z);
                    b.AddQuadFacing(SubRoof, c0, a0, e0, c1,
                        Uv(xs, vEdge), Uv(xs, vEdge + (a0.y - c0.y)), Uv(xe, vEdge + (e0.y - c1.y)), Uv(xe, vEdge), new Vector3(0f, 0f, sd));
                }

                // -X 側の端の面：1枚目は断面全体、2枚目からは前の瓦との重なりの段（持ち上げた分の帯）
                var sL = new Vector3(xs, ySkirt, -hw); var sR = new Vector3(xs, ySkirt, hw);
                var eL = new Vector3(xs, yEdge, -hw); var eR = new Vector3(xs, yEdge, hw); var ap = new Vector3(xs, yApex, 0f);
                var eLu = eL + Vector3.up * lift; var eRu = eR + Vector3.up * lift; var apu = ap + Vector3.up * lift;
                if (i == 0)
                {
                    b.AddQuad(SubRoof, sL, eLu, eRu, sR, Ue(-hw, sL.y), Ue(-hw, eLu.y), Ue(hw, eRu.y), Ue(hw, sR.y), Vector3.left);
                    b.AddTriangle(SubRoof, eLu, apu, eRu, Ue(-hw, eLu.y), Ue(0f, apu.y), Ue(hw, eRu.y), Vector3.left);
                }
                else
                {
                    b.AddQuad(SubRoof, eL, eLu, apu, ap, Ue(-hw, eL.y), Ue(-hw, eLu.y), Ue(0f, apu.y), Ue(0f, ap.y), Vector3.left);
                    b.AddQuad(SubRoof, ap, apu, eRu, eR, Ue(0f, ap.y), Ue(0f, apu.y), Ue(hw, eRu.y), Ue(hw, eR.y), Vector3.left);
                }
                // 最後の1枚の +X 側の端
                if (i == count - 1)
                {
                    var tL = new Vector3(xe, ySkirt, -hw); var tR = new Vector3(xe, ySkirt, hw);
                    var fL = new Vector3(xe, yEdge, -hw); var fR = new Vector3(xe, yEdge, hw); var fa = new Vector3(xe, yApex, 0f);
                    b.AddQuad(SubRoof, tL, fL, fR, tR, Ue(-hw, tL.y), Ue(-hw, fL.y), Ue(hw, fR.y), Ue(hw, tR.y), Vector3.right);
                    b.AddTriangle(SubRoof, fL, fa, fR, Ue(-hw, fL.y), Ue(0f, fa.y), Ue(hw, fR.y), Vector3.right);
                }
            }
        }

        static void BuildChimney(HouseSpec s, PixelMeshBuilder b)
        {
            var f = RoofFrame.From(s);
            float half = s.chimneySize * 0.5f;
            float topY = Mathf.Ceil((f.RidgeTop + s.chimneyAboveRidge) * 16f) / 16f; // 1/16unit（8ドット）単位に切り上げ
            Vector2 c = s.chimneyPosition;

            // 下端は屋根の中（外壁の上端）から始める
            b.AddBox(SubWall, new Vector3(c.x - half, s.WallTop, c.y - half), new Vector3(c.x + half, topY, c.y + half), BoxFaces.Sides);
            // 笠石。上面は、煙道の穴をあけて別に作る
            const float lip = 0.03125f;
            const float capHeight = 0.0625f;
            var cmin = new Vector3(c.x - half - lip, topY, c.y - half - lip);
            var cmax = new Vector3(c.x + half + lip, topY + capHeight, c.y + half + lip);
            float capTop = cmax.y;
            b.AddBox(SubTrim, cmin, cmax, BoxFaces.Sides | BoxFaces.Bottom);
            float fs = s.flueSize;
            if (fs > 0f)
            {
                float hx0 = c.x + s.fluePosition.x - fs * 0.5f, hz0 = c.y + s.fluePosition.y - fs * 0.5f;
                float hx1 = hx0 + fs, hz1 = hz0 + fs;
                AddTopRect(b, SubTrim, cmin.x, cmax.x, cmin.z, hz0, capTop);
                AddTopRect(b, SubTrim, cmin.x, cmax.x, hz1, cmax.z, capTop);
                AddTopRect(b, SubTrim, cmin.x, hx0, hz0, hz1, capTop);
                AddTopRect(b, SubTrim, hx1, cmax.x, hz0, hz1, capTop);
                BuildFlue(s, b, hx0, hx1, hz0, hz1, capTop);
            }
            else AddTopRect(b, SubTrim, cmin.x, cmax.x, cmin.z, cmax.z, capTop);

            if (s.chimneyPot) BuildPot(s, b, new Vector3(c.x + s.potPosition.x, capTop, c.y + s.potPosition.y));
        }

        /// <summary>上向きの長方形（UVは位置から。箱の上面と同じ付け方）。</summary>
        static void AddTopRect(PixelMeshBuilder b, int sub, float x0, float x1, float z0, float z1, float y)
        {
            if (x1 - x0 < 1e-5f || z1 - z0 < 1e-5f) return;
            b.AddRect(sub, new Vector3(x0, y, z0), Vector3.right * (x1 - x0), Vector3.forward * (z1 - z0), new Vector2(x0, z0), Vector3.up);
        }

        /// <summary>
        /// 煙道の穴の内側。上から flueRimDepth までは flueMaterial（すすけたレンガ）、その下と底は flueDeepMaterial（さらに暗い）。
        /// 暗さを2段にして、深さが分かるようにする。
        /// </summary>
        static void BuildFlue(HouseSpec s, PixelMeshBuilder b, float x0, float x1, float z0, float z1, float top)
        {
            float rim = Mathf.Clamp(s.flueRimDepth, 0f, s.flueDepth);
            float bottom = top - Mathf.Max(s.flueDepth, Dot);
            foreach (var (sub, ya, yb) in new[] { (SubFlue, top - rim, top), (SubFlueDeep, bottom, top - rim) })
            {
                if (yb - ya < 1e-5f) continue;
                // 内側の4面（穴の中を向く）。UVは壁に沿った位置と高さ
                b.AddQuad(sub, new Vector3(x0, ya, z1), new Vector3(x0, yb, z1), new Vector3(x1, yb, z1), new Vector3(x1, ya, z1),
                    new Vector2(x0, ya), new Vector2(x0, yb), new Vector2(x1, yb), new Vector2(x1, ya), Vector3.back);
                b.AddQuad(sub, new Vector3(x1, ya, z0), new Vector3(x1, yb, z0), new Vector3(x0, yb, z0), new Vector3(x0, ya, z0),
                    new Vector2(-x1, ya), new Vector2(-x1, yb), new Vector2(-x0, yb), new Vector2(-x0, ya), Vector3.forward);
                b.AddQuad(sub, new Vector3(x0, ya, z0), new Vector3(x0, yb, z0), new Vector3(x0, yb, z1), new Vector3(x0, ya, z1),
                    new Vector2(z0, ya), new Vector2(z0, yb), new Vector2(z1, yb), new Vector2(z1, ya), Vector3.right);
                b.AddQuad(sub, new Vector3(x1, ya, z1), new Vector3(x1, yb, z1), new Vector3(x1, yb, z0), new Vector3(x1, ya, z0),
                    new Vector2(-z1, ya), new Vector2(-z1, yb), new Vector2(-z0, yb), new Vector2(-z0, ya), Vector3.left);
            }
            AddTopRect(b, SubFlueDeep, x0, x1, z0, z1, bottom);
        }

        /// <summary>
        /// チムニーポット（煙の出口の筒）。potSides 角の筒を笠石の上に立て、口に少し太い縁を付ける。
        /// 外側は丸く見えるよう法線をなめらかにする。内側は煙道と同じ暗い2段の色で、底は笠石のすぐ上でふさぐ。
        /// </summary>
        static void BuildPot(HouseSpec s, PixelMeshBuilder b, Vector3 basePos)
        {
            int n = Mathf.Max(3, s.potSides);
            float r = Mathf.Max(s.potRadius, 2f * Dot);
            float ri = Mathf.Max(r - Mathf.Max(s.potWall, Dot), Dot);
            float rc = r + Mathf.Max(s.potCollar.x, 0f);
            float yTop = basePos.y + Mathf.Max(s.potHeight, 2f * Dot);
            float yCollar = yTop - Mathf.Clamp(s.potCollar.y, 0f, s.potHeight);
            float yInnerBottom = basePos.y + Dot;
            float rim = Mathf.Clamp(s.flueRimDepth, 0f, yTop - yInnerBottom);
            Vector3 Dir(int i) { float a = Mathf.PI * 2f * i / n + Mathf.PI / n; return new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)); }
            Vector3 At(int i, float rad, float y) => new Vector3(basePos.x, y, basePos.z) + Dir(i) * rad;
            float Arc(int i, float rad) => rad * Mathf.PI * 2f * i / n;

            for (int i = 0; i < n; i++)
            {
                int j = i + 1;
                Vector3 di = Dir(i), dj = Dir(j), dm = (di + dj).normalized;
                // 筒の外側と、口の縁の外側（法線は半径の向きでなめらかに）
                foreach (var (rad, ya, yb) in new[] { (r, basePos.y, yCollar), (rc, yCollar, yTop) })
                {
                    if (yb - ya < 1e-5f) continue;
                    b.AddQuad(SubPot, At(i, rad, ya), At(i, rad, yb), At(j, rad, yb), At(j, rad, ya),
                        new Vector2(Arc(i, rad), ya), new Vector2(Arc(i, rad), yb), new Vector2(Arc(j, rad), yb), new Vector2(Arc(j, rad), ya),
                        di, di, dj, dj, dm);
                }
                // 縁の下面（下向き）と、口の上面（内側の半径から縁の外まで）
                if (rc > r + 1e-5f)
                    b.AddQuad(SubPot, At(i, r, yCollar), At(i, rc, yCollar), At(j, rc, yCollar), At(j, r, yCollar),
                        new Vector2(Arc(i, r), r), new Vector2(Arc(i, r), rc), new Vector2(Arc(j, r), rc), new Vector2(Arc(j, r), r), Vector3.down);
                b.AddQuad(SubPot, At(i, ri, yTop), At(i, rc, yTop), At(j, rc, yTop), At(j, ri, yTop),
                    new Vector2(Arc(i, ri), ri), new Vector2(Arc(i, ri), rc), new Vector2(Arc(j, ri), rc), new Vector2(Arc(j, ri), ri), Vector3.up);
                // 内側（中心を向く）。上の帯はすすけた色、その下は暗い色
                foreach (var (sub, ya, yb) in new[] { (SubFlue, yTop - rim, yTop), (SubFlueDeep, yInnerBottom, yTop - rim) })
                {
                    if (yb - ya < 1e-5f) continue;
                    b.AddQuad(sub, At(i, ri, ya), At(i, ri, yb), At(j, ri, yb), At(j, ri, ya),
                        new Vector2(Arc(i, ri), ya), new Vector2(Arc(i, ri), yb), new Vector2(Arc(j, ri), yb), new Vector2(Arc(j, ri), ya),
                        -di, -di, -dj, -dj, -dm);
                }
                // 内側の底
                var center = new Vector3(basePos.x, yInnerBottom, basePos.z);
                b.AddTriangle(SubFlueDeep, center, At(i, ri, yInnerBottom), At(j, ri, yInnerBottom),
                    new Vector2(basePos.x, basePos.z), new Vector2(At(i, ri, 0f).x, At(i, ri, 0f).z), new Vector2(At(j, ri, 0f).x, At(j, ri, 0f).z), Vector3.up);
            }
        }
    }
}
