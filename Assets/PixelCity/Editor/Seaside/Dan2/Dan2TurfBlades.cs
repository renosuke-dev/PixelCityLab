using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using PixelCity.Behavior;
using PixelCity.LookTest;
using G = PixelCity.EditorTools.LookTestShaderGraphs;
using Object = UnityEngine.Object;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-20（指示：Phase 2 陸上競技場 その5b 芝に、風で揺れる草の板）：競技場の芝の長方形の上に、低い草の板（試し）を置く。
    /// - 板：町の草の板と同じ向け方（縦の軸のまわりにだけカメラを向く・根元が下端）。絵は sea2_turfblade5b（Pipeline/stadium5b/blades5b.py。1m＝64ドット。芝の段の 5色だけ）。
    ///   低い板 16×7 ドット（幅 0.25m・高さ 0.109m）／やや高い板 16×12 ドット（幅 0.25m・高さ 0.1875m）。それぞれ 4つの形、左右の反転。
    /// - 色：シェーダー SG_PixelTurfBlade（Shaders/PixelTurfBlade.hlsl）が、板の根元の位置で、芝のシェーダー SG_PixelTurf と同じ式（刈り目の見え方・色のむら・色の倍率の絵）を計算して掛ける。
    /// - 揺れ：SG_PixelWindLit と同じ式（頂点で。根元は動かない）。風の向きと速さは、町の草と同じ（PixelWind）。
    /// - 並び：PixelCity.TurfBlades（実行時に、決まった種から作る。シーンにメッシュを保存しない）。芝の長方形の中だけ。物の足もと（＋0.25m）・人物と目線のまわり 1m には置かない。
    /// - 2026-12-20（その6 A）：低い板と、やや高い板を混ぜた 1つの版（同じ種の束を 2つに分ける。合わせた数は、その5b の 1つの版と同じ）。キー ^ の切り替えは、なくした。見る位置：芝の上の人物の目線（F9 → N）。
    /// メニュー「PixelCity > 海辺の町（段2） > 芝の草の板（その5b。今の SeasideTown に）」。2回目は、同じ名前の物を作り直す。
    /// </summary>
    public static class Dan2TurfBlades
    {
        const float U = 0.25f;
        public const string ShaderPath = "Assets/PixelCity/Shaders/SG_PixelTurfBlade.shadergraph", Hlsl = "Assets/PixelCity/Shaders/PixelTurfBlade.hlsl";
        public const string Tex = "sea2_turfblade5b";
        public const string RootName = "芝の草の板（競技場その5b。2026-12-20）", LowName = "芝の草の板（低い。約 0.10m）", TallName = "芝の草の板（やや高い。約 0.18m）", KeyName = "芝の草の板の版（その5b。キー ^）";
        public const string ViewName = "（N）競技場：芝の上の人物の目線（走路のほうを見る。その5b）";

        // 板の絵（ドット。1m＝64ドット）
        public const int CellW = 16, LowH = 7, TallH = 12, LowRow = 0, TallRow = 16, SheetW = 64, SheetH = 32, Variants = 4;
        public const float DotsPerM = 64f;
        /// <summary>★揺れ（SG_PixelWindLit の値）：先の端の揺れの大きさ（ドット。1マス 256ドット＝1m 64ドット）。細かい揺れの速さは、町の草と同じ 0.5。</summary>
        public const float AmpLow = 1.5f, AmpTall = 2.5f, WindDotsPerUnit = 256f, Flutter = 0.5f;
        /// <summary>★遠くでは描かない：1m が FullPpm 画素以上なら元の大きさ、ZeroPpm 画素以下なら描かない（間は、板ごとの順位で、順に小さくして消す）。
        /// 1回目 48・24（席から見ると、手前の 18〜36m だけに出た）→ 32・16（視野 45°の席から 27〜54m、視野 30°で 42〜84m。斜め上〔約 120m〕では描かない）。</summary>
        public const float FullPpm = 32f, ZeroPpm = 16f;
        /// <summary>★板の中の段の明暗：1m が TexFullPpm 画素以上ならそのまま、TexFlatPpm 画素以下なら芝の絵の平均の色（板の絵のドット 1つが 1.5画素 → 0.75画素）。
        /// 1回目（なし）は、席から、板の明るい葉の先が、平均の色の芝の上に明るい点のように散って見えた。</summary>
        public const float TexFullPpm = 96f, TexFlatPpm = 48f;
        /// <summary>★数：束の割合。測って「ふつう」を選ぶ（Normal）。</summary>
        public static readonly (string name, float density)[] Levels = { ("少ない", 0.25f), ("ふつう", 0.5f), ("多い", 1f) };
        public static int Normal = 1;
        public const int Seed = 20261220;
        /// <summary>★混ぜ方（その6 A。本人の決定 12-20「短い板と、やや高い板を、混ぜる。数は、今と同じ」）：同じ種の束を、やや高い板の側（目安 TallShare）と、低い板の側に分ける。
        /// 分ける値＝かたまりの模様（東西 3m・南北 7m。芝のかたまりと同じ大きさ・別の種）×MixPatternWeight＋束ごとの乱数×残り。かたまりごとに、どちらかへ寄る。</summary>
        public const float TallShare = 0.5f, MixPatternWeight = 0.6f;
        public static readonly Vector2 MixScaleM = new Vector2(3f, 7f);
        /// <summary>★避ける所：物の足もとのまわり 0.25m、人物（出る位置）と、目線の位置のまわり 1m。芝の縁から、板の幅の半分＋2.5cm。</summary>
        public const float PropMarginM = 0.25f, PersonRM = 1.0f, EyeRM = 1.0f;
        public static float Margin => (CellW * 0.5f / DotsPerM + 0.025f) * U;
        public static float RootY => Dan2Ground5.YDrain;
        public static Rect TurfRect => Rect.MinMaxRect(Dan2Stadium.TurfWestX, Dan2Stadium.C.y - Dan2Ground5.RInf, Dan2Stadium.TurfEastX, Dan2Stadium.C.y + Dan2Ground5.RInf);
        /// <summary>★芝の上の人物の目線：芝の南の縁から 12m 北、中心の線から 8m 東に立ち、南南東（フィニッシュのある直線とスタンド）を見る。目の高さ 1.5m。</summary>
        public static Vector3 Eye => new Vector3(Dan2Stadium.C.x + 2.0f, RootY + 1.5f * U, Dan2Stadium.C.y - Dan2Ground5.RInf + 3.0f);
        public const float EyeYaw = 150f, EyePitch = 6f, EyeFov = 40f;

        static string TexPath => $"{PixelAssetUtil.TextureFolder}/{Dan2Buildings.TexSub}/{Tex}.png";

        // ================= シェーダー =================
        [MenuItem("PixelCity/海辺の町（段2）/芝の草の板のシェーダーを作る（その5b。SG_PixelTurfBlade）")]
        static void MenuShader() => Debug.Log("[PixelCity] " + BuildShader());

        public static string BuildShader()
        {
            var g = G.NewGraph(G.T(G.URP, "UnityEditor.Rendering.Universal.ShaderGraph.UniversalLitSubTarget"), t =>
            {
                G.Set(t, "alphaClip", true);
                G.Set(t, "renderFace", 0); // Both
                G.Set(t, "castShadows", false);
                G.Set(t, "receiveShadows", true);
            }, out _);
            var turfMap = g.Prop(G.Prop("Texture2DShaderProperty", "Turf Map", null, 0), "_BaseMap");
            var bladeMap = g.Prop(G.Prop("Texture2DShaderProperty", "Blade Map", null, 0), "_BladeMap");
            var detail = g.Prop(G.Prop("Texture2DShaderProperty", "Field Map (x2)", null, 1), "_DetailMap");
            var detailST = g.Prop(G.Prop("Vector4ShaderProperty", "Field Map Scale Offset", new Vector4(1, 1, 0, 0)), "_DetailST");
            var color = g.Prop(G.Prop("ColorShaderProperty", "Base Color", Color.white), "_BaseColor");
            var smooth = g.Prop(G.Prop("Vector1ShaderProperty", "Smoothness", 0.04f), "_Smoothness");
            var gain = g.Prop(G.Prop("Vector1ShaderProperty", "Step Gain (linear)", 1.15f), "_StepGain");
            var sView = g.Prop(G.Prop("Vector1ShaderProperty", "1 Stripe by View (steps)", 0f), "_StripeView");
            var sLight = g.Prop(G.Prop("Vector1ShaderProperty", "1 Stripe by Light (steps)", 0f), "_StripeLight");
            var pAmt = g.Prop(G.Prop("Vector1ShaderProperty", "2 Patch Amount (steps)", 0f), "_PatchAmount");
            var pScale = g.Prop(G.Prop("Vector1ShaderProperty", "2 Patch Scale (m)", 40f), "_PatchScale");
            var pHue = g.Prop(G.Prop("Vector1ShaderProperty", "2 Patch Hue", 0f), "_PatchHue");
            var wAmt = g.Prop(G.Prop("Vector1ShaderProperty", "3 Wind Amount (steps)", 0f), "_WindAmount");
            var amp = g.Prop(G.Prop("Vector1ShaderProperty", "Wind Amplitude (dots)", 1.5f), "_WindAmplitudeDots");
            var dpu = g.Prop(G.Prop("Vector1ShaderProperty", "Wind Dots Per Unit", 256f), "_WindDotsPerUnit");
            var freq = g.Prop(G.Prop("Vector1ShaderProperty", "Wind Flutter Frequency", 0.5f), "_WindFrequency");
            var full = g.Prop(G.Prop("Vector1ShaderProperty", "Full Size at (px per m)", 48f), "_FullPpm");
            var zero = g.Prop(G.Prop("Vector1ShaderProperty", "Hidden at (px per m)", 24f), "_ZeroPpm");
            var cutoff = g.Prop(G.Prop("Vector1ShaderProperty", "Alpha Cutoff", 0.5f), "_Cutoff");
            var texFull = g.Prop(G.Prop("Vector1ShaderProperty", "Blade Shading Full at (px per m)", 96f), "_TexFullPpm");
            var texFlat = g.Prop(G.Prop("Vector1ShaderProperty", "Blade Shading Flat at (px per m)", 48f), "_TexFlatPpm");
            object UV(string ch) => g.Node("UnityEditor.ShaderGraph.UVNode", null, n => G.Set(n, "uvChannel", ch));
            // 頂点
            var uv1v = UV("UV1"); var uv3v = UV("UV3");
            var vf = G.CustomFunction(g, "PixelTurfBladeVertex", Hlsl,
                new[] { ("Card", "v4"), ("Root", "v4"), ("AmplitudeDots", "f"), ("DotsPerUnit", "f"), ("Frequency", "f"), ("FullPpm", "f"), ("ZeroPpm", "f") },
                new[] { ("PositionOS", "v3"), ("NormalOS", "v3") }, "Vertex");
            object[] vin = { uv1v, uv3v, amp, dpu, freq, full, zero };
            for (int i = 0; i < vin.Length; i++) g.Connect(vin[i], 0, vf, i);
            g.Connect(vf, vin.Length, g.Block("Position"), 0);
            g.Connect(vf, vin.Length + 1, g.Block("Normal"), 0);
            // 画素
            var uv0f = UV("UV0"); var uv2f = UV("UV2"); var uv3f = UV("UV3");
            var ff = G.CustomFunction(g, "PixelTurfBlade", Hlsl,
                new[] { ("BaseMap", "tex"), ("BladeMap", "tex"), ("DetailMap", "tex"), ("DetailST", "v4"), ("BaseColor", "v4"), ("StepGain", "f"),
                        ("StripeView", "f"), ("StripeLight", "f"), ("PatchAmount", "f"), ("PatchScale", "f"), ("PatchHue", "f"), ("WindAmount", "f"), ("TexFullPpm", "f"), ("TexFlatPpm", "f"),
                        ("UV", "v2"), ("Turf", "v4"), ("Root", "v4") },
                new[] { ("Color", "v3"), ("Alpha", "f") });
            object[] fin = { turfMap, bladeMap, detail, detailST, color, gain, sView, sLight, pAmt, pScale, pHue, wAmt, texFull, texFlat, uv0f, uv2f, uv3f };
            for (int i = 0; i < fin.Length; i++) g.Connect(fin[i], 0, ff, i);
            g.Connect(ff, fin.Length, g.Block("BaseColor"), 0);
            g.Connect(ff, fin.Length + 1, g.Block("Alpha"), 0);
            g.Connect(cutoff, 0, g.Block("AlphaClipThreshold"), 0);
            g.Connect(smooth, 0, g.Block("Smoothness"), 0);
            return G.Write(g, ShaderPath);
        }

        // ================= 絵と材質 =================
        public static void ImportSettings()
        {
            var ti = AssetImporter.GetAtPath(TexPath) as TextureImporter; if (ti == null) throw new System.Exception("絵がない：" + TexPath);
            bool ch = ti.alphaSource != TextureImporterAlphaSource.FromInput || !ti.alphaIsTransparency || !ti.mipMapsPreserveCoverage || Mathf.Abs(ti.alphaTestReferenceValue - 0.5f) > 1e-4f
                      || ti.wrapMode != TextureWrapMode.Clamp || ti.filterMode != FilterMode.Point;
            if (!ch) return;
            ti.alphaSource = TextureImporterAlphaSource.FromInput; ti.alphaIsTransparency = true; ti.mipMapsPreserveCoverage = true; ti.alphaTestReferenceValue = 0.5f;
            ti.wrapMode = TextureWrapMode.Clamp; ti.filterMode = FilterMode.Point; ti.SaveAndReimport();
        }

        public sealed class Mats { public Material low, tall; }

        /// <summary>板の材質 2つ。芝と合わせる数は、芝のシェーダーの材質（M_Sea2_Turf5SG）から写す（芝の数を変えたら、作り直せば、そろう）。</summary>
        public static Mats Materials()
        {
            ImportSettings();
            var sh = AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath); if (sh == null) { BuildShader(); sh = AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath); }
            var turf = AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/M_Sea2_Turf5SG.mat"); if (turf == null) throw new System.Exception("芝のシェーダーの材質がない（その5 を先に）");
            var blade = AssetDatabase.LoadAssetAtPath<Texture2D>(TexPath);
            Material M(string n, float ampDots)
            {
                string path = $"{PixelAssetUtil.MaterialFolder}/M_Sea2_{n}.mat"; var mt = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mt == null) { mt = new Material(sh) { name = "M_Sea2_" + n }; AssetDatabase.CreateAsset(mt, path); }
                mt.shader = sh;
                mt.SetTexture("_BaseMap", turf.GetTexture("_BaseMap")); mt.SetTexture("_DetailMap", turf.GetTexture("_DetailMap")); mt.SetVector("_DetailST", turf.GetVector("_DetailST"));
                mt.SetTexture("_BladeMap", blade);
                mt.SetColor("_BaseColor", turf.GetColor("_BaseColor")); mt.SetFloat("_Smoothness", turf.GetFloat("_Smoothness"));
                foreach (var p in new[] { "_StepGain", "_StripeView", "_StripeLight", "_PatchAmount", "_PatchScale", "_PatchHue", "_WindAmount" }) mt.SetFloat(p, turf.GetFloat(p));
                mt.SetFloat("_WindAmplitudeDots", ampDots); mt.SetFloat("_WindDotsPerUnit", WindDotsPerUnit); mt.SetFloat("_WindFrequency", Flutter);
                mt.SetFloat("_FullPpm", FullPpm); mt.SetFloat("_ZeroPpm", ZeroPpm); mt.SetFloat("_Cutoff", 0.5f);
                mt.SetFloat("_TexFullPpm", TexFullPpm); mt.SetFloat("_TexFlatPpm", TexFlatPpm);
                mt.enableInstancing = false;
                // ★画面の陰影の効果（SSAO）の、奥行きと向きの下書き（DepthNormals・DepthOnly）に、板を入れない：入れると、板のまわりの芝が暗くなり（1回目。板の画素の明るさ 芝より −7）、
                // 板が点々と浮いて見えた。入れなければ、板の画素は、後ろの芝と同じ陰影の値を使う（−1.6）。奥行きの先描き（Depth Priming）は使っていないので、板は前のとおり描かれる
                // 2026-12-22（その8）：DepthOnly は「有効」に。URP の検査が、再生・保存のたびに有効へ戻すため（見え方の差は 0画素。その7 で確かめた）。SSAO が使うのは DepthNormals
                mt.SetShaderPassEnabled("DepthNormals", false); mt.SetShaderPassEnabled("DepthOnly", true);
                EditorUtility.SetDirty(mt); return mt;
            }
            return new Mats { low = M("TurfBlade5bLow", AmpLow), tall = M("TurfBlade5bTall", AmpTall) };
        }

        // ================= 芝の地面と合わせる数 =================
        /// <summary>芝の地面（その5 の走路のメッシュの芝の三角形）：UV ＝ 世界の (x, z) × 倍率 ＋ ずれ を、頂点から求める。最大の差も返す。</summary>
        public static (Vector4 st, float maxErr, int verts) TurfUV(Transform sgTrack)
        {
            var mf = sgTrack.GetComponent<MeshFilter>(); var mr = sgTrack.GetComponent<MeshRenderer>(); var mesh = mf.sharedMesh;
            var v = mesh.vertices; var uv = mesh.uv; var idx = new HashSet<int>();
            for (int s = 0; s < mesh.subMeshCount && s < mr.sharedMaterials.Length; s++)
            { var m = mr.sharedMaterials[s]; if (m != null && m.name.StartsWith("M_Sea2_Turf5SG")) foreach (var i in mesh.GetTriangles(s)) idx.Add(i); }
            if (idx.Count < 3) return (Vector4.zero, float.MaxValue, idx.Count);
            var list = idx.ToList();
            int a = list.OrderBy(i => v[i].x).First(), b = list.OrderBy(i => v[i].x).Last(), c = list.OrderBy(i => v[i].z).First(), d = list.OrderBy(i => v[i].z).Last();
            float sx = (uv[b].x - uv[a].x) / (v[b].x - v[a].x), ox = uv[a].x - sx * v[a].x, sz = (uv[d].y - uv[c].y) / (v[d].z - v[c].z), oz = uv[c].y - sz * v[c].z;
            float err = list.Max(i => Mathf.Max(Mathf.Abs(uv[i].x - (sx * v[i].x + ox)), Mathf.Abs(uv[i].y - (sz * v[i].z + oz))));
            return (new Vector4(sx, sz, ox, oz), err, list.Count);
        }

        /// <summary>芝の三角形（世界の座標。芝のシェーダーの材質の三角形）。点検と高さに使う。</summary>
        public static List<(Vector3 a, Vector3 b, Vector3 c)> TurfTriangles(Transform sgTrack)
        {
            var mf = sgTrack.GetComponent<MeshFilter>(); var mr = sgTrack.GetComponent<MeshRenderer>(); var mesh = mf.sharedMesh; var mx = sgTrack.localToWorldMatrix;
            var v = mesh.vertices; var res = new List<(Vector3, Vector3, Vector3)>();
            for (int s = 0; s < mesh.subMeshCount && s < mr.sharedMaterials.Length; s++)
            {
                var m = mr.sharedMaterials[s]; if (m == null || !m.name.StartsWith("M_Sea2_Turf5SG")) continue;
                var t = mesh.GetTriangles(s); for (int i = 0; i < t.Length; i += 3) res.Add((mx.MultiplyPoint3x4(v[t[i]]), mx.MultiplyPoint3x4(v[t[i + 1]]), mx.MultiplyPoint3x4(v[t[i + 2]])));
            }
            return res;
        }

        /// <summary>点 (x, z) の真下の芝の三角形の高さ（なければ null）。</summary>
        public static float? TurfHeight(List<(Vector3 a, Vector3 b, Vector3 c)> tris, float x, float z)
        {
            foreach (var (a, b, c) in tris)
            {
                if (x < Mathf.Min(a.x, Mathf.Min(b.x, c.x)) - 1e-6f || x > Mathf.Max(a.x, Mathf.Max(b.x, c.x)) + 1e-6f || z < Mathf.Min(a.z, Mathf.Min(b.z, c.z)) - 1e-6f || z > Mathf.Max(a.z, Mathf.Max(b.z, c.z)) + 1e-6f) continue;
                float d = (b.z - c.z) * (a.x - c.x) + (c.x - b.x) * (a.z - c.z); if (Mathf.Abs(d) < 1e-12f) continue;
                float l1 = ((b.z - c.z) * (x - c.x) + (c.x - b.x) * (z - c.z)) / d, l2 = ((c.z - a.z) * (x - c.x) + (a.x - c.x) * (z - c.z)) / d, l3 = 1 - l1 - l2;
                if (l1 < -1e-5f || l2 < -1e-5f || l3 < -1e-5f) continue;
                return l1 * a.y + l2 * b.y + l3 * c.y;
            }
            return null;
        }

        // ================= 避ける所 =================
        /// <summary>芝の長方形にかかる物の足もと（まわり PropMarginM）と、人物（出る位置）・目線の位置のまわり。地面（地形・その5 の地面・人の道の帯）は除く（人の道は、三角形が芝にかかるときだけ足もとに入れる）。</summary>
        public static (List<Rect> rects, List<Vector3> circles, List<string> names) AvoidZones(UnityEngine.SceneManagement.Scene scene)
        {
            var turf = TurfRect; float pm = PropMarginM * U, y0 = Dan2Stadium.Y0;
            var rects = new List<Rect>(); var circles = new List<Vector3>(); var names = new List<string>();
            var all = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToList();
            var skip = new HashSet<Transform>();
            foreach (var t in all.Where(t => t.name == Dan2Ground5.RootName || t.name == RootName || t.name.StartsWith("地形"))) foreach (var c in t.GetComponentsInChildren<Transform>(true)) skip.Add(c);
            foreach (var r in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Renderer>(false)))
            {
                if (skip.Contains(r.transform) || !r.enabled) continue;
                if (r.name.StartsWith("人の道"))
                {
                    var mf = r.GetComponent<MeshFilter>(); if (mf == null || mf.sharedMesh == null) continue; var mx = r.transform.localToWorldMatrix; var vs = mf.sharedMesh.vertices; var ix = mf.sharedMesh.triangles; int n0 = rects.Count;
                    for (int i = 0; i < ix.Length; i += 3)
                    {
                        var a = mx.MultiplyPoint3x4(vs[ix[i]]); var b = mx.MultiplyPoint3x4(vs[ix[i + 1]]); var c = mx.MultiplyPoint3x4(vs[ix[i + 2]]);
                        var rr = Rect.MinMaxRect(Mathf.Min(a.x, Mathf.Min(b.x, c.x)) - pm, Mathf.Min(a.z, Mathf.Min(b.z, c.z)) - pm, Mathf.Max(a.x, Mathf.Max(b.x, c.x)) + pm, Mathf.Max(a.z, Mathf.Max(b.z, c.z)) + pm);
                        if (rr.Overlaps(turf)) rects.Add(rr);
                    }
                    if (rects.Count > n0) names.Add($"{r.name}（三角形 {rects.Count - n0}）");
                    continue;
                }
                var bb = r.bounds; if (bb.size.x > 30f || bb.size.z > 30f || bb.min.y > y0 + 1f) continue;
                var rb = Rect.MinMaxRect(bb.min.x - pm, bb.min.z - pm, bb.max.x + pm, bb.max.z + pm);
                if (!rb.Overlaps(turf)) continue;
                rects.Add(rb); names.Add(r.name);
            }
            float pr = PersonRM * U;
            foreach (var p in Object.FindObjectsByType<PersonBillboard>(FindObjectsInactive.Exclude, FindObjectsSortMode.InstanceID).Where(p => p.gameObject.scene == scene && p.GetComponentInParent<PracticeRunners>(true) == null).OrderBy(p => p.transform.position.x) /* 2026-12-20 その6：走る人（動く）は除く */.ThenBy(p => p.transform.position.z))
            {
                var q = p.transform.position; if (q.x < turf.xMin - pr || q.x > turf.xMax + pr || q.z < turf.yMin - pr || q.z > turf.yMax + pr) continue;
                circles.Add(new Vector3(q.x, q.z, pr)); names.Add($"人物（{q.x:F2}, {q.z:F2}）");
            }
            circles.Add(new Vector3(Eye.x, Eye.z, EyeRM * U)); names.Add("芝の上の目線の位置");
            return (rects, circles, names);
        }

        // ================= 置く =================
        [MenuItem("PixelCity/海辺の町（段2）/芝の草の板（その5b。今の SeasideTown に）")]
        static void Menu() { SeasideCompact.On = true; Debug.Log("[PixelCity] " + Apply()); }

        public static string Apply()
        {
            SeasideCompact.On = true; SeasidePlan.Prepare();
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != SeasideBuilder.ScenePath) scene = EditorSceneManager.OpenScene(SeasideBuilder.ScenePath, OpenSceneMode.Single);
            var r = Place(scene) + "\n" + AddView();
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
            return r;
        }
        /// <summary>海辺の町を始めから作る流れ（Dan2Place）の中で。</summary>
        public static string PlaceInChain(UnityEngine.SceneManagement.Scene scene) => Place(scene) + "\n" + AddView();

        public static string Place(UnityEngine.SceneManagement.Scene scene)
        {
            var all = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToList();
            var stadium = all.FirstOrDefault(t => t.name == Dan2Stadium.RootName); if (stadium == null) return "その5b：競技場がない";
            var r5 = stadium.Find(Dan2Ground5.RootName); var sgT = r5 != null ? r5.Find(Dan2Ground5.TrackSG) : null; if (sgT == null) return "その5b：その5 の芝（芝のシェーダーの物）がない";
            var old = stadium.Find(RootName); if (old != null) Object.DestroyImmediate(old.gameObject);
            if ((stadium.lossyScale - Vector3.one).sqrMagnitude > 1e-8f || Quaternion.Angle(stadium.rotation, Quaternion.identity) > 1e-3f) return "その5b：競技場の親の大きさ・向きが 1 でない（板の区画は世界の座標で作るため）";
            var mats = Materials();
            var (st, err, nv) = TurfUV(sgT); if (err > 1e-4f) return $"その5b：芝の UV が世界の位置の 1次式でない（差 {err}）";
            var (rects, circles, names) = AvoidZones(scene);
            var root = new GameObject(RootName); root.transform.SetParent(stadium, false);
            var c = Dan2Stadium.C;
            TurfBlades Make(string name, Material m, int hDots, int row, int part)
            {
                var go = new GameObject(name); go.transform.SetParent(root.transform, false);
                var tb = go.AddComponent<TurfBlades>();
                tb.material = m; tb.area = TurfRect; tb.margin = Margin; tb.rootY = RootY; tb.avoidRects = rects.ToArray(); tb.avoidCircles = circles.ToArray();
                tb.seed = Seed; tb.cell = 0.5f * U; tb.density = Levels[Normal].density; tb.bundleRadius = 0.12f * U; tb.clumpScaleM = new Vector2(3f, 7f); tb.clumpEdge = new Vector2(0.42f, 0.72f);
                tb.mixPart = part; tb.mixShare = TallShare; tb.mixScaleM = MixScaleM; tb.mixPatternWeight = MixPatternWeight;
                tb.size = new Vector2(CellW / DotsPerM * U, hDots / DotsPerM * U); tb.sheetCell = new Vector4(0f, (float)row / SheetH, (float)CellW / SheetW, (float)hDots / SheetH); tb.variants = Variants;
                tb.turfUV = st; tb.stripe = new Vector2(c.x - Dan2Stadium.HalfS - Dan2Stadium.RIn, 1f);
                tb.chunks = new Vector2Int(2, 2); tb.hidePpm = ZeroPpm;
                tb.Rebuild(); EditorUtility.SetDirty(tb); return tb;
            }
            // 2026-12-20（その6 A）：低い板と、やや高い板を、混ぜた 1つの版（同じ種の束を 2つに分ける。キー ^ の切り替えと、画面の下の表示は、なくした）
            var low = Make(LowName, mats.low, LowH, LowRow, 0); var tall = Make(TallName, mats.tall, TallH, TallRow, 1);
            int total = low.Count + tall.Count;
            return $"その5b・その6 A：芝の草の板 混ぜた版 {total}枚＝低い {low.Count}枚（{100f * low.Count / Mathf.Max(1, total):F1}%）・やや高い {tall.Count}枚（{100f * tall.Count / Mathf.Max(1, total):F1}%）" +
                   $"（{Levels[Normal].name}・束の割合 {Levels[Normal].density}・やや高い側の目安 {TallShare}）、区画 {low.RendererCount}＋{tall.RendererCount}。" +
                   $"芝の UV ＝ x×{st.x:F5}＋{st.z:F5}、z×{st.y:F5}＋{st.w:F5}（芝の頂点 {nv}・差 {err:E1}）。避ける所：{string.Join("・", names)}";
        }

        // ================= 見る位置（F9 → N） =================
        public static LookView View
        {
            get { var rot = Quaternion.Euler(EyePitch, EyeYaw, 0f); return new LookView { name = ViewName, focus = Eye + rot * Vector3.forward * 1f, yaw = EyeYaw, pitch = EyePitch, distance = 1f, fov = EyeFov }; }
        }
        public static string AddView()
        {
            var views = Object.FindFirstObjectByType<NewTownViews>(); if (views == null) return "位置の切り替え：なし";
            var list = views.views.ToList(); int at = list.FindIndex(x => x.name == ViewName); if (at >= 0) list[at] = View; else { list.Add(View); at = list.Count - 1; }
            views.views = list.ToArray(); System.Array.Resize(ref views.targets, views.views.Length);
            var dd = views.defaultDof.Take(views.views.Length).ToList(); while (dd.Count < views.views.Length) dd.Add(PersonDof.なし); views.defaultDof = dd.ToArray();
            EditorUtility.SetDirty(views); return $"位置の切り替え：{at + 1}番目 芝の上の人物の目線（全部で {views.views.Length}）";
        }

        // ================= 点検 =================
        /// <summary>①板が芝の長方形の外（縁から板の幅の半分より外へ出る）②板が物の足もと・人物と目線のまわり（点検のときの物の位置で、作り直して数える）③板の根元と芝の面の高さの差（0.1mm より大きい・真下に芝の三角形がない）。</summary>
        public static void Rows(UnityEngine.SceneManagement.Scene scene, List<(string name, int n, string note)> rows)
        {
            var all = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToList();
            var root = all.FirstOrDefault(t => t.name == RootName); var r5 = all.FirstOrDefault(t => t.name == Dan2Ground5.RootName); var sgT = r5 != null ? r5.Find(Dan2Ground5.TrackSG) : null;
            if (root == null || sgT == null) { rows.Add(("その5b：芝の草の板がない", 1, "")); return; }
            var tris = TurfTriangles(sgT); var (rects, circles, names) = AvoidZones(scene); var turf = TurfRect;
            int outside = 0, onProp = 0, height = 0; var counts = new List<string>(); float tol = 0.0001f * U; float maxDy = 0f;
            foreach (var tb in root.GetComponentsInChildren<TurfBlades>(true))
            {
                var bl = tb.Generate(); counts.Add($"{tb.name} {bl.Count}枚"); float hw = tb.size.x * 0.5f;
                foreach (var b in bl)
                {
                    var q = new Vector2(b.p.x, b.p.z);
                    if (q.x - hw < turf.xMin || q.x + hw > turf.xMax || q.y - hw < turf.yMin || q.y + hw > turf.yMax) outside++;
                    if (rects.Any(r => r.Contains(q)) || circles.Any(c => (q - new Vector2(c.x, c.y)).sqrMagnitude < c.z * c.z)) onProp++;
                    var y = TurfHeight(tris, q.x, q.y); if (!y.HasValue) height++; else { float dy = Mathf.Abs(b.p.y - y.Value); maxDy = Mathf.Max(maxDy, dy); if (dy > tol) height++; }
                }
            }
            rows.Add(("その5b：芝の草の板が、芝の長方形の外（板の幅の半分が縁から出る）", outside, string.Join("・", counts) + $"（合わせて {root.GetComponentsInChildren<TurfBlades>(true).Sum(t => t.Generate().Count)}枚）"));
            rows.Add(("その5b：芝の草の板が、物の足もと（＋0.25m）・人物と目線のまわり 1m", onProp, string.Join("・", names)));
            rows.Add(("その5b：芝の草の板の根元と、芝の面の高さの差（0.1mm より大きい・芝の面がない）", height, $"最大の差 {maxDy / U * 1000f:F3}mm"));
        }
    }
}
