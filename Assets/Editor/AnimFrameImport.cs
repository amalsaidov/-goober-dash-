using UnityEditor;

/// Frame-by-frame lobby clips (Resources/Characters/anim/**): hundreds of small textures, so keep the build light
/// for iPhone — no mipmaps, crunched compression, capped size.
public class AnimFrameImport : AssetPostprocessor
{
    void OnPreprocessTexture()
    {
        if (!assetPath.Replace('\\', '/').Contains("/Resources/Characters/anim/")) return;
        var ti = (TextureImporter)assetImporter;
        ti.textureType = TextureImporterType.Default;
        ti.mipmapEnabled = false;
        ti.alphaIsTransparency = true;
        ti.maxTextureSize = 512;
        ti.textureCompression = TextureImporterCompression.Compressed;
        ti.crunchedCompression = true;
        ti.compressionQuality = 55;
    }
}
