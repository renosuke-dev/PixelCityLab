using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using PixelCity.Behavior;
using PixelCity.LookTest;
using Object = UnityEngine.Object;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-20（指示：Phase 2 陸上競技場 その5 芝・走路・内側の縁／追記：芝に試しのシェーダー）：競技場の地面の見え方。形と配置（走路・線・番号・内側の地面の区切り）は変えない。
    /// - 絵：Pipeline/stadium5/ground5.py が作る（sea2_track5・sea2_track5_wear・sea2_turf5・sea2_turf5_field・sea2_trackedge5。前の絵は残す）。
    /// - 走路のメッシュ（その5）：Dan2Stadium.TrackKit(g5) で、別のファイル Dan2_Track5_Mesh.asset に作る（前の Dan2_Track_Mesh.asset は、そのまま「前」に使う）。
    ///   走路と半円の舗装＝M_Sea2_Track5、芝＝M_Sea2_Turf5／Turf5Dark（URP Lit。縞の明・暗の色の倍率の差は、前の半分〔まん中は前と同じ〕。芝の長方形の色の倍率の絵を Detail〔×2〕に）。
    ///   前の内側の縁石（M_C3_Curb の低い帯）は作らない。芝と半円の舗装の外の縁を、排水のふたの幅だけ内（RInf）へ。
    /// - 内側の縁：1レーンの内側に、白い縁石（RIn〜InnerR、幅 0.05m・走路の面から高さ 0.05m）と、その内に排水のふた（RInf〜RIn、幅 0.25m、芝・舗装の面と同じ高さ）。
    ///   直線 2・曲走路 2 の 4つの物（1つの絵 sea2_trackedge5、材質 M_Sea2_TrackEdge5）。曲走路の点は走路と同じ Loop の点、直線の点は芝の升の縁と同じ点。
    /// - 第1レーンの擦れ：切り抜きの重ね（走路の面の 2.4mm 上。M_Sea2_TrackWear5L〔15%〕／D〔35%〕）を 3か所（★ホームの直線のフィニッシュの手前・1つ目の曲走路の入口・2つ目の曲走路の入口）。
    /// - 切り替え：キー ^ で「前 → 後 → 後＋芝のシェーダー」（KeyVersions。始めは 後＋芝のシェーダー）。
    ///   2026-12-20（その5b A。本人が決めた：走路は後・芝は後＋シェーダー）：地面は「後＋芝のシェーダー」だけにした。「前」（走路・線・フィールド）と「後（シェーダーなし）」の物は
    ///   シーンから外し、キー ^ の切り替えもなくした（キー ^ は、その5b の芝の板の切り替えに使う）。前の絵・前の形・後の Lit の材質のファイルは、消さない。
    ///   芝のシェーダーの風の明るさの波は 0 に（本人は分からなかった）。
    /// メニュー「PixelCity > 海辺の町（段2） > 芝・走路・内側の縁（その5。今の SeasideTown に）」。2回目は、同じ名前の物を作り直す。
    /// </summary>
    public static class Dan2Ground5
    {
        const float U = 0.25f;
        /// <summary>排水のふたの幅（m）・縁石の幅（m。RIn〜InnerR）・縁石の高さ（m。走路の面から）。</summary>
        public const float DrainW = 0.25f, CurbW = 0.05f, CurbH = 0.05f;
        /// <summary>芝と半円の舗装の外の縁（マス。その5）。1レーンの内側の縁 RIn から、排水のふたの幅だけ内。</summary>
        public static float RInf => Dan2Stadium.RIn - DrainW * U;
        public static float YTrack => Dan2Stadium.Y0 + 0.004f;                 // 走路の面
        public static float YDrain => Dan2Stadium.Y0 + Dan2Stadium.InfieldPaveY; // 芝・半円の舗装・排水のふたの面
        public static float YCurb => YTrack + CurbH * U;                        // 縁石の上の面

        public const string RootName = "芝と走路と内側の縁（競技場その5。2026-12-20）";
        public const string TrackLit = "走路・線・フィールド（その5）", TrackSG = "走路・線・フィールド（その5・芝のシェーダー）";
        public const string EdgeRoot = "内側の縁（縁石と排水のふた。その5）", WearName = "走路の擦れ（第1レーン。その5）", KeyName = "芝と走路の版（その5。キー ^）";
        public static readonly string[] SectionNames = { "内側の縁（東の曲走路）", "内側の縁（北の直線）", "内側の縁（西の曲走路）", "内側の縁（南の直線）" };
        public const string ViewName = "（N）競技場：内側の縁の近景（直線と曲走路の継ぎ目。その5）";

        // 芝の長方形の色の倍率の絵（ground5.py の FX0 など と同じ数。2ドット＝1/64マスの升）
        public const int FX0 = 1020, FZ0 = 3742, FW = 1335, FH = 1160; const float Cell = 1f / 64f;
        public const string TexTrack = "sea2_track5", TexWear = "sea2_track5_wear", TexTurf = "sea2_turf5", TexField = "sea2_turf5_field", TexEdge = "sea2_trackedge5";
        /// <summary>★芝の明るい帯・暗い帯の色の倍率：前（明 1・暗 0.86, 0.90, 0.82）の差を半分にし、2つのまん中を前と同じに（芝の平均の色を変えない）。</summary>
        public static readonly Color TurfLightTint = new Color(0.965f, 0.975f, 0.955f), TurfDarkTint = new Color(0.895f, 0.925f, 0.865f);
        /// <summary>擦れの切り抜きの値（うすい所・濃い所）。絵の A がこの値以上のドットだけ出る。</summary>
        public const float WearCutLight = 0.85f, WearCutDense = 0.65f;

        // ---- 芝の試しのシェーダーの強さ（★。材質の値。0 で効かない） ----
        // 2026-12-20（その5b A）：風の明るさの波 SgWind を 0.3 → 0（本人は分からなかった。相談役の案）。刈り目の見え方と色のむらは、そのまま。
        public const float SgStepGain = 1.15f, SgStripeView = 0.7f, SgStripeLight = 0.25f, SgPatchAmount = 0.35f, SgPatchScale = 40f, SgPatchHue = 0.5f, SgWind = 0f;

        /// <summary>★芝のシェーダーの版の、2つの帯の色の倍率（同じ）：後の明るい帯（TurfLightTint）と暗い帯（TurfDarkTint）のまん中。刈り目は、効果1（見る向き・光の向き）だけで出す（向きで入れ替わる）。
        /// 芝の平均の色は、後と同じになる。</summary>
        public static Color SgTint => Color.Lerp(TurfLightTint, TurfDarkTint, 0.5f);

        public sealed class Mats { public Material track, turf, turfDark, wearL, wearD, edge, turfSG, turfSGDark; }

        static string TexPath(string n) => $"{PixelAssetUtil.TextureFolder}/{Dan2Buildings.TexSub}/{n}.png";

        /// <summary>絵の読み込みの設定（色の倍率の絵は sRGB でない・端で切る、縁の絵は縦だけ切る）。変えたときだけ読み直す。</summary>
        public static void ImportSettings()
        {
            void Fix(string n, System.Func<TextureImporter, bool> f) { var ti = AssetImporter.GetAtPath(TexPath(n)) as TextureImporter; if (ti == null) throw new System.Exception("絵がない：" + TexPath(n)); if (f(ti)) ti.SaveAndReimport(); }
            Fix(TexField, ti => { bool ch = ti.sRGBTexture || ti.wrapMode != TextureWrapMode.Clamp || ti.maxTextureSize < 2048; ti.sRGBTexture = false; ti.wrapMode = TextureWrapMode.Clamp; ti.maxTextureSize = Mathf.Max(ti.maxTextureSize, 2048); return ch; });
            Fix(TexEdge, ti => { bool ch = ti.wrapModeU != TextureWrapMode.Repeat || ti.wrapModeV != TextureWrapMode.Clamp; ti.wrapModeU = TextureWrapMode.Repeat; ti.wrapModeV = TextureWrapMode.Clamp; return ch; });
            foreach (var n in new[] { TexWear, TexTurf }) Fix(n, ti => { bool ch = ti.alphaSource != TextureImporterAlphaSource.FromInput || ti.alphaIsTransparency; ti.alphaSource = TextureImporterAlphaSource.FromInput; ti.alphaIsTransparency = false; return ch; });
        }

        /// <summary>芝の材質の Detail（色の倍率の絵）の倍率とずれ：UV0（＝世界の xz × 芝の絵の倍率）から、芝の長方形の升へ。</summary>
        public static Vector4 FieldST(Material turf)
        {
            float uvPerUnit = PixelAssetUtil.UvScaleFor(turf).x; float wd = FW * Cell, hd = FH * Cell, x0 = FX0 * Cell, z0 = FZ0 * Cell;
            return new Vector4(1f / (uvPerUnit * wd), 1f / (uvPerUnit * hd), -x0 / wd, -z0 / hd);
        }

        public static Mats Materials()
        {
            ImportSettings();
            var g = new Mats();
            g.track = Dan2Buildings.L("Track5", TexTrack, 0.05f);
            g.turf = Dan2Buildings.L("Turf5", TexTurf, 0.04f, TurfLightTint);
            g.turfDark = Dan2Buildings.L("Turf5Dark", TexTurf, 0.04f, TurfDarkTint);
            g.edge = Dan2Buildings.L("TrackEdge5", TexEdge, 0.1f);
            var field = AssetDatabase.LoadAssetAtPath<Texture2D>(TexPath(TexField));
            foreach (var t in new[] { g.turf, g.turfDark })
            {
                var st = FieldST(t);
                t.SetTexture("_DetailAlbedoMap", field); t.SetFloat("_DetailAlbedoMapScale", 1f);
                t.SetTextureScale("_DetailAlbedoMap", new Vector2(st.x, st.y)); t.SetTextureOffset("_DetailAlbedoMap", new Vector2(st.z, st.w));
                t.EnableKeyword("_DETAIL_MULX2"); t.DisableKeyword("_DETAIL_SCALED"); EditorUtility.SetDirty(t);
            }
            Material Wear(string n, float cut)
            {
                var w = Dan2Buildings.Cut(n, TexWear, 0.05f); w.SetFloat("_Cutoff", cut);
                UnityEditor.BaseShaderGUI.SetMaterialKeywords(w, UnityEditor.Rendering.Universal.ShaderGUI.LitGUI.SetMaterialKeywords); EditorUtility.SetDirty(w); return w;
            }
            g.wearL = Wear("TrackWear5L", WearCutLight); g.wearD = Wear("TrackWear5D", WearCutDense);
            // 芝の試しのシェーダー
            var sh = AssetDatabase.LoadAssetAtPath<Shader>(Dan2TurfShader.Path);
            if (sh == null) { Dan2TurfShader.Build(); sh = AssetDatabase.LoadAssetAtPath<Shader>(Dan2TurfShader.Path); }
            Material SG(string n, Material lit, float sign)
            {
                string path = $"{PixelAssetUtil.MaterialFolder}/M_Sea2_{n}.mat"; var mt = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mt == null) { mt = new Material(sh) { name = "M_Sea2_" + n }; AssetDatabase.CreateAsset(mt, path); }
                mt.shader = sh;
                mt.SetTexture("_BaseMap", lit.GetTexture("_BaseMap")); mt.SetTexture("_DetailMap", field); mt.SetVector("_DetailST", FieldST(lit));
                mt.SetColor("_BaseColor", SgTint); mt.SetFloat("_Smoothness", lit.GetFloat("_Smoothness"));
                mt.SetFloat("_StripeSign", sign); mt.SetFloat("_StepGain", SgStepGain); mt.SetFloat("_StripeView", SgStripeView); mt.SetFloat("_StripeLight", SgStripeLight);
                mt.SetFloat("_PatchAmount", SgPatchAmount); mt.SetFloat("_PatchScale", SgPatchScale); mt.SetFloat("_PatchHue", SgPatchHue); mt.SetFloat("_WindAmount", SgWind);
                EditorUtility.SetDirty(mt); return mt;
            }
            g.turfSG = SG("Turf5SG", g.turf, 1f); g.turfSGDark = SG("Turf5SGDark", g.turfDark, -1f);
            return g;
        }

        // ================= 内側の縁（縁石と排水のふた） =================
        /// <summary>
        /// 区間ごとの点（半径 r の線の上。走る向き〔反時計回り〕）。曲走路＝Loop(r) の点。直線＝両端と、芝の升の縁の x（と芝の東西の端）。
        /// 区間の順：0 東の曲走路（フィニッシュの線から）・1 北の直線・2 西の曲走路・3 南の直線（フィニッシュの線まで）。
        /// </summary>
        public static List<Vector2>[] Sections(float r)
        {
            var l = Dan2Stadium.Loop(r); int n = (l.Count - 1) / 2; var c = Dan2Stadium.C;
            var xs = Dan2Stadium.TurfCells().SelectMany(q => new[] { q.qa, q.qb }).Distinct().OrderBy(x => x).ToList();
            var east = l.GetRange(0, n); var west = l.GetRange(n, n);
            var north = new List<Vector2> { east[n - 1] }; foreach (var x in xs.AsEnumerable().Reverse()) if (x < east[n - 1].x - 1e-4f && x > west[0].x + 1e-4f) north.Add(new Vector2(x, c.y + r)); north.Add(west[0]);
            var south = new List<Vector2> { west[n - 1] }; foreach (var x in xs) if (x > west[n - 1].x + 1e-4f && x < east[0].x - 1e-4f) south.Add(new Vector2(x, c.y - r)); south.Add(east[0]);
            return new[] { east, north, west, south };
        }

        /// <summary>区間ごとの、縁石と排水のふたの形（1つの絵。u＝走る向きの m〔1周が m の整数になるよう、半径ごとに少し伸ばす〕、v＝帯）。</summary>
        public static Dan2Kit[] EdgeKits(Material edge)
        {
            float rD = RInf, rC0 = Dan2Stadium.RIn, rC1 = Dan2Stadium.InnerR; var c = Dan2Stadium.C; float h = Dan2Stadium.HalfS;
            var sD = Sections(rD); var sC0 = Sections(rC0); var sC1 = Sections(rC1);
            // 半径ごとの u（m）：1周の長さを整数の m に丸める倍率
            System.Func<List<Vector2>[], float> Len = ss => ss.Sum(s => { float a = 0; for (int i = 1; i < s.Count; i++) a += Vector2.Distance(s[i - 1], s[i]); return a; });
            float kD = Mathf.Round(Len(sD) / U) / (Len(sD) / U), kC0 = Mathf.Round(Len(sC0) / U) / (Len(sC0) / U), kC1 = Mathf.Round(Len(sC1) / U) / (Len(sC1) / U);
            Vector2 Radial(Vector2 p) { var cc = p.x > c.x + h - 1e-4f ? c + new Vector2(h, 0) : p.x < c.x - h + 1e-4f ? c - new Vector2(h, 0) : new Vector2(p.x, c.y); var d = p - cc; return d.sqrMagnitude < 1e-12f ? Vector2.up : d.normalized; }
            const float V8 = 8f / 24f, V16 = 16f / 24f, VD = 8f / 24f; float vTop = CurbW * 32f / 24f, vIn = (YCurb - YDrain) * 128f / 24f, vOut = (YCurb - YTrack) * 128f / 24f;
            var kits = new Dan2Kit[4]; float uD = 0, uC0 = 0, uC1 = 0;
            for (int si = 0; si < 4; si++)
            {
                var k = new Dan2Kit(edge).Sprite(0); kits[si] = k; var a = sD[si]; var b0 = sC0[si]; var b1 = sC1[si];
                if (a.Count != b0.Count || a.Count != b1.Count) throw new System.Exception($"区間 {si} の点の数がちがう {a.Count}/{b0.Count}/{b1.Count}");
                for (int i = 1; i < a.Count; i++)
                {
                    float dD = Vector2.Distance(a[i - 1], a[i]) / U * kD, dC0 = Vector2.Distance(b0[i - 1], b0[i]) / U * kC0, dC1 = Vector2.Distance(b1[i - 1], b1[i]) / U * kC1;
                    Vector3 P(Vector2 q, float y) => new Vector3(q.x, y, q.y);
                    Vector3 N(Vector2 q, float s) { var d = Radial(q) * s; return new Vector3(d.x, 0, d.y); }
                    // 排水のふた（上の面。v 0＝芝の側 … 8/24＝縁石の側）
                    var nm = N(Vector2.Lerp(b0[i - 1], b0[i], 0.5f), 1);
                    k.b.AddQuad(0, P(a[i - 1], YDrain), P(b0[i - 1], YDrain), P(b0[i], YDrain), P(a[i], YDrain),
                        new Vector2(uD, 0), new Vector2(uC0, VD), new Vector2(uC0 + dC0, VD), new Vector2(uD + dD, 0), Vector3.up, Vector3.up, Vector3.up, Vector3.up, Vector3.up);
                    // 縁石の上の面（v 8/24〜）
                    k.b.AddQuad(0, P(b0[i - 1], YCurb), P(b1[i - 1], YCurb), P(b1[i], YCurb), P(b0[i], YCurb),
                        new Vector2(uC0, V8), new Vector2(uC1, V8 + vTop), new Vector2(uC1 + dC1, V8 + vTop), new Vector2(uC0 + dC0, V8), Vector3.up, Vector3.up, Vector3.up, Vector3.up, Vector3.up);
                    // 縁石の内の面（芝・舗装の側を向く。排水のふたの面から上の面まで）
                    k.b.AddQuad(0, P(b0[i - 1], YDrain), P(b0[i], YDrain), P(b0[i], YCurb), P(b0[i - 1], YCurb),
                        new Vector2(uC0, V16), new Vector2(uC0 + dC0, V16), new Vector2(uC0 + dC0, V16 + vIn), new Vector2(uC0, V16 + vIn), N(b0[i - 1], -1), N(b0[i], -1), N(b0[i], -1), N(b0[i - 1], -1), -nm);
                    // 縁石の外の面（走路の側を向く。走路の面から上の面まで）
                    k.b.AddQuad(0, P(b1[i - 1], YTrack), P(b1[i - 1], YCurb), P(b1[i], YCurb), P(b1[i], YTrack),
                        new Vector2(uC1, V16), new Vector2(uC1, V16 + vOut), new Vector2(uC1 + dC1, V16 + vOut), new Vector2(uC1 + dC1, V16), N(b1[i - 1], 1), N(b1[i - 1], 1), N(b1[i], 1), N(b1[i], 1), nm);
                    uD += dD; uC0 += dC0; uC1 += dC1;
                }
            }
            return kits;
        }

        // ================= 第1レーンの擦れ =================
        /// <summary>1レーンの内側の縁（InnerR）に沿って、フィニッシュの線から走る向きに s m、そこから外へ d m の点（マス）。</summary>
        public static Vector2 LanePoint(float s, float d)
        {
            var c = Dan2Stadium.C; float h = Dan2Stadium.HalfS, rm = Dan2Stadium.InnerR / U, S = Dan2Stadium.Straight / U, Lc = Mathf.PI * rm, L = 2 * Lc + 2 * S;
            s = Mathf.Repeat(s, L); float r = Dan2Stadium.InnerR + d * U;
            if (s < Lc) { float t = -Mathf.PI / 2 + s / rm; return c + new Vector2(h + Mathf.Cos(t) * r, Mathf.Sin(t) * r); }
            if (s < Lc + S) return new Vector2(c.x + h - (s - Lc) * U, c.y + r);
            if (s < 2 * Lc + S) { float t = Mathf.PI / 2 + (s - Lc - S) / rm; return c + new Vector2(-h + Mathf.Cos(t) * r, Mathf.Sin(t) * r); }
            return new Vector2(c.x - h + (s - 2 * Lc - S) * U, c.y - r);
        }
        public static float LaneLoopM => 2 * Mathf.PI * Dan2Stadium.InnerR / U + 2 * Dan2Stadium.Straight / U;
        /// <summary>★擦れの場所（フィニッシュの線から走る向きの m。始まり・終わり）：ホームの直線のフィニッシュの 40〜8m 手前／1つ目の曲走路の入口（4〜26m）／2つ目の曲走路の入口（北の直線の終わりの 2m 手前から 22m）。</summary>
        public static (string name, float s0, float s1)[] WearPlaces
        {
            get { float Lc = Mathf.PI * Dan2Stadium.InnerR / U, S = Dan2Stadium.Straight / U; return new[] { ("ホームの直線（フィニッシュの手前）", LaneLoopM - 40f, LaneLoopM - 8f), ("1つ目の曲走路の入口", 4f, 26f), ("2つ目の曲走路の入口", Lc + S - 2f, Lc + S + 22f) }; }
        }
        /// <summary>擦れの帯（外へ d m）：うすい所 0.15〜0.55m・濃い所 0.25〜0.45m（両端 4m は、うすい所だけ）。</summary>
        public const float WearD0 = 0.15f, WearD1 = 0.55f, WearCoreD0 = 0.25f, WearCoreD1 = 0.45f, WearEnd = 4f;
        public static Dan2Kit WearKit(Mats g)
        {
            var k = new Dan2Kit(g.wearL, g.wearD); float y = YTrack + 0.0006f;
            void Band(int m, float s0, float s1, float d0, float d1)
            {
                int n = Mathf.Max(1, Mathf.CeilToInt((s1 - s0) / 0.5f));
                for (int i = 0; i < n; i++)
                {
                    float a = s0 + (s1 - s0) * i / n, b = s0 + (s1 - s0) * (i + 1) / n;
                    var p0 = LanePoint(a, d0); var p1 = LanePoint(a, d1); var p2 = LanePoint(b, d1); var p3 = LanePoint(b, d0);
                    k.b.AddQuadFacing(m, new Vector3(p0.x, y, p0.y), new Vector3(p1.x, y, p1.y), new Vector3(p2.x, y, p2.y), new Vector3(p3.x, y, p3.y), p0, p1, p2, p3, Vector3.up);
                }
            }
            foreach (var (_, s0, s1) in WearPlaces) { Band(0, s0, s1, WearD0, WearD1); Band(1, s0 + WearEnd, s1 - WearEnd, WearCoreD0, WearCoreD1); }
            return k;
        }

        // ================= 置く =================
        [MenuItem("PixelCity/海辺の町（段2）/芝・走路・内側の縁（その5。今の SeasideTown に）")]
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
            var stadium = all.FirstOrDefault(t => t.name == Dan2Stadium.RootName); if (stadium == null) return "その5：競技場がない";
            // 2026-12-20（その5b A）：前の走路の形（走路・線・フィールド）は、シーンから外す（ファイル Dan2_Track_Mesh.asset は残す）。2回目は、もうない
            var oldTrack = stadium.Find("走路・線・フィールド");
            var old5 = stadium.Find(RootName); var oldSg = old5 != null ? old5.Find(TrackSG) : null;
            bool isStatic = oldTrack != null ? oldTrack.gameObject.isStatic : oldSg != null && oldSg.gameObject.isStatic;
            var shadowMode = oldTrack != null ? oldTrack.GetComponent<MeshRenderer>().shadowCastingMode : oldSg != null ? oldSg.GetComponent<MeshRenderer>().shadowCastingMode : UnityEngine.Rendering.ShadowCastingMode.Off;
            if (oldTrack == null && oldSg == null) return "その5：走路の形がない";
            int oldTris = oldTrack != null ? oldTrack.GetComponent<MeshFilter>().sharedMesh.triangles.Length / 3 : 0;
            if (old5 != null) Object.DestroyImmediate(old5.gameObject);
            if (oldTrack != null) Object.DestroyImmediate(oldTrack.gameObject);
            var m = Dan2Buildings.Mats(); var g = Materials(); var log = new List<string>();
            var root = new GameObject(RootName); root.transform.SetParent(stadium, false);
            // 走路のメッシュ（その5）
            var k = Dan2Stadium.TrackKit(m, log, g); var used = k.b.KeepUsed(k.mats); var mesh = k.Save($"{SeasideBuilder.Folder}/Dan2_Track5_Mesh.asset");
            GameObject Track(string name, Material[] mats)
            {
                var go = new GameObject(name); go.transform.SetParent(root.transform, false); go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterials = mats; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; return go;
            }
            // 2026-12-20（その5b A）：「後（シェーダーなし）」の物は作らない。芝は、芝のシェーダーの材質だけ
            var sgMats = used.Select(x => x == g.turf ? g.turfSG : x == g.turfDark ? g.turfSGDark : x).ToArray();
            var sg = Track(TrackSG, sgMats); sg.GetComponent<MeshRenderer>().shadowCastingMode = shadowMode; sg.isStatic = isStatic;
            // 内側の縁（4区間）
            var er = new GameObject(EdgeRoot); er.transform.SetParent(root.transform, false); int etris = 0;
            var kits = EdgeKits(g.edge);
            for (int i = 0; i < 4; i++)
            {
                var em = kits[i].Save($"{SeasideBuilder.Folder}/Dan2_TrackEdge5_{i}_Mesh.asset"); etris += em.triangles.Length / 3;
                var go = new GameObject(SectionNames[i]); go.transform.SetParent(er.transform, false); go.AddComponent<MeshFilter>().sharedMesh = em; go.AddComponent<MeshRenderer>().sharedMaterial = g.edge;
            }
            // 擦れ
            var wk = WearKit(g); var wused = wk.b.KeepUsed(wk.mats); var wm = wk.Save($"{SeasideBuilder.Folder}/Dan2_TrackWear5_Mesh.asset");
            var wgo = new GameObject(WearName); wgo.transform.SetParent(root.transform, false); wgo.AddComponent<MeshFilter>().sharedMesh = wm;
            var wmr = wgo.AddComponent<MeshRenderer>(); wmr.sharedMaterials = wused; wmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            // 2026-12-20（その5b A）：切り替え（キー ^。前／後／後＋芝のシェーダー）は、なくした
            return $"その5：走路のメッシュ 三角形 {mesh.triangles.Length / 3}" + (oldTrack != null ? $"（外した前の形 {oldTris}）" : "") + $"・材質 {used.Length}（芝は芝のシェーダーだけ・風の波 {SgWind}）。内側の縁 4区間 三角形 {etris}。擦れ 三角形 {wm.triangles.Length / 3}（{WearPlaces.Length}か所）";
        }

        // ================= 見る位置（F9 → N） =================
        /// <summary>★内側の縁の近景：南の直線と西の曲走路の継ぎ目（芝の西の端と同じ x）。走路の上の南西から、北東を見る。</summary>
        public static LookView View
        {
            get { var c = Dan2Stadium.C; float h = Dan2Stadium.HalfS; return new LookView { name = ViewName, focus = new Vector3(c.x - h + 0.05f, Dan2Stadium.Y0 + 0.01f, c.y - Dan2Stadium.RIn), yaw = 40f, pitch = 24f, distance = 0.85f, fov = 40f }; }
        }
        public static string AddView()
        {
            var views = Object.FindFirstObjectByType<NewTownViews>(); if (views == null) return "位置の切り替え：なし";
            var list = views.views.ToList(); int at = list.FindIndex(x => x.name == ViewName); if (at >= 0) list[at] = View; else { list.Add(View); at = list.Count - 1; }
            views.views = list.ToArray(); System.Array.Resize(ref views.targets, views.views.Length);
            var dd = views.defaultDof.Take(views.views.Length).ToList(); while (dd.Count < views.views.Length) dd.Add(PersonDof.なし); views.defaultDof = dd.ToArray();
            EditorUtility.SetDirty(views); return $"位置の切り替え：{at + 1}番目 内側の縁の近景（全部で {views.views.Length}）";
        }

        // ================= 点検 =================
        /// <summary>
        /// ①縁石と排水のふたの、すき間（芝・舗装の外の縁の点が、ふたの内の縁の点にない数／その逆、区間の継ぎ目で点がずれる数）②重なり（ふたと、芝・舗装の三角形が重なる数）
        /// ③浮き・埋まり（縁石の下の端と走路の面、ふたと芝・舗装の面の高さの差が 0.1mm より大きい点）④内側の物との重なり（競技場の物で、縁石と帯の上に入る物）。
        /// </summary>
        public static void Rows(UnityEngine.SceneManagement.Scene scene, List<(string name, int n, string note)> rows)
        {
            var all = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToList();
            var r5 = all.FirstOrDefault(t => t.name == RootName); if (r5 == null) { rows.Add(("その5：内側の縁がない", 1, "")); return; }
            var trk = r5.Find(TrackSG).GetComponent<MeshFilter>().sharedMesh; var tv = trk.vertices; // 2026-12-20（その5b）：後（Lit）の物は外したので、芝のシェーダーの物（同じメッシュ）で測る
            var c = Dan2Stadium.C; float h = Dan2Stadium.HalfS;
            float Dist(Vector2 p) { float ax = Mathf.Clamp(p.x, c.x - h, c.x + h); return Vector2.Distance(p, new Vector2(ax, c.y)); }
            // 芝と半円の舗装の外の縁の点（半径 RInf の上、高さ YDrain）
            var infieldSubs = new[] { 0, 2, 3 }.Where(s => s < trk.subMeshCount);
            var edgeIn = new List<Vector3>(); float rinf = RInf;
            foreach (var sm in Enumerable.Range(0, trk.subMeshCount)) foreach (var i in trk.GetTriangles(sm).Distinct()) { var p = tv[i]; if (Mathf.Abs(p.y - YDrain) < 1e-5f && Mathf.Abs(Dist(new Vector2(p.x, p.z)) - rinf) < 2e-5f) edgeIn.Add(p); }
            var edges = r5.Find(EdgeRoot).GetComponentsInChildren<MeshFilter>(true).Select(f => f.sharedMesh).ToList();
            var dIn = new List<Vector3>(); var curbBottomOut = new List<Vector3>(); var drainTop = new List<Vector3>(); var curbInBottom = new List<Vector3>();
            foreach (var em in edges) foreach (var p in em.vertices)
            {
                float d = Dist(new Vector2(p.x, p.z));
                if (Mathf.Abs(d - rinf) < 2e-5f) dIn.Add(p);
                if (Mathf.Abs(d - Dan2Stadium.InnerR) < 2e-5f && p.y < YCurb - 1e-5f) curbBottomOut.Add(p);
                if (Mathf.Abs(p.y - YDrain) < 1e-4f) drainTop.Add(p);
                if (Mathf.Abs(d - Dan2Stadium.RIn) < 2e-5f && p.y < YCurb - 1e-5f) curbInBottom.Add(p);
            }
            bool Has(List<Vector3> set, Vector3 p) => set.Any(q => (new Vector2(q.x, q.z) - new Vector2(p.x, p.z)).sqrMagnitude < 1e-9f);
            int gapA = edgeIn.Count(p => !Has(dIn, p)), gapB = dIn.Count(p => !Has(edgeIn, p));
            // 区間の継ぎ目：区間の終わりの点＝次の区間の始まりの点（縁石・ふたの 3本の線）
            int seam = 0; foreach (var rr in new[] { RInf, Dan2Stadium.RIn, Dan2Stadium.InnerR }) { var ss = Sections(rr); for (int i = 0; i < 4; i++) if ((ss[i][ss[i].Count - 1] - ss[(i + 1) % 4][0]).sqrMagnitude > 1e-10f) seam++; }
            rows.Add(("その5：内側の縁のすき間（芝・舗装の縁の点と、排水のふたの縁の点が合わない／区間の継ぎ目）", gapA + gapB + seam, $"芝・舗装の縁の点 {edgeIn.Count}（ふたにない {gapA}）・ふたの縁の点 {dIn.Count}（芝・舗装にない {gapB}）・継ぎ目のずれ {seam}"));
            // 重なり：芝・舗装の三角形の重心が、RInf より外（ふたの帯）にある数
            int over = 0; foreach (var sm in Enumerable.Range(0, trk.subMeshCount))
            {
                var ix = trk.GetTriangles(sm);
                for (int i = 0; i < ix.Length; i += 3) { var a = tv[ix[i]]; var b = tv[ix[i + 1]]; var cc = tv[ix[i + 2]]; if (Mathf.Abs(a.y - YDrain) > 1e-5f || Mathf.Abs(b.y - YDrain) > 1e-5f || Mathf.Abs(cc.y - YDrain) > 1e-5f) continue; var g = (a + b + cc) / 3f; float d = Dist(new Vector2(g.x, g.z)); if (d > rinf + 1e-4f && d < Dan2Stadium.RIn) over++; }
            }
            rows.Add(("その5：排水のふたと、芝・舗装の重なり", over, "芝・舗装の三角形の重心が、ふたの帯（RInf〜RIn）の中"));
            const float Tol = 0.0001f * U; int floatN = curbBottomOut.Count(p => Mathf.Abs(p.y - YTrack) > Tol) + curbInBottom.Count(p => Mathf.Abs(p.y - YDrain) > Tol) + drainTop.Count(p => Mathf.Abs(p.y - YDrain) > Tol);
            rows.Add(("その5：縁石と排水のふたの浮き・埋まり（0.1mm より大きい）", floatN, $"縁石の外の下の端 {curbBottomOut.Count}点（走路の面）・内の下の端 {curbInBottom.Count}点・ふた {drainTop.Count}点（芝・舗装の面）"));
            // 内側の物との重なり：競技場の物（走路・縁・擦れ・地形を除く）の形の点で、縁石と帯（RInf〜InnerR）の上、高さ 地面〜地面＋1m にある物
            var hit = new List<string>(); var skip = new HashSet<Transform>(r5.GetComponentsInChildren<Transform>(true)); var st = all.First(t => t.name == Dan2Stadium.RootName);
            foreach (var mf in st.GetComponentsInChildren<MeshFilter>(true))
            {
                if (skip.Contains(mf.transform) || mf.name == "走路・線・フィールド" || mf.sharedMesh == null) continue;
                var mx = mf.transform.localToWorldMatrix; var vs = mf.sharedMesh.vertices; bool on = false;
                foreach (var v in vs) { var p = mx.MultiplyPoint3x4(v); float d = Dist(new Vector2(p.x, p.z)); if (d > rinf + 1e-4f && d < Dan2Stadium.InnerR - 1e-4f && p.y > Dan2Stadium.Y0 && p.y < Dan2Stadium.Y0 + 0.25f) { on = true; break; } }
                if (on) hit.Add(mf.name);
            }
            foreach (var mf in all.Where(t => t.name.StartsWith("フィニッシュ") || t.name.StartsWith("周回板") || t.name.StartsWith("高跳び") || t.name.Contains("タイマー")).SelectMany(t => t.GetComponentsInChildren<MeshFilter>(true)).Distinct())
            {
                if (mf.sharedMesh == null || hit.Contains(mf.name)) continue; var mx = mf.transform.localToWorldMatrix;
                foreach (var v in mf.sharedMesh.vertices) { var p = mx.MultiplyPoint3x4(v); float d = Dist(new Vector2(p.x, p.z)); if (d > rinf + 1e-4f && d < Dan2Stadium.InnerR - 1e-4f && p.y < Dan2Stadium.Y0 + 0.25f) { hit.Add(mf.name); break; } }
            }
            rows.Add(("その5：内側の物と、縁石・排水のふたの重なり", hit.Count, hit.Count == 0 ? "周回板と鐘・フィニッシュのポスト・タイマー・高跳び・1500m の線ほか、競技場の物" : string.Join("・", hit.Distinct().Take(8))));
        }
    }
}
