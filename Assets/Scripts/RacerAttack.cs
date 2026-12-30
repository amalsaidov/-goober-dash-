using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// KRIS 12-27 16:1x / 16:5x combat slice 1 — the ATTACK button (J · touch ATTACK · gamepad West), per
/// ~/goober-diag/design/combat/abilities.md §1:
///   ground tap-tap-tap = jab, jab, SHOVE (chain window 0.35 s, 0.9 s lockout after the shove)
///   dash → attack (during the dash or ≤ 0.12 s after) = LUNGE: knockback 11 + pop, the dash ends on contact
///   air → attack (≥ 1.2 u above the ground) = DOWN-SLAM: drop at −20 u/s, shockwave r 1.6 hits GROUNDED racers
/// Racing first: knockback is ADDED to RacerBody.ExtVx (never a velocity overwrite), a hit from behind is halved +
/// a 0.3 s stumble, 1 s grace per attacker→victim pair, max 2 hits taken per 1.5 s, shields eat a hit, no attacks
/// in the hub / before GO / the first 3 s of a round / online (KRIS 19:3x: every other mode has it).
/// Bots never collide with bots → every hit is an overlap query over RacerBody.All, not a contact.
[DefaultExecutionOrder(10)]
public class RacerAttack : MonoBehaviour
{
    public enum Kind { Jab1 = 0, Jab2 = 1, Shove = 2, Lunge = 3, Slam = 4, Weapon = 5, Dive = 6, Comet = 7 }
    enum Ph { Idle, Startup, Active, Recovery, Fall, Lag, Dive, Comet }

    struct Spec { public float su, ac, rc, w, h, kb, vy, hurt, lockAfter; }
    static readonly Spec[] SPECS =
    {
        new Spec { su = 0.08f, ac = 0.08f, rc = 0.14f, w = 1.0f, h = 1.2f, kb = 10f, vy = 0f,   hurt = 0.15f, lockAfter = 0f },   // jab 1 (KRIS 15:5x: fist 6 → 10, still below every weapon ≥ 15)
        new Spec { su = 0.08f, ac = 0.08f, rc = 0.14f, w = 1.0f, h = 1.2f, kb = 10.5f, vy = 0f, hurt = 0.15f, lockAfter = 0f },   // jab 2
        new Spec { su = 0.10f, ac = 0.10f, rc = 0.20f, w = 1.2f, h = 1.2f, kb = 13.5f, vy = 0f, hurt = 0.30f, lockAfter = 0f },   // shove = string finisher (KRIS 15:5x: no lockout, the fist is unlimited)
        new Spec { su = 0f,    ac = 0.26f, rc = 0f,    w = 1.4f, h = 1.3f, kb = 13f, vy = 0f,   hurt = 0.30f, lockAfter = 1.2f }, // lunge
        new Spec { su = 0f,    ac = 0f,    rc = 0f,    w = 1.0f, h = 0.7f, kb = 5f,  vy = 0f,   hurt = 0.25f, lockAfter = 1.2f }, // slam (KRIS 12-28 03:5x: no pop on hits)
        new Spec { su = 0f,    ac = 0f,    rc = 0f,    w = 1.0f, h = 1.0f, kb = 0f,  vy = 0f,   hurt = 0f,    lockAfter = 0f },   // (5 = weapon: WSpec)
        new Spec { su = 0f,    ac = 0.35f, rc = 0.12f, w = 0.9f, h = 0.9f, kb = 12f, vy = 0f,   hurt = 0.30f, lockAfter = 0.35f }, // DIVE KICK (KRIS 12-28 19:0x)
        new Spec { su = 0.06f, ac = 0.45f, rc = 0.25f, w = 1.5f, h = 1.3f, kb = 16f, vy = 7f,   hurt = 0.35f, lockAfter = 0.3f },  // COMET (KRIS 12-29 00:0x)
    };
    // KRIS 12-29 00:0x COMET: ATTACK in the air while the dash boost is live (dashing, or <= 0.6 s after the dash started) =
    // a flying strike along the facing (8 deg down) at 22 u/s for 0.45 s after a 0.06 s coil; bigger box, kb 16 + pop 7 (the
    // victim flies in an arc), hit-stop 0.08 s, camera nudge, afterimages + speed lines; it flies on through (70 % speed, up
    // to 2 victims); landing without a hit = 0.25 s recovery on the spot (punishable), with a hit 0.1 s. One per dash.
    const float COMET_V = 22f, COMET_ANG = 8f, COMET_WIN = 0.6f, COMET_MIN_H = 0.35f, COMET_WHIFF = 0.25f, COMET_HITLAG = 0.1f;
    float _dashStartT = -9f, _cometLag; bool _cometUsed = true, _cometHit, _botComet;
    public static int Comets, CometHits, CometWhiffs;
    /// the comet is available now (air, boost live, not used on this dash)
    public bool CometReady => !_cometUsed && (Dashing || Time.time - _dashStartT <= COMET_WIN);
    public float DashStartT => _dashStartT;
    // KRIS 12-28 19:0x: air attack = DIVE KICK along the facing, ~37 deg below horizontal at 16 u/s for up to 0.35 s;
    // a hit = kb 12 along the kick + the kicker bounces up-back (keeps control, one jump granted); landing without a hit =
    // 0.12 s recovery, no shockwave. DOWN + attack in the air keeps the old straight-down slam.
    const float DIVE_V = 16f, DIVE_ANG = 37f, DIVE_T = 0.35f, DIVE_MIN_H = 0.6f, DIVE_BOUNCE_VY = 9f, DIVE_BOUNCE_VX = 3.5f;
    bool _botDown; public static int Dives, DiveHits;
    const float CHAIN = 0.45f, DROP_LOCK = 0f, LUNGE_WIN = 0.12f, SLAM_MIN_H = 1.2f, SLAM_VY = -20f, SLAM_R = 1.6f, LAG = 0.18f;
    const float FIST_GRACE = 0.28f, GRACE = 1.0f, HW = 0.42f, BUFFER = 0.15f;

    RacerBody _body; PlayerController _pc; AIPlayer _ai; CharacterRunner _cr; Rigidbody2D _rb; RacePlayer _rp;
    bool _human;
    Ph _ph = Ph.Idle; Kind _k; float _phT, _lockUntil = -9f, _chainUntil = -9f, _dashEndT = -9f, _bufT = -9f, _respawnSeen;
    bool _wasDash, _slamOnBody; int _dir = 1, _strIdx = -1;
    // KRIS 12-29 00:0x COMBO BY PRESSES: every press = exactly one step; presses during a step are buffered (up to 2), holding
    // only repeats step 1 (after 0.35 s of holding) — it never runs the string. 00:1x: facing re-read every step, run speed ~50 %.
    int _qn; bool _holdPress; float _heldSince = -9f, _slowW; const int QMAX = 5; const float HOLD_REPEAT = 0.35f, STR_SLOW = 0.5f;
    bool _queued { get => _qn > 0; set { if (value) { if (_qn < QMAX) _qn++; } else _qn = 0; } }
    public static int Presses;
    readonly List<RacerBody> _hitThis = new List<RacerBody>(), _cand = new List<RacerBody>();
    /// KRIS 15:4x RING: training dummies hit by this swing (once each) + whether any was hit (a weapon swing then counts as landed)
    readonly List<TrainingDummy> _dumThis = new List<TrainingDummy>(); bool _dumHit;
    // KRIS 12-28 19:5x / 20:0x COMBO STRINGS (data: ComboTable / Resources/combos.txt): the fist string per hero (up to 5 steps, the
    // last = finisher) and, for the default-look stick, the hero's stick string; a press inside the chain window advances it
    List<ComboStep> _str; ComboStep _step; bool _wStr, _wStrLanded;
    public static int ComboSteps, ComboFinishers;
    bool StepOn => _step != null && (_k <= Kind.Shove || (_k == Kind.Weapon && _wStr));
    string MoveName() => StepOn ? (Ru ? _step.ru : _step.en) : _k == Kind.Comet ? (Ru ? "КОМЕТА" : "COMET") : _k == Kind.Dive ? (Ru ? "УДАР НОГОЙ" : "DIVE KICK") : _k == Kind.Weapon ? WeaponDefs.Name(WeaponKind) : _k <= Kind.Jab2 ? (Ru ? "КУЛАК" : "JAB") : _k == Kind.Shove ? (Ru ? "ТОЛЧОК" : "SHOVE") : _k == Kind.Lunge ? (Ru ? "РЫВОК" : "LUNGE") : (Ru ? "УДАР СВЕРХУ" : "SLAM");
    const int MAX_PER_SWING = 2;
    readonly Dictionary<int, float> _graceBy = new Dictionary<int, float>();
    float _hitA = -9f, _hitB = -9f;
    // per hero (abilities.md §1.4): knockback ×, chain window, startup +, own shove resistance ×, slam radius
    float _kbMul = 1f, _chain = CHAIN, _suAdd, _resist = 1f, _slamR = SLAM_R, _lungeW;
    string _set;
    SpriteRenderer _shadow;

    public static float RaceStartT = -99f;   // RaceManager sets it on GO
    /// race stats: the human's attack hits given / taken
    public static int Hits, HitsTaken;
    static bool _off, _log, _now, _grace, _urlRead, _netOff;
    /// ?netatk=0 = friends rooms without attacks (as before 12-29)
    public static bool NetOn { get { ReadUrl(); return !_netOff; } }
    /// ONLINE: this racer is simulated on another screen (a friend, or the host's bot seen by a guest). Its moves are REPLAYED here
    /// from the owner's ATK messages (same state machine: frames, item path, FX), its hits are decided on the owner's screen only
    public bool Ghost => _cr != null && _cr.Puppet != null;
    float VelY => Ghost ? _cr.Puppet.V.y : _rb != null ? _rb.linearVelocity.y : 0f;
    bool _netMute;

    static int _atkHints; static float _atkHintRound = -999f;
    static bool Ru => LocalizationManager.Instance != null && LocalizationManager.Instance.Current == LocalizationManager.Lang.Russian;
    static string KeyTag() { bool touch = Touchscreen.current != null && !(Keyboard.current != null && Keyboard.current.anyKey.isPressed); return touch ? "" : " · J"; }
    public float MoveMul { get; private set; } = 1f;
    // plan 1227 #13: pickup weapon in hand (-1 = none) and landed swings left
    public int WeaponKind { get; private set; } = -1;
    public int WeaponHits { get; private set; }
    public bool HasWeapon => WeaponKind >= 0;
    float _wpnT, _wpnGoneT = -9f; WeaponHeld _held; string _wset; static int _wpnMe = -1; const float WPN_IDLE = 30f;
    Spec WSpec(int k) { var d = WeaponDefs.D[k]; return new Spec { su = d.su, ac = d.ac, rc = d.rc, w = d.w, h = d.h, kb = d.kb, vy = d.vy, hurt = d.hurt, lockAfter = d.lockAfter }; }
    Spec Cur => StepOn ? StepSpec(_step) : _k == Kind.Weapon && WeaponKind >= 0 ? WSpec(WeaponKind) : SPECS[(int)_k];
    Spec StepSpec(ComboStep st)
    {
        bool w = _k == Kind.Weapon && HasWeapon;
        var d = w ? WeaponDefs.D[WeaponKind] : default;
        float su = st.su, ac = st.ac, rc = st.rc;
        if (_chained) su = Mathf.Max(0f, su - st.Skip0);
        return new Spec { su = su, ac = ac, rc = rc, w = st.LegacyBox ? (w ? d.w : st.fin ? 1.2f : 1.0f) : st.hw, h = st.LegacyBox ? (w ? d.h : 1.2f) : st.hh,
                          kb = w ? d.kb * st.kb : st.hit2 >= 0 && !_hit2Armed ? st.kb1 : st.kb, vy = st.vy, hurt = st.hurt, lockAfter = w && st.fin ? d.lockAfter : 0f };
    }
    bool _chained;
    // KRIS 12-29 15:1x SIX-HIT STRINGS: (1) root advance — the lunge / jump is drawn inside the art from the root at the step's start;
    // the body really travels step.adv u over the step (blocked by walls, never off a ledge, never inside a press pocket) and the sprite
    // is shifted back by what was travelled, so the picture is the art and the next step starts where the feet landed.
    // (2) a step may have a second hit frame (wing chun chain punch): light first knock, the real one on the second.
    float _advDone, _advT0, _advDur; bool _hit2Armed, _noGrace; float _stepT0;
    static readonly RaycastHit2D[] _advBuf = new RaycastHit2D[6];
    public static int RootAdvSteps, SecondHits;
    /// world x the sprite must be shifted by right now (0 = none): minus what the root has already travelled inside this step
    public float RootBack
    {
        get
        {
            if (_step == null || _step.adv <= 0f || _advDur <= 0f) return 0f;
            float want = _step.adv * Mathf.Clamp01((Time.time - Time.fixedDeltaTime - _advT0) / _advDur);   // one physics step late = the interpolated transform
            return -Mathf.Sign(_advDone) * Mathf.Min(want, Mathf.Abs(_advDone));
        }
    }
    void AdvanceRoot()
    {
        if (_step == null || _step.adv <= 0f || _ph == Ph.Idle || !StepOn || _rb == null || _advDur <= 0f) return;
        float goal = _step.adv * Mathf.Clamp01((Time.time - _advT0) / _advDur), dx = goal - Mathf.Abs(_advDone);
        if (dx <= 0.0005f) return;
        if (Mathf.Abs(_advDone) > 0.001f && Mathf.Sign(_advDone) != _dir) return;   // turned mid-step: keep what was done
        if (Ghost) { if (Grounded) _advDone += _dir * dx; return; }   // the owner moved the body; here only the sprite shift follows
        if (!Grounded || (KillBlock.Live.Count > 0 && KillBlock.Sheltered(_rb.position))) return;
        var cf = new ContactFilter2D { useLayerMask = true, layerMask = GroundMask, useTriggers = false };
        int n = _rb.Cast(new Vector2(_dir, 0f), cf, _advBuf, dx + 0.05f);
        for (int i = 0; i < n; i++) if (_advBuf[i].normal.x * _dir < -0.5f) return;   // a wall in the way
        float fy = FeetY, hw = _body != null && _body.Col != null ? _body.HB.extents.x : 0.3f;
        if (Physics2D.Raycast(new Vector2(_rb.position.x + _dir * (dx + hw * 0.5f), fy + 0.3f), Vector2.down, 0.9f, GroundMask).collider == null) return;   // no floor ahead
        _rb.position += new Vector2(_dir * dx, 0f); _advDone += _dir * dx;
    }
    /// a racer runs through a spawn point: false = hands already full
    /// KRIS 15:4x RING armory pedestal: swap = drop the held item for a different one / refill the same one (false = nothing to do)
    public bool GiveWeapon(int k, bool swap)
    {
        if (!swap || !HasWeapon) return GiveWeapon(k);
        if (Busy || k < 0 || k >= WeaponDefs.COUNT) return false;
        if (k == WeaponKind) { if (WeaponHits >= WeaponDefs.D[k].hits) return false; WeaponHits = WeaponDefs.D[k].hits; _wpnT = Time.time; return true; }
        DropWeapon(false);
        return GiveWeapon(k);
    }
    public bool GiveWeapon(int k)
    {
        if (HasWeapon || k < 0 || k >= WeaponDefs.COUNT) return false;
        if (_rp != null && _rp.hasFinished) return false;
        WeaponKind = k; WeaponHits = WeaponDefs.D[k].hits; _wpnT = Time.time; WeaponDefs.Picks++;
        _wset = WeaponSkins.Resolve(_cr != null ? _cr.SetName : "hoodie", _human, _cr != null ? _cr.Skin : 0);   // KRIS 10:3x: own look per hero / skin
        var go = new GameObject("WeaponHeld"); _held = go.AddComponent<WeaponHeld>(); _held.owner = transform; _held.kind = k; _held.cr = _cr; _held.set = _wset; _held.Init();
        if (_human)
        {
            Sfx.PlayPitched("shield", 0.8f, 1.15f, 0.05f, 0.03f);
            int hh = WeaponDefs.D[k].hits;   // KRIS 12-28 03:5x: say what it does
            string what = k == WeaponDefs.Stick ? (Ru ? "размах" : "sweep") : k == WeaponDefs.Fan ? (Ru ? "ветер" : "gust") : k == WeaponDefs.Hammer ? (Ru ? "бей об землю" : "ground slam") : (Ru ? "кидай" : "toss");
            UIManager.Instance?.ShowMessage(WeaponDefs.Name(k) + $": {what} ×{hh}", new Color(1f, 0.85f, 0.4f));
            Haptics.Buzz(1);
        }
        else if (Audible) Sfx.PlayPitched("shield", 0.35f, 1.3f, 0.08f, 0.05f);
        if (WeaponDefs.Log) Debug.Log($"[Wpn] PICK {name} k={k} set={_wset} x={transform.position.x:F1} y={transform.position.y:F1} human={_human}");
        return true;
    }
    /// HERO SHOWCASE: put the held item away (no break fx)
    public void Unequip() { if (!Busy) DropWeapon(false); }
    /// broken (last hit) / lost (respawn, finish, unused for 30 s)
    void DropWeapon(bool broke)
    {
        if (!HasWeapon) return;
        if (broke) { WeaponDefs.Breaks++; if (WeaponKind != WeaponDefs.Thrown) WeaponHeld.BreakFx(transform.position + Vector3.right * (_dir * 0.6f), _held != null ? _held.Spr : WeaponDefs.Sprite(WeaponKind), SortOrder() + 1); if (Audible) Sfx.PlayPitched("land", 0.7f, 1.6f, 0.02f, 0.05f); }
        if (WeaponDefs.Log) Debug.Log($"[Wpn] {(broke ? "BREAK" : "LOST")} {name} k={WeaponKind}");
        WeaponKind = -1; WeaponHits = 0;
        if (_held != null) Destroy(_held.gameObject); _held = null;
    }
    public bool Busy => _ph != Ph.Idle;
    /// KRIS 12-29 00:4x RING panel: the hero was swapped in place -> the held item takes the new hero's look, the string restarts
    public void RefreshHeroLook()
    {
        _strIdx = -1; _chainUntil = -9f; _queued = false;
        if (!HasWeapon) return;
        int k = WeaponKind, h = WeaponHits;
        if (_held != null) Destroy(_held.gameObject); _held = null;
        _wset = WeaponSkins.Resolve(_cr != null ? _cr.SetName : "hoodie", _human, _cr != null ? _cr.Skin : 0);
        var go = new GameObject("WeaponHeld"); _held = go.AddComponent<WeaponHeld>(); _held.owner = transform; _held.kind = k; _held.cr = _cr; _held.set = _wset; _held.Init();
        WeaponHits = h;
    }
    /// plan #14: own shove resistance (hero flavour) for skill hits
    public float Resist { get { HeroFlavour(); return _resist; } }
    public bool Locked => Time.time < _lockUntil;
    /// HUD: 0..1 how ready the button is (1 = ready), and how many string hits are in (pips)
    public float Ready01 { get { if (_ph != Ph.Idle && (_k == Kind.Lunge || _k == Kind.Slam || _k == Kind.Dive || _k == Kind.Comet || _k == Kind.Shove || _k == Kind.Weapon)) return 0f; float l = _lockUntil - Time.time; return l <= 0f ? 1f : 1f - Mathf.Clamp01(l / 1.2f); } }
    /// fist jab/shove in progress (the HUD keeps the button lit: the fist has no charges)
    public bool FistBusy => _ph != Ph.Idle && (_k <= Kind.Shove);
    public int StringHits => Time.time < _chainUntil || (_ph != Ph.Idle && (_k <= Kind.Shove || (_k == Kind.Weapon && _wStr))) ? _strIdx + 1 : 0;
    /// steps in the live string (HUD pips), 0 = no string
    public int StringLen => StringHits > 0 && _str != null ? _str.Count : 0;

    static void ReadUrl()
    {
        if (_urlRead) return; _urlRead = true;
        string u = Application.absoluteURL ?? "";
        int wi = u.IndexOf("wpnme="); if (wi >= 0 && wi + 6 < u.Length) _wpnMe = Mathf.Clamp(u[wi + 6] - '0', 0, WeaponDefs.COUNT - 1);
        _off = u.Contains("noattack=1"); _netOff = u.Contains("netatk=0"); _log = u.Contains("atklog=1"); _now = u.Contains("atknow=1"); _grace = u.Contains("atkgrace=1");   // review aid: no 3 s start grace
    }
    /// the mode allows attacks at all (button shown)
    public static bool ModeOn
    {
        get
        {
            ReadUrl();
            // KRIS 12-27 19:3x: ATTACK in ALL modes (races, finals, mini-games); off only in the hub, the bot test-stand and
            // online rooms (hits aren't synced between players yet)
            // KRIS 12-29 20:5x: ON in friends rooms too — moves are replayed on the other screens, hits go through the host
            return !_off && RaceManager.Instance != null && !RaceManager.InHub
                && !BotSim.Active && (NetOn || (!NetRace.Live && !NetRoom.InRace));
        }
    }
    /// attacks and pickups are live right now. KRIS 12-30 01:49 (3) «при старте игры секунды 3 не могу поднять предмет и не могу бить»:
    /// that was a deliberate 3 s grace after GO for everybody. Now the PLAYER hits and picks up from GO; only the bots keep the
    /// grace (BotAllowed) so that 31 of them don't open the race with a brawl on the start line. ?atkgrace=1 = the old rule.
    public static bool Allowed => ModeOn && RaceManager.Instance.IsRacing && !RaceManager.PreStart && !RaceManager.FeetLocked && (!_grace || Time.time - RaceStartT >= 3f);
    public static bool BotAllowed => Allowed && Time.time - RaceStartT >= (_now ? 0f : 3f);

    public static bool OnCamera(Vector2 at)
    {
        var cam = Camera.main; if (cam == null) return false;
        var vp = cam.WorldToViewportPoint(at);
        return vp.x > -0.05f && vp.x < 1.05f && vp.y > -0.05f && vp.y < 1.05f;
    }

    void Awake()
    {
        ReadUrl();
        _body = GetComponent<RacerBody>(); _pc = GetComponent<PlayerController>(); _ai = GetComponent<AIPlayer>();
        _cr = GetComponent<CharacterRunner>(); _rb = GetComponent<Rigidbody2D>(); _rp = GetComponent<RacePlayer>();
        _human = _rp != null && _rp.isHuman;
    }

    void HeroFlavour()
    {
        string s = _cr != null ? _cr.SetName : "hoodie";
        if (s == _set) return; _set = s;
        _kbMul = 1f; _chain = CHAIN; _suAdd = 0f; _resist = 1f; _slamR = SLAM_R; _lungeW = 0f;
        switch (s)
        {
            case "flowers":  _kbMul = 0.85f; _chain = 0.5f; _resist = 1.1f; break;              // HANA light, easier string
            case "mechanic": _kbMul = 1.25f; _suAdd = 0.04f; _resist = 0.7f; _slamR = 2.0f; break; // GORO heavy
            case "athlete":  _lungeW = 0.4f; _resist = 1.1f; _slamR = 1.3f; break;                // YUKI long lunge
        }
    }

    bool Grounded => Ghost ? _cr.Puppet.G : _pc != null ? _pc.IsGrounded : _ai != null && _ai.IsGrounded;
    bool Dashing => Ghost ? _cr.Puppet.D : (_pc != null && _pc.IsDashing) || (_ai != null && _ai.IsDashing);
    int GroundMask => _pc != null && _pc.groundLayer.value != 0 ? _pc.groundLayer.value : _ai != null && _ai.groundLayer.value != 0 ? _ai.groundLayer.value : LayerMask.GetMask("Ground");
    float FeetY => _body != null && _body.Col != null ? _body.HB.min.y : transform.position.y - 0.69f;

    // ── input ─────────────────────────────────────────────────────────────
    void Update()
    {
        bool dash = Dashing;
        if (_wasDash && !dash) _dashEndT = Time.time;
        if (!_wasDash && dash) { _dashStartT = Time.time; _cometUsed = false; }   // COMET: one per dash
        _wasDash = dash;
        if (_rp != null && _rp.lastRespawnTime != _respawnSeen) { _respawnSeen = _rp.lastRespawnTime; Cancel(); DropWeapon(false); }
        if (_rp != null && _rp.hasFinished && _ph != Ph.Idle) Cancel();
        if (HasWeapon && ((_rp != null && _rp.hasFinished) || !ModeOn || (_ph == Ph.Idle && Time.time - _wpnT > WPN_IDLE))) DropWeapon(Time.time - _wpnT > WPN_IDLE);

        // review aid ?wpnme=K (0 stick, 1 fan, 2 hammer, 3 thrown): the human gets that weapon again 1.5 s after the last one is gone
        if (_human && _wpnMe >= 0 && !HasWeapon && Allowed && Time.time - _wpnGoneT > 1.5f) GiveWeapon(_wpnMe);
        if (!HasWeapon && _wpnGoneT < _wpnT) _wpnGoneT = Time.time;
        // KRIS 12-28 03:5x: one first-use line saying what ATTACK does (twice per session at most)
        if (_human && _atkHints < 2 && Allowed && RaceStartT != _atkHintRound && Time.time - RaceStartT > 3.6f && (_rp == null || !_rp.hasFinished))
        { _atkHintRound = RaceStartT; _atkHints++; UIManager.Instance?.ShowMessage((Ru ? "УДАР: толкни врага" : "HIT: shove a rival") + KeyTag(), new Color(1f, 0.85f, 0.75f)); }
        if (_human && _pc != null && _pc.canControl && !(PauseManager.Instance != null && PauseManager.Instance.IsPaused))
        {
            var kb = Keyboard.current; var gp = Gamepad.current;
            bool pressed = (kb != null && kb.jKey.wasPressedThisFrame) || Keybinds.Down("attack") || TouchInput.attackDown
                        || (gp != null && gp.buttonWest.wasPressedThisFrame);
            bool held = (kb != null && kb.jKey.isPressed) || Keybinds.Held("attack") || TouchInput.attackHeld || (gp != null && gp.buttonWest.isPressed);
            if (pressed) { _heldSince = Time.time; Presses++; }
            if (!held && !pressed) _heldSince = -9f;
            // KRIS 12-29 00:0x: a press DURING a step is buffered for the next step at once (up to 2 queued); idle presses use the 0.15 s buffer
            if (pressed && _ph != Ph.Idle && Allowed && !_rp.hasFinished && Press(InputDir())) pressed = false;
            if (pressed) _bufT = Time.time;
            // holding (≥ 0.35 s) repeats step 1 only, at the jab cadence — one press is one hit, the string needs real presses
            if (held && !pressed && !HasWeapon && _ph == Ph.Idle && _heldSince > 0f && Time.time - _heldSince >= HOLD_REPEAT && Grounded && !Dashing && Allowed && !_rp.hasFinished)
            { _holdPress = true; Press(InputDir()); _holdPress = false; }
            if (Time.time - _bufT <= BUFFER && Allowed && !_rp.hasFinished)
            {
                int dir = InputDir();
                if (Press(dir)) _bufT = -9f;
            }
            // KRIS 12-29 00:1x TURNING: during a ground string step's startup a direction opposite to the facing turns the hero
            if (_ph == Ph.Startup && StepOn && Grounded) { int d = HeldDir(); if (d != 0 && d != _dir) { _dir = d; _cr?.AttackTurn(d); if (_log) Debug.Log($"[Atk] TURN {name} dir={d} step={_strIdx + 1}"); } }
        }
        Tick();
    }

    /// explicit left/right input of the human (0 = none)
    int HeldDir()
    {
        var kb = Keyboard.current; var gp = Gamepad.current;
        if ((kb != null && (kb.aKey.isPressed || kb.leftArrowKey.isPressed)) || TouchInput.moveLeft || (gp != null && (gp.dpad.left.isPressed || gp.leftStick.ReadValue().x < -0.5f))) return -1;
        if ((kb != null && (kb.dKey.isPressed || kb.rightArrowKey.isPressed)) || TouchInput.moveRight || (gp != null && (gp.dpad.right.isPressed || gp.leftStick.ReadValue().x > 0.5f))) return 1;
        return 0;
    }
    int InputDir()
    {
        var kb = Keyboard.current;
        if ((kb != null && (kb.aKey.isPressed || kb.leftArrowKey.isPressed)) || TouchInput.moveLeft) return -1;
        if ((kb != null && (kb.dKey.isPressed || kb.rightArrowKey.isPressed)) || TouchInput.moveRight) return 1;
        if (_rb != null && Mathf.Abs(_rb.linearVelocity.x) > 0.5f) return _rb.linearVelocity.x > 0 ? 1 : -1;
        if (_pc != null) return _pc.Facing < 0f ? -1 : 1;
        return _cr != null ? _cr.Face : 1;
    }

    /// bots: same rules as the human's button
    public bool BotPress(int dir) => BotAllowed && (_rp == null || !_rp.hasFinished) && Press(dir);
    /// bots in the air: dive kick (down = false) or the straight slam (down = true)
    public bool BotAirPress(int dir, bool down) { _botDown = down; bool ok = BotPress(dir); _botDown = false; return ok; }
    /// bots: the COMET (only when they mean it — a plain bot press in the air never turns into one)
    public bool BotComet(int dir) { _botComet = true; bool ok = BotPress(dir); _botComet = false; return ok && _k == Kind.Comet; }
    public bool Diving => _ph == Ph.Dive;
    bool DownHeld()
    {
        if (!_human) return _botDown;
        var kb = Keyboard.current; var gp = Gamepad.current;
        return (kb != null && (kb.sKey.isPressed || kb.downArrowKey.isPressed)) || (gp != null && (gp.dpad.down.isPressed || gp.leftStick.ReadValue().y < -0.6f));
    }

    /// pick the move from the context; false = can't start now (buffered by the caller)
    bool Press(int dir)
    {
        float now = Time.time;
        HeroFlavour();
        // inside a jab string: a press during the swing is queued for the next hit
        if (_ph != Ph.Idle)
        {
            if (_holdPress) return false;
            if (_k <= Kind.Shove && StepOn && _ph != Ph.Fall) { _queued = true; return true; }   // the finisher's queued press starts a new string
            if (_k == Kind.Weapon && _wStr && _step != null && !_step.fin && HasWeapon) { _queued = true; return true; }
            return false;
        }
        if (now < _lockUntil) return false;
        if (RacerSkill.IsSprinting(this)) return false;   // #14 YUKI: no attacks during the tailwind
        if (GravFlip.All.Count > 0 && GravFlip.IsFlipped(_rb)) return false;
        if (WingGate.IsFlying(_rb)) return false;
        if (_pc != null && _pc.IsWallSliding) return false;
        _dir = dir;
        if (HasWeapon)   // #13: a weapon in hand = one big swing (ground or air); the default-look stick runs the hero's stick string
        {
            var ws = WeaponString();
            if (ws != null && WeaponKind == WeaponDefs.Hammer && !Grounded && HeightAboveGround() >= HAM_DROP_MIN) { BeginHammerDrop(ws); return true; }
            if (ws != null)
            {
                bool chain = now < _chainUntil && _wStr && _step != null && !_step.fin && _step.index + 1 < ws.Count;
                if (!chain) { SpendStringCharge(); if (!HasWeapon) return false; }
                _str = ws; BeginStep(chain ? _step.index + 1 : 0, chain, true); return true;
            }
            _wStr = false; Begin(Kind.Weapon); return true;
        }
        if (!Grounded && CometReady && (_human || _botComet) && !DownHeld() && HeightAboveGround() >= COMET_MIN_H) { Begin(Kind.Comet); return true; }
        if (_botComet) return false;
        if (Dashing || now - _dashEndT <= LUNGE_WIN) { Begin(Kind.Lunge); return true; }
        if (!Grounded)
        {
            float hag = HeightAboveGround();
            if (hag >= SLAM_MIN_H && DownHeld()) { Begin(Kind.Slam); return true; }
            if (hag >= DIVE_MIN_H) { Begin(Kind.Dive); return true; }
        }
        var fs = ComboTable.Get(_set ?? "hoodie", "fist");
        bool ch = !_holdPress && now < _chainUntil && !_wStr && _str == fs && _strIdx >= 0 && _strIdx < fs.Count - 1;
        _str = fs; _wStr = false;
        BeginStep(ch ? _strIdx + 1 : 0, ch, false);
        return true;
    }

    float HeightAboveGround()
    {
        var o = new Vector2(transform.position.x, FeetY + 0.05f);
        var h = Physics2D.Raycast(o, Vector2.down, 30f, GroundMask);
        return h.collider != null ? h.distance : 99f;
    }

    /// KRIS 12-28 23:5x: the string of the held CLASS for my hero (any look: body frames carry no weapon, the real item is drawn
    /// in the hand by WeaponHeld.Path); null = one swing as before (a hero without frames)
    List<ComboStep> WeaponString()
    {
        if (!HasWeapon || _cr == null) return null;
        var l = ComboTable.Get(_cr.SetName, WeaponDefs.CLS[WeaponKind], _wset);
        return l.Count > 0 && _cr.HasComboArt(l[0]) ? l : null;
    }
    public Sprite HeldSprite => _held != null ? _held.Spr : null;
    string _throwName;
    /// a stick string spends ONE charge when it ends (finisher done or the chain dropped) if any of its steps landed
    void SpendStringCharge()
    {
        if (!_wStrLanded) return;
        _wStrLanded = false;
        if (!HasWeapon) return;
        WeaponHits--; WeaponDefs.HitsLanded++;
        if (WeaponDefs.Log) Debug.Log($"[Wpn] STRING-HIT {name} k={WeaponKind} left={WeaponHits}");
        if (WeaponHits <= 0) DropWeapon(true);
    }
    void BeginStep(int i, bool chained, bool weapon)
    {
        i = Mathf.Clamp(i, 0, _str.Count - 1);
        _step = _str[i]; _wStr = weapon; _chained = chained && _step.Art && _cr != null && _cr.HasComboArt(_step);
        Kind k = weapon ? Kind.Weapon : _step.fin ? Kind.Shove : (i & 1) == 0 ? Kind.Jab1 : Kind.Jab2;
        if (_human && chained) { int d = HeldDir(); if (d != 0) _dir = d; }   // KRIS 00:1x: facing re-read at the start of every step
        _k = k; _phT = Time.time; _hitThis.Clear(); _dumThis.Clear(); _dumHit = false; if (_qn > 0 && chained) _qn--; else if (!chained) _qn = 0; _slamOnBody = false;
        _hit2Armed = false; _stepT0 = Time.time; _advDone = 0f; _advT0 = Time.time; _advDur = 0f;
        var sp = StepSpec(_step);
        if (_step.adv > 0f) { _advDur = Mathf.Max(0.05f, sp.su + sp.ac + sp.rc - 0.04f); RootAdvSteps++; }
        _strIdx = i; _ph = Ph.Startup; ComboSteps++; if (_step.fin && _str.Count > 1) ComboFinishers++;
        float su = sp.su + (_step.Art ? 0f : _suAdd);
        _cr?.Attack(weapon ? 2 : (int)(k == Kind.Shove ? Kind.Shove : Kind.Jab1), _dir, su, sp.ac, sp.rc, _step, _chained ? _step.Skip0 : 0f);
        if (weapon)
        {
            if (_held != null) _held.Path(_step.ms, _step.ang, _chained ? _step.Skip0 : 0f);   // KRIS 23:5x: the real item swings in the hand
            if (Audible && WeaponKind != WeaponDefs.Thrown) Sfx.PlayPitched("dash", 0.4f, (WeaponKind == WeaponDefs.Hammer ? 0.8f : 1.05f) + 0.06f * i, 0.02f, 0.05f);
        }
        else if (Audible) Sfx.PlayPitched("dash", _step.fin ? 0.35f : 0.25f, _step.fin ? 1.25f : 1.6f - 0.05f * i, 0.02f, 0.06f);
        if (HamStep) { _slamSerial++; Slams++; if (!Slammers.Contains(this)) Slammers.Add(this); }
        if (_log) Debug.Log($"[Atk] {name} STEP {i + 1}/{_str.Count} {_step.en} weapon={weapon} chained={_chained} dir={_dir} q={_qn} x={transform.position.x:F1}");
        if (NetRace.Live && !Ghost && !_netMute) NetRace.SendAtk(this, weapon ? 2 : 1, i, _dir, chained, WeaponKind);
    }

    // KRIS 12-29 18:5x HAMMER = GROUND SLAM. Every hammer strike: a slow wind-up, the head lands on the ground in front of the hero
    // (SlamPoint), a circular splash around that point (both sides) knocks everyone standing in it up and away. A string = 3 slams,
    // the last one bigger (data: weapon_strings.txt, the same rows for every hero). In the air the hero DROPS and slams on landing.
    // A slam that hits spends one charge. The ground mark during the wind-up shows where and how wide; a jump clears the wave.
    const float HAM_DROP_MIN = 0.7f;
    bool _hamDrop; int _slamSerial;
    public static int Slams, SlamHits, SlamDrops;
    /// bots: racers winding a slam up right now
    public static readonly List<RacerAttack> Slammers = new List<RacerAttack>();
    public int SlamSerial => _slamSerial;
    bool HamStep => _k == Kind.Weapon && _wStr && WeaponKind == WeaponDefs.Hammer && _step != null;
    /// a slam of mine is about to land: where, how wide, in how long (s)
    public bool SlamThreat(out Vector2 at, out float r, out float eta)
    {
        at = default; r = 0f; eta = 9f;
        if (_ph != Ph.Startup || !HamStep) return false;
        var sp = Cur; at = SlamPoint(); r = sp.w; eta = sp.su - (Time.time - _phT);
        return true;
    }
    /// where the head lands: `hx` in front of the feet, on the floor there (no floor / a wall there = at my own feet)
    Vector2 SlamPoint()
    {
        float fy = FeetY, off = StepOn && !_step.LegacyBox ? _step.hx : 0.9f, x = transform.position.x + _dir * off;
        var h = Physics2D.Raycast(new Vector2(x, fy + 0.45f), Vector2.down, 1.1f, GroundMask);
        if (h.collider == null || h.distance < 0.02f) return new Vector2(transform.position.x, fy);
        return new Vector2(x, h.point.y);
    }
    void BeginHammerDrop(List<ComboStep> ws)
    {
        _str = ws; _netMute = true; BeginStep(0, false, true); _netMute = false;
        if (NetRace.Live && !Ghost) NetRace.SendAtk(this, 3, 0, _dir, false, WeaponKind);
        Slammers.Remove(this);
        _ph = Ph.Fall; _hamDrop = true; SlamDrops++;
        _rb.linearVelocity = new Vector2(_rb.linearVelocity.x * 0.5f, Mathf.Min(_rb.linearVelocity.y, SLAM_VY));
        int hf = _step.hold >= 0 ? _step.hold : Mathf.Max(0, _step.hit - 1);
        _cr?.AttackHold(hf, 2f);
        if (_held != null) _held.HoldAngle(_step.ang != null && _step.ang.Length > hf ? _step.ang[hf] : 225f);
        if (_log) Debug.Log($"[Atk] HAMMER-DROP {name} x={transform.position.x:F1} y={transform.position.y:F1}");
    }
    /// the wind-up telegraph: an ellipse on the floor at the impact point, as wide as the splash, filling in as the head comes down
    void SlamMark(Vector2 at, float r, float u)
    {
        if (!_human && !OnCamera(at)) { if (_shadow != null) _shadow.enabled = false; return; }
        if (_shadow == null) { var go = new GameObject("SlamShadow"); _shadow = go.AddComponent<SpriteRenderer>(); _shadow.sprite = Fx.RingSprite(); }
        _shadow.enabled = true; _shadow.sortingOrder = SortOrder() - 2; _shadow.color = new Color(1f, 0.62f, 0.2f, 0.25f + 0.6f * Mathf.Clamp01(u));
        var b = _cr != null ? _cr.BodyRenderer : null; if (b != null) _shadow.sortingLayerID = b.sortingLayerID;
        _shadow.transform.position = new Vector3(at.x, at.y + 0.05f, 0f);
        float d = r * 2f; _shadow.transform.localScale = new Vector3(d, d * 0.26f, 1f);
    }

    void Begin(Kind k)
    {
        _step = null; _wStr = false;
        _k = k; _phT = Time.time; _hitThis.Clear(); _dumThis.Clear(); _dumHit = false; _queued = false; _slamOnBody = false;
        var sp = k == Kind.Weapon ? WSpec(WeaponKind) : SPECS[(int)k];
        if (k == Kind.Weapon)
        {
            _strIdx = -1; _chainUntil = -9f; _ph = Ph.Startup;
            _cr?.Attack(2, _dir, sp.su, sp.ac, sp.rc);
            if (_held != null) _held.Swing(105f, 150f, sp.su);
            if (Audible && WeaponKind != WeaponDefs.Thrown) Sfx.PlayPitched("dash", 0.4f, WeaponKind == WeaponDefs.Mallet ? 0.8f : 1.05f, 0.02f, 0.05f);
        }
        else if (k <= Kind.Shove)
        {
            _strIdx = (int)k; _ph = Ph.Startup;
            _cr?.Attack((int)k, _dir, sp.su + _suAdd, sp.ac, sp.rc);
            if (Audible) Sfx.PlayPitched("dash", k == Kind.Shove ? 0.35f : 0.25f, k == Kind.Shove ? 1.25f : 1.6f, 0.02f, 0.06f);
        }
        else if (k == Kind.Lunge)
        {
            _ph = Ph.Active; _strIdx = -1;
            Fx.Arc(this, 2.2f, new Color(1f, 0.92f, 0.75f, 1f));
            if (Audible) Sfx.PlayPitched("dash", 0.45f, 1.1f, 0.02f, 0.04f);
        }
        else if (k == Kind.Comet)
        {
            _ph = Ph.Comet; _strIdx = -1; _cometUsed = true; _cometHit = false; Comets++;
            if (_pc != null) _pc.CancelDash(); if (_ai != null) _ai.CancelDash();   // the strike owns the motion from here
            var cs = SPECS[7];
            _cr?.Attack(5, _dir, cs.su, cs.ac, cs.rc);
            Fx.Arc(this, 2.4f, new Color(1f, 0.85f, 0.95f, 0.95f), 0.18f);
            if (Audible) { Sfx.PlayPitched("dash", 0.55f, 0.95f, 0.02f, 0.04f); Sfx.PlayPitched("speed", 0.4f, 1.2f, 0.02f, 0.05f); }
            if (_human) CameraFollow.Instance?.Shake(0.06f, 0.08f);   // a small nudge on the launch
        }
        else if (k == Kind.Dive)
        {
            _ph = Ph.Dive; _strIdx = -1; Dives++;
            DiveVel();
            _cr?.Attack(3, _dir, 0f, DIVE_T, 0.1f);
            Fx.Arc(this, 1.5f, new Color(1f, 0.95f, 0.8f, 0.85f), 0.14f);
            if (Audible) Sfx.PlayPitched("dash", 0.45f, 1.3f, 0.02f, 0.04f);
        }
        else
        {
            _ph = Ph.Fall; _strIdx = -1;
            _rb.linearVelocity = new Vector2(_rb.linearVelocity.x * 0.5f, Mathf.Min(_rb.linearVelocity.y, SLAM_VY));
            if (Audible) Sfx.PlayPitched("dash", 0.4f, 0.8f, 0.02f, 0.04f);
        }
        if (_log) Debug.Log($"[Atk] {name} {k} dir={_dir} x={transform.position.x:F1} y={transform.position.y:F1}");
        if (NetRace.Live && !Ghost) NetRace.SendAtk(this, 0, (int)k, _dir, false, WeaponKind);
    }

    // ── ONLINE (KRIS 12-29 20:5x) ─────────────────────────────────────────
    public static int NetAtkPlayed, NetHitsSent, NetHitsTaken;
    public string DebugPh => _ph == Ph.Idle ? "idle" : _ph + "/" + _k + (StepOn ? "#" + (_strIdx + 1) : "");
    /// puppet: the owner started a move — replay it here (op 0 = Begin(kind a), 1 = fist string step a, 2 = weapon string step a,
    /// 3 = hammer drop from the air)
    public void NetBegin(int op, int a, int dir, bool chained, int wk)
    {
        if (!Ghost || !isActiveAndEnabled) return;
        HeroFlavour();
        NetWeapon(wk, -1);
        bool step = op == 1 || op == 2;
        if (_ph != Ph.Idle) { if (step && chained && StepOn) _ph = Ph.Idle; else Cancel(); }
        _dir = dir >= 0 ? 1 : -1; _qn = 0;
        NetAtkPlayed++;
        if (op == 1)
        {
            var fs = ComboTable.Get(_set ?? "hoodie", "fist");
            if (fs == null || fs.Count == 0) { Begin(Kind.Jab1); return; }
            _str = fs; _wStr = false; BeginStep(a, chained, false);
        }
        else if (op == 2 || op == 3)
        {
            if (!HasWeapon) return;
            var ws = WeaponString();
            if (ws == null) { _wStr = false; Begin(Kind.Weapon); }
            else if (op == 3) BeginHammerDrop(ws);
            else { _str = ws; BeginStep(a, chained, true); }
        }
        else
        {
            var k = (Kind)Mathf.Clamp(a, 0, 7);
            if (k == Kind.Weapon && !HasWeapon) return;
            Begin(k);
        }
        if (_log) Debug.Log($"[Net] ATK-PLAY {name} op={op} a={a} dir={_dir} chained={chained} wk={wk}");
    }
    /// puppet: the item in the owner's hand (k = -1 none) and its charges (hits < 0 = unknown, keep mine)
    public void NetWeapon(int k, int hits)
    {
        if (!Ghost) return;
        if (k < 0 || k >= WeaponDefs.COUNT)
        {
            if (HasWeapon && _ph == Ph.Idle) DropWeapon(WeaponHits <= 1);   // mid-swing: the swing ends first
            return;
        }
        if (HasWeapon && WeaponKind != k) DropWeapon(false);
        if (!HasWeapon) { if (!GiveWeapon(k)) return; WeaponPickup.NetTaken(transform.position, k); }
        if (hits >= 0) WeaponHits = Mathf.Max(1, hits);
        _wpnT = Time.time;
    }
    /// state byte of my item for the snapshot: (kind + 1) | charges << 3, 0 = empty hands
    public byte NetWeaponByte => HasWeapon ? (byte)(((WeaponKind + 1) & 7) | (Mathf.Clamp(WeaponHits, 0, 15) << 3)) : (byte)0;
    /// the victim's OWNER screen: a hit decided on the attacker's screen arrives — the same consequences as a local Land
    public static void NetApply(RacerBody att, RacerBody o, float kbx, float vy, bool sharp, float max, int kind, float hurt, bool stumbleA, bool stumbleB)
    {
        if (o == null || !o.isActiveAndEnabled) return;
        var rp = o.GetComponent<RacePlayer>();
        if (rp != null && (rp.hasFinished || rp.InGrace)) return;
        if (kind == RacerBody.K_STOMP) { o.NetStompedBy(att); return; }   // ORCH 21:5x: body contact between players
        if (att != null && o.TryShieldBounce(att)) return;
        if (kind == RacerBody.K_DASH) { o.NetDashShoved(att, kbx); return; }
        float now = Time.time; var k = (Kind)Mathf.Clamp(kind, 0, 7);
        var va = o.GetComponent<RacerAttack>();
        if (va != null) { va._hitB = va._hitA; va._hitA = now; }
        if (stumbleA) o.StumbleUntil = Mathf.Max(o.StumbleUntil, now + 0.15f);
        if (stumbleB) o.StumbleUntil = now + (k == Kind.Weapon ? 0.5f : 0.3f);
        var vsk = o.GetComponent<RacerSkill>(); if (vsk != null && vsk.Anchored) kbx *= 0.3f;
        o.AttackHit(kbx, vy, sharp, max, k > Kind.Jab2);
        var ocr = o.GetComponent<CharacterRunner>();
        if (hurt > 0f && ocr != null) ocr.Hurt(Mathf.Abs(o.Rb.linearVelocity.y) < 0.6f ? Mathf.Min(hurt, 0.12f) : hurt);
        bool big = k >= Kind.Shove; int dir = kbx >= 0f ? 1 : -1;
        var b = o.HB; int so = ocr != null && ocr.BodyRenderer != null ? ocr.BodyRenderer.sortingOrder + 2 : 51;
        if (o.IsHuman || OnCamera(b.center)) Fx.Star((Vector2)b.center - Vector2.right * dir * 0.3f, k == Kind.Weapon ? 2.6f : big ? 1.7f : 1.1f, so);
        if (o.IsHuman)
        {
            HitsTaken++; NetHitsTaken++; if (big) RacerBody.Bonked++;
            if (!HitFeedback.On) Sfx.PlayPitched("bonk", big ? 0.9f : 0.5f, big ? 1f : 1.35f, 0.03f, 0.08f);
            if (k == Kind.Weapon) Sfx.PlayPitched("land", 0.8f, 1.5f, 0.03f, 0.05f);
            if (big) CameraFollow.Instance?.Shake(k == Kind.Weapon ? 0.16f : 0.12f, 0.1f);
            HitFeedback.Hurt(dir, big);
        }
        if (_log) Debug.Log($"[Net] HIT-TAKEN {o.name} from {(att != null ? att.name : "?")} {k} kb={kbx:F1} vy={vy:F1}");
    }

    bool Audible => _human || OnCamera(transform.position);

    void Cancel()
    {
        _ph = Ph.Idle; MoveMul = 1f; _queued = false; _cr?.AttackEnd(); _hamDrop = false; Slammers.Remove(this);
        if (_held != null) _held.Rest();
        if (_shadow != null) _shadow.enabled = false;
    }

    // ── state machine ─────────────────────────────────────────────────────
    void Tick()
    {
        float now = Time.time, t = now - _phT;
        // the string drops: short lockout before a fresh one
        if (_ph == Ph.Idle && _chainUntil > 0f && now >= _chainUntil) { _chainUntil = -9f; _strIdx = -1; _lockUntil = Mathf.Max(_lockUntil, now + DROP_LOCK); if (_wStr) { SpendStringCharge(); _wStr = false; } }
        // KRIS 12-29 00:1x SLOW-DOWN: a live ground string caps the run speed at ~50 % (in over 0.1 s, back over 0.15 s)
        bool strLive = _ph != Ph.Idle && StepOn && Grounded;
        _slowW = Mathf.MoveTowards(_slowW, strLive ? 1f : 0f, Time.deltaTime / (strLive ? 0.1f : 0.15f));
        float strMul = 1f - (1f - STR_SLOW) * _slowW;
        if (_ph == Ph.Idle) { MoveMul = strMul; return; }
        if (_k == Kind.Weapon && !HasWeapon) { Cancel(); return; }
        var sp = Cur;
        TickPhase(now, t, sp);
        if (StepOn) MoveMul = Mathf.Min(MoveMul, strMul);
        if (HamStep && (_ph == Ph.Startup || _ph == Ph.Active)) MoveMul = Mathf.Min(MoveMul, 0.2f);   // heavy: planted while the head comes down
        if (_ph != Ph.Idle && StepOn && _ph <= Ph.Recovery) _cr?.AttackKeep(0.05f);
    }
    void TickPhase(float now, float t, Spec sp)
    {
        switch (_ph)
        {
            case Ph.Startup:
                MoveMul = 0.85f;
                if (HamStep) SlamMark(SlamPoint(), sp.w, t / Mathf.Max(0.05f, sp.su));
                if (_k == Kind.Weapon && _wStr && t >= sp.su) { _ph = Ph.Active; _phT = now; WeaponFx(sp); Slammers.Remove(this); if (_shadow != null) _shadow.enabled = false; }
                else if (_k == Kind.Weapon && t >= sp.su)
                {
                    _ph = Ph.Active; _phT = now;
                    if (_held != null) _held.Swing(150f, -30f, sp.ac);
                    WeaponFx(sp);
                }
                else if (_k != Kind.Weapon && t >= sp.su + _suAdd) { _ph = Ph.Active; _phT = now; Fx.Arc(this, _k == Kind.Shove ? 1.9f : 1.4f, _k == Kind.Shove ? new Color(1f, 0.85f, 0.55f, 0.95f) : new Color(1f, 1f, 1f, 0.85f)); }
                break;
            case Ph.Active:
                MoveMul = _k == Kind.Lunge ? 1f : 0.85f;
                if (!(_k == Kind.Weapon && WeaponKind == WeaponDefs.Thrown)) Sweep(sp);   // a throw hits through its projectile
                if (_k == Kind.Lunge)
                {
                    if (t >= sp.ac || (!Dashing && now - _dashEndT > LUNGE_WIN)) { _lockUntil = now + sp.lockAfter; Cancel(); }
                }
                else if (_k == Kind.Weapon && _wStr && t >= sp.ac)
                {
                    _ph = Ph.Recovery; _phT = now; _chainUntil = now + sp.rc + _chain;
                    if (WeaponKind == WeaponDefs.Thrown) WeaponHits--;   // a throw string spends one charge per throw
                    else if (WeaponKind == WeaponDefs.Hammer) { if (_hitThis.Count > 0 || _dumHit) { WeaponHits--; WeaponDefs.HitsLanded++; SlamHits++; if (WeaponDefs.Log || _log) Debug.Log($"[Wpn] SLAM-HIT {name} step={_strIdx + 1} victims={_hitThis.Count} dummy={_dumHit} left={WeaponHits}"); } }   // KRIS 18:5x: every slam that lands spends one
                    else if (_hitThis.Count > 0 || _dumHit) _wStrLanded = true;
                }
                else if (_k == Kind.Weapon && t >= sp.ac)
                {
                    _ph = Ph.Recovery; _phT = now;
                    if (WeaponKind == WeaponDefs.Thrown) WeaponHits--;   // every throw uses one
                    else if (_hitThis.Count > 0 || _dumHit) { WeaponHits--; WeaponDefs.HitsLanded++; if (WeaponDefs.Log) Debug.Log($"[Wpn] SWING-HIT {name} k={WeaponKind} victims={_hitThis.Count} left={WeaponHits}"); }
                }
                else if (t >= sp.ac) { _ph = Ph.Recovery; _phT = now; _chainUntil = now + sp.rc + _chain; }
                break;
            case Ph.Recovery:
                MoveMul = 1f;
                if (StepOn && _step.hit2 >= 0)   // the second hit frame of the step (its own victims list, no grace against my own first hit)
                {
                    float e = now - _stepT0, a = _step.FrameT0(_step.hit2), b = a + _step.ms[_step.hit2] / 1000f;
                    if (e >= a && e < b)
                    {
                        if (!_hit2Armed) { _hit2Armed = true; _hitThis.Clear(); _dumThis.Clear(); SecondHits++; sp = Cur; Fx.Arc(this, 1.5f, new Color(1f, 1f, 1f, 0.85f)); if (Audible) Sfx.PlayPitched("dash", 0.25f, 1.75f, 0.02f, 0.06f); }
                        _noGrace = true; Sweep(sp); _noGrace = false;
                    }
                }
                if (t >= sp.rc)
                {
                    if (_k == Kind.Weapon && _wStr)
                    {
                        if (_step.fin || (HasWeapon && WeaponHits <= 0)) { _lockUntil = now + sp.lockAfter; _chainUntil = -9f; _strIdx = -1; Cancel(); SpendStringCharge(); _wStr = false; if (HasWeapon && WeaponHits <= 0) DropWeapon(true); }
                        else if (_queued && HasWeapon) { _ph = Ph.Idle; BeginStep(_strIdx + 1, true, true); }
                        else Cancel();
                    }
                    else if (_k == Kind.Weapon) { _lockUntil = now + sp.lockAfter; Cancel(); if (HasWeapon && WeaponHits <= 0) DropWeapon(true); }
                    else if (_k == Kind.Shove)
                    {
                        int q = _qn; _lockUntil = now + sp.lockAfter; _chainUntil = -9f; _strIdx = -1; Cancel();
                        if (q > 0 && StepOn && _str != null && _str.Count > 1 && Grounded && _human) { _ph = Ph.Idle; BeginStep(0, false, false); _qn = q - 1; }
                    }
                    else if (_queued && _str != null && _strIdx + 1 < _str.Count) { _ph = Ph.Idle; BeginStep(_strIdx + 1, true, false); }
                    else { Cancel(); if (_step != null && _step.noSkip && Grounded && _rb != null && Mathf.Abs(_rb.linearVelocity.x) < 2f) _cr?.AttackLinger(0.09f); }
                }
                break;
            case Ph.Fall:
                MoveMul = 0.5f;
                if (_hamDrop)
                {
                    // KRIS 18:5x: the hammer in the air = the hero drops and slams where he lands
                    var gh = Physics2D.Raycast(new Vector2(transform.position.x + _dir * _step.hx, FeetY + 0.05f), Vector2.down, 30f, GroundMask);
                    if (gh.collider != null) SlamMark(gh.point, sp.w, 1f); else if (_shadow != null) _shadow.enabled = false;
                    if ((Grounded || _slamOnBody || (t > 0.15f && Mathf.Abs(VelY) < 0.5f)) && t > 0.03f)
                    {
                        _hamDrop = false; _slamOnBody = false; _hitThis.Clear(); _dumThis.Clear(); _dumHit = false;
                        _ph = Ph.Active; _phT = now; float sk = _step.FrameT0(_step.hit);
                        _cr?.Attack(2, _dir, 0f, sp.ac, sp.rc, _step, sk);
                        if (_held != null) _held.Path(_step.ms, _step.ang, sk);
                        if (_shadow != null) _shadow.enabled = false;
                        WeaponFx(sp);
                        if (_log) Debug.Log($"[Atk] HAMMER-LAND {name} x={transform.position.x:F1} y={transform.position.y:F1}");
                    }
                    else if (t > 1.5f || (_pc != null && _pc.IsWallSliding)) { _lockUntil = now + 0.3f; Cancel(); }
                    break;
                }
                SlamShadow();
                if ((Grounded || _slamOnBody || (t > 0.15f && Mathf.Abs(VelY) < 0.5f)) && t > 0.03f) { _slamOnBody = false; Shockwave(); _ph = Ph.Lag; _phT = now; MoveMul = 0f; if (_shadow != null) _shadow.enabled = false; }
                else if (t > 1.5f || (_pc != null && _pc.IsWallSliding)) { _lockUntil = now + sp.lockAfter; Cancel(); }
                break;
            case Ph.Lag:
                MoveMul = 0f;
                if (t >= (_k == Kind.Comet ? _cometLag : _k == Kind.Dive ? sp.rc : LAG)) { _lockUntil = now + sp.lockAfter; Cancel(); }
                break;
            case Ph.Comet:
                MoveMul = 1f;
                if (Grounded && t > sp.su + 0.03f)
                {
                    _cometLag = _cometHit ? COMET_HITLAG : COMET_WHIFF; if (!_cometHit) CometWhiffs++;
                    _ph = Ph.Lag; _phT = now; MoveMul = 0f;
                    _rb.linearVelocity = new Vector2(_rb.linearVelocity.x * 0.25f, 0f);
                    _cr?.CometLand(_cometLag);
                    DashFx.Brake(new Vector2(transform.position.x, FeetY), _dir, SortOrder());
                    if (Audible) Sfx.PlayPitched("land", 0.6f, 1.1f, 0.02f, 0.05f);
                    if (_log) Debug.Log($"[Atk] COMET-LAND {name} hit={_cometHit} lag={_cometLag:F2} x={transform.position.x:F1}");
                }
                else if (t >= sp.su + sp.ac || (_pc != null && _pc.IsWallSliding))
                {
                    if (!_cometHit) CometWhiffs++;
                    _lockUntil = now + sp.lockAfter; Cancel();
                    _rb.linearVelocity = new Vector2(_dir * 9f, Mathf.Min(_rb.linearVelocity.y, 0f));   // hand over at run speed, then gravity
                    if (_log) Debug.Log($"[Atk] COMET-END {name} hit={_cometHit} x={transform.position.x:F1} y={transform.position.y:F1}");
                }
                break;
            case Ph.Dive:
                MoveMul = 1f;
                if (Grounded && t > 0.03f) { _ph = Ph.Lag; _phT = now; MoveMul = 0f; DashFx.DjPuff(new Vector2(transform.position.x, FeetY), SortOrder()); }   // no slam shockwave
                else if (t >= sp.ac || (_pc != null && _pc.IsWallSliding)) { _lockUntil = now + sp.lockAfter; Cancel(); }
                break;
        }
    }

    void DiveVel()
    {
        float a = DIVE_ANG * Mathf.Deg2Rad;
        _rb.linearVelocity = new Vector2(_dir * DIVE_V * Mathf.Cos(a), -DIVE_V * Mathf.Sin(a));
    }
    void DiveFixed()
    {
        if (Time.time - _phT >= DIVE_T) return;
        DiveVel();
        // hitbox at the leading foot: ahead and below the body centre
        var box = new Bounds(new Vector3(transform.position.x + _dir * 0.55f, transform.position.y - 0.35f, 0f), new Vector3(0.95f, 0.95f, 1f));
        RacerBody best = null; float bd = 99f;
        foreach (var o in RacerBody.All)
        {
            if (!Victim(o) || _hitThis.Contains(o)) continue;
            var ob = o.HB; ob.center = new Vector3(ob.center.x, ob.center.y, 0f); ob.size = new Vector3(ob.size.x, ob.size.y, 1f);
            if (!box.Intersects(ob)) continue;
            float d = Mathf.Abs(ob.center.x - transform.position.x); if (d < bd) { bd = d; best = o; }
        }
        bool dum = TrainingDummy.All.Count > 0 && TrainingDummy.HitBox(box, _dir, SPECS[6].kb * _kbMul, false, MoveName(), _dumThis, null, true) > 0;
        if (best == null && !dum) return;
        if (best != null)
        {
            _hitThis.Add(best);
            if (Land(best, _dir, SPECS[6].kb * _kbMul, 0f, SPECS[6].hurt, false, Kind.Dive, (Vector2)best.HB.center - Vector2.right * _dir * 0.3f)) DiveHits++;
        }
        // the kicker bounces up-back off the target and keeps control (one jump granted for a chain)
        _rb.linearVelocity = new Vector2(-_dir * DIVE_BOUNCE_VX, DIVE_BOUNCE_VY);
        if (_pc != null) _pc.GrantJumpWindow(0.35f);
        if (_log) Debug.Log($"[Atk] DIVE-HIT {name} -> {(best != null ? best.name : "dummy")} x={transform.position.x:F1}");
        _lockUntil = Time.time + 0.2f; Cancel();
    }

    float _cometPrevX;
    static int _cwOld = -1; static bool CometWallOld { get { if (_cwOld < 0) _cwOld = (Application.absoluteURL ?? "").Contains("cometwall=old") ? 1 : 0; return _cwOld == 1; } }
    void CometFixed()
    {
        var cs = SPECS[7]; float t = Time.time - _phT;
        if (t < cs.su) { _cometPrevX = _rb.position.x;  _rb.linearVelocity = new Vector2(_dir * 4f, Mathf.Max(_rb.linearVelocity.y * 0.2f, 0.5f)); return; }   // the coil: a short hang
        if (t >= cs.su + cs.ac) return;
        // blocked by a wall: the strike stops there. TASKS40 #121: judged by how far the body really moved since the last
        // tick — PlayerController (runs first) writes vx = input × speed, so with no direction held vx read 0 here and the
        // comet was cut after ~1.7 u as if it had hit a wall. ?cometwall=old = the old velocity test.
        float movedVx = (_rb.position.x - _cometPrevX) / Time.fixedDeltaTime; _cometPrevX = _rb.position.x;
        if (_log) Debug.Log($"[CometT] {name} t={t:F3} x={_rb.position.x:F2} moved={movedVx:F1} vxIn={_rb.linearVelocity.x:F1} ft={Time.fixedTime:F3}");
        if (!Ghost && t > cs.su + 0.06f && (CometWallOld ? Mathf.Abs(_rb.linearVelocity.x) < 2f : Mathf.Abs(movedVx) < 2f)) { _phT = Time.time - cs.su - cs.ac; return; }
        float v = COMET_V * (_cometHit ? 0.7f : 1f), a = COMET_ANG * Mathf.Deg2Rad;
        _rb.linearVelocity = new Vector2(_dir * v * Mathf.Cos(a), -v * Mathf.Sin(a));
        if (_hitThis.Count >= MAX_PER_SWING) return;
        var box = new Bounds(new Vector3(transform.position.x + _dir * 0.6f, transform.position.y - 0.1f, 0f), new Vector3(cs.w, cs.h, 1f));
        foreach (var o in RacerBody.All)
        {
            if (_hitThis.Count >= MAX_PER_SWING) break;
            if (!Victim(o) || _hitThis.Contains(o)) continue;
            var ob = o.HB; ob.center = new Vector3(ob.center.x, ob.center.y, 0f); ob.size = new Vector3(ob.size.x, ob.size.y, 1f);
            if (!box.Intersects(ob)) continue;
            _hitThis.Add(o);
            if (Land(o, _dir, cs.kb * _kbMul, cs.vy, cs.hurt, false, Kind.Comet, (Vector2)ob.center - Vector2.right * _dir * 0.3f)) { _cometHit = true; CometHits++; }
            if (_log) Debug.Log($"[Atk] COMET-HIT {name} -> {o.name} x={transform.position.x:F1}");
        }
        if (TrainingDummy.All.Count > 0 && TrainingDummy.HitBox(box, _dir, cs.kb * _kbMul, false, MoveName(), _dumThis, null, true) > 0)
        {
            if (!_cometHit) { CometHits++; if (_human) { HitStop.Do(0.08f); CameraFollow.Instance?.Shake(0.18f, 0.12f); Haptics.Buzz(1); } }
            _cometHit = true;
            if (_log) Debug.Log($"[Atk] COMET-HIT {name} -> dummy x={transform.position.x:F1}");
        }
    }

    void FixedUpdate()
    {
        AdvanceRoot();
        if (_ph == Ph.Comet && _rb != null) { CometFixed(); return; }
        if (_ph == Ph.Dive && _rb != null) { DiveFixed(); return; }
        if (_ph == Ph.Fall && _rb != null)
        {
            _rb.linearVelocity = new Vector2(_rb.linearVelocity.x, Mathf.Min(_rb.linearVelocity.y, SLAM_VY));
            // a racer right under me: shoved aside, never spiked down into a pit
            Vector2 c = new Vector2(transform.position.x, FeetY - 0.3f);
            foreach (var o in RacerBody.All)
            {
                if (!Victim(o) || _hitThis.Contains(o)) continue;
                if (o.HB.center.y > FeetY) continue;   // only racers whose body is below my feet (landing among them = shockwave)
                if (!o.HB.Intersects(new Bounds(c, new Vector3(1.0f, 0.7f, 1f)))) continue;
                _hitThis.Add(o);
                int side = o.transform.position.x >= transform.position.x ? 1 : -1;
                Land(o, side, 5f * _kbMul, 0f, 0.2f, false, Kind.Slam, o.transform.position);
                _slamOnBody = true;   // landed on someone's head: the slam ends right here (no riding the pack for seconds)
                break;
            }
        }
    }

    bool Victim(RacerBody o)
    {
        if (o == null || o == _body || !o.isActiveAndEnabled || o.Col == null) return false;
        var rp = o.GetComponent<RacePlayer>();
        if (rp != null && (rp.hasFinished || rp.InGrace)) return false;
        if (GhostFly.IsPhys(o)) return false;
        if (ChainDuo.Active && rp != null && _rp != null && ChainDuo.Mate(_rp) == rp) return false;   // never your own chain mate
        if (!_human && !o.IsHuman && !o.NetHuman && _k != Kind.Weapon && !OnCamera(transform.position)) return false;   // bot↔bot only where you can see it (a pickup weapon swings anywhere: bots really use them)
        return true;
    }

    void Sweep(Spec sp)
    {
        if (_k == Kind.Weapon && WeaponKind == WeaponDefs.Mallet && (!StepOn || _step.tag == "slam")) { MalletRing(sp); return; }   // KRIS 23:5x: only the slam step rings
        float w = sp.w + (_k == Kind.Lunge ? _lungeW : 0f);
        int maxV = _k == Kind.Weapon && HasWeapon ? WeaponDefs.D[WeaponKind].victims : MAX_PER_SWING;
        bool cone = _k == Kind.Weapon && WeaponKind == WeaponDefs.Fan;
        var box = new Bounds(new Vector3(transform.position.x + _dir * (HW + w * 0.5f - 0.15f), transform.position.y, 0f), new Vector3(w + 0.3f, sp.h, 1f));
        if (StepOn && !_step.LegacyBox)
        {
            // the step's own box (u from the feet pivot), widened to the body band so a grounded racer of any height is in it
            float x0 = Mathf.Min(_step.hx, 0.25f), x1 = _step.hx + _step.hw + 0.15f, y0 = Mathf.Min(_step.hy, 0.25f), y1 = Mathf.Max(_step.hy + _step.hh, 1.3f);
            float fy = FeetY;
            box = new Bounds(new Vector3(transform.position.x - _advDone + _dir * (x0 + x1) * 0.5f, fy + (y0 + y1) * 0.5f, 0f), new Vector3(x1 - x0, y1 - y0, 1f));
        }
        int botCap = 0;
        // one swing hits at most MAX_PER_SWING racers, nearest first (a jab into a 30-bot blob must not bowl the whole pack)
        _cand.Clear();
        foreach (var o in RacerBody.All)
        {
            if (!Victim(o) || _hitThis.Contains(o)) continue;
            var ob = o.HB; ob.center = new Vector3(ob.center.x, ob.center.y, 0f); ob.size = new Vector3(ob.size.x, ob.size.y, 1f);
            if (!box.Intersects(ob)) continue;
            if (cone)   // KRIS 10:2x fan: a widening wind cone (±0.8 u at the hand → ±1.8 u at 5 u)
            {
                float dx = Mathf.Abs(ob.center.x - transform.position.x), dy = Mathf.Abs(ob.center.y - transform.position.y);
                if (dy - ob.extents.y > 0.8f + dx * 0.2f) continue;
            }
            _cand.Add(o);
        }
        if (TrainingDummy.All.Count > 0)
        {
            float px = transform.position.x, py = transform.position.y;
            System.Func<Bounds, bool> cf = null;
            if (cone) cf = b => Mathf.Abs(b.center.y - py) - b.extents.y <= 0.8f + Mathf.Abs(b.center.x - px) * 0.2f;
            if (TrainingDummy.HitBox(box, _dir, sp.kb * _kbMul, _k == Kind.Weapon, MoveName(), _dumThis, cf, _k > Kind.Jab2) > 0) _dumHit = true;
        }
        if (_cand.Count > 1) { float x0 = transform.position.x; _cand.Sort((p, q) => Mathf.Abs(p.transform.position.x - x0).CompareTo(Mathf.Abs(q.transform.position.x - x0))); }
        foreach (var o in _cand)
        {
            if (_hitThis.Count >= maxV) break;
            // splash weapons in a bot's hand: at most 3 other bots per swing (routes stay valid), the human always counts
            if (_k == Kind.Weapon && !_human && !o.IsHuman) { if (botCap >= 3) continue; botCap++; }
            var ob = o.HB;
            _hitThis.Add(o);
            bool sharp = _k == Kind.Lunge;
            if (Land(o, _dir, sp.kb * _kbMul, sp.vy, sp.hurt, sharp, _k, (Vector2)ob.center - Vector2.right * _dir * 0.3f) && _k == Kind.Lunge)
            {
                if (_pc != null) _pc.CancelDash(); if (_ai != null) _ai.CancelDash();
            }
        }
    }

    /// KRIS 10:2x mallet: the head hits the ground in front of me → every racer standing within r (both sides) is blown away from me
    void MalletRing(Spec sp)
    {
        float r = sp.w; Vector2 at = SlamPoint();
        int maxV = WeaponDefs.D[WeaponDefs.Mallet].victims, botCap = 0;
        _cand.Clear();
        foreach (var o in RacerBody.All)
        {
            if (!Victim(o) || _hitThis.Contains(o)) continue;
            var ob = o.HB;
            float dx = ob.center.x - at.x; if (Mathf.Abs(dx) > r + ob.extents.x) continue;
            if (ob.min.y > at.y + 1.0f || ob.max.y < at.y - 0.3f) continue;   // standing on (about) my floor, or a low hop
            _cand.Add(o);
        }
        if (TrainingDummy.All.Count > 0 && TrainingDummy.HitRing(at, r, sp.kb * _kbMul, true, MoveName(), _dumThis, true) > 0) _dumHit = true;
        if (_cand.Count > 1) { float x0 = at.x; _cand.Sort((p, q) => Mathf.Abs(p.transform.position.x - x0).CompareTo(Mathf.Abs(q.transform.position.x - x0))); }
        foreach (var o in _cand)
        {
            if (_hitThis.Count >= maxV) break;
            if (!_human && !o.IsHuman) { if (botCap >= 3) continue; botCap++; }
            _hitThis.Add(o);
            int side = o.transform.position.x >= at.x ? 1 : -1;
            float near = 1f - 0.25f * Mathf.Clamp01((Mathf.Abs(o.transform.position.x - at.x) - 1f) / Mathf.Max(0.1f, r - 1f));   // edge of the ring ×0.75
            Land(o, side, sp.kb * _kbMul * near, sp.vy, sp.hurt, false, Kind.Weapon, (Vector2)o.HB.center - Vector2.right * side * 0.3f);
        }
    }

    /// KRIS 10:3x THROWN: the projectile touched something at p — the first racer there gets a medium shove (true = it's spent)
    public bool ProjectileHit(Vector2 p, float r, int dir, float kbMul = 1f)
    {
        foreach (var o in RacerBody.All)
        {
            if (o == null || o == _body || !o.isActiveAndEnabled || o.Col == null) continue;
            var rp = o.GetComponent<RacePlayer>();
            if (rp != null && (rp.hasFinished || rp.InGrace)) continue;
            if (GhostFly.IsPhys(o)) continue;
            if (ChainDuo.Active && rp != null && _rp != null && ChainDuo.Mate(_rp) == rp) continue;
            var b = o.HB;
            float dx = Mathf.Max(b.min.x - p.x, 0f, p.x - b.max.x), dy = Mathf.Max(b.min.y - p.y, 0f, p.y - b.max.y);
            if (dx * dx + dy * dy > r * r) continue;
            var d = WeaponDefs.D[WeaponDefs.Thrown];
            bool landed = Land(o, dir, d.kb * _kbMul * kbMul, d.vy, d.hurt, false, Kind.Weapon, p);
            if (landed) WeaponDefs.HitsLanded++;
            if (WeaponDefs.Log) Debug.Log($"[Wpn] THROW-HIT {name} -> {o.name} landed={landed} x={p.x:F1} y={p.y:F1}");
            return true;
        }
        if (TrainingDummy.All.Count > 0 && TrainingDummy.HitPoint(p, r, dir, WeaponDefs.D[WeaponDefs.Thrown].kb * _kbMul * kbMul, _throwName ?? WeaponDefs.Name(WeaponDefs.Thrown))) return true;
        return false;
    }

    /// KRIS 10:2x: what each item visibly does at the moment it connects
    void WeaponFx(Spec sp)
    {
        int k = WeaponKind; bool vis = Audible;
        Color tr = WeaponSkins.Trail(_wset, new Color(0.75f, 1f, 0.6f));   // KRIS 10:3x: the set's trail colour
        string tag = StepOn ? _step.tag : null;
        if (k == WeaponDefs.Thrown)
        {
            var go = new GameObject("WpnProjectile");
            go.transform.position = transform.position + new Vector3(_dir * 0.45f, 0.35f, 0f);
            var pj = go.AddComponent<WeaponProjectile>(); pj.owner = this; pj.dir = _dir < 0 ? -1 : 1; pj.order = SortOrder();
            if (tag != null) { pj.Kind(tag); _throwName = Ru ? _step.ru : _step.en; } else _throwName = null;
            var b = _cr != null ? _cr.BodyRenderer : null; pj.layer = b != null ? b.sortingLayerID : 0;
            // drawn throw clip: the ball is SEEN leaving the hand of the release frame, then settles on the flight line (flight unchanged)
            if (StepOn && _step.ry > 0f && b != null && _cr.HasComboArt(_step)) pj.vis = (Vector2)b.transform.TransformPoint(new Vector3(_step.rx, _step.ry, 0f)) - (Vector2)go.transform.position;
            pj.Init(_wset);
            if (_held != null) _held.Hide(sp.ac + sp.rc + 0.05f);
            Fx.Arc(this, 1.6f, new Color(tr.r, tr.g, tr.b, 0.8f), 0.14f);
            if (vis) Sfx.PlayPitched("dash", 0.45f, 1.45f, 0.02f, 0.05f);
            if (WeaponDefs.Log) Debug.Log($"[Wpn] THROW {name} set={_wset} dir={_dir} left={WeaponHits - 1}");
            return;
        }
        if (StepOn && k == WeaponDefs.Hammer && tag != "slam")
        {
            // KRIS 23:5x hammer string, non-slam steps: a heavy arc + a small thud, no ground ring
            float reach = _step.hx + _step.hw;
            Fx.Arc(this, reach + 0.6f, new Color(1f, 0.82f, 0.5f, 0.95f), 0.22f);
            Fx.Arc(this, reach + 1.0f, new Color(1f, 0.95f, 0.8f, 0.4f), 0.28f);
            if (vis) Sfx.PlayPitched("land", 0.6f, 0.8f + 0.1f * _step.index, 0.02f, 0.04f);
            if (_human) CameraFollow.Instance?.Shake(0.07f, 0.08f);
            return;
        }
        if (StepOn && k == WeaponDefs.Fan && tag != "gust" && _step.index != 1)
        {
            // flicks / spins: a quick light arc; the wide sweep (step 2) and the gust keep the full wind wave
            Fx.Arc(this, _step.hx + _step.hw * 0.7f, new Color(1f, 0.82f, 0.94f, 0.9f), 0.14f);
            if (vis) Sfx.PlayPitched("speed", 0.4f, 1.4f + 0.05f * _step.index, 0.02f, 0.05f);
            return;
        }
        if (k == WeaponDefs.Bamboo)
        {
            // a long staff trail: a big arc reaching ~3.5 u + a fainter, wider after-image
            Fx.Arc(this, sp.w + 1.45f, Color.Lerp(new Color(tr.r, tr.g, tr.b, 0.95f), new Color(1f, 1f, 1f, 0.95f), 0.35f), 0.20f);
            Fx.Arc(this, sp.w + 1.9f, new Color(1f, 1f, 0.85f, 0.45f), 0.26f);
            if (vis) Sfx.PlayPitched("dash", 0.5f, 0.85f, 0.02f, 0.04f);
        }
        else if (k == WeaponDefs.Fan)
        {
            Fx.Arc(this, 2.6f, new Color(1f, 0.82f, 0.94f, 0.9f), 0.16f);
            Fx.Wave(this, sp.w, new Color(1f, 0.85f, 0.95f, 0.85f));
            if (vis) Sfx.PlayPitched("speed", 0.55f, 1.25f, 0.02f, 0.05f);
        }
        else
        {
            // KRIS 18:5x ground slam: the ring grows from the impact point to the splash radius, dust along the floor, a low thud
            Vector2 at = SlamPoint(); bool big = StepOn && _step.fin && _str != null && _str.Count > 1;
            Fx.Ring(at, sp.w, SortOrder(), new Color(1f, 0.8f, 0.45f, 0.95f), big ? 0.36f : 0.3f);
            Fx.Ring(at, sp.w * 0.62f, SortOrder(), new Color(1f, 1f, 0.85f, 0.75f));
            Fx.Ring(at, sp.w * 0.3f, SortOrder(), new Color(1f, 1f, 1f, 0.9f), 0.14f);
            DashFx.SlamDust(at, sp.w * 1.5f, SortOrder());
            DashFx.DjPuff(at, SortOrder());
            if (big) { DashFx.DjPuff(at + Vector2.right * sp.w * 0.6f, SortOrder()); DashFx.DjPuff(at - Vector2.right * sp.w * 0.6f, SortOrder()); }
            if (vis) { Sfx.PlayPitched("land", 1f, big ? 0.5f : 0.6f, 0.02f, 0.04f); Sfx.PlayPitched("rumble", big ? 0.7f : 0.5f, big ? 1.1f : 1.3f, 0.05f, 0.05f); }
            if (_human || OnCamera(at)) CameraFollow.Instance?.Shake(_human ? (big ? 0.24f : 0.16f) : 0.08f, big ? 0.16f : 0.12f);
            if (_human) Haptics.Buzz(1);
        }
    }

    void Shockwave()
    {
        float r = _slamR;
        Vector2 at = new Vector2(transform.position.x, FeetY);
        Fx.Ring(at, r, SortOrder(), new Color(1f, 0.9f, 0.7f, 0.9f));
        DashFx.DjPuff(at, SortOrder());
        if (Audible) { Sfx.PlayPitched("land", 0.9f, 0.75f, 0.02f, 0.04f); }
        if (_human) CameraFollow.Instance?.Shake(0.1f, 0.1f);
        if (TrainingDummy.All.Count > 0) TrainingDummy.HitRing(at, r + 0.4f, 4f * _kbMul, false, MoveName(), _dumThis, false);
        foreach (var o in RacerBody.All)
        {
            if (!Victim(o) || _hitThis.Contains(o)) continue;
            Vector2 d = (Vector2)o.transform.position - at;
            if (_hitThis.Count >= 5) break;   // a slam into a 30-bot blob tosses the nearest few, not the whole pack
            if (d.magnitude > r + 0.4f || Mathf.Abs(o.Rb.linearVelocity.y) > 0.6f) continue;   // only racers on the ground
            float fy = o.HB.min.y; if (Mathf.Abs(fy - at.y) > 0.6f) continue;
            _hitThis.Add(o);
            int side = d.x >= 0f ? 1 : -1;
            Land(o, side, 4f * _kbMul, SPECS[4].vy, SPECS[4].hurt, false, Kind.Slam, o.transform.position);
        }
    }

    int SortOrder() { var b = _cr != null ? _cr.BodyRenderer : null; return b != null ? b.sortingOrder + 1 : 50; }

    void SlamShadow()
    {
        if (!_human && !OnCamera(transform.position)) return;
        var h = Physics2D.Raycast(new Vector2(transform.position.x, FeetY + 0.05f), Vector2.down, 30f, GroundMask);
        if (h.collider == null) { if (_shadow != null) _shadow.enabled = false; return; }
        if (_shadow == null)
        {
            var go = new GameObject("SlamShadow"); _shadow = go.AddComponent<SpriteRenderer>();
            _shadow.sprite = Fx.RingSprite(); _shadow.color = new Color(1f, 0.35f, 0.35f, 0.7f);
        }
        _shadow.enabled = true; _shadow.sortingOrder = SortOrder() - 2; _shadow.color = new Color(1f, 0.35f, 0.35f, 0.7f);
        var b = _cr != null ? _cr.BodyRenderer : null; if (b != null) _shadow.sortingLayerID = b.sortingLayerID;
        _shadow.transform.position = new Vector3(h.point.x, h.point.y + 0.05f, 0f);
        float d = _slamR * 2f; _shadow.transform.localScale = new Vector3(d, d * 0.28f, 1f);
    }

    /// apply one hit on `o` (from me). false = blocked (grace / cap / shield)
    bool Land(RacerBody o, int dir, float kb, float vy, float hurt, bool sharp, Kind k, Vector2 fxAt)
    {
        if (Ghost) return false;   // ONLINE: a replayed move never decides a hit — the owner's screen does
        bool remote = NetRace.Live && NetRace.IsPuppet(o);   // the victim lives on another screen: the hit is sent there
        var va = o.GetComponent<RacerAttack>();
        float now = Time.time;
        if (va != null)
        {
            int id = GetInstanceID();
            if (!_noGrace && va._graceBy.TryGetValue(id, out float g) && now < g) { BlockedHit(o, k, "grace"); return false; }
            if ((o.IsHuman || (o.NetHuman && !_human)) && now - va._hitA < 1.5f && now - va._hitB < 1.5f) { BlockedHit(o, k, "cap"); return false; }   // the human takes ≤ 2 hits per 1.5 s (a bot pack can't juggle him)
            // TASKS40 #14: steps of a weapon STRING use the fist grace (a 1 s grace ate steps 2..4 on a racer still in reach)
            bool strStep = k == Kind.Weapon && StepOn && HitFeedback.On;
            va._graceBy[id] = now + (k <= Kind.Shove || strStep ? FIST_GRACE : GRACE); va._hitB = va._hitA; va._hitA = now;   // KRIS 15:5x: the fist keeps landing (~3 hits/s)
            va.HeroFlavour();
        }
        if (!remote && o.TryShieldBounce(_body)) return false;
        // from behind (the victim already moves / faces my way): half knockback + a short stumble, never a free boost
        var ocr = o.GetComponent<CharacterRunner>(); var ovx = remote && ocr != null && ocr.Puppet != null ? ocr.Puppet.V.x : o.Rb.linearVelocity.x;
        bool stA = k <= Kind.Jab2, stB = false;
        int vf = Mathf.Abs(ovx) > 1f ? (ovx > 0 ? 1 : -1) : ocr != null ? ocr.Face : 0;
        if (k <= Kind.Jab2) o.StumbleUntil = Mathf.Max(o.StumbleUntil, now + 0.15f);   // KRIS 15:5x: a punched racer visibly stumbles (~0.15 s run interrupt)
        if (k != Kind.Slam && k != Kind.Dive && k != Kind.Comet && vf == dir) { stB = true; kb *= k == Kind.Weapon ? 1f : k == Kind.Shove || k == Kind.Lunge ? 0.75f : 0.5f;   /* KRIS 10:2x: racers are mostly hit from behind — the finisher / weapons must still carry */ o.StumbleUntil = now + (k == Kind.Weapon ? 0.5f : 0.3f); }
        if (va != null) kb *= va._resist;
        var vsk = o.GetComponent<RacerSkill>(); if (vsk != null && vsk.Anchored) kb *= 0.3f;   // #14 GORO anchored after a quake
        bool wind = k == Kind.Lunge && _body != null && now < _body.ShoveBoostUntil;          // #14 REN second-wind lunge
        if (wind) kb *= 1.2f;
        if (!_human && !o.IsHuman && !o.NetHuman) kb *= 0.5f;   // bot↔bot brawls stay small (routes stay valid)
        float slideMax = k == Kind.Weapon ? 28f : wind || k == Kind.Comet ? 18f : RacerBody.SLIDE_MAX;
        if (remote)
        {
            // ONLINE: the victim's own screen applies it (shield, knockback, hurt); here only the picture of the hit
            NetRace.SendHit(_body, o, dir * kb, vy, sharp, slideMax, (int)k, hurt, stA, stB); NetHitsSent++;
            if (ocr != null) { ocr.Flash(); if (hurt > 0f) ocr.Hurt(Mathf.Min(hurt, 0.2f)); }
        }
        else
        {
        o.AttackHit(dir * kb, vy, sharp, slideMax, k > Kind.Jab2);   // jabs: a sharp skid, not a momentum slide
        if (TrialCrown.Active && _rp != null) TrialCrown.OnHit(_rp, o.GetComponent<RacePlayer>());   // KRIS 15:5x: a landed fist / weapon hit takes the crown
        if (hurt > 0f && ocr != null) ocr.Hurt(Mathf.Abs(o.Rb.linearVelocity.y) < 0.6f ? Mathf.Min(hurt, 0.12f) : hurt);   // grounded: short flinch → skid pose
        }
        bool big = k >= Kind.Shove;
        Fx.Star(fxAt, k == Kind.Weapon ? 2.6f : big ? 1.7f : 1.1f, SortOrder() + 1);
        if (_human || o.IsHuman)
        {
            if (_human) Hits++; else HitsTaken++;
            if (big) { if (_human) RacerBody.Bonks++; else RacerBody.Bonked++; }
            if (_human || !HitFeedback.On) Sfx.PlayPitched("bonk", big ? 0.9f : 0.5f, big ? 1f : 1.35f, 0.03f, 0.08f);
            if (k == Kind.Weapon) Sfx.PlayPitched("land", 0.8f, 1.5f, 0.03f, 0.05f);   // KRIS 10:2x: a thwack on every weapon hit
            bool fin = StepOn && _step.fin && _str != null && _str.Count > 1;
            if (k == Kind.Comet) { CameraFollow.Instance?.Shake(0.18f, 0.12f); HitStop.Do(0.08f); }
            else if (big) { CameraFollow.Instance?.Shake(k == Kind.Weapon ? 0.16f : 0.12f, k == Kind.Lunge || k == Kind.Weapon || fin ? 0.12f : 0.08f); HitStop.Do(fin ? 0.06f : 0.05f); }
            if (_human) Haptics.Buzz(1);
            else HitFeedback.Hurt(dir, big);   // #14: being hit sounds different + edge glow from the attacker's side
            if (_human && !big && HitFeedback.On) HitStop.Do(0.025f);   // #14: a jab that lands gets a tiny freeze too (confirm)
        }
        if (_log) Debug.Log($"[Atk] HIT {name} -> {o.name} {k} kb={kb:F1} vy={vy:F1}");
        return true;
    }

    /// #14: a swing that reached a racer but was eaten by grace / the human's hit cap — say so instead of passing through
    void BlockedHit(RacerBody o, Kind k, string why)
    {
        if (_log) Debug.Log($"[Atk] BLOCK {name} -> {o.name} {k} why={why}");
        if (!_human && !o.IsHuman) return;
        HitFeedback.Blocked(o.Col != null ? (Vector2)o.HB.center : (Vector2)o.transform.position, SortOrder() + 1, why);
    }

    void OnDisable() { Cancel(); DropWeapon(false); }

    // ── FX: procedural swing arc, impact star, shockwave ring (small shared pool) ──
    public class Fx : MonoBehaviour
    {
        static Sprite _arc, _star, _ring;
        SpriteRenderer _sr; float _t0, _life, _s0, _s1; Color _c; Transform _follow; Vector3 _off;

        public static Sprite RingSprite()
        {
            if (_ring != null) return _ring;
            const int N = 128; var tex = new Texture2D(N, N, TextureFormat.RGBA32, false); tex.wrapMode = TextureWrapMode.Clamp;
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(N / 2f, N / 2f)) / (N / 2f);
                float a = Mathf.Clamp01(1f - Mathf.Abs(d - 0.86f) / 0.12f);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a * a));
            }
            tex.Apply(); _ring = Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(.5f, .5f), N);
            return _ring;
        }
        static Sprite ArcSprite()
        {
            if (_arc != null) return _arc;
            const int N = 128; var tex = new Texture2D(N, N, TextureFormat.RGBA32, false); tex.wrapMode = TextureWrapMode.Clamp;
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
            {
                // crescent: a thick right-facing band of a circle, fattest at the front, tapering to the tips
                Vector2 p = new Vector2(x + 0.5f - N * 0.25f, y + 0.5f - N * 0.5f) / (N * 0.5f);
                float r = p.magnitude, ang = Mathf.Atan2(p.y, p.x) * Mathf.Rad2Deg;
                float span = Mathf.Clamp01(1f - Mathf.Abs(ang) / 75f);
                float th = 0.04f + 0.16f * span;
                float a = span <= 0f ? 0f : Mathf.Clamp01(1f - Mathf.Abs(r - 1.05f + th * 0.5f) / th);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a * Mathf.Sqrt(span)));
            }
            tex.Apply(); _arc = Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.25f, .5f), N);
            return _arc;
        }
        static Sprite StarSprite()
        {
            if (_star != null) return _star;
            const int N = 96; var tex = new Texture2D(N, N, TextureFormat.RGBA32, false); tex.wrapMode = TextureWrapMode.Clamp;
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
            {
                Vector2 p = new Vector2(x + 0.5f - N / 2f, y + 0.5f - N / 2f) / (N / 2f);
                float ang = Mathf.Atan2(p.y, p.x), r = p.magnitude;
                float spike = Mathf.Pow(Mathf.Abs(Mathf.Cos(ang * 4f)), 6f);     // 8 spikes
                float edge = 0.32f + 0.62f * spike;
                float a = Mathf.Clamp01((edge - r) / 0.06f);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
            tex.Apply(); _star = Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(.5f, .5f), N);
            return _star;
        }

        static Fx Make(Sprite s, Vector3 at, float life, float s0, float s1, Color c, int order, int layer)
        {
            var go = new GameObject("AtkFx"); var f = go.AddComponent<Fx>();
            f._sr = go.AddComponent<SpriteRenderer>(); f._sr.sprite = s; f._sr.sortingOrder = order; f._sr.sortingLayerID = layer;
            go.transform.position = at; f._t0 = Time.time; f._life = life; f._s0 = s0; f._s1 = s1; f._c = c; f._sr.color = c;
            go.transform.localScale = new Vector3(s0, s0, 1f);
            return f;
        }
        static int Layer(RacerAttack a) { var b = a._cr != null ? a._cr.BodyRenderer : null; return b != null ? b.sortingLayerID : 0; }
        static int _layer0;

        public static void Arc(RacerAttack a, float size, Color c, float life = 0.16f)
        {
            if (Opts.ReduceMotion || (!a._human && !OnCamera(a.transform.position))) return;
            var f = Make(ArcSprite(), a.transform.position, life, size * 0.85f, size * 1.1f, c, a.SortOrder() + 1, Layer(a));
            _layer0 = Layer(a);
            f._follow = a.transform; f._off = new Vector3(a._dir * 0.25f, 0.05f, 0f);
            f._sx = a._dir < 0 ? -1f : 1f;
        }
        /// KRIS 10:2x fan: a wind wave — a crescent that flies forward `reach` u and widens (cone), plus speed streaks
        public static void Wave(RacerAttack a, float reach, Color c)
        {
            if (Opts.ReduceMotion || (!a._human && !OnCamera(a.transform.position))) return;
            int d = a._dir < 0 ? -1 : 1; Vector3 p0 = a.transform.position + new Vector3(d * 0.4f, 0.05f, 0f);
            for (int i = 0; i < 2; i++)
            {
                float life = 0.30f + i * 0.06f;
                var f = Make(ArcSprite(), p0, life, 1.3f, 3.6f - i * 0.5f, new Color(c.r, c.g, c.b, c.a * (i == 0 ? 1f : 0.55f)), a.SortOrder() + 1, Layer(a));
                f._sx = d; f._v = new Vector3(d * (reach - 0.8f) / life, 0f, 0f); f._squash = 1f; f._xs = 0.45f;
            }
            for (int i = 0; i < 4; i++)
            {
                var f = Make(PowerUp.GlowSprite(), p0 + new Vector3(0f, (i - 1.5f) * 0.45f, 0f), 0.28f, 0.9f, 0.5f, new Color(1f, 1f, 1f, 0.8f), a.SortOrder() + 1, Layer(a));
                f._v = new Vector3(d * (reach + 0.5f) / 0.28f, (i - 1.5f) * 1.2f, 0f); f._squash = 0.12f; f._xs = 1.6f;
            }
        }
        public static void Star(Vector2 at, float size, int order)
        {
            if (!OnCamera(at)) return;
            Make(StarSprite(), at, 0.15f, size * 0.6f, size * 1.1f, new Color(1f, 1f, 0.92f, 1f), order, _layer0);
        }
        public static void Ring(Vector2 at, float r, int order, Color c, float life = 0.28f)
        {
            if (Opts.ReduceMotion || !OnCamera(at)) return;
            var f = Make(RingSprite(), at, life, 0.4f, r * 2f, c, order, _layer0);
            f._squash = 0.35f;
        }
        float _squash = 1f, _sx = 1f, _xs = 1f; Vector3 _v;
        void Update()
        {
            float u = (Time.time - _t0) / _life;
            if (u >= 1f) { Destroy(gameObject); return; }
            float s = Mathf.Lerp(_s0, _s1, 1f - (1f - u) * (1f - u));
            transform.localScale = new Vector3(s * _sx * _xs, s * _squash, 1f);
            if (_follow != null) transform.position = _follow.position + _off;
            else if (_v != Vector3.zero) transform.position += _v * Time.deltaTime;
            var c = _c; c.a *= 1f - u * u; _sr.color = c;
        }
    }
}
