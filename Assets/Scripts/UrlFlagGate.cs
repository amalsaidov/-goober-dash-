using UnityEngine;

/// Hides its GameObject unless the page URL carries a flag (e.g. "debug=1"). U41: the Debug Overlay row
/// only exists for testers, players never see it. Always allowed in the editor.
public class UrlFlagGate : MonoBehaviour
{
    public string flag = "debug=1";

    public static bool Allowed(string f) => Application.isEditor || (Application.absoluteURL ?? "").Contains(f);

    void Awake() { if (!Allowed(flag)) gameObject.SetActive(false); }
}
