using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-10 塊E：道・歩道・縁石の高さの点検（機械）。T2c の道の線に沿って 0.25 おきに、車道・縁石・歩道の位置から真下へ光線を当て、いちばん上の面を調べる。
    /// - 埋まる：車道・縁石・歩道の位置で、車道などの面があるのに、その上に芝・土・砂（地面）がある（道の線の先で、舗装のない所は数えない）。
    /// - すき間：いちばん上の面がない、または水。
    /// - 段の差：縁石をはさんだすぐ近くの2点（車道の端の 0.01 内側と、歩道の縁石の側の 0.01 外側）の高さの差が、そのシーンの中央値から 0.006 マス（約2.4cm）より違う。
    /// - つなぎ目：車道の中央の高さが、となりの点（0.25）と 0.012 マスより違い、その前後の差の3倍より大きい（坂ではなく段）。
    /// 交差点の円の中は調べない（道の帯の始まりと終わり＝cut0・cut1 の 0.3 内側まで）。結果は CSV（テストが読む）。
    /// </summary>
    public static class RoadSurfaceCheck
    {
        public const string CsvPath = "Assets/PixelCity/Settings/RoadSurfaceCheck.csv";
        public static readonly string[] Scenes = { StandardTownC3.ScenePath, "Assets/PixelCity/Scenes/Candidates/NewTown_F2.unity", HeightsG.ScenePath, HeightsG.LifeScenePath };

        [MenuItem("PixelCity/道と歩道の高さの点検（2026-12-10 塊E）")]
        public static void Menu() => Debug.Log("[PixelCity] " + RunAll());

        public enum Cls { None, Road, Curb, Walk, Ground, Water, Other }
        static Cls ClassOf(Material m)
        {
            if (m == null) return Cls.Other; string n = m.name;
            if (n.StartsWith("M_Sea_")) return n.Contains("Water") ? Cls.Water : Cls.Ground; // 2026-12-10 海抜の地形：地形の素材（M_Sea_…）は地面、水面だけ水
            if (n.Contains("Water") || n.Contains("Sea") || n.Contains("River")) return Cls.Water;
            if (n.Contains("Curb") || n.Contains("StoneBlock")) return Cls.Curb;
            if (n.Contains("Sidewalk") || n.Contains("Paving")) return Cls.Walk;
            if (n.Contains("Road") || n.Contains("Line") || n.Contains("Crossing") || n.Contains("Paint")) return Cls.Road;
            if (n.Contains("Grass") || n.Contains("Lawn") || n.Contains("Soil") || n.Contains("Sand") || n.Contains("Field") || n.Contains("Hill") || n.Contains("Mountain") || n.Contains("Bank") || n.Contains("Gravel")) return Cls.Ground;
            return Cls.Other;
        }

        public sealed class Result { public string scene; public int samples, bridgeSamples, buried, gap, step, joint; public float curb; public List<string> examples = new List<string>(); }

        public static string RunAll()
        {
            var rs = new List<Result>(); foreach (var s in Scenes) if (File.Exists(s)) rs.Add(Check(s));
            var sb = new StringBuilder(); sb.AppendLine("scene,samples,bridgeSamples,buried,gap,step,joint,curb");
            foreach (var r in rs) sb.AppendLine($"{Path.GetFileNameWithoutExtension(r.scene)},{r.samples},{r.bridgeSamples},{r.buried},{r.gap},{r.step},{r.joint},{r.curb:F4}");
            File.WriteAllText(CsvPath, sb.ToString(), new UTF8Encoding(false)); AssetDatabase.ImportAsset(CsvPath);
            return string.Join("\n", rs.Select(r => $"{Path.GetFileNameWithoutExtension(r.scene)}：点 {r.samples}（橋の上 {r.bridgeSamples}）、埋まる {r.buried}、すき間 {r.gap}、段の差 {r.step}、つなぎ目 {r.joint}（縁石の高さ {r.curb:F4}）" + (r.examples.Count > 0 ? "\n    例：" + string.Join("／", r.examples.Take(24)) : "")));
        }

        public static Result Check(string scenePath)
        {
            var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            var res = new Result { scene = scenePath };
            var temp = new List<GameObject>(); var info = new Dictionary<Collider, (Mesh mesh, Material[] mats, string name)>();
            try
            {
                foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.InstanceID))
                {
                    if (!r.enabled || !r.gameObject.activeInHierarchy) continue; var mf = r.GetComponent<MeshFilter>(); if (mf == null || mf.sharedMesh == null) continue;
                    var b = r.bounds; if (b.min.y > 4f) continue;
                    if (r.sharedMaterials.All(m => ClassOf(m) == Cls.Other) && !r.name.Contains("橋")) continue;
                    if (r.name == "縁の線" || r.sharedMaterials.Any(m => m != null && m.HasProperty("_AlphaClip") && m.GetFloat("_AlphaClip") > 0.5f && ClassOf(m) == Cls.Other && !r.name.Contains("橋"))) continue;
                    var go = new GameObject("tmp_surface") { hideFlags = HideFlags.HideAndDontSave }; temp.Add(go);
                    go.transform.SetPositionAndRotation(r.transform.position, r.transform.rotation); go.transform.localScale = r.transform.lossyScale;
                    var mc = go.AddComponent<MeshCollider>(); mc.sharedMesh = mf.sharedMesh; info[mc] = (mf.sharedMesh, r.sharedMaterials, r.name);
                }
                Physics.SyncTransforms();
                Cls HitCls(RaycastHit h)
                {
                    if (!info.TryGetValue(h.collider, out var inf)) return Cls.Other;
                    int tri = h.triangleIndex; int sub = 0, acc = 0;
                    for (int s = 0; s < inf.mesh.subMeshCount; s++) { int n = (int)inf.mesh.GetSubMesh(s).indexCount / 3; if (tri < acc + n) { sub = s; break; } acc += n; }
                    var m = sub < inf.mats.Length ? inf.mats[sub] : null; var c = ClassOf(m);
                    if (c == Cls.Other && inf.name.Contains("橋")) return Cls.Road; // 橋の床（コンクリートの面など）
                    return c;
                }
                (Cls c, float y, bool roadBelow) Top(Vector2 p)
                {
                    // 上から順に、面を4枚まで（RaycastAll は1つのメッシュから1点しか返さず、同じメッシュの中で芝の下に埋まった車道が見えないため、当たった所の少し下から当て直す）
                    var sorted = new List<RaycastHit>(); float y0 = 30f;
                    for (int it = 0; it < 4; it++) { if (!Physics.Raycast(new Vector3(p.x, y0, p.y), Vector3.down, out var hh, 60f, ~0, QueryTriggerInteraction.Collide)) break; sorted.Add(hh); y0 = hh.point.y - 0.0008f; }
                    if (sorted.Count == 0) return (Cls.None, float.NaN, false);
                    var c = HitCls(sorted[0]);
                    bool below = sorted.Skip(1).Any(x => { var k = HitCls(x); return (k == Cls.Road || k == Cls.Curb || k == Cls.Walk) && sorted[0].point.y - x.point.y < 0.3f; });
                    return (c, sorted[0].point.y, below);
                }
                var B = TownShapeBuilder.PrepareForLife(new TownShapeT2c());
                var diffs = new List<(float d, string where)>();
                for (int k = 0; k < B.polys.Count; k++)
                {
                    var poly = B.polys[k]; float half = B.L.roads[k].HalfLane;
                    float s0 = B.cut0 != null ? B.cut0[k] + 0.3f : 0.3f, s1 = B.cut1 != null ? B.cut1[k] - 0.3f : poly.Length - 0.3f;
                    var centre = new List<(float s, float y, Vector2 p)>();
                    for (float s = s0; s <= s1; s += 0.25f)
                    {
                        var p = poly.At(s); var n = ShapePoly.Left(poly.Dir(s)); res.samples++;
                        string W(string what) => $"{B.L.roads[k].name} s{s:F1} ({p.x:F1},{p.y:F1}) {what}";
                        var c0 = Top(p);
                        // 埋まる：車道・縁石・歩道の面があるのに、その上に地面（芝・土）がある。すき間：面がない、または水
                        // 横の位置：車道の中央・半分・端の 0.06 内側、縁石の中央、歩道（または石の縁）の中央。道ごとの横の幅（Side）で決める（歩道のない路地は、縁が 0.31 しかない）
                        float sL = B.L.roads[k].Side(true), sR = B.L.roads[k].Side(false);
                        float Wk(float side) => side > TownLayoutBase.Curb + 0.02f ? half + TownLayoutBase.Curb + (side - TownLayoutBase.Curb) * 0.5f : half + side * 0.5f;
                        foreach (float t in new[] { 0f, half * 0.5f, -half * 0.5f, half - 0.06f, -(half - 0.06f), half + TownLayoutBase.Curb * 0.5f, -(half + TownLayoutBase.Curb * 0.5f), Wk(sL), -Wk(sR) })
                        {
                            var q = p + n * t; var tp = Top(q); string what = Mathf.Abs(t) < half ? "車道" : Mathf.Abs(t) < half + TownLayoutBase.Curb ? "縁石" : "歩道";
                            if (tp.c == Cls.Ground && tp.roadBelow) { res.buried++; if (res.examples.Count < 60) res.examples.Add(W($"{what} t{t:F2} が地面の下")); }
                            else if (tp.c == Cls.Water || (tp.c == Cls.None && !float.IsNaN(c0.y))) { res.gap++; if (res.examples.Count < 60) res.examples.Add(W($"{what} t{t:F2} にすき間（{tp.c}）")); }
                        }
                        // 段の差：縁石をはさんだ、すぐ近くの2点（車道の端の 0.01 内側と、歩道の縁石の側の 0.01 外側）
                        foreach (float sg in new[] { -1f, 1f })
                        {
                            var te = Top(p + n * sg * (half - 0.01f)); var tw = Top(p + n * sg * (half + TownLayoutBase.Curb + 0.01f));
                            if (te.c == Cls.Road && (tw.c == Cls.Walk || tw.c == Cls.Curb)) diffs.Add((tw.y - te.y, W($"段の差（{(sg > 0 ? "左" : "右")}）")));
                        }
                        if (c0.c == Cls.Road) centre.Add((s, c0.y, p));
                    }
                    // つなぎ目：車道の中央の高さの、となりとの差が 0.012 より大きく、前後の差の3倍より大きい所（坂ではなく、段）
                    for (int i = 1; i < centre.Count; i++)
                    {
                        if (centre[i].s - centre[i - 1].s > 0.3f) continue;
                        float d = Mathf.Abs(centre[i].y - centre[i - 1].y);
                        float dp = i >= 2 && centre[i - 1].s - centre[i - 2].s < 0.3f ? Mathf.Abs(centre[i - 1].y - centre[i - 2].y) : 0f;
                        float dn = i + 1 < centre.Count && centre[i + 1].s - centre[i].s < 0.3f ? Mathf.Abs(centre[i + 1].y - centre[i].y) : 0f;
                        if (d > 0.012f && d > 3f * Mathf.Max(dp, dn)) { res.joint++; if (res.examples.Count < 60) res.examples.Add($"{B.L.roads[k].name} s{centre[i].s:F1} ({centre[i].p.x:F1},{centre[i].p.y:F1}) 車道の中央に段 {centre[i].y - centre[i - 1].y:+0.000;-0.000}"); }
                    }
                }
                if (diffs.Count > 0)
                {
                    var sorted = diffs.Select(d => d.d).OrderBy(x => x).ToList(); res.curb = sorted[sorted.Count / 2];
                    foreach (var (d, w) in diffs) if (Mathf.Abs(d - res.curb) > 0.006f) { res.step++; if (res.examples.Count < 40) res.examples.Add($"{w} {d:F3}"); }
                }
                // 橋の上の点の数（橋のメッシュの上に当たった、車道の中央の点）
                foreach (var kv in info) if (kv.Value.name.Contains("橋")) res.bridgeSamples += CountOver(kv.Key, B);
            }
            finally { foreach (var g in temp) if (g != null) Object.DestroyImmediate(g); }
            return res;
        }

        static int CountOver(Collider c, TownShapeBuilder.Built B)
        {
            int n = 0;
            for (int k = 0; k < B.polys.Count; k++) { var poly = B.polys[k]; for (float s = 0.3f; s < poly.Length - 0.3f; s += 0.25f) { var p = poly.At(s); if (c.Raycast(new Ray(new Vector3(p.x, 30f, p.y), Vector3.down), out _, 60f)) n++; } }
            return n;
        }
    }
}
