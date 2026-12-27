using System.Collections.Generic;
using UnityEngine;

/// KRIS 12-27 19:2x (plan #35): CLIMB ROPE — replaces the old grab-and-swing rope (RopeSwing, «непонятная»).
/// A thick braided rope hanging from a wooden peg, drawn BEHIND the racers, no collision.
/// While your body overlaps it you can press JUMP again and again (every press = a jump, the rope refills it) →
/// climb by tapping; falling inside it you slide down slowly (grip). Leave the rope = normal single-jump rules.
/// Bots: falling inside a rope below where they want to be → they tap their way up the same way (AIPlayer).
/// Block: BlockType.Rope, anchor = top centre (b.y + b.h/2), h = length.
public class ClimbRope : MonoBehaviour
{
    public float length = 4.5f;
    public static readonly List<ClimbRope> All = new List<ClimbRope>();

    public const float JUMP_K = 0.86f;     // rope jump = 86 % of a ground jump (≈ 2.5 u per tap)
    public const float SLIDE_VY = -3.6f;
    public const float COYOTE = 0.12f;
    public const float CATCH = 0.45f;     // extra reach of the hang (no direction held → the rope pulls you onto its line)    // press up to this long after leaving the rope still climbs   // grip: falling inside the rope is capped at this
    const float HALF_W = 0.30f;            // reach from the rope line to the body edge

    Transform _swing; float _t, _wiggle, _phase;
    Vector2 Anchor => transform.position;

    void OnEnable() { if (!All.Contains(this)) All.Add(this); }
    void OnDisable() { All.Remove(this); }

    /// The rope this body overlaps (null = none). Body must be inside the band around the rope line and below the peg.
    public static ClimbRope At(Bounds b, float extra = 0f)
    {
        for (int i = 0; i < All.Count; i++)
        {
            var r = All[i]; if (r == null) continue;
            Vector2 a = r.Anchor;
            if (Mathf.Abs(b.center.x - a.x) > b.extents.x * 0.7f + HALF_W + extra) continue;
            if (b.min.y > a.y - 0.25f || b.max.y < a.y - r.length) continue;
            return r;
        }
        return null;
    }

    public void Wiggle(float dir) { _wiggle = Mathf.Clamp(_wiggle + dir * 2.2f, -4f, 4f); }

    void Start()
    {
        _phase = (transform.position.x * 0.37f) % 6.28f;
        _swing = new GameObject("swing").transform; _swing.SetParent(transform, false);
        // the rope: tiled braid, top at the anchor
        var sr = new GameObject("braid").AddComponent<SpriteRenderer>();
        sr.transform.SetParent(_swing, false);
        sr.sprite = BraidSprite; sr.drawMode = SpriteDrawMode.Tiled; sr.size = new Vector2(0.34375f, length); sr.transform.localScale = new Vector3(1.25f, 1f, 1f);   // 11 px wide → 0.43 u
        sr.transform.localPosition = new Vector3(0f, -length * 0.5f, 0f); sr.sortingOrder = -3;
        // knots every ~1.1 u = hand holds (readable «climb me» rhythm)
        for (float y = 0.9f; y < length - 0.6f; y += 1.1f)
            Contraption.Part(_swing, "hold", KnotSprite, new Vector3(0f, -y, 0f), new Vector3(0.62f, 0.62f, 1f), -2);
        // bottom: a big knot + frayed tassel
        Contraption.Part(_swing, "endknot", KnotSprite, new Vector3(0f, -length + 0.12f, 0f), Vector3.one, -2);
        Contraption.Part(_swing, "tassel", TasselSprite, new Vector3(0f, -length - 0.05f, 0f), Vector3.one, -3);
        // top: wooden peg with an iron ring (not part of the swing)
        Contraption.Part(transform, "peg", PegSprite, new Vector3(0f, 0.05f, 0f), Vector3.one, -2);
        Contraption.Part(transform, "ring", RingSprite, new Vector3(0f, -0.08f, 0f), Vector3.one, -1);
    }

    void Update()
    {
        _t += Time.deltaTime;
        _wiggle = Mathf.MoveTowards(_wiggle, 0f, Time.deltaTime * 3f);
        float deg = Mathf.Sin(_t * 1.25f + _phase) * 1.2f + Mathf.Sin(_t * 9f) * _wiggle;
        if (_swing != null) _swing.localRotation = Quaternion.Euler(0f, 0f, deg);
    }

    // ── art (procedural, pixel style like the other contraptions) ──
    static Sprite _braid, _knot, _tassel, _peg, _ring;
    static readonly Color Out = new Color(0.20f, 0.12f, 0.06f), Light = new Color(0.93f, 0.76f, 0.48f),
                          Mid = new Color(0.72f, 0.52f, 0.29f), Dark = new Color(0.50f, 0.33f, 0.17f);

    static Sprite BraidSprite
    {
        get
        {
            if (_braid != null) return _braid;
            const int W = 11, H = 16;
            var t = new Texture2D(W, H) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat };
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    Color c;
                    if (x == 0 || x == W - 1) c = Out;
                    else
                    {
                        // two strands twisting: diagonal bands, a dark seam between them, a highlight column on the left
                        int d = (x + y) % 8;
                        c = d == 0 ? Dark : d < 4 ? Light : Mid;
                        if (x == 1 || x == W - 2) c = Color.Lerp(c, Dark, 0.55f);
                        if (x == 3 && d != 0) c = Color.Lerp(c, Color.white, 0.18f);
                    }
                    t.SetPixel(x, y, c);
                }
            t.Apply();
            _braid = Sprite.Create(t, new Rect(0, 0, W, H), new Vector2(0.5f, 0.5f), 32f, 0, SpriteMeshType.FullRect);
            return _braid;
        }
    }
    static Sprite KnotSprite => _knot ??= Contraption.Tex(16, 12, (x, y) =>
    {
        float dx = (x - 7.5f) / 8f, dy = (y - 5.5f) / 6f, r = dx * dx + dy * dy;
        if (r > 1f) return Contraption.C;
        if (r > 0.62f) return Out;
        return (x + y * 2) % 7 == 0 ? Dark : y > 6 ? Light : Mid;
    }, new Vector2(0.5f, 0.5f), 32f);
    static Sprite TasselSprite => _tassel ??= Contraption.Tex(14, 14, (x, y) =>
    {
        int half = 2 + (13 - y) * 5 / 13;                // widens downward
        int dx = Mathf.Abs(x - 7);
        if (dx > half) return Contraption.C;
        if (y < 3 && (x % 3 == 0)) return Contraption.C;  // frayed ends
        return x % 3 == 1 ? Light : dx == half ? Out : Mid;
    }, new Vector2(0.5f, 1f), 32f);
    static Sprite PegSprite => _peg ??= Contraption.Tex(30, 9, (x, y) =>
    {
        if (x == 0 || x == 29 || y == 0 || y == 8) return Out;
        return y > 5 ? Contraption.Wood : y == 1 ? Contraption.WoodDark : new Color(0.52f, 0.34f, 0.19f);
    }, new Vector2(0.5f, 0.5f), 32f);
    static Sprite RingSprite => _ring ??= Contraption.Tex(12, 12, (x, y) =>
    {
        float dx = x - 5.5f, dy = y - 5.5f, r = Mathf.Sqrt(dx * dx + dy * dy);
        if (r > 5.8f || r < 3.0f) return Contraption.C;
        return r > 5f || r < 3.7f ? new Color(0.15f, 0.15f, 0.18f) : new Color(0.55f, 0.56f, 0.62f);
    }, new Vector2(0.5f, 0.5f), 32f);
}
