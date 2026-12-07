using UnityEditor;
using UnityEngine;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// Phase 2 用のシーン（TownLab）の地面：交差点（2026-12-07 Phase 2 塊B）。GraphicsLab の地面（LabPropsBuilder）は変えない。
    /// X 方向の道路は GraphicsLab と同じ位置（縁石の面 z＝−0.5〜−2.5）。Z 方向の道路を足す（縁石の面 x＝−1.5〜−3.5）。
    /// 歩道（レンガ4段、0.5）、縁石（上面8ドット、高さ4ドット）、車道（縁石の高さだけ下げる）は GraphicsLab と同じ寸法と素材。
    /// 交差点の路面は車道の絵のまま（横断歩道などの線は描かない）。角は直角。
    /// 4つの区画（道路で分かれた角）ごとに：縁石（2つの道路に沿う L 字）、歩道（L 字。角の正方形は X 方向の道路の歩道に入れる）、芝生。
    /// 歩道のレンガは、どの歩道も縁石の側の端を段の境目にし、レンガの長い辺を道路に沿わせる（端で半分に切れない）。
    /// </summary>
    public static class TownGroundBuilder
    {
        // 2026-12-07 建物と設備の直し：L1 の画面に地面の外（灰色）が入らないよう、−18〜21 から広げた
        public const float MinX = -45f, MaxX = 48f, MinZ = -45f, MaxZ = 48f;
        /// <summary>X 方向の道路：縁石の面（車道の側）の z。</summary>
        public const float RoadZNear = -0.5f, RoadZFar = -2.5f;
        /// <summary>Z 方向の道路：縁石の面（車道の側）の x。</summary>
        public const float RoadXEast = -1.5f, RoadXWest = -3.5f;
        const float CurbHeight = 0.03125f, CurbWidth = 0.0625f, Walk = 0.5f;
        const int CurbSideTopRow = 0, CurbTopNearRow = -4; // LabPropsBuilder と同じ（石積みの絵の、目地を含まない行）
        const int Grass = 0, Sidewalk = 1, Road = 2, Curb = 3;

        [MenuItem("PixelCity/交差点の地面を再生成")]
        public static void Regenerate()
        {
            LabPropsBuilder.EnsureMaterials();
            Material Mat(string n) => AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/{n}.mat");
            var materials = new[] { Mat("M_Grass"), Mat("M_Sidewalk"), Mat("M_Road"), Mat("M_StoneBlock") };
            var b = new PixelMeshBuilder(4);
            for (int i = 0; i < materials.Length; i++) b.SetUvScale(i, PixelAssetUtil.UvScaleFor(materials[i]));

            // 車道：X 方向は全長、Z 方向は交差点の外だけ
            AddTop(b, Road, MinX, MaxX, RoadZFar, RoadZNear, -CurbHeight);
            AddTop(b, Road, RoadXWest, RoadXEast, RoadZNear, MaxZ, -CurbHeight);
            AddTop(b, Road, RoadXWest, RoadXEast, MinZ, RoadZFar, -CurbHeight);
            // 4つの区画
            foreach (int sx in new[] { 1, -1 })
                foreach (int sz in new[] { 1, -1 })
                    BuildQuadrant(b, sx, sz);

            var mesh = PixelAssetUtil.SaveMesh(b, $"{PixelAssetUtil.ModelFolder}/TownGround_Mesh.asset");
            PixelAssetUtil.SavePrefab($"{PixelAssetUtil.PrefabFolder}/TownGround.prefab", mesh, materials);
            AssetDatabase.SaveAssets();
            Debug.Log("[PixelCity] 交差点の地面を再生成しました");
        }

        // ---- 道路の線（2026-12-07 建物と設備 塊F）----
        // 車道の絵（ground_road_02_fine）は変えず、線だけの板（TownRoadLines）を車道の1ドット上に重ねる。素材は道路の白い塗料（road_paint_01）。
        // 左側通行：X 方向の道路は、東へ行く車が北の車線（z −1.5〜−0.5）、西へ行く車が南の車線。Z 方向の道路は、北へ行く車が西の車線（x −3.5〜−2.5）。
        // 横断歩道は、交差点の4つの口に、歩道の幅（0.5）に合わせて引く。縞は車の進む向きに長く、幅16ドット・すき間16ドット。
        // 停止線は、横断歩道の手前（車の来る側）0.125 あけて、入ってくる車線だけに引く（幅8ドット）。中央の線は破線（長さ0.75・すき間0.75、幅4ドット）。
        public const float LineWidth = 4f / 128f, StopWidth = 8f / 128f, Stripe = 16f / 128f, DashLen = 0.75f, DashGap = 0.75f;

        [MenuItem("PixelCity/道路の線を再生成")]
        public static void RegenerateRoadLines()
        {
            var paint = PixelAssetUtil.EnsureLitMaterial("M_RoadPaint", "road_paint_01.png");
            var b = new PixelMeshBuilder(1);
            b.SetUvScale(0, PixelAssetUtil.UvScaleFor(paint));
            float y = -CurbHeight + 1f / PixelAssetUtil.DotsPerUnit;
            float zc = (RoadZNear + RoadZFar) * 0.5f, xc = (RoadXEast + RoadXWest) * 0.5f;
            // 横断歩道の位置（歩道の帯に合わせる）
            float cwE0 = RoadXEast + CurbWidth, cwE1 = cwE0 + Walk;          // 東の口（X 方向の道路を渡る）
            float cwW1 = RoadXWest - CurbWidth, cwW0 = cwW1 - Walk;          // 西の口
            float cwN0 = RoadZNear + CurbWidth, cwN1 = cwN0 + Walk;          // 北の口（Z 方向の道路を渡る）
            float cwS1 = RoadZFar - CurbWidth, cwS0 = cwS1 - Walk;           // 南の口
            void Rect(float x0, float x1, float z0, float z1) => AddTop(b, 0, x0, x1, z0, z1, y);
            // 横断歩道：X 方向の道路を渡る2本（縞は X に長い）、Z 方向の道路を渡る2本（縞は Z に長い）
            for (float z = RoadZFar + Stripe * 0.5f; z + Stripe <= RoadZNear + 1e-4f; z += 2f * Stripe)
            {
                Rect(cwE0, cwE1, z, z + Stripe);
                Rect(cwW0, cwW1, z, z + Stripe);
            }
            for (float x = RoadXWest + Stripe * 0.5f; x + Stripe <= RoadXEast + 1e-4f; x += 2f * Stripe)
            {
                Rect(x, x + Stripe, cwN0, cwN1);
                Rect(x, x + Stripe, cwS0, cwS1);
            }
            // 停止線（入ってくる車線だけ）
            Rect(cwW0 - 0.125f - StopWidth, cwW0 - 0.125f, zc, RoadZNear);   // 東へ行く車（北の車線）、西の口の手前
            Rect(cwE1 + 0.125f, cwE1 + 0.125f + StopWidth, RoadZFar, zc);    // 西へ行く車（南の車線）、東の口の手前
            Rect(RoadXWest, xc, cwS0 - 0.125f - StopWidth, cwS0 - 0.125f);   // 北へ行く車（西の車線）、南の口の手前
            Rect(xc, RoadXEast, cwN1 + 0.125f, cwN1 + 0.125f + StopWidth);   // 南へ行く車（東の車線）、北の口の手前
            // 中央の破線（停止線より外）
            void DashX(float a, float c) { for (float x = a; x + DashLen <= c; x += DashLen + DashGap) Rect(x, x + DashLen, zc - LineWidth * 0.5f, zc + LineWidth * 0.5f); }
            void DashZ(float a, float c) { for (float z = a; z + DashLen <= c; z += DashLen + DashGap) Rect(xc - LineWidth * 0.5f, xc + LineWidth * 0.5f, z, z + DashLen); }
            DashX(cwE1 + 0.5f, MaxX); DashZ(cwN1 + 0.5f, MaxZ);
            // 交差点の反対側（西・南）は、交差点から離れる向きに並べる
            for (float x = cwW0 - 0.5f - DashLen; x >= MinX; x -= DashLen + DashGap) Rect(x, x + DashLen, zc - LineWidth * 0.5f, zc + LineWidth * 0.5f);
            for (float z = cwS0 - 0.5f - DashLen; z >= MinZ; z -= DashLen + DashGap) Rect(xc - LineWidth * 0.5f, xc + LineWidth * 0.5f, z, z + DashLen);
            var mesh = PixelAssetUtil.SaveMesh(b, $"{PixelAssetUtil.ModelFolder}/TownRoadLines_Mesh.asset");
            PixelAssetUtil.SavePrefab($"{PixelAssetUtil.PrefabFolder}/TownRoadLines.prefab", mesh, new[] { paint }, go =>
            {
                var r = go.GetComponent<MeshRenderer>();
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; // 路面に貼った塗料なので影を落とさない
            });
            AssetDatabase.SaveAssets();
            Debug.Log("[PixelCity] 道路の線を再生成しました");
        }

        static void AddTop(PixelMeshBuilder b, int sub, float x0, float x1, float z0, float z1, float y)
        {
            if (x1 - x0 < 1e-5f || z1 - z0 < 1e-5f) return;
            b.AddRect(sub, new Vector3(x0, y, z0), Vector3.right * (x1 - x0), Vector3.forward * (z1 - z0), new Vector2(x0, z0), Vector3.up);
        }

        /// <summary>
        /// 区画1つ。sx＝+1 なら Z 方向の道路の東（+X）側、sz＝+1 なら X 方向の道路の北（+Z）側。
        /// 区画の中の座標：a＝Z 方向の道路の縁石の面から外へ、b＝X 方向の道路の縁石の面から外へ。
        /// </summary>
        static void BuildQuadrant(PixelMeshBuilder b, int sx, int sz)
        {
            float xc = sx > 0 ? RoadXEast : RoadXWest;
            float zc = sz > 0 ? RoadZNear : RoadZFar;
            float A = sx > 0 ? MaxX - xc : xc - MinX;
            float B = sz > 0 ? MaxZ - zc : zc - MinZ;
            float X(float a) => xc + sx * a;
            float Z(float bb) => zc + sz * bb;
            Vector3 P(float a, float bb, float y = 0f) => new Vector3(X(a), y, Z(bb));
            float dot = 1f / PixelAssetUtil.DotsPerUnit;

            // 芝生
            float l = CurbWidth + Walk;
            AddTop(b, Grass, Mathf.Min(X(l), X(A)), Mathf.Max(X(l), X(A)), Mathf.Min(Z(l), Z(B)), Mathf.Max(Z(l), Z(B)), 0f);

            // X 方向の道路に沿う歩道（角の正方形を含む）。u は x（南側は −x）、v は縁石の側の端からの距離
            {
                float a0 = CurbWidth, a1 = A, b0 = CurbWidth, b1 = l;
                float us = sz;
                b.AddQuad(Sidewalk, P(a0, b0), P(a0, b1), P(a1, b1), P(a1, b0),
                    new Vector2(us * X(a0), 0f), new Vector2(us * X(a0), Walk), new Vector2(us * X(a1), Walk), new Vector2(us * X(a1), 0f), Vector3.up);
            }
            // Z 方向の道路に沿う歩道（角の正方形より先）。u は z（西側は −z）、v は縁石の側の端からの距離
            {
                float a0 = CurbWidth, a1 = l, b0 = l, b1 = B;
                float us = -sx;
                b.AddQuad(Sidewalk, P(a0, b0), P(a1, b0), P(a1, b1), P(a0, b1),
                    new Vector2(us * Z(b0), 0f), new Vector2(us * Z(b0), Walk), new Vector2(us * Z(b1), Walk), new Vector2(us * Z(b1), 0f), Vector3.up);
            }
            // 縁石の上面：X 方向の道路沿い（角の正方形を含む）と、Z 方向の道路沿い
            float vRoad = CurbTopNearRow * dot, vWalk = vRoad - CurbWidth;
            {
                float us = sz;
                b.AddQuad(Curb, P(0f, 0f), P(0f, CurbWidth), P(A, CurbWidth), P(A, 0f),
                    new Vector2(us * X(0f), vRoad), new Vector2(us * X(0f), vWalk), new Vector2(us * X(A), vWalk), new Vector2(us * X(A), vRoad), Vector3.up);
            }
            {
                float us = -sx;
                b.AddQuad(Curb, P(0f, CurbWidth), P(CurbWidth, CurbWidth), P(CurbWidth, B), P(0f, B),
                    new Vector2(us * Z(CurbWidth), vRoad), new Vector2(us * Z(CurbWidth), vWalk), new Vector2(us * Z(B), vWalk), new Vector2(us * Z(B), vRoad), Vector3.up);
            }
            // 縁石の車道側の側面
            float side0 = CurbSideTopRow * dot - CurbHeight;
            {
                float us = sz;
                b.AddQuad(Curb, P(0f, 0f, -CurbHeight), P(0f, 0f, 0f), P(A, 0f, 0f), P(A, 0f, -CurbHeight),
                    new Vector2(us * X(0f), side0), new Vector2(us * X(0f), side0 + CurbHeight), new Vector2(us * X(A), side0 + CurbHeight), new Vector2(us * X(A), side0),
                    new Vector3(0f, 0f, -sz));
            }
            {
                float us = -sx;
                b.AddQuad(Curb, P(0f, 0f, -CurbHeight), P(0f, 0f, 0f), P(0f, B, 0f), P(0f, B, -CurbHeight),
                    new Vector2(us * Z(0f), side0), new Vector2(us * Z(0f), side0 + CurbHeight), new Vector2(us * Z(B), side0 + CurbHeight), new Vector2(us * Z(B), side0),
                    new Vector3(-sx, 0f, 0f));
            }
        }
    }
}
