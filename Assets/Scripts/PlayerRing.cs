using UnityEngine;

/// Task 46 (Kris 24.12 20:46 «под ногами метка — кругляшок, чтобы понимать, что это ты»): a bright gold ring on the
/// ground around YOUR feet only. Drawn under the hero sprite, pressed flat onto the surface below (raycast like
/// ContactShadow); in the air it stays on the ground under you, smaller and fainter. Soft pulse (still with Reduce motion).
public class PlayerRing : MonoBehaviour
{
    public static readonly Color Gold = new Color(1f, 0.824f, 0.227f);
    const float MAXH = 9f;
    static Sprite _spr;
    static int _mask = -1;
    SpriteRenderer _sr, _owner;
    Collider2D _col;
    Rigidbody2D _rb;
    ContactFilter2D _cf;
    static readonly RaycastHit2D[] _hits = new RaycastHit2D[4];

    void Start()
    {
        if (_mask < 0) _mask = LayerMask.GetMask("Ground");
        if (_spr == null) _spr = MakeSprite();
        _col = GetComponent<Collider2D>();
        _rb = GetComponent<Rigidbody2D>();
        // the hero art lives on CharacterRunner's child renderer (the root renderer is kept at alpha 0)
        var cr = GetComponent<CharacterRunner>();
        _owner = cr != null && cr.BodyRenderer != null ? cr.BodyRenderer : GetComponentInChildren<SpriteRenderer>();
        var go = new GameObject("PlayerRing");
        _sr = go.AddComponent<SpriteRenderer>();
        _sr.sprite = _spr;
        if (_owner != null) { _sr.sortingLayerID = _owner.sortingLayerID; _sr.sortingOrder = _owner.sortingOrder - 1; }
        _sr.enabled = false;
    }

    void OnDestroy() { if (_sr != null) Destroy(_sr.gameObject); }

    void LateUpdate()
    {
        if (_sr == null) return;
        bool vis = _owner != null && _owner.enabled && _owner.gameObject.activeInHierarchy && _col != null && _col.enabled;
        if (!vis) { if (_sr.enabled) _sr.enabled = false; return; }
        var b = _col.bounds;
        // gravity flip (negative gravity scale): the "ground" is the ceiling above
        bool up = _rb != null && _rb.gravityScale < 0f;
        Vector2 dir = up ? Vector2.up : Vector2.down;
        // checkpoint / finish / kill triggers share the Ground layer → ignore triggers, take the first solid surface
        _cf.useTriggers = false; _cf.useLayerMask = true; _cf.layerMask = _mask;
        int n = Physics2D.Raycast(new Vector2(b.center.x, up ? b.max.y - 0.05f : b.min.y + 0.05f), dir, _cf, _hits, MAXH);
        if (n <= 0) { _sr.enabled = false; return; }
        var hit = _hits[0];
        float h = Mathf.Clamp01(hit.distance / MAXH);
        float pulse = Opts.ReduceMotion ? 1f : 1f + 0.07f * Mathf.Sin(Time.unscaledTime * 5.2f);
        float w = Mathf.Max(0.9f, b.size.x * 2.1f) * (1f - 0.35f * h) * pulse;
        _sr.enabled = true;
        _sr.flipY = up;
        _sr.transform.position = new Vector3(b.center.x, hit.point.y + (up ? -0.04f : 0.04f), transform.position.z + 0.005f);
        _sr.transform.localScale = new Vector3(w, w * 0.32f, 1f);
        var c = Gold; c.a = (0.95f - 0.55f * h) * _owner.color.a;
        _sr.color = c;
        if (_sr.sortingOrder != _owner.sortingOrder - 1) _sr.sortingOrder = _owner.sortingOrder - 1;
    }

    // Ring: bright rim with a dark outline (reads on grass, stone and the night sky) and a faint gold fill.
    static Sprite MakeSprite()
    {
        const int W = 128, H = 128;
        var t = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        var px = new Color32[W * H];
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                float dx = (x + 0.5f) / W * 2f - 1f, dy = (y + 0.5f) / H * 2f - 1f;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float rim = Mathf.Clamp01(1f - Mathf.Abs(r - 0.82f) / 0.125f);          // bright band
                float edge = Mathf.Clamp01(1f - Mathf.Abs(r - 0.82f) / 0.2f) - rim;     // dark outline around it
                float fill = r < 0.78f ? 0.16f : 0f;
                float a = Mathf.Clamp01(Mathf.Max(rim * 1.6f, Mathf.Max(edge * 0.7f, fill)));
                float lum = rim > 0.02f ? 1f : (edge > 0.02f ? 0.25f : 1f);
                if (r > 1f) a = 0f;
                byte v = (byte)(lum * 255);
                px[y * W + x] = new Color32(v, v, v, (byte)(a * 255));
            }
        t.SetPixels32(px); t.Apply();
        return Sprite.Create(t, new Rect(0, 0, W, H), new Vector2(0.5f, 0.5f), W);   // 1 world unit wide
    }
}
