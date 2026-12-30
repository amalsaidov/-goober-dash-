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
        if (GetComponent<ContactShadow>() == null) gameObject.AddComponent<ContactShadow>();   // S1 graphics ▸ shadows
        if (isHuman && GetComponent<PlayerRing>() == null) gameObject.AddComponent<PlayerRing>();   // task 46: gold ring under YOUR feet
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

    /// Kris 00:25: an eliminated human who picks ПРИЗРАК comes back (inactive after the fade) as a free-flying ghost.
    public void ReviveAsGhostHost(bool moveTo, Vector3 at)
    {
        StopAllCoroutines();
        if (!gameObject.activeSelf) gameObject.SetActive(true);
        if (moveTo) Teleport(at);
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
        _hasCheckpoint = false; _cpRem = float.MaxValue; cpSeen.Clear();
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
    /// review2 #101: instance ids of every checkpoint trigger touched this round (FinishLine rejects a human finish that skipped most of them)
    [System.NonSerialized] public readonly System.Collections.Generic.HashSet<int> cpSeen = new System.Collections.Generic.HashSet<int>();

    float _cpRem = float.MaxValue;
    /// review-2: route order — a checkpoint further from the finish than the current one (falling back through an earlier
    /// column on a switchback map) is ignored. Distance = bot route graph seconds-to-finish; no graph → latest wins.
    public bool SetCheckpoint(Vector3 p)
    {
        if (_hasCheckpoint && (p - _checkpoint).sqrMagnitude < 0.01f) return true;
        float r = float.MaxValue;
        var g = NavGraph.Current;
        if (g != null) r = g.Remaining((Vector2)p + Vector2.down * 0.5f);
        if (_hasCheckpoint && r < float.MaxValue && _cpRem < float.MaxValue && r > _cpRem + 0.5f)
        {
            if (isHuman) Debug.Log($"[Checkpoint] ignored older {p.x:F1},{p.y:F1} rem={r:F1} > {_cpRem:F1}");
            return false;
        }
        _checkpoint = p; _hasCheckpoint = true; _cpRem = r;
        if (isHuman) Debug.Log($"[Checkpoint] set {p.x:F1},{p.y:F1} rem={(r < float.MaxValue ? r.ToString("F1") : "-")}");
        return true;
    }

    /// BAG2 death-cause log: callers set Why right before Respawn(); ?deathlog=1 also shows it on screen for the human
    [System.NonSerialized] public string Why;
    static bool? __deathLog_u; static bool _deathLog => __deathLog_u ??= (Application.absoluteURL ?? "").Contains("deathlog=1");   // lazy: a static initializer reading absoluteURL throws inside the editor serializer (broke level0 on iOS)
    static bool? __botDeathLog_u; static bool _botDeathLog => __botDeathLog_u ??= (Application.absoluteURL ?? "").Contains("botlog=1");   // lazy: a static initializer reading absoluteURL throws inside the editor serializer (broke level0 on iOS)
    public void Respawn()
    {
        string why = string.IsNullOrEmpty(Why) ? "?" : Why; Why = null;
        if (isHuman || _botDeathLog)
        {
            var aiAct = isHuman ? null : GetComponent<AIPlayer>();
            Debug.Log($"[Death] {name} cause={why} at ({transform.position.x:F1},{transform.position.y:F1})" + (aiAct != null ? $" act={aiAct.Act} {Time.time - aiAct.ActAt:F1}s" : ""));
        }
        if (isHuman && _deathLog) UIManager.Instance?.ShowMessage("DEATH: " + why, new Color(1f, 0.5f, 0.4f), true);
        // E3 survival final: any death (lava, saw, spikes, falling out) knocks you out instead of respawning
        if (RaceManager.Instance != null && RaceManager.Instance.SurvivalKill(this)) return;
        // task 49 (G9): brief grace for the human — a second hazard kill right at the checkpoint within the beat + 0.6 s is
        // ignored (falling out of the world still respawns)
        if (isHuman && InGrace && !why.Contains("y-12") && (transform.position - (_hasCheckpoint ? _checkpoint : spawnPoint)).sqrMagnitude < 9f)
        { Debug.Log($"[Death] grace: ignored {why}"); return; }
        if (isHuman) MatchLog.Fall();
        GravFlip.Clear(GetComponent<Rigidbody2D>());   // CV2 trial E: a fall ends the gravity flip
        if (isHuman) Debug.Log($"[Respawn] human died at ({transform.position.x:F1},{transform.position.y:F1})");
        if (BotSim.Active) Debug.Log($"[Fall] {name} died at ({transform.position.x:F1},{transform.position.y:F1}) t={Time.time:F1} -> {(_hasCheckpoint ? _checkpoint : spawnPoint)}");
        lastRespawnTime = Time.time;
        if (isHuman) { Sfx.Play("death"); Haptics.Buzz(2); DeathBeat(_hasCheckpoint ? _checkpoint : spawnPoint); }
        Teleport(_hasCheckpoint ? _checkpoint : spawnPoint);
        var rb = GetComponent<Rigidbody2D>();
        if (rb) rb.linearVelocity = Vector2.zero;
        ClearMotion();
        Respawned?.Invoke(this);
    }
    /// CV2 trial E: the crown drops when its holder falls
    public static event System.Action<RacePlayer> Respawned;

    // ── task 49 (G9): death beat for the human only (bots keep the instant respawn) ──────────────────────────
    public const float BEAT_HOLD = 0.22f, BEAT_POP = 0.2f, BEAT_GRACE = 0.6f;
    /// time of the human's last death beat (CharacterRunner: hidden → pop → blink)
    [System.NonSerialized] public float beatT = -99f;
    public bool InGrace => Time.time - beatT < BEAT_HOLD + BEAT_POP + BEAT_GRACE;
    void DeathBeat(Vector3 to)
    {
        beatT = Time.time;
        Vector2 at = transform.position;
        var cr = GetComponent<CharacterRunner>();
        int order = cr != null && cr.BodyRenderer != null ? cr.BodyRenderer.sortingOrder : 5;
        DashFx.DeathPoof(at, order);
        if (TryGetComponent<PlayerController>(out var pc)) pc.freezeUntil = Time.time + BEAT_HOLD;
        // far respawn → the view lingers on the poof, then cuts; a near one just eases over (no cut jolt)
        var cam = Camera.main; var cf = cam != null ? cam.GetComponent<CameraFollow>() : null;
        if (cf != null && cf.target == transform)
        {
            float halfW = cam.orthographicSize * cam.aspect;
            Vector2 d = (Vector2)to - at;
            if (Mathf.Abs(d.x) > halfW * 0.6f || Mathf.Abs(d.y) > cam.orthographicSize * 0.6f) cf.HoldThenSnap(BEAT_HOLD);
        }
    }

    /// FIX1: boulder hit = back to the last checkpoint (like a fall) + a little upward shove; bots re-plan their route.
    public void KnockToCheckpoint()
    {
        if (isHuman && InGrace) return;   // task 49: no second knock during the respawn beat
        Why = "boulder";
        Respawn();
        if (!isActiveAndEnabled) return;
        if (TryGetComponent<Rigidbody2D>(out var rb)) rb.linearVelocity = new Vector2(0f, 7f);
        if (TryGetComponent<AIPlayer>(out var ai)) ai.ResetWaypoint();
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
        _hasCheckpoint = false; _cpRem = float.MaxValue; cpSeen.Clear();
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
    /// M22: stand on a start pod without moving the spawn point.
    public void PlaceAt(Vector3 p) => Teleport(p);

    void Teleport(Vector3 p)
    {
        var body = GetComponent<Rigidbody2D>();
        if (body != null) { body.position = p; body.linearVelocity = Vector2.zero; }
        transform.position = p;
        var cf = CameraFollow.Instance;
        if (isHuman && cf != null && cf.target == transform) cf.Snap();   // clean cut, no whip-pan back across the map
    }
}
