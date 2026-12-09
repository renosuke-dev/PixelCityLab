using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using PixelCity.Air;
using PixelCity.Behavior;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-10 塊B（指示：車の作り直しと空気感の標準入れ）：本人が選んだ、かすみ F1・足元の小物 S2・色調整 T3 を、標準の静止の街（StandardTown）に入れる。
    /// 街の暮らし（TownLife）は、静止の街の複製から作る（StandardTownC3.BuildLife）ので、同じ物が入る。空中の粒は P0（作らない）、地面の足し物は今のまま（作らない）。
    /// - 静止の街を作る手順（NewTownC3.Build、標準のとき）の最後でも呼ぶ。
    /// - 足元の小物は、試験用のシーン（AirGround_Town）と同じ置き方（AirPropsPlace.Plan）に、街の暮らしの決まりを足す：
    ///   住民の歩く道（街の定義の歩く網の線）、建物の入口（扉と、扉から歩く網への線）、止めた車（静止の街の「車」）と重ならない（重なる物は置かない）。
    /// - 再生中のキー：3 かすみ（F0 → F1 → F2）、6 足元の小物（今 → S1 → S2）、7 色調整（T0〜T3）、8 全部 ⇔ 切る。始めは F1・S2・T3。
    /// </summary>
    public static class AirStandard
    {
        public const string Root = "空気感（標準。2026-12-10）";
        public const string CheckPath = "Assets/PixelCity/Settings/StandardAir_PropsCheck.csv";
        public static readonly int[] Start = { 1, 0, 0, 2, 3 }; // かすみ F1・粒 P0・地面 今・小物 S2・色調整 T3

        // かすみの色（2026-12-09 塊A で測った、その時刻の地平の空の色。画面効果の前、sRGB）
        static readonly Color Morning = new Color(0.834f, 0.923f, 0.909f), Day = new Color(0.877f, 0.996f, 1.055f), Evening = new Color(0.745f, 0.829f, 0.826f), Night = new Color(0.882f, 1.002f, 1.061f);

        [MenuItem("PixelCity/空気感（標準）/標準の静止の街に入れ直す（2026-12-10 塊B。F1・S2・T3）")]
        public static void Menu() => Debug.Log("[PixelCity] " + ApplyToStandard());

        [MenuItem("PixelCity/空気感（標準）/標準の静止の街に入れ直してから、街の暮らしを作り直す（2026-12-10 塊B）")]
        public static void MenuWithLife() { Debug.Log("[PixelCity] " + ApplyToStandard()); Debug.Log("[PixelCity] " + StandardTownC3.BuildLife()); }

        public static string ApplyToStandard()
        {
            var scene = EditorSceneManager.OpenScene(StandardTownC3.ScenePath, OpenSceneMode.Single);
            var r = Apply(scene);
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
            return r + "\n保存：" + StandardTownC3.ScenePath;
        }

        /// <summary>開いている静止の街に、空気感の標準を入れる（前に入れた物は消して作り直す）。保存は呼ぶ側。</summary>
        public static string Apply(UnityEngine.SceneManagement.Scene scene)
        {
            var log = new List<string>();
            foreach (var old in scene.GetRootGameObjects().Where(g => g.name == Root).ToList()) Object.DestroyImmediate(old);
            var root = new GameObject(Root); UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, scene);
            var sw = root.AddComponent<AirSwitcher>();
            // ---- かすみ F1 ----
            var fgo = new GameObject("かすみ（F1）"); fgo.transform.SetParent(root.transform, false);
            var fog = fgo.AddComponent<AirFog>(); fog.f1 = new Vector2(10f, 160f); fog.f2 = new Vector2(4f, 80f);
            fog.morning = Morning; fog.day = Day; fog.evening = Evening; fog.night = Night; fog.level = AirFog.Level.F1;
            sw.fog = fog;
            // ---- 足元の小物 S1・S2 ----
            log.Add(BuildProps(root.transform, sw));
            // ---- 色調整 T3 ----
            var tgo = new GameObject("色調整（T3）"); tgo.transform.SetParent(root.transform, false);
            var tone = tgo.AddComponent<AirTone>(); tone.level = AirTone.Level.T3; sw.tone = tone;
            // ---- 俯瞰では足元の小物を描かない（2026-12-09 の「減らした版」）----
            var cull = root.AddComponent<AirPropsOverviewCull>(); cull.switcher = sw; cull.enabled = true;
            sw.SetAll(Start[0], Start[1], Start[2], Start[3], Start[4]);
            EditorUtility.SetDirty(sw); EditorUtility.SetDirty(fog); EditorUtility.SetDirty(tone); EditorUtility.SetDirty(cull);
            log.Add($"始めの状態：かすみ F{Start[0]}・粒 P{Start[1]}（作らない）・地面 今（作らない）・足元の小物 S{Start[3]}・色調整 T{Start[4]}（俯瞰では足元の小物を描かない）");
            return "空気感の標準：" + string.Join("／", log);
        }

        // ---------------- 足元の小物 ----------------
        public struct Obb { public Vector2 c, ax, half; }

        static bool InObb(Obb o, Vector2 p, float pad)
        {
            var d = p - o.c; var az = new Vector2(-o.ax.y, o.ax.x);
            return Mathf.Abs(Vector2.Dot(d, o.ax)) <= o.half.x + pad && Mathf.Abs(Vector2.Dot(d, az)) <= o.half.y + pad;
        }

        /// <summary>線分が、向きのある長方形（まわりに pad）にかかるか（0.03 おきに調べる）。</summary>
        static bool SegHits(Obb o, Vector2 a, Vector2 b, float pad)
        {
            float len = (b - a).magnitude; int n = Mathf.Max(1, Mathf.CeilToInt(len / 0.03f));
            for (int i = 0; i <= n; i++) if (InObb(o, Vector2.Lerp(a, b, i / (float)n), pad)) return true;
            return false;
        }

        /// <summary>小物の向きの長方形（形の大きさ）。</summary>
        static Obb PropObb(AirPropsPlace.Placed p)
        {
            var he = AirPropsPlace.HalfExtents(p.prefab); float yr = p.yaw * Mathf.Deg2Rad;
            return new Obb { c = new Vector2(p.pos.x, p.pos.z), ax = new Vector2(Mathf.Cos(yr), -Mathf.Sin(yr)), half = new Vector2(he.x, he.z) };
        }

        /// <summary>止めた車（静止の街の「車」の下の、車の Prefab）の向きの長方形。</summary>
        static List<Obb> ParkedCars(UnityEngine.SceneManagement.Scene scene)
        {
            var res = new List<Obb>();
            var root = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "車"); if (root == null) return res;
            foreach (Transform t in root.transform)
            {
                var mf = t.GetComponent<MeshFilter>(); if (mf == null || mf.sharedMesh == null) continue;
                var b = mf.sharedMesh.bounds; var c = t.TransformPoint(b.center); var ax = t.right;
                res.Add(new Obb { c = new Vector2(c.x, c.z), ax = new Vector2(ax.x, ax.z).normalized, half = new Vector2(b.extents.x * t.lossyScale.x, b.extents.z * t.lossyScale.z) });
            }
            return res;
        }

        static bool ObbOverlap(Obb a, Obb b, float pad) => AirPropsPlace.ObbOverlap(a.c, a.ax, a.half, b.c, b.ax, b.half, pad);

        /// <summary>住民の歩く網の線、建物の入口（扉の点のまわり 0.45 と、扉から歩く網への線）、止めた車。重なる物の理由（なければ null）。</summary>
        static string Conflict(Obb o, TownSpec spec, List<Obb> cars)
        {
            const float walkPad = 0.08f; // 住民の板の半分の幅（約 0.3m）
            foreach (var e in spec.WalkEdges)
            {
                var a = spec.WalkNodes[e.a]; var b = spec.WalkNodes[e.b];
                if (SegHits(o, new Vector2((float)a.X, (float)a.Z), new Vector2((float)b.X, (float)b.Z), walkPad)) return "walk";
            }
            for (int i = 0; i < spec.Places.Count; i++)
            {
                var d = spec.Places[i].Door; var dp = new Vector2((float)d.X, (float)d.Z);
                if (InObb(o, dp, 0.45f)) return "door";
                if (spec.PlaceNodes.TryGetValue(i, out int wn)) { var w = spec.WalkNodes[wn]; if (SegHits(o, dp, new Vector2((float)w.X, (float)w.Z), walkPad)) return "door"; }
            }
            foreach (var c in cars) if (ObbOverlap(o, c, 0.05f)) return "car";
            return null;
        }

        static string BuildProps(Transform root, AirSwitcher sw)
        {
            var scene = root.gameObject.scene;
            var B2 = TownShapeBuilder.PrepareForLife(new TownShapeT2c());
            var allPts = B2.polys.SelectMany(p => p.p).ToList();
            var area = Rect.MinMaxRect(allPts.Min(p => p.x) - 8f, allPts.Min(p => p.y) - 8f, allPts.Max(p => p.x) + 8f, allPts.Max(p => p.y) + 8f);
            var map = AirGroundDecor.Classify(area, out _);
            var list = AirPropsPlace.Plan(map, AirPropsBuild.PropSeed, root, out string note, out _);
            var spec = TownSpec.Parse(File.ReadAllText(StandardTownC3.SpecPath));
            var cars = ParkedCars(scene);
            var kept = new List<AirPropsPlace.Placed>(); var removed = new Dictionary<string, int>();
            foreach (var p in list)
            {
                var why = Conflict(PropObb(p), spec, cars);
                if (why == null) kept.Add(p); else { removed.TryGetValue(why, out int n); removed[why] = n + 1; }
            }
            var levels = AirPropsPlace.BuildLevels(root, kept);
            string v = Verify(map, root, levels[1], kept, spec, cars);
            foreach (var l in levels) l.SetActive(false);
            sw.props = levels; sw.propLevel = 0;
            var byKind = kept.GroupBy(p => p.kind).OrderByDescending(g => g.Count()).Select(g => $"{g.Key} {g.Count()}");
            return $"足元の小物：置き方の候補 {list.Count}（{note}）、街の暮らしの決まりで外した物 {removed.Values.Sum()}（歩く道 {removed.GetValueOrDefault("walk")}・入口 {removed.GetValueOrDefault("door")}・止めた車 {removed.GetValueOrDefault("car")}）→ S1 {kept.Count(p => p.level == 1)}・S2 {kept.Count}（{string.Join("、", byKind)}）／{v}";
        }

        /// <summary>置いた後の点検（S2 の全部）：試験用のシーンと同じ点検（ほかの物・扉の前・人が通る幅・小物どうし）に、歩く道・入口・止めた車を足す。CSV に書く（テストが読む）。</summary>
        static string Verify(AirGroundDecor.ClassMap m, Transform airRoot, GameObject s2, List<AirPropsPlace.Placed> list, TownSpec spec, List<Obb> cars)
        {
            var props = s2.GetComponentsInChildren<Transform>().Where(t => t.parent == s2.transform).ToList();
            using var obstacles = new AirPropsPlace.ObstacleSet(airRoot);
            var sb = new StringBuilder(); sb.AppendLine("kind,building,side,x,z,obstacle,door,walkway,overlapProps,walk,entrance,car");
            int ob = 0, dr = 0, wk = 0, ov = 0, wl = 0, en = 0, ca = 0;
            for (int i = 0; i < props.Count && i < list.Count; i++)
            {
                var p = list[i]; var t = props[i];
                Vector2 C(Transform x) => new Vector2(x.position.x, x.position.z); Vector2 A(Transform x) => new Vector2(x.right.x, x.right.z).normalized;
                Vector2 Hf(int k) { var e = AirPropsPlace.HalfExtents(list[k].prefab); return new Vector2(e.x, e.z) - Vector2.one * 0.002f; }
                bool o = obstacles.Hits(C(t), A(t), Hf(i), p.pos.y, AirPropsPlace.HalfExtents(p.prefab).y, 0f, out _);
                bool ovp = false; for (int j = 0; j < props.Count && j < list.Count; j++) if (j != i && AirPropsPlace.ObbOverlap(C(t), A(t), Hf(i), C(props[j]), A(props[j]), Hf(j), 0f)) ovp = true;
                bool d = p.doorDist < 0.45f;
                var fwd = t.rotation * Vector3.back; var outer = p.pos + fwd * (p.size.y * 0.5f); bool w = false;
                for (float s = 0.05f; s <= 0.3f; s += 0.05f) { var q = outer + fwd * s; var c = m.At(q.x, q.z); if (c == AirGroundDecor.Cls.Road || c == AirGroundDecor.Cls.Curb || c == AirGroundDecor.Cls.Paint) w = true; }
                var why = Conflict(new Obb { c = C(t), ax = A(t), half = Hf(i) }, spec, cars);
                bool wlk = why == "walk", ent = why == "door", car = why == "car";
                if (o) ob++; if (d) dr++; if (w) wk++; if (ovp) ov++; if (wlk) wl++; if (ent) en++; if (car) ca++;
                sb.AppendLine($"{p.kind},{p.building},{(p.front ? "表" : "横・裏")},{p.pos.x:F3},{p.pos.z:F3},{(o ? 1 : 0)},{(d ? 1 : 0)},{(w ? 1 : 0)},{(ovp ? 1 : 0)},{(wlk ? 1 : 0)},{(ent ? 1 : 0)},{(car ? 1 : 0)}");
            }
            File.WriteAllText(CheckPath, sb.ToString(), new UTF8Encoding(false)); AssetDatabase.ImportAsset(CheckPath);
            return $"点検（S2 の {props.Count}）：ほかの物と重なる {ob}、扉の前 {dr}、人が通る幅にかかる {wk}、小物どうしで重なる {ov}、住民の歩く道 {wl}、入口 {en}、止めた車 {ca}";
        }
    }
}
