using UnityEngine;
using UnityEngine.InputSystem;

/// KRIS plan 1227 #14 — hero SUPERPOWERS (SKILL button: K · touch SKILL above JUMP · gamepad North), per
/// ~/goober-diag/design/combat/abilities.md §2. KRIS 19:3x: races = attack + items only, NO skills; skills are live in the
/// FINALS / arena brawls (knock-off, crown, lava, saw, beat floor, climb, chained duos, the set final, crown-brawl trial).
/// Review aid ?skills=1 turns them on in every race (attack rules: not in the hub / online / BotSim).
/// Slice 1 (this file): framework (button + cooldown ring, bot casting, 4 s skill-hit lockout) + two heroes:
///   REN  «Second Wind» (CD 9 s): the dash charge is back at once; the next dash within 2 s is longer (×1.2) and its
///        shove / lunge / knock-off hit is ×1.2-1.25. White wind swirl around Ren.
///   GORO «Ground Quake» (CD 14 s): 0.35 s wind-up (red ring grows on the ground to 3 u) → every GROUNDED racer within 3 u
///        pops up (vy 8) and slides 6 away; Goro is ANCHORED for 2 s (shoves on him ×0.3). Jump during the wind-up = dodge.
///   HANA / YUKI / KENJI: next slices (button hidden for them until then).
[DefaultExecutionOrder(11)]
public class RacerSkill : MonoBehaviour
{
    public enum Hero { Ren = 0, Hana = 1, Goro = 2, Yuki = 3, Kenji = 4 }
    static readonly float[] CD = { 9f, 12f, 14f, 13f, 11f };
    public static readonly Color[] COL =
    {
        new Color(0.92f, 0.97f, 1f, 1f),    // REN white wind
        new Color(1f, 0.55f, 0.78f, 1f),    // HANA pink
        new Color(1f, 0.32f, 0.25f, 1f),    // GORO red
        new Color(0.35f, 0.92f, 1f, 1f),    // YUKI cyan
        new Color(1f, 0.72f, 0.2f, 1f),     // KENJI amber
    };
    public static bool Implemented(Hero h) => h == Hero.Ren || h == Hero.Goro;

    const float WIND_T = 2f, QUAKE_WIND = 0.35f, QUAKE_R = 3f, QUAKE_VY = 8f, QUAKE_KB = 6f, ANCHOR_T = 2f, SKILL_LOCK = 4f;

    RacerBody _body; PlayerController _pc; AIPlayer _ai; CharacterRunner _cr; Rigidbody2D _rb; RacePlayer _rp;
    bool _human;
    float _readyAt = -9f, _castT = -9f, _seenStart = -999f, _quakeAt = -1f, _anchorUntil = -9f, _windUntil = -9f, _think;
    SpriteRenderer _tele, _swirl; float _swirlA;

    /// victim side: no second skill hit before this time
    [System.NonSerialized] public float SkillHitUntil = -9f;
    public static int Casts, HumanCasts, SkillHits;
    static bool _force, _log, _urlRead; static float _lastBotCast = -9f;

    public Hero Me { get { string s = _cr != null ? _cr.SetName : "hoodie"; int i = System.Array.IndexOf(CharacterRunner.SETS, s); return (Hero)Mathf.Max(0, i); } }
    public bool Anchored => Time.time < _anchorUntil;
    public bool HasSkill => Implemented(Me);
    public float Cooldown => CD[(int)Me];
    /// HUD: 0..1 (1 = ready), seconds left
    public float Ready01 => Mathf.Clamp01(1f - (_readyAt - Time.time) / Mathf.Max(0.1f, _cdLen));
    float _cdLen = 3f; float _hintRound = -999f;
    public float SecondsLeft => Mathf.Max(0f, _readyAt - Time.time);
    public bool Ready => Time.time >= _readyAt && _quakeAt < 0f;

    static void ReadUrl()
    {
        if (_urlRead) return; _urlRead = true;
        string u = Application.absoluteURL ?? "";
        _force = u.Contains("skills=1"); _log = u.Contains("skilllog=1") || u.Contains("atklog=1");
    }
    /// KRIS 19:3x: superpowers only in the finals / arena brawls (and mini-games when they arrive)
    public static bool SkillRound
    {
        get
        {
            var rm = RaceManager.Instance; if (rm == null) return false;
            return RaceManager.SurvivalOn || RaceManager.ClimbFinal || RaceManager.ChainFinal || RaceManager.SetFinal != null
                || rm.IsFinalRound || TrialCrown.Active;
        }
    }
    public static bool ModeOn { get { ReadUrl(); return RacerAttack.ModeOn && (_force || SkillRound); } }
    public static bool Allowed => ModeOn && RacerAttack.Allowed;

    void Awake()
    {
        ReadUrl();
        _body = GetComponent<RacerBody>(); _pc = GetComponent<PlayerController>(); _ai = GetComponent<AIPlayer>();
        _cr = GetComponent<CharacterRunner>(); _rb = GetComponent<Rigidbody2D>(); _rp = GetComponent<RacePlayer>();
        _human = _rp != null && _rp.isHuman;
    }

    // bots in the survival finals are driven by RaceManager / KnockOff (AIPlayer's ground flag is stale there) → own probe
    bool Grounded => _pc != null && _pc.isActiveAndEnabled ? _pc.IsGrounded : Mathf.Abs(_rb.linearVelocity.y) < 0.6f && FeetY - GroundBelow() < 0.2f;
    float FeetY => _body != null && _body.Col != null ? _body.Col.bounds.min.y : transform.position.y - 0.69f;
    bool Audible => _human || RacerAttack.OnCamera(transform.position);
    int SortOrder() { var b = _cr != null ? _cr.BodyRenderer : null; return b != null ? b.sortingOrder : 50; }
    int SortLayer() { var b = _cr != null ? _cr.BodyRenderer : null; return b != null ? b.sortingLayerID : 0; }

    void Update()
    {
        // a new round: the skill is ready 3 s after GO (same moment attacks open)
        if (RacerAttack.RaceStartT != _seenStart) { _seenStart = RacerAttack.RaceStartT; _readyAt = RacerAttack.RaceStartT + 3f; _cdLen = 3f; _castT = -9f; _quakeAt = -1f; _windUntil = -9f; _anchorUntil = -9f; }
        bool live = Allowed && HasSkill && (_rp == null || !_rp.hasFinished) && isActiveAndEnabled;
        if (!live) { if (_quakeAt >= 0f) { _quakeAt = -1f; Tele(false, 0f); } }
        else if (_human)
        {
            if (_hintRound != _seenStart && Time.time >= _readyAt) { _hintRound = _seenStart; UIManager.Instance?.ShowMessage(Hint(), Color.Lerp(COL[(int)Me], Color.white, 0.45f)); }
            if (_pc != null && _pc.canControl && !(PauseManager.Instance != null && PauseManager.Instance.IsPaused))
            {
                var kb = Keyboard.current; var gp = Gamepad.current;
                bool pressed = (kb != null && kb.kKey.wasPressedThisFrame) || TouchInput.skillDown || (gp != null && gp.buttonNorth.wasPressedThisFrame);
                if (pressed) TryCast(0);
            }
        }
        else BotThink();

        if (_quakeAt >= 0f)
        {
            float u = Mathf.Clamp01(1f - (_quakeAt - Time.time) / QUAKE_WIND);   // stays 1 while waiting to land
            Tele(true, u);
            // in the air when the wind-up ends: the quake lands with Goro (≤ 0.8 s), else it fizzles
            if (Time.time >= _quakeAt && (Grounded || Time.time > _quakeAt + 0.8f)) { _quakeAt = -1f; Tele(false, 0f); Quake(); }
        }
        Swirl();
    }

    /// dir: bots pass the target side (0 = facing)
    public bool TryCast(int dir)
    {
        if (!Ready || !Allowed || !HasSkill) return false;
        if (_rp != null && _rp.hasFinished) return false;
        var h = Me;
        if (h == Hero.Goro && !Grounded) return false;   // the quake needs feet on the ground
        float now = Time.time;
        _castT = now; _readyAt = now + Cooldown; _cdLen = Cooldown; Casts++; if (_human) HumanCasts++;
        if (h == Hero.Ren) CastRen(dir);
        else if (h == Hero.Goro) { _quakeAt = now + QUAKE_WIND; if (Audible) Sfx.PlayPitched("land", 0.55f, 0.55f, 0.02f, 0.03f); if (_human) UIManager.Instance?.ShowMessage(Ru ? "ЗЕМЛЕТРЯСЕНИЕ!" : "QUAKE!", Color.Lerp(COL[2], Color.white, 0.45f)); }
        if (_human) { Haptics.Buzz(1); }
        if (_log) Debug.Log($"[Skill] CAST {name} {h} x={transform.position.x:F1} y={transform.position.y:F1} human={_human}");
        return true;
    }

    // ── REN · Second Wind ─────────────────────────────────────────────────
    void CastRen(int dir)
    {
        float now = Time.time;
        _windUntil = now + WIND_T;
        if (_body != null) _body.ShoveBoostUntil = now + WIND_T + 0.6f;
        if (_pc != null && _pc.isActiveAndEnabled) { _pc.GrantDash(); _pc.SkillDashUntil = now + WIND_T; }
        if (KnockOff.Active && _rp != null) KnockOff.SkillRefresh(_rp);
        else if (_ai != null && _ai.isActiveAndEnabled) { _ai.SkillDashUntil = now + WIND_T; if (dir != 0) _ai.SkillDash(dir); }
        if (Audible) { Sfx.PlayPitched("dash", 0.55f, 1.45f, 0.02f, 0.03f); Sfx.PlayPitched("shield", 0.35f, 1.5f, 0.02f, 0.03f); }
        if (Audible && !Opts.ReduceMotion) SkillFx.Burst(transform.position, COL[0], 2.2f, SortOrder() + 1, SortLayer());
        if (_human) UIManager.Instance?.ShowMessage(Ru ? "ВТОРОЕ ДЫХАНИЕ!" : "SECOND WIND!", COL[0]);
    }

    void Swirl()
    {
        bool on = Time.time < _windUntil && (_human || RacerAttack.OnCamera(transform.position)) && !Opts.ReduceMotion;
        if (!on && _swirl == null) return;
        if (_swirl == null)
        {
            var go = new GameObject("RenWind"); _swirl = go.AddComponent<SpriteRenderer>();
            _swirl.sprite = RacerAttack.Fx.RingSprite();
        }
        _swirlA = Mathf.MoveTowards(_swirlA, on ? 1f : 0f, Time.deltaTime * 6f);
        _swirl.enabled = _swirlA > 0.01f;
        if (!_swirl.enabled) return;
        _swirl.sortingLayerID = SortLayer(); _swirl.sortingOrder = SortOrder() + 1;
        float t = Time.time * 9f;
        var b = _body != null && _body.Col != null ? _body.Col.bounds.center : transform.position;
        _swirl.transform.position = new Vector3(b.x, b.y, 0f);
        _swirl.transform.rotation = Quaternion.Euler(0f, 0f, t * 57f);
        float s = 1.9f + 0.12f * Mathf.Sin(t * 1.7f);
        _swirl.transform.localScale = new Vector3(s, s * 0.55f, 1f);
        var c = COL[0]; c.a = 0.75f * _swirlA * (0.75f + 0.25f * Mathf.Sin(t * 2.3f)); _swirl.color = c;
        // wind streaks trailing behind
        if (Time.frameCount % 5 == 0 && on) SkillFx.Streak(new Vector3(b.x - Mathf.Sign(_rb.linearVelocity.x + 0.001f) * 0.6f, b.y + Random.Range(-0.5f, 0.5f), 0f), COL[0], SortOrder() + 1, SortLayer());
    }

    // ── GORO · Ground Quake ───────────────────────────────────────────────
    void Tele(bool on, float u)
    {
        if (!on) { if (_tele != null) _tele.enabled = false; return; }
        if (!_human && !RacerAttack.OnCamera(transform.position)) return;
        if (_tele == null)
        {
            var go = new GameObject("QuakeRing"); _tele = go.AddComponent<SpriteRenderer>();
            _tele.sprite = RacerAttack.Fx.RingSprite();
        }
        _tele.enabled = true; _tele.sortingLayerID = SortLayer(); _tele.sortingOrder = SortOrder() - 1;
        _tele.transform.position = new Vector3(transform.position.x, FeetY + 0.05f, 0f);
        float d = Mathf.Lerp(0.8f, QUAKE_R * 2f, u * u * (3f - 2f * u));
        _tele.transform.localScale = new Vector3(d, d * 0.3f, 1f);
        var c = COL[2]; c.a = 0.45f + 0.5f * u; _tele.color = c;
        // Goro winds up: a little crouch shake
        if (_cr != null && _cr.BodyRenderer != null && !Opts.ReduceMotion) _cr.BodyRenderer.transform.localPosition = new Vector3(Mathf.Sin(Time.time * 70f) * 0.04f * u, _cr.BodyRenderer.transform.localPosition.y, 0f);
    }

    void Quake()
    {
        if (_cr != null && _cr.BodyRenderer != null) _cr.BodyRenderer.transform.localPosition = new Vector3(0f, _cr.BodyRenderer.transform.localPosition.y, 0f);
        if (!Grounded && FeetY - GroundBelow() > 0.4f) { if (_log) Debug.Log($"[Skill] QUAKE {name} fizzled (in the air)"); return; }   // knocked into the air during the wind-up
        float now = Time.time;
        _anchorUntil = now + ANCHOR_T;
        Vector2 at = new Vector2(transform.position.x, FeetY);
        bool see = Audible;
        if (see && !Opts.ReduceMotion)
        {
            SkillFx.Shock(at, QUAKE_R, COL[2], SortOrder() + 1, SortLayer());
            DashFx.DjPuff(at + Vector2.left * 1.2f, SortOrder() + 1); DashFx.DjPuff(at, SortOrder() + 1); DashFx.DjPuff(at + Vector2.right * 1.2f, SortOrder() + 1);
        }
        if (see) { Sfx.PlayPitched("land", 1f, 0.5f, 0.02f, 0.03f); Sfx.PlayPitched("bonk", 0.6f, 0.6f, 0.02f, 0.03f); }
        bool humanNear = _human;
        int hits = 0;
        foreach (var o in RacerBody.All)
        {
            if (!Victim(o)) continue;
            Vector2 d = (Vector2)o.transform.position - at;
            if (Mathf.Abs(d.x) > QUAKE_R + 0.3f) continue;
            if (Mathf.Abs(o.Rb.linearVelocity.y) > 0.8f) continue;            // in the air = dodged
            if (Mathf.Abs(o.Col.bounds.min.y - at.y) > 0.7f) continue;        // another floor
            var vs = o.GetComponent<RacerSkill>();
            if (vs != null && now < vs.SkillHitUntil) continue;
            int side = d.x >= 0f ? 1 : -1;
            if (o.TryShieldBounce(_body)) continue;
            if (vs != null) vs.SkillHitUntil = now + SKILL_LOCK;
            hits++; SkillHits++;
            if (o.IsHuman) humanNear = true;
            var orp = o.GetComponent<RacePlayer>();
            if (KnockOff.Active && orp != null && _rp != null) { KnockOff.SkillHit(_rp, orp, side, 0.9f); continue; }
            float fall = 1f - Mathf.Clamp01(Mathf.Abs(d.x) / (QUAKE_R + 0.3f)) * 0.35f;   // a little weaker at the edge
            float kb = QUAKE_KB * fall;
            var oa = o.GetComponent<RacerAttack>(); if (oa != null) kb *= oa.Resist;
            if (vs != null && vs.Anchored) kb *= 0.3f;
            o.AttackHit(side * kb, QUAKE_VY * fall, true, RacerBody.SLIDE_MAX);
            var ocr = o.GetComponent<CharacterRunner>(); if (ocr != null) ocr.Hurt(0.35f);
            if (_log) Debug.Log($"[Skill] QUAKE {name} -> {o.name} kb={kb:F1}");
        }
        if (humanNear || see)
        {
            CameraFollow.Instance?.Shake(humanNear ? 0.22f : 0.12f, 0.16f);
            if (humanNear && hits > 0) { HitStop.Do(0.06f); Haptics.Buzz(2); }
        }
        if (_human) { if (hits > 0) RacerAttack.Hits += hits; }
        if (_log) Debug.Log($"[Skill] QUAKE {name} hits={hits}");
    }

    float GroundBelow()
    {
        int mask = LayerMask.GetMask("Ground");
        var h = Physics2D.Raycast(new Vector2(transform.position.x, FeetY + 0.05f), Vector2.down, 10f, mask);
        return h.collider != null ? h.point.y : -999f;
    }

    bool Victim(RacerBody o)
    {
        if (o == null || o == _body || !o.isActiveAndEnabled || o.Col == null) return false;
        var rp = o.GetComponent<RacePlayer>();
        if (rp != null && (rp.hasFinished || rp.InGrace)) return false;
        if (GhostFly.IsPhys(o)) return false;
        if (ChainDuo.Active && rp != null && _rp != null && ChainDuo.Mate(_rp) == rp) return false;
        return true;
    }

    // ── bots ──────────────────────────────────────────────────────────────
    void BotThink()
    {
        if (!Ready) return;
        _think -= Time.deltaTime; if (_think > 0f) return;
        _think = Random.Range(0.25f, 0.4f);
        var persona = _ai != null ? _ai.persona : AIPlayer.Persona.Normal;
        if (persona == AIPlayer.Persona.AFK) return;
        if (Time.time - _lastBotCast < 0.25f) return;   // lobby budget: ≤ 4 bot casts per second
        float chance = persona == AIPlayer.Persona.Noob ? 0.3f : persona == AIPlayer.Persona.Speedy ? 1f : 0.75f;
        var me = Me; int dir = 0; bool want = false;
        Vector2 p = transform.position;
        if (me == Hero.Ren)
        {
            // a racer 1.5–5 u away at my height → wind + dash into him; or right after being shoved (recovery)
            foreach (var o in RacerBody.All)
            {
                if (!Victim(o)) continue;
                Vector2 d = (Vector2)o.transform.position - p;
                if (Mathf.Abs(d.y) > 0.7f || Mathf.Abs(d.x) < 1.5f || Mathf.Abs(d.x) > 5f) continue;
                if (KnockOff.Active && !OnStage(o.transform.position.x)) continue;
                want = true; dir = d.x >= 0f ? 1 : -1; if (o.IsHuman) break;
            }
            if (!want && _body != null && Time.time - _body.BonkedAt < 0.5f) want = true;
            if (want && !Grounded && !KnockOff.Active) want = false;
        }
        else if (me == Hero.Goro)
        {
            if (!Grounded) return;
            int n = 0; bool human = false;
            foreach (var o in RacerBody.All)
            {
                if (!Victim(o)) continue;
                Vector2 d = (Vector2)o.transform.position - p;
                if (Mathf.Abs(d.x) > QUAKE_R - 0.4f || Mathf.Abs(d.y) > 0.6f) continue;
                n++; if (o.IsHuman) human = true;
            }
            want = n >= 2 || human || (n == 1 && Random.value < 0.5f) || (_body != null && Time.time - _body.PushT < 0.5f && n > 0);
        }
        if (!want || Random.value > chance) return;
        if (TryCast(dir)) _lastBotCast = Time.time;
    }
    static bool OnStage(float x) => x > KnockOff.MAIN_X0 + 1f && x < KnockOff.MAIN_X1 - 1f;

    string Hint()
    {
        bool touch = Touchscreen.current != null && !(Keyboard.current != null && Keyboard.current.anyKey.isPressed);
        string key = touch ? "" : " · K";
        return (Ru ? "СУПЕРСИЛА" : "SUPERPOWER") + key;   // one short line (a long one wrapped in the toast)
    }
    static bool Ru => LocalizationManager.Instance != null && LocalizationManager.Instance.Current == LocalizationManager.Lang.Russian;

    void OnDisable() { if (_tele != null) _tele.enabled = false; if (_swirl != null) _swirl.enabled = false; _quakeAt = -1f; }
    void OnDestroy() { if (_tele != null) Destroy(_tele.gameObject); if (_swirl != null) Destroy(_swirl.gameObject); }

    // ── FX ────────────────────────────────────────────────────────────────
    class SkillFx : MonoBehaviour
    {
        SpriteRenderer _sr; float _t0, _life, _s0, _s1, _sq = 1f; Color _c; Vector3 _v;
        static SkillFx Make(Vector3 at, float life, float s0, float s1, Color c, int order, int layer, float squash)
        {
            var go = new GameObject("SkillFx"); var f = go.AddComponent<SkillFx>();
            f._sr = go.AddComponent<SpriteRenderer>(); f._sr.sprite = RacerAttack.Fx.RingSprite(); f._sr.sortingOrder = order; f._sr.sortingLayerID = layer;
            go.transform.position = at; f._t0 = Time.time; f._life = life; f._s0 = s0; f._s1 = s1; f._c = c; f._sq = squash; f._sr.color = c;
            go.transform.localScale = new Vector3(s0, s0 * squash, 1f);
            return f;
        }
        public static void Burst(Vector3 at, Color c, float size, int order, int layer) { Make(at, 0.35f, 0.4f, size * 1.6f, c, order, layer, 1f); Make(at, 0.5f, 0.3f, size, c, order, layer, 1f); }
        public static void Shock(Vector2 at, float r, Color c, int order, int layer)
        {
            Make(at, 0.45f, 0.6f, r * 2.3f, c, order, layer, 0.32f);
            Make(at + Vector2.up * 0.05f, 0.3f, 0.4f, r * 1.6f, new Color(1f, 0.85f, 0.6f, 0.9f), order, layer, 0.32f);
        }
        public static void Streak(Vector3 at, Color c, int order, int layer)
        {
            var f = Make(at, 0.25f, 0.5f, 0.2f, new Color(c.r, c.g, c.b, 0.6f), order, layer, 0.12f);
            f._v = new Vector3(Random.Range(-1.5f, 1.5f), Random.Range(0.2f, 0.8f), 0f);
        }
        void Update()
        {
            float u = (Time.time - _t0) / _life;
            if (u >= 1f) { Destroy(gameObject); return; }
            float s = Mathf.Lerp(_s0, _s1, 1f - (1f - u) * (1f - u));
            transform.localScale = new Vector3(s, s * _sq, 1f);
            transform.position += _v * Time.deltaTime;
            var c = _c; c.a *= 1f - u * u; _sr.color = c;
        }
    }
}
