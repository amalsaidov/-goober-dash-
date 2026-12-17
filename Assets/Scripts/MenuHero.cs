using UnityEngine;
using UnityEngine.UI;

/// Shows the currently selected character's standing sprite on a RawImage
/// (used for the big center hero and the profile avatar on the main menu).
/// Refreshes automatically when the player picks a different character.
public class MenuHero : MonoBehaviour
{
    public bool keepAspect = true;   // center hero: resize to texture aspect
    public float targetHeight = 0f;  // if > 0, set height and derive width from aspect
    public bool rimGlow = false;     // neon pink rim-light behind the hero (center hero only)
    public Color glowColor = new Color(233/255f, 30/255f, 99/255f, 0.75f);

    RawImage _img;
    RawImage _glow;
    int _shown = -999;

    void Awake() { _img = GetComponent<RawImage>(); }
    void OnEnable() { Refresh(); }

    void EnsureGlow()
    {
        if (_glow != null || !rimGlow || transform.parent == null) return;
        var go = new GameObject("RimGlow", typeof(RectTransform), typeof(RawImage));
        go.transform.SetParent(transform.parent, false);
        go.transform.SetSiblingIndex(transform.GetSiblingIndex());   // render just BEHIND the hero
        _glow = go.GetComponent<RawImage>();
        _glow.color = glowColor;
        _glow.raycastTarget = false;
    }

    void Update()
    {
        int c = Mathf.Max(0, CharacterRunner.PlayerChoice);
        if (c != _shown) Refresh();
    }

    void Refresh()
    {
        int c = Mathf.Max(0, CharacterRunner.PlayerChoice);
        _shown = c;
        var set = CharacterRunner.SETS[c % CharacterRunner.SETS.Length];
        var tex = Resources.Load<Texture2D>("Characters/" + set + "_0");
        if (_img == null || tex == null) return;
        tex.filterMode = FilterMode.Point;   // crisp pixel-art
        _img.texture = tex;

        if (keepAspect && targetHeight > 0f)
        {
            float ar = tex.height > 0 ? (float)tex.width / tex.height : 1f;
            var rt = _img.rectTransform;
            rt.sizeDelta = new Vector2(targetHeight * ar, targetHeight);
        }

        if (rimGlow)
        {
            EnsureGlow();
            if (_glow != null)
            {
                _glow.texture = tex;
                var hr = _img.rectTransform;
                var gr = _glow.rectTransform;
                gr.anchorMin = hr.anchorMin; gr.anchorMax = hr.anchorMax; gr.pivot = hr.pivot;
                gr.anchoredPosition = hr.anchoredPosition;
                gr.sizeDelta = hr.sizeDelta * 1.06f;   // slightly larger silhouette → pink halo
            }
        }
    }
}
