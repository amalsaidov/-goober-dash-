using System.Collections.Generic;
using UnityEngine;

/// KRIS 00:31: a racer driven by the network (a friend, or on a guest's screen also the host's bots). Physics off
/// (no collider → no finish/kill triggers here, the owner's screen decides), position = the received states played
/// back 0.13 s late and interpolated; CharacterRunner reads V / G / D / Wl from here for the poses.
[DefaultExecutionOrder(-50)]
public class NetPuppet : MonoBehaviour
{
    struct S { public float t; public Vector2 p, v; public byte f; }
    readonly List<S> _buf = new List<S>();
    const float DELAY = 0.13f;

    [System.NonSerialized] public Vector2 V;
    [System.NonSerialized] public bool G = true, D, Wl;
    [System.NonSerialized] public int WallDir;
    [System.NonSerialized] public Vector2 RawP, RawV;
    [System.NonSerialized] public byte RawF;
    public bool HasRaw => _buf.Count > 0;

    Rigidbody2D _rb; AIPlayer _ai; bool _aiWas; bool _simWas; RacePlayer _rp; CharacterRunner _cr;
    Vector3 _pos; bool _havePos; bool _hurtWas;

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
    }

    public void Detach()
    {
        if (_rb != null) { _rb.simulated = true; _rb.linearVelocity = Vector2.zero; }
        if (_ai != null) _ai.enabled = true;
        if (_cr != null) _cr.Puppet = null;
        Destroy(this);
    }

    public void Push(Vector2 p, Vector2 v, byte f)
    {
        float now = Time.unscaledTime;
        if (_buf.Count > 0 && (p - _buf[_buf.Count - 1].p).sqrMagnitude > 16f) _buf.Clear();   // respawn / teleport: no slide across the map
        _buf.Add(new S { t = now, p = p, v = v, f = f });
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
        V = v; G = (f & 2) != 0; D = (f & 4) != 0; Wl = (f & 8) != 0; WallDir = Wl ? ((f & 16) != 0 ? 1 : -1) : 0;
        _pos = new Vector3(p.x, p.y, transform.position.z); _havePos = true;
    }

    void Update() { Sample(); if (_havePos) transform.position = _pos; }
    void LateUpdate() { if (_havePos) transform.position = _pos; }
}
