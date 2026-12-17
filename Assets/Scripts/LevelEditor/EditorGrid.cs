using UnityEngine;

/// Editor background grid. A tiled sprite (1 world unit cells, brighter line every 5) that follows the
/// camera. (The old GL-lines version used Hidden/Internal-Colored, which WebGL builds strip → no grid.)
[RequireComponent(typeof(Camera))]
public class EditorGrid : MonoBehaviour
{
    public float snap = 0.5f;
    public bool show = true;

    Camera cam;
    SpriteRenderer _sr;

    void Awake()
    {
        cam = GetComponent<Camera>();
        const int N = 160, CELL = 32;   // 5 cells per tile, 32 px per cell
        var tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat };
        var px = new Color32[N * N];
        var minor = new Color32(255, 255, 255, 18);
        var major = new Color32(255, 120, 180, 46);
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                Color32 c = new Color32(0, 0, 0, 0);
                if (x % CELL == 0 || y % CELL == 0) c = minor;
                if (x == 0 || y == 0) c = major;
                px[y * N + x] = c;
            }
        tex.SetPixels32(px); tex.Apply();
        var go = new GameObject("EditorGridSprite");
        _sr = go.AddComponent<SpriteRenderer>();
        _sr.sprite = Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), CELL);
        _sr.drawMode = SpriteDrawMode.Tiled;
        _sr.sortingOrder = -50;
    }

    void LateUpdate()
    {
        if (_sr == null) return;
        _sr.enabled = show;
        if (!show || cam == null) return;
        float h = cam.orthographicSize * 2f + 10f, w = h * cam.aspect + 10f;
        _sr.size = new Vector2(Mathf.Ceil(w / 5f) * 5f + 10f, Mathf.Ceil(h / 5f) * 5f + 10f);
        var c = cam.transform.position;
        _sr.transform.position = new Vector3(Mathf.Round(c.x / 5f) * 5f + 2.5f, Mathf.Round(c.y / 5f) * 5f + 2.5f, 5f);
    }
}
