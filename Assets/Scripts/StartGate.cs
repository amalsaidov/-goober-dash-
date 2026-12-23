using System.Collections.Generic;
using UnityEngine;

/// Match 2.0 M7 — the start-zone GATE (BlockType.Gate). Racers spawn on a wide deck, run together, drop into the pen
/// and wait behind this gate during GET READY 3-2-1; on GO it lifts up into the gatehouse and everybody runs out.
/// Closed exactly while RaceManager.PreStart is true. NavGraph ignores it (the bots' route is planned through it),
/// RaceManager drives the bots into the pen while it is closed (RaceManager.GateRun).
public class StartGate : MonoBehaviour
{
    public static readonly List<StartGate> All = new List<StartGate>();
    public static bool Any { get { All.RemoveAll(g => g == null); return All.Count > 0; } }

    const float OPEN_TIME = 0.55f;
    BoxCollider2D _col; Vector3 _closed; float _h = 3.6f, _t = -1f; bool _open;

    void Awake()
    {
        _col = GetComponent<BoxCollider2D>();
        _closed = transform.position;
        var sr = GetComponent<SpriteRenderer>(); _h = sr != null ? sr.bounds.size.y : 3.8f;
        All.Add(this);
    }
    void OnDestroy() { All.Remove(this); }

    /// Left / right edge of the gate opening (pen side) — where the bots line up.
    public float MinX => _closed.x - transform.localScale.x * 0.5f;   // sprite is 1 u wide → width = scale.x
    public float MaxX => _closed.x + transform.localScale.x * 0.5f;
    public float FloorY => _closed.y - _h * 0.5f;

    void Update()
    {
        if (RaceManager.GateClosed)
        {
            if (_open || _t >= 0f) { _open = false; _t = -1f; transform.position = _closed; if (_col) _col.enabled = true; }
            return;
        }
        if (!_open)
        {   // GO: the collider goes at once (nobody bonks a half-open gate), the art lifts with an ease-out + a small bounce
            _open = true; _t = 0f; if (_col) _col.enabled = false;
            if (RaceManager.Instance != null && RaceManager.Instance.IsRacing) Sfx.Play("whoosh", 0.6f);
        }
        if (_t >= 0f && _t < 1f)
        {
            _t = Mathf.Min(1f, _t + Time.deltaTime / OPEN_TIME);
            float k = 1f - Mathf.Pow(1f - _t, 3f);
            k += Mathf.Sin(_t * Mathf.PI) * 0.06f;
            transform.position = _closed + Vector3.up * (_h + 0.2f) * k;
        }
    }

    // ── art: red-lacquer portcullis (frame, slats, gold bands, iron teeth) ──
    static Sprite _spr;
    public static Sprite GateSprite
    {
        get
        {
            if (_spr != null) return _spr;
            const int W = 12, H = 48;
            var t = new Texture2D(W, H) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            var clear = new Color(0, 0, 0, 0);
            var red = new Color(0.78f, 0.16f, 0.18f); var dark = new Color(0.42f, 0.07f, 0.10f);
            var gold = new Color(0.98f, 0.78f, 0.30f); var iron = new Color(0.22f, 0.20f, 0.26f);
            for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                Color c = clear;
                bool frame = x == 0 || x == W - 1 || y == H - 1;
                bool slat = x % 3 != 0;
                bool band = (y >= 12 && y <= 13) || (y >= 30 && y <= 31) || y >= H - 3;
                if (y < 3) c = (x % 3 == 1) ? iron : clear;               // teeth
                else if (frame) c = dark;
                else if (band) c = gold;
                else if (slat) c = red;
                else c = new Color(0.16f, 0.05f, 0.09f, 0.88f);           // see-through gaps: the run beyond shows
                t.SetPixel(x, y, c);
            }
            t.Apply();
            _spr = Sprite.Create(t, new Rect(0, 0, W, H), new Vector2(0.5f, 0.5f), W);   // 1 x 4 u at scale 1 (the builder scales y by h/4)
            return _spr;
        }
    }
}
