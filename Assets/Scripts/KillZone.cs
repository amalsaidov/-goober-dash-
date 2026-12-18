using UnityEngine;

/// <summary>
/// Placed in trigger zones below major gaps.
/// Instantly respawns any player or bot that enters the trigger.
/// </summary>
public class KillZone : MonoBehaviour
{
    void OnTriggerEnter2D(Collider2D other)
    {
        var rp = other.GetComponent<RacePlayer>();
        if (rp == null) return;
        // a shield eats small hazards (spikes, saws) — never the bottomless pits
        var buffs = other.GetComponent<RacerBuffs>();
        if (buffs != null && GetComponent<Collider2D>() is Collider2D c && c.bounds.size.y <= 1.6f && buffs.TryAbsorb()) return;
        rp.Respawn();
    }
}
