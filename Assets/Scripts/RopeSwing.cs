using UnityEngine;
using UnityEngine.InputSystem;

/// A hanging rope. Touch it mid-air → you grab it and swing like a pendulum (pump with ←/→),
/// press JUMP to let go: you fly off with the swing's speed (+ a little hop) and get your air jump back.
/// Only the human player grabs ropes; bots cross the same gaps with double jumps.
public class RopeSwing : MonoBehaviour
{
    public float length = 4.5f;
    const float GRAB_R = 0.75f, PUMP = 4.0f, DAMP = 0.15f, G = 9.81f * 3.6f;

    LineRenderer _line;
    PlayerController _pc; Rigidbody2D _rb; RacePlayer _rp;
    bool _held; float _theta, _omega, _L, _cool, _idleT;
    float _prevGravity;
    Vector2 Anchor => transform.position;

    void Start()
    {
        _line = gameObject.AddComponent<LineRenderer>();
        _line.positionCount = 9; _line.useWorldSpace = true;
        _line.startWidth = 0.14f; _line.endWidth = 0.11f;
        _line.material = new Material(Shader.Find("Sprites/Default"));
        _line.startColor = new Color(0.55f, 0.38f, 0.22f); _line.endColor = new Color(0.78f, 0.58f, 0.34f);
        _line.sortingOrder = 4;
        // anchor knot
        var knot = new GameObject("Knot"); knot.transform.SetParent(transform, false);
        var sr = knot.AddComponent<SpriteRenderer>();
        sr.sprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);
        sr.color = new Color(0.35f, 0.24f, 0.16f); sr.sortingOrder = 5;
        knot.transform.localScale = new Vector3(0.45f, 0.3f, 1f);
        foreach (var r in FindObjectsByType<RacePlayer>(FindObjectsSortMode.None))
            if (r.isHuman) { _rp = r; _pc = r.GetComponent<PlayerController>(); _rb = r.GetComponent<Rigidbody2D>(); }
    }

    void Update()
    {
        if (_held && _pc != null)
        {
            var kb = Keyboard.current;
            bool jump = (kb != null && kb.spaceKey.wasPressedThisFrame) || TouchInput.jumpDown;
            if (jump) Release(true);
        }
        DrawRope();
    }

    void FixedUpdate()
    {
        _cool -= Time.fixedDeltaTime;
        if (_pc == null || _rb == null) return;
        var rm = RaceManager.Instance;
        bool racing = rm == null || rm.IsRacing;
        if (!_held)
        {
            if (!racing || _cool > 0f || _pc.IsGrounded || !_pc.canControl) return;
            Vector2 p = _rb.position, a = Anchor, tip = a + Vector2.down * length;
            // distance from the body centre to the rope segment
            Vector2 ab = tip - a; float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            if (t > 0.25f && Vector2.Distance(p, a + ab * t) < GRAB_R) Grab(p);
            return;
        }
        if (!racing || !_pc.gameObject.activeInHierarchy) { Release(false); return; }
        // the runner was respawned / teleported away
        Vector2 want = Anchor + new Vector2(Mathf.Sin(_theta), -Mathf.Cos(_theta)) * _L;
        if (Vector2.Distance(_rb.position, want) > 2.5f) { Release(false); return; }

        float input = 0f;
        var kb = Keyboard.current;
        if ((kb != null && (kb.rightArrowKey.isPressed || kb.dKey.isPressed)) || TouchInput.moveRight) input += 1f;
        if ((kb != null && (kb.leftArrowKey.isPressed  || kb.aKey.isPressed)) || TouchInput.moveLeft)  input -= 1f;
        float dt = Time.fixedDeltaTime;
        float alpha = -(G / _L) * Mathf.Sin(_theta) + input * PUMP - _omega * DAMP;
        _omega += alpha * dt;
        _theta = Mathf.Clamp(_theta + _omega * dt, -1.45f, 1.45f);
        if (Mathf.Abs(_theta) >= 1.45f) _omega = 0f;
        Vector2 next = Anchor + new Vector2(Mathf.Sin(_theta), -Mathf.Cos(_theta)) * _L;
        _rb.linearVelocity = (next - _rb.position) / dt;
    }

    void Grab(Vector2 p)
    {
        _held = true;
        Vector2 d = p - Anchor;
        _L = Mathf.Clamp(d.magnitude, 1.6f, length);
        _theta = Mathf.Atan2(d.x, -d.y);
        // keep the momentum we arrived with (tangential part)
        Vector2 tan = new Vector2(Mathf.Cos(_theta), Mathf.Sin(_theta));
        _omega = Vector2.Dot(_rb.linearVelocity, tan) / _L;
        _pc.canControl = false;
        _prevGravity = _rb.gravityScale; _rb.gravityScale = 0f;
    }

    void Release(bool jump)
    {
        if (!_held) return;
        _held = false; _cool = 0.45f;
        _rb.gravityScale = _prevGravity;
        Vector2 tan = new Vector2(Mathf.Cos(_theta), Mathf.Sin(_theta));
        Vector2 v = tan * _omega * _L;
        if (jump) v += new Vector2(0f, 7f);
        _rb.linearVelocity = new Vector2(Mathf.Clamp(v.x, -16f, 16f), Mathf.Clamp(v.y, -10f, 18f));
        _pc.canControl = RaceManager.Instance == null || RaceManager.Instance.IsRacing;
        _pc.RefillAirJump();
    }

    void OnDisable() { if (_held) Release(false); }

    void DrawRope()
    {
        if (_line == null) return;
        Vector2 a = Anchor, end;
        if (_held && _rb != null) end = _rb.position + Vector2.up * 0.35f;
        else { _idleT += Time.deltaTime; float sway = Mathf.Sin(_idleT * 1.6f) * 0.18f; end = a + new Vector2(Mathf.Sin(sway), -Mathf.Cos(sway)) * length; }
        for (int i = 0; i < _line.positionCount; i++)
        {
            float t = i / (float)(_line.positionCount - 1);
            Vector2 p = Vector2.Lerp(a, end, t);
            if (!_held) p.x += Mathf.Sin(t * Mathf.PI) * Mathf.Sin(_idleT * 1.6f + 1f) * 0.06f;
            _line.SetPosition(i, p);
        }
    }
}
