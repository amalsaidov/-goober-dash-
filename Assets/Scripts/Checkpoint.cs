using UnityEngine;

/// Invisible trigger: every racer (human or bot) that passes it respawns here after a fall
/// for the rest of the round. Spawn point = ground under the checkpoint (raycast), +1 unit.
public class Checkpoint : MonoBehaviour
{
    private SpriteRenderer sr;
    private Vector3 _spawn; bool _hasSpawn;

    void Awake() => sr = GetComponent<SpriteRenderer>();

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
        if (rp.isHuman && !_heard) { _heard = true; Sfx.Play("checkpoint", 0.8f); }
        rp.SetCheckpoint(SpawnPos());
        var pc = other.GetComponent<PlayerController>();
        if (pc != null)
        {
            pc.UpdateSpawnPoint(SpawnPos());
            if (sr) sr.color = new Color(0.2f, 1f, 0.4f, 0.10f);   // faint confirmation tint
        }
    }
}
