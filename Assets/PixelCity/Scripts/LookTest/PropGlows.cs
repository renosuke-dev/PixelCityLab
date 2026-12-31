using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace PixelCity.LookTest
{
    /// <summary>
    /// 2026-12-09 塊C：明かりのある設備の光の輪（自動販売機、信号機、バス停、店の看板、店の窓、玄関の灯り、動く車のライト）。
    /// - 点け消し：街灯と同じ決まり（LampLights と同じく、街灯の灯具のマテリアルの発光の強さから点き具合 0〜1 を求める）。雨・くもりの夜は光の輪を少し大きく淡く。
    /// - 光の輪の板は、URP 標準の Particles/Unlit（足し合わせ）。面に重ねる四角い板（面の前 0.012）、カメラを向く丸い板、地面の明かり（水平の板）。
    /// - 信号機：点いている灯（マテリアルの名前が …On）の位置の板だけを表示する（街の暮らしでは、信号の切り替えに付いていく）。
    /// - 車のライト：街の暮らしの車（TownLifeDriver の CarViews）に、前の2つ（白っぽい）・後ろの2つ（赤）と、前の路面の明かりを付ける（止まった車には付けない）。
    /// - 本物の光源（Point Light）：lights に入れた物だけ（★重さを見て決めた物）。
    /// - 切り替え（再生中）：K＝設備の光の輪（光源を含む）を全部 入／切。
    /// </summary>
    [ExecuteAlways]
    public class PropGlows : MonoBehaviour
    {
        [System.Serializable]
        public class Item
        {
            public string kind;
            public Renderer halo;
            public Color color = Color.white;
            [Tooltip("カメラを向く丸い板（信号機・玄関の灯り）")] public bool faceCamera;
            [Tooltip("信号機：この Renderer の submesh のマテリアルの名前が On で終わるときだけ点く")] public Renderer signal;
            public int signalSubmesh = -1;
            [Tooltip("光る面の外向き（撮影の向きに使う）")] public Vector3 faceNormal;
        }

        public Material lampMaterial;
        public float refEmission = 1f;
        public List<Item> items = new List<Item>();
        public Light[] lights = new Light[0];
        [Tooltip("光の輪と一緒に入切する形（玄関の壁の灯り）")] public Renderer[] fixtures = new Renderer[0];
        [Tooltip("夜だけ表示する物（学校の昇降口と職員室の明かり。2026-12-09 塊F）。点く時刻は街灯と同じ")] public Renderer[] nightOnly = new Renderer[0];
        public float[] lightIntensity = new float[0];
        public bool on = true;
        [Header("動く車のライト")]
        public bool carLights = true;
        public Material carHaloMaterial, carFloorMaterial;
        public Color headColor = new Color(1f, 0.93f, 0.78f), tailColor = new Color(1f, 0.16f, 0.1f);
        public float Level { get; private set; }

        MaterialPropertyBlock _mpb;
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        readonly Dictionary<Transform, Renderer[]> _carRigs = new Dictionary<Transform, Renderer[]>();

        void OnEnable() { RenderPipelineManager.beginCameraRendering += OnCam; }
        void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= OnCam;
            foreach (var kv in _carRigs) foreach (var r in kv.Value) if (r != null) DestroyImmediate(r.gameObject);
            _carRigs.Clear();
        }

        float ComputeLevel()
        {
            if (lampMaterial == null || refEmission <= 0f) return 0f;
            var c = lampMaterial.GetColor("_EmissionColor");
            float lv = Mathf.Clamp01(Mathf.Max(c.r, Mathf.Max(c.g, c.b)) / refEmission);
            if (!Application.isPlaying && TownSunLight.AllowEditOverride)
            {
                var mark = TownSunLight.Find();
                if (mark != null && TownSun.At(mark.hour).lamps < 0.01f) lv = 0f;
            }
            return lv;
        }

        float Haze()
        {
            var ll = SceneFind.First<LampLights>(); // 2026-12-11 軽くする：再生中は答えを覚える
            if (ll == null) return 0f;
            if (!ll.hazeFromWeather || !Application.isPlaying) return ll.haze;
            var d = SceneFind.First<PixelCity.Behavior.TownLifeDriver>(); // 2026-12-11 軽くする
            if (d == null || d.Town == null || d.Town.Weather == null) return ll.haze;
            var w = d.Town.Weather.At(d.Town.Time);
            return w == PixelCity.Behavior.WeatherKind.Rain ? 1f : w == PixelCity.Behavior.WeatherKind.Cloudy ? 0.5f : 0f;
        }

        static bool SignalOn(Item it)
        {
            if (it.signal == null || it.signalSubmesh < 0) return true;
            var mats = it.signal.sharedMaterials;
            return it.signalSubmesh < mats.Length && mats[it.signalSubmesh] != null && mats[it.signalSubmesh].name.EndsWith("On");
        }

        public void Apply(Camera cam)
        {
            Level = on ? ComputeLevel() : 0f;
            float hz = Haze();
            _mpb ??= new MaterialPropertyBlock();
            for (int i = 0; i < lights.Length; i++)
            {
                var l = lights[i]; if (l == null) continue;
                l.enabled = Level > 0.001f;
                l.intensity = (i < lightIntensity.Length ? lightIntensity[i] : 0.5f) * Level;
            }
            foreach (var f in fixtures) if (f != null) f.enabled = on;
            foreach (var f in nightOnly) if (f != null) f.enabled = Level > 0.001f;
            foreach (var it in items)
            {
                var h = it.halo; if (h == null) continue;
                bool vis = Level > 0.001f && SignalOn(it);
                h.enabled = vis;
                if (!vis) continue;
                var col = it.color * Level * (1f - 0.25f * hz); col.a = 1f;
                h.GetPropertyBlock(_mpb); _mpb.SetColor(BaseColor, col); h.SetPropertyBlock(_mpb);
                if (it.faceCamera && cam != null) h.transform.rotation = cam.transform.rotation;
            }
            if (Application.isPlaying && carLights) ApplyCars(cam, hz);
        }

        void ApplyCars(Camera cam, float hz)
        {
            var d = SceneFind.First<PixelCity.Behavior.TownLifeDriver>(); // 2026-12-11 軽くする
            if (d == null || carHaloMaterial == null) return;
            var views = d.CarViews;
            for (int i = 0; i < views.Count; i++)
            {
                var car = views[i]; if (car == null) continue;
                if (!_carRigs.TryGetValue(car, out var rs)) { rs = BuildCarRig(car); _carRigs[car] = rs; }
                bool vis = Level > 0.001f && car.gameObject.activeInHierarchy;
                for (int k = 0; k < rs.Length; k++)
                {
                    var r = rs[k]; if (r == null) continue;
                    r.enabled = vis; if (!vis) continue;
                    var baseCol = k < 2 ? headColor * 0.9f : k < 4 ? tailColor * 0.7f : headColor * 0.45f;
                    var col = baseCol * Level * (1f - 0.25f * hz); col.a = 1f;
                    r.GetPropertyBlock(_mpb); _mpb.SetColor(BaseColor, col); r.SetPropertyBlock(_mpb);
                    if (k < 4 && cam != null) r.transform.rotation = cam.transform.rotation;
                }
            }
        }

        /// <summary>車の形の大きさ（Renderer の外枠）から、前の2つ・後ろの2つのライトと、前の路面の明かりを作る（車の子。保存しない）。</summary>
        Renderer[] BuildCarRig(Transform car)
        {
            var rends = car.GetComponentsInChildren<MeshRenderer>();
            var b = new Bounds(car.position, Vector3.zero); bool first = true;
            foreach (var r in rends) { var mf = r.GetComponent<MeshFilter>(); if (mf == null || mf.sharedMesh == null || r.GetComponent<PixelCity.VehicleMirror>() != null) continue; /* 2026-12-09：ドアミラーは外枠に入れない */ var lb = mf.sharedMesh.bounds; var w = TransformBounds(car, r.transform, lb); if (first) { b = w; first = false; } else b.Encapsulate(w); }
            // b は車のローカル座標（前＝+Z）
            var quad = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            var list = new List<Renderer>();
            Renderer Make(string name, Vector3 local, float size, Material m, bool floor, Vector2 floorSize)
            {
                var g = new GameObject(name) { hideFlags = HideFlags.DontSave };
                g.transform.SetParent(car, false);
                g.transform.localPosition = local;
                if (floor) { g.transform.localRotation = Quaternion.LookRotation(Vector3.down, Vector3.forward); g.transform.localScale = new Vector3(floorSize.x, floorSize.y, 1f); }
                else g.transform.localScale = Vector3.one * size;
                g.AddComponent<MeshFilter>().sharedMesh = quad;
                var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
                return r;
            }
            float hy = b.min.y + b.size.y * 0.32f, hx = b.extents.x * 0.72f, fz = b.max.z + 0.02f, bz = b.min.z - 0.02f;
            float s = Mathf.Clamp(b.size.x * 0.55f, 0.12f, 0.3f);
            list.Add(Make("ライト（前・左）", new Vector3(-hx, hy, fz), s, carHaloMaterial, false, default));
            list.Add(Make("ライト（前・右）", new Vector3(hx, hy, fz), s, carHaloMaterial, false, default));
            list.Add(Make("ライト（後ろ・左）", new Vector3(-hx, hy, bz), s * 0.7f, carHaloMaterial, false, default));
            list.Add(Make("ライト（後ろ・右）", new Vector3(hx, hy, bz), s * 0.7f, carHaloMaterial, false, default));
            if (carFloorMaterial != null)
                list.Add(Make("ライト（前の路面）", new Vector3(0f, b.min.y + 0.015f, b.max.z + 0.55f), 0f, carFloorMaterial, true, new Vector2(b.size.x * 1.3f, 1.1f)));
            return list.ToArray();
        }

        static Bounds TransformBounds(Transform root, Transform t, Bounds lb)
        {
            var m = root.worldToLocalMatrix * t.localToWorldMatrix;
            var c = m.MultiplyPoint3x4(lb.center); var e = lb.extents;
            var ax = m.MultiplyVector(new Vector3(e.x, 0, 0)); var ay = m.MultiplyVector(new Vector3(0, e.y, 0)); var az = m.MultiplyVector(new Vector3(0, 0, e.z));
            var ext = new Vector3(Mathf.Abs(ax.x) + Mathf.Abs(ay.x) + Mathf.Abs(az.x), Mathf.Abs(ax.y) + Mathf.Abs(ay.y) + Mathf.Abs(az.y), Mathf.Abs(ax.z) + Mathf.Abs(ay.z) + Mathf.Abs(az.z));
            return new Bounds(c, ext * 2f);
        }

        void OnCam(ScriptableRenderContext ctx, Camera cam) => Apply(cam);

        void Update()
        {
            if (!Application.isPlaying) return;
            var kb = Keyboard.current; if (kb == null) return;
            if (kb.kKey.wasPressedThisFrame && !LampLights.CapeScene) on = !on; // 岬のシーンでは、何もしない（2026-12-31）
        }
    }
}
