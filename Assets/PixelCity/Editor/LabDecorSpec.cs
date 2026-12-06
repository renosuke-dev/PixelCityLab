using System;
using System.Collections.Generic;
using UnityEngine;

namespace PixelCity.EditorTools
{
    public enum DecorAreaShape
    {
        /// <summary>XZ平面の長方形（min〜max）。</summary>
        Band,
        /// <summary>center のまわりの輪（innerRadius〜outerRadius）。</summary>
        Ring,
    }

    /// <summary>草花を置く範囲1つ。位置は LabDecor の原点（シーンでは世界の原点）からの X, Z。</summary>
    [Serializable]
    public class DecorArea
    {
        public string label;
        public DecorAreaShape shape = DecorAreaShape.Band;
        [Tooltip("帯：X, Z の最小")] public Vector2 min;
        [Tooltip("帯：X, Z の最大")] public Vector2 max;
        [Tooltip("輪：中心の X, Z")] public Vector2 center;
        [Tooltip("輪：内側の半径")] public float innerRadius;
        [Tooltip("輪：外側の半径")] public float outerRadius;
        [Tooltip("株の数")] [Min(0)] public int count = 10;
        [Tooltip("花の株の割合")] [Range(0f, 1f)] public float flowerRatio = 0.3f;
    }

    /// <summary>
    /// GraphicsLab の草の房と小花の配置の設定値。LabDecorBuilder がこの値から1つのメッシュにまとめて作る。
    /// 1株＝板2枚の十字（上から見てX字）。株ごとに水平方向の向きを変える。1本ずつ手で動かすことはできない。
    /// </summary>
    [CreateAssetMenu(menuName = "PixelCity/Lab Decor Spec", fileName = "LabDecor_Spec")]
    public class LabDecorSpec : ScriptableObject
    {
        [Header("板")]
        [Tooltip("板の幅（unit）。0.25＝16ドット")] public float cardWidth = 0.25f;
        [Tooltip("板の高さ（unit）。0.125＝8ドット（いちばん高い茎）")] public float cardHeight = 0.125f;
        [Tooltip("草の絵の種類の数（テクスチャを横に等分した数）")] [Min(1)] public int grassVariants = 4;
        [Tooltip("花の絵の種類の数（テクスチャを横に等分した数）")] [Min(1)] public int flowerVariants = 4;
        [Tooltip("影を落とす（今回はOFF）")] public bool castShadows;

        [Header("配置")]
        [Tooltip("乱数の種")] public int seed = 1;
        public List<DecorArea> areas = DefaultAreas();
        [Tooltip("置かない範囲（x, y＝X, Z の最小、width, height＝X, Z の大きさ）。株の中心がこの中なら置かない")]
        public List<Rect> exclusions = new List<Rect>
        {
            new Rect(0.72f, 0.2f, 0.56f, 0.3f), // ドアの前の段
        };

        [Header("素材")]
        public Material grassMaterial;
        public Material flowerMaterial;

        /// <summary>幹の根元、住宅の基礎の前、歩道の芝生側の3か所。庭の中央と奥には置かない。</summary>
        public static List<DecorArea> DefaultAreas()
        {
            return new List<DecorArea>
            {
                // Tree01 は (-0.75, 0, 1.0)。幹の根元の半径は約0.115
                new DecorArea { label = "幹の根元", shape = DecorAreaShape.Ring, center = new Vector2(-0.75f, 1f), innerRadius = 0.15f, outerRadius = 0.35f, count = 8, flowerRatio = 0.25f },
                // House01 の表側の基礎の外面は z＝0.46875、x＝0.47〜2.53
                new DecorArea { label = "住宅の基礎の前", shape = DecorAreaShape.Band, min = new Vector2(0.5f, 0.32f), max = new Vector2(2.5f, 0.42f), count = 12, flowerRatio = 0.3f },
                // 敷地側の歩道の端は z＝0（ここから +Z が芝生）。x はL2の基準の画面に入る範囲（-3.35〜7.6）
                new DecorArea { label = "歩道の芝生側", shape = DecorAreaShape.Band, min = new Vector2(-3.5f, 0.06f), max = new Vector2(7.7f, 0.18f), count = 30, flowerRatio = 0.3f },
            };
        }
    }
}
