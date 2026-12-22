using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-18 建物の作りの仕組み：建物1棟の定義。新しい建物は、これを1つ書いて BuildingKit.Build に渡す（例：DecidedBuildings の3棟）。
    /// 数字は rules（決まりの組）と shell（寸法と窓の位置）、絵は mats と frames、屋根は roof（RoofKit の Flat か Gable。違う屋根なら、自分の処理）。
    /// </summary>
    public sealed class BuildingDef
    {
        public string name, label;
        public BuildingRules rules;
        public BuildingShell shell;
        /// <summary>材質。番号は WallKit の定数。使わない所は空でよい（面のない材質は、保存の前に外す）。</summary>
        public readonly Material[] mats = new Material[WallKit.Subs];
        /// <summary>角の柱（板）と帯を、縁材と違う色にするときだけ、WallKit.Corner・WallKit.Belt にする。</summary>
        public int cornerSub = WallKit.Trim, beltSub = WallKit.Trim;
        public Action<PixelMeshBuilder> roof;
        /// <summary>前へ出す窓の枠（W4）：窓の種類、枠の位置の表、枠の絵。</summary>
        public readonly List<(CafeOpeningKind kind, WindowKit.Pattern pattern, Material mat)> frames = new List<(CafeOpeningKind, WindowKit.Pattern, Material)>();
        /// <summary>2026-12-18 モダンな家：窓の種類（BuildingShell.Opening.style の番号の順）。大きさの違う窓を、何種類でも持てる。</summary>
        public readonly List<WindowKit.Style> styles = new List<WindowKit.Style>();
        /// <summary>自動の置き場所で、使わない部品の名前。adjust：自動で選んだ一覧を、人が直す処理。</summary>
        public readonly HashSet<string> skip = new HashSet<string>();
        public Action<List<BuildingParts.Place>> adjust;
        /// <summary>扉の枠の材質（rules.doorFrameW が 0 なら使わない）。</summary>
        public Material doorFrame;
        /// <summary>付ける物（屋上の客席など）を、Prefab の根に置く処理。</summary>
        public Action<GameObject> attach;
        /// <summary>小物（雨だれ・花台・看板の腕・灯りなど）を足す処理。縁の線と部品の前に呼ぶ。</summary>
        public Action small;
        /// <summary>道に面した面と、勝手口（なければ台所）の面。部品の置き場所を自動で選ぶときに使う。service が空なら、道でない面から選ぶ。</summary>
        public WallSide[] streets = { WallSide.Front };
        public WallSide? service;
        /// <summary>部品の置き場所を、人が決めた物。空なら、自動で選ぶ（PartsAuto）。</summary>
        public List<BuildingParts.Place> places;
        /// <summary>使い終わったら消す物（写しの設定値）。</summary>
        public readonly List<Object> temp = new List<Object>();
        public void Dispose() { foreach (var t in temp) if (t != null) Object.DestroyImmediate(t); temp.Clear(); }
    }

    /// <summary>2026-12-18 建物の作りの仕組み：定義（BuildingDef）から、建物の Prefab を作る。どの建物も、この1つの流れで作る。</summary>
    public static class BuildingKit
    {
        public static string MeshPath(string name, string part) => $"{Sample4Shop.Folder}/{name}{part}_Mesh.asset";
        public static string PrefabPath(string name) => $"{PixelAssetUtil.PrefabFolder}/{name}.prefab";

        /// <summary>本体の形（壁＋屋根まわり）と、使う材質。</summary>
        static (PixelMeshBuilder b, Material[] used) Body(BuildingDef d)
        {
            if (d.rules.frameFront > d.rules.brightEdge) Debug.LogWarning($"[PixelCity] {d.name}：窓の枠の前の面が、壁から {d.rules.frameFront} 奥（決まりは {d.rules.brightEdge} 以内。奥だと画面の陰影の効果で黒くなる）");
            var b = new PixelMeshBuilder(WallKit.Subs);
            for (int i = 0; i < d.styles.Count; i++) d.mats[WallKit.Glass + i] = d.styles[i].glass;
            for (int i = 0; i < WallKit.Subs; i++) if (d.mats[i] != null && !WallKit.IsPicture(i)) b.SetUvScale(i, PixelAssetUtil.UvScaleFor(d.mats[i]));
            WallKit.Build(d.shell, b, d.cornerSub, d.beltSub); d.roof?.Invoke(b);
            var used = b.KeepUsed(d.mats);
            if (used.Any(m => m == null)) throw new InvalidOperationException($"{d.name}：材質が入っていない面がある（BuildingDef.mats）");
            return (b, used);
        }

        /// <summary>本体の形だけを作る（保存しない。点検とテスト用。使ったら消す）。</summary>
        public static (Mesh mesh, Material[] mats) BodyOnly(BuildingDef d)
        {
            var (b, used) = Body(d); var m = new Mesh { hideFlags = HideFlags.DontSave }; b.WriteTo(m); return (m, used);
        }

        /// <summary>
        /// 1棟を作る：本体 → 窓の枠 → 扉の枠 → 小物 → 縁の線（部分的）→ 部品（取り付けと点検）。同じ名前の Prefab があれば、中身を入れ替える。
        /// 部品は、今ある Prefab を使い回す。無い形（雨水の高さ、軒どいの長さが違う物）だけ、新しく作る。
        /// </summary>
        public static string Build(BuildingDef d)
        {
            var t = System.Diagnostics.Stopwatch.StartNew(); string name = d.name, prefab = PrefabPath(name);
            try
            {
                // 前の形のメッシュは消してから作る（読み込み済みのメッシュに上書きすると、描画に古い形が残ることがある）
                foreach (var p in new[] { MeshPath(name, ""), MeshPath(name, "_DoorFrame"), MeshPath(name, "_Small"), MeshPath(name, "_Lights"), $"{Sample4Shop.Folder}/{name}_Edges.asset", $"{CornerC3.MeshFolder}/{name}_Parts_Mesh.asset" })
                    if (AssetDatabase.LoadAssetAtPath<Object>(p) != null) AssetDatabase.DeleteAsset(p);
                var (b, used) = Body(d);
                PixelAssetUtil.SavePrefab(prefab, PixelAssetUtil.SaveMesh(b, MeshPath(name, "")), used, root => d.attach?.Invoke(root));
                int frames = 0;
                if (d.frames.Count + d.styles.Count > 0)
                {
                    var fb = new PixelMeshBuilder(d.frames.Count + d.styles.Count); WallKit.WindowFrames(d.shell, d.frames.Select(f => (f.kind, f.pattern)).ToList(), fb); WallKit.StyleFrames(d.shell, d.styles, d.frames.Count, fb);
                    frames = WindowKit.SaveFrames(fb, d.frames.Select(f => f.mat).Concat(d.styles.Select(f => f.frame)).ToArray(), name);
                }
                if (d.rules.doorFrameW > 0f && d.doorFrame != null)
                {
                    var db = new PixelMeshBuilder(1);
                    if (WallKit.DoorFrames(d.shell, db) > 0) WindowKit.SetChild(prefab, "扉の枠", PixelAssetUtil.SaveMesh(db, MeshPath(name, "_DoorFrame")), new[] { d.doorFrame });
                }
                d.small?.Invoke();
                string edges = Sample4Shop.PartialEdges(name);
                var autoLog = new List<string>(); bool auto = d.places == null;
                var places = auto ? PartsAuto.Places(d.shell, d.streets, d.service, autoLog, d.skip) : d.places;
                if (auto) d.adjust?.Invoke(places);
                string attach = BuildingParts.Attach(new BuildingParts.PMats { c3 = CornerC3.Materials() }, d.shell, prefab, places, out _, true);
                AssetDatabase.SaveAssets();
                if (BuildingMerge.Exists(name)) autoLog.Add("まとめた版も作り直した：" + BuildingMerge.Build(name)); // 2026-12-23：街へ広げる その2
                return $"{Count(name)}\n{name}：{edges}、窓の枠 {frames}、{attach}（置き場所は{(auto ? "自動" : "人が決めた物")}）、{t.Elapsed.TotalSeconds:F1}秒" + string.Concat(autoLog.Select(l => "\n  " + l));
            }
            finally { d.Dispose(); }
        }

        /// <summary>Prefab の三角形の数（内訳つき）。</summary>
        public static string Count(string name)
        {
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath(name));
            int C(string prefix) => go.transform.Cast<Transform>().Where(c => c.name.StartsWith(prefix)).Sum(c => Sample4Shop.Triangles(c.gameObject));
            var parts = new[] { "部品_", "付属_", "小物", "ひさしの下の灯り", "雨どい", "縁の線", "窓の枠", "扉の枠" }.Select(k => (k, n: C(k))).Where(x => x.n > 0).Select(x => $"{x.k.TrimEnd('_')} {x.n}");
            return $"{name}：三角形 {Sample4Shop.Triangles(go)}（うち {string.Join("、", parts)}）";
        }
    }
}
