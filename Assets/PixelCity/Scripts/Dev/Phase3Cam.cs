using System;
using System.Linq;
using UnityEngine;
using PixelCity.LookTest;

namespace PixelCity.Dev
{
    /// <summary>
    /// 2026-12-24（指示：Phase 3 ビルドと計測と判定の材料）：判定で見る 10か所と、測る動き（回転 2通り・ズーム 1通り）の、カメラの置き方。
    /// 計測（GraphicsBench の -benchSet phase3）と、画像（SeasideBuildCheck の -seasideSet phase3）が、同じ道すじを使う。どちらも、起動の引数があるときだけ動く。
    /// - 止まった 10か所：F1、N の 45〜50（NewTownViews）、I の 7・11・12（PersonEyeViews）。
    /// - 回転_斜め上：N の 45（広場。俯角 30°・距離 30）のまま、右回りに 360°。
    /// - 回転_人の目線：噴水広場の真ん中に立って（地面から 0.375 マス＝1.5m）、俯角 2°・画角 45° で、360°見回す。
    /// - ズーム：N の 45 のカメラから、I の 11 の目の位置まで、まっすぐ近づく（N の 45 の画面で見えている所へ下りるので、建物を通らない）。残りの距離は、同じ割合で縮める。向き・画角は、途中（0.35）から終わりまでかけて、I の 11 に合わせる。
    /// </summary>
    public class Phase3Cam
    {
        public const string RotOblique = "回転_斜め上", RotEye = "回転_人の目線", Zoom = "ズーム";
        public static readonly string[] Stills = { "F1", "N45", "N46", "N47", "N48", "N49", "N50", "I7", "I11", "I12" };
        public static readonly string[] Names = Stills.Concat(new[] { RotOblique, RotEye, Zoom }).ToArray();
        /// <summary>噴水広場の真ん中（SeasidePlan の S07）の、目の位置。</summary>
        static readonly Vector3 PlazaEye = new Vector3(78.145f, 0.119f + 0.375f, 67.531f);

        readonly NewTownViews _views; readonly PersonEyeViews _eye; readonly CameraRig _rig; string _now;
        public bool Ready => _views != null && _eye != null && _rig != null;

        public Phase3Cam()
        {
            _views = UnityEngine.Object.FindFirstObjectByType<NewTownViews>(); _eye = UnityEngine.Object.FindFirstObjectByType<PersonEyeViews>(); _rig = _views != null ? _views.rig : null;
        }

        /// <summary>名前の動きの、u（0〜1）の所にカメラを置く。止まった所は、名前が変わったときに 1回だけ置く。</summary>
        public void Pose(string name, float u)
        {
            if (!Ready) return;
            if (name != _now)
            {
                _now = name; _eye.Exit(); _rig.enabled = true; _views.dof = PersonDof.なし;
                if (name == "F1") _views.Set(0);
                else if (name[0] == 'N') _views.Set(int.Parse(name.Substring(1)) - 1);
                else if (name[0] == 'I') _eye.Enter(int.Parse(name.Substring(1)) - 1);
                else { _views.Set(44); if (name != RotOblique) _rig.enabled = false; }
            }
            if (name == RotOblique) { _rig.yaw = _views.views[44].yaw + 360f * u; _rig.Apply(); }
            else if (name == RotEye) Set(PlazaEye, 2f, 45f + 360f * u, _eye.fieldOfView);
            else if (name == Zoom) ZoomPose(u);
        }

        void Set(Vector3 p, float pitch, float yaw, float fov) { var c = _rig.TargetCamera; c.orthographic = false; c.transform.SetPositionAndRotation(p, Quaternion.Euler(pitch, yaw, 0f)); c.fieldOfView = fov; }

        void ZoomPose(float u)
        {
            var a = _views.views[44]; var b = _eye.points[10]; var from = a.focus - Quaternion.Euler(a.pitch, a.yaw, 0f) * Vector3.forward * a.distance;
            // 残りの距離：始めの距離から 0.5 マスまで同じ割合で縮め、その 0.5 を引いて、終わりで 0 にする
            float d0 = Vector3.Distance(from, b.eye), k = 0.5f, r = (Mathf.Exp(Mathf.Lerp(Mathf.Log(d0 + k), Mathf.Log(k), u)) - k) / d0;
            float s = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.35f, 1f, u));
            Set(Vector3.Lerp(b.eye, from, r), Mathf.Lerp(a.pitch, b.pitch, s), Mathf.LerpAngle(a.yaw, b.yaw, s), Mathf.Lerp(a.fov, _eye.fieldOfView, s));
        }
    }
}
