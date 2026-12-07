using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using L = PixelCity.EditorTools.StandardTownLayout;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 標準の街の地面と道路の線（2026-12-07 街への配置）。TownLab の地面（TownGroundBuilder）と同じ寸法・素材・絵の向きで、道路を東西2本×南北2本にした物。
    /// - 地面：道路の帯で分かれた9つの「升」ごとに、道路に面する辺へ縁石と歩道、残りを芝生。歩道の角の正方形は東西の道路の歩道に入れる（TownLab と同じ）。
    /// - 舗装：StandardTownLayout.Paves の範囲に、敷石（paving_stone_01）かコンクリート（concrete_01）の板を、地面の1ドット上に重ねる。
    /// - 道路の線：横断歩道は4つの交差点のすべての口。停止線は、信号機のある交差点では入ってくる4つの車線、信号機のない交差点では優先でない南北の道路の2つの車線だけ。
    ///   中央の破線は、交差点の外（横断歩道から0.5より外）。交差点の中には線を引かない。
    /// </summary>
    public static class StandardTownGround
    {
        public const float MinX = -45f, MaxX = 65f, MinZ = -45f, MaxZ = 65f;
        const float CurbHeight = 0.03125f;
        const int CurbSideTopRow = 0, CurbTopNearRow = -4; // TownGroundBuilder と同じ
        const int Grass = 0, Sidewalk = 1, Road = 2, Curb = 3, Paving = 4, Concrete = 5;
        public const string GroundPrefab = PixelAssetUtil.PrefabFolder + "/StandardTownGround.prefab";
        public const string LinesPrefab = PixelAssetUtil.PrefabFolder + "/StandardTownRoadLines.prefab";

        public static void Build()
        {
            LabPropsBuilder.EnsureMaterials();
            Material Mat(string n) => AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/{n}.mat");
            var materials = new[]
            {
                Mat("M_Grass"), Mat("M_Sidewalk"), Mat("M_Road"), Mat("M_StoneBlock"),
                PixelAssetUtil.EnsureLitMaterial("M_Paving", "paving_stone_01.png"), PixelAssetUtil.EnsureLitMaterial("M_Concrete", "concrete_01.png"),
            };
            var b = new PixelMeshBuilder(materials.Length);
            for (int i = 0; i < materials.Length; i++) b.SetUvScale(i, PixelAssetUtil.UvScaleFor(materials[i]));

            // 縁石の面（車道の側）の座標：道路の中心 ±1
            var xs = new List<float> { MinX }; foreach (var x in L.RoadX) { xs.Add(x - L.HalfLane); xs.Add(x + L.HalfLane); } xs.Add(MaxX);
            var zs = new List<float> { MinZ }; foreach (var z in L.RoadZ) { zs.Add(z - L.HalfLane); zs.Add(z + L.HalfLane); } zs.Add(MaxZ);
            // 車道：東西の道路は全長、南北の道路は東西の道路のあいだだけ（重ねない）
            foreach (var z in L.RoadZ) AddTop(b, Road, MinX, MaxX, z - L.HalfLane, z + L.HalfLane, -CurbHeight);
            foreach (var x in L.RoadX)
                for (int j = 0; j + 1 < zs.Count; j += 2) AddTop(b, Road, x - L.HalfLane, x + L.HalfLane, zs[j], zs[j + 1], -CurbHeight);
            // 升（3×3）
            for (int i = 0; i + 1 < xs.Count; i += 2)
                for (int j = 0; j + 1 < zs.Count; j += 2)
                    BuildCell(b, xs[i], xs[i + 1], zs[j], zs[j + 1], j > 0, j + 2 < zs.Count, i > 0, i + 2 < xs.Count);
            // 舗装（地面の1ドット上）
            foreach (var p in L.Paves())
                AddTop(b, p.kind == L.PaveKind.Paving ? Paving : Concrete, p.rect.xMin, p.rect.xMax, p.rect.yMin, p.rect.yMax, L.Dot);

            var mesh = PixelAssetUtil.SaveMesh(b, $"{PixelAssetUtil.ModelFolder}/StandardTownGround_Mesh.asset");
            PixelAssetUtil.SavePrefab(GroundPrefab, mesh, materials);
        }

        static void AddTop(PixelMeshBuilder b, int sub, float x0, float x1, float z0, float z1, float y)
        {
            if (x1 - x0 < 1e-5f || z1 - z0 < 1e-5f) return;
            b.AddRect(sub, new Vector3(x0, y, z0), Vector3.right * (x1 - x0), Vector3.forward * (z1 - z0), new Vector2(x0, z0), Vector3.up);
        }

        /// <summary>
        /// 升1つ（x0〜x1、z0〜z1 は縁石の面か地面の端）。roadS・roadN・roadW・roadE：その辺が道路に面する。
        /// 歩道の絵の向きは TownGroundBuilder と同じ（u は道路に沿う座標、v は縁石の側の端からの距離）。
        /// </summary>
        static void BuildCell(PixelMeshBuilder b, float x0, float x1, float z0, float z1, bool roadS, bool roadN, bool roadW, bool roadE)
        {
            float cw = L.Curb, side = L.Side, dot = L.Dot;
            float vRoad = CurbTopNearRow * dot, vWalk = vRoad - cw, side0 = CurbSideTopRow * dot - CurbHeight;
            // 芝生
            AddTop(b, Grass, x0 + (roadW ? side : 0f), x1 - (roadE ? side : 0f), z0 + (roadS ? side : 0f), z1 - (roadN ? side : 0f), 0f);
            // 東西の道路に面する辺（南・北）：歩道（角の正方形を含む）、縁石の上面（全長）、縁石の側面
            foreach (bool north in new[] { false, true })
            {
                if (north ? !roadN : !roadS) continue;
                float us = north ? -1f : 1f;                      // 道路の北側の升（南の辺）は +x、南側の升（北の辺）は −x
                float zc = north ? z1 : z0, dir = north ? -1f : 1f; // 縁石の面と、升の内側への向き
                float a0 = x0 + (roadW ? cw : 0f), a1 = x1 - (roadE ? cw : 0f);
                Vector3 W(float x, float d, float y = 0f) => new Vector3(x, y, zc + dir * d);
                b.AddQuad(Sidewalk, W(a0, cw), W(a0, side), W(a1, side), W(a1, cw),
                    new Vector2(us * a0, 0f), new Vector2(us * a0, L.Walk), new Vector2(us * a1, L.Walk), new Vector2(us * a1, 0f), Vector3.up);
                b.AddQuad(Curb, W(x0, 0f), W(x0, cw), W(x1, cw), W(x1, 0f),
                    new Vector2(us * x0, vRoad), new Vector2(us * x0, vWalk), new Vector2(us * x1, vWalk), new Vector2(us * x1, vRoad), Vector3.up);
                b.AddQuad(Curb, W(x0, 0f, -CurbHeight), W(x0, 0f, 0f), W(x1, 0f, 0f), W(x1, 0f, -CurbHeight),
                    new Vector2(us * x0, side0), new Vector2(us * x0, side0 + CurbHeight), new Vector2(us * x1, side0 + CurbHeight), new Vector2(us * x1, side0),
                    new Vector3(0f, 0f, -dir));
            }
            // 南北の道路に面する辺（西・東）：歩道（角の正方形より先）、縁石の上面（東西の縁石のあいだ）、縁石の側面（全長）
            foreach (bool east in new[] { false, true })
            {
                if (east ? !roadE : !roadW) continue;
                float us = east ? 1f : -1f;                       // 道路の東側の升（西の辺）は −z、西側の升（東の辺）は +z
                float xc = east ? x1 : x0, dir = east ? -1f : 1f;
                float wz0 = z0 + (roadS ? side : 0f), wz1 = z1 - (roadN ? side : 0f);
                float cz0 = z0 + (roadS ? cw : 0f), cz1 = z1 - (roadN ? cw : 0f);
                Vector3 W(float d, float z, float y = 0f) => new Vector3(xc + dir * d, y, z);
                b.AddQuad(Sidewalk, W(cw, wz0), W(side, wz0), W(side, wz1), W(cw, wz1),
                    new Vector2(us * wz0, 0f), new Vector2(us * wz0, L.Walk), new Vector2(us * wz1, L.Walk), new Vector2(us * wz1, 0f), Vector3.up);
                b.AddQuad(Curb, W(0f, cz0), W(cw, cz0), W(cw, cz1), W(0f, cz1),
                    new Vector2(us * cz0, vRoad), new Vector2(us * cz0, vWalk), new Vector2(us * cz1, vWalk), new Vector2(us * cz1, vRoad), Vector3.up);
                b.AddQuad(Curb, W(0f, z0, -CurbHeight), W(0f, z0, 0f), W(0f, z1, 0f), W(0f, z1, -CurbHeight),
                    new Vector2(us * z0, side0), new Vector2(us * z0, side0 + CurbHeight), new Vector2(us * z1, side0 + CurbHeight), new Vector2(us * z1, side0),
                    new Vector3(-dir, 0f, 0f));
            }
        }

        // ---- 道路の線 ----
        public static void BuildRoadLines()
        {
            var paint = PixelAssetUtil.EnsureLitMaterial("M_RoadPaint", "road_paint_01.png");
            var b = new PixelMeshBuilder(1);
            b.SetUvScale(0, PixelAssetUtil.UvScaleFor(paint));
            float y = -CurbHeight + L.Dot;
            float stripe = TownGroundBuilder.Stripe, stop = TownGroundBuilder.StopWidth, line = TownGroundBuilder.LineWidth;
            float dash = TownGroundBuilder.DashLen, gap = TownGroundBuilder.DashGap;
            void Rect(float x0, float x1, float z0, float z1) => AddTop(b, 0, x0, x1, z0, z1, y);
            var sig = L.SignalCrossing;
            foreach (var cx in L.RoadX)
                foreach (var cz in L.RoadZ)
                {
                    float xE = cx + L.HalfLane, xW = cx - L.HalfLane, zN = cz + L.HalfLane, zS = cz - L.HalfLane;
                    float cwE0 = xE + L.Curb, cwE1 = cwE0 + L.Walk, cwW1 = xW - L.Curb, cwW0 = cwW1 - L.Walk;
                    float cwN0 = zN + L.Curb, cwN1 = cwN0 + L.Walk, cwS1 = zS - L.Curb, cwS0 = cwS1 - L.Walk;
                    // 横断歩道（4つの口）
                    for (float z = zS + stripe * 0.5f; z + stripe <= zN + 1e-4f; z += 2f * stripe) { Rect(cwE0, cwE1, z, z + stripe); Rect(cwW0, cwW1, z, z + stripe); }
                    for (float x = xW + stripe * 0.5f; x + stripe <= xE + 1e-4f; x += 2f * stripe) { Rect(x, x + stripe, cwN0, cwN1); Rect(x, x + stripe, cwS0, cwS1); }
                    bool signal = Mathf.Abs(cx - sig.x) < 0.01f && Mathf.Abs(cz - sig.y) < 0.01f;
                    // 停止線。南北の道路（優先でない側）は、どの交差点でも引く
                    Rect(xW, cx, cwS0 - 0.125f - stop, cwS0 - 0.125f);   // 北へ行く車（西の車線）
                    Rect(cx, xE, cwN1 + 0.125f, cwN1 + 0.125f + stop);   // 南へ行く車（東の車線）
                    if (signal)
                    {
                        Rect(cwW0 - 0.125f - stop, cwW0 - 0.125f, cz, zN); // 東へ行く車（北の車線）
                        Rect(cwE1 + 0.125f, cwE1 + 0.125f + stop, zS, cz); // 西へ行く車（南の車線）
                    }
                }
            // 中央の破線：道路ごとに、交差点（中心から ±(1＋縁石＋歩道＋0.5)）の外の区間へ。区間の中で、破線の並びを中央にそろえる
            float zone = L.HalfLane + L.Side + 0.5f;
            void Dashes(float from, float to, bool alongX, float c)
            {
                float len = to - from; if (len < dash) return;
                int n = Mathf.FloorToInt((len + gap) / (dash + gap));
                float start = from + (len - (n * dash + (n - 1) * gap)) * 0.5f;
                for (int k = 0; k < n; k++)
                {
                    float a = start + k * (dash + gap);
                    if (alongX) Rect(a, a + dash, c - line * 0.5f, c + line * 0.5f); else Rect(c - line * 0.5f, c + line * 0.5f, a, a + dash);
                }
            }
            foreach (var cz in L.RoadZ)
            {
                float prev = MinX;
                foreach (var cx in L.RoadX) { Dashes(prev, cx - zone, true, cz); prev = cx + zone; }
                Dashes(prev, MaxX, true, cz);
            }
            foreach (var cx in L.RoadX)
            {
                float prev = MinZ;
                foreach (var cz in L.RoadZ) { Dashes(prev, cz - zone, false, cx); prev = cz + zone; }
                Dashes(prev, MaxZ, false, cx);
            }
            var mesh = PixelAssetUtil.SaveMesh(b, $"{PixelAssetUtil.ModelFolder}/StandardTownRoadLines_Mesh.asset");
            PixelAssetUtil.SavePrefab(LinesPrefab, mesh, new[] { paint }, go =>
            {
                go.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            });
        }
    }
}
