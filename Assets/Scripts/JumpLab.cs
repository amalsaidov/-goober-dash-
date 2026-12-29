using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// TASKS40 #11 review aid ?jumplab=1 (use with ?trial=G): 3 s after GO a small lab is built far right of the map
/// (floor, a 6-u ledge) and the human runs scripted, frame-exact trials through TouchInput:
/// hold / tap jump heights, coyote window after a walk-off, jump buffer before landing, a press right after a
/// knock-up (must NOT be an air jump), air turn. One [JumpLab] line per trial + a summary.
[DefaultExecutionOrder(-40)]   // after TouchControlsOverlay (-50) publishes its input, before PlayerController reads it
public class JumpLab : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Init()
    {
        if (!(Application.absoluteURL ?? "").Contains("jumplab=1")) return;
        var go = new GameObject("JumpLab"); DontDestroyOnLoad(go); go.AddComponent<JumpLab>();
    }

    const float X0 = 300f;
    float _doneFor = -999f; IEnumerator _seq; RacerBody _h; PlayerController _pc; Rigidbody2D _rb;
    bool _L, _R, _held, _down, _up;
    TextMesh _lbl, _lblS; readonly List<string> _sum = new List<string>();

    void Update()
    {
        float t0 = RacerAttack.RaceStartT;
        if (t0 > 0f && t0 != _doneFor && Time.time - t0 >= 3f && RaceManager.Instance != null && RaceManager.Instance.IsRacing)
        {
            _doneFor = t0; _h = null;
            foreach (var o in RacerBody.All) if (o != null && o.IsHuman) _h = o;
            if (_h != null) { _pc = _h.GetComponent<PlayerController>(); _rb = _h.Rb; Build(); _seq = Run(); }
        }
        if (_seq == null) return;
        _down = _up = false;
        if (!Step()) { _seq = null; _stack.Clear(); _L = _R = _held = false; }
        TouchInput.moveLeft = _L; TouchInput.moveRight = _R; TouchInput.jumpHeld = _held;
        TouchInput.jumpDown = _down; TouchInput.jumpUp = _up;
        if (_lbl != null && _rb != null)
        {
            Vector3 p = new Vector3(_rb.position.x, Mathf.Max(_rb.position.y, 0.5f) + 3.4f, 0f);
            _lbl.transform.position = p; _lblS.transform.position = p + new Vector3(0.05f, -0.05f, 0f);
        }
    }

    // nested IEnumerators (yield return Place(...)) run inline, one frame per plain yield — a manual Unity-less coroutine
    readonly Stack<IEnumerator> _stack = new Stack<IEnumerator>();
    bool Step()
    {
        if (_stack.Count == 0) _stack.Push(_seq);
        while (_stack.Count > 0)
        {
            var top = _stack.Peek();
            if (!top.MoveNext()) { _stack.Pop(); continue; }
            if (top.Current is IEnumerator sub) { _stack.Push(sub); continue; }
            return true;   // one frame
        }
        return false;
    }

    // ── geometry ──────────────────────────────────────────────────────────────
    static Sprite _w;
    static Sprite W { get { if (_w == null) { var t = new Texture2D(2, 2) { filterMode = FilterMode.Point }; t.SetPixels(new[] { Color.white, Color.white, Color.white, Color.white }); t.Apply(); _w = Sprite.Create(t, new Rect(0, 0, 2, 2), new Vector2(0.5f, 0.5f), 2f); } return _w; } }
    GameObject Box(string n, float x0, float x1, float y0, float y1, Color c, bool ground)
    {
        var go = new GameObject("JL_" + n);
        go.transform.position = new Vector3((x0 + x1) * 0.5f, (y0 + y1) * 0.5f, 0f);
        go.transform.localScale = new Vector3(x1 - x0, y1 - y0, 1f);
        var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = W; sr.color = c; sr.sortingOrder = 2;
        go.AddComponent<BoxCollider2D>();
        if (ground) go.layer = LayerMask.NameToLayer("Ground");
        return go;
    }
    void Build()
    {
        var stone = new Color(0.36f, 0.33f, 0.45f); var top = new Color(0.95f, 0.62f, 0.75f);
        Box("floor", X0 - 10f, X0 + 120f, -2f, 0f, stone, true);
        Box("floorTop", X0 - 10f, X0 + 120f, -0.12f, 0f, top, true);
        Box("ledge", X0, X0 + 18f, 4f, 6f, stone, true);
        Box("ledgeTop", X0, X0 + 18f, 5.88f, 6f, top, true);
        Box("wallL", X0 - 12f, X0 - 10f, -2f, 16f, stone, true);
        var f = UIKit.Font();
        TextMesh Mk(string n, int o)
        {
            var go = new GameObject(n); var tm = go.AddComponent<TextMesh>(); tm.font = f; go.GetComponent<MeshRenderer>().sharedMaterial = f.material;
            tm.fontSize = 48; tm.characterSize = 0.1f; tm.anchor = TextAnchor.MiddleCenter; tm.alignment = TextAlignment.Center; tm.fontStyle = FontStyle.Bold;
            go.GetComponent<MeshRenderer>().sortingOrder = o; return tm;
        }
        _lblS = Mk("JL_lblS", 30); _lblS.color = new Color(0f, 0f, 0f, 0.8f); _lbl = Mk("JL_lbl", 31);
        CameraFollow.WorldMaxX = X0 + 125f;   // the map's camera clamp would stop at the ring's right wall
        Debug.Log("[JumpLab] built at x=" + X0);
    }
    void Say(string s) { if (_lbl != null) { _lbl.text = s; _lblS.text = s; } }
    void Log(string s) { _sum.Add(s); Debug.Log("[JumpLab] " + s); }

    // ── helpers ───────────────────────────────────────────────────────────────
    IEnumerator Place(float x, float y)
    {
        _L = _R = _held = false;
        _rb.position = new Vector2(x, y); _rb.linearVelocity = Vector2.zero; _h.transform.position = new Vector3(x, y, 0f);
        for (int i = 0; i < 40; i++) yield return null;            // settle (≈ 0.6 s) on the floor
        float t = Time.time; while (!_pc.IsGrounded && Time.time - t < 3f) yield return null;
        for (int i = 0; i < 6; i++) yield return null;
    }
    float G => -Physics2D.gravity.y * _rb.gravityScale;
    IEnumerator Wait(float s) { float t = Time.time; while (Time.time - t < s) yield return null; }

    // peak height of one jump from the floor with the press held for holdS (0 = one-frame tap)
    float _peak;
    IEnumerator JumpPeak(float holdS)
    {
        float y0 = _rb.position.y; _peak = 0f;
        _down = true; _held = true; yield return null;
        float t = Time.time;
        bool released = false;
        while (true)
        {
            if (!released && Time.time - t >= holdS) { _held = false; _up = true; released = true; }
            _peak = Mathf.Max(_peak, _rb.position.y - y0);
            if (Time.time - t > 0.25f && _pc.IsGrounded) break;
            if (Time.time - t > 3f) break;
            yield return null;
        }
    }

    IEnumerator Run()
    {
        Say("JUMP LAB"); yield return Place(X0 + 40f, 1f);
        Log($"g={G:F1} jumpForce={_pc.jumpForce:F1} coyote={_pc.coyoteTime:F2}s buffer={_pc.jumpBufferTime * Opts.JumpBufMul:F2}s");

        // 1) heights: hold / tap / 0.1 s
        float full = 0f;
        foreach (var hs in new[] { 1f, 0f, 0.05f, 0.1f, 0.2f })
        {
            Say(hs >= 1f ? "HOLD JUMP" : $"TAP {hs:F2} s");
            yield return Place(X0 + 40f, 1f);
            yield return JumpPeak(hs);
            if (hs >= 1f) full = _peak;
            Log($"height hold={hs:F2}s peak={_peak:F2}u ({(full > 0f ? _peak / full * 100f : 0f):F0}% of full)");
        }

        // 2) coyote: run off the ledge, press d seconds after the feet leave it
        int coyOk = 0; float coyMax = 0f;
        foreach (var d in new[] { 0f, 0.05f, 0.1f, 0.13f, 0.17f, 0.22f })
        {
            Say($"COYOTE +{d:F2} s");
            yield return Place(X0 + 8f, 7f);
            _R = true;
            float t = Time.time; while (_pc.IsGrounded && Time.time - t < 4f) yield return null;
            float tOff = Time.time;
            while (Time.time - tOff < d) yield return null;
            float realD = Time.time - tOff;
            _down = true; _held = true; yield return null; yield return null;
            bool ok = _rb.linearVelocity.y > 8f;
            yield return Wait(0.3f); _held = false; _up = true; yield return Wait(1.2f); _R = false;
            if (ok) { coyOk++; coyMax = Mathf.Max(coyMax, realD); }
            Log($"coyote press +{realD:F3}s after walk-off → {(ok ? "JUMP" : "no jump")}");
        }

        // 3) buffer: falling from 6 u, press dt before the predicted landing
        int bufOk = 0; float bufMax = 0f;
        foreach (var dt in new[] { 0.03f, 0.07f, 0.1f, 0.13f, 0.17f, 0.22f })
        {
            Say($"BUFFER -{dt:F2} s");
            yield return Place(X0 + 40f, 1f);
            _rb.position = new Vector2(X0 + 40f, 6.5f); _rb.linearVelocity = Vector2.zero;
            yield return null; yield return null;
            float pressT = -1f;
            while (true)
            {
                float h = _rb.position.y - 0.5f - 0.02f;   // feet ≈ centre − 0.5 (estimate; the measured gap is logged)
                float vy = -_rb.linearVelocity.y;            // positive = falling
                float tl = (-vy + Mathf.Sqrt(vy * vy + 2f * G * Mathf.Max(0f, h))) / G;
                if (tl <= dt) { _down = true; _held = true; pressT = Time.time; yield return null; break; }
                if (_pc.IsGrounded) break;
                yield return null;
            }
            float tLand = -1f, tJump = -1f; float t = Time.time;
            while (Time.time - t < 0.6f)
            {
                if (tLand < 0f && _pc.IsGrounded) tLand = Time.time;
                if (tJump < 0f && _rb.linearVelocity.y > 8f) { tJump = Time.time; break; }
                yield return null;
            }
            _held = false; _up = true;
            float lead = tLand > 0f && pressT > 0f ? tLand - pressT : -1f;
            bool ok = tJump > 0f && tLand > 0f;
            if (ok) { bufOk++; bufMax = Mathf.Max(bufMax, lead); }
            Log($"buffer press {lead:F3}s before landing → {(ok ? $"JUMP {(tJump - tLand) * 1000f:F0} ms after touch-down" : "no jump")}");
            yield return Wait(1.2f);
        }

        // 4) knock-up: thrown up (vy +9) from the floor, press 0.05 s later — must not be a free air jump
        foreach (var kv in new[] { 9f, 5f })
        {
            Say($"KNOCK-UP vy {kv:F0} + JUMP");
            yield return Place(X0 + 40f, 1f);
            _rb.linearVelocity = new Vector2(0f, kv);
            yield return Wait(0.05f);
            float before = _rb.linearVelocity.y; bool gr = _pc.IsGrounded;
            _down = true; _held = true; yield return null; yield return null;
            float after = _rb.linearVelocity.y;
            bool air = after > before + 3f;
            Log($"knock-up vy={kv:F0}: press 0.05 s later (feet box on floor: {gr}) vy {before:F1} → {after:F1} → {(air ? "AIR JUMP (bug)" : "no extra jump")}");
            _held = false; _up = true; yield return Wait(1.4f);
        }

        // 6) air turn: full-speed jump right, at the apex hold left — time until running left at 90 %
        {
            Say("AIR TURN");
            yield return Place(X0 + 30f, 1f);
            _R = true; yield return Wait(0.6f);
            _down = true; _held = true; yield return null;
            while (_rb.linearVelocity.y > 0f) yield return null;
            _R = false; _L = true; float t = Time.time; float vx0 = _rb.linearVelocity.x;
            while (_rb.linearVelocity.x > -0.9f * _pc.moveSpeed && Time.time - t < 1f) yield return null;
            Log($"air turn at apex: vx {vx0:F1} → {-0.9f * _pc.moveSpeed:F1} in {(Time.time - t) * 1000f:F0} ms");
            _held = false; _up = true; yield return Wait(0.8f); _L = false;
        }

        Log($"SUMMARY coyote {coyOk}/6 (longest honoured +{coyMax:F3}s) · buffer {bufOk}/6 (longest honoured {bufMax:F3}s)");
        Say("JUMP LAB DONE");
        Debug.Log("[JumpLab] done");
    }
}
