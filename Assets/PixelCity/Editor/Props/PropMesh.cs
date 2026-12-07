using UnityEngine;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 設備（2026-12-07 建物と設備）の形を作る小さな部品：多角柱、円すい、円板。PixelMeshBuilder に足す。
    /// UV は 1unit＝1.0（タイルの絵は1マス128ドットになる）。柱の側面は u＝周りの長さ、v＝高さ。上下の面は位置から。
    /// </summary>
    public static class PropMesh
    {
        /// <summary>多角柱（縦）。中心 c（下の面の中心）、半径 r0（下）・r1（上）、高さ h、角の数 n。caps：上と下の面を作るか。</summary>
        public static void Cylinder(PixelMeshBuilder b, int sub, Vector3 c, float r0, float r1, float h, int n, bool top = true, bool bottom = false, float angle0 = 0f)
        {
            float slope = h > 1e-5f ? (r0 - r1) / h : 0f;
            for (int i = 0; i < n; i++)
            {
                float a0 = angle0 + 2f * Mathf.PI * i / n, a1 = angle0 + 2f * Mathf.PI * (i + 1) / n;
                Vector3 d0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)), d1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
                Vector3 n0 = (d0 + Vector3.up * slope).normalized, n1 = (d1 + Vector3.up * slope).normalized;
                float u0 = (a0 - angle0) * Mathf.Max(r0, r1), u1 = (a1 - angle0) * Mathf.Max(r0, r1);
                b.AddQuad(sub, c + d0 * r0, c + d0 * r1 + Vector3.up * h, c + d1 * r1 + Vector3.up * h, c + d1 * r0,
                    new Vector2(u0, c.y), new Vector2(u0, c.y + h), new Vector2(u1, c.y + h), new Vector2(u1, c.y),
                    n0, n0, n1, n1, (n0 + n1).normalized);
                if (top)
                    b.AddTriangle(sub, c + Vector3.up * h, c + d0 * r1 + Vector3.up * h, c + d1 * r1 + Vector3.up * h,
                        new Vector2(c.x, c.z), new Vector2(c.x + d0.x * r1, c.z + d0.z * r1), new Vector2(c.x + d1.x * r1, c.z + d1.z * r1), Vector3.up);
                if (bottom)
                    b.AddTriangle(sub, c, c + d1 * r0, c + d0 * r0,
                        new Vector2(c.x, c.z), new Vector2(c.x + d1.x * r0, c.z + d1.z * r0), new Vector2(c.x + d0.x * r0, c.z + d0.z * r0), Vector3.down);
            }
        }

        /// <summary>
        /// 縞の傘（パラソルの布）：頂点 apex から、半径 r・高さ apex.y−drop の縁まで下がる n 角の円すい（表と裏）と、縁から垂れる布（高さ valance）。
        /// u は縁に沿った長さ（日よけの縞の絵を、周りに沿って並べる）、v は斜面に沿った長さ。
        /// </summary>
        public static void Canopy(PixelMeshBuilder b, int sub, Vector3 apex, float r, float drop, float valance, int n)
        {
            float slant = Mathf.Sqrt(r * r + drop * drop);
            for (int i = 0; i < n; i++)
            {
                float a0 = 2f * Mathf.PI * i / n, a1 = 2f * Mathf.PI * (i + 1) / n;
                Vector3 e0 = apex + new Vector3(Mathf.Cos(a0) * r, -drop, Mathf.Sin(a0) * r);
                Vector3 e1 = apex + new Vector3(Mathf.Cos(a1) * r, -drop, Mathf.Sin(a1) * r);
                float u0 = a0 * r, u1 = a1 * r, um = (u0 + u1) * 0.5f;
                Vector3 outward = new Vector3(Mathf.Cos((a0 + a1) * 0.5f), 0f, Mathf.Sin((a0 + a1) * 0.5f));
                Vector3 up = (Vector3.up * r + outward * drop).normalized;
                b.AddTriangle(sub, apex, e0, e1, new Vector2(um, 0f), new Vector2(u0, -slant), new Vector2(u1, -slant), up);
                b.AddTriangle(sub, apex, e0, e1, new Vector2(um, 0f), new Vector2(u0, -slant), new Vector2(u1, -slant), -up);
                if (valance > 0f)
                {
                    Vector3 dn = Vector3.down * valance;
                    b.AddQuadFacing(sub, e0 + dn, e0, e1, e1 + dn, new Vector2(u0, -slant - valance), new Vector2(u0, -slant), new Vector2(u1, -slant), new Vector2(u1, -slant - valance), outward);
                    b.AddQuadFacing(sub, e0 + dn, e0, e1, e1 + dn, new Vector2(u0, -slant - valance), new Vector2(u0, -slant), new Vector2(u1, -slant), new Vector2(u1, -slant - valance), -outward);
                }
            }
        }

        /// <summary>軸にそろった箱（中心と大きさで指定）。</summary>
        public static void Box(PixelMeshBuilder b, int sub, Vector3 center, Vector3 size, BoxFaces faces = BoxFaces.All)
        {
            b.AddBox(sub, center - size * 0.5f, center + size * 0.5f, faces);
        }

        /// <summary>下の面の中心と大きさで指定する箱（地面に置く物）。</summary>
        public static void BoxOnGround(PixelMeshBuilder b, int sub, Vector3 bottomCenter, Vector3 size, BoxFaces faces = BoxFaces.All & ~BoxFaces.Bottom)
        {
            var min = bottomCenter - new Vector3(size.x * 0.5f, 0f, size.z * 0.5f);
            b.AddBox(sub, min, min + size, faces);
        }

        /// <summary>
        /// 部品の絵（UV 0〜1）を貼る長方形。中心 c、右向き right（長さ＝幅）、上向き up（長さ＝高さ）、表の向き normal。
        /// 看板、自動販売機の表の面などに使う。
        /// </summary>
        public static void Decal(PixelMeshBuilder b, int sub, Vector3 c, Vector3 right, Vector3 up, Vector3 normal)
        {
            Vector3 p0 = c - right * 0.5f - up * 0.5f;
            b.AddQuad(sub, p0, p0 + up, p0 + up + right, p0 + right, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f), normal);
        }

        /// <summary>
        /// 円板の絵（UV は円を 0〜1 の正方形に写す）を、n 角形の板として貼る。中心 c、半径 r、板の右 right・上 up（単位ベクトル）、表の向き normal。
        /// 道路標識の丸い板、バス停の標識などに使う。
        /// </summary>
        public static void DiscDecal(PixelMeshBuilder b, int sub, Vector3 c, float r, Vector3 right, Vector3 up, Vector3 normal, int n = 16)
        {
            for (int i = 0; i < n; i++)
            {
                float a0 = 2f * Mathf.PI * i / n, a1 = 2f * Mathf.PI * (i + 1) / n;
                Vector3 p0 = c + (right * Mathf.Cos(a0) + up * Mathf.Sin(a0)) * r, p1 = c + (right * Mathf.Cos(a1) + up * Mathf.Sin(a1)) * r;
                b.AddTriangle(sub, c, p0, p1, new Vector2(0.5f, 0.5f),
                    new Vector2(0.5f + 0.5f * Mathf.Cos(a0), 0.5f + 0.5f * Mathf.Sin(a0)), new Vector2(0.5f + 0.5f * Mathf.Cos(a1), 0.5f + 0.5f * Mathf.Sin(a1)), normal);
            }
        }

        /// <summary>n 角形の板（裏、縁材などに）。表の向き normal。UV は位置から（right・up の向きで1unit＝1.0）。</summary>
        public static void Disc(PixelMeshBuilder b, int sub, Vector3 c, float r, Vector3 right, Vector3 up, Vector3 normal, int n = 16)
        {
            for (int i = 0; i < n; i++)
            {
                float a0 = 2f * Mathf.PI * i / n, a1 = 2f * Mathf.PI * (i + 1) / n;
                Vector2 q0 = new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)) * r, q1 = new Vector2(Mathf.Cos(a1), Mathf.Sin(a1)) * r;
                b.AddTriangle(sub, c, c + right * q0.x + up * q0.y, c + right * q1.x + up * q1.y, Vector2.zero, q0, q1, normal);
            }
        }
    }
}
