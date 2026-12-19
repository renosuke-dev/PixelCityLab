using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using PixelCity.Behavior;
using Object = UnityEngine.Object;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-19（指示：Phase 2 陸上競技場 その3b 柵と門と木の直し）：今の SeasideTown の、競技場の柵・南口の道・待機所の椅子・柵のまわりの木を直す。
    /// - 柵：SeasideCompact.StadiumFence（部品の実際の長さで並べる。門の柱の外の面で止める。4つの角を閉じる）で置き直す。門・案内の板は動かさない。
    /// - 南口の道：P17（町の人の道）と、競技場の道・南を、門のまん中へ・幅 3m に（人の道と白線〔横断歩道〕を作り直し、競技場の道と待機所を置き直す）。
    /// - 待機所：テントの外の椅子 1脚と荷物 1つを置かない（Dan2WaitArea.Items から外した）。
    /// - 木：幹が柵の中（柵の線から外へ 1m まで）、または枝先が走路・延長・走幅跳の上に入る木を消す（Dan2Stadium.TreeBlocked。作り直しでも置かない）。
    /// メニュー「PixelCity > 海辺の町（段2） > 柵と門と木を直す（その3b。今の SeasideTown に）」。シーンを保存する。
    /// </summary>
    public static class Dan2Stadium3b
    {
        const float U = 0.25f;
        [MenuItem("PixelCity/海辺の町（段2）/柵と門と木を直す（その3b。今の SeasideTown に）")]
        static void Menu() { SeasideCompact.On = true; Debug.Log("[PixelCity] " + Apply3b()); }

        public static string Apply3b()
        {
            SeasideCompact.On = true; SeasidePlan.Prepare(); SeaTownBuilder.InitMaterials(); SeasideGround.BuildField();
            var log = new List<string>();
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != SeasideBuilder.ScenePath) scene = EditorSceneManager.OpenScene(SeasideBuilder.ScenePath, OpenSceneMode.Single);
            var root = scene.GetRootGameObjects().First(g => g.name == SeasideBuilder.Root);
            var top = root.transform.Find("段2の設備（2026-12-11）"); if (top == null) return "段2の設備がない";
            var net = root.transform.Find("道と橋"); if (net == null) return "道と橋がない";
            // ---- 柵 ----
            var olds = top.GetComponentsInChildren<Transform>(true).Where(t => t.name == Dan2Stadium.FenceName).ToList();
            if (olds.Count == 0) return "競技場の柵がない";
            var parent = olds[0].parent; int oldTris = olds.Sum(t => t.GetComponentsInChildren<MeshFilter>(true).Sum(m => m.sharedMesh.triangles.Length / 3));
            int idx = olds.Min(t => t.GetSiblingIndex());
            foreach (var t in olds) Object.DestroyImmediate(t.gameObject);
            var before = new HashSet<Transform>(parent.Cast<Transform>());
            log.Add($"柵：前 {olds.Count}（三角形 {oldTris}）→ 後 " + Dan2Stadium.PlaceFence(parent));
            int k = 0; foreach (var t in parent.Cast<Transform>().Where(t => !before.Contains(t)).ToList()) t.SetSiblingIndex(idx + k++); // 前の柵と同じ並びの位置へ
            // ---- 人の道（P17）と白線（横断歩道）、競技場の道と待機所 ----
            log.Add(Dan2WaitArea.Rebuild(net, t => SeasideRoads.BuildPaths(t, SeasideBuilder.Folder)));
            var lines = typeof(SeasideRoads).GetMethod("Lines", BindingFlags.NonPublic | BindingFlags.Static);
            log.Add(Dan2WaitArea.Rebuild(net, t => (string)lines.Invoke(null, new object[] { t, SeasideBuilder.Folder })));
            log.Add(Dan2WaitArea.Place(top));
            // ---- 木 ----
            log.Add(RemoveTrees(scene));
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
            return string.Join("\n", log);
        }

        static string M(Vector2 p) { var c = Dan2Stadium.C; return $"({(p.x - c.x) / U:F1}, {(p.y - c.y) / U:F1})m"; }

        /// <summary>柵のまわりの木：消す物（TreeBlocked）と、残すが枝先が柵の中の芝の上にかかる物の一覧。</summary>
        public static string RemoveTrees(UnityEngine.SceneManagement.Scene scene)
        {
            var (x0d, x1d, z0d, z1d) = SeasideCompact.FenceRect(SeasidePlan.L.SiteOf("S03")); float x0 = (float)x0d, x1 = (float)x1d, z0 = (float)z0d, z1 = (float)z1d;
            var gone = new List<string>(); var kept = new List<string>();
            var trees = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true))
                .Where(t => PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject)).Select(t => (t, src: PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject)))
                .Where(x => x.src != null && Dan2Stadium.TreePrefabs.Contains(x.src.name)).ToList();
            foreach (var (t, src) in trees)
            {
                var p = new Vector2(t.position.x, t.position.z); float reach = Dan2Stadium.TreeReach(src, t.lossyScale.x);
                if (p.x < x0 - 6 || p.x > x1 + 6 || p.y < z0 - 6 || p.y > z1 + 6) continue;
                bool inside = Dan2Stadium.InsideFence(p); var (dep, where) = Dan2Stadium.Overhang(p, reach);
                string desc = $"{src.name}「{t.name}」幹 {M(p)}（{(inside ? "柵の中" : "柵の外")}）枝先の半径 {reach / U:F1}m";
                if (Dan2Stadium.TreeBlocked(p, reach))
                {
                    gone.Add(desc + (dep > 0 ? $"、{where}の上に {dep / U:F1}m" : "") + (inside ? "" : (Dan2Stadium.InsideFence(p, 0.25f) ? "、柵の線から 1m 以内" : "")));
                    Object.DestroyImmediate(t.gameObject);
                }
                else
                {
                    float dx = Mathf.Max(x0 - p.x, 0f, p.x - x1), dz = Mathf.Max(z0 - p.y, 0f, p.y - z1); float into = reach - Mathf.Sqrt(dx * dx + dz * dz);
                    if (into > 0f) kept.Add(desc + $"、柵の中の芝の上に {into / U:F1}m");
                }
            }
            return $"消した木 {gone.Count}：\n  " + string.Join("\n  ", gone) + $"\n残した木（枝先が柵の中の芝の上にかかる）{kept.Count}：\n  " + string.Join("\n  ", kept);
        }
    }
}
