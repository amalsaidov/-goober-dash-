using System.Collections;
using UnityEngine;

public class RacePlayer : MonoBehaviour
{
    public bool isHuman = false;
    public bool hasFinished = false;

    private Vector3 spawnPoint;
    public  Vector3 SpawnPoint => spawnPoint;
    private Color   originalColor;

    void Start()
    {
        spawnPoint    = transform.position;
        var sr        = GetComponent<SpriteRenderer>();
        if (sr) originalColor = sr.color;
    }

    /// Move the racer's start (used when a community map replaces the built-in track).
    public void SetSpawn(Vector3 p)
    {
        spawnPoint = p; Teleport(p);
        var rb = GetComponent<Rigidbody2D>(); if (rb) rb.linearVelocity = Vector2.zero;
        var pc = GetComponent<PlayerController>(); if (pc) pc.UpdateSpawnPoint(p);
    }

    public void OnRaceStart()
    {
        var ai = GetComponent<AIPlayer>();
        if (ai) ai.canMove = true;

        var pc = GetComponent<PlayerController>();
        if (pc) pc.canControl = true;
    }

    public void Eliminate()
    {
        var ai = GetComponent<AIPlayer>();
        if (ai) ai.canMove = false;

        var pc = GetComponent<PlayerController>();
        if (pc) pc.canControl = false;

        var rb = GetComponent<Rigidbody2D>();
        if (rb) rb.linearVelocity = Vector2.zero;

        // A5: the root box is invisible (CharacterRunner hides it) → the old grey tint was never seen and the racer
        // just popped out. Now the painted body turns into a translucent ghost with a sakura-petal halo and floats off.
        if (!TryGetComponent<GhostFx>(out var ghost)) ghost = gameObject.AddComponent<GhostFx>();
        ghost.Begin();

        if (isHuman)
            UIManager.Instance?.ShowMessage(
                LocalizationManager.Instance?.Get("msg.youreout") ?? "YOU'RE OUT!", Color.red, true);

        StartCoroutine(FadeAndDisable());
    }

    IEnumerator FadeAndDisable()
    {
        yield return new WaitForSeconds(GhostFx.DURATION);
        gameObject.SetActive(false);
    }

    // Revive for Play Again / Return to Main Menu
    public void Revive()
    {
        StopAllCoroutines();
        gameObject.SetActive(true);
        if (TryGetComponent<GhostFx>(out var ghost)) ghost.End();   // opaque again, collider/physics back, halo gone
        hasFinished = false;
        _hasCheckpoint = false;
        Teleport(spawnPoint);
        if (TryGetComponent<CharacterRunner>(out var cr)) cr.ResetPose();

        var rb = GetComponent<Rigidbody2D>();
        if (rb) rb.linearVelocity = Vector2.zero;

        var sr = GetComponent<SpriteRenderer>();
        if (sr) sr.color = originalColor;

        var ai = GetComponent<AIPlayer>();
        if (ai) { ai.canMove = false; ai.ResetWaypoint(); }

        var pc = GetComponent<PlayerController>();
        if (pc) pc.canControl = false;
    }

    /// <summary>Teleport to last known spawn point and zero velocity (used by KillZone).</summary>
    [System.NonSerialized] public float lastRespawnTime = -99f;   // CharacterRunner shows the 'hurt' pose

    // Last checkpoint reached this round (falls respawn here, not at the start line).
    Vector3 _checkpoint; bool _hasCheckpoint;

    public void SetCheckpoint(Vector3 p)
    {
        // courses now turn back and climb, so "forward" isn't +x: the latest checkpoint touched wins
        if (_hasCheckpoint && (p - _checkpoint).sqrMagnitude < 0.01f) return;
        _checkpoint = p; _hasCheckpoint = true;
    }

    public void Respawn()
    {
        // E3 survival final: any death (lava, saw, spikes, falling out) knocks you out instead of respawning
        if (RaceManager.Instance != null && RaceManager.Instance.SurvivalKill(this)) return;
        if (BotSim.Active) Debug.Log($"[Fall] {name} died at ({transform.position.x:F1},{transform.position.y:F1}) t={Time.time:F1} -> {(_hasCheckpoint ? _checkpoint : spawnPoint)}");
        lastRespawnTime = Time.time;
        if (isHuman) Sfx.Play("death");
        Teleport(_hasCheckpoint ? _checkpoint : spawnPoint);
        var rb = GetComponent<Rigidbody2D>();
        if (rb) rb.linearVelocity = Vector2.zero;
        ClearMotion();
    }

    /// A shove / boost must not survive a respawn (review: shoved racers slid ~22 u off the checkpoint ledge).
    void ClearMotion()
    {
        if (TryGetComponent<RacerBody>(out var body)) { body.ExtVx = 0f; body.IntentVx = 0f; }
        if (TryGetComponent<PlayerController>(out var pc)) pc.ResetMotion();   // ice slide / boosts carried through respawns
    }

    public void ResetForRound()
    {
        if (TryGetComponent<GhostFx>(out var ghost)) ghost.End();   // nobody starts a round translucent
        ClearMotion();
        if (TryGetComponent<PlayerController>(out var rpc)) { rpc.padBonus = 0f; rpc.orbBonus = 0f; rpc.isBoosted = false; }
        _hasCheckpoint = false;
        Teleport(spawnPoint);
        if (TryGetComponent<CharacterRunner>(out var cr)) cr.ResetPose();   // face right, idle — not whatever the last round left
        hasFinished = false;
        if (TryGetComponent<RacerBuffs>(out var buffs)) buffs.Clear();

        var rb = GetComponent<Rigidbody2D>();
        if (rb) rb.linearVelocity = Vector2.zero;

        var sr = GetComponent<SpriteRenderer>();
        if (sr) sr.color = isHuman ? new Color(0.2f, 0.55f, 1f) : originalColor;

        var ai = GetComponent<AIPlayer>();
        if (ai) ai.ResetWaypoint();

        var pc = GetComponent<PlayerController>();
        if (pc) pc.canControl = false;
        if (ai) ai.canMove = false;
    }

    /// Move a rigidbody racer instantly. With interpolation on, writing only transform.position gets
    /// overwritten by the interpolated pose → the racer stays where it died (respawn loop).
    void Teleport(Vector3 p)
    {
        var body = GetComponent<Rigidbody2D>();
        if (body != null) { body.position = p; body.linearVelocity = Vector2.zero; }
        transform.position = p;
        var cf = CameraFollow.Instance;
        if (isHuman && cf != null && cf.target == transform) cf.Snap();   // clean cut, no whip-pan back across the map
    }
}
