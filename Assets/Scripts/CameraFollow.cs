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
    }

    void Start()
    {
        // Physics runs at 50 Hz but the camera moves every frame → without interpolation every racer
        // (and the whole screen following them) stutters. Smooth ALL racers' rigidbodies.
        foreach (var rp in FindObjectsByType<RacePlayer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var rb = rp.GetComponent<Rigidbody2D>();
            if (rb != null) rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            if (rp.GetComponent<RacerBody>() == null) rp.gameObject.AddComponent<RacerBody>();   // bump into each other
        }
    }

    Vector3 _vel; float _look; float _camY = float.MinValue;
    float _smoothSpeed;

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
        bool grounded = targetRb != null && Mathf.Abs(targetRb.linearVelocity.y) < 0.05f;
        if (grounded || Mathf.Abs(desired.y - _camY) > 2.6f || _camY == float.MinValue)
            _camY = Mathf.MoveTowards(_camY == float.MinValue ? desired.y : _camY, desired.y, (grounded ? 8f : 14f) * Time.deltaTime + Mathf.Max(0f, Mathf.Abs(desired.y - _camY) - 2.6f));
        desired.y = _camY;
        // Look a little ahead in the run direction, and follow with a critically-damped spring
        // (frame-rate independent, no stepping) instead of Lerp(…, k*dt).
        if (targetRb != null)
        {   // gentle look-ahead that eases in (direction flips don't yank the view)
            _look = Mathf.MoveTowards(_look, Mathf.Clamp(targetRb.linearVelocity.x * 0.12f, -1.2f, 1.2f), 1.5f * Time.deltaTime);
            desired.x += _look;
        }
        transform.position = Vector3.SmoothDamp(transform.position, desired, ref _vel, 0.16f, Mathf.Infinity, Time.deltaTime);

        // Shake
        if (shakeIntensity > 0.01f)
        {
            transform.position += (Vector3)Random.insideUnitCircle * shakeIntensity;
            shakeIntensity = Mathf.Lerp(shakeIntensity, 0, shakeDecay * Time.deltaTime);
        }

        // Dynamic zoom — zoom out when moving fast
        if (cam != null && targetRb != null)
        {
            _smoothSpeed = Mathf.Lerp(_smoothSpeed, Mathf.Abs(targetRb.linearVelocity.x), 1f - Mathf.Exp(-2f * Time.deltaTime));
            float speed = _smoothSpeed;
            float targetSize = baseSize + Mathf.Clamp(speed * 0.04f, 0, sprintZoomOut * 0.4f);
            cam.orthographicSize = Mathf.Lerp(cam.orthographicSize, targetSize, 1f - Mathf.Exp(-0.8f * Time.deltaTime));
        }
    }

    public void Shake(float intensity = 0.3f, float duration = 0.2f)
    {
        if (!shakeEnabled) return;
        shakeIntensity = Mathf.Max(shakeIntensity, intensity);
    }
}
