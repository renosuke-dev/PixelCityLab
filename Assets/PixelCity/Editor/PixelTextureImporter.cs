using UnityEditor;
using UnityEngine;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// Assets/PixelCity/Art/Textures/ に初めて置かれた画像に、ドット絵用の読み込み設定を付ける。
    /// Filter Mode は Point、Mip Maps は ON、圧縮なし。窓とドア（部品）は Clamp、それ以外（タイル素材）は Repeat。
    /// 切り抜きで使う板の絵（葉・草・花）は Clamp にし、縮小しても切り抜きの面積を保つ設定
    /// （Preserve Coverage、Alpha Cutoff＝CardAlphaCutoff）と、透明部分の色の自動処理（Alpha Is Transparency）を付ける。
    /// 既に読み込んだ画像は変更しない。同じ名前のPNGで上書きした場合も、それまでの設定が残る。
    /// </summary>
    public class PixelTextureImporter : AssetPostprocessor
    {
        const string Folder = "Assets/PixelCity/Art/Textures/";
        const string LookTestFolder = Folder + "LookTest/";

        /// <summary>見た目の上限テストの画像の Mip Bias（段階1：0・−0.5・−1・Mip なしを比べて選んだ値）。</summary>
        public const float LookTestMipBias = -0.5f;

        /// <summary>板の絵の Alpha Cutoff。マテリアルの Threshold と同じ値にする。</summary>
        public const float CardAlphaCutoff = 0.5f;

        static readonly string[] CardPrefixes = { "tree_leafcard_", "grass_tuft_", "flower_", "grass_short_", "tree_clump_" };

        public static bool IsCardTexture(string fileName)
        {
            foreach (var prefix in CardPrefixes)
                if (fileName.StartsWith(prefix)) return true;
            return false;
        }

        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Folder)) return;
            if (!assetImporter.importSettingsMissing) return;

            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = true;
            importer.filterMode = FilterMode.Point;
            importer.mipmapEnabled = true;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.npotScale = TextureImporterNPOTScale.None; // 16×24 などを2のべき乗に引き伸ばさない

            string fileName = System.IO.Path.GetFileName(assetPath);
            bool isPart = fileName.StartsWith("window_") || fileName.StartsWith("door_");
            bool isCard = IsCardTexture(fileName);
            importer.wrapMode = isPart || isCard ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;

            // 見た目の上限テスト（2026-12-06）
            // ・名前の末尾が「_n」の画像はノーマルマップ（Texture Type＝Normal map。sRGB は自動でOFF）
            // ・LookTest フォルダの画像は Mip Bias −0.5（段階1で選んだ値）
            if (System.IO.Path.GetFileNameWithoutExtension(assetPath).EndsWith("_n"))
                importer.textureType = TextureImporterType.NormalMap;
            if (assetPath.StartsWith(LookTestFolder))
                importer.mipMapBias = LookTestMipBias;

            if (isCard)
            {
                importer.alphaSource = TextureImporterAlphaSource.FromInput;
                importer.alphaIsTransparency = true;
                importer.mipMapsPreserveCoverage = true;
                importer.alphaTestReferenceValue = CardAlphaCutoff;
            }
        }
    }
}
