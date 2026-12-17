using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-12 作り込みの見本：車の4枚比べ（スポーツ寄りの青い車）。A＝今の Sport01_B（変えない）。B・C・D は Blender の
    /// Pipeline/blender/car_sport_s4.py（car_sport.py を写した物。--variant B／C／D）で、別の名前 Sport01_S4B・S4C・S4D に作る。D は白も作る。
    /// メニュー「PixelCity > 作り込みの見本（4枚比べ） > 車の B・C・D を作る（Blender）」。そのあと「… > 試験用のシーンを作る」。
    /// </summary>
    public static class Sample4Car
    {
        public static readonly BlenderCars.CarDef[] Defs =
        {
            new BlenderCars.CarDef { key = "s4b", script = "car_sport_s4.py", name = "Sport01_S4B", label = "スポーツ寄り 4枚比べ B（絵だけ直す）", colors = new[] { "Blue" } },
            new BlenderCars.CarDef { key = "s4c", script = "car_sport_s4.py", name = "Sport01_S4C", label = "スポーツ寄り 4枚比べ C（形だけ直す）", colors = new[] { "Blue" } },
            new BlenderCars.CarDef { key = "s4d", script = "car_sport_s4.py", name = "Sport01_S4D", label = "スポーツ寄り 4枚比べ D（Cの形にBの絵）", colors = new[] { "Blue", "White" } },
        };

        [MenuItem("PixelCity/作り込みの見本（4枚比べ）/車の B・C・D を作る（Blender）")]
        static void Menu() => Debug.Log("[PixelCity] " + BuildAll(true));

        /// <summary>runBlender：false なら、もう書き出した FBX と絵から、Prefab だけ作る。</summary>
        public static string BuildAll(bool runBlender)
        {
            var log = new List<string>();
            foreach (var d in Defs)
            {
                string v = d.name.Substring(d.name.Length - 1);
                if (runBlender) log.Add(BlenderCars.Build(d, "--variant " + v));
                else { var l = new List<string> { d.name + "（Blender は動かさない）" }; log.Add(BlenderCars.ImportAndPrefab(d, l)); }
            }
            return string.Join("\n", log);
        }

        // ---- 2026-12-12 Phase 2 AIの形の試し（車1台）----
        // Meshy（Meshy 6 Lite、高詳細、Free）で作った GLB（SourceArt/3D原案/車_スポーツ寄り/。比べるためだけに使う）を、
        // Blender の Pipeline/blender/ai_shape_import.py で、向き（前 +Z）と大きさ（長さを C に合わせ、同じ倍率で全体）をそろえた FBX にした物。
        // 元＝三角形そのまま（128,442）、軽＝Decimate で約14,000。材質は灰色一色（絵・UV なし）。車輪は車体と1つの形なので、回らない。
        public static readonly string[] AIModels = { "Sport01_AI_Orig", "Sport01_AI_Lite" };

        [MenuItem("PixelCity/作り込みの見本（4枚比べ）/AIの形（元・軽）の Prefab を作る（灰色）")]
        static void MenuAI() => Debug.Log("[PixelCity] " + BuildAIPrefabs());

        /// <summary>FBX（Blender で書き出し済み）から、灰色一色の Prefab（Sport01_AI_Orig・Sport01_AI_Lite）を作り、形を点検する。</summary>
        public static string BuildAIPrefabs()
        {
            var log = new List<string>();
            var gray = AssetDatabase.LoadAssetAtPath<Material>($"{Sample4Scene.MatFolder}/M_S4_Gray.mat");
            if (gray == null) return "灰色の材質 M_S4_Gray が無い（先に試験用のシーンを作る）";
            foreach (var name in AIModels)
            {
                string fbx = $"{BlenderCars.ModelDir}/{name}.fbx";
                AssetDatabase.ImportAsset(fbx, ImportAssetOptions.ForceUpdate);
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
                var src = model != null ? model.GetComponentInChildren<MeshFilter>() : null;
                if (src == null || src.sharedMesh == null) { log.Add($"{name}：FBX のメッシュを読み込めない（{fbx}）"); continue; }
                string pp = $"{PixelAssetUtil.PrefabFolder}/{name}.prefab";
                bool exists = AssetDatabase.LoadAssetAtPath<GameObject>(pp) != null;
                var root = exists ? PrefabUtility.LoadPrefabContents(pp) : new GameObject(name);
                try
                {
                    var mf = root.GetComponent<MeshFilter>(); if (mf == null) mf = root.AddComponent<MeshFilter>();
                    var mr = root.GetComponent<MeshRenderer>(); if (mr == null) mr = root.AddComponent<MeshRenderer>();
                    mf.sharedMesh = src.sharedMesh;
                    mr.sharedMaterials = Enumerable.Repeat(gray, Mathf.Max(1, src.sharedMesh.subMeshCount)).ToArray();
                    PrefabUtility.SaveAsPrefabAsset(root, pp);
                }
                finally { if (exists) PrefabUtility.UnloadPrefabContents(root); else Object.DestroyImmediate(root); }
                var m = src.sharedMesh; var b = m.bounds; var c = VehicleShell2.CheckMesh(m);
                bool idTf = src.transform == model.transform || (src.transform.localPosition.sqrMagnitude < 1e-10f && Quaternion.Angle(src.transform.localRotation, Quaternion.identity) < 0.01f && (src.transform.localScale - Vector3.one).sqrMagnitude < 1e-8f);
                log.Add($"{name}：頂点 {m.vertexCount}、{c.Text}、索引 {m.indexFormat}、サブメッシュ {m.subMeshCount}、FBX の中の位置・回転・大きさ {(idTf ? "なし" : "あり（" + src.transform.localPosition + " " + src.transform.localEulerAngles + " " + src.transform.localScale + "）")}" +
                        $"、外枠 x {b.min.x:F4}〜{b.max.x:F4} y {b.min.y:F4}〜{b.max.y:F4} z {b.min.z:F4}〜{b.max.z:F4}（m で 幅 {b.size.x * 4f:F3}×高さ {b.size.y * 4f:F3}×長さ {b.size.z * 4f:F3}）");
            }
            AssetDatabase.SaveAssets();
            return string.Join("\n", log);
        }

        // ---- 2026-12-12 Phase 2 AIの形の試し：AI の色を下絵にして、ドット絵に直し、今の D と並べる ----
        // Blender の Pipeline/blender/ai_pixel.py（bash から動かす。--stage A／B）で書き出した FBX と絵から、Prefab を作る。比べるためだけ（標準の街などに入れない）。
        // 色そのまま＝元の形（128,442）・元の UV・Meshy の色の絵（2048×2048。金属とざらつき・凹凸の絵は使わない）。
        // ドット絵＝軽い形（14,000）・作り直した展開（1m＝64ドット）・焼いてドット絵に直した絵。車輪は車体と1つの形のまま（回らない）。
        // 材質は今の車と同じ作り：面の役割（Paint・Glass…）ごとの標準の材質（役割ごとのつや）に、それぞれの絵を貼る。
        public static readonly BlenderCars.CarDef AITex = new BlenderCars.CarDef { key = "ai_tex", script = "ai_pixel.py", name = "Sport01_AI_Tex", label = "AI 色そのまま（Meshy の色の絵だけ。元の形）", colors = new[] { "" } };
        public static readonly BlenderCars.CarDef AIPix = new BlenderCars.CarDef { key = "ai_pix", script = "ai_pixel.py", name = "Sport01_AI_Pix", label = "AI ドット絵（軽い形、1m＝64ドット）", colors = new[] { "" } };
        /// <summary>色そのままの絵の密度（UV の 1m あたりのドットの中央値 321 ×4。ai_pixel.py --stage A の記録 Sport01_AI_Tex_report.json）。</summary>
        public const int AITexDotsPerUnit = 1284;

        [MenuItem("PixelCity/作り込みの見本（4枚比べ）/AIの色そのまま・AIドット絵の Prefab を作る")]
        static void MenuAITexPix() => Debug.Log("[PixelCity] " + BuildAITexPix());

        /// <summary>FBX と絵（Blender で書き出し済み）から、Prefab（Sport01_AI_Tex・Sport01_AI_Pix）を作り、点検する。</summary>
        public static string BuildAITexPix()
        {
            var log = new List<string>();
            foreach (var d in new[] { AITex, AIPix })
            {
                var l = new List<string> { d.name + "（Blender は動かさない。ai_pixel.py の出力を読む）" };
                log.Add(BlenderCars.ImportAndPrefab(d, l));
            }
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{BlenderCars.TexDir}/{AITex.name}.png");
            if (tex != null) PixelDensitySettings.Set(tex, AITexDotsPerUnit);
            AssetDatabase.SaveAssets();
            return string.Join("\n", log);
        }

        // ---- 2026-12-13 Phase 2 AIの形の試し：直しを1つずつ分けて並べる ----
        // Blender の Pipeline/blender/ai_pixel_split.py（bash から動かす。1回で3つ）で書き出した FBX と絵から、Prefab を作る。比べるためだけ。
        // 試し1＝元の形・1m＝64ドット・焼いた色そのまま。試し2＝元の形・1m＝64ドット・明暗を残して段だけ。試し3＝軽い形（前回の展開）・試し2と同じ絵。
        // 材質は前回と同じ作り（面の役割ごとの標準の材質とつや。色の絵だけ）。車輪は AI の形のまま（回らない）。
        public static readonly BlenderCars.CarDef[] AITrials =
        {
            new BlenderCars.CarDef { key = "ai_t1", script = "ai_pixel_split.py", name = "Sport01_AI_T1", label = "AI 試し1（元の形、1m＝64ドット、色そのまま）", colors = new[] { "" } },
            new BlenderCars.CarDef { key = "ai_t2", script = "ai_pixel_split.py", name = "Sport01_AI_T2", label = "AI 試し2（元の形、1m＝64ドット、明暗を残して段）", colors = new[] { "" } },
            new BlenderCars.CarDef { key = "ai_t3", script = "ai_pixel_split.py", name = "Sport01_AI_T3", label = "AI 試し3（軽い形、試し2の色）", colors = new[] { "" } },
        };

        [MenuItem("PixelCity/作り込みの見本（4枚比べ）/AIの試し1・2・3の Prefab を作る")]
        static void MenuAITrials() => Debug.Log("[PixelCity] " + BuildAITrials());

        /// <summary>FBX と絵（Blender で書き出し済み）から、Prefab（Sport01_AI_T1・T2・T3）を作り、点検する。</summary>
        public static string BuildAITrials()
        {
            var log = new List<string>();
            foreach (var d in AITrials)
            {
                var l = new List<string> { d.name + "（Blender は動かさない。ai_pixel_split.py の出力を読む）" };
                log.Add(BlenderCars.ImportAndPrefab(d, l));
            }
            AssetDatabase.SaveAssets();
            return string.Join("\n", log);
        }

        // ---- 2026-12-14 Phase 2 AIの形の試し：有料の版（Meshy Pro）を取り込んで並べる ----
        // Blender の Pipeline/blender/ai_pixel_paid.py（bash から動かす。--ver A／I／U で1つずつ）で書き出した FBX と絵から、Prefab を作る。比べるためだけ。
        // 新ア＝Meshy 7.5 マルチビュー 高詳細（1,759,840）を Blender で 14,000 に減らした形。新イ＝それを Meshy の Remesh で 14,000 にした形。
        // 新ウ＝Meshy T3 Preview スマートトポロジー（13,502、前の絵）。色は3つとも試し3と同じ作り（1m＝64ドット、明暗を残して段）。
        // 新ア・新イは色の直し（後ろのライトを左右とも赤、ナンバーの板を無地、ウイングを車体の青）。車輪は AI の形のまま（回らない）。
        public static readonly BlenderCars.CarDef[] AIPaid =
        {
            new BlenderCars.CarDef { key = "ai_new_a", script = "ai_pixel_paid.py", name = "Sport01_AI_NewA", label = "AI 新ア（Meshy 7.5 マルチビュー、Blender で 14,000、試し3の色）", colors = new[] { "" } },
            new BlenderCars.CarDef { key = "ai_new_i", script = "ai_pixel_paid.py", name = "Sport01_AI_NewI", label = "AI 新イ（Meshy 7.5 マルチビュー、Meshy の Remesh 14,000、試し3の色）", colors = new[] { "" } },
            new BlenderCars.CarDef { key = "ai_new_u", script = "ai_pixel_paid.py", name = "Sport01_AI_NewU", label = "AI 新ウ（Meshy T3 スマートトポロジー、前の絵、試し3の色。参考）", colors = new[] { "" } },
        };

        [MenuItem("PixelCity/作り込みの見本（4枚比べ）/AIの有料の版（新ア・新イ・新ウ）の Prefab を作る")]
        static void MenuAIPaid() => Debug.Log("[PixelCity] " + BuildAIPaid());

        /// <summary>FBX と絵（Blender で書き出し済み）から、Prefab（Sport01_AI_NewA・NewI・NewU）を作り、点検する。</summary>
        public static string BuildAIPaid()
        {
            var log = new List<string>();
            foreach (var d in AIPaid)
            {
                var l = new List<string> { d.name + "（Blender は動かさない。ai_pixel_paid.py の出力を読む）" };
                log.Add(BlenderCars.ImportAndPrefab(d, l));
            }
            AssetDatabase.SaveAssets();
            return string.Join("\n", log);
        }

        // ---- 2026-12-17 Phase 2 AIの形の試し：新しいデザインのスマートトポロジーの版（新エ）。車輪が回る ----
        // Blender の Pipeline/blender/ai_pixel_t3.py（bash から動かす）で書き出した FBX（Body と、車輪 Wheel_FL・FR・RL・RR。車輪の原点＝測った中心）と絵から、Prefab を作る。比べるためだけ。
        // Prefab の作り（軸の子「車輪_FL」の下に回る物「Wheel_FL」、VehicleWheels）は、BlenderCars.BuildPrefab が、今の車と同じに作る。
        public static readonly BlenderCars.CarDef AIT3 = new BlenderCars.CarDef { key = "ai_new_e", script = "ai_pixel_t3.py", name = "Sport01_AI_NewE", label = "AI 新エ（Meshy T3 スマートトポロジー、新しいデザイン、試し3の色、車輪が回る）", colors = new[] { "" } };

        [MenuItem("PixelCity/作り込みの見本（4枚比べ）/AIの新エ（車輪が回る）の Prefab を作る")]
        static void MenuAIT3() => Debug.Log("[PixelCity] " + BuildAIT3());

        /// <summary>FBX と絵（Blender で書き出し済み）から、Prefab（Sport01_AI_NewE）を作り、形と車輪の回り方を点検する。</summary>
        public static string BuildAIT3()
        {
            var log = new List<string> { BlenderCars.ImportAndPrefab(AIT3, new List<string> { AIT3.name + "（Blender は動かさない。ai_pixel_t3.py の出力を読む）" }) };
            AssetDatabase.SaveAssets();
            log.Add(SpinReport(AIT3.name));
            return string.Join("\n", log);
        }

        /// <summary>
        /// 車輪の回り方の点検：5° ずつ1周させ、車輪ごとに、外枠（上下・前後）の中心が軸からずれる量の最大と、いちばん低い所の高さの幅（m に直して mm）。
        /// VehicleWheels の半径と軸距、1/4 回転ぶん進めたときの角度も書く。
        /// </summary>
        public static string SpinReport(string prefabName)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/{prefabName}.prefab");
            if (prefab == null) return prefabName + "：Prefab がない";
            var go = (GameObject)Object.Instantiate(prefab); go.hideFlags = HideFlags.HideAndDontSave;
            try
            {
                go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                var w = go.GetComponent<VehicleWheels>(); if (w == null) return prefabName + "：VehicleWheels がない";
                var sb = new StringBuilder($"{prefabName} の車輪：回る物 {w.spin.Length}、向きを変える軸 {w.steer.Length}、半径 {w.radius * 4f:F4}m、前後の軸の間 {w.wheelbase * 4f:F3}m");
                w.Set(0f, 0f); w.Advance(Mathf.PI * w.radius / 2f, 0f, 0.1f); sb.Append($"、前へ 1/4 回転ぶん進めた角度 {w.SpinAngle:F1}°");
                foreach (var s in w.spin)
                {
                    var v = s.GetComponent<MeshFilter>().sharedMesh.vertices; float worst = 0f, lo = float.MaxValue, hi = float.MinValue;
                    for (int a = 0; a < 360; a += 5)
                    {
                        w.Set(a, 0f); var m = s.localToWorldMatrix; var p0 = s.position;
                        float y0 = float.MaxValue, y1 = float.MinValue, z0 = float.MaxValue, z1 = float.MinValue;
                        foreach (var q in v) { var p = m.MultiplyPoint3x4(q); y0 = Mathf.Min(y0, p.y); y1 = Mathf.Max(y1, p.y); z0 = Mathf.Min(z0, p.z); z1 = Mathf.Max(z1, p.z); }
                        worst = Mathf.Max(worst, new Vector2((y0 + y1) / 2f - p0.y, (z0 + z1) / 2f - p0.z).magnitude); lo = Mathf.Min(lo, y0); hi = Mathf.Max(hi, y0);
                    }
                    sb.Append($"\n  {s.name}：軸 ({s.position.x * 4f:F4}, {s.position.y * 4f:F4}, {s.position.z * 4f:F4})m、外枠の中心のずれ 最大 {worst * 4000f:F1}mm、いちばん低い所の高さ {lo * 4000f:F1}〜{hi * 4000f:F1}mm");
                }
                return sb.ToString();
            }
            finally { Object.DestroyImmediate(go); }
        }

        /// <summary>
        /// 車輪の点検（A〜D）：VehicleWheels の回る物が 4つあり、90°回したときに、車輪の見た目の中心が動かない（軸が車輪の中心）こと。
        /// </summary>
        public static string WheelCheck()
        {
            var sb = new StringBuilder();
            foreach (var n in new[] { "Sport01_B_Blue", "Sport01_S4B_Blue", "Sport01_S4C_Blue", "Sport01_S4D_Blue", "Sport01_S4D_White" })
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/{n}.prefab");
                if (prefab == null) { sb.AppendLine($"{n}：Prefab がない"); continue; }
                var go = (GameObject)Object.Instantiate(prefab); go.hideFlags = HideFlags.HideAndDontSave;
                try
                {
                    var w = go.GetComponent<VehicleWheels>();
                    if (w == null) { sb.AppendLine($"{n}：VehicleWheels がない"); continue; }
                    var before = w.spin.Select(t => t.GetComponentInChildren<Renderer>().bounds.center).ToArray();
                    var rot0 = w.spin.Select(t => t.localRotation).ToArray();
                    w.Set(90f, 0f);
                    var after = w.spin.Select(t => t.GetComponentInChildren<Renderer>().bounds.center).ToArray();
                    float maxMove = before.Zip(after, (a, b) => (a - b).magnitude).Max();
                    float minTurn = w.spin.Select((t, i) => Quaternion.Angle(rot0[i], t.localRotation)).Min();
                    sb.AppendLine($"{n}：回る車輪 {w.spin.Length}、90°回して 回った角度の最小 {minTurn:F0}°、中心の動きの最大 {maxMove * 400f:F1}cm");
                }
                finally { Object.DestroyImmediate(go); }
            }
            return sb.ToString();
        }
    }
}
