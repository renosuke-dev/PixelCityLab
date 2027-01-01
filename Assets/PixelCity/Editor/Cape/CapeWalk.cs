using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using PixelCity.Cape;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;
using P = PixelCity.EditorTools.CapePlan;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-26（指示：Phase 4 段1 その1b 歩いて見る仕組み）：岬のシーンに、歩く仕組み（CapeWalker）を足す。土台の形・絵・草木・建物・光は変えない。
    /// - 歩ける所の表（CapeWalkMap）を、シーンの形から計算する（ます 0.05）。歩ける＝「歩ける面」の上で、崖の岩・柵・建物・木の幹・低木・人に当たらず、となりのますとの高さの差が 9ドットまでの所。階段は、決めた数字から坂の高さにする。
    /// - 滝の口は、柵を切ってあるので、柵の線の続きを、歩けない線にする。砂浜は、波打ちぎわ（海面から 1ドット）まで。
    /// - カメラが崖や地面の中に入らないように、崖と歩ける面の形を、歩く仕組みに渡す（CapeSolid が、再生の始まりに読む）。前もって作る、カメラの表（その1e の CapeCameraBake）は、2026-12-28 のその1f で、なくした。
    /// - 人の大きさ（CapePlan.Human。2026-12-28 のその1g から 0.7）は、操作する人物と、立っている人の、両方に入れる。歩ける所の表は、人の大きさを変えても、変わらない（人の半径は、歩くときに見る）。
    /// - 光（Phase4Look＝試し1 の値）は、再生中だけの物。岬のシーンを再生したら、自動で入れる（下の CapeWalkPlay）。
    /// メニュー「PixelCity > 灯台の岬（Phase 4 段1） > 3 歩く仕組みを足す」。土台を作り直すと（2）、続けて、これも足す。
    /// </summary>
    public static class CapeWalk
    {
        public const string RootName = "歩く仕組み", PersonName = "操作する人物（アニメ調・走りのコマ）", MapPath = CapeBuilder.Folder + "/Cape_WalkMap.bytes", MaterialName = "M_Person_Runner3D_Anime_Pix";
        /// <summary>柵の、表を焼く時の形（段1 その5 で、見える横木を細くした。表は、前の形のまま焼く）。</summary>
        public const string FencePath = CapeBuilder.Folder + "/木の柵_歩ける所用_Mesh.asset";
        const float Cell = 0.05f, X0 = -14f, Y0 = -9.6f, Radius = 0.2f, StepMax = 9f; const int NY = 352; /// <summary>表の横のますの数。港の物（段2 その3）があるときは、桟橋の先（r 17.9）まで広げる。Bake の始めに決める。</summary>
        static int NX = 546;
        /// <summary>今の人の半径（P）。Radius は、背丈 1P のときの半径。</summary>
        const float Body = Radius * P.Human, Slack = 0.01f; // Slack：歩く式（CapeWalkMap.Move）は、半径より 0.01 近い所まで通す。行ける所も、それに合わせる
        /// <summary>始まりの位置（岸壁の広場の左。固定アングルで、今いる男性と重ならない所）。向きは、奥（階段の側）。</summary>
        public static readonly Vector2 Start = new Vector2(0.6f, -3.9f);

        [MenuItem("PixelCity/灯台の岬（Phase 4 段1）/3 歩く仕組みを足す")]
        static void Menu() { if (EditorSceneManager.GetActiveScene().path != CapeBuilder.ScenePath) { if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return; EditorSceneManager.OpenScene(CapeBuilder.ScenePath); } Debug.Log("[PixelCity] " + Add()); }

        // ================= 歩ける所の表 =================
        internal static Vector2 Q(Vector3 w) => new Vector2(Vector3.Dot(w, P.R), Vector3.Dot(w, P.F)) / P.S;
        static Vector2 At(int i) => new Vector2(X0 + (i % NX + 0.5f) * Cell, Y0 + (i / NX + 0.5f) * Cell);
        static int Index(Vector2 q) { int x = Mathf.FloorToInt((q.x - X0) / Cell), y = Mathf.FloorToInt((q.y - Y0) / Cell); return x < 0 || y < 0 || x >= NX || y >= NY ? -1 : y * NX + x; }

        internal static IEnumerable<(Vector3 a, Vector3 b, Vector3 c)> Tris(MeshFilter mf)
        {
            var m = mf.sharedMesh; var v = m.vertices.Select(mf.transform.TransformPoint).ToArray(); for (int s = 0; s < m.subMeshCount; s++) { var t = m.GetTriangles(s); for (int i = 0; i < t.Length; i += 3) yield return (v[t[i]], v[t[i + 1]], v[t[i + 2]]); }
        }
        internal static MeshFilter[] Under(string root) { var g = GameObject.Find(root); if (g == null) throw new InvalidOperationException("シーンに「" + root + "」がない"); return g.GetComponentsInChildren<MeshFilter>().Where(m => m.sharedMesh != null).ToArray(); }

        // 階段の座標（ドット）：x＝上る向き（砂浜への階段は、縁に沿って）、z＝手前の端から奥へ（同じく、縁から外へ）
        static Vector2 InLow(Vector2 q) { var d = (q - P.LowStair) * P.Person; float c = Mathf.Cos(P.LowAng * Mathf.Deg2Rad), s = Mathf.Sin(P.LowAng * Mathf.Deg2Rad); return new Vector2(d.x * c + d.y * s, -d.x * s + d.y * c); }
        static Vector2 InHigh(Vector2 q) { var d = (q - P.HighStair) * P.Person; float c = Mathf.Cos(P.HighAng * Mathf.Deg2Rad), s = Mathf.Sin(P.HighAng * Mathf.Deg2Rad), e = -d.x; return new Vector2(e * c + d.y * s, -e * s + d.y * c); }
        static Vector2 InBeach(Vector2 q) { Vector2 a = P.QuayP[P.BeachStairEdge], b = P.QuayP[P.BeachStairEdge + 1], t = (b - a).normalized, d = (q - Vector2.Lerp(a, b, P.BeachStairAt)) * P.Person; return new Vector2(Vector2.Dot(d, t), Vector2.Dot(d, new Vector2(t.y, -t.x))); }
        static readonly int NLow = Mathf.RoundToInt((P.Mid - P.Quay) / P.Riser), NHigh = Mathf.RoundToInt((P.Up - P.Mid) / P.Riser);
        static float Ramp(float x) => P.Riser * (x / P.Tread + 0.5f); // 段のまん中を通る線

        /// <summary>階段の、足を置ける所か（坂の高さも返す）。</summary>
        internal static bool OnStair(Vector2 q, out float y)
        {
            var l = InLow(q); if (l.x > -5f && l.x < NLow * P.Tread - 5f && l.y > 0 && l.y < P.StairW) { y = P.Quay + Ramp(l.x); return true; }
            var h = InHigh(q); if (h.x > -5f && h.x < NHigh * P.Tread - 5f && h.y > 0 && h.y < P.StairW) { y = P.Mid + Ramp(h.x); return true; }
            var b = InBeach(q); if (b.y > -5f && b.y < P.BeachStepN * P.Tread - 5f && Mathf.Abs(b.x) < P.BeachStairW * 0.5f) { y = P.Quay - Ramp(b.y); return true; }
            y = 0; return false;
        }
        /// <summary>階段と踊り場の、縁の石（歩けない）。</summary>
        static bool OnCurb(Vector2 q)
        {
            var l = InLow(q); float xe = (NLow - 1) * P.Tread + 4f, xl = xe + P.LandL; if (l.x > 0 && l.x < xl + 7f && l.y > -7f && l.y <= 0 || l.x > 0 && l.x < xe && l.y >= P.StairW && l.y < P.StairW + 20f || l.x >= xl && l.x < xl + 7f && l.y > -7f && l.y < P.LandDepth) return true;
            var h = InHigh(q); if (h.x > 0 && h.x < (NHigh - 1) * P.Tread + 20f && (h.y > -7f && h.y <= 0 || h.y >= P.StairW && h.y < P.StairW + 24f)) return true;
            var b = InBeach(q); float s = Mathf.Abs(b.x) - P.BeachStairW * 0.5f; return s >= 0 && s < 7f && b.y > 0 && b.y < (P.BeachStepN - 1) * P.Tread;
        }

        sealed class Baked { public float[] surf, dist, height; public bool[] solid, blocked, reach; public string log; }

        static Baked Bake()
        {
            bool port = CapeHarbor.Here; NX = port ? 660 : 546; int n = NX * NY; var o = new Baked { surf = Enumerable.Repeat(-1e9f, n).ToArray(), dist = new float[n], height = new float[n], solid = new bool[n], blocked = new bool[n], reach = new bool[n] }; var sb = new StringBuilder();
            // 1. 歩ける面の、いちばん上の高さ（上向きの面だけ）
            foreach (var mf in Under(CapeBuilder.WalkRoot)) foreach (var (a3, b3, c3) in Tris(mf))
            {
                var up3 = Vector3.Cross(b3 - a3, c3 - a3); if (up3.y <= 0f || up3.y < 0.5f * Mathf.Sqrt(up3.x * up3.x + up3.y * up3.y + up3.z * up3.z)) continue; /* normalized は、小さい三角形（沢の溝）で 0 になるので、使わない */ Vector2 a = (Q(a3) - new Vector2(X0, Y0)) / Cell, b = (Q(b3) - new Vector2(X0, Y0)) / Cell, c = (Q(c3) - new Vector2(X0, Y0)) / Cell; float det = (b.x - a.x) * (c.y - a.y) - (c.x - a.x) * (b.y - a.y); if (Mathf.Abs(det) < 1e-6f) continue;
                int x0 = Mathf.Max(0, (int)Mathf.Min(a.x, Mathf.Min(b.x, c.x))), x1 = Mathf.Min(NX - 1, (int)Mathf.Max(a.x, Mathf.Max(b.x, c.x)) + 1), y0 = Mathf.Max(0, (int)Mathf.Min(a.y, Mathf.Min(b.y, c.y))), y1 = Mathf.Min(NY - 1, (int)Mathf.Max(a.y, Mathf.Max(b.y, c.y)) + 1);
                for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) { float qx = x + 0.5f, qy = y + 0.5f, u = ((qx - a.x) * (c.y - a.y) - (c.x - a.x) * (qy - a.y)) / det, v = ((b.x - a.x) * (qy - a.y) - (qx - a.x) * (b.y - a.y)) / det; if (u < -1e-4f || v < -1e-4f || u + v > 1.0002f) continue; float h = (a3.y + (b3.y - a3.y) * u + (c3.y - a3.y) * v) / P.D; int i = y * NX + x; if (h > o.surf[i]) o.surf[i] = h; }
            }
            // 1b. 沢（段1 その3d）：渡る石の上は、石の高さで平ら
            bool brook = CapeStream.Here; if (brook) for (int i = 0; i < n; i++) if (o.surf[i] > P.Mid - 14f && o.surf[i] < P.Mid + 4f && CapeStream.OnSlab(At(i))) o.surf[i] = CapeStream.SlabY;
            // 1c. 桟橋の床（段2 その3）：板のすき間も、平らな面とみなす
            if (port) for (int i = 0; i < n; i++) if (o.surf[i] < CapeHarbor.DeckTop - 20f && CapeHarbor.OnDeck(At(i))) o.surf[i] = CapeHarbor.DeckTop;
            // 1d. 主の防波堤の上（段2 その3b）
            if (port) for (int i = 0; i < n; i++) if (o.surf[i] < P.Quay - 6f && CapeHarbor.OnMole(At(i), out float my)) o.surf[i] = my;
            // 2. 崖の岩と柵：面の上の点を細かく取り、足もとから 6〜50ドットの高さにある所を、歩けない所にする
            var fence = CapeStream.Here ? AssetDatabase.LoadAssetAtPath<Mesh>(FencePath) : null; IEnumerable<(Vector3 a, Vector3 b, Vector3 c)> Rails() { var v = fence.vertices; for (int s = 0; s < fence.subMeshCount; s++) { var t = fence.GetTriangles(s); for (int i = 0; i < t.Length; i += 3) yield return (v[t[i]], v[t[i + 1]], v[t[i + 2]]); } }
            foreach (var t in Under("崖").SelectMany(Tris).Concat(fence != null ? Rails() : Under("柵").SelectMany(Tris))) Points(t.a, t.b, t.c, 0.035f, p => { int i = Index(Q(p)); if (i < 0) return; float h = p.y / P.D - o.surf[i]; if (h > 6f && h < 50f) o.solid[i] = true; });
            // 3. 建物・木の幹・人：かんたんな形（円と長方形）
            var annex = GameObject.Find("付属の建物 " + CapeBuilder.AnnexName).transform; var inv = Quaternion.Inverse(annex.rotation); var round = new List<(Vector2 c, float r)> { (P.Lighthouse, 41f / P.Person) };
            foreach (Transform t in GameObject.Find("木").transform) round.Add((Q(t.position), 5f / P.Person)); foreach (Transform t in GameObject.Find("低木").transform) { int at = Index(Q(t.position)); if (at >= 0 && Mathf.Abs(o.surf[at] - t.position.y / P.D) < 6f) round.Add((Q(t.position), 8f / P.Person)); } /* 低木（段1 その2b）。崖の棚の低木は、除く */ foreach (Transform t in GameObject.Find("人物").transform) if (!t.name.StartsWith(CapePeople.Prefix)) round.Add((Q(t.position), 6f / P.Person)); /* 段2 その5：立っている5人は、すり抜けてよい（指示） */
            for (int i = 0; i < n; i++) { var q = At(i); if (o.surf[i] < -1e8f) continue; var d = inv * (P.W(q) - P.W(P.Annex)) / P.D; if (o.surf[i] > P.Up - 5f && Mathf.Abs(d.x) < 57f && Mathf.Abs(d.z) < 39f || round.Any(r => (r.c - q).sqrMagnitude < r.r * r.r)) o.solid[i] = true; }
            if (CapeHouses.Here) for (int i = 0; i < n; i++) if (o.surf[i] > -1e8f && CapeHouses.Solid(At(i), o.surf[i])) o.solid[i] = true; // 3b. 家・倉庫・低い建物（段2 その2）
            if (port) for (int i = 0; i < n; i++) if (o.surf[i] > -1e8f && CapeHarbor.Solid(At(i), o.surf[i])) o.solid[i] = true; // 3c. 杭・係船の柱・階段の壁の柱・足した柵（段2 その3）
            if (CapeLantern.Here) for (int i = 0; i < n; i++) if (o.surf[i] > -1e8f && CapeLantern.Solid(At(i), o.surf[i])) o.solid[i] = true; // 3d. 地面に立つランタンの柱（段2 その4）
            // 4. 滝の口：柵の線（縁から 0.17）の続き
            var lip = P.Keeps.First(k => k.name.EndsWith("滝の口")); Vector2 l0 = P.Inset(P.MidP, 0, 0.17f), l1 = P.Inset(P.MidP, 1, 0.17f);
            for (int i = 0; i < n; i++) { var q = At(i); if (Mathf.Abs(q.x - lip.c.x) < lip.size.x * 0.5f + 0.2f && P.SegDist(l0, l1, q) < 0.05f) o.solid[i] = true; }
            // 4b. 沢の水の中（渡る石の上は、歩ける）
            if (brook) for (int i = 0; i < n; i++) if (o.surf[i] > P.Mid - 14f && o.surf[i] < P.Mid + 4f) { var q = At(i); if (CapeStream.InWater(q)) o.solid[i] = true; else if (CapeStream.OnSlab(q)) o.solid[i] = false; }
            // 5. 歩けない所：面がない、海の中、縁の石、となりのますとの高さの差が大きい
            int off = 0; for (int i = 0; i < n; i++)
            {
                var q = At(i); bool st = OnStair(q, out float ramp); if (o.surf[i] < 1f || o.solid[i] || OnCurb(q)) { o.blocked[i] = true; continue; }
                if (st) { if (Mathf.Abs(o.surf[i] - ramp) > 5.5f) { off++; o.blocked[i] = true; } continue; }
                int x = i % NX, y = i / NX; for (int dy = -1; dy <= 1; dy++) for (int dx = -1; dx <= 1; dx++) { int X = x + dx, Y = y + dy; if (X >= 0 && Y >= 0 && X < NX && Y < NY && Mathf.Abs(o.surf[Y * NX + X] - o.surf[i]) > StepMax && !OnStair(At(Y * NX + X), out _)) o.blocked[i] = true; }
            }
            if (off > 0) sb.AppendLine($"★階段で、高さが決めた数字と違うます {off}");
            // 6. 歩けない所までの距離（1.27 まで）。ますのふちの、細かいぎざぎざを、まわり 9ますの平均でならす
            const int W = 26; var ring = new List<(int dx, int dy, float d)>(); for (int dy = -W; dy <= W; dy++) for (int dx = -W; dx <= W; dx++) { float d = Mathf.Sqrt(dx * dx + dy * dy); if (d > 0 && d <= W) ring.Add((dx, dy, d)); } ring.Sort((p, q) => p.d.CompareTo(q.d));
            var raw = new float[n]; System.Threading.Tasks.Parallel.For(0, NY, y => { for (int x = 0; x < NX; x++) { int i = y * NX + x; if (o.blocked[i]) continue; raw[i] = W * Cell; foreach (var (dx, dy, d) in ring) { int X = x + dx, Y = y + dy; if (X < 0 || Y < 0 || X >= NX || Y >= NY || o.blocked[Y * NX + X]) { raw[i] = (d - 0.5f) * Cell; break; } } } });
            for (int y = 0; y < NY; y++) for (int x = 0; x < NX; x++) { int i = y * NX + x; if (o.blocked[i] || x == 0 || y == 0 || x == NX - 1 || y == NY - 1) { o.dist[i] = raw[i]; continue; } float s = 0; for (int dy = -1; dy <= 1; dy++) for (int dx = -1; dx <= 1; dx++) s += raw[i + dy * NX + dx] * (dx == 0 && dy == 0 ? 4 : dx == 0 || dy == 0 ? 2 : 1); o.dist[i] = Mathf.Min(raw[i], s / 16f); }
            // 7. 足もとの高さ：階段は坂。ほかは、まわり（0.15 まで）の平均（踏み分け道の 1ドットの段も、なめらかに）
            for (int i = 0; i < n; i++) { if (OnStair(At(i), out float ramp)) { o.height[i] = ramp; continue; } if (o.surf[i] < -1e8f) continue; int x = i % NX, y = i / NX, c = 0; float s = 0; for (int dy = -3; dy <= 3; dy++) for (int dx = -3; dx <= 3; dx++) { int X = x + dx, Y = y + dy, j = Y * NX + X; if (X < 0 || Y < 0 || X >= NX || Y >= NY || Mathf.Abs(o.surf[j] - o.surf[i]) > 3f || OnStair(At(j), out _)) continue; s += o.surf[j]; c++; } o.height[i] = c > 0 ? s / c : o.surf[i]; }
            // 8. 始まりの位置から、歩いて行ける所
            var todo = new Queue<int>(); int st0 = Index(Start); if (o.dist[st0] < Body) throw new InvalidOperationException("始まりの位置が、歩けない所"); todo.Enqueue(st0); o.reach[st0] = true; while (todo.Count > 0) { int i = todo.Dequeue(); foreach (int j in new[] { i - 1, i + 1, i - NX, i + NX }) if (j >= 0 && j < n && !o.reach[j] && o.dist[j] >= Body - Slack) { o.reach[j] = true; todo.Enqueue(j); } }
            o.log = sb + Areas(o); return o;
        }

        /// <summary>三角形の上の点を、およそ step（P）ごとに取る。</summary>
        internal static void Points(Vector3 a, Vector3 b, Vector3 c, float step, Action<Vector3> put)
        {
            float l = Mathf.Max((b - a).magnitude, Mathf.Max((c - b).magnitude, (a - c).magnitude)) / P.S; int n = Mathf.Clamp(Mathf.CeilToInt(l / step), 1, 400); for (int i = 0; i <= n; i++) for (int j = 0; i + j <= n; j++) put(a + (b - a) * (i / (float)n) + (c - a) * (j / (float)n));
        }

        static string Zone(float h, Vector2 q) => OnStair(q, out _) ? h < P.Quay ? "砂浜への階段" : h < P.Mid ? "階段（岸壁→中の段）" : "階段（中の段→上の段）" : h < 16f ? "砂浜" : h < 60f && CapeHarbor.Here && CapeHarbor.OnDeck(q) ? "桟橋" : h < 60f && CapeHarbor.Here && !P.Inside(P.QuayP, q) && CapeHarbor.OnMole(q, out _) ? "主の防波堤" : h < 60f ? "岸壁" : h < 210f ? "中の段と踊り場" : "上の段";
        static string Areas(Baked o)
        {
            var g = Enumerable.Range(0, o.surf.Length).Where(i => !o.blocked[i]).GroupBy(i => Zone(o.height[i], At(i))).OrderBy(z => z.Min(i => o.height[i]));
            return $"人の中心が行ける所（面積、P×P。人の半径 {Body:F2}）／物のない所のうち、始まりの位置から歩いて行ける割合\n" + string.Join("\n", g.Select(z => { int all = z.Count(i => o.dist[i] >= Body - Slack), ok = z.Count(i => o.reach[i]); return $"  {z.Key}：{ok * Cell * Cell:F1}（{(all > 0 ? 100f * ok / all : 0):F1}%）、高さ {z.Min(i => o.height[i]):F1}〜{z.Max(i => o.height[i]):F1}ドット"; })) + "\n";
        }

        // ================= シーンに足す =================
        public static string Add() { string log; using (new CapeSaveGuard()) log = AddToScene(); return log + CapeSaveGuard.Last; }

        /// <summary>開いている岬のシーンに足して（前の物は作り直す）、保存する。</summary>
        internal static string AddToScene()
        {
            var scene = EditorSceneManager.GetActiveScene(); if (scene.path != CapeBuilder.ScenePath) return "岬のシーンが開いていない：" + scene.path; if (Application.isPlaying) return "再生中は使えない";
            foreach (var g in scene.GetRootGameObjects().Where(g => g.name == RootName)) Object.DestroyImmediate(g);
            var b = Bake(); File.WriteAllBytes(MapPath, CapeWalkMap.Write(P.Yaw, P.S, X0, Y0, Cell, NX, NY, b.dist, b.height)); AssetDatabase.ImportAsset(MapPath);
            var root = new GameObject(RootName).transform; var person = new GameObject(PersonName).transform; person.SetParent(root, false);
            var mat = AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/{MaterialName}.mat"); var pb = person.gameObject.AddComponent<PersonBillboard>(); pb.material = mat; pb.cells = 40; pb.cellSize = 0.5f;
            var w = person.gameObject.AddComponent<CapeWalker>(); pb.cellIndex = new Vector4(0, 1, 2, 3) * w.frames + Vector4.one * w.idleFrame; w.map = AssetDatabase.LoadAssetAtPath<TextAsset>(MapPath); w.board = pb; w.start = Start; w.startHeading = 0; w.radius = Radius; w.person = P.Human; person.localScale = Vector3.one * P.Human;
            foreach (Transform t in GameObject.Find("人物").transform) { t.localScale = Vector3.one * P.Human; PrefabUtility.RecordPrefabInstancePropertyModifications(t); } // 立っている人も、同じ大きさに（足もとが原点なので、地面に付いたまま）
            person.SetPositionAndRotation(P.W(Start, b.height[Index(Start)]), Quaternion.Euler(0, P.Yaw, 0)); var rig = Object.FindFirstObjectByType<CameraRig>(); w.cam = rig.TargetCamera != null ? rig.TargetCamera : rig.GetComponentInChildren<Camera>();
            w.quiet = new Behaviour[] { rig, Object.FindFirstObjectByType<LookTest.NewTownViews>(), Object.FindFirstObjectByType<DepthOfFieldFocusFollow>(), Object.FindFirstObjectByType<Air.AirSwitcher>(), Object.FindFirstObjectByType<BoardGpu.BoardGpuSwitch>() }.Where(q => q != null).ToArray();
            // 人物の光（P3）の材質を、シーンの表に足す（今いる人と同じ扱い。ビルドでも抜けないように）
            var plm = Object.FindFirstObjectByType<PersonLightingMode>(); var p3 = AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/{MaterialName}{PersonLightingSetup.Suffix}.mat"); if (plm != null && p3 != null && !plm.p3From.Contains(mat)) { plm.p3From = plm.p3From.Append(mat).ToArray(); plm.p3To = plm.p3To.Append(p3).ToArray(); plm.Apply(); EditorUtility.SetDirty(plm); }
            w.solid = Under("崖").Concat(Under(CapeBuilder.WalkRoot)).Concat(CapeHouses.Here ? CapeHouses.Lots.SelectMany(l => GameObject.Find("建物/" + CapeHouses.ObjectName(l)).GetComponentsInChildren<MeshFilter>()) : Enumerable.Empty<MeshFilter>()).ToArray(); /* 段2 その2：家・倉庫・低い建物の中にも、カメラが入らないように */ w.tall = Under("建物"); w.levels = new[] { P.Quay, P.Mid, P.Up };
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            return $"{b.log}\n止める物：{string.Join("、", w.quiet.Select(q => q.GetType().Name))}\n歩ける所の表 {new FileInfo(MapPath).Length / 1024f:F0}KB。カメラが中に入らないようにする形 {w.solid.Length}個（三角形 {w.solid.Sum(m => m.sharedMesh.triangles.Length / 3)}）\n";
        }

        // ================= 確かめ =================
        /// <summary>でたらめに歩かせる（シーンは変えない）：walkers 人 × steps 歩。歩けない所へ出た数、高さが急に変わった数、行けないはずの所へ出た数。</summary>
        public static string Fuzz(int walkers = 60, int steps = 6000)
        {
            var b = Bake(); var m = new CapeWalkMap(File.ReadAllBytes(MapPath)); var rng = new System.Random(1); var spots = Enumerable.Range(0, b.reach.Length).Where(i => b.reach[i]).ToArray(); int near = 0, jump = 0, lost = 0; float most = 0, least = 9; var seen = new bool[b.reach.Length]; var why = new List<string>();
            for (int k = 0; k < walkers; k++)
            {
                var q = At(spots[rng.Next(spots.Length)]); float a = (float)rng.NextDouble() * 6.283f, hz = m.Height(q); for (int s = 0; s < steps; s++)
                {
                    if (rng.Next(60) == 0) a = (float)rng.NextDouble() * 6.283f; float len = 2.8f * P.Human / (rng.Next(4) == 0 ? 12f : 60f); var p = m.Move(q, new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * len, Body); float h = m.Height(p), dh = Mathf.Abs(h - hz), go = (p - q).magnitude * P.Person; int i = Index(p); least = Mathf.Min(least, m.Dist(p));
                    if (m.Dist(p) < Body - 0.02f) near++; if (dh > go * 0.95f + 1.5f) { jump++; if (why.Count < 8) why.Add($"高さ {hz:F1}→{h:F1}（進み {go:F1}ドット）{p.ToString("F2")}"); } most = Mathf.Max(most, dh); bool ok = false; for (int dy = -2; dy <= 2; dy++) for (int dx = -2; dx <= 2; dx++) ok |= b.reach[i + dy * NX + dx]; if (!ok) { lost++; if (why.Count < 8) why.Add("行けないはずの所 " + p.ToString("F2")); } seen[i] = true; q = p; hz = h;
                }
            }
            return b.log + $"でたらめに歩かせた：{walkers}人×{steps}歩、歩いたます {seen.Count(v => v)}／{spots.Length}。物に近すぎる {near}、行けないはずの所 {lost}、高さが急に変わった {jump}（1歩の最大 {most:F1}ドット）、物までの距離の最小 {least:F3}（人の半径 {Body:F2}）\n" + string.Join("\n", why);
        }

        /// <summary>歩いた跡（割り付けの場所と、足もとの高さ〔ドット〕）を、表を使わずに、シーンの形そのもので調べる：面から外れた点（高さの差が 6ドットより大きい）、めり込んだ点（人の中心から 0.13 の円の中の、足もとから 8〜top ドットに、崖・柵・建物の面がある）。top の 50 は、人の背丈が 1P のときの値。今の人（38ドット）で、屋根の下を通るときは、40 にする。</summary>
        public static string CheckPath(IList<Vector3> path, float top = 50f)
        {
            var surf = Bake().surf; const float R = 0.13f; const int G = 4; var grid = new Dictionary<(int, int), List<Vector3>>(); foreach (var mf in Under("崖").Concat(Under("柵")).Concat(Under("建物")).Concat(CapeHarbor.Here ? Under(CapeHarbor.Root) : new MeshFilter[0])) foreach (var t in Tris(mf)) Points(t.a, t.b, t.c, 0.05f, p => { var q = Q(p); var k = (Mathf.FloorToInt(q.x * G), Mathf.FloorToInt(q.y * G)); if (!grid.TryGetValue(k, out var l)) grid[k] = l = new List<Vector3>(); l.Add(new Vector3(q.x, q.y, p.y / P.D)); });
            int off = 0, inside = 0; float worst = 0; var why = new List<string>(); foreach (var p in path)
            {
                float s = surf[Index(new Vector2(p.x, p.y))], d = Mathf.Abs(s - p.z); worst = Mathf.Max(worst, d); if (d > 6f) { off++; if (why.Count < 8) why.Add($"面から外れた ({p.x:F2}, {p.y:F2}) 面 {s:F1}・足もと {p.z:F1}"); }
                bool hit = false; for (int dy = -1; dy <= 1 && !hit; dy++) for (int dx = -1; dx <= 1 && !hit; dx++) if (grid.TryGetValue((Mathf.FloorToInt(p.x * G) + dx, Mathf.FloorToInt(p.y * G) + dy), out var l)) hit = l.Any(v => v.z > p.z + 8f && v.z < p.z + top && (v.x - p.x) * (v.x - p.x) + (v.y - p.y) * (v.y - p.y) < R * R); if (hit) { inside++; if (why.Count < 8) why.Add($"めり込んだ ({p.x:F2}, {p.y:F2})"); }
            }
            return $"調べた点 {path.Count}、面から外れた点 {off}（差の最大 {worst:F1}ドット。階段の坂は、段との差が 4ドットまである）、めり込んだ点 {inside}\n" + string.Join("\n", why);
        }

        /// <summary>自動の歩きの道順（割り付けの場所）：岸壁の始まり → 下の階段 → 踊り場 → 中の段 → 上の階段 → 上の段の道 → 灯台の前。beach＝true は、始まり → 砂浜への階段 → 砂浜。</summary>
        public static List<Vector2> Route(bool beach)
        {
            if (beach) return new List<Vector2> { Start, P.BeachStep(0, -24), P.BeachStep(0, 40), new Vector2(-3.2f, -6.0f), new Vector2(-4.6f, -5.6f) };
            float xe = (NLow - 1) * P.Tread + 4f, xt = NHigh * P.Tread; return new List<Vector2> { Start, P.Low(-22, 30), P.Low(100, 30), P.Low(xe + 34, 34), P.Low(xe + 34, 104), new Vector2(4.0f, 0.75f), new Vector2(2.2f, 1.9f), new Vector2(2.35f, 3.1f), P.High(-24, 30), P.High(110, 30), P.High(xt + 18, 30), new Vector2(-3.9f, 4.85f), new Vector2(-5.4f, 4.3f), new Vector2(-6.2f, 2.6f), new Vector2(-7.0f, 0.9f), new Vector2(-7.7f, -0.4f), new Vector2(-8.85f, -1.2f) };
        }
    }

    /// <summary>岬のシーンを再生したら、光（試し1 の値。Phase4Look）を自動で入れる。メニューを押さなくても、報告の画像と同じ見た目で歩けるように。ほかのシーンには、何もしない。</summary>
    [InitializeOnLoad]
    static class CapeWalkPlay
    {
        static CapeWalkPlay() { EditorApplication.playModeStateChanged += s => { if (s == PlayModeStateChange.EnteredPlayMode && Mine(EditorSceneManager.GetActiveScene().path)) EditorApplication.update += Wait; else if (s == PlayModeStateChange.ExitingPlayMode) EditorApplication.update -= Wait; }; }
        /// <summary>岬のシーンと、その写しの、試し8・割り付け（T9）のシーン。</summary>
        static bool Mine(string path) => path == CapeBuilder.ScenePath || path.EndsWith("/Cape_T8_Scale.unity") || path.EndsWith("/Cape_T9_Layout.unity");
        static void Wait() { if (!Application.isPlaying) { EditorApplication.update -= Wait; return; } if (Time.frameCount < 3) return; EditorApplication.update -= Wait; Debug.Log("[PixelCity] 岬のシーン：" + CapeLight.Begin()); /* 段1 その4a：シーンに保存してある方の光（日没直後か、16:30） */ }
    }
}
