using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-11（海辺の町 段2）：新しい建物と設備の形を組む道具。PixelMeshBuilder（建物と同じ。1マス＝128ドット、繰り返す絵は UV を絵の画素数から決める）の上に、
    /// 箱・切妻の屋根・片流れの屋根・円柱（灯台。UV は円周に沿って等間隔）・絵を貼る板（窓・看板）・帯（走路の線）を足す。
    /// 材質は作るときに並べて渡す（並びの番号＝サブメッシュ）。部品の絵（sprite）は UV 0〜1 で貼る。
    /// </summary>
    public sealed class Dan2Kit
    {
        public readonly Material[] mats; public readonly PixelMeshBuilder b; readonly bool[] sprite;
        public Dan2Kit(params Material[] ms)
        {
            mats = ms; b = new PixelMeshBuilder(ms.Length); sprite = new bool[ms.Length];
            for (int i = 0; i < ms.Length; i++) b.SetUvScale(i, ms[i] != null ? PixelAssetUtil.UvScaleFor(ms[i]) : Vector2.one);
        }
        /// <summary>この材質は部品の絵（UV 0〜1。倍率なし）。</summary>
        public Dan2Kit Sprite(params int[] subs) { foreach (var s in subs) { sprite[s] = true; b.SetUvScale(s, Vector2.one); } return this; }

        public void Box(int m, Vector3 min, Vector3 max, BoxFaces f = BoxFaces.All) => b.AddBox(m, min, max, f);
        public void BoxC(int m, Vector3 c, Vector3 size, BoxFaces f = BoxFaces.All) => b.AddBox(m, c - size * 0.5f, c + size * 0.5f, f);

        /// <summary>軸に沿わない箱（a→b の線を中心に、太さ w×h。走路の縁石・柵の横木など）。上と横の4面と両端。</summary>
        public void Beam(int m, Vector3 a, Vector3 c, float w, float h)
        {
            var d = c - a; float len = d.magnitude; if (len < 1e-5f) return; var f = d / len;
            var side = Vector3.Cross(Vector3.up, f); if (side.sqrMagnitude < 1e-6f) side = Vector3.right; side.Normalize(); var up = Vector3.Cross(f, side).normalized;
            var hw = side * (w * 0.5f); var hh = up * (h * 0.5f);
            Vector3 P(Vector3 o, float sx, float sy) => o + hw * sx + hh * sy;
            void Q(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector3 n, float u1, float v1) => b.AddQuad(m, p0, p1, p2, p3, new Vector2(0, 0), new Vector2(0, v1), new Vector2(u1, v1), new Vector2(u1, 0), n);
            Q(P(a, -1, 1), P(c, -1, 1), P(c, 1, 1), P(a, 1, 1), up, len, w);
            Q(P(a, -1, -1), P(c, -1, -1), P(c, -1, 1), P(a, -1, 1), -side, len, h);
            Q(P(a, 1, 1), P(c, 1, 1), P(c, 1, -1), P(a, 1, -1), side, len, h);
            Q(P(a, -1, -1), P(a, 1, -1), P(c, 1, -1), P(c, -1, -1), -up, w, len);
            Q(P(a, -1, -1), P(a, -1, 1), P(a, 1, 1), P(a, 1, -1), -f, h, w);
            Q(P(c, 1, -1), P(c, 1, 1), P(c, -1, 1), P(c, -1, -1), f, h, w);
        }

        /// <summary>切妻の屋根（棟は X 向き）。x0〜x1、z0〜z1 の上、軒の高さ y0、棟の高さ y1。厚み t の板（上面・軒先・妻の三角の小口）。</summary>
        public void Gable(int roof, int trim, float x0, float x1, float z0, float z1, float y0, float y1, float t = 0.03125f)
        {
            float zm = (z0 + z1) * 0.5f; var nf = new Vector3(0, z1 - zm, -(y1 - y0)).normalized; var nb = new Vector3(0, z1 - zm, (y1 - y0)).normalized;
            nf = new Vector3(0, nf.y, -Mathf.Abs(nf.z)); nb = new Vector3(0, nb.y, Mathf.Abs(nb.z));
            float slope = Mathf.Sqrt((zm - z0) * (zm - z0) + (y1 - y0) * (y1 - y0));
            b.AddQuad(roof, new Vector3(x0, y0 + t, z0), new Vector3(x0, y1 + t, zm), new Vector3(x1, y1 + t, zm), new Vector3(x1, y0 + t, z0), new Vector2(x0, 0), new Vector2(x0, slope), new Vector2(x1, slope), new Vector2(x1, 0), nf);
            b.AddQuad(roof, new Vector3(x1, y0 + t, z1), new Vector3(x1, y1 + t, zm), new Vector3(x0, y1 + t, zm), new Vector3(x0, y0 + t, z1), new Vector2(-x1, 0), new Vector2(-x1, slope), new Vector2(-x0, slope), new Vector2(-x0, 0), nb);
            // 下面（軒裏）
            b.AddQuad(trim, new Vector3(x1, y0, z0), new Vector3(x1, y1, zm), new Vector3(x0, y1, zm), new Vector3(x0, y0, z0), Vector2.zero, new Vector2(0, slope), new Vector2(x1 - x0, slope), new Vector2(x1 - x0, 0), -nb);
            b.AddQuad(trim, new Vector3(x0, y0, z1), new Vector3(x0, y1, zm), new Vector3(x1, y1, zm), new Vector3(x1, y0, z1), Vector2.zero, new Vector2(0, slope), new Vector2(x1 - x0, slope), new Vector2(x1 - x0, 0), -nf);
            // 軒先の小口と、妻の小口（破風）
            b.AddQuad(trim, new Vector3(x0, y0, z0), new Vector3(x0, y0 + t, z0), new Vector3(x1, y0 + t, z0), new Vector3(x1, y0, z0), Vector2.zero, new Vector2(0, t), new Vector2(x1 - x0, t), new Vector2(x1 - x0, 0), Vector3.back);
            b.AddQuad(trim, new Vector3(x1, y0, z1), new Vector3(x1, y0 + t, z1), new Vector3(x0, y0 + t, z1), new Vector3(x0, y0, z1), Vector2.zero, new Vector2(0, t), new Vector2(x1 - x0, t), new Vector2(x1 - x0, 0), Vector3.forward);
            foreach (float x in new[] { x0, x1 })
            {
                var n = x == x0 ? Vector3.left : Vector3.right;
                b.AddQuadFacing(trim, new Vector3(x, y0, z0), new Vector3(x, y0 + t, z0), new Vector3(x, y1 + t, zm), new Vector3(x, y1, zm), Vector2.zero, new Vector2(0, t), new Vector2(slope, t), new Vector2(slope, 0), n);
                b.AddQuadFacing(trim, new Vector3(x, y0, z1), new Vector3(x, y1, zm), new Vector3(x, y1 + t, zm), new Vector3(x, y0 + t, z1), Vector2.zero, new Vector2(slope, 0), new Vector2(slope, t), new Vector2(0, t), n);
            }
        }

        /// <summary>妻の三角の壁（x の面。z0〜z1、y0〜y1 の三角）。</summary>
        public void GableWall(int wall, float x, float z0, float z1, float y0, float y1, Vector3 n)
        {
            float zm = (z0 + z1) * 0.5f;
            b.AddTriangle(wall, new Vector3(x, y0, z0), new Vector3(x, y1, zm), new Vector3(x, y0, z1), new Vector2(z0, y0), new Vector2(zm, y1), new Vector2(z1, y0), n);
        }

        /// <summary>片流れの屋根（高い側 z0 の y0 から、低い側 z1 の y1 へ）。x0〜x1。</summary>
        public void Shed(int roof, int trim, float x0, float x1, float z0, float z1, float y0, float y1, float t = 0.03125f)
        {
            float slope = Mathf.Sqrt((z1 - z0) * (z1 - z0) + (y1 - y0) * (y1 - y0));
            var n = Vector3.Cross(new Vector3(0, y1 - y0, z1 - z0), Vector3.right).normalized; if (n.y < 0) n = -n;
            b.AddQuadFacing(roof, new Vector3(x0, y0 + t, z0), new Vector3(x1, y0 + t, z0), new Vector3(x1, y1 + t, z1), new Vector3(x0, y1 + t, z1), new Vector2(x0, slope), new Vector2(x1, slope), new Vector2(x1, 0), new Vector2(x0, 0), n);
            b.AddQuadFacing(trim, new Vector3(x0, y0, z0), new Vector3(x0, y1, z1), new Vector3(x1, y1, z1), new Vector3(x1, y0, z0), Vector2.zero, new Vector2(0, slope), new Vector2(x1 - x0, slope), new Vector2(x1 - x0, 0), -n);
            b.AddQuadFacing(trim, new Vector3(x0, y1, z1), new Vector3(x0, y1 + t, z1), new Vector3(x1, y1 + t, z1), new Vector3(x1, y1, z1), Vector2.zero, new Vector2(0, t), new Vector2(x1 - x0, t), new Vector2(x1 - x0, 0), new Vector3(0, 0, Mathf.Sign(z1 - z0)));
            foreach (float x in new[] { x0, x1 }) b.AddQuadFacing(trim, new Vector3(x, y0, z0), new Vector3(x, y0 + t, z0), new Vector3(x, y1 + t, z1), new Vector3(x, y1, z1), Vector2.zero, new Vector2(0, t), new Vector2(slope, t), new Vector2(slope, 0), x == x0 ? Vector3.left : Vector3.right);
        }

        /// <summary>円柱・円すい台の側面（中心 c、下の半径 r0・上の半径 r1、高さ y0〜y1）。UV は円周に沿って等間隔（u＝円周の長さ。下の円周で決める）。outward＝外向き。</summary>
        public void Frustum(int m, Vector3 c, float r0, float r1, float y0, float y1, int n = 24, bool outward = true, float uScale = 1f)
        {
            float circ = 2f * Mathf.PI * r0 * uScale;
            for (int i = 0; i < n; i++)
            {
                float a0 = i * Mathf.PI * 2f / n, a1 = (i + 1) * Mathf.PI * 2f / n;
                Vector3 D(float a) => new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                var p0 = c + D(a0) * r0 + Vector3.up * y0; var p1 = c + D(a1) * r0 + Vector3.up * y0; var p2 = c + D(a1) * r1 + Vector3.up * y1; var p3 = c + D(a0) * r1 + Vector3.up * y1;
                float u0 = circ * i / n, u1 = circ * (i + 1) / n; float slant = Mathf.Sqrt((y1 - y0) * (y1 - y0) + (r1 - r0) * (r1 - r0));
                Vector3 N(float a) { var d = D(a); var nn = (d * (y1 - y0) + Vector3.up * (r0 - r1)).normalized; return outward ? nn : -nn; }
                var fn = N((a0 + a1) * 0.5f);
                if (outward) b.AddQuad(m, p0, p3, p2, p1, new Vector2(-u0, y0), new Vector2(-u0, y0 + slant), new Vector2(-u1, y0 + slant), new Vector2(-u1, y0), N(a0), N(a0), N(a1), N(a1), fn);
                else b.AddQuad(m, p1, p2, p3, p0, new Vector2(u1, y0), new Vector2(u1, y0 + slant), new Vector2(u0, y0 + slant), new Vector2(u0, y0), N(a1), N(a1), N(a0), N(a0), fn);
            }
        }

        /// <summary>円盤（上向き。中心 c の高さ y、半径 r）。down なら下向き。</summary>
        public void Disc(int m, Vector3 c, float r, float y, int n = 24, bool down = false)
        {
            for (int i = 0; i < n; i++)
            {
                float a0 = i * Mathf.PI * 2f / n, a1 = (i + 1) * Mathf.PI * 2f / n;
                var p0 = c + new Vector3(Mathf.Cos(a0) * r, y, Mathf.Sin(a0) * r); var p1 = c + new Vector3(Mathf.Cos(a1) * r, y, Mathf.Sin(a1) * r); var pc = c + Vector3.up * y;
                var n3 = down ? Vector3.down : Vector3.up;
                b.AddTriangle(m, pc, down ? p0 : p1, down ? p1 : p0, new Vector2(pc.x, pc.z), new Vector2((down ? p0 : p1).x, (down ? p0 : p1).z), new Vector2((down ? p1 : p0).x, (down ? p1 : p0).z), n3);
            }
        }

        /// <summary>円環（上向き。半径 r0〜r1、高さ y）。</summary>
        public void Ring(int m, Vector3 c, float r0, float r1, float y, int n = 24, bool down = false)
        {
            for (int i = 0; i < n; i++)
            {
                float a0 = i * Mathf.PI * 2f / n, a1 = (i + 1) * Mathf.PI * 2f / n;
                Vector3 P(float a, float r) => c + new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
                b.AddQuadFacing(m, P(a0, r0), P(a0, r1), P(a1, r1), P(a1, r0), new Vector2(P(a0, r0).x, P(a0, r0).z), new Vector2(P(a0, r1).x, P(a0, r1).z), new Vector2(P(a1, r1).x, P(a1, r1).z), new Vector2(P(a1, r0).x, P(a1, r0).z), down ? Vector3.down : Vector3.up);
            }
        }

        /// <summary>絵を貼る板（部品の絵。中心 c、右の向き right（長さ＝幅の半分）、上の向き up（長さ＝高さの半分）、表の向き n）。</summary>
        public void Panel(int m, Vector3 c, Vector3 right, Vector3 up, Vector3 n, bool flipU = false)
        {
            float u0 = flipU ? 1 : 0, u1 = flipU ? 0 : 1;
            if (sprite[m]) b.AddQuad(m, c - right - up, c - right + up, c + right + up, c + right - up, new Vector2(u0, 0), new Vector2(u0, 1), new Vector2(u1, 1), new Vector2(u1, 0), n);
            else { float w = right.magnitude * 2f, h = up.magnitude * 2f; b.AddQuad(m, c - right - up, c - right + up, c + right + up, c + right - up, Vector2.zero, new Vector2(0, h), new Vector2(w, h), new Vector2(w, 0), n); }
        }

        /// <summary>地面に貼る帯（a→c の線、幅 w、高さ y。上向き）。走路の白線・止まれの線。</summary>
        public void Strip(int m, Vector2 a, Vector2 c, float w, float y)
        {
            var d = c - a; float len = d.magnitude; if (len < 1e-5f) return; var s = new Vector2(-d.y, d.x) / len * (w * 0.5f);
            Vector3 P(Vector2 q) => new Vector3(q.x, y, q.y);
            b.AddQuadFacing(m, P(a - s), P(c - s), P(c + s), P(a + s), new Vector2(a.x - s.x, a.y - s.y), new Vector2(c.x - s.x, c.y - s.y), new Vector2(c.x + s.x, c.y + s.y), new Vector2(a.x + s.x, a.y + s.y), Vector3.up);
        }

        public Mesh Save(string path)
        {
            var mesh = PixelAssetUtil.SaveMesh(b, path);
            return mesh;
        }

        /// <summary>プレハブにする（根にメッシュ。使わない材質は外す）。configure で子を足す。</summary>
        public GameObject SavePrefab(string name, string meshFolder, System.Action<GameObject> configure = null, bool shadows = true)
        {
            var used = b.KeepUsed(mats);
            var mesh = Save($"{meshFolder}/{name}_Mesh.asset");
            return PixelAssetUtil.SavePrefab($"{PixelAssetUtil.PrefabFolder}/{name}.prefab", mesh, used, root =>
            {
                root.GetComponent<MeshRenderer>().shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                configure?.Invoke(root);
            });
        }

        /// <summary>この道具の形を、既にあるプレハブの子として足す（同じ名前の子は作り直す）。</summary>
        public void AddChildTo(GameObject root, string childName, string meshPath, bool shadows = true)
        {
            var old = root.transform.Find(childName); if (old != null) Object.DestroyImmediate(old.gameObject);
            var used = b.KeepUsed(mats);
            var mesh = Save(meshPath);
            var go = new GameObject(childName); go.transform.SetParent(root.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh; var r = go.AddComponent<MeshRenderer>(); r.sharedMaterials = used;
            r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
        }
    }
}
