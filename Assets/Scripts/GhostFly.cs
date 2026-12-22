using UnityEngine;
using UnityEngine.InputSystem;

/// D4 (Kris 17:39): after finishing, the human can pick ПРИЗРАК and fly around the track as a translucent haloed ghost.
/// Physics body and colliders are off (GhostFx), so racers, coins, pads and kill zones ignore it — it can't affect anyone.
/// Movement is a manual circle cast against the level only, so it still can't pass through walls.
/// Controls: left/right (arrows, A/D, touch), up = jump / W / Up / Space, down = S / Down; no input = slow drift down.
public class GhostFly : MonoBehaviour
{
    const float SPEED_X = 8f, SPEED_UP = 6.5f, SPEED_DOWN = 6f, SINK = 0.9f, ACCEL = 10f;
    float _r = 0.4f; Vector2 _off; Vector2 _v; float _floorY = -999f, _ceilY = 999f;
    ContactFilter2D _filter;
    readonly RaycastHit2D[] _hits = new RaycastHit2D[8];
    GhostFx _fx;

    // ── M1 (Kris 00:51): PHYSICAL ghost after finishing — the normal controller runs/jumps/dashes and the world reacts
    // (pads, ropes, ziplines, wind…), but racers pass through it and it takes nothing from them (coins, power-ups,
    // crumble tiles ignore it — see IsPhys guards). Begin() below = the FLY toggle (no physics, free flight).
    public static GameObject PhysHost { get; private set; }
    public static bool IsPhys(Component c) => PhysHost != null && c != null && c.gameObject == PhysHost;

    public static void BeginPhysical(GameObject hero)
    {
        if (hero == null) return;
        Stop(hero);
        if (!hero.TryGetComponent<GhostFx>(out var fx)) fx = hero.AddComponent<GhostFx>();
        fx.BeginPhysical();
        PhysHost = hero;
        SetPassThrough(true);
        if (hero.TryGetComponent<Rigidbody2D>(out var rb)) rb.linearVelocity = Vector2.zero;
        if (hero.TryGetComponent<RacerBody>(out var body)) { body.ExtVx = 0f; body.IntentVx = 0f; }
        if (hero.TryGetComponent<PlayerController>(out var pc)) { pc.ResetMotion(); pc.canControl = true; }
        Debug.Log($"[Ghost] physical ghost on at {hero.transform.position.x:F1},{hero.transform.position.y:F1}");
    }

    public static void StopPhysical(GameObject hero)
    {
        if (hero == null || PhysHost != hero) return;
        if (hero.TryGetComponent<GhostFx>(out var fx) && fx.Physical) fx.End();   // → OnPhysEnded
        else OnPhysEnded(hero);
        if (hero.TryGetComponent<PlayerController>(out var pc)) pc.canControl = false;
        if (hero.TryGetComponent<Rigidbody2D>(out var rb)) rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
    }

    /// GhostFx.End on a physical ghost (also from RacePlayer.ResetForRound): racers collide with the human again
    public static void OnPhysEnded(GameObject hero)
    {
        if (PhysHost != hero) return;
        PhysHost = null;
        SetPassThrough(false);
        Debug.Log("[Ghost] physical ghost off");
    }

    static void SetPassThrough(bool on)
    {
        int pl = LayerMask.NameToLayer("Player"); if (pl < 0) return;
        bool solo = (Application.absoluteURL ?? "").Contains("solo=1");
        Physics2D.IgnoreLayerCollision(pl, RacerBody.BotLayer, on || solo);
    }

    public static GhostFly Begin(GameObject hero)
    {
        StopPhysical(hero);
        if (hero == null) return null;
        if (!hero.TryGetComponent<GhostFly>(out var gf)) gf = hero.AddComponent<GhostFly>();
        // body shape (before GhostFx turns the colliders off)
        var col = hero.GetComponent<Collider2D>();
        if (col != null)
        {
            var b = col.bounds;
            gf._r = Mathf.Max(0.2f, Mathf.Min(b.extents.x, b.extents.y) * 0.9f);
            gf._off = (Vector2)(b.center - hero.transform.position);
        }
        int mask = ~0;
        int pl = LayerMask.NameToLayer("Player"); if (pl >= 0) mask &= ~(1 << pl);
        mask &= ~(1 << RacerBody.BotLayer);
        int ui = LayerMask.NameToLayer("UI"); if (ui >= 0) mask &= ~(1 << ui);
        gf._filter = new ContactFilter2D { useTriggers = false, useLayerMask = true, layerMask = mask };
        // never sink below the kill floor (no collider = no respawn)
        gf._floorY = -999f;
        foreach (var kz in FindObjectsByType<KillZone>(FindObjectsSortMode.None))
        {
            var kc = kz.GetComponent<Collider2D>();
            if (kc != null && kc.bounds.size.x > 20f) gf._floorY = Mathf.Max(gf._floorY, kc.bounds.max.y + 0.6f);
        }
        // P2: ceiling a few units above the top of the level (no flying off into the sky)
        float top = -999f;
        foreach (var c in FindObjectsByType<Collider2D>(FindObjectsSortMode.None))
        {
            if (c == null || c.isTrigger || !c.enabled || c.transform.IsChildOf(hero.transform)) continue;
            if ((mask & (1 << c.gameObject.layer)) == 0) continue;
            if (c.bounds.size.y > 80f) continue;   // ignore odd giant bounds
            top = Mathf.Max(top, c.bounds.max.y);
        }
        gf._ceilY = top > -900f ? Mathf.Max(top + 4f, hero.transform.position.y + 2f) : 999f;
        if (hero.TryGetComponent<PlayerController>(out var pc)) pc.canControl = false;
        if (!hero.TryGetComponent<GhostFx>(out gf._fx)) gf._fx = hero.AddComponent<GhostFx>();
        gf._fx.BeginFree();
        gf._v = Vector2.zero;
        gf.enabled = true;
        Debug.Log($"[Ghost] free fly on at {hero.transform.position.x:F1},{hero.transform.position.y:F1} r={gf._r:F2} ceil={gf._ceilY:F1}");
        return gf;
    }

    public static void Stop(GameObject hero)
    {
        if (hero == null) return;
        if (!hero.TryGetComponent<GhostFly>(out var gf) || !gf.enabled) return;
        gf.enabled = false;
        if (gf._fx != null && gf._fx.Free) gf._fx.End();
        if (hero.TryGetComponent<Rigidbody2D>(out var rb)) rb.linearVelocity = Vector2.zero;
        Debug.Log("[Ghost] free fly off");
    }

    void Update()
    {
        if (_fx == null || !_fx.Active) { enabled = false; return; }
        if (PauseManager.Instance != null && PauseManager.Instance.IsPaused) return;
        var kb = Keyboard.current;
        float x = 0f, y = 0f;
        if (TouchInput.moveLeft) x -= 1f;
        if (TouchInput.moveRight) x += 1f;
        if (TouchInput.jumpHeld) y += 1f;
        if (kb != null)
        {
            if (kb.leftArrowKey.isPressed || kb.aKey.isPressed) x -= 1f;
            if (kb.rightArrowKey.isPressed || kb.dKey.isPressed) x += 1f;
            if (kb.upArrowKey.isPressed || kb.wKey.isPressed || kb.spaceKey.isPressed) y += 1f;
            if (kb.downArrowKey.isPressed || kb.sKey.isPressed) y -= 1f;
        }
        x = Mathf.Clamp(x, -1f, 1f); y = Mathf.Clamp(y, -1f, 1f);
        Vector2 want = new Vector2(x * SPEED_X, y > 0f ? y * SPEED_UP : (y < 0f ? y * SPEED_DOWN : -SINK));
        float dt = Time.deltaTime;
        _v = Vector2.MoveTowards(_v, want, ACCEL * SPEED_X * dt);

        // slide along walls: move per axis, stop just before any level collider
        Vector2 pos = transform.position;
        pos = Step(pos, new Vector2(_v.x * dt, 0f), true);
        pos = Step(pos, new Vector2(0f, _v.y * dt), false);
        if (pos.y < _floorY) { pos.y = _floorY; if (_v.y < 0f) _v.y = 0f; }
        if (pos.y > _ceilY) { pos.y = _ceilY; if (_v.y > 0f) _v.y = 0f; }
        transform.position = new Vector3(pos.x, pos.y, transform.position.z);
    }

    Vector2 Step(Vector2 pos, Vector2 d, bool horiz)
    {
        float len = d.magnitude; if (len < 1e-5f) return pos;
        Vector2 dir = d / len;
        int n = Physics2D.CircleCast(pos + _off, _r, dir, _filter, _hits, len + 0.02f);
        float best = len;
        for (int i = 0; i < n; i++)
        {
            var h = _hits[i];
            if (h.collider == null || h.collider.transform.IsChildOf(transform)) continue;
            if (h.distance <= 0f && Vector2.Dot(h.normal, dir) >= 0f) continue;   // already overlapping, moving out
            best = Mathf.Min(best, Mathf.Max(0f, h.distance - 0.02f));
        }
        if (best < len) { if (horiz) _v.x = 0f; else _v.y = 0f; }
        return pos + dir * best;
    }
}
