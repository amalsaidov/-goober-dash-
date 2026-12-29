using UnityEngine;

public class CameraFollow : MonoBehaviour
{
    public static CameraFollow Instance;

    public Transform target;
    public float smoothSpeed = 5f;
    public Vector3 offset = new Vector3(0f, 2f, -10f);

    [Header("Shake")]
    public bool  shakeEnabled = true;
    public float shakeDecay = 8f;

    [Header("Dynamic Zoom")]
    public float baseSize = 6f;
    public float sprintZoomOut = 1.5f;

    private float shakeIntensity;
    private Camera cam;
    private Rigidbody2D targetRb;

    void Awake()
    {
        Instance = this;
        cam = GetComponent<Camera>();
        // review 2026-12-22: view was tight and low (≈45% of the screen = stone under the feet, ~1 screen ahead).
        // Set here, not as field defaults: the scene serializes the old values.
        baseSize = 7.2f; offset = new Vector3(0f, 3.0f, -10f);
    }

    void Start()
    {
        // Physics runs at 50 Hz but the camera moves every frame → without interpolation every racer
        // (and the whole screen following them) stutters. Smooth ALL racers' rigidbodies.
        foreach (var rp in FindObjectsByType<RacePlayer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var rb = rp.GetComponent<Rigidbody2D>();
            if (rb != null)
            {
                rb.interpolation = RigidbodyInterpolation2D.Interpolate;
                // Discrete collisions let a fast-falling body sink a few cm into the floor for one step
                // and get popped back out — with interpolation that reads as a jolt on EVERY landing.
                rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            }
            if (rp.GetComponent<RacerBody>() == null) rp.gameObject.AddComponent<RacerBody>();   // bump into each other
        }
    }

    public static float WorldMinX = 0f, WorldMaxX = 0f;
    /// T9: while set, the camera frames this world box (KnockOff arena) instead of following the target
    public static System.Func<Rect> ArenaFrame; public static float ArenaMinSize = 7.5f, ArenaMaxSize = 13f;
    Vector3 _base; bool _hasBase;
    /// D1 spectate: switch who the camera follows (the cached body/controller belong to the old target) and cut to it.
    public void SetTarget(Transform t)
    {
        if (t == null) return;
        target = t; targetRb = t.GetComponent<Rigidbody2D>(); _pc = null; _smoothSpeed = 0f;
        Snap();
    }
    /// Cut straight to the target (respawn / round start) instead of whip-panning across the map.
    public void Snap()
    {
        if (target == null) return;
        var d = target.position + offset; _camY = _camTargetY = d.y; _camYVel = 0f; _vel = Vector3.zero; _look = 0f;
        _base = new Vector3(d.x, d.y, d.z); _hasBase = true; transform.position = _base;
        _climb = _fallLead = _floorVel = _vyAvg = _vxAvg = _lookVel = _lookWant = 0f; _groundY = target.position.y; _st = 0.28f;
    }   // set by RuntimeLevelBuilder for the current map
    /// task 49 (G9): after a far respawn the view stays on the death spot (poof) for a beat, then CUTS to the checkpoint —
    /// no 30 u whip-pan across the map
    /// StartTower: after the countdown frame, follow the target again from where the view is now (no cut, no jolt)
    public void EaseFromHere()
    {
        _base = transform.position; _hasBase = true; _camY = _camTargetY = transform.position.y; _camYVel = 0f; _vel = Vector3.zero;
    }
    public void HoldThenSnap(float t) { _holdUntil = Time.time + t; }
    float _holdUntil;
    Vector3 _vel; float _look; float _camY = float.MinValue, _camTargetY, _camYVel;
    float _smoothSpeed;
    PlayerController _pc; AIPlayer _ai; Transform _ctlFor;
    bool _climbingNow; float _floorVel, _vxAvg, _groundY, _vyAvg, _climb, _fallLead, _st = 0.28f, _lookWant, _lookVel, _stillT;
    static int _oldCam = -1;
    /// #13 review aid ?cam=old: the pre-#13 follow (look-ahead / vertical), for A/B captures
    public static bool OldCam { get { if (_oldCam < 0) _oldCam = (Application.absoluteURL ?? "").Contains("cam=old") ? 1 : 0; return _oldCam == 1; } }
    static int _camLog = -1;
    static bool CamLog { get { if (_camLog < 0) _camLog = (Application.absoluteURL ?? "").Contains("camlog=1") ? 1 : 0; return _camLog == 1; } }
    // #13 telemetry (?camlog=1): camera acceleration spikes ("jolts"), the target's place on screen, room ahead / above
    int _lgDbg; bool _dbgG, _dbgClamp; float _dbgVy; float _lgT, _lgVy, _lgVx, _lgPrevY, _lgPrevX; bool _lgHas; int _lgN, _lgJoltY, _lgJoltX, _lgRun, _lgClimbN, _lgLow, _lgHigh;
    float _lgAhead, _lgClimbFrac, _lgAccSum, _lgAccMax, _lgTot;
    void LogFrame(float dt, float vx)
    {
        if (cam == null || dt <= 0f || RaceManager.Instance == null || !RaceManager.Instance.IsRacing) { _lgHas = false; return; }
        var p = _hasBase ? _base : transform.position;   // pre-shake: shake is wanted, the follow should be smooth
        float y = _camY, x = p.x;
        if (_lgHas)
        {
            float vY = (y - _lgPrevY) / dt, vX = (x - _lgPrevX) / dt;
            float aY = Mathf.Abs(vY - _lgVy) / dt, aX = Mathf.Abs(vX - _lgVx) / dt;
            _lgN++; _lgAccSum += aY; if (aY > _lgAccMax) _lgAccMax = aY;
            if (aY > 120f) { _lgJoltY++; if (_lgDbg++ < 40) Debug.Log($"[CamJolt] a={aY:F0} vY={vY:F1} prevV={_lgVy:F1} g={_dbgG} vy={_dbgVy:F1} py={target.position.y:F2} cam={y:F2} tgt={_camTargetY:F2} lead={_fallLead:F2} climb={_climb:F2} st={_st:F2} clamp={_dbgClamp} fv={_floorVel:F2} gy={_groundY:F2} ai={(_ai != null)} pc={(_pc != null)} old={OldCam}"); } if (aX > 160f) _lgJoltX++;
            _lgVy = vY; _lgVx = vX;
        }
        else { _lgVy = 0f; _lgVx = 0f; }
        _lgPrevY = y; _lgPrevX = x; _lgHas = true;
        float half = cam.orthographicSize * cam.aspect, hh = cam.orthographicSize;
        var tp = target.position;
        float fy = (tp.y - (y - hh)) / (2f * hh);          // 0 = bottom edge, 1 = top
        if (fy < 0.12f) _lgLow++; if (fy > 0.85f) _lgHigh++;
        if (Mathf.Abs(vx) > 4f) { _lgRun++; _lgAhead += (half - (tp.x - x) * Mathf.Sign(vx)); }   // world units visible ahead
        if (_climbingNow) { _lgClimbN++; _lgClimbFrac += fy; }
        _lgTot += dt;
        if (Time.time - _lgT >= 5f)
        {
            _lgT = Time.time;
            if (_lgN > 0) Debug.Log($"[CamLab] {(OldCam ? "old" : "new")} t={_lgTot:F0} frames={_lgN} joltY={_lgJoltY} joltX={_lgJoltX} accY avg={_lgAccSum / _lgN:F1} max={_lgAccMax:F0} ahead={(_lgRun > 0 ? _lgAhead / _lgRun : 0f):F1}u/{half:F1} runF={_lgRun} climbF={_lgClimbN} climbY={(_lgClimbN > 0 ? _lgClimbFrac / _lgClimbN : 0f):F2} low={_lgLow} high={_lgHigh} grounded={(_pc != null ? _pc.IsGrounded : _ai != null && _ai.IsGrounded)}");
            _lgN = _lgJoltY = _lgJoltX = _lgRun = _lgClimbN = _lgLow = _lgHigh = 0; _lgAhead = _lgClimbFrac = _lgAccSum = _lgAccMax = 0f;
        }
    }

    void LateUpdate()
    {
        if (target == null) return;
        if (_holdUntil > 0f) { if (Time.time < _holdUntil) return; _holdUntil = 0f; Snap(); return; }
        if (ArenaFrame != null && cam != null)
        {   // T9: an arena final frames the whole fight (box from the provider), Smash-style, instead of following one racer
            Rect r = ArenaFrame();
            float sz = Mathf.Clamp(Mathf.Max(r.height * 0.5f, r.width * 0.5f / Mathf.Max(0.5f, cam.aspect)), ArenaMinSize, ArenaMaxSize);
            var bp = _hasBase ? _base : transform.position;
            bp.x = Mathf.SmoothDamp(bp.x, r.center.x, ref _vel.x, 0.35f, Mathf.Infinity, Time.deltaTime);
            bp.y = Mathf.SmoothDamp(bp.y, r.center.y, ref _vel.y, 0.35f, Mathf.Infinity, Time.deltaTime);
            bp.z = offset.z;
            _base = bp; _hasBase = true; transform.position = bp;
            cam.orthographicSize = Mathf.Lerp(cam.orthographicSize, sz, 1f - Mathf.Exp(-2.5f * Time.deltaTime));
            if (shakeIntensity > 0.01f && Time.timeScale > 0f)
            {
                float t = Time.unscaledTime * 38f;
                transform.position += new Vector3(Mathf.PerlinNoise(t, 0.3f) - 0.5f, Mathf.PerlinNoise(0.7f, t) - 0.5f, 0f) * (2f * shakeIntensity);
                shakeIntensity = Mathf.Lerp(shakeIntensity, 0, shakeDecay * Time.unscaledDeltaTime);
            }
            return;
        }

        if (targetRb == null)
            targetRb = target.GetComponent<Rigidbody2D>();

        // Follow
        if (targetRb != null && targetRb.interpolation == RigidbodyInterpolation2D.None) targetRb.interpolation = RigidbodyInterpolation2D.Interpolate;
        Vector3 desired = target.position + offset;
        // Vertical dead-zone: don't bob with every jump. Re-centre on landing at a new height,
        // or when the runner leaves a band around the current view centre.
        // Kris 2026-12-19: "the whole screen jerks, especially on a jump in the air", and the runner sat at the very
        // bottom edge. Old logic called it "grounded" only when |vy| < 0.05 (often false while running on tiles →
        // the view never re-centred), and in the air it SNAPPED its target 2.6 u at once (a visible lurch on double
        // jumps). Now: real ground check; in the air a continuous dead-zone drags the target with the runner;
        // one constant smoothing time (switching it mid-flight also kicked the camera).
        if (_ctlFor != target) { _ctlFor = target; _pc = target.GetComponent<PlayerController>(); _ai = target.GetComponent<AIPlayer>(); }
        // bots carry a DISABLED PlayerController whose IsGrounded stays false → spectating / ?follow= a bot never re-centred (pre-#13)
        var pcOn = _pc != null && (_pc.enabled || OldCam || _ai == null || !_ai.enabled) ? _pc : null;
        // #13: spectating a bot used the |vy| < 0.05 guess (false on tiles/slopes → the view never re-centred); bots have a real flag
        bool grounded = pcOn != null ? pcOn.IsGrounded : _ai != null && !OldCam && _ai.enabled ? _ai.IsGrounded : (targetRb != null && Mathf.Abs(targetRb.linearVelocity.y) < 0.05f);
        float vx = targetRb != null ? targetRb.linearVelocity.x : 0f, vy = targetRb != null ? targetRb.linearVelocity.y : 0f;
        float dt = Time.deltaTime;
        _vyAvg = Mathf.Lerp(_vyAvg, vy, 1f - Mathf.Exp(-dt / 0.5f));
        if (_camY == float.MinValue) { _camY = _camTargetY = desired.y; }
        float camY0 = _camY, lead = 0f;
        // climbing = the FLOOR rises over time (stair-jumps up a serpentine, wall-kick chimneys, lifts, flow fields), not one jump:
        // floor estimate = feet when grounded, else at most one jump (3.6 u) under the body; its rate is smoothed over ~0.8 s.
        // Measured on M before #13: a bot hopping up the stairs kept the view 1.6 u UNDER its feet, pinned by the leash.
        float py = target.position.y, g0 = _groundY;
        if (grounded) _groundY = py; else _groundY = Mathf.Max(_groundY, py - 3.6f);
        if (dt > 0f) _floorVel = Mathf.Lerp(_floorVel, Mathf.Clamp((_groundY - g0) / dt, -40f, 40f), 1f - Mathf.Exp(-dt / 0.8f));
        bool climbing = _climbingNow = _floorVel > 2f;
        if (OldCam)
        {
            if (grounded) _camTargetY = desired.y;
            else if (desired.y > _camTargetY + 3.6f) _camTargetY = desired.y - 3.6f;   // plain jumps don't move the view
            else if (desired.y < _camTargetY - 1.4f) _camTargetY = desired.y + 1.4f;
            if (!grounded && vy < -6f) lead = Mathf.Min(5f, -vy * 0.22f);
            if (lead > 0f) _camTargetY = Mathf.Min(_camTargetY, desired.y - lead);
            _camY = Mathf.SmoothDamp(_camY, _camTargetY, ref _camYVel, 0.28f, Mathf.Infinity, dt);
            _camY = Mathf.Clamp(_camY, desired.y - 3f - lead, desired.y + 3.6f);
        }
        else
        {
            // #13 vertical: (1) climbing (wall-kick chimneys, lifts, flow fields, serpentine switchbacks going up) leads the view UP
            // instead of trailing 3.6 u under the runner — you see the next ledge; (2) the fall lead grows continuously from 4 u/s
            // (it used to pop in as 1.3 u at −6 u/s); (3) the leash keeps the spring's velocity consistent when it bites (a stale
            // velocity after a clamp = the jolt on releases); (4) small steps on the ground (stairs, ±1 u) re-centre slower.
            _climb = Mathf.MoveTowards(_climb, climbing ? Mathf.Clamp((_floorVel - 2f) * 0.6f, 0f, 1.6f) : 0f, (climbing ? 3f : 1.2f) * dt);
            _fallLead = Mathf.MoveTowards(_fallLead, !grounded ? Mathf.Clamp((-vy - 4f) * 0.28f, 0f, 5f) : 0f, 12f * dt);
            lead = _fallLead;
            if (grounded) _camTargetY = desired.y;
            else if (desired.y > _camTargetY + 3.6f) _camTargetY = desired.y - 3.6f;
            else if (desired.y < _camTargetY - 1.4f) _camTargetY = desired.y + 1.4f;
            if (_climb > 0.01f) _camTargetY = Mathf.Max(_camTargetY, desired.y - 3.6f + (3.6f + _climb) * Mathf.Clamp01(_climb / 0.6f));
            if (lead > 0f) _camTargetY = Mathf.Min(_camTargetY, desired.y - lead);
            float st = grounded && Mathf.Abs(_camTargetY - _camY) < 1.2f && Mathf.Abs(_camYVel) < 3f ? 0.4f : 0.28f;
            _st = Mathf.MoveTowards(_st, st, 1.5f * dt);   // the smoothing time itself eases (switching it kicked the view)
            _camY = Mathf.SmoothDamp(_camY, _camTargetY, ref _camYVel, _st, Mathf.Infinity, dt);
            // leash: the old lower bound (3 u) sat INSIDE the 3.6-u jump band → every full jump hit it near the apex and the view was
            // yanked up at ~6 u/s for a few frames (measured 350–1000 u/s² spikes). Now it starts past the band and pulls softly
            // (exponential, ~0.08 s), with a hard stop 2.5 u further out for launches / long drops.
            float lo = desired.y - 4.4f - lead, hi = desired.y + 3.8f + _climb;
            if (_camY < lo || _camY > hi)
            {
                float c = Mathf.Clamp(_camY, lo, hi);
                float y1 = Mathf.Lerp(_camY, c, 1f - Mathf.Exp(-12f * dt));
                y1 = Mathf.Clamp(y1, lo - 2.5f, hi + 2.5f);
                if (dt > 0f) _camYVel = (y1 - camY0) / dt;
                _camY = y1;
            }
        }
        _dbgG = grounded; _dbgVy = vy; _dbgClamp = _camYVel != 0f && (_camY <= desired.y - 4.4f - lead + 0.001f || _camY >= desired.y + 3.8f + _climb - 0.001f);
        desired.y = _camY;
        // Look a little ahead in the run direction, and follow with a critically-damped spring
        // (frame-rate independent, no stepping) instead of Lerp(…, k*dt).
        if (targetRb != null)
        {
            bool wall = pcOn != null && pcOn.IsWallSliding;
            if (OldCam)
            {   // gentle look-ahead that eases in (direction flips don't yank the view)
                float want = wall ? 0f : Mathf.Clamp(vx * 0.50f, -5f, 5f);   // no left-right sway in chimneys
                _look = Mathf.MoveTowards(_look, want, 5f * dt);   // net ~1.5 u ahead after the follow lag
            }
            else
            {   // #13: look-ahead by SPEED (more room ahead the faster you go: 0 below 1.5 u/s, ~3 u at a run, 5.5 u in a dash),
                // eased with a spring (the old linear 5 u/s ramp started and stopped with a kink and took 2 s to swing on a turn);
                // short stops / combat shuffles (< 0.6 s) keep the current lead instead of re-centring
                float a = Mathf.Abs(vx);
                if (a > 1.5f) { _lookWant = Mathf.Sign(vx) * Mathf.Min(5.5f, (a - 1.5f) * 0.6f); _stillT = 0f; }
                else if ((_stillT += dt) > 0.6f) _lookWant = 0f;
                if (wall) _lookWant = 0f;
                _look = Mathf.SmoothDamp(_look, _lookWant, ref _lookVel, 0.45f, 12f, dt);
                // the x spring trails a steady runner by v·0.12 s (≈1 u at a run) — add it back so the lead is what we asked for
                _vxAvg = Mathf.Lerp(_vxAvg, Mathf.Clamp(vx, -12f, 12f), 1f - Mathf.Exp(-dt / 0.25f));
                desired.x += _vxAvg * 0.12f;
            }
            desired.x += _look;
        }
        // x follows with a spring; y is already eased above (smoothing it twice made landings lurch)
        // follow from the un-shaken base: adding shake to transform.position fed it back into SmoothDamp → the view drifted
        var p = _hasBase ? _base : transform.position;
        p.x = Mathf.SmoothDamp(p.x, desired.x, ref _vel.x, 0.12f, Mathf.Infinity, Time.deltaTime);
        p.y = desired.y; p.z = desired.z;
        // 2026-12-22: never show the void past the map's left/right ends (at the start 40% of the screen was empty
        // backdrop beyond the first wall)
        if (cam != null && WorldMaxX > WorldMinX)
        {
            float half = cam.orthographicSize * cam.aspect;
            float lo = WorldMinX + half - 0.5f, hi = WorldMaxX - half + 0.5f;
            p.x = lo <= hi ? Mathf.Clamp(p.x, lo, hi) : (WorldMinX + WorldMaxX) * 0.5f;
        }
        _base = p; _hasBase = true;
        transform.position = p;
        if (CamLog) LogFrame(Time.deltaTime, targetRb != null ? targetRb.linearVelocity.x : 0f);

        // Shake: an offset on top of the base (decays in real time, frozen while paused)
        if (shakeIntensity > 0.01f && Time.timeScale > 0f)
        {
            float t = Time.unscaledTime * 38f;
            transform.position += new Vector3(Mathf.PerlinNoise(t, 0.3f) - 0.5f, Mathf.PerlinNoise(0.7f, t) - 0.5f, 0f) * (2f * shakeIntensity);
            shakeIntensity = Mathf.Lerp(shakeIntensity, 0, shakeDecay * Time.unscaledDeltaTime);
        }

        // Dynamic zoom — zoom out when moving fast
        if (cam != null && targetRb != null)
        {
            _smoothSpeed = Mathf.Lerp(_smoothSpeed, Mathf.Abs(targetRb.linearVelocity.x), 1f - Mathf.Exp(-0.7f * Time.deltaTime));
            float speed = _smoothSpeed;
            float targetSize = (baseSize + Mathf.Clamp(speed * 0.04f, 0, sprintZoomOut * 0.4f)) * Opts.CamMul;   // S1 camera distance
            // squarer screens (iPad 4:3) see the same track WIDTH as a 16:9 phone instead of a zoomed-in slice
            // KRIS 12-28 18:3x (iPad): at least the horizontal span of a 19.5:9 phone on 4:3 — the reference aspect slides from
            // 19.5:9 (≤ 1.45, tablets) to 1.75 (16:10 / 16:9 laptops keep their old view)
            if (cam.aspect > 0.1f && cam.aspect < 1.75f)
            {
                float refA = Mathf.Lerp(19.5f / 9f, 1.75f, Mathf.InverseLerp(1.45f, 1.75f, cam.aspect));
                targetSize *= Mathf.Min(refA / cam.aspect, 1.7f);
            }
            cam.orthographicSize = Mathf.Lerp(cam.orthographicSize, targetSize, 1f - Mathf.Exp(-0.8f * Time.deltaTime));
        }
    }

    public void Shake(float intensity = 0.3f, float duration = 0.2f)
    {
        if (!shakeEnabled) return;
        intensity *= Opts.ShakeMul;   // S1: camera shake 0..100 %
        if (intensity <= 0f) return;
        shakeIntensity = Mathf.Max(shakeIntensity, intensity);
    }
}
