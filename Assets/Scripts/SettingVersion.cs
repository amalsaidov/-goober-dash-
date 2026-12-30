using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Own file (KRIS 12-30 iOS crash): a MonoBehaviour that SceneSetup puts in the scene MUST live in <ClassName>.cs,
// otherwise the player maps its data to the wrong script and reads past the end (level0 corrupted -> crash on iOS).
/// «Version / about» value text.
public class SettingVersion : MonoBehaviour
{
    void OnEnable()
    {
        var t = GetComponent<Text>();
        if (t) t.text = "SAKURA DASH  v" + Application.version;
    }
}
