using UnityEngine;

/// U24: race HUD layout pass.
/// 1. The race HUD root and the touch-button container are fitted to the safe area (SafeArea.Rect, ?notch=1 simulates
///    a 19.5:9 cut-out), so no chip or button sits under a notch / rounded corner.
/// 2. One top line: [coins] [round] [timer] [N / M qualified] ...... [place]. The "Players: N" chip is hidden while the
///    qualified chip is up (the place badge already says "/ 32"); the «ещё N мест до прохода» line moves under the place badge.
public class HudLayout : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (FindAnyObjectByType<HudLayout>() != null) return;
        var go = new GameObject("HudLayout"); DontDestroyOnLoad(go); go.AddComponent<HudLayout>();
    }

    Rect _lastSafe; Vector2Int _lastScr;
    RectTransform _hud, _touch, _qual, _cut, _coin;
    float _scan;

    // line geometry (canvas units, 1080 high; anchors top-centre unless noted)
    const float LINE_Y = -14f;
    static readonly Vector2 QUAL_POS = new Vector2(130f, LINE_Y), QUAL_SIZE = new Vector2(330f, 58f);
    static readonly Vector2 COIN_POS = new Vector2(-470f, LINE_Y + 2f);

    void LateUpdate()
    {
        var ui = UIManager.Instance;
        if (ui == null || ui.hudRoot == null) return;
        if (_hud == null) { _hud = (RectTransform)ui.hudRoot.transform; _lastScr = Vector2Int.zero; }
        if (_touch == null && TouchControlsOverlay.Instance != null)
        {
            var t = TouchControlsOverlay.Instance.transform.Find("TouchCanvas/Controls") as RectTransform;
            if (t != null) { _touch = t; _lastScr = Vector2Int.zero; }
        }

        var sa = SafeArea.Rect; var scr = new Vector2Int(Screen.width, Screen.height);
        if (sa != _lastSafe || scr != _lastScr)
        {
            _lastSafe = sa; _lastScr = scr;
            Fit(_hud, sa, scr); Fit(_touch, sa, scr);
        }

        if (!ui.hudRoot.activeInHierarchy) return;
        _scan -= Time.unscaledDeltaTime;
        if (_scan <= 0f)
        {   // the qualified chip / cut line / coin chip are created lazily by their owners — pick them up when they appear
            _scan = 0.25f;
            if (_qual == null) { _qual = _hud.Find("Qual_HBg") as RectTransform; if (_qual != null) PlaceQual(); }
            if (_cut == null) { _cut = _hud.Find("ToCut") as RectTransform; if (_cut != null) PlaceCut(ui); }
            if (_coin == null && (++_coinScan & 3) == 0) { var c = GameObject.Find("CoinHud"); if (c != null) { _coin = c.transform.Find("chip") as RectTransform; if (_coin != null) PlaceCoin(); } }   // OPT24: scene-wide Find once a second
        }
        // the players chip only while there is no qualified chip (hub lobby / pre-race)
        if (ui.playerCountText != null)
        {
            var pc = ui.playerCountText.transform.parent != null && ui.playerCountText.transform.parent != _hud ? ui.playerCountText.transform.parent.gameObject : ui.playerCountText.gameObject;
            bool want = !(_qual != null && _qual.gameObject.activeSelf);
            if (pc.activeSelf != want) pc.SetActive(want);
        }
    }

    int _coinScan;
    static void Fit(RectTransform rt, Rect sa, Vector2Int scr)
    {
        if (rt == null || scr.x <= 0 || scr.y <= 0) return;
        rt.anchorMin = new Vector2(sa.xMin / scr.x, sa.yMin / scr.y);
        rt.anchorMax = new Vector2(sa.xMax / scr.x, sa.yMax / scr.y);
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }

    void PlaceQual()
    {
        _qual.anchorMin = _qual.anchorMax = new Vector2(0.5f, 1f); _qual.pivot = new Vector2(0f, 1f);
        _qual.anchoredPosition = QUAL_POS; _qual.sizeDelta = QUAL_SIZE;
    }

    void PlaceCut(UIManager ui)
    {   // under the place badge (top-right)
        var pos = ui.positionText != null ? ui.positionText.transform.parent as RectTransform : null;
        float y = pos != null ? pos.anchoredPosition.y - pos.sizeDelta.y - 4f : -110f;
        float x = pos != null ? pos.anchoredPosition.x - 6f : -24f;
        _cut.anchorMin = _cut.anchorMax = _cut.pivot = new Vector2(1f, 1f);
        _cut.anchoredPosition = new Vector2(x, y);
    }

    void PlaceCoin()
    {   // separate CoinHud canvas (same 1920x1080 match-height scaler) — fit its chip into the line, left of the round chip
        var parent = _coin.parent as RectTransform;
        if (parent != null && parent.GetComponent<Canvas>() != null && _coin.parent.Find("SafeBox") == null)
        {   // keep it inside the safe area too
            var box = new GameObject("SafeBox", typeof(RectTransform));
            var brt = (RectTransform)box.transform; brt.SetParent(parent, false);
            _coin.SetParent(brt, false);
            _coinBox = brt;
            Fit(_coinBox, SafeArea.Rect, new Vector2Int(Screen.width, Screen.height));
        }
        _coin.anchorMin = _coin.anchorMax = _coin.pivot = new Vector2(0.5f, 1f);
        _coin.anchoredPosition = COIN_POS;
    }
    RectTransform _coinBox;

    void Update()
    {
        if (_coinBox != null && (SafeArea.Rect != _lastSafe || Screen.width != _lastScr.x)) Fit(_coinBox, SafeArea.Rect, new Vector2Int(Screen.width, Screen.height));
    }
}
