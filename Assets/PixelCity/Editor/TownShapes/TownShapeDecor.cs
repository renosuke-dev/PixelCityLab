using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using T = PixelCity.EditorTools.TownLayoutBase;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 塊D（2026-12-08）：格子でない区画にも置けるようにした物（T2 を直した物）。
    /// - 芝生の短い草：1マスの升ごとに、芝生（道路の帯の外。歩道のまん中から0.4より外）で、建物・広場などにかからない升に、短い草（1マス40本。StandardTown と同じ密度）。
    /// - 玄関から歩道までの通路：住宅とアパートの表のまん中から、道の帯の外の端まで、幅0.25の敷石の帯。
    /// - 柵：住宅の表の線（道の帯の外の端から0.12）に沿って、通路の左右に木の柵（Fence01_075）を並べる。
    /// - 標識：信号機のない交差点で、細い道から大通りへ入る腕に、一時停止（RoadSignTriangle01）。停止線の手前、来る車から見て左の歩道。左側通行。
    /// - 畑：土の上に、作物の列（植え込み Hedge01 を低く縮めた物）を並べる。
    /// - 夜の窓の明かり（名前の頭 T2b）と、工場の煙突の煙は、標準の街と同じ作り（TownEffectsBuilder）。
    /// </summary>
    public static class TownShapeDecor
    {
        public static string Decorate(TownShapeBuilder.Built B, UnityEngine.SceneManagement.Scene scene)
        {
            var L = B.L; var log = new List<string>();
            var props = scene.GetRootGameObjects().First(g => g.name == "設備");
            int paths = 0, fences = 0, signs = 0, crops = 0;
            // 通路（1つのメッシュ）と柵
            var paving = PixelAssetUtil.EnsureLitMaterial("M_Paving", "paving_stone_01.png");
            var pb = new PixelMeshBuilder(1); pb.SetUvScale(0, PixelAssetUtil.UvScaleFor(paving));
            var fencePrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/Fence01_075.prefab");
            foreach (var bld in B.buildings)
            {
                if (bld.zone != ShapeZone.Residential) continue;
                var box = bld.box; var front = box.c - box.az * box.hz; // 表の端のまん中
                // 道の帯の外の端：表から道の側へ、G（帯の外からの距離）が 0 になる所まで
                Vector2 edge = front; float g = B.field.GAt(front);
                for (float t = 0f; t < 2f; t += 0.05f) { var q = front - box.az * t; if (B.field.GAt(q) <= 0.02f) { edge = q; break; } }
                float len = Vector2.Distance(front, edge); if (len < 0.08f) continue;
                var side = box.ax * 0.125f;
                Vector3 V(Vector2 p) => new Vector3(p.x, 0.006f, p.y);
                pb.AddQuad(0, V(front - side), V(front + side), V(edge + side), V(edge - side), front - side, front + side, edge + side, edge - side, Vector3.up);
                paths++;
                // 柵：表の線から 0.12 道の側。通路の左右へ、建物の幅＋0.2 まで
                var line = edge + box.az * 0.12f; float yaw = Mathf.Atan2(-box.az.x, -box.az.y) * Mathf.Rad2Deg; // 柵の長さの向き（ローカル +X）を box.ax に
                var q2 = Quaternion.Euler(0f, yaw, 0f); var xd3 = q2 * Vector3.right; var xd = new Vector2(xd3.x, xd3.z);
                float half = box.hx + 0.2f;
                foreach (float sgn in new[] { -1f, 1f })
                {
                    for (float o = 0.2f; o + 0.75f <= half + 0.01f; o += 0.75f)
                    {
                        // 柵の原点は左の端（ローカル x 0〜0.75）。sgn 側の o から o+0.75 を覆う
                        float startOff = sgn > 0 ? o : -(o + 0.75f);
                        var p = line + xd * startOff;
                        var go = (GameObject)PrefabUtility.InstantiatePrefab(fencePrefab, props.transform);
                        go.transform.SetPositionAndRotation(new Vector3(p.x, 0f, p.y), Quaternion.Euler(0f, yaw, 0f));
                        go.name = $"柵（{bld.label}の表）"; fences++;
                    }
                }
            }
            if (paths > 0)
            {
                var mesh = PixelAssetUtil.SaveMesh(pb, $"Assets/PixelCity/Art/Models/TownShapes/{L.Id}_Paths_Mesh.asset");
                var go = new GameObject("玄関の通路"); UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, scene);
                go.AddComponent<MeshFilter>().sharedMesh = mesh; go.AddComponent<MeshRenderer>().sharedMaterial = paving;
            }
            // 一時停止
            var signPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/RoadSignTriangle01.prefab");
            foreach (var kv in B.junctions)
            {
                if (L.nodes[kv.Key].signal) continue;
                var J = kv.Value;
                bool hasMain = J.arms.Any(a => L.roads[a.k].kind == ShapeRoadKind.Main);
                foreach (var a in J.arms)
                {
                    if (L.roads[a.k].kind != ShapeRoadKind.Narrow || !hasMain) continue;
                    if (!(a.walkR)) continue; // 歩道のない路地には立てない
                    var p = J.c + a.d * (a.cut + 0.35f) - a.n * (a.h + T.Curb + 0.25f);
                    var go = (GameObject)PrefabUtility.InstantiatePrefab(signPrefab, props.transform);
                    go.transform.SetPositionAndRotation(new Vector3(p.x, 0f, p.y), Quaternion.Euler(0f, Mathf.Atan2(-a.d.x, -a.d.y) * Mathf.Rad2Deg, 0f));
                    go.name = $"一時停止（{L.nodes[kv.Key].name}、{L.roads[a.k].name}から入る車用）"; signs++;
                }
            }
            // 畑の作物の列
            var hedge = AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/Hedge01.prefab");
            foreach (var f in L.areas.Where(a => a.kind == ShapeAreaKind.Field && !(L.Outskirts && a.name.StartsWith("外周の")))) // 2026-12-09 塊E：外周の畑は土の絵（畝）だけ（作物の列を置くと、俯瞰が 18.7 fps に下がった）
            {
                float x0 = f.poly.Min(p => p.x) + 0.3f, x1 = f.poly.Max(p => p.x) - 0.3f, z0 = f.poly.Min(p => p.y) + 0.35f, z1 = f.poly.Max(p => p.y) - 0.35f;
                for (float z = z0; z <= z1; z += 0.55f)
                    for (float x = x0; x + 0.5f <= x1; x += 0.6f)
                    {
                        if (!f.Contains(new Vector2(x, z))) continue;
                        var go = (GameObject)PrefabUtility.InstantiatePrefab(hedge, props.transform);
                        go.transform.SetPositionAndRotation(new Vector3(x, 0.005f, z), Quaternion.identity); go.transform.localScale = new Vector3(0.55f, 0.45f, 0.35f);
                        go.name = $"作物（{f.name}）"; crops++;
                    }
            }
            log.Add($"通路 {paths}、柵 {fences}、一時停止 {signs}、作物 {crops}");
            // 芝生の短い草
            log.Add(ShortGrass(B, scene));
            // 夜の窓の明かり・煙
            log.Add(TownEffectsBuilder.BuildWindowLights(StandardTownBuilder.Town, L.Id));
            log.Add(TownEffectsBuilder.BuildSmoke());
            return string.Join("\n", log);
        }

        static string ShortGrass(TownShapeBuilder.Built B, UnityEngine.SceneManagement.Scene scene)
        {
            var L = B.L;
            var lab = AssetDatabase.LoadAssetAtPath<LabDecorSpec>(PixelAssetUtil.ModelFolder + "/LabDecor_Spec.asset");
            string path = $"Assets/PixelCity/Art/Models/TownShapes/{L.Id}Decor_Spec.asset";
            var spec = AssetDatabase.LoadAssetAtPath<LabDecorSpec>(path);
            bool isNew = spec == null; if (isNew) spec = ScriptableObject.CreateInstance<LabDecorSpec>();
            EditorUtility.CopySerialized(lab, spec); spec.name = $"{L.Id}Decor_Spec"; spec.seed = 11;
            spec.areas = new List<DecorArea>(); spec.exclusions = new List<Rect>();
            int cells = 0;
            for (int x = 0; x < Mathf.CeilToInt(L.W); x++)
                for (int z = 0; z < Mathf.CeilToInt(L.H); z++)
                {
                    bool ok = true;
                    foreach (var q in new[] { new Vector2(x + 0.1f, z + 0.1f), new Vector2(x + 0.9f, z + 0.1f), new Vector2(x + 0.1f, z + 0.9f), new Vector2(x + 0.9f, z + 0.9f), new Vector2(x + 0.5f, z + 0.5f) })
                    {
                        if (B.field.GAt(q) < 0.15f) { ok = false; break; }
                        if (L.areas.Any(a => a.Contains(q))) { ok = false; break; }
                        if (B.buildings.Any(b => b.box.Contains(q, 0.1f))) { ok = false; break; }
                    }
                    if (!ok) continue;
                    spec.areas.Add(new DecorArea
                    {
                        label = $"芝生（{x},{z}）", shape = DecorAreaShape.Band, min = new Vector2(x, z), max = new Vector2(x + 1f, z + 1f),
                        bundles = 40, tuftsPerBundle = new Vector2Int(1, 1), bundleRadius = 0f, flowerRatio = 0f,
                        kind = DecorKind.Short, scaleRange = Vector2.one, yaw = -1f, variantRange = new Vector2Int(0, 1), cross = false, place = true,
                    });
                    cells++;
                }
            if (isNew) AssetDatabase.CreateAsset(spec, path); else EditorUtility.SetDirty(spec);
            AssetDatabase.SaveAssets();
            var prefab = LabDecorBuilder.Build(spec);
            PrefabUtility.InstantiatePrefab(prefab, scene);
            return $"芝生の短い草：1マスの升 {cells}（{AssetDatabase.GetAssetPath(prefab)}）";
        }
    }
}
