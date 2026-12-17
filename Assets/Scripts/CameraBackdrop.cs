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
    Vector3 _origin; bool _hasOrigin;
    public float parallaxX = 0.03f, parallaxY = 0.10f;

    void Awake()
    {
        _cam = Camera.main;
        _sr = GetComponent<SpriteRenderer>();
        // Build the sprite at runtime from a power-of-two copy (2048x1024, mirrored padding) and
        // show only the original 1536x1024 region with a FullRect mesh. The NPOT original showed a
        // stretched/smeared band on the right ~1/8 of the screen on WebGL (Kris, 2026-12-17).
        // Gameplay uses the NIGHT town; the menu keeps the sunset town (Kris: they must differ).
        var tex = Resources.Load<Texture2D>("Backgrounds/night_town_pot");
        if (_sr != null && tex != null)
        {
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            _sr.sprite = Sprite.Create(tex, new Rect(0, 0, 1774, 887), new Vector2(0.5f, 0.5f), 100f,
                                       0, SpriteMeshType.FullRect);
        }
    }

    void LateUpdate()
    {
        if (_cam == null) { _cam = Camera.main; if (_cam == null) return; }
        var p = _cam.transform.position;
        if (!_hasOrigin) { _origin = p; _hasOrigin = true; }

        transform.position = new Vector3(p.x, p.y, 9f);   // far layer; sortingOrder gives depth
        if (_sr != null && _sr.sprite != null)
        {
            float h = _cam.orthographicSize * 2f;
            float w = h * _cam.aspect;
            Vector2 b = _sr.sprite.bounds.size;
            if (b.x > 0 && b.y > 0)
            {
                float s = Mathf.Max(w / b.x, h / b.y) * 1.22f;   // margin = room for parallax
                transform.localScale = new Vector3(s, s, 1f);
                // Parallax: the far town drifts slowly against camera motion (it used to be glued to the
                // camera, so falling/jumping felt like only the platforms moved). Clamped to the margin.
                float slackX = (b.x * s - w) * 0.5f - 0.05f, slackY = (b.y * s - h) * 0.5f - 0.05f;
                float ox = Mathf.Clamp(-(p.x - _origin.x) * parallaxX, -slackX, slackX);
                float oy = Mathf.Clamp(-(p.y - _origin.y) * parallaxY, -slackY, slackY);
                // wrap X smoothly so a long course doesn't pin the image at the edge
                if (slackX > 0.01f) ox = Mathf.PingPong(-(p.x - _origin.x) * parallaxX + slackX, slackX * 2f) - slackX;
                transform.position = new Vector3(p.x + ox, p.y + oy, 9f);
                return;
            }
        }
    }
}
