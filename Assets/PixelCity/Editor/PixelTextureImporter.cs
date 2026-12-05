using UnityEditor;
using UnityEngine;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// Assets/PixelCity/Art/Textures/ に初めて置かれた画像に、ドット絵用の読み込み設定を付ける。
    /// Filter Mode は Point、Mip Maps は ON、圧縮なし。窓とドア（部品）は Clamp、それ以外（タイル素材）は Repeat。
    /// 既に読み込んだ画像は変更しない。同じ名前のPNGで上書きした場合も、それまでの設定が残る。
    /// </summary>
    public class PixelTextureImporter : AssetPostprocessor
    {
        const string Folder = "Assets/PixelCity/Art/Textures/";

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
            importer.wrapMode = isPart ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
        }
    }
}
