using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace PixelCity.Cape
{
    /// <summary>
    /// 2026-12-30（指示：Phase 4 段1 その4a 光）：岬の、日没直後の光。岬のシーンに1つ置く。値は、この部品（シーンの中）だけに持つ。標準の設定・海辺の町・材質のファイルは、変えない。
    /// - 再生中で、on のときだけ入れる：太陽（向き・強さ・色）、環境の光（方向で色が違う）、空、画面全体の色（上に重ねる Volume）、灯室の明るさ、水と泡の光の受け方、光の道、もや、灯台の光の帯、明かりのにじみ。切るか、再生を止めると、元に戻す。
    /// - 切っているときは、前の光（16:30。Phase4Look。エディタの側が入れる）。切り替えは、Editor/Cape/CapeLight（メニュー「光を見比べる」）。
    /// - 固定アングルは 30° 見下ろすので、本物の水平線は、画面に入らない。固定アングルのときだけ、空を、水平線が画面の horizon の高さに来るまで下げて写す。3人称視点では、本物の向きのまま。太陽の方位は、どちらも同じ。
    /// - 固定アングルのズームとパン（段2 その1b）：空・夕日・遠くの岬は、台の奥の縁の所に立てた絵として写す（台の縁・光の道と、いつも同じ所でつながる）。もやは、カメラが動いても、同じ場所にかかる（hazeEye）。
    /// - 時刻は、海の時計（CapeSeaClock）。同じ時刻なら、いつも同じ絵。
    /// </summary>
    [DisallowMultipleComponent, DefaultExecutionOrder(210)] // 人物とカメラ（CapeWalker。200）のあと。ズームとパンの途中で、空が1コマ遅れないように
    public sealed class CapeDusk : MonoBehaviour
    {
        [Tooltip("日没直後の光にする（切ると、前の光 16:30）")] public bool on = true;
        [Header("太陽")] [Tooltip("太陽の方位（度。0＝+Z、90＝+X）。固定アングルの右の奥")] public float sunAzimuth = 65f; [Tooltip("岩や木を照らす光の方位（度）。絵の夕日より、少し手前の右から当てる（真うしろに近いと、固定アングルから、照らされた面が見えないため）")] public float lightAzimuth = 110f; [Tooltip("光の高さ（度）。絵の夕日は水平線にあるが、岩の縁に光が当たるように、少し上から照らす")] public float sunHeight = 12f; public float sunIntensity = 0.60f, sunKelvin = 2900f;
        [Header("環境の光（直線の値）：全体、上から、太陽の側から、手前の左から、下から")] public Color ambientAll = new Color(0.138f, 0.126f, 0.215f); public Color fromUp = new Color(0.10f, 0.10f, 0.19f), fromSun = new Color(0.52f, 0.22f, 0.13f), fromLeft = new Color(0.085f, 0.085f, 0.185f), fromDown = new Color(0.02f, 0.02f, 0.035f);
        [Header("画面全体の色")] public float exposure = 0.34f; public float contrast = 16f, saturation = 27f; public Color filter = new Color(1f, 0.93f, 0.97f); public Vector4 shadows = new Vector4(0.95f, 0.95f, 1.14f, 0.02f), midtones = new Vector4(1.03f, 0.99f, 1.02f, 0.03f), highlights = new Vector4(1.02f, 1.0f, 0.95f, 0f); public float bloomThreshold = 0.85f, bloomIntensity = 0.55f, bloomScatter = 0.66f; public Color bloomTint = new Color(1f, 0.80f, 0.60f);
        [Header("空")] [Tooltip("固定アングルで、水平線が来る高さ（画面の下から。0〜1）")] public float horizon = 0.757f; [Tooltip("空の高さの倍率：固定アングル、3人称視点")] public Vector2 skyScale = new Vector2(3.4f, 0.9f); [Tooltip("夕日の半径（度）：固定アングル、3人称視点")] public Vector2 sunSize = new Vector2(1.05f, 1.9f); [Tooltip("夕日の中心の高さ（水平線から、半径の何倍か）")] public float sunSink = 0.12f; [Tooltip("空のドットの大きさ（縦 720 の画面での画素）")] public float skyDot = 2f;
        [Header("もや")] [Tooltip("もやが始まる、カメラからの奥行き（マス）：固定アングル。4つ目は、境の網点の幅")] public Vector4 hazeFixed = new Vector4(13.6f, 14.7f, 15.8f, 0.25f); [Tooltip("同じ：3人称視点")] public Vector4 hazeThird = new Vector4(5.5f, 7.5f, 10f, 0.3f); [Tooltip("1〜3段の濃さ")] public Vector3 haze = new Vector3(0.06f, 0.11f, 0.17f);
        [Tooltip("固定アングルのもやの奥行きを決めたときの、カメラの場所（世界）。カメラが、これと違う所にあるときは、その分、始まる奥行きをずらす（同じ場所に、もやがかかる）。(0,0,0) は、使わない")] public Vector3 hazeEye;
        [Header("遠くの岬と、沖の岩（空の絵の中に描く。段1 その5）")] [Tooltip("大きさ（倍）：固定アングル、3人称視点")] public Vector2 farScale = new Vector2(1f, 1.81f); [Tooltip("岬の長さ（倍）：固定アングル、3人称視点")] public Vector2 farLong = new Vector2(1.75f, 1.75f); [Tooltip("岬の左の端（1.75倍のとき、1 が 0.64°）：固定アングル（崖のうしろまで続ける）、3人称視点")] public Vector2 farEnd = new Vector2(28f, 12f); [Tooltip("もやの、いちばん遠い段を、何枚重ねた濃さか：岬、岩。もやの濃さと、始まる奥行きで、いっしょに変わる")] public Vector2 farHaze = new Vector2(2.7f, 0.9f);
        [Header("水")] [Tooltip("日没の光での、水と泡：光の色みを受ける割合、水の環境光（倍）、泡の環境光（倍）、泡の太陽（倍）")] public Vector4 water = new Vector4(0.42f, 0.92f, 1.15f, 0.7f);
        [Header("光の道")] [Tooltip("光の道の、奥の端（世界の x・z）")] public Vector2 pathFrom; [Tooltip("半分の幅（ドット）：奥、手前へ 100ドットごとに広がる量。3つ目は、線の多さ、4つ目は、点いたり消えたりする線の割合")] public Vector4 path = new Vector4(30f, 10f, 0.86f, 0.10f); [Tooltip("奥の幅に掛ける数（カメラを引いた分。画面での幅を、前と同じにする）")] public float pathWide = 1f; [Tooltip("固定アングルで、沖の海の光の道を、台の上の道へつなげるための傾き（1° 下がるごとに、左へ何度）")] public float farSkew = 0.36f; public Color pathInner = new Color(1.55f, 0.95f, 0.46f), pathOuter = new Color(0.92f, 0.43f, 0.26f);
        [Header("灯台の光の帯")] public Transform beam; [Tooltip("1回りの秒")] public float turnSeconds = 36f; [Tooltip("時刻 0 の向き（度。0＝+Z）")] public float turnStart = 95f; [Tooltip("少し下向き（度）")] public float beamDown = 1.5f; [Tooltip("カメラの方を向くとき、弱め始める・いちばん弱い（向きの近さ 0〜1）、そのときの強さ")] public Vector3 beamFade = new Vector3(0.45f, 0.90f, 0.12f); [Tooltip("木・崖・建物・草地の手前での濃さ（空と海の上に対する割合）。0 は消える、1 は同じ")] [Range(0f, 1f)] public float beamFront = 0.45f;
        [Header("明かり")] public Renderer tower; public int lanternSlot = -1; public Color lantern = new Color(3.6f, 2.9f, 1.7f); public Material sky;

        public bool Applied { get; private set; }
        /// <summary>光の帯が、今向いている方位（度）と、弱まりの割合（1＝弱めない）。計るとき用。</summary>
        public float BeamYaw { get; private set; } public float BeamPower { get; private set; } = 1f;
        readonly Stack<System.Action> _undo = new Stack<System.Action>(); CapeSeaClock _clock; CapeWalker _walk; MaterialPropertyBlock _b; Light _sun;
        static readonly int TurnId = Shader.PropertyToID("_DuskTurn"), SunId = Shader.PropertyToID("_DuskSun"), ViewId = Shader.PropertyToID("_DuskView"), FarId = Shader.PropertyToID("_DuskFar"), Far2Id = Shader.PropertyToID("_DuskFar2"), BackId = Shader.PropertyToID("_DuskBack"), SlideId = Shader.PropertyToID("_DuskSlide"), BeamId = Shader.PropertyToID("_DuskBeam"), HazeId = Shader.PropertyToID("_DuskHaze"), HazeAId = Shader.PropertyToID("_DuskHazeA"), OnId = Shader.PropertyToID("_DuskOn"), WaterId = Shader.PropertyToID("_DuskWater"), PathId = Shader.PropertyToID("_DuskPath"), PathWId = Shader.PropertyToID("_DuskPathW"), P0Id = Shader.PropertyToID("_DuskPathC0"), P1Id = Shader.PropertyToID("_DuskPathC1"), EmId = Shader.PropertyToID("_EmissionColor");

        void OnEnable() { if (Application.isPlaying && on) Apply(); }
        void OnDisable() => Remove();
        /// <summary>入れる・外す（再生中）。</summary>
        public void Set(bool v) { on = v; if (!Application.isPlaying || !isActiveAndEnabled) return; if (v) Apply(); else Remove(); }
        /// <summary>値を変えたあと、入れ直す。</summary>
        public void Again() { if (Applied) { Remove(); Apply(); } }
        /// <summary>太陽・環境の光・画面の明るさと彩度を、今の値で渡し直す（調整の画面で、動かした時。ほかの値は、毎コマ渡しているので、呼ばなくてよい）。</summary>
        public void Refresh() { if (!Applied) return; Sun(); Ambient(); if (_tone != null) { _tone.postExposure.value = exposure; _tone.saturation.value = saturation; } }
        void Sun() { if (_sun == null) return; _sun.intensity = sunIntensity; _sun.colorTemperature = sunKelvin; _sun.transform.rotation = Quaternion.Euler(sunHeight, lightAzimuth + 180f, 0f); }
        /// <summary>今の時刻（海の時計）。</summary>
        float Clock() { if (_clock == null) _clock = FindFirstObjectByType<CapeSeaClock>(); return _clock != null ? (_clock.Hold >= 0f ? _clock.Hold : _clock.Now) : Time.time; }
        /// <summary>灯台の光の、1回りの秒を変える。再生中は、今の向きから、続けて回る（_slip。時刻を決めて撮るとき〔Hold〕と、再生し直した後は、使わない）。</summary>
        public void SetTurn(float seconds) { float t = Clock(), a = 360f / Mathf.Max(1f, turnSeconds), b = 360f / Mathf.Max(1f, seconds); if (Applied) _slip = Mathf.Repeat(_slip + (a - b) * t, 360f); turnSeconds = seconds; }
        float _slip; ColorAdjustments _tone;

        T Temp<T>(T o) where T : Object { o.hideFlags = HideFlags.HideAndDontSave; _undo.Push(() => { if (o != null) Destroy(o); }); return o; }
        void Apply()
        {
            if (Applied) return; Applied = true; if (TownSunLight.Find() != null) _sun = TownSunLight.Find().GetComponent<Light>(); if (_sun == null) _sun = RenderSettings.sun; if (_sun != null) { var s = _sun; float i0 = s.intensity, k0 = s.colorTemperature; var q0 = s.transform.rotation; _undo.Push(() => { if (s != null) { s.intensity = i0; s.colorTemperature = k0; s.transform.rotation = q0; } }); Sun(); }
            var m0 = RenderSettings.ambientMode; var p0 = RenderSettings.ambientProbe; Color a0 = RenderSettings.ambientSkyColor, a1 = RenderSettings.ambientEquatorColor, a2 = RenderSettings.ambientGroundColor; var sky0 = RenderSettings.skybox; _undo.Push(() => { RenderSettings.ambientMode = m0; if (m0 == AmbientMode.Custom) RenderSettings.ambientProbe = p0; else { RenderSettings.ambientSkyColor = a0; RenderSettings.ambientEquatorColor = a1; RenderSettings.ambientGroundColor = a2; } RenderSettings.skybox = sky0; }); Ambient(); if (sky != null) RenderSettings.skybox = sky;
            var p = Temp(ScriptableObject.CreateInstance<VolumeProfile>()); void Put<T>(VolumeParameter<T> q, T v) { q.overrideState = true; q.value = v; } var ca = _tone = Temp(p.Add<ColorAdjustments>()); Put(ca.postExposure, exposure); Put(ca.contrast, contrast); Put(ca.saturation, saturation); Put(ca.colorFilter, filter); var wb = Temp(p.Add<WhiteBalance>()); Put(wb.temperature, 0f); Put(wb.tint, 0f); var sm = Temp(p.Add<ShadowsMidtonesHighlights>()); Put(sm.shadows, shadows); Put(sm.midtones, midtones); Put(sm.highlights, highlights); Put(sm.shadowsEnd, 0.3f); Put(sm.highlightsStart, 0.8f); var bl = Temp(p.Add<Bloom>()); Put(bl.threshold, bloomThreshold); Put(bl.intensity, bloomIntensity); Put(bl.scatter, bloomScatter); Put(bl.tint, bloomTint);
            var go = Temp(new GameObject("日没直後の画面効果")); var vol = go.AddComponent<Volume>(); vol.isGlobal = true; vol.priority = 110f; vol.sharedProfile = p;
            for (int i = 0; i < transform.childCount; i++) { var c = transform.GetChild(i).gameObject; c.SetActive(true); _undo.Push(() => { if (c != null) c.SetActive(false); }); } if (tower != null && lanternSlot >= 0) { _b ??= new MaterialPropertyBlock(); _b.SetColor(EmId, lantern); tower.SetPropertyBlock(_b, lanternSlot); var t = tower; int k = lanternSlot; _undo.Push(() => { if (t != null) t.SetPropertyBlock(null, k); }); } _undo.Push(() => Shader.SetGlobalFloat(OnId, 0f)); LateUpdate();
        }
        void Remove() { if (!Applied) return; Applied = false; while (_undo.Count > 0) { try { _undo.Pop()(); } catch (System.Exception e) { Debug.LogException(e); } } }

        /// <summary>環境の光：全体の色に、向きごとの色を足す（球面調和）。日の当たらない岩の面にも、向きの違いが出る。</summary>
        void Ambient()
        {
            var h = new SphericalHarmonicsL2(); h.AddAmbientLight(ambientAll); Vector3 sun = Quaternion.Euler(-14f, lightAzimuth, 0f) * Vector3.forward, left = Quaternion.Euler(-25f, sunAzimuth + 215f, 0f) * Vector3.forward; h.AddDirectionalLight(Vector3.up, fromUp, 1f); h.AddDirectionalLight(sun, fromSun, 1f); h.AddDirectionalLight(left, fromLeft, 1f); h.AddDirectionalLight(Vector3.down, fromDown, 1f); RenderSettings.ambientMode = AmbientMode.Custom; RenderSettings.ambientProbe = h;
        }

        void LateUpdate()
        {
            if (!Applied) return; if (_clock == null) _clock = FindFirstObjectByType<CapeSeaClock>(); if (_walk == null) _walk = FindFirstObjectByType<CapeWalker>(); float t = _clock != null ? (_clock.Hold >= 0f ? _clock.Hold : _clock.Now) : Time.time; var cam = _walk != null && _walk.cam != null ? _walk.cam : Camera.main; if (cam == null) return; bool third = _walk != null && _walk.ThirdPerson;
            // 空の向き：固定アングルでは、水平線が画面の horizon の高さに来るように、見る線を起こす
            float pitch = Mathf.DeltaAngle(0f, cam.transform.eulerAngles.x), up = Mathf.Atan((horizon - 0.5f) * 2f * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad)) * Mathf.Rad2Deg; var right = Vector3.ProjectOnPlane(cam.transform.right, Vector3.up).normalized; Shader.SetGlobalMatrix(TurnId, Matrix4x4.Rotate(third ? Quaternion.identity : Quaternion.AngleAxis(-(pitch - up), right)));
            float a = sunAzimuth * Mathf.Deg2Rad, r = third ? sunSize.y : sunSize.x; Shader.SetGlobalVector(SunId, new Vector4(Mathf.Sin(a), Mathf.Cos(a), r, r * sunSink)); var hz = third ? hazeThird : hazeFixed; Vector3 eye = cam.transform.position, fwd = cam.transform.forward; bool moved = !third && _walk != null && !_walk.AtHome; if (!third && (moved || hazeEye != Vector3.zero)) { float dz = Vector3.Dot(fwd, (hazeEye != Vector3.zero ? hazeEye : _walk.HomeEye) - eye); hz.x += dz; hz.y += dz; hz.z += dz; } Shader.SetGlobalVector(HazeId, hz); { Vector3 slide = moved ? eye - _walk.HomeEye : Vector3.zero; float back = moved ? Vector3.Dot(fwd, new Vector3(pathFrom.x, 0f, pathFrom.y) - eye) : 1f; Shader.SetGlobalVector(BackId, new Vector4(fwd.x, fwd.y, fwd.z, Mathf.Max(0.5f, back))); Shader.SetGlobalVector(SlideId, new Vector4(slide.x, slide.y, slide.z, moved ? 1f : 0f)); } Shader.SetGlobalVector(HazeAId, new Vector4(haze.x, haze.y, haze.z, third ? 0f : farSkew));
            float Mist(float n) => 1f - Mathf.Pow(1f - Mathf.Clamp01(haze.z), n * 13.6f / Mathf.Max(1f, hazeFixed.x)); Shader.SetGlobalVector(FarId, new Vector4(third ? farScale.y : farScale.x, third ? farLong.y : farLong.x, Mist(farHaze.x), Mist(farHaze.y))); Shader.SetGlobalVector(Far2Id, new Vector4(third ? farEnd.y : farEnd.x, 0f, 0f, 0f));
            // 水と光の道
            Shader.SetGlobalFloat(OnId, 1f); Shader.SetGlobalVector(WaterId, water); Shader.SetGlobalVector(PathId, new Vector4(pathFrom.x, pathFrom.y, -Mathf.Sin(a), -Mathf.Cos(a))); Shader.SetGlobalVector(PathWId, new Vector4(path.x * pathWide, path.y, path.z, path.w)); Shader.SetGlobalVector(P0Id, pathInner); Shader.SetGlobalVector(P1Id, pathOuter);
            // 灯台の光の帯
            Shader.SetGlobalFloat(BeamId, beamFront);
            BeamYaw = Mathf.Repeat(turnStart + 360f * t / Mathf.Max(1f, turnSeconds) + (_clock != null && _clock.Hold >= 0f ? 0f : _slip), 360f); BeamPower = 1f; if (beam != null) { beam.rotation = Quaternion.Euler(beamDown, BeamYaw, 0f); float face = Vector3.Dot(beam.forward, (cam.transform.position - beam.position).normalized); BeamPower = Mathf.Lerp(1f, beamFade.z, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(beamFade.x, beamFade.y, face))); }
            Shader.SetGlobalVector(ViewId, new Vector4(third ? skyScale.y : skyScale.x, Mathf.Max(1f, Mathf.Round(skyDot * cam.pixelHeight / 720f)), t, BeamPower));
        }
    }
}
