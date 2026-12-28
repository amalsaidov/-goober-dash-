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
    PlayerController _pc;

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
        if (_pc == null || _pc.transform != target) _pc = target.GetComponent<PlayerController>();
        bool grounded = _pc != null ? _pc.IsGrounded : (targetRb != null && Mathf.Abs(targetRb.linearVelocity.y) < 0.05f);
        if (_camY == float.MinValue) { _camY = _camTargetY = desired.y; }
        if (grounded) _camTargetY = desired.y;
        else if (desired.y > _camTargetY + 3.6f) _camTargetY = desired.y - 3.6f;   // plain jumps don't move the view
        else if (desired.y < _camTargetY - 1.4f) _camTargetY = desired.y + 1.4f;
        // falling fast → lead the view downward a bit (you see where you land)
        float lead = 0f;
        if (!grounded && targetRb != null && targetRb.linearVelocity.y < -6f) lead = Mathf.Min(5f, -targetRb.linearVelocity.y * 0.22f);
        if (lead > 0f) _camTargetY = Mathf.Min(_camTargetY, desired.y - lead);   // long drops: see where you land
        _camY = Mathf.SmoothDamp(_camY, _camTargetY, ref _camYVel, 0.28f, Mathf.Infinity, Time.deltaTime);
        // leash: the runner never leaves the frame on long drops/launches (review: lost on drops > ~10 u)
        _camY = Mathf.Clamp(_camY, desired.y - 3f - lead, desired.y + 3.6f);
        desired.y = _camY;
        // Look a little ahead in the run direction, and follow with a critically-damped spring
        // (frame-rate independent, no stepping) instead of Lerp(…, k*dt).
        if (targetRb != null)
        {   // gentle look-ahead that eases in (direction flips don't yank the view)
            float want = (_pc != null && _pc.IsWallSliding) ? 0f : Mathf.Clamp(targetRb.linearVelocity.x * 0.50f, -5f, 5f);   // no left-right sway in chimneys
            _look = Mathf.MoveTowards(_look, want, 5f * Time.deltaTime);   // net ~1.5 u ahead after the follow lag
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
