using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using P = PixelCity.EditorTools.CapePlan;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2027-01-01（指示：Phase 4 段2 その5 の B）：岬に立っている人 5人。今ある、立っている人の板（Person_*。4つの向きの絵）を、そのまま使う。動かない。
    /// - 背丈は CapePlan.Human（0.7P）。足もとは、その場所の、いちばん上の面の高さに合わせる（めり込まない・浮かない）。
    /// - 操作する人は、すり抜けてよい（歩ける所の表 CapeWalk に、入れない）。
    /// メニュー「2」で岬に入る。いない岬は「2o」。
    /// </summary>
    public static class CapePeople
    {
        public const string Prefix = "立っている人 ";
        /// <summary>false にすると、立っている人のいない岬を作る。</summary>
        public static bool On = true;
        /// <summary>場所の名前、Prefab（服の色の違い）、場所（P）、向いている向き（割り付けの、右と奥）、決めた地面の高さ（ドット）。</summary>
        public sealed class One { public string name, prefab; public Vector2 q, look; public float y; }
        public static List<One> All()
        {
            var o = new List<One>(); void Add(string n, string p, Vector2 q, Vector2 look, float y) => o.Add(new One { name = n, prefab = p, q = q, look = look.normalized, y = y });
            { var l = CapeHouses.Lots.First(e => e.name == "石の倉庫"); var (a, n) = l.Foot(CapeHouses.Side.F, -14f, 24f); Add("倉庫の大きい扉の前", "Person_Worker_C", a, n, P.Quay); }
            { var b = CapeHarbor.Pier; Add("桟橋の先の端", "Person_Woman_A", b.At(b.w * 0.5f - 36f, 2f), b.At(1f, 0f) - b.At(0f, 0f), CapeHarbor.DeckTop); }
            { float xe = ((P.Mid - P.Quay) / P.Riser - 1) * P.Tread + 4f; Add("下の階段の上の踊り場", "Person_Man_B", P.Low(xe + 40f, 31f), new Vector2(1f, -0.35f), P.Mid); }
            { var l = CapeHouses.Lots.First(e => e.name == "家1"); var (a, n) = l.Foot(CapeHouses.Side.F, -20f, 21f); Add("家1 の扉の前", "Person_Elder_C", a, new Vector2(-0.8f, -0.6f), P.Mid); }
            { var m = CapeHarbor.Moles.First(e => e.walk); var (q, _, inn, half) = m.At(m.Len * 0.5f); Add("主の防波堤のまん中", "Person_Man_A", q - inn * (half * 0.25f), -inn, m.top); }
            return o;
        }
        /// <summary>場所 q の、決めた高さ y の近く（±4ドット）で、いちばん上の面の高さ（ドット）。</summary>
        public static float Ground(Vector2 q, float y)
        {
            float best = -1e9f; foreach (string root in new[] { CapeBuilder.WalkRoot, CapeHarbor.Root, "草と花/細い道（土）" }) { var g = GameObject.Find(root); if (g == null) continue; foreach (var mf in g.GetComponentsInChildren<MeshFilter>()) foreach (var (a3, b3, c3) in CapeWalk.Tris(mf)) { if (Mathf.Abs(a3.y / P.D - y) > 8f) continue; Vector2 a = CapeWalk.Q(a3), b = CapeWalk.Q(b3), c = CapeWalk.Q(c3); float det = (b.x - a.x) * (c.y - a.y) - (c.x - a.x) * (b.y - a.y); if (Mathf.Abs(det) < 1e-9f) continue; float u = ((q.x - a.x) * (c.y - a.y) - (c.x - a.x) * (q.y - a.y)) / det, v = ((b.x - a.x) * (q.y - a.y) - (q.x - a.x) * (b.y - a.y)) / det; if (u < 0f || v < 0f || u + v > 1f) continue; float h = (a3.y + (b3.y - a3.y) * u + (c3.y - a3.y) * v) / P.D; if (Mathf.Abs(h - y) < 4f) best = Mathf.Max(best, h); } }
            return best > -1e8f ? best : throw new InvalidOperationException($"立っている人の足もとに、面がない：{q}、高さ {y}");
        }
        public static string Put(Func<string, Transform> root, Action<string, int> count)
        {
            var home = root("人物"); if (!On) return "立っている人：なし"; int k = 0; string log = "立っている人："; foreach (var e in All())
            {
                var g = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/{e.prefab}.prefab") ?? throw new InvalidOperationException("Prefab がない：" + e.prefab)); g.name = $"{Prefix}{++k} {e.name}"; g.transform.SetParent(home, false); float y = Ground(e.q, e.y); var d = P.Dir(e.look); g.transform.SetPositionAndRotation(P.W(e.q, y), Quaternion.Euler(0f, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, 0f)); g.transform.localScale = Vector3.one * P.Human; count("立っている人", 1); log += $"{k} {e.name}（{e.q.x:F2}, {e.q.y:F2}、高さ {y:F1}、{e.prefab}）、";
            }
            return log;
        }
        /// <summary>開いている岬で、立っている人だけを作り直す（保存しない。場所を試す時用）。</summary>
        public static string Try() { Transform Of(string n) { var o = UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects().FirstOrDefault(q => q.name == n); return (o != null ? o : new GameObject(n)).transform; } foreach (var t in Of("人物").Cast<Transform>().ToArray()) UnityEngine.Object.DestroyImmediate(t.gameObject); return Put(Of, (a, n) => { }); }
    }
}
