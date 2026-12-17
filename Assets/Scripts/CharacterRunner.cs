using System.Collections.Generic;
using UnityEngine;

/// Pixel-art character visual for a player/bot (replaces the procedural PlayerVisual).
/// Loads 4 run frames from Resources/Characters/&lt;set&gt;_0..3 (pre-chroma-keyed PNGs,
/// feet-aligned, pivot bottom-center), shows them on a child SpriteRenderer that is
/// counter-scaled to undo the player root's non-uniform scale (0.88 x 1.38), animates
/// the run cycle while moving, and flips to face travel direction. Hides the plain root box.
public class CharacterRunner : MonoBehaviour
{
    public static readonly string[] SETS =
        { "hoodie", "flowers", "mechanic", "athlete", "courier" };

    public int   setIndex    = 0;
    public float worldHeight = 1.9f;   // on-screen height in world units
    public float fps         = 11f;

    // Character the human player picked in the menu (-1 = use the slot default).
    public static int PlayerChoice = -1;

    SpriteRenderer _root, _sr;
    Rigidbody2D    _rb;
    Transform      _t;
    Sprite[]       _frames;
    float          _anim;

    void Awake()
    {
        _root = GetComponent<SpriteRenderer>();
        _rb   = GetComponent<Rigidbody2D>();

        // The human player uses the menu-selected character if one was chosen.
        var rp = GetComponent<RacePlayer>();
        if (rp != null && rp.isHuman && PlayerChoice >= 0) setIndex = PlayerChoice;

        LoadFrames();
        if (_frames == null || _frames.Length == 0) return;

        // Hide the plain root box (keep the component so color/theme scripts don't break).
        if (_root != null) { var c = _root.color; c.a = 0f; _root.color = c; }

        var go = new GameObject("CharSprite");
        _t = go.transform;
        _t.SetParent(transform, false);

        // Undo the root's non-uniform scale so the character isn't stretched.
        Vector3 ps = transform.localScale;
        _t.localScale = new Vector3(ps.x != 0 ? 1f / ps.x : 1f,
                                    ps.y != 0 ? 1f / ps.y : 1f, 1f);
        _t.localPosition = new Vector3(0f, -0.5f, 0f);   // feet at collider bottom

        _sr = go.AddComponent<SpriteRenderer>();
        _sr.sprite = _frames[0];
        _sr.sortingOrder = (_root != null ? _root.sortingOrder : 2) + 1;
        if (_root != null) _sr.sortingLayerID = _root.sortingLayerID;
    }

    void LoadFrames()
    {
        string set = SETS[Mathf.Abs(setIndex) % SETS.Length];
        var list = new List<Sprite>();
        for (int i = 0; i < 4; i++)
        {
            var tex = Resources.Load<Texture2D>("Characters/" + set + "_" + i);
            if (tex == null) continue;
            tex.filterMode = FilterMode.Point;   // crisp pixel-art (no bilinear blur when scaled)
            float ppu = tex.height / worldHeight;
            list.Add(Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height),
                                   new Vector2(0.5f, 0f), ppu));
        }
        _frames = list.ToArray();
    }

    /// Switch character at runtime (called when the player picks one in the menu).
    public void SetCharacter(int idx)
    {
        setIndex = Mathf.Abs(idx) % SETS.Length;
        LoadFrames();
        if (_sr != null && _frames != null && _frames.Length > 0)
        {
            _anim = 0f;
            _sr.sprite = _frames[0];
        }
    }

    void Update()
    {
        if (_sr == null || _frames.Length == 0) return;

        float vx = _rb != null ? _rb.linearVelocity.x : 0f;

        if (Mathf.Abs(vx) > 0.1f)                 // face travel direction
        {
            var s = _t.localScale;
            float m = Mathf.Abs(s.x);
            s.x = vx >= 0 ? m : -m;
            _t.localScale = s;
        }

        int frame;
        if (Mathf.Abs(vx) > 0.3f)                 // animate while running
        {
            _anim += Time.deltaTime * fps;
            frame = ((int)_anim) % _frames.Length;
        }
        else frame = 0;
        _sr.sprite = _frames[frame];
    }
}
