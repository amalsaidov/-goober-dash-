using UnityEngine;

/// S1 Graphics ▸ Shadows: a soft contact shadow on the ground under each racer (raycast down onto the Ground layer;
/// smaller and fainter the higher the racer is). Off = hidden, zero raycasts.
public class ContactShadow : MonoBehaviour
{
    const float MAXH = 4.5f;
    static Sprite _spr;
    static int _mask = -1;
    SpriteRenderer _sr, _owner;
    Collider2D _col;

    void Start()
    {
        if (_mask < 0) _mask = LayerMask.GetMask("Ground");
        if (_spr == null) _spr = MakeSprite();
        _col = GetComponent<Collider2D>();
        _owner = GetComponentInChildren<SpriteRenderer>();
        var go = new GameObject("ContactShadow");
        _sr = go.AddComponent<SpriteRenderer>();
        _sr.sprite = _spr;
        if (_owner != null) { _sr.sortingLayerID = _owner.sortingLayerID; _sr.sortingOrder = _owner.sortingOrder - 1; }
        _sr.enabled = false;
    }

    void OnDestroy() { if (_sr != null) Destroy(_sr.gameObject); }

    void LateUpdate()
    {
        if (_sr == null) return;
        bool vis = Opts.Shadows && _owner != null && _owner.enabled && _owner.gameObject.activeInHierarchy && _col != null && _col.enabled;
        if (!vis) { if (_sr.enabled) _sr.enabled = false; return; }
        var b = _col.bounds;
        var hit = Physics2D.Raycast(new Vector2(b.center.x, b.min.y + 0.05f), Vector2.down, MAXH, _mask);
        if (hit.collider == null || hit.collider.isTrigger) { _sr.enabled = false; return; }
        float h = Mathf.Clamp01(hit.distance / MAXH);
        float w = b.size.x * 1.25f * (1f - 0.55f * h);
        _sr.enabled = true;
        _sr.transform.position = new Vector3(b.center.x, hit.point.y + 0.03f, transform.position.z + 0.01f);
        _sr.transform.localScale = new Vector3(w, w * 0.28f, 1f);
        var c = _owner.color;
        _sr.color = new Color(0f, 0f, 0f, 0.38f * (1f - h) * c.a);
        if (_owner != null && _sr.sortingOrder != _owner.sortingOrder - 1) _sr.sortingOrder = _owner.sortingOrder - 1;
    }

    static Sprite MakeSprite()
    {
        const int W = 64, H = 64;
        var t = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        var px = new Color32[W * H];
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                float dx = (x + 0.5f) / W * 2f - 1f, dy = (y + 0.5f) / H * 2f - 1f;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01(1f - r); a = a * a * (3f - 2f * a);
                px[y * W + x] = new Color32(255, 255, 255, (byte)(a * 255));
            }
        t.SetPixels32(px); t.Apply();
        return Sprite.Create(t, new Rect(0, 0, W, H), new Vector2(0.5f, 0.5f), W);   // 1 world unit wide
    }
}
