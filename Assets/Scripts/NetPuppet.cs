using System.Collections.Generic;
using UnityEngine;

/// KRIS 00:31: a racer driven by the network (a friend, or on a guest's screen also the host's bots). Physics off
/// (no collider → no finish/kill triggers here, the owner's screen decides), position = the received states played
/// back 0.13 s late and interpolated; CharacterRunner reads V / G / D / Wl from here for the poses.
[DefaultExecutionOrder(-50)]
public class NetPuppet : MonoBehaviour
{
    struct S { public float t; public Vector2 p, v; public byte f, w; }
    readonly List<S> _buf = new List<S>();
    public const float DELAY = 0.13f;

    [System.NonSerialized] public Vector2 V;
    [System.NonSerialized] public bool G = true, D, Wl, Pushing;
    [System.NonSerialized] public int WallDir;
    [System.NonSerialized] public Vector2 RawP, RawV;
    [System.NonSerialized] public byte RawF, RawW;
    public bool HasRaw => _buf.Count > 0;

    Rigidbody2D _rb; AIPlayer _ai; bool _aiWas; bool _simWas; RacePlayer _rp; CharacterRunner _cr;
    Vector3 _pos; bool _havePos; bool _hurtWas;
    RacerAttack _atk; RacerBody _body; SpriteRenderer _bubble; int _wSeen = -1;

    public static NetPuppet Attach(RacePlayer rp)
    {
        if (rp.TryGetComponent<NetPuppet>(out var have)) return have;
        return rp.gameObject.AddComponent<NetPuppet>();
    }

    void Awake()
    {
        _rp = GetComponent<RacePlayer>(); _cr = GetComponent<CharacterRunner>();
        _rb = GetComponent<Rigidbody2D>();
        if (_rb != null) { _simWas = _rb.simulated; _rb.linearVelocity = Vector2.zero; _rb.simulated = false; }
        _ai = GetComponent<AIPlayer>();
        if (_ai != null) { _aiWas = _ai.enabled; _ai.enabled = false; }
        if (_cr != null) _cr.Puppet = this;
        _atk = GetComponent<RacerAttack>(); _body = GetComponent<RacerBody>();
        if (_body != null) _body.Pup = this;
    }

    public void Detach()
    {
        if (_rb != null) { _rb.simulated = true; _rb.linearVelocity = Vector2.zero; }
        if (_ai != null) _ai.enabled = true;
        if (_atk != null) _atk.NetWeapon(-1, -1);
        if (_cr != null) _cr.Puppet = null;
        if (_body != null) { _body.NetHuman = false; _body.Pup = null; }
        if (_bubble != null) Destroy(_bubble.gameObject);
        Destroy(this);
    }

    public void Push(Vector2 p, Vector2 v, byte f, byte w = 0)
    {
        RawW = w;
        float now = Time.unscaledTime;
        if (_buf.Count > 0 && (p - _buf[_buf.Count - 1].p).sqrMagnitude > 16f) _buf.Clear();   // respawn / teleport: no slide across the map
        _buf.Add(new S { t = now, p = p, v = v, f = f, w = w });
        while (_buf.Count > 2 && _buf[1].t < now - 1f) _buf.RemoveAt(0);
        RawP = p; RawV = v; RawF = f;
        bool hurt = (f & 32) != 0;
        if (hurt && !_hurtWas && _rp != null) _rp.lastRespawnTime = Time.time;
        _hurtWas = hurt;
    }

    void Sample()
    {
        if (_buf.Count == 0) return;
        float rt = Time.unscaledTime - DELAY;
        S a = _buf[0], b = a; Vector2 p, v;
        if (rt <= a.t) { p = a.p; v = a.v; }
        else
        {
            int i = 0;
            while (i < _buf.Count - 1 && _buf[i + 1].t < rt) i++;
            a = _buf[i];
            if (i == _buf.Count - 1)
            {   // ran out of states: carry on a little with the last velocity (no gravity guess beyond 0.25 s)
                float dt = Mathf.Min(rt - a.t, 0.25f);
                p = a.p + a.v * dt; v = a.v; b = a;
            }
            else
            {
                b = _buf[i + 1];
                float k = Mathf.Clamp01((rt - a.t) / Mathf.Max(0.001f, b.t - a.t));
                p = Vector2.Lerp(a.p, b.p, k); v = Vector2.Lerp(a.v, b.v, k);
            }
        }
        byte f = b.f;
        // KRIS 12-29 20:5x: the item in the owner's hand + his shield bubble follow the same delayed state
        if (b.w != _wSeen && _atk != null && RacerAttack.NetOn) { _wSeen = b.w; int wk = (b.w & 7) - 1; _atk.NetWeapon(wk, wk >= 0 ? b.w >> 3 : -1); if (wk < 0 && _atk.HasWeapon) _wSeen = -1; }
        Shield((f & 64) != 0);
        Pushing = (f & 128) != 0; if (Pushing && _body != null) _body.PushT = Time.time;   // pressing into a player: push frames here too
        V = v; G = (f & 2) != 0; D = (f & 4) != 0; Wl = (f & 8) != 0; WallDir = Wl ? ((f & 16) != 0 ? 1 : -1) : 0;
        _pos = new Vector3(p.x, p.y, transform.position.z); _havePos = true;
    }

    void Shield(bool on)
    {
        if (!on) { if (_bubble != null && _bubble.enabled) _bubble.enabled = false; return; }
        if (_bubble == null)
        {
            var g = new GameObject("NetShield"); g.transform.SetParent(transform, false); g.transform.localPosition = new Vector3(0, 0.15f, -0.05f);
            _bubble = g.AddComponent<SpriteRenderer>(); _bubble.sprite = PowerUp.GlowSprite(); _bubble.sortingOrder = 6;
        }
        _bubble.enabled = true;
        float s = 2.3f + Mathf.Sin(Time.time * 6f) * 0.08f;
        _bubble.transform.localScale = new Vector3(s / Mathf.Max(0.01f, transform.localScale.x), s / Mathf.Max(0.01f, transform.localScale.y), 1f);
        _bubble.color = new Color(0.45f, 0.9f, 1f, 0.38f + Mathf.Sin(Time.time * 6f) * 0.06f);
    }

    void Update() { Sample(); if (_havePos) transform.position = _pos; }
    void LateUpdate() { if (_havePos) transform.position = _pos; }
}
