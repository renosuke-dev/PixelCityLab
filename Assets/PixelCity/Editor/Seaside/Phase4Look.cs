using System;
using System.Collections.Generic;
using PixelCity.Air;
using PixelCity.LookTest;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-25（指示：Phase 4 最初の試し 空・色調・かすみ・灯りの光）：海辺の町の写り方だけを変えた、試しの版。標準ではない（標準に入れるかは、本人が決める）。
    /// - 再生中だけ、メニューで入れる・外す。値は、メモリの上の物だけを書き換える（シーン・標準の Volume・材質・URP の設定のファイルは変わらない）。外すか、再生を止めると、元に戻る。
    /// - 変えるのは 4つだけ：①空（高さで色が変わる空。標準のシェーダー Skybox/Panoramic と、計算で作る絵）、②画面全体の色（上に重ねる Volume と、太陽・環境光の色と強さ。太陽の向きは変えない）、
    ///   ③遠くのかすみ（AirFog）、④灯りの光（今ある LampLights の光源と光の輪、PropGlows の玄関の灯りの板の、強さ・距離・色・大きさ。光源も板も足さない）。
    /// </summary>
    [InitializeOnLoad]
    public static class Phase4Look
    {
        const string MenuRoot = "PixelCity/海辺の町（Phase 4 試し1）/";

        [Serializable]
        public class Values
        {
            // ① 空：高さ（度）と、空の色（画面効果の前の、直線の値）
            public float[] skyElevation = { 4.44f, 5.66f, 7.31f, 8.94f, 10.56f, 12.16f, 13.74f, 15.30f, 16.83f, 18.24f };
            public Vector3[] skyLinear = { new Vector3(0.8316f,0.8541f,0.5499f), new Vector3(0.8330f,0.8134f,0.6551f), new Vector3(0.6946f,0.7061f,0.7172f), new Vector3(0.5536f,0.6136f,0.7900f), new Vector3(0.4237f,0.5268f,0.8349f), new Vector3(0.3244f,0.4592f,0.8988f), new Vector3(0.2539f,0.4138f,0.9320f), new Vector3(0.2121f,0.3934f,0.9382f), new Vector3(0.1791f,0.3670f,0.9128f), new Vector3(0.1560f,0.3506f,0.8807f) };
            // ② 太陽と環境光、画面効果
            public float sunIntensity = 1.5f, sunKelvin = 4800f;
            public Color ambientSky = new Color(0.47f,0.42f,0.58f), ambientEquator = new Color(0.74f,0.56f,0.54f), ambientGround = new Color(0.34f,0.27f,0.27f);
            public float postExposure = 0.1f, contrast = 20f, saturation = 46f; public Color colorFilter = new Color(1f,0.885f,0.89f);
            public float temperature = 0f, tint = 0f;
            public Vector4 shadows = new Vector4(0.92f,0.96f,1.17f,0f), midtones = new Vector4(1.04f,1.0f,1.0f,0.02f), highlights = new Vector4(1.0f,1.05f,0.95f,0f);
            public float shadowsEnd = 0.3f, highlightsStart = 0.8f;
            public float bloomThreshold = 0.9f, bloomIntensity = 0.45f, bloomScatter = 0.68f; public Color bloomTint = new Color(1f,0.82f,0.6f);
            // ③ かすみ（AirFog の F1 の始まりと終わり、夕方の色）。fog＝false は、なし
            public bool fog = false; public Vector2 fogRange = new Vector2(10f, 160f); public Color fogColor = new Color(0.745f, 0.829f, 0.826f);
            // ④ 灯り
            public float lampIntensity = 1.8f, lampRange = 4.2f, lampNear = 70f; public Color lampColor = new Color(1f,0.88f,0.80f);
            public float haloSize = 1.0f; public Color haloColor = new Color(1.2f,0.9f,0.55f);
            /// <summary>玄関の灯り：丸い板。wall＝true は、カメラではなく壁に平行に向け、下の色に掛け合わせる（壁の絵が残る）。</summary>
            public bool doorOnWall = true; public float doorHaloSize = 2.4f; public Color doorHaloColor = new Color(1.4f,1.2f,0.8f);
            public Vector2 doorFloorSize = new Vector2(2.0f,1.8f); public Color doorFloorColor = new Color(2.0f,1.7f,1.1f);
        }

        public static Values V = new Values();
        static readonly Stack<Action> Undo = new Stack<Action>();
        public static bool On => Undo.Count > 0;

        static Phase4Look() { EditorApplication.playModeStateChanged += s => { if (s == PlayModeStateChange.ExitingPlayMode) Remove(); }; }

        [MenuItem(MenuRoot + "入れる（再生中だけ）", true)] static bool CanApply() => Application.isPlaying && !On;
        [MenuItem(MenuRoot + "入れる（再生中だけ）")] static void MenuApply() => Debug.Log("[PixelCity] " + Apply());
        [MenuItem(MenuRoot + "外す（元に戻す）", true)] static bool CanRemove() => On;
        [MenuItem(MenuRoot + "外す（元に戻す）")] static void MenuRemove() { Remove(); Debug.Log("[PixelCity] Phase 4 の試しの版を外した"); }

        public static void Remove() { while (Undo.Count > 0) { try { Undo.Pop()(); } catch (Exception e) { Debug.LogException(e); } } }

        public static string Apply()
        {
            if (!Application.isPlaying) return "再生中だけ使える";
            Remove(); Sky(); Tone(); Fog(); Lamps(); Doors();
            return $"Phase 4 の試しの版を入れた（戻す処理 {Undo.Count}）";
        }

        static T Temp<T>(T o) where T : Object { o.hideFlags = HideFlags.HideAndDontSave; Undo.Push(() => { if (o != null) Object.DestroyImmediate(o); }); return o; }

        // ① 空
        static void Sky()
        {
            const int H = 2048; var px = new Color[4 * H];
            for (int y = 0; y < H; y++)
            {
                float e = (y + 0.5f) / H * 180f - 90f; var c = SkyAt(e);
                for (int x = 0; x < 4; x++) px[y * 4 + x] = new Color(c.x, c.y, c.z, 1f);
            }
            var t = Temp(new Texture2D(4, H, TextureFormat.RGBAHalf, false, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear }); t.SetPixels(px); t.Apply();
            var m = Temp(new Material(Shader.Find("Skybox/Panoramic")) { name = "Phase4 試し1 の空" });
            m.SetTexture("_MainTex", t); m.SetFloat("_Mapping", 1f); m.EnableKeyword("_MAPPING_LATITUDE_LONGITUDE_LAYOUT"); m.SetFloat("_ImageType", 0f); m.SetFloat("_Exposure", 1f);
            var old = RenderSettings.skybox; Undo.Push(() => RenderSettings.skybox = old); RenderSettings.skybox = m;
        }

        static Vector3 SkyAt(float e)
        {
            var k = V.skyElevation; var c = V.skyLinear; if (e <= k[0]) return c[0];
            for (int i = 0; i + 1 < k.Length; i++) if (e <= k[i + 1]) return Vector3.Lerp(c[i], c[i + 1], Mathf.InverseLerp(k[i], k[i + 1], e));
            return c[c.Length - 1];
        }

        // ② 画面全体の色：太陽・環境光と、今の Volume（優先 10）の上に重ねる Volume
        static void Tone()
        {
            var mark = TownSunLight.Find(); var sun = mark != null ? mark.GetComponent<Light>() : RenderSettings.sun;
            float i0 = sun.intensity, k0 = sun.colorTemperature; Color s0 = RenderSettings.ambientSkyColor, e0 = RenderSettings.ambientEquatorColor, g0 = RenderSettings.ambientGroundColor;
            Undo.Push(() => { sun.intensity = i0; sun.colorTemperature = k0; RenderSettings.ambientSkyColor = s0; RenderSettings.ambientEquatorColor = e0; RenderSettings.ambientGroundColor = g0; });
            sun.intensity = V.sunIntensity; sun.colorTemperature = V.sunKelvin; RenderSettings.ambientSkyColor = V.ambientSky; RenderSettings.ambientEquatorColor = V.ambientEquator; RenderSettings.ambientGroundColor = V.ambientGround;

            var p = Temp(ScriptableObject.CreateInstance<VolumeProfile>());
            void Set<T>(VolumeParameter<T> q, T v) { q.overrideState = true; q.value = v; }
            var ca = Temp(p.Add<ColorAdjustments>()); Set(ca.postExposure, V.postExposure); Set(ca.contrast, V.contrast); Set(ca.saturation, V.saturation); Set(ca.colorFilter, V.colorFilter);
            var wb = Temp(p.Add<WhiteBalance>()); Set(wb.temperature, V.temperature); Set(wb.tint, V.tint);
            var sm = Temp(p.Add<ShadowsMidtonesHighlights>()); Set(sm.shadows, V.shadows); Set(sm.midtones, V.midtones); Set(sm.highlights, V.highlights); Set(sm.shadowsEnd, V.shadowsEnd); Set(sm.highlightsStart, V.highlightsStart);
            var bl = Temp(p.Add<Bloom>()); Set(bl.threshold, V.bloomThreshold); Set(bl.intensity, V.bloomIntensity); Set(bl.scatter, V.bloomScatter); Set(bl.tint, V.bloomTint);
            var go = Temp(new GameObject("Phase4 試し1 の画面効果")); var v = go.AddComponent<Volume>(); v.isGlobal = true; v.priority = 100f; v.sharedProfile = p;
        }

        // ③ 遠くのかすみ
        static void Fog()
        {
            var f = Object.FindFirstObjectByType<AirFog>(); if (f == null) return;
            var l0 = f.level; var r0 = f.f1; var c0 = f.evening;
            void Now() { var cam = Camera.main; if (cam != null) f.Apply(cam.transform.position, cam.transform.forward); }
            Undo.Push(() => { f.level = l0; f.f1 = r0; f.evening = c0; Now(); });
            f.level = V.fog ? AirFog.Level.F1 : AirFog.Level.F0; f.f1 = V.fogRange; f.evening = V.fogColor; Now();
        }

        // ④ 街灯：今ある光源と光の輪
        static void Lamps()
        {
            foreach (var l in Object.FindObjectsByType<LampLights>(FindObjectsSortMode.None))
            {
                float i0 = l.lightIntensity, h0 = l.haloSize, n0 = l.nearRange; var c0 = l.haloColor; var old = new List<(Light, float, Color)>(); foreach (var x in l.lights) if (x != null) old.Add((x, x.range, x.color));
                Undo.Push(() => { l.lightIntensity = i0; l.haloSize = h0; l.nearRange = n0; l.haloColor = c0; foreach (var (x, r, c) in old) if (x != null) { x.range = r; x.color = c; } });
                float k = l.transform.lossyScale.x; /* 2026-12-25 試し2（ScaleSample）：縮めた街灯の光は、親の比で縮める。海辺の町の親は 1 なので、値は変わらない */ l.lightIntensity = V.lampIntensity * k * k; l.haloSize = V.haloSize; l.nearRange = V.lampNear; l.haloColor = V.haloColor; foreach (var (x, _, _) in old) { x.range = V.lampRange * k; x.color = V.lampColor; }
            }
        }

        // ④ 玄関の灯り：光源はない。今ある丸い板と、地面の板
        static void Doors()
        {
            Material round = null, floor = null;
            // 板の絵と標準のシェーダーはそのまま、重ね方だけを「足し合わせ」から「下の色に掛け合わせて足す」に変えた、メモリの上の写し（壁や芝の絵が、白く飛ばずに残る）
            Material Copy(Material src) { var m = Temp(new Material(src)); m.SetFloat("_SrcBlend", (float)BlendMode.DstColor); m.SetFloat("_DstBlend", (float)BlendMode.One); return m; }
            foreach (var g in Object.FindObjectsByType<PropGlows>(FindObjectsSortMode.None))
                foreach (var it in g.items)
                {
                    if (it.kind != "玄関の灯り" || it.halo == null) continue;
                    var h = it.halo; var t = h.transform; var s0 = t.localScale; var q0 = t.localRotation; var c0 = it.color; var f0 = it.faceCamera; var m0 = h.sharedMaterial; bool disk = it.faceNormal.sqrMagnitude > 0.5f;
                    Undo.Push(() => { if (h == null) return; t.localScale = s0; t.localRotation = q0; it.color = c0; it.faceCamera = f0; h.sharedMaterial = m0; });
                    if (disk)
                    {
                        t.localScale = Vector3.one * V.doorHaloSize; it.color = V.doorHaloColor; if (!V.doorOnWall) continue;
                        it.faceCamera = false; t.rotation = Quaternion.LookRotation(-it.faceNormal, Vector3.up); h.sharedMaterial = round != null ? round : round = Copy(m0);
                    }
                    else { t.localScale = new Vector3(V.doorFloorSize.x, V.doorFloorSize.y, 1f); it.color = V.doorFloorColor; if (V.doorOnWall) h.sharedMaterial = floor != null ? floor : floor = Copy(m0); }
                }
        }
    }
}
