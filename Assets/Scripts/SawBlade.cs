using System.Collections.Generic;
using UnityEngine;

/// Spinning saw that sweeps horizontally around its start point (sin motion, like MovingPlatform).
/// Kill is done by the KillZone on the same trigger collider.
public class SawBlade : MonoBehaviour
{
    public float distance = 2.5f;
    public float speed = 2f;
    Vector3 _start;

    public static readonly List<SawBlade> All = new List<SawBlade>();
    void OnEnable() { All.Add(this); }
    void OnDisable() { All.Remove(this); }

    void Start() { _start = transform.position; }

    Vector2 At(float t) => (Vector2)_start + new Vector2(Mathf.Sin(t * speed) * distance, 0f);

    void Update()
    {
        transform.position = At(Time.time);
        transform.Rotate(0f, 0f, -540f * Time.deltaTime);
    }

    /// Bots: will any saw come within `radius` of `p` during the next `horizon` seconds?
    public static bool Danger(Vector2 p, float radius, float horizon)
    {
        foreach (var s in All)
        {
            if (s == null || s._start == Vector3.zero) continue;
            if (Mathf.Abs(s._start.y - p.y) > radius + 0.7f || Mathf.Abs(s._start.x - p.x) > s.distance + radius + 0.7f) continue;
            for (float t = 0f; t <= horizon; t += 0.1f)
                if ((s.At(Time.time + t) - p).sqrMagnitude < radius * radius) return true;
        }
        return false;
    }
}
