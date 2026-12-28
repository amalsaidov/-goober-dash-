using UnityEngine;

/// Invisible trigger: every racer (human or bot) that passes it respawns here after a fall
/// for the rest of the round. Spawn point = ground under the checkpoint (raycast), +1 unit.
public class Checkpoint : MonoBehaviour
{
    private SpriteRenderer sr;
    private Vector3 _spawn; bool _hasSpawn;

    void Awake() => sr = GetComponent<SpriteRenderer>();

    /// review2 #101: live checkpoints of the current map (FinishLine counts how many of them a racer touched)
    public static readonly System.Collections.Generic.List<Checkpoint> All = new System.Collections.Generic.List<Checkpoint>();
    void OnEnable() { if (!All.Contains(this)) All.Add(this); }
    void OnDisable() => All.Remove(this);
    /// (touched, total) over the active checkpoints for this racer
    public static (int k, int n) Count(RacePlayer rp)
    {
        int k = 0, n = 0;
        foreach (var c in All)
        {
            if (c == null || !c.isActiveAndEnabled) continue;
            n++; if (rp != null && rp.cpSeen.Contains(c.GetInstanceID())) k++;
        }
        return (k, n);
    }

    /// review-2: thin 4.5-5 u columns could be cleared by a dash-jump (apex up to ~6.8 u) → the run kept an older respawn.
    /// Stretch the trigger up to the next ceiling, at least MIN_H tall (map geometry and the spawn raycast untouched).
    const float MIN_H = 10f;
    void Start()
    {
        var bc = GetComponent<BoxCollider2D>(); if (bc == null) return;
        Physics2D.SyncTransforms();
        var b = bc.bounds; float bottom = b.min.y, top = b.max.y;
        if (b.size.y >= MIN_H) return;
        int mask = LayerMask.GetMask("Ground"); if (mask == 0) mask = ~0;
        float newTop = bottom + MIN_H;
        foreach (var h in Physics2D.RaycastAll(new Vector2(b.center.x, top), Vector2.up, newTop - top, mask))
            if (h.collider != null && !h.collider.isTrigger && h.distance > 0.01f) { newTop = Mathf.Min(newTop, h.point.y); }
        float sy = Mathf.Abs(transform.lossyScale.y); if (sy < 1e-4f) return;
        bc.size = new Vector2(bc.size.x, (newTop - bottom) / sy);
        bc.offset = new Vector2(bc.offset.x, ((newTop + bottom) * 0.5f - transform.position.y) / sy);
    }

    // ── ORCH 23:5x (3): a visible checkpoint flag (the trigger was invisible; once touched only a faint 0.4-u green pole
    // showed, hidden behind the hero). Pole + pennant on the ground the checkpoint respawns on; the pennant turns green and
    // the lantern glow lights when the player reaches it. Only when the checkpoint really stands on that ground.
    SpriteRenderer _flag, _flagGlow; float _litT = -9f; Vector3 _flagBase;
    void BuildFlag()
    {
        if (_flag != null || (Application.absoluteURL ?? "").Contains("cpflag=0")) return;
        var bc = GetComponent<BoxCollider2D>();
        float bottom = bc != null ? bc.bounds.min.y : transform.position.y - transform.lossyScale.y * 0.5f;
        Vector3 sp = SpawnPos(); float gy = sp.y - 1f;
        if (gy < bottom - 0.8f || gy > bottom + Mathf.Max(1.5f, transform.lossyScale.y * 0.5f)) return;   // spawn ground far below: not a standing post
        var root = new GameObject("cpFlag").transform;               // own root: the trigger's scale (0.4 x h) must not stretch it
        root.position = new Vector3(transform.position.x, gy, 0.1f);
        _flagBase = root.position;
        _flagGlow = Contraption.Part(root, "glow", PowerUp.GlowSprite(), new Vector3(0.3f, 1.35f, 0.05f), Vector3.one * 1.6f, -4);
        _flagGlow.color = new Color(0.4f, 1f, 0.5f, 0f);
        Contraption.Part(root, "pole", PoleSprite, Vector3.zero, Vector3.one, 2);
        _flag = Contraption.Part(root, "pennant", PennantSprite, new Vector3(0.06f, 1.42f, 0f), Vector3.one, 2);
        _flag.color = new Color(0.9f, 0.27f, 0.22f);
        root.SetParent(transform.parent, true);
    }
    void Update()
    {
        if (_flag == null) { if (Time.frameCount % 30 == 0 && Time.timeSinceLevelLoad > 0.5f) BuildFlag(); if (_flag == null) return; }
        float t = Time.time, lit = _litT > 0f ? Mathf.Clamp01((t - _litT) / 0.25f) : 0f;
        _flag.transform.localScale = new Vector3(1f + Mathf.Sin(t * 5f + _flagBase.x) * 0.07f, 1f + Mathf.Sin(t * 7f + _flagBase.x) * 0.04f, 1f);
        _flag.color = Color.Lerp(new Color(0.9f, 0.27f, 0.22f), new Color(0.35f, 0.95f, 0.45f), lit);
        float pop = _litT > 0f && t - _litT < 0.35f ? Mathf.Sin((t - _litT) / 0.35f * Mathf.PI) * 0.6f : 0f;
        _flagGlow.color = new Color(0.4f, 1f, 0.5f, lit * (0.45f + 0.08f * Mathf.Sin(t * 3f)) + pop * 0.4f);
        _flagGlow.transform.localScale = Vector3.one * (1.6f + pop);
    }
    static Sprite _poleS, _pennS;
    // 3 x 24 px at 16 ppu: dark lacquered pole with a gold knob, pivot at its foot
    static Sprite PoleSprite => _poleS ??= Contraption.Tex(4, 26, (x, y) =>
    {
        if (y >= 23) return (x == 0 || x == 3) && (y == 23 || y == 25) ? new Color(0, 0, 0, 0) : (y == 25 || x == 0 || x == 3 ? new Color(0.45f, 0.32f, 0.08f) : Contraption.Gold);
        if (x == 0 || x == 3) return new Color(0, 0, 0, 0);
        return x == 1 ? new Color(0.22f, 0.12f, 0.1f) : new Color(0.36f, 0.2f, 0.14f);
    }, new Vector2(0.5f, 0f), 16);
    // triangular pennant 11 x 9 px, white (tinted), dark outline, pivot at the pole side
    static Sprite PennantSprite => _pennS ??= Contraption.Tex(11, 9, (x, y) =>
    {
        float half = 4.5f * (1f - x / 11f) + 0.3f, dy = Mathf.Abs(y - 4f);
        if (dy > half) return new Color(0, 0, 0, 0);
        bool edge = dy > half - 1.1f || x == 0;
        if (edge) return new Color(0.12f, 0.08f, 0.1f);
        return y < 4 && dy > 1.2f ? new Color(0.82f, 0.82f, 0.82f) : Color.white;   // a little shade on the lower half
    }, new Vector2(0f, 0.5f), 16);

    Vector3 SpawnPos()
    {
        if (_hasSpawn) return _spawn;
        var top = transform.position + Vector3.up * (transform.lossyScale.y * 0.5f);
        int mask = LayerMask.GetMask("Ground");
        // Review 2026-12-19: when the trigger's top poked into a ceiling the first hit was that rock at distance 0
        // → racers respawned INSIDE rock (Caverns 78,61.5: 34 of 61 deaths). Skip hits that start inside solids
        // and anything that isn't real ground (triggers), and make sure the spawn box is free.
        var hits = Physics2D.RaycastAll(top, Vector2.down, transform.lossyScale.y + 20f, mask == 0 ? ~0 : mask);
        Vector3? sp = null;
        foreach (var h in hits)
        {
            if (h.collider == null || h.collider.isTrigger || h.distance <= 0.01f) continue;
            var p = (Vector3)h.point + Vector3.up * 1.0f;
            bool blocked = false;
            foreach (var o in Physics2D.OverlapBoxAll(p, new Vector2(0.8f, 1.2f), 0f, mask == 0 ? ~0 : mask))
                if (o != null && !o.isTrigger) { blocked = true; break; }
            if (blocked) continue;
            sp = p; break;
        }
        _spawn = sp ?? transform.position + Vector3.up * 2f;
        _spawn.z = 0f; _hasSpawn = true;
        return _spawn;
    }

    bool _heard;
    void OnTriggerEnter2D(Collider2D other)
    {
        var rp = other.GetComponent<RacePlayer>() ?? other.GetComponentInParent<RacePlayer>();
        if (rp == null) return;
        rp.cpSeen.Add(GetInstanceID());
        if (rp.isHuman && !_heard) { _heard = true; Sfx.Play("checkpoint", 0.8f); }
        if (!rp.SetCheckpoint(SpawnPos())) return;   // an older checkpoint (switchback) doesn't move the respawn back
        var pc = other.GetComponent<PlayerController>();
        if (pc != null)
        {
            pc.UpdateSpawnPoint(SpawnPos());
            if (_flag == null && sr) sr.color = new Color(0.2f, 1f, 0.4f, 0.10f);   // faint confirmation tint (no flag here)
            if (_litT < 0f) _litT = Time.time;
        }
    }
}
