using UnityEngine;
using UnityEngine.UI;

/// Kris 2026-12-19 (iPad, 4:3): every canvas scaled by HEIGHT, so on squarer screens the UI came out huge
/// and cramped. Now the scaler blends to WIDTH matching as the screen gets squarer:
/// 16:9 and wider → match height (as before), 4:3 → match width (the 1920-wide layout fits the width).
public class AspectFit : MonoBehaviour
{
    CanvasScaler _cs; float _lastAspect = -1f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        Attach();
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += (_, __) => Attach();
    }

    static void Attach()
    {
        foreach (var cs in Object.FindObjectsByType<CanvasScaler>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (cs.uiScaleMode == CanvasScaler.ScaleMode.ScaleWithScreenSize && cs.GetComponent<AspectFit>() == null)
                cs.gameObject.AddComponent<AspectFit>();
    }

    public static float Match(float aspect) => Mathf.Clamp01((aspect - 1.40f) / (1.75f - 1.40f));

    void Awake() { _cs = GetComponent<CanvasScaler>(); }

    void Update()
    {
        if (_cs == null) return;
        float a = Screen.height > 0 ? (float)Screen.width / Screen.height : 1.78f;
        if (Mathf.Abs(a - _lastAspect) < 0.001f) return;
        _lastAspect = a;
        _cs.matchWidthOrHeight = Match(a);
    }
}
