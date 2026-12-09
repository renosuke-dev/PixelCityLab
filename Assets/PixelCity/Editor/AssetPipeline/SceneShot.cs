using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 撮影の補助（2026-12-07 Phase 2 塊A）。編集中（再生していない状態）に、シーンのカメラを RenderTexture へ描いて PNG にする。
    /// - 1280×720 の画面と同じ大きさで描く。MSAA の縁で透明度が1未満になるので、透明度は255にそろえる。
    /// - 編集中は風が止まっている（PixelWind の強さ0）ので、どの撮影も同じ風の位相（止まった状態）になる。
    /// - Gameビューの画面とは、色が 1〜4/255 違うことがある（記録あり）。候補どうしは同じ方法で撮るので比べられる。
    /// </summary>
    public static class SceneShot
    {
        public const int Width = 1280;
        public const int Height = 720;

        public static Camera MainCamera()
        {
            var rig = UnityEngine.Object.FindFirstObjectByType<CameraRig>();
            if (rig != null && rig.TargetCamera != null) return rig.TargetCamera;
            if (Camera.main != null) return Camera.main;
            throw new InvalidOperationException("カメラが見つかりません");
        }

        /// <summary>カメラを描いて、画素（左下から、RGBA32）を返す。</summary>
        public static Color32[] Render(Camera cam, int w = Width, int h = Height)
        {
            var desc = new RenderTextureDescriptor(w, h, RenderTextureFormat.ARGB32, 24) { msaaSamples = 1, sRGB = true }; // sRGB にしないと、直線の値のまま読み出して暗い画像になる
            var rt = RenderTexture.GetTemporary(desc);
            var prevTarget = cam.targetTexture;
            var prevActive = RenderTexture.active;
            try
            {
                cam.targetTexture = rt;
                PixelCity.Air.AirFog.Prepare(cam); // 2026-12-09：遠くのかすみの候補があるシーンでは、このカメラの位置で霧の値を入れてから描く
                cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                tex.Apply();
                var px = tex.GetPixels32();
                UnityEngine.Object.DestroyImmediate(tex);
                for (int i = 0; i < px.Length; i++) px[i].a = 255;
                return px;
            }
            finally
            {
                cam.targetTexture = prevTarget;
                RenderTexture.active = prevActive;
                RenderTexture.ReleaseTemporary(rt);
            }
        }

        public static void SavePng(Color32[] px, int w, int h, string path)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.SetPixels32(px);
            tex.Apply();
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
        }

        public static Color32[] Shot(string path, Camera cam = null, int w = Width, int h = Height)
        {
            cam ??= MainCamera();
            var px = Render(cam, w, h);
            if (path != null) SavePng(px, w, h, path);
            return px;
        }

        /// <summary>
        /// 一時的なカメラ（本番のカメラの複製。画面効果の設定も同じ）で、注視点・向き・俯角・距離・画角を指定して撮る。
        /// ボケの焦点は、その距離に合わせる（シーンの設定のアセットは変えない）。撮ったあとカメラは消す。
        /// </summary>
        public static Color32[] ShotView(string path, Vector3 focus, float yaw, float pitch, float distance, float fov, int w = Width, int h = Height)
        {
            var main = MainCamera();
            var go = UnityEngine.Object.Instantiate(main.gameObject);
            go.hideFlags = HideFlags.HideAndDontSave;
            foreach (var l in go.GetComponents<AudioListener>()) UnityEngine.Object.DestroyImmediate(l);
            try
            {
                var cam = go.GetComponent<Camera>();
                var rot = Quaternion.Euler(pitch, yaw, 0f);
                go.transform.SetPositionAndRotation(focus - rot * Vector3.forward * distance, rot);
                cam.fieldOfView = fov;
                cam.orthographic = false;
                using (OverrideFocus(distance)) return Shot(path, cam, w, h);
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }

        /// <summary>画面の明るさ（sRGB の値、0〜255。Rec.709 の重み）。</summary>
        public static float Luma(Color32 c) => 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;

        /// <summary>
        /// 対象の部分の範囲を求める：対象のマテリアルを、光の影響を受けない黒と白に置き換えて2回描き、差の大きい画素を対象とする。
        /// replace(material) で置き換え、replace(null) で元に戻す処理を渡す。
        /// </summary>
        public static bool[] Mask(Camera cam, Action<Material> replace, int w = Width, int h = Height)
        {
            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            var black = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            var white = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            black.SetColor("_BaseColor", Color.black);
            white.SetColor("_BaseColor", Color.white);
            try
            {
                replace(black);
                var a = Render(cam, w, h);
                replace(white);
                var b = Render(cam, w, h);
                var mask = new bool[w * h];
                for (int i = 0; i < mask.Length; i++) mask[i] = Luma(b[i]) - Luma(a[i]) > 100f;
                return mask;
            }
            finally
            {
                replace(null);
                UnityEngine.Object.DestroyImmediate(black);
                UnityEngine.Object.DestroyImmediate(white);
            }
        }

        [Serializable]
        public class RegionStats
        {
            public int pixels;
            public float mean, p10, p90, range, local;
        }

        /// <summary>
        /// 範囲の中の明るさ：平均、下から10%・90%の値と、その差（明暗の幅）、
        /// 細かな明暗（となりの画素との明るさの差の平均。右と上のとなりが両方とも範囲の中のときだけ数える）。
        /// </summary>
        public static RegionStats Stats(Color32[] px, bool[] mask, int w, int h)
        {
            var values = new List<float>();
            double localSum = 0; int localN = 0;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x;
                    if (!mask[i]) continue;
                    float l = Luma(px[i]);
                    values.Add(l);
                    if (x + 1 < w && mask[i + 1]) { localSum += Mathf.Abs(l - Luma(px[i + 1])); localN++; }
                    if (y + 1 < h && mask[i + w]) { localSum += Mathf.Abs(l - Luma(px[i + w])); localN++; }
                }
            var s = new RegionStats { pixels = values.Count };
            if (values.Count == 0) return s;
            values.Sort();
            double sum = 0; foreach (var v in values) sum += v;
            s.mean = (float)(sum / values.Count);
            s.p10 = values[(int)(values.Count * 0.10f)];
            s.p90 = values[Mathf.Min(values.Count - 1, (int)(values.Count * 0.90f))];
            s.range = s.p90 - s.p10;
            s.local = localN > 0 ? (float)(localSum / localN) : 0f;
            return s;
        }

        /// <summary>範囲がいちばん多く入る cw×ch の窓（画像の左上から数えた座標。8画素おきに探す）。</summary>
        public static RectInt BestWindow(bool[] mask, int w, int h, int cw, int ch)
        {
            // 左下からの配列を、左上からの積分画像にする
            var sat = new int[(w + 1) * (h + 1)];
            for (int yy = 0; yy < h; yy++)
            {
                int row = 0;
                int ySrc = h - 1 - yy;
                for (int x = 0; x < w; x++)
                {
                    row += mask[ySrc * w + x] ? 1 : 0;
                    sat[(yy + 1) * (w + 1) + x + 1] = sat[yy * (w + 1) + x + 1] + row;
                }
            }
            int best = -1; var r = new RectInt(0, 0, cw, ch);
            for (int y0 = 0; y0 + ch <= h; y0 += 8)
                for (int x0 = 0; x0 + cw <= w; x0 += 8)
                {
                    int s = sat[(y0 + ch) * (w + 1) + x0 + cw] - sat[y0 * (w + 1) + x0 + cw] - sat[(y0 + ch) * (w + 1) + x0] + sat[y0 * (w + 1) + x0];
                    if (s > best) { best = s; r = new RectInt(x0, y0, cw, ch); }
                }
            return r;
        }

        /// <summary>
        /// ボケの焦点を一時的に変える（近景を撮るときに、注視点までの距離に合わせる）。
        /// シーンの Volume に複製した設定を入れ、終わったら元の設定に戻す（設定のアセットは変えない）。
        /// </summary>
        public static IDisposable OverrideFocus(float distance) => OverrideProfile(copy =>
        {
            if (copy.TryGet<DepthOfField>(out var dof))
            {
                dof.focusDistance.overrideState = true;
                dof.focusDistance.value = distance;
            }
        });

        /// <summary>
        /// シーンの Volume に、画面効果の設定の複製を入れ、edit で書き換える。終わったら元の設定に戻す（設定のアセットは変えない）。
        /// 2026-12-08 重さの対策と作り込みの見本 塊A で OverrideFocus から分けた（時間帯の光の明るさの補正にも使う）。
        /// </summary>
        public static IDisposable OverrideProfile(Action<VolumeProfile> edit)
        {
            var volume = UnityEngine.Object.FindFirstObjectByType<Volume>();
            if (volume == null || volume.sharedProfile == null) return new Restore(null);
            var original = volume.sharedProfile;
            // 中身（効果ごとの設定）も1つずつ複製する（Instantiate だけでは中身はアセットと共有になり、アセットを書き換えてしまう）
            var copy = ScriptableObject.CreateInstance<VolumeProfile>();
            copy.hideFlags = HideFlags.HideAndDontSave;
            foreach (var c in original.components)
            {
                var cc = UnityEngine.Object.Instantiate(c);
                cc.hideFlags = HideFlags.HideAndDontSave;
                copy.components.Add(cc);
            }
            edit(copy);
            volume.sharedProfile = copy;
            return new Restore(() =>
            {
                volume.sharedProfile = original;
                foreach (var c in copy.components) UnityEngine.Object.DestroyImmediate(c);
                UnityEngine.Object.DestroyImmediate(copy);
            });
        }

        sealed class Restore : IDisposable
        {
            readonly Action _a;
            public Restore(Action a) => _a = a;
            public void Dispose() => _a?.Invoke();
        }
    }
}
