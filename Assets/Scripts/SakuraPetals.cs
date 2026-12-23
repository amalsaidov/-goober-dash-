using UnityEngine;

/// Ambient falling sakura petals across the camera view (menu + gameplay).
/// Lightweight: a fixed pool of small sprites that drift down, sway, rotate and
/// recycle to the top. Follows the camera so petals are always on screen.
public class SakuraPetals : MonoBehaviour
{
    public int count = 9;    // Kris: the petal rain was too much — keep it a light accent

    Camera _cam;
    Transform[] _p;
    float[] _sway, _speed, _spin;
    static Sprite _petal;

    void Start()
    {
        // Kris 2026-12-19: "remove the snow / rain" — no falling particles anywhere.
        Destroy(gameObject); return;
#pragma warning disable CS0162
        _cam = Camera.main;
        if (_petal == null) _petal = MakePetal();

        count = Mathf.Min(count, 9); _off = new Vector3[count];
        _p = new Transform[count];
        _sway = new float[count];
        _speed = new float[count];
        _spin = new float[count];

        for (int i = 0; i < count; i++)
        {
            var go = new GameObject("petal");
            go.transform.SetParent(transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = _petal;
            sr.color = new Color(1f, Random.Range(0.55f, 0.75f), Random.Range(0.78f, 0.9f),
                                 Random.Range(0.35f, 0.6f));
            sr.sortingOrder = 40;              // in front of world, behind the UI overlay
            go.transform.localScale = Vector3.one * Random.Range(0.07f, 0.14f);
            _p[i] = go.transform;
            _sway[i] = Random.value * 6.28f;
            _speed[i] = Random.Range(0.7f, 1.8f);
            _spin[i] = Random.Range(-70f, 70f);
            Place(i, true);
        }
        SetLevel(GameSettings.Instance != null ? GameSettings.Instance.petals : 1);
    }

    // Petals live in CAMERA space (offset from the camera) so the screen is always evenly covered
    // while you run — before, they stayed behind in the world and only filled in when you stopped.
    Vector3[] _off;
    Vector3 _lastCam;

    void Place(int i, bool anyY)
    {
        if (_off == null || _off.Length != count) _off = new Vector3[count];
        float h = _cam != null ? _cam.orthographicSize : 6f;
        float w = h * (_cam != null ? _cam.aspect : 1.6f);
        float y = anyY ? Random.Range(-h, h) : h + Random.Range(0.2f, 1.5f);
        _off[i] = new Vector3(Random.Range(-w, w), y, 0f);
    }

    void Update()
    {
        if (_cam == null) { _cam = Camera.main; if (_cam == null) return; }
        if (_off == null) return;
        float h = _cam.orthographicSize, w = h * _cam.aspect;
        Vector3 c = _cam.transform.position;
        Vector3 camDelta = c - _lastCam; _lastCam = c;
        if (camDelta.sqrMagnitude > 25f) camDelta = Vector3.zero;   // teleport (respawn) — ignore
        for (int i = 0; i < count; i++)
        {
            if (!_p[i].gameObject.activeSelf) continue;
            _sway[i] += Time.deltaTime * 2f;
            var o = _off[i];
            o.y -= _speed[i] * Time.deltaTime;
            o.x += Mathf.Sin(_sway[i]) * 0.7f * Time.deltaTime - camDelta.x * 0.35f;   // light parallax drift
            if (o.x < -w - 0.5f) o.x += 2f * w + 1f;                                // wrap sideways
            if (o.x >  w + 0.5f) o.x -= 2f * w + 1f;
            _off[i] = o;
            if (o.y < -h - 0.6f) Place(i, false);
            _p[i].position = new Vector3(c.x + _off[i].x, c.y + _off[i].y, 5f);
            _p[i].Rotate(0, 0, _spin[i] * Time.deltaTime);
        }
    }

    internal static Sprite MakePetal()
    {
        int n = 8;
        var tex = new Texture2D(n, n);
        var px = new Color[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = (x - 3.5f) / 3.6f, dy = (y - 3.5f) / 4.2f;
                px[y * n + x] = (dx * dx + dy * dy <= 1f) ? Color.white : new Color(0, 0, 0, 0);
            }
        tex.SetPixels(px); tex.Apply();
        tex.filterMode = FilterMode.Bilinear;
        return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
    }

    /// 0 = off, 1 = light (half), 2 = full — Settings ▸ Graphics ▸ Sakura Petals.
    public void SetLevel(int level)
    {
        if (_p == null) return;
        if (Opts.ReduceMotion) level = Mathf.Min(level, 1);   // S1 reduce motion: at most the light petals
        int n = level <= 0 ? 0 : (level == 1 ? _p.Length / 2 : _p.Length);
        for (int i = 0; i < _p.Length; i++) if (_p[i]) _p[i].gameObject.SetActive(i < n);
    }
}
