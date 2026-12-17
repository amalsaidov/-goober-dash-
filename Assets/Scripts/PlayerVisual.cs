using UnityEngine;

/// <summary>
/// Purely VISUAL: turns the player's plain colored box into a cute minimalist
/// "little human" (shadow, legs, arms, body, head, eyes, smile) WITHOUT touching
/// any physics, collider, controller, camera or netcode.
///
/// How it stays non-invasive:
///  • The ROOT SpriteRenderer is kept (PlayerController/AIPlayer/PlayerTrail/
///    NetworkSync/WorldThemeManager all reference it). We only SWAP its sprite
///    at RUNTIME to the body capsule — the BoxCollider2D was auto-sized to the
///    1x1 white sprite at edit time and is NOT re-sized by a runtime sprite swap,
///    so the collider is untouched.
///  • Everything else (head, limbs, face, shadow) is added as CHILD GameObjects
///    with their own SpriteRenderers. They have no colliders -> zero physics.
///  • The per-player color is NOT reinvented: we read the root SpriteRenderer's
///    color every LateUpdate (already includes the lobby color, world-theme
///    grayscale, and PlayerController's state tints) and apply it to head/body;
///    limbs get a darker shade; eyes/mouth stay dark navy.
///
/// The player root is non-uniformly scaled (0.88 x 1.38) by SceneSetup, and
/// PlayerController animates that scale for squash/stretch. All child parts live
/// under that scale, so they squash/stretch together automatically. Sprite
/// textures are PRE-DISTORTED (sized in root-local space = worldSize / rootScale)
/// so that circles read as circles and capsules read as capsules on screen.
/// </summary>
public class PlayerVisual : MonoBehaviour
{
    // Must match SceneSetup.MakeChar's go.transform.localScale.
    const float SX = 0.88f;
    const float SY = 1.38f;
    const int   RES = 512;          // texture pixels per root-local unit

    static readonly Color NAVY       = new Color(0.063f, 0.082f, 0.122f, 1f); // #10151F
    static readonly Color SHADOW_COL = new Color(0f, 0f, 0f, 0.22f);
    const float LIMB_DARKEN = 0.60f;

    // Shared across all players (identical geometry) — built once, lazily.
    static Sprite _body, _head, _leg, _arm, _eye, _mouth, _shadow;

    SpriteRenderer _root;
    SpriteRenderer _headSR;
    SpriteRenderer[] _limbs;

    void Awake()
    {
        _root = GetComponent<SpriteRenderer>();
        if (_root == null) return;   // nothing to decorate

        EnsureSprites();

        // Swap the root's plain box for the body capsule (runtime only -> collider safe).
        _root.sprite = _body;

        int o = _root.sortingOrder;  // body sits at the root's order (2)

        AddPart("GB_Shadow", _shadow, W2L(0f,    -0.66f), o - 2, 0f,   SHADOW_COL);

        _limbs = new SpriteRenderer[4];
        _limbs[0] = AddPart("GB_LegL", _leg, W2L(-0.11f, -0.47f), o - 1,   0f, Color.white);
        _limbs[1] = AddPart("GB_LegR", _leg, W2L( 0.11f, -0.47f), o - 1,   0f, Color.white);
        _limbs[2] = AddPart("GB_ArmL", _arm, W2L(-0.29f,  0.08f), o - 1,  14f, Color.white);
        _limbs[3] = AddPart("GB_ArmR", _arm, W2L( 0.29f,  0.08f), o - 1, -14f, Color.white);

        _headSR   = AddPart("GB_Head", _head, W2L(0f, 0.46f), o + 1, 0f, Color.white);

        AddPart("GB_EyeL",  _eye,   W2L(-0.085f, 0.49f),  o + 2, 0f, NAVY);
        AddPart("GB_EyeR",  _eye,   W2L( 0.085f, 0.49f),  o + 2, 0f, NAVY);
        AddPart("GB_Mouth", _mouth, W2L( 0f,     0.405f), o + 2, 0f, NAVY);

        SyncColors();
    }

    // Convert a world-space offset (relative to the player origin) into the
    // non-uniformly scaled root-local space the children live in.
    static Vector3 W2L(float wx, float wy) => new Vector3(wx / SX, wy / SY, 0f);

    SpriteRenderer AddPart(string name, Sprite sprite, Vector3 localPos,
                           int sortingOrder, float rotZ, Color col)
    {
        var go = new GameObject(name);
        go.layer = gameObject.layer;
        var t = go.transform;
        t.SetParent(transform, false);
        t.localPosition = localPos;
        t.localRotation = Quaternion.Euler(0f, 0f, rotZ);
        t.localScale    = Vector3.one;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite       = sprite;
        sr.sortingLayerID = _root.sortingLayerID;
        sr.sortingOrder = sortingOrder;
        sr.color        = col;
        return sr;
    }

    void LateUpdate() => SyncColors();

    void SyncColors()
    {
        if (_root == null) return;
        Color c = _root.color;                 // player color + theme + state tint
        if (_headSR != null) _headSR.color = c;
        Color d = new Color(c.r * LIMB_DARKEN, c.g * LIMB_DARKEN, c.b * LIMB_DARKEN, c.a);
        if (_limbs != null)
            for (int i = 0; i < _limbs.Length; i++)
                if (_limbs[i] != null) _limbs[i].color = d;
    }

    // ── Procedural sprite generation ──────────────────────────────────────────

    static void EnsureSprites()
    {
        if (_body != null) return;

        // Body: rounded capsule, white with a subtle top-lighter gradient.
        _body   = RoundedRect(0.50f, 0.62f, 0.228f, 1.00f, 0.84f, Color.white);
        // Head: circle (square rounded-rect with radius = half) -> reads round on screen.
        _head   = RoundedRect(0.46f, 0.46f, 0.23f,  1.00f, 0.90f, Color.white);
        // Legs / arms: vertical stadiums (fully rounded ends), white (tinted darker at runtime).
        _leg    = RoundedRect(0.11f, 0.34f, 0.055f, 0.96f, 0.84f, Color.white);
        _arm    = RoundedRect(0.10f, 0.30f, 0.050f, 0.96f, 0.84f, Color.white);
        // Eyes: small circles, baked navy.
        _eye    = RoundedRect(0.052f, 0.052f, 0.026f, 1f, 1f, NAVY);
        // Shadow: soft flat ellipse at the feet.
        _shadow = Ellipse(0.60f, 0.14f, Color.white);
        // Mouth: a little navy smile arc.
        _mouth  = Smile(0.16f, 0.09f, NAVY);
    }

    // Rounded rectangle with elliptical corners pre-distorted for the root scale.
    // tint==white  -> store grayscale*white, tinted at runtime.
    // tint!=white  -> bake the given color (gradient becomes a value multiplier).
    static Sprite RoundedRect(float worldW, float worldH, float worldR,
                              float topVal, float botVal, Color tint)
    {
        int w = Mathf.Max(2, Mathf.RoundToInt(worldW / SX * RES));
        int h = Mathf.Max(2, Mathf.RoundToInt(worldH / SY * RES));
        float rx = Mathf.Min(worldR / SX * RES, w * 0.5f);
        float ry = Mathf.Min(worldR / SY * RES, h * 0.5f);
        float ix = w * 0.5f - rx;   // inner (straight) half-extents
        float iy = h * 0.5f - ry;
        float effR = Mathf.Max(0.0001f, Mathf.Min(rx, ry));

        var px = new Color[w * h];
        for (int y = 0; y < h; y++)
        {
            float g = Mathf.Lerp(botVal, topVal, h <= 1 ? 1f : (float)y / (h - 1));
            float py = y + 0.5f - h * 0.5f;
            for (int x = 0; x < w; x++)
            {
                float pxx = x + 0.5f - w * 0.5f;
                float qx = Mathf.Abs(pxx) - ix;
                float qy = Mathf.Abs(py)  - iy;

                float alpha;
                if (qx <= 0f && qy <= 0f)            alpha = 1f;                       // core
                else if (qx > 0f && qy <= 0f)        alpha = Mathf.Clamp01(0.5f - (qx - rx)); // side
                else if (qy > 0f && qx <= 0f)        alpha = Mathf.Clamp01(0.5f - (qy - ry)); // top/bot
                else                                                                     // corner (ellipse)
                {
                    float e = Mathf.Sqrt((qx / rx) * (qx / rx) + (qy / ry) * (qy / ry));
                    alpha = Mathf.Clamp01(0.5f - (e - 1f) * effR);
                }

                px[y * w + x] = new Color(tint.r * g, tint.g * g, tint.b * g, tint.a * alpha);
            }
        }
        return ToSprite(px, w, h);
    }

    static Sprite Ellipse(float worldW, float worldH, Color col)
    {
        int w = Mathf.Max(2, Mathf.RoundToInt(worldW / SX * RES));
        int h = Mathf.Max(2, Mathf.RoundToInt(worldH / SY * RES));
        float rx = w * 0.5f, ry = h * 0.5f;
        float effR = Mathf.Max(0.0001f, Mathf.Min(rx, ry));
        var px = new Color[w * h];
        for (int y = 0; y < h; y++)
        {
            float py = y + 0.5f - ry;
            for (int x = 0; x < w; x++)
            {
                float pxx = x + 0.5f - rx;
                float e = Mathf.Sqrt((pxx / rx) * (pxx / rx) + (py / ry) * (py / ry));
                float alpha = Mathf.Clamp01(0.5f - (e - 1f) * effR);
                px[y * w + x] = new Color(col.r, col.g, col.b, col.a * alpha);
            }
        }
        return ToSprite(px, w, h);
    }

    static Sprite Smile(float worldW, float worldH, Color col)
    {
        int w = Mathf.Max(4, Mathf.RoundToInt(worldW / SX * RES));
        int h = Mathf.Max(4, Mathf.RoundToInt(worldH / SY * RES));
        float cx = w * 0.5f;
        float cy = h * 1.12f;            // arc centre above the box -> bowl opens up (smile)
        float R  = w * 0.52f;
        float half = h * 0.26f;          // half stroke thickness
        var px = new Color[w * h];
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                float dx = x + 0.5f - cx;
                float dy = y + 0.5f - cy;
                float d  = Mathf.Sqrt(dx * dx + dy * dy);
                float alpha = 0f;
                if (dy < 0f && Mathf.Abs(x + 0.5f - cx) < w * 0.42f)
                    alpha = Mathf.Clamp01(0.5f + (half - Mathf.Abs(d - R)));
                px[y * w + x] = new Color(col.r, col.g, col.b, col.a * alpha);
            }
        }
        return ToSprite(px, w, h);
    }

    static Sprite ToSprite(Color[] px, int w, int h)
    {
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.wrapMode   = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        tex.SetPixels(px);
        tex.Apply(false, false);
        // pixelsPerUnit = RES  ->  sprite native size = (w/RES) x (h/RES) root-local units.
        return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), RES);
    }
}
