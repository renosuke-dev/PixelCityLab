using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// テクスチャごとの「1unit（1マス）あたりのドット数」。一覧にないテクスチャは defaultDotsPerUnit（標準128）。
    /// PixelAssetUtil.UvScaleFor がこの値と画像の画素数からUVの倍率を決める（例：224×256 を128ドットで貼ると 1.75×2 unit で1枚）。
    /// 一覧には、標準と違う密度で貼るテクスチャだけを書く（2026-12-07 時点：幹 tree_bark_01 の64ドット）。
    /// 値を変えたら、そのテクスチャを使う物を再生成する（メニュー「PixelCity > 住宅を再生成」など）。
    /// 置き場所：Assets/PixelCity/Settings/PixelDensity_Settings.asset（無ければ全部 PixelAssetUtil.DotsPerUnit として扱う）。
    /// </summary>
    [CreateAssetMenu(menuName = "PixelCity/Pixel Density Settings", fileName = "PixelDensity_Settings")]
    public class PixelDensitySettings : ScriptableObject
    {
        public const string AssetPath = "Assets/PixelCity/Settings/PixelDensity_Settings.asset";

        [Serializable]
        public class Entry
        {
            public Texture2D texture;
            [Tooltip("1unitあたりのドット数")] [Min(1)] public int dotsPerUnit = PixelAssetUtil.DotsPerUnit;
        }

        [Tooltip("一覧にないテクスチャの、1unitあたりのドット数")] [Min(1)] public int defaultDotsPerUnit = PixelAssetUtil.DotsPerUnit;
        [Tooltip("テクスチャごとの指定")] public List<Entry> textures = new List<Entry>();

        public int DotsPerUnitFor(Texture texture)
        {
            if (texture != null)
                foreach (var e in textures)
                    if (e != null && e.texture == texture) return Mathf.Max(1, e.dotsPerUnit);
            return Mathf.Max(1, defaultDotsPerUnit);
        }

        /// <summary>設定のアセットを読む。無ければ null（呼ぶ側は PixelAssetUtil.DotsPerUnit として扱う）。</summary>
        public static PixelDensitySettings Load() => AssetDatabase.LoadAssetAtPath<PixelDensitySettings>(AssetPath);

        /// <summary>テクスチャの指定を書き込む（無ければ足す）。設定のアセットが無ければ作る。</summary>
        public static PixelDensitySettings Set(Texture2D texture, int dotsPerUnit)
        {
            var s = Load();
            if (s == null)
            {
                if (!AssetDatabase.IsValidFolder("Assets/PixelCity/Settings")) AssetDatabase.CreateFolder("Assets/PixelCity", "Settings");
                s = CreateInstance<PixelDensitySettings>();
                AssetDatabase.CreateAsset(s, AssetPath);
            }
            var entry = s.textures.Find(e => e != null && e.texture == texture);
            if (entry == null) s.textures.Add(entry = new Entry { texture = texture });
            entry.dotsPerUnit = dotsPerUnit;
            EditorUtility.SetDirty(s);
            return s;
        }
    }
}
