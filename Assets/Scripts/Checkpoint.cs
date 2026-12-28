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
            if (sr) sr.color = new Color(0.2f, 1f, 0.4f, 0.10f);   // faint confirmation tint
        }
    }
}
