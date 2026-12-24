using UnityEditor;
using UnityEngine;

/// Q1 (Kris 24.12 ~00:04 "picture is soapy/cheap on iPad and everywhere"): the hero sprites, UI art and map tiles were
/// block-compressed (DXT on WebGL; iOS Safari has no DXT, so it unpacked the already-smeared blocks to RGBA) and the
/// kit menu art carried mipmaps (trilinear blur whenever a panel is shown below 1:1). These folders now import
/// uncompressed (RGBA32 / RGB24 when opaque), no mipmaps, full size, identical on every device. Backgrounds stay
/// compressed (large, painterly, behind the action) until U80 (ASTC).
public class SharpImport : AssetPostprocessor
{
    static readonly string[] Dirs =
    {
        "Assets/Resources/Characters/", "Assets/Resources/UI/", "Assets/Resources/UI2/",
        "Assets/Resources/UI3/", "Assets/Resources/Textures/", "Assets/Resources/Decor/",
    };

    static bool Wants(string path)
    {
        path = path.Replace('\\', '/');
        if (path.Contains("/Resources/Characters/anim/")) return false;   // AnimFrameImport owns those
        foreach (var d in Dirs) if (path.StartsWith(d)) return true;
        return false;
    }

    static bool Configure(TextureImporter ti)
    {
        bool dirty = false;
        if (ti.textureCompression != TextureImporterCompression.Uncompressed) { ti.textureCompression = TextureImporterCompression.Uncompressed; dirty = true; }
        if (ti.crunchedCompression) { ti.crunchedCompression = false; dirty = true; }
        if (ti.mipmapEnabled) { ti.mipmapEnabled = false; dirty = true; }
        if (ti.maxTextureSize < 2048) { ti.maxTextureSize = 2048; dirty = true; }
        var web = ti.GetPlatformTextureSettings("WebGL");
        if (web.overridden) { web.overridden = false; ti.SetPlatformTextureSettings(web); dirty = true; }
        return dirty;
    }

    /// SIZE1 (66 MB data after ANIM1, GitHub warns at 50 MB): near-lossless rounding of the colour channels at import —
    /// all hero art (Characters: in-game frames + menu portraits) to 6 bits/channel (max error 2/255), everything else here to 7 bits (max error 1/255).
    /// Alpha, size, filtering and pivots are untouched; the source PNGs stay exact (only the imported copy is rounded),
    /// so removing this restores the originals. The rounded pixels repeat far more often, so LZ4+gzip packs them
    /// ~25 % (heroes) / ~30 % (UI) smaller. Not visible at 1:1 (Q1 sharpness unaffected: no resampling, no blocks).
    public override uint GetVersion() => 3;

    static int Bits(string path)
    {
        path = path.Replace('\\', '/');
        if (path.StartsWith("Assets/Resources/Characters/")) return 6;   // in-game frames + menu portraits
        return 7;
    }

    void OnPostprocessTexture(Texture2D tex)
    {
        if (!Wants(assetPath)) return;
        int step = 1 << (8 - Bits(assetPath)), half = step / 2;
        for (int m = 0; m < tex.mipmapCount; m++)
        {
            var px = tex.GetPixels32(m);
            for (int i = 0; i < px.Length; i++)
            {
                var c = px[i];
                c.r = (byte)Mathf.Min(255, (c.r + half) / step * step);
                c.g = (byte)Mathf.Min(255, (c.g + half) / step * step);
                c.b = (byte)Mathf.Min(255, (c.b + half) / step * step);
                px[i] = c;
            }
            tex.SetPixels32(px, m);
        }
    }

    void OnPreprocessTexture()
    {
        if (!Wants(assetPath)) return;
        Configure((TextureImporter)assetImporter);
    }

    /// Called from WebGLBuild before building: re-imports any texture in those folders still on the old settings.
    public static int Ensure()
    {
        int n = 0;
        foreach (var g in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Resources" }))
        {
            string p = AssetDatabase.GUIDToAssetPath(g);
            if (!Wants(p)) continue;
            if (!(AssetImporter.GetAtPath(p) is TextureImporter ti)) continue;
            if (!Configure(ti)) continue;
            ti.SaveAndReimport(); n++;
        }
        Debug.Log("[SharpImport] reimported uncompressed: " + n);
        return n;
    }
}
