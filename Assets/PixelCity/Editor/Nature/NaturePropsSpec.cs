using System;
using System.Collections.Generic;
using UnityEngine;

namespace PixelCity.EditorTools
{
    [Serializable]
    public class RockPiece
    {
        [Tooltip("大きさ（X, 高さ, Z。unit）。0.3＝1.2m")] public Vector3 size = new Vector3(0.2f, 0.12f, 0.16f);
        [Tooltip("組の中の位置（X, Z）")] public Vector2 offset;
        [Tooltip("水平の回転（度）")] public float yaw;
        [Tooltip("形の乱数の種")] public int seed = 1;
    }

    [Serializable]
    public class IvyPatch
    {
        [Tooltip("壁を外から見たときの位置（右へ s、上へ y。unit）。板の中心")] public Vector2 position;
        [Tooltip("絵の番号（0＝横長、1＝垂れ下がる、2＝丸く茂る、3＝斜めに這い上がる）")] public int variant;
        public bool mirror;
        [Tooltip("壁から離す距離（ドット）。重なる板どうしで変える")] public int offsetDots = 2;
    }

    /// <summary>
    /// 形を C# で作る自然物の設定値（2026-12-07 Phase 2 塊C）。NaturePropsBuilder がこの値から形を作る。
    /// 庭石・岩（3個組）、切り株、倒木、鉢、ツタ（壁に沿わせる板）、花壇の枠。単位は unit（1unit＝1マス＝128ドット＝約4m）。
    /// 絵は1マス128ドットで貼る（岩・鉢・樹皮はタイルの絵、年輪は部品の絵）。
    /// </summary>
    [CreateAssetMenu(menuName = "PixelCity/Nature Props Spec", fileName = "NatureProps_Spec")]
    public class NaturePropsSpec : ScriptableObject
    {
        [Header("庭石・岩（3個組。形：正二十面体を1回分けた球を、大きさに合わせて伸ばし、頂点を乱数でずらす。面ごとに平らに光らせる）")]
        public List<RockPiece> rocks = new List<RockPiece>
        {
            new RockPiece { size = new Vector3(0.3f, 0.17f, 0.24f), offset = new Vector2(0f, 0f), yaw = 10f, seed = 3 },
            new RockPiece { size = new Vector3(0.2f, 0.12f, 0.17f), offset = new Vector2(0.27f, -0.12f), yaw = 70f, seed = 7 },
            new RockPiece { size = new Vector3(0.1f, 0.07f, 0.09f), offset = new Vector2(-0.2f, -0.16f), yaw = 35f, seed = 12 },
        };
        [Tooltip("頂点をずらす量（大きさに対する割合）")] [Range(0f, 0.4f)] public float rockRoughness = 0.18f;
        [Tooltip("地面に沈める量（高さに対する割合）")] [Range(0f, 0.5f)] public float rockSink = 0.15f;

        [Header("切り株（直径約60cm、高さ約40cm）と倒木（長さ約3m、直径約50cm）")]
        [Tooltip("切り株の上の半径（0.075＝直径19ドット。年輪の絵の大きさに合わせた）")] public float stumpRadius = 0.075f;
        [Tooltip("切り株の根元の張り出し（4ドット）")] public float stumpFlare = 0.03125f;
        public float stumpHeight = 0.1f;
        [Tooltip("倒木の半径")] public float logRadius = 0.0625f;
        public float logLength = 0.75f;
        [Tooltip("幹の角の数")] [Range(6, 16)] public int barkSides = 10;
        [Tooltip("年輪の絵（tree_rings_01、20ドット角のマス4つ）の中で、断面の縁（樹皮の外側）の半径（マスに対する割合）")] public float ringRadiusInCell = 0.47f;

        [Header("鉢（素焼き。上が広い円すい台と縁の帯。大きさは置くときに倍率で変える）")]
        public float potBottomRadius = 0.05f;
        public float potTopRadius = 0.0625f;
        public float potHeight = 0.125f;
        [Tooltip("縁の帯の高さと出（4ドット）")] public float potRimHeight = 0.03125f;
        public float potRimOut = 0.0078125f;
        [Tooltip("土の面の、縁の上端からの深さ")] public float potSoilDepth = 0.015625f;
        [Range(8, 24)] public int potSides = 12;

        [Header("ツタ（壁に沿わせた板。壁の面に平行に、少しずつ離して重ねる）")]
        [Tooltip("板の大きさ（ivy_patch_01 の1マス56ドット＝0.4375）")] public float ivyCard = 0.4375f;
        public List<IvyPatch> ivy = new List<IvyPatch>
        {
            // 広がりは幅約0.6（2.4m）×高さ約0.8（3.2m）。いちばん下の板の下の端が、基礎（高さ0.125、外へ4ドット）より上になるようにする
            new IvyPatch { position = new Vector2(0.12f, 0.34f), variant = 2, offsetDots = 2 },
            new IvyPatch { position = new Vector2(0.36f, 0.30f), variant = 0, offsetDots = 3, mirror = true },
            new IvyPatch { position = new Vector2(0.20f, 0.56f), variant = 3, offsetDots = 4 },
            new IvyPatch { position = new Vector2(0.40f, 0.62f), variant = 2, offsetDots = 2, mirror = true },
            new IvyPatch { position = new Vector2(0.27f, 0.74f), variant = 1, offsetDots = 3 },
        };

        [Header("花壇の枠（石積みの縁と土の面）")]
        [Tooltip("長さ・高さ・奥行き。2026-12-07 建物と設備で約1.4倍に（0.625×0.0625×0.125 → 0.875×0.09375×0.1875＝112×12×24ドット。1マス128ドットは保つ）")]
        public Vector3 bedSize = new Vector3(0.875f, 0.09375f, 0.1875f);
        [Tooltip("縁の厚み（4ドット）")] public float bedRim = 0.03125f;

        [Header("素材（空なら用意して入れる）")]
        public Material stoneMaterial;
        public Material barkMaterial;
        public Material ringsMaterial;
        public Material potMaterial;
        public Material soilMaterial;
        public Material ivyMaterial;
        public Material bedRimMaterial;
    }
}
