using UnityEditor;

namespace SatsangSpark.Editor
{
    /// <summary>
    /// Import settings for Om's artwork in Assets/_Project/UI/Resources/Art (see ArtLibrary): crisp UI textures
    /// (no mipmaps, clamped edges, alpha kept, high-quality compression). Drop a PNG in, nothing else to set.
    /// </summary>
    public class ArtImportSettings : AssetPostprocessor
    {
        const string ArtFolder = "Assets/_Project/UI/Resources/Art/";

        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(ArtFolder)) return;
            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Default;
            importer.mipmapEnabled = false;
            importer.wrapMode = UnityEngine.TextureWrapMode.Clamp;
            importer.alphaIsTransparency = true;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.maxTextureSize = 1024;
        }
    }
}
