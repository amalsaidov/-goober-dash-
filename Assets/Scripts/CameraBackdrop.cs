using UnityEngine;

/// World-space night-town backdrop for gameplay. Follows the camera and scales to
/// cover the viewport (any aspect, incl. phone portrait), sitting far behind the
/// track so platforms/characters render in front. Gives the race the same pixel-art
/// night-town look as the menu, while still scrolling gameplay on top.
[DisallowMultipleComponent]
public class CameraBackdrop : MonoBehaviour
{
    Camera _cam;
    SpriteRenderer _sr;

    void Awake()
    {
        _cam = Camera.main;
        _sr = GetComponent<SpriteRenderer>();
        // Build the sprite at runtime from a power-of-two copy (2048x1024, mirrored padding) and
        // show only the original 1536x1024 region with a FullRect mesh. The NPOT original showed a
        // stretched/smeared band on the right ~1/8 of the screen on WebGL (Kris, 2026-12-17).
        var tex = Resources.Load<Texture2D>("Backgrounds/sunset_town_pot");
        if (_sr != null && tex != null)
        {
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            _sr.sprite = Sprite.Create(tex, new Rect(0, 0, 1536, 1024), new Vector2(0.5f, 0.5f), 100f,
                                       0, SpriteMeshType.FullRect);
        }
    }

    void LateUpdate()
    {
        if (_cam == null) { _cam = Camera.main; if (_cam == null) return; }
        var p = _cam.transform.position;
        transform.position = new Vector3(p.x, p.y, 9f);   // far layer; sortingOrder gives depth

        if (_sr != null && _sr.sprite != null)
        {
            float h = _cam.orthographicSize * 2f;
            float w = h * _cam.aspect;
            Vector2 b = _sr.sprite.bounds.size;
            if (b.x > 0 && b.y > 0)
            {
                float s = Mathf.Max(w / b.x, h / b.y) * 1.08f;
                transform.localScale = new Vector3(s, s, 1f);
            }
        }
    }
}
