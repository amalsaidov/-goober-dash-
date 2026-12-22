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

    public static float WorldMinX = 0f, WorldMaxX = 0f;   // set by RuntimeLevelBuilder for the current map
    Vector3 _vel; float _look; float _camY = float.MinValue, _camTargetY, _camYVel;
    float _smoothSpeed;
    PlayerController _pc;

    void LateUpdate()
    {
        if (target == null) return;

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
        else if (desired.y > _camTargetY + 2.2f) _camTargetY = desired.y - 2.2f;
        else if (desired.y < _camTargetY - 1.4f) _camTargetY = desired.y + 1.4f;
        // falling fast → lead the view downward a bit (you see where you land)
        if (!grounded && targetRb != null && targetRb.linearVelocity.y < -10f) _camTargetY = Mathf.Min(_camTargetY, desired.y - 1.5f);
        _camY = Mathf.SmoothDamp(_camY, _camTargetY, ref _camYVel, 0.28f, Mathf.Infinity, Time.deltaTime);
        // leash: the runner never leaves the frame on long drops/launches (review: lost on drops > ~10 u)
        _camY = Mathf.Clamp(_camY, desired.y - 3f, desired.y + 3.5f);
        desired.y = _camY;
        // Look a little ahead in the run direction, and follow with a critically-damped spring
        // (frame-rate independent, no stepping) instead of Lerp(…, k*dt).
        if (targetRb != null)
        {   // gentle look-ahead that eases in (direction flips don't yank the view)
            _look = Mathf.MoveTowards(_look, Mathf.Clamp(targetRb.linearVelocity.x * 0.50f, -5f, 5f), 5f * Time.deltaTime);   // net ~1.5 u ahead after the follow lag
            desired.x += _look;
        }
        // x follows with a spring; y is already eased above (smoothing it twice made landings lurch)
        var p = transform.position;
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
        transform.position = p;

        // Shake
        if (shakeIntensity > 0.01f)
        {
            transform.position += (Vector3)Random.insideUnitCircle * shakeIntensity;
            shakeIntensity = Mathf.Lerp(shakeIntensity, 0, shakeDecay * Time.deltaTime);
        }

        // Dynamic zoom — zoom out when moving fast
        if (cam != null && targetRb != null)
        {
            _smoothSpeed = Mathf.Lerp(_smoothSpeed, Mathf.Abs(targetRb.linearVelocity.x), 1f - Mathf.Exp(-0.7f * Time.deltaTime));
            float speed = _smoothSpeed;
            float targetSize = baseSize + Mathf.Clamp(speed * 0.04f, 0, sprintZoomOut * 0.4f);
            // squarer screens (iPad 4:3) see the same track WIDTH as a 16:9 phone instead of a zoomed-in slice
            if (cam.aspect > 0.1f && cam.aspect < 1.75f) targetSize *= Mathf.Min(1.75f / cam.aspect, 1.34f);
            cam.orthographicSize = Mathf.Lerp(cam.orthographicSize, targetSize, 1f - Mathf.Exp(-0.8f * Time.deltaTime));
        }
    }

    public void Shake(float intensity = 0.3f, float duration = 0.2f)
    {
        if (!shakeEnabled) return;
        shakeIntensity = Mathf.Max(shakeIntensity, intensity);
    }
}
