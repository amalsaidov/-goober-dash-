using UnityEngine;

/// KRIS 25.12 09:26: a big way-sign placed ON THE MAP (replaces the dynamic route hint of task 42) — everyone sees the
/// same sign at forks, turns and non-obvious spots. BlockType.Sign: x,y = centre of the board, w×h = board size
/// (default 2.4×1.7), speed = arrow angle in degrees (0 → right, 90 ↑, 180 ←, 270 ↓, 45/135/225/315 diagonals),
/// distance = wooden post under the board (0 = no post, e.g. hung on a wall). Pure decoration: no collider, NavGraph
/// and bots ignore it. The arrow nudges gently along its direction so the eye catches it.
public class SignPost : MonoBehaviour
{
    public float angle;
    Transform _arrow;
    Vector3 _base, _dir;
    float _amp, _phase;

    static Sprite _board, _arrowSpr, _post;

    public static GameObject Create(Transform parent, Vector2 centre, float w, float h, float angleDeg, float post, bool animate)
    {
        w = w >= 1f ? w : 2.4f; h = h >= 0.8f ? h : 1.7f;
        var root = new GameObject("Sign");
        root.transform.SetParent(parent, false);
        root.transform.position = new Vector3(centre.x, centre.y, 0.04f);

        if (post > 0.05f)
        {
            var p = new GameObject("post"); p.transform.SetParent(root.transform, false);
            float pw = Mathf.Clamp(w * 0.13f, 0.22f, 0.4f);
            p.transform.localPosition = new Vector3(0f, -h * 0.5f - post * 0.5f + 0.1f, 0.02f);
            p.transform.localScale = new Vector3(pw, (post + 0.2f) / 4f, 1f);   // post sprite = 1×4 u
            var ps = p.AddComponent<SpriteRenderer>(); ps.sprite = PostSprite; ps.sortingOrder = 0;
        }
        var bd = new GameObject("board"); bd.transform.SetParent(root.transform, false);
        bd.transform.localPosition = new Vector3(0f, 0f, 0.01f);
        bd.transform.localScale = new Vector3(w / 2.4f, h / 1.7f, 1f);   // the board sprite is 2.4×1.7 u at scale 1
        var bs = bd.AddComponent<SpriteRenderer>(); bs.sprite = BoardSprite; bs.sortingOrder = 1;

        var ar = new GameObject("arrow"); ar.transform.SetParent(root.transform, false);
        float s = Mathf.Min(w * 0.62f, h * 0.86f);                          // arrow sprite = 1 u at scale 1
        ar.transform.localScale = new Vector3(s, s, 1f);
        ar.transform.localRotation = Quaternion.Euler(0f, 0f, angleDeg);
        var asr = ar.AddComponent<SpriteRenderer>(); asr.sprite = ArrowSprite; asr.sortingOrder = 2;

        var sp = root.AddComponent<SignPost>();
        sp.angle = angleDeg; sp._arrow = ar.transform; sp._base = Vector3.zero;
        float rad = angleDeg * Mathf.Deg2Rad; sp._dir = new Vector3(Mathf.Cos(rad), Mathf.Sin(rad), 0f);
        sp._amp = Mathf.Min(w, h) * 0.06f; sp._phase = (centre.x * 0.37f) % 6.28f;
        sp.enabled = animate;
        return root;
    }

    void Update()
    {
        if (_arrow == null) return;
        // ease-out push forward, slow return: reads as "go this way"
        float t = Mathf.Repeat(Time.time * 1.1f + _phase, 1f);
        float k = t < 0.35f ? Mathf.Sin(t / 0.35f * Mathf.PI * 0.5f) : Mathf.Cos((t - 0.35f) / 0.65f * Mathf.PI * 0.5f);
        _arrow.localPosition = _base + _dir * (_amp * (k * 2f - 1f));
    }

    // ── procedural sprites (antialiased SDF, crisp at any zoom) ─────────
    static float Smooth(float edge, float d, float aa) => Mathf.Clamp01(0.5f - (d - edge) / aa);

    static float RoundRect(float x, float y, float hw, float hh, float r)
    {
        float qx = Mathf.Abs(x) - hw + r, qy = Mathf.Abs(y) - hh + r;
        float ox = Mathf.Max(qx, 0f), oy = Mathf.Max(qy, 0f);
        return Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(qx, qy), 0f) - r;
    }

    static Color Over(Color dst, Color src, float a)
    {
        a *= src.a; float oa = a + dst.a * (1f - a);
        if (oa <= 0.0001f) return new Color(0, 0, 0, 0);
        var c = (src * a + dst * dst.a * (1f - a)) / oa; c.a = oa; return c;
    }

    static Sprite BoardSprite
    {
        get
        {
            if (_board != null) return _board;
            const int W = 192, H = 136; const float PPU = 80f;                 // 2.4 × 1.7 u
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color[W * H];
            var ink = new Color(0.14f, 0.07f, 0.05f); var wood = new Color(0.62f, 0.36f, 0.19f); var woodHi = new Color(0.76f, 0.49f, 0.27f);
            var band = new Color(0.86f, 0.24f, 0.17f); var paper = new Color(1f, 0.95f, 0.83f); var paperLo = new Color(0.95f, 0.86f, 0.68f);
            float hw = W * 0.5f - 2f, hh = H * 0.5f - 2f;
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float fx = x + 0.5f - W * 0.5f, fy = y + 0.5f - H * 0.5f;
                    float d = RoundRect(fx, fy, hw, hh, 16f);
                    var c = new Color(0, 0, 0, 0);
                    c = Over(c, ink, Smooth(0f, d, 1.4f));                                           // outline
                    float grain = 0.5f + 0.5f * Mathf.Sin(fy * 0.55f + Mathf.Sin(fx * 0.05f) * 2.2f);
                    c = Over(c, Color.Lerp(wood, woodHi, grain * 0.6f + (fy > 0 ? 0.25f : 0f)), Smooth(-4f, d, 1.4f));   // wooden frame
                    c = Over(c, band, Smooth(-13f, d, 1.2f));                                        // vermilion band
                    c = Over(c, ink, Smooth(-17f, d, 1.2f) * 0.85f);                                 // thin inner line
                    c = Over(c, Color.Lerp(paperLo, paper, Mathf.Clamp01(0.55f + fy / H)), Smooth(-19f, d, 1.2f));   // paper panel
                    px[y * W + x] = c;
                }
            // four brass nails in the frame
            foreach (var n in new[] { new Vector2(-hw + 9f, -hh + 9f), new Vector2(hw - 9f, -hh + 9f), new Vector2(-hw + 9f, hh - 9f), new Vector2(hw - 9f, hh - 9f) })
                for (int y = 0; y < H; y++)
                    for (int x = 0; x < W; x++)
                    {
                        float fx = x + 0.5f - W * 0.5f - n.x, fy = y + 0.5f - H * 0.5f - n.y;
                        float r = Mathf.Sqrt(fx * fx + fy * fy);
                        if (r < 4f) px[y * W + x] = Over(px[y * W + x], r < 2.3f && fx < 0.5f && fy > -0.5f ? new Color(1f, 0.9f, 0.55f) : new Color(0.72f, 0.55f, 0.25f), Smooth(3f, r, 1.2f));
                    }
            tex.SetPixels(px); tex.Apply(false, true);
            return _board = Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(0.5f, 0.5f), PPU);
        }
    }

    // arrow pointing +x, centred, 1 u across
    static readonly Vector2[] ArrowPoly = { new Vector2(-0.44f, -0.13f), new Vector2(0.05f, -0.13f), new Vector2(0.05f, -0.36f), new Vector2(0.46f, 0f),
                                           new Vector2(0.05f, 0.36f), new Vector2(0.05f, 0.13f), new Vector2(-0.44f, 0.13f) };

    static float PolyDist(Vector2 p, Vector2[] v)
    {
        float d = float.MaxValue; bool inside = false;
        for (int i = 0, j = v.Length - 1; i < v.Length; j = i++)
        {
            Vector2 e = v[i] - v[j], w = p - v[j];
            Vector2 b = w - e * Mathf.Clamp01(Vector2.Dot(w, e) / Vector2.Dot(e, e));
            d = Mathf.Min(d, b.magnitude);
            if (((v[i].y > p.y) != (v[j].y > p.y)) && (p.x < (v[j].x - v[i].x) * (p.y - v[i].y) / (v[j].y - v[i].y) + v[i].x)) inside = !inside;
        }
        return inside ? -d : d;
    }

    static Sprite ArrowSprite
    {
        get
        {
            if (_arrowSpr != null) return _arrowSpr;
            const int S = 128;
            var tex = new Texture2D(S, S, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color[S * S];
            var ink = new Color(0.2f, 0.05f, 0.04f); var red = new Color(0.9f, 0.2f, 0.14f); var hi = new Color(1f, 0.45f, 0.32f);
            float aa = 1.3f / S;
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    var p = new Vector2((x + 0.5f) / S - 0.5f, (y + 0.5f) / S - 0.5f);
                    float d = PolyDist(p, ArrowPoly);
                    var c = new Color(0, 0, 0, 0);
                    c = Over(c, ink, Smooth(0.035f, d, aa));
                    c = Over(c, p.y > 0.02f ? Color.Lerp(red, hi, 0.55f) : red, Smooth(0f, d, aa));
                    px[y * S + x] = c;
                }
            tex.SetPixels(px); tex.Apply(false, true);
            return _arrowSpr = Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), S);
        }
    }

    static Sprite PostSprite
    {
        get
        {
            if (_post != null) return _post;
            const int W = 8, H = 32;
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var ink = new Color(0.14f, 0.07f, 0.05f); var wood = new Color(0.5f, 0.29f, 0.15f); var hi = new Color(0.66f, 0.42f, 0.22f);
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                    tex.SetPixel(x, y, x == 0 || x == W - 1 ? ink : x == 2 || x == 3 ? hi : wood);
            tex.Apply(false, true);
            return _post = Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(0.5f, 0.5f), W);   // 1 u wide × 4 u tall at scale 1
        }
    }
}
