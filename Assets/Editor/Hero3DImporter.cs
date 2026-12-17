using UnityEditor;
using UnityEngine;

/// Import rules for AI-generated 3D heroes (Resources/Hero3D/<set>/{rigged,idle,look,wave,cheer,...}.fbx):
/// Humanoid rig (so any Meshy/Mixamo clip retargets to any hero), idle loops, acts play once.
public class Hero3DImporter : AssetPostprocessor
{
    bool Ours => assetPath.Replace('\\', '/').Contains("/Hero3D");   // Resources/Hero3D + Hero3DSrc

    void OnPreprocessModel()
    {
        if (!Ours) return;
        var mi = (ModelImporter)assetImporter;
        mi.animationType = ModelImporterAnimationType.Human;
        mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        mi.importAnimation = !assetPath.EndsWith("/rigged.fbx");
        mi.importCameras = false; mi.importLights = false;
        mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
        mi.isReadable = false;
    }

    void OnPreprocessAnimation()
    {
        if (!Ours) return;
        var mi = (ModelImporter)assetImporter;
        var clips = mi.defaultClipAnimations;
        bool loop = assetPath.EndsWith("/idle.fbx");
        foreach (var c in clips)
        {
            c.loopTime = loop; c.loopPose = loop;
            c.lockRootRotation = true; c.lockRootHeightY = true; c.lockRootPositionXZ = true;   // stand in place
            c.keepOriginalOrientation = true; c.keepOriginalPositionY = true; c.keepOriginalPositionXZ = true;
        }
        mi.clipAnimations = clips;
    }

    /// Source animation FBXs live in Assets/Hero3DSrc/<set>/ (NOT in Resources, so their duplicate meshes
    /// don't ship). Before a build, each clip is copied to Resources/Hero3D/<set>/<name>.anim.
    [MenuItem("Game/Extract Hero3D Clips")]
    public static void ExtractClips()
    {
        AssetDatabase.Refresh();
        foreach (var dir in System.IO.Directory.GetDirectories("Assets/Hero3DSrc"))
        {
            string set = System.IO.Path.GetFileName(dir);
            string outDir = "Assets/Resources/Hero3D/" + set;
            System.IO.Directory.CreateDirectory(outDir);
            foreach (var fbx in System.IO.Directory.GetFiles(dir, "*.fbx"))
            {
                string name = System.IO.Path.GetFileNameWithoutExtension(fbx);
                AnimationClip src = null;
                foreach (var o in AssetDatabase.LoadAllAssetsAtPath(fbx.Replace('\\', '/')))
                    if (o is AnimationClip c && !c.name.StartsWith("__preview")) { src = c; break; }
                if (src == null) { Debug.LogWarning("[Hero3D] no clip in " + fbx); continue; }
                string dst = outDir + "/" + name + ".anim";
                var copy = new AnimationClip();
                EditorUtility.CopySerialized(src, copy);
                copy.name = name;
                AssetDatabase.DeleteAsset(dst);
                AssetDatabase.CreateAsset(copy, dst);
                Debug.Log("[Hero3D] clip " + dst + " len=" + copy.length + " human=" + copy.humanMotion + " loop=" + copy.isLooping);
            }
        }
        AssetDatabase.SaveAssets();
    }
}
