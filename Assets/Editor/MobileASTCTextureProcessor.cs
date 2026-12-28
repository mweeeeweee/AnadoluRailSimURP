#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace AnadoluRailSim.EditorTools
{
    /// <summary>
    /// Automatically applies ASTC texture compression settings for Android & iOS mobile builds
    /// (ASTC 4x4 for normal maps / HUD crispness, ASTC 6x6 for general PBR albedo/roughness maps).
    /// </summary>
    public class MobileASTCTextureProcessor : AssetPostprocessor
    {
        private void OnPreprocessTexture()
        {
            TextureImporter importer = (TextureImporter)assetImporter;
            bool isNormal = importer.textureType == TextureImporterType.NormalMap || assetPath.ToLowerInvariant().Contains("normal");
            bool isUi = importer.textureType == TextureImporterType.Sprite;

            importer.mipmapEnabled = !isUi;
            importer.maxTextureSize = isUi ? 1024 : 2048;

            TextureImporterPlatformSettings android = new TextureImporterPlatformSettings
            {
                name = "Android",
                overridden = true,
                maxTextureSize = isUi ? 1024 : 2048,
                format = (isNormal || isUi) ? TextureImporterFormat.ASTC_4x4 : TextureImporterFormat.ASTC_6x6,
                compressionQuality = (int)TextureCompressionQuality.Best
            };
            importer.SetPlatformTextureSettings(android);

            TextureImporterPlatformSettings ios = new TextureImporterPlatformSettings
            {
                name = "iPhone",
                overridden = true,
                maxTextureSize = isUi ? 1024 : 2048,
                format = (isNormal || isUi) ? TextureImporterFormat.ASTC_4x4 : TextureImporterFormat.ASTC_6x6,
                compressionQuality = (int)TextureCompressionQuality.Best
            };
            importer.SetPlatformTextureSettings(ios);
        }
    }
}
#endif
