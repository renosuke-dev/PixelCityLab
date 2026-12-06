using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace PixelCity.Behavior
{
    /// <summary>
    /// 実験B（B-1）のシーン BehaviorLab を作る処理と、行動の記録（Docs）を書き出す処理。
    /// 標準のシーン（GraphicsLab）には触れない（別のシーンとして足し、保存して閉じる）。
    /// </summary>
    public static class BehaviorLabBuilder
    {
        public const string ScenePath = "Assets/PixelCity/Scenes/BehaviorLab.unity";
        const string MaterialFolder = "Assets/PixelCity/Behavior/Materials";
        public const ulong RecordSeed = 20261207;
        public const int RecordDays = 2;

        [MenuItem("PixelCity/実験B/BehaviorLab シーンを作り直す")]
        public static void BuildScene()
        {
            var previousActive = SceneManager.GetActiveScene();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            SceneManager.SetActiveScene(scene);
            try
            {
                var ground = LoadOrCreateMaterial("M_BL_Ground", new Color(0.30f, 0.31f, 0.30f));
                var sidewalk = LoadOrCreateMaterial("M_BL_Sidewalk", new Color(0.62f, 0.62f, 0.60f));
                var building = LoadOrCreateMaterial("M_BL_Building", new Color(0.78f, 0.78f, 0.76f));
                var resident = LoadOrCreateMaterial("M_BL_Resident", new Color(0.24f, 0.24f, 0.26f));

                // 光（灰色の箱が見分けられればよい。夕方の光にはしない）
                var lightGo = new GameObject("Directional Light");
                var light = lightGo.AddComponent<Light>();
                light.type = LightType.Directional;
                light.intensity = 1.2f;
                light.shadows = LightShadows.Soft;
                lightGo.transform.rotation = Quaternion.Euler(55f, -35f, 0f);
                RenderSettings.ambientMode = AmbientMode.Trilight;
                RenderSettings.ambientSkyColor = new Color(0.62f, 0.64f, 0.68f);
                RenderSettings.ambientEquatorColor = new Color(0.45f, 0.45f, 0.45f);
                RenderSettings.ambientGroundColor = new Color(0.25f, 0.25f, 0.25f);

                var camera = CreateCameraRig();

                var world = LabLayout.CreateWorld();
                BehaviorLabGeometry.Build(world, null, ground, sidewalk, building);

                var lab = new GameObject("BehaviorLab");
                var driver = lab.AddComponent<BehaviorLabDriver>();
                driver.residentMaterial = resident;
                var overlay = lab.AddComponent<BehaviorLabOverlay>();
                overlay.targetCamera = camera;

                EditorSceneManager.SaveScene(scene, ScenePath);
            }
            finally
            {
                if (previousActive.IsValid()) SceneManager.SetActiveScene(previousActive);
                EditorSceneManager.CloseScene(scene, true);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("BehaviorLab シーンを作りました：" + ScenePath);
        }

        /// <summary>実験Aと同じ CameraRig（回転・ズーム・パン）を使う。型は実験Aのアセンブリにあるので、名前で探して付ける。</summary>
        static Camera CreateCameraRig()
        {
            var rigGo = new GameObject("CameraRig");
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            camGo.transform.SetParent(rigGo.transform, false);
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 300f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.20f, 0.21f, 0.23f);
            camGo.AddComponent<UniversalAdditionalCameraData>();
            camGo.AddComponent<AudioListener>();

            var rigType = Type.GetType("PixelCity.CameraRig, Assembly-CSharp");
            if (rigType == null)
            {
                Debug.LogWarning("CameraRig が見つからないため、固定のカメラにしました");
                camGo.transform.SetPositionAndRotation(new Vector3(0f, 22f, -16f), Quaternion.Euler(54f, 0f, 0f));
                return cam;
            }

            var rig = rigGo.AddComponent(rigType);
            var so = new SerializedObject(rig);
            so.FindProperty("targetCamera").objectReferenceValue = cam;
            void Preset(string name, float fov, float pitch, float distance)
            {
                var p = so.FindProperty(name);
                p.FindPropertyRelative("orthographic").boolValue = false;
                p.FindPropertyRelative("fieldOfView").floatValue = fov;
                p.FindPropertyRelative("pitch").floatValue = pitch;
                p.FindPropertyRelative("distance").floatValue = distance;
            }
            // L1：全体（16マス四方）が入る。L2：区画1つほど
            Preset("overview", 30f, 62f, 36f);
            Preset("street", 30f, 35f, 14f);
            so.FindProperty("homeFocus").vector3Value = new Vector3(0f, 0f, -1.2f);
            so.FindProperty("homeYaw").floatValue = 0f;
            so.FindProperty("yaw").floatValue = 0f;
            so.FindProperty("zoom").floatValue = 0f;
            so.ApplyModifiedPropertiesWithoutUndo();
            rigGo.transform.position = new Vector3(0f, 0f, -1.2f);
            rigType.GetMethod("Apply")?.Invoke(rig, null);
            return cam;
        }

        static Material LoadOrCreateMaterial(string name, Color color)
        {
            string path = MaterialFolder + "/" + name + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat != null)
            {
                mat.SetColor("_BaseColor", color);
                EditorUtility.SetDirty(mat);
                return mat;
            }
            if (!AssetDatabase.IsValidFolder(MaterialFolder)) AssetDatabase.CreateFolder("Assets/PixelCity/Behavior", "Materials");
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Smoothness", 0.1f);
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        // ------------------------------------------------------------------

        /// <summary>行動の記録（同じ種で2日分）を Docs に書き出す。テストと同じ BehaviorRecord を使う。</summary>
        [MenuItem("PixelCity/実験B/行動の記録を書き出す（Docs）")]
        public static string WriteRecord()
        {
            string date = DateTime.Now.ToString("yyyyMMdd");
            var rec = BehaviorRecord.Run(RecordSeed, RecordDays);
            string root = Directory.GetParent(Application.dataPath).FullName;
            string path = Path.Combine(root, "Docs", "B-1_行動の記録_" + date + ".md");
            string md = rec.ToMarkdown("実験B B-1 行動の記録（" + date + "）",
                DateTime.Now.ToString("yyyy-MM-dd") + "、Claude Code。Unity のメニュー「PixelCity → 実験B → 行動の記録を書き出す（Docs）」で作り直せる（テストと同じコード）");
            File.WriteAllText(path, md, new UTF8Encoding(false));
            Debug.Log("行動の記録を書き出しました：" + path);
            return path;
        }
    }
}
