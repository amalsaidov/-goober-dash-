using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerController : MonoBehaviour
{
    [Header("Movement")]
    public float moveSpeed = 8f;
    const float AIR_CARRY = 1.12f;
    bool _walkedOff, _cutPending; float _jumpT = -9f;
    // temporary speed bonuses (speed pad / boost orb). Kept separate so they can't stack into a permanent overwrite.
    [System.NonSerialized] public float padBonus, orbBonus, skillBonus;   // skillBonus: #14 YUKI tailwind
    public float CurrentSpeed => Mathf.Min(moveSpeed + padBonus + orbBonus + skillBonus, 13.5f);
    RacerBody _body;
    public float jumpForce = 16f;   // KRIS 19:0x P2: a bit higher (15 → 16: peak ≈2.97 → 3.4 u); bots + NavGraph.JumpV match

    [Header("Dash")]
    public float dashForce = 26f;        // dash v3 (Kris 19:15): PEAK slide speed of the velocity curve
    public float dashDuration = 0.47f;
    /// plan #14 REN «Second Wind»: the next dash started before this time is ×1.2 longer (peak ×1.05)
    [System.NonSerialized] public float SkillDashUntil = -9f; float _durMul = 1f, _peakMul = 1f;   // ramp 0.06 s up to the peak, then ease-out back to run speed (≈6 u in all)
    public float dashCooldown = 0.55f;   // KRIS 12-27 11:4x: ground-only refill time of the ONE dash charge
    const float DASH_RAMP = 0.06f; const int DASH_CHARGES = 1;   // KRIS 12-27 11:4x «убери двойной даш»: one dash per airtime, no chaining
    float _charges = DASH_CHARGES, _dashElapsed, _dashV0, _curDashV;
    // A6c (Kris 19:28): HOLD dash = one BIG accelerated slide that spends both charges; jumping out of it = higher, farther arc
    const float HOLD_T = 0.14f, HOLD_T_TOUCH = 0.24f, BIG_PEAK = 28f, BIG_ACC = 0.2f, BIG_CRUISE = 0.08f, BIG_EASE = 0.3f, BIG_VY_MAX = 1.25f, BIG_TAU = 0.12f;   // KRIS 22:18 halved with the super jump
    bool _bigDash, _dashHeldSinceStart; float _bigT, _bigV0, _holdT = HOLD_T;
    public bool IsBigDash => isDashing && _bigDash;
    /// 0..1 charge (HUD pip on the dash button)
    public float DashCharges => _charges;
    // Dash + jump = rounded diagonal arc: launch height scales with the CURRENT slide speed (full speed ≈ 2.2× a normal jump)
    // P0 (Kris 21:51) dash-jump keeps its INERTIA: the slide velocity is carried into the air and decays exponentially (tau)
    // toward the player's air speed, so the path bends into an arc instead of a straight diagonal.
    // P5 balance: top multiplier 1.47 -> 1.42 (peak ≈6.5 u = 2.1x a plain jump; 7 u steps are no longer skipped)
    // KRIS 22:18 («летит слишком далеко, могу читерить»): the EXTRA distance a dash-jump gains over a plain jump is cut in
    // half — vy 1.12–1.42 → 1.06–1.24, carry tau 0.22 → 0.10, apex hang 0.22/0.38 → 0.12/0.20 s. Flat ground, run 8:
    // plain 7.5 u; super at the slide peak 15.7 → 11.7 u, mid-slide 14.4 → 11.0 u (sim + ?dashlog=1 measurement).
    const float COMBO_WINDOW = 0.12f, SUPER_VY_MIN = 1.06f, SUPER_VY_MAX = 1.24f, SUPER_TAU = 0.10f, CARRY_MAX_T = 1.2f;
    float _carryTau = SUPER_TAU;
    const float HANG_VY = 3.2f, HANG_G = 0.3f, HANG_T = 0.12f, HANG_T_HELD = 0.20f;
    bool _comboUsed, _superAir, _jumpHeldNow, _hangStarted; float _dashEndTimer, _dashDir = 1f, _facing = 1f, _superT, _superVx, _hangT;
    public bool IsSuperJumping => _superAir;
    static bool _dashLog;
    /// 1 = at least one charge ready (HUD dimming)
    public float DashReady01 => Mathf.Clamp01(_charges);

    [Header("Ground Check")]
    public Transform groundCheck;
    public float groundCheckRadius = 0.2f;
    public LayerMask groundLayer;

    [Header("Wall")]
    public float wallSlideSpeed = 2.5f;   // max fall speed while sliding on wall
    public float wallJumpX     = 7.5f;    // horizontal kick on wall jump (15:5x: 10 → 6.5; 19:0x P3: 7.5 + kick vy ×1.12 = higher, longer kicks)
    public float wallCheckDist = 0.55f;   // raycast length for wall detection

    [Header("Feel")]
    public float coyoteTime    = 0.15f;
    public float jumpBufferTime = 0.12f;

    [HideInInspector] public bool canControl = false;
    [HideInInspector] public bool isBoosted  = false;

    // Hard physics limits — nothing may exceed these
    private const float MAX_H_SPEED = 24f;
    private const float MAX_FALL    = -26f;
    private const float MAX_RISE    = 22f;

    private Rigidbody2D rb;
    private Collider2D _col;   // plan #35: climb-rope overlap
    private ClimbRope _ropeLast; private float _ropeSeenT = -9f;
    private SpriteRenderer sr;
    private Color _assignedColor = Color.white;  // color set by SceneSetup, theme-aware base
    private bool isGrounded, wasGrounded;
    public  bool IsGrounded => isGrounded;
    float _footW;
    public  bool IsDashing => isDashing;
    /// seconds left in a normal dash (99 = none / a held big dash) — CharacterRunner starts the BRAKE pose 0.15 s early
    public float DashLeft => isDashing && !_bigDash ? dashDuration * _durMul - _dashElapsed : 99f;          // read by CharacterRunner (pose sprites)
    public  bool IsWallSliding => isWallSliding;
    public  int  WallDir => wallDir;
    private float moveInput;
    public float MoveX => moveInput;   // c53 FlowField: jump with / against the flow
    private float coyoteTimer, jumpBufferTimer;
    private Vector3 originalScale;
    private bool isDashing;
    private Vector3 spawnPoint;
    /// KRIS 12-27 01:06 (D): single jump only — no double jump (1 = one ground/coyote jump; 2 would bring the air jump back)
    public const int MAX_JUMPS = 1;
    private int jumpsRemaining = MAX_JUMPS;

    // Wall
    private bool isWallLeft, isWallRight;
    private bool isWallSliding;
    private int  wallDir;               // -1 = left wall, +1 = right wall
    private float wallJumpLockTimer;    // briefly blocks horizontal input after wall jump
    private float _wallTouchT, _kickVx; private int _touchDir;

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        sr = GetComponent<SpriteRenderer>();
        originalScale = transform.localScale;
        spawnPoint = transform.position;
        _assignedColor = sr.color;
        _dashLog = (Application.absoluteURL ?? "").Contains("dashlog=1");
        _oldKick = (Application.absoluteURL ?? "").Contains("oldkick=1");
        _coyOld = (Application.absoluteURL ?? "").Contains("coyfix=0");
    }

    // Returns the base color adjusted for the current world theme (B&W vs Standard)
    Color BaseColor()
    {
        if (WorldThemeManager.Instance != null)
            return WorldThemeManager.Instance.GetThemedColor(_assignedColor);
        return _assignedColor;
    }

    /// task 49: the human holds still (hidden, under the death poof) for a beat after a respawn
    [System.NonSerialized] public float freezeUntil;

    void Update()
    {
        if (!canControl) return;
        if (PauseManager.Instance != null && PauseManager.Instance.IsPaused) return;   // no input while paused
        if (Time.time < freezeUntil) { moveInput = 0f; jumpBufferTimer = 0f; if (rb != null) rb.linearVelocity = new Vector2(0f, Mathf.Min(0f, rb.linearVelocity.y)); return; }

        // M22 (Kris 13:26): on the start pod during 3-2-1 the feet are fixed — left / right only turns, no walk / jump / dash
        if (RaceManager.FeetLocked)
        {
            float fm = ReadMoveX();
            if (fm != 0f) { _facing = fm; sr.flipX = fm < 0f; }
            moveInput = 0f; isDashing = false;
            if (rb != null) rb.linearVelocity = new Vector2(0f, Mathf.Min(0f, rb.linearVelocity.y));
            return;
        }
        var keyboard = Keyboard.current; // null on iPad — touch fills in below

        // ── Dash ────────────────────────────────────────────────────────────
        // KRIS 12-27 11:4x: the charge refills ONLY on the ground (below, after the ground check) — never in the air
        bool dashPressed = (keyboard != null && keyboard.leftShiftKey.wasPressedThisFrame)
                        || TouchInput.dashDown;
        _jumpHeldNow = (keyboard != null && keyboard.spaceKey.isPressed) || TouchInput.jumpHeld;
        // one charge, no chain: a tap during the slide does nothing; in the air you get the dash you took off with
        if (dashPressed && _charges >= 1f && !isDashing)
            StartDash();
        // M15a (Kris 05:04): HOLD no longer converts into a big dash — holding = one normal dash; only a second TAP
        // gives the second dash (chained above). StartBigDash() kept but unused.
        _dashHeldSinceStart = false;

        // review-2: ground/landing/coyote update BEFORE the dash block — while dashing it used to return first, so a
        // landing mid-dash kept the air state (jumpsRemaining 0) and the jump pressed then was eaten.
        // ── Ground ───────────────────────────────────────────────────────────
        wasGrounded = isGrounded;
        // feet box as wide as the body — standing on a ledge corner still counts as grounded
        if (_footW <= 0f) { var c2 = GetComponent<Collider2D>(); _footW = c2 != null ? c2.bounds.size.x * 0.9f : groundCheckRadius * 2f; }
        isGrounded = Physics2D.OverlapBox(groundCheck.position, new Vector2(_footW, groundCheckRadius * 1.2f), 0f, groundLayer);
        // KRIS 18:4x heads variant A: a crowd's heads are a floor for the human (run across, jump from them)
        _headOn = null;
        if (!isGrounded && RacerBody.Heads == 'a' && rb.linearVelocity.y <= 0.5f)
        {
            if (_body == null) _body = GetComponent<RacerBody>();
            if (_body != null) { _headOn = _body.HeadUnder(); isGrounded = _headOn != null; }
        }

        // TASKS40 #11: the feet box still overlaps the floor for a few frames after a throw-up (or while rising through a
        // one-way plank) — rising faster than 4 u/s is not standing, so it does not refill the coyote / ground jump
        if (isGrounded && (rb.linearVelocity.y <= 4f || _coyOld))
            coyoteTimer = coyoteTime;
        else
            coyoteTimer -= Time.deltaTime;

        // Reset jumps ONLY on landing (wasGrounded false→true).
        // Resetting every frame while isGrounded caused 3+ jumps: the
        // OverlapCircle still touches ground for 1-2 frames after launch,
        // so a fast second press re-granted a jump before the player left.
        // walked off a ledge (no jump): once coyote time is over you only keep the air jump (review: 2 air jumps)
        if (wasGrounded && !isGrounded && rb.linearVelocity.y <= 0.5f) _walkedOff = true;
        // TASKS40 #11: coyote time is for WALKING off a ledge. Thrown up off the ground (a knock, a shove, a launcher) is not
        // a walk-off: a press in the next 0.15 s gave a full free jump on top of the throw (vy 9 → 16 = an air jump)
        if (wasGrounded && !isGrounded && rb.linearVelocity.y > 4f && !_coyOld) coyoteTimer = 0f;
        if (_walkedOff && !isGrounded && coyoteTimer <= 0f) { if (jumpsRemaining > MAX_JUMPS - 1) jumpsRemaining = MAX_JUMPS - 1; _walkedOff = false; }
        // (D) however you left the ground (walk-off, spring, pad, knock), once coyote time is over there is no jump left in the air
        if (MAX_JUMPS == 1 && !isGrounded && coyoteTimer <= 0f && jumpsRemaining > 0) jumpsRemaining = 0;
        if (!wasGrounded && isGrounded)
        { jumpsRemaining = MAX_JUMPS; _superAir = false; _hangT = 0f; _walkedOff = false; _wallBoostUsed = false; if (_dashLog && _djPending) Debug.Log("[DashLog] buffered press → ground jump"); if (rb.linearVelocity.y < -6f || _lastAirVy < -6f) Sfx.Play("land", 0.6f); }
        if (!isGrounded) _lastAirVy = rb.linearVelocity.y;
        // dash charge: back to full on landing; on the ground it refills over dashCooldown once the slide is over
        if (isGrounded && !isDashing && _charges < DASH_CHARGES)
            _charges = !wasGrounded ? DASH_CHARGES : Mathf.Min(DASH_CHARGES, _charges + Time.deltaTime / Mathf.Max(0.1f, dashCooldown));

        _dashEndTimer -= Time.deltaTime;
        if (isDashing)
        {

            // audit 2026-12-22: a jump pressed during the dash was swallowed (one-frame input + early return).
            // A6: jump during the dash = SUPER JUMP (once per dash); without a combo left it cancels into a plain jump.
            bool jp = (keyboard != null && keyboard.spaceKey.wasPressedThisFrame) || TouchInput.jumpDown;
            // review-11 nit 1: dash into a wall in the air + jump = WALL KICK (not a super jump pushed into the wall):
            // end the dash and fall through to the normal wall-kick path below.
            if (jp && !isGrounded && TouchingWall()) { EndDash(); _dashEndTimer = 0f; }
            // dashed into a wall on the ground: plain jump up the wall (then kick off it), no super launch into the wall
            else if (jp && isGrounded && TouchingWall(_dashDir)) { EndDash(); _dashEndTimer = 0f; _comboUsed = true; _groundBoost = true; }
            else if (jp && !_comboUsed && jumpsRemaining > 0) { SuperJump(); return; }
            if (jp && (jumpsRemaining > 0 || coyoteTimer > 0)) { isDashing = false; _superVx = rb.linearVelocity.x; _superT = CARRY_MAX_T; _carryTau = SUPER_TAU; _kickCarry = _kickArm = false; }
            else if (isDashing) { if (jp) jumpBufferTimer = jumpBufferTime * Opts.JumpBufMul;   // can't fire now → runs on the first frame after the dash
                                  if (_bigDash ? _bigT >= BIG_ACC + BIG_CRUISE + BIG_EASE : _dashElapsed >= dashDuration * _durMul) EndDash(); return; }
        }

        // ── Move ─────────────────────────────────────────────────────────────
        moveInput = ReadMoveX();

        // Lock horizontal control briefly after wall jump (so the player launches away)
        wallJumpLockTimer -= Time.deltaTime;
        if (wallJumpLockTimer > 0) moveInput = 0f;

        if (moveInput != 0f) _facing = moveInput;
        if (moveInput > 0) sr.flipX = false;
        else if (moveInput < 0) sr.flipX = true;

        // ── Wall detection ───────────────────────────────────────────────────
        // Cast from the SIDE EDGES of the player (not center) so the ray never
        // starts inside the wall. Two rays per side (upper/lower body) for
        // reliable detection on uneven surfaces.
        if (!isGrounded)
        {
            const float hw   = 0.42f;  // half-width of player collider
            const float cd   = 0.18f;  // short cast — we just need to confirm contact
            Vector2 top      = (Vector2)transform.position + Vector2.up * 0.25f;
            Vector2 bot      = (Vector2)transform.position - Vector2.up * 0.25f;
            // KRIS 12-28 14:1x: only a REAL wall counts (face >= 1.2 u, not a one-way plank / thin slab) — the end of a
            // bamboo plank used to trigger a wall slide / kick and throw the player off the ladder
            _wallTopR = WallRay(top + Vector2.right * hw, Vector2.right, cd);
            _wallTopL = WallRay(top - Vector2.right * hw, Vector2.left,  cd);
            isWallRight = _wallTopR || WallRay(bot + Vector2.right * hw, Vector2.right, cd);
            isWallLeft  = _wallTopL || WallRay(bot - Vector2.right * hw, Vector2.left,  cd);
        }
        else
        {
            isWallRight = false;
            isWallLeft  = false;
        }

        // Sliding: touching wall + pressing into it + falling (any speed)
        isWallSliding = false;
        // KRIS 19:0x P6: stick ONLY while falling and holding into a real wall — the upper ray must hit too, so clipping
        // a ledge corner with the legs no longer glues you under the lip (you fall past / land instead)
        if (isWallRight && _wallTopR && moveInput > 0 && rb.linearVelocity.y < 0f) { isWallSliding = true; wallDir =  1; }
        if (isWallLeft  && _wallTopL && moveInput < 0 && rb.linearVelocity.y < 0f) { isWallSliding = true; wallDir = -1; }
        if (_dashLog && isWallSliding && !_wasSlideLog) Debug.Log($"[DashLog] WALLSLIDE at x={rb.position.x:F2} y={rb.position.y:F2} wall={(wallDir > 0 ? "right" : "left")}");
        _wasSlideLog = isWallSliding;

        // ── Jump input (keyboard or touch) ───────────────────────────────────
        bool jumpPressed  = (keyboard != null && keyboard.spaceKey.wasPressedThisFrame) || TouchInput.jumpDown;
        bool jumpReleased = (keyboard != null && keyboard.spaceKey.wasReleasedThisFrame) || TouchInput.jumpUp;
        // CV2 wing gate: in flight every jump press is a flap (no jump count, no wall kicks)
        if (WingGate.IsFlying(rb)) { if (jumpPressed) WingGate.Flap(rb); jumpBufferTimer = 0f; _djPending = false; UpdateVisuals(); return; }
        // CV2 gravity flip: on the ceiling a jump pushes «down», away from it (GravFlip counts the jumps)
        if (GravFlip.IsFlipped(rb)) { if (jumpPressed) GravFlip.Jump(rb); jumpBufferTimer = 0f; _djPending = false; UpdateVisuals(); return; }

        // ── Jump buffer ──────────────────────────────────────────────────────
        if (jumpPressed) jumpBufferTimer = jumpBufferTime * Opts.JumpBufMul;
        else jumpBufferTimer -= Time.deltaTime;

        // ── Wall jump ────────────────────────────────────────────────────────
        // Kris 2026-12-18: touching a wall in the air (no need to hold into it) + jump = kick off to the
        // OPPOSITE side and up — so wells/chimneys are climbed by tapping jump wall to wall.
        if (isWallRight || isWallLeft) { _wallTouchT = 0.12f; _touchDir = isWallRight ? 1 : -1; }
        else _wallTouchT -= Time.deltaTime;
        // task 44 (G4b): a press up to the buffer time BEFORE touching the wall also kicks — only in a climb (right after
        // a kick) or when falling while holding into the wall, so a double jump meant to clear a ledge is never turned around
        bool kickCtx = Time.time - _lastKickT < 0.8f || (rb.linearVelocity.y < 0f && ((isWallRight && moveInput > 0f) || (isWallLeft && moveInput < 0f)));
        bool climbCtx = Time.time - _lastKickT < 0.8f || (rb.linearVelocity.y < 0f && moveInput * rb.linearVelocity.x > 0f);
        bool wallKick = !isGrounded && (isWallSliding || _wallTouchT > 0f)
                     && (jumpPressed || (jumpBufferTimer > 0f && (isWallRight || isWallLeft) && kickCtx));
        // KRIS 19:2x plan #35: inside a CLIMB ROPE every jump press is a jump (the rope refills it) → climb by tapping
        // (a press just before touching the rope, or up to 0.12 s after slipping out of it, still counts)
        ClimbRope rope = null;
        if (!isGrounded && ClimbRope.All.Count > 0)
        {
            if (_col == null) _col = GetComponent<Collider2D>();
            var r = _col != null ? ClimbRope.At(_col.bounds) : null;
            if (r != null) { _ropeLast = r; _ropeSeenT = Time.time; }
            if (_ropeLast != null && Time.time - _ropeSeenT < ClimbRope.COYOTE && jumpBufferTimer > 0f) rope = _ropeLast;
        }
        if (rope != null)
        {
            rb.linearVelocity = new Vector2(rb.linearVelocity.x, jumpForce * ClimbRope.JUMP_K);
            jumpBufferTimer = 0f; coyoteTimer = 0f; _djPending = false; jumpsRemaining = 0;
            _walkedOff = false; _jumpT = Time.time; _cutPending = false; isWallSliding = false; _wallTouchT = 0f;
            rope.Wiggle(moveInput != 0f ? Mathf.Sign(moveInput) : 1f);
            Sfx.Play("jump", 0.35f); MatchLog.Jump(); Achievements.Bump("jump");
            if (_dashLog) Debug.Log($"[DashLog] ROPE JUMP at x={rb.position.x:F2} y={rb.position.y:F2}");
        }
        else if (wallKick)
        {
            int wd = isWallSliding ? wallDir : _touchDir;
            // Kick away from wall + upward; the kick is held for a moment so input/FixedUpdate don't cancel it
            _kickVx            = -wd * (_oldKick ? 10f : wallJumpX); _superT = 0f; _kickCarry = false; _kickArm = !_oldKick;
            // KRIS 19:0x P4: dash + jump together on a wall = WALL BOOST straight up the wall (uses the airtime's dash)
            bool boost = !_oldKick && Time.time - _dashT0 < WALL_BOOST_WIN && !_wallBoostUsed;
            if (boost) { _kickVx = -wd * 2.5f; _wallBoostUsed = true; WallBoostFx(); }
            rb.linearVelocity  = new Vector2(_kickVx, _oldKick ? 15f : boost ? jumpForce * WALL_BOOST_VY : jumpForce * KICK_VY);
            // KRIS 12-27 15:5x: lock 0.22 → 0.10 s, then the kick decays instead of snapping: holding back INTO the wall
            // returns you to it fast (climb one wall by repeated kicks), no input = the kick drifts on (chimneys by
            // tapping still reach the opposite wall), holding away = normal air speed takes over
            wallJumpLockTimer  = _oldKick ? 0.22f : KICK_LOCK;
            _wallTouchT        = 0f;
            jumpsRemaining     = MAX_JUMPS - 1;   // (D) a wall kick IS the jump: no extra air jump after it
            _walkedOff = false; _jumpT = Time.time; _cutPending = false;
            jumpBufferTimer    = 0f; _djPending = false; _lastKickT = Time.time;
            isWallSliding      = false;
            StartCoroutine(WallJumpFlash()); Sfx.Play("jump", 0.45f); MatchLog.Jump(); Achievements.Bump("jump"); Achievements.Bump("wall");
            if (_dashLog) Debug.Log($"[DashLog] WALLKICK{(boost ? " BOOST" : "")} at x={rb.position.x:F2} y={rb.position.y:F2} vx={_kickVx:F1} vy={rb.linearVelocity.y:F1} wall={(wd > 0 ? "right" : "left")}");
        }
        // ── A6 super jump just after a dash ended (≤ 0.12 s) ─────────────────
        else if (jumpPressed && _dashEndTimer > 0f && !_comboUsed && jumpsRemaining > 0)
        {
            SuperJump();
        }
        // ── Normal / coyote jump ─────────────────────────────────────────────
        else if (jumpBufferTimer > 0 && coyoteTimer > 0 && jumpsRemaining > 0)
        {
            // KRIS 19:0x P4: dash into a wall + jump = boosted jump up that wall (the dash is spent; one per airtime)
            bool gb = _groundBoost && !_wallBoostUsed; _groundBoost = false;
            if (gb) { _wallBoostUsed = true; WallBoostFx(); if (_dashLog) Debug.Log($"[DashLog] GROUND WALL BOOST at x={rb.position.x:F2}"); }
            rb.linearVelocity = new Vector2(rb.linearVelocity.x, gb ? jumpForce * WALL_BOOST_VY : jumpForce);
            jumpBufferTimer   = 0;
            coyoteTimer       = 0; _djPending = false;
            jumpsRemaining--; Sfx.Play("jump", 0.45f); MatchLog.Jump(); Achievements.Bump("jump");
            _walkedOff = false; _jumpT = Time.time; _cutPending = false;
        }
        // ── Double jump (in air) ─────────────────────────────────────────────
        // task 44 (G4a): a press just before landing (or just before a wall in a climb) is held as a buffered ground
        // jump / wall kick instead of being spent as a low double jump; if that contact never comes, the double jump
        // still fires when the buffer runs out (≤ 0.12 s late)
        // (D) MAX_JUMPS = 1: no air jump at all — a press in the air just stays in the jump buffer (→ jump on landing / kick)
        else if (MAX_JUMPS > 1 && ((jumpPressed && (LandingSoon() || KickSoon(climbCtx))) || (_djPending && jumpBufferTimer > 0f && !isGrounded)))
        {
            _djPending = true;
        }
        else if (MAX_JUMPS > 1 && (jumpPressed || _djPending) && jumpsRemaining > 0 && !isGrounded && !isWallSliding)
        {
            if (_dashLog && _djPending) Debug.Log("[DashLog] late djump (held press, no contact came)");
            _djPending = false; jumpBufferTimer = 0f;
            rb.linearVelocity = new Vector2(rb.linearVelocity.x, jumpForce * 0.9f);
            jumpsRemaining--;
            StartCoroutine(DoubleJumpFlash()); Sfx.Play("djump", 0.5f); MatchLog.Jump(); Achievements.Bump("jump"); Achievements.Bump("djump");
            _jumpT = Time.time; _cutPending = false; _superAir = false;
        }

        if (_djPending && jumpBufferTimer <= 0f) _djPending = false;   // a held press never outlives its buffer
        _groundBoost = false;

        // Short hop on release (not right after a wall kick — the kick is a full jump)
        // Review: a phone tap is ~0.05 s → the old instant ×0.5 cut gave 57% of the jump. Now a release only
        // takes effect after 0.15 s of rise, and is softer (×0.65): taps still hop lower, holds go full height.
        // (the super jump is a committed launch: no short-hop cut)
        if (jumpReleased && rb.linearVelocity.y > 0 && !isWallSliding && wallJumpLockTimer <= 0f && !_superAir) _cutPending = true;
        if (_cutPending && Time.time - _jumpT >= 0.15f)
        {
            _cutPending = false;
            if (rb.linearVelocity.y > 0 && !isWallSliding && wallJumpLockTimer <= 0f)
                { rb.linearVelocity = new Vector2(rb.linearVelocity.x, rb.linearVelocity.y * 0.65f); Achievements.Bump("hop"); }   // (D) short hop = hub tutorial step 2
        }

        UpdateVisuals();

        // ?dashlog=1 review aid: jump apex above the floor it left from (logged on landing)
        if (_dashLog)
        {
            if (!wasGrounded && isGrounded) Debug.Log($"[DashLog] land peak={_peakY - _takeoffY:F2} super={_lastWasSuper} x={transform.position.x:F2} dx={transform.position.x - _takeoffX:F2}");
            if (isGrounded && Time.time - _jumpT > 0.12f) { _takeoffY = transform.position.y; _takeoffX = transform.position.x; _peakY = _takeoffY; }
            else _peakY = Mathf.Max(_peakY, transform.position.y);
            if (!isGrounded) _lastWasSuper = _superAir;
        }
        if (transform.position.y < -12f) { if (TryGetComponent<RacePlayer>(out var why)) why.Why = "fell below y-12"; Respawn(); }
    }
    float _peakY, _takeoffY, _takeoffX; bool _lastWasSuper;

    // task 44: held-press state + contact prediction for the jump buffer
    bool _djPending; float _lastKickT = -9f;
    const float KICK_VY = 1.12f, WALL_BOOST_VY = 1.25f, WALL_BOOST_WIN = 0.15f;   // KRIS 19:0x P3/P4
    bool _wallBoostUsed; bool _wallTopR, _wallTopL, _wasSlideLog;
    void WallBoostFx()
    {
        var feet = groundCheck != null ? groundCheck.position : transform.position;
        JoinPuff.Burst(feet, sr.sortingOrder + 1, 0f);
        Sfx.PlayPitched("dash", 0.85f, 1.6f, 0f, 0.03f); Achievements.Bump("super");
    }
    const float KICK_LOCK = 0.10f, KICK_TAU_BACK = 0.06f, KICK_TAU_FREE = 0.30f, KICK_CARRY_T = 0.6f;
    bool _kickCarry, _kickArm;
    static bool _coyOld;    // review aid ?coyfix=0: the pre-#11 coyote (also after being thrown up)
    static bool _oldKick;   // review aid: the pre-15:5x kick (10 u/s, 0.22 s lock, snap)
    float BufWindow => jumpBufferTime * Opts.JumpBufMul;
    bool LandingSoon()
    {
        float vy = rb.linearVelocity.y;
        if (vy >= 0f || groundCheck == null || jumpsRemaining <= 0) return false;
        float dist = -vy * BufWindow;
        return Physics2D.BoxCast(groundCheck.position, new Vector2(_footW, groundCheckRadius * 1.2f), 0f, Vector2.down, dist, groundLayer).collider != null;
    }
    bool KickSoon(bool ctx)
    {
        float vx = rb.linearVelocity.x;
        if (!ctx || Mathf.Abs(vx) < 0.5f || isWallRight || isWallLeft) return false;
        const float hw = 0.42f; float dir = Mathf.Sign(vx), dist = 0.18f + Mathf.Abs(vx) * BufWindow;
        Vector2 o = (Vector2)transform.position + Vector2.right * dir * hw;
        return WallRay(o + Vector2.up * 0.25f, Vector2.right * dir, dist)
            || WallRay(o - Vector2.up * 0.25f, Vector2.right * dir, dist);
    }

    float _lastAirVy, _padK = 1f;
    float _slideVx; bool _onIce, _iceAir; float _iceT;
    static int _iceOld = -1, _iceLog = -1, _iceAll = -1;
    static bool IceEverywhere { get { if (_iceAll < 0) _iceAll = (Application.absoluteURL ?? "").Contains("icezone=1") ? 1 : 0; return _iceAll == 1; } }
    /// ?iceair=old = the previous behaviour (the ice slide kept steering the hero in the air)
    static bool IceAirOld { get { if (_iceOld < 0) _iceOld = (Application.absoluteURL ?? "").Contains("iceair=old") ? 1 : 0; return _iceOld == 1; } }
    static bool IceLog { get { if (_iceLog < 0) _iceLog = (Application.absoluteURL ?? "").Contains("icelog=1") ? 1 : 0; return _iceLog == 1; } }
    // ?icelog=1 measurement: in the air, every change of the held direction → how long until the speed answers
    // ([IceAir] from=ice|ground turn|stop ms=…), plus the take-off line
    float _ipIn, _ipT0, _ipV0; bool _ipOn, _ipIce, _ipAir, _iceTake;
    void IceProbe(float ivx)
    {
        if (isGrounded) { _ipAir = false; _ipOn = false; _ipIn = moveInput; return; }
        float vx = rb.linearVelocity.x;
        if (!_ipAir) { _ipAir = true; _ipIce = _iceTake; _ipIn = moveInput; Debug.Log($"[IceAir] takeoff from={(_ipIce ? "ice" : "ground")} vx={vx:F1} in={moveInput:F0} x={transform.position.x:F1}"); }
        if (Mathf.Abs(moveInput - _ipIn) > 0.5f) { _ipIn = moveInput; _ipT0 = Time.time; _ipV0 = vx; _ipOn = true; }
        if (!_ipOn) return;
        bool done = Mathf.Abs(_ipIn) > 0.1f ? vx * _ipIn > 0f && Mathf.Abs(vx) >= 0.9f * moveSpeed : Mathf.Abs(vx) < 0.5f;
        if (done || Time.time - _ipT0 > 1.5f)
        {
            _ipOn = false;
            Debug.Log($"[IceAir] from={(_ipIce ? "ice" : "ground")} {(Mathf.Abs(_ipIn) > 0.1f ? "turn" : "stop")} ms={(done ? (Time.time - _ipT0) * 1000f : -1f):F0} v0={_ipV0:F1} v={vx:F1}");
        }
    }
    bool OnIce()
    {
        _iceT -= Time.fixedDeltaTime;
        if (_iceT <= 0f)
        {
            _iceT = 0.2f; _onIce = false;
            if (IceEverywhere) { _onIce = true; return true; }   // review aid ?icezone=1: every floor is ice (Polygon measurements)
            var zones = RuntimeLevelBuilder.CurrentZones;
            if (zones != null)
            {
                var z = ZoneDressing.ZoneAt(zones, transform.position.x, transform.position.y - 0.6f, 0f);
                _onIce = z != null && z.theme == "ice";
            }
        }
        return _onIce;
    }

    void FixedUpdate()
    {
        // plan #35: falling inside a climb rope = slow slide down it (grip)
        if (!isGrounded && ClimbRope.All.Count > 0 && rb.linearVelocity.y < ClimbRope.SLIDE_VY)
        {
            if (_col == null) _col = GetComponent<Collider2D>();
            if (_col != null && ClimbRope.At(_col.bounds) != null) rb.linearVelocity = new Vector2(rb.linearVelocity.x, ClimbRope.SLIDE_VY);
        }
        // dash v3: velocity CURVE — smooth ramp up to the peak, then ease-out ((1-u)^2, zero slope at the end) to run speed
        if (isDashing && canControl)
        {
            _dashElapsed += Time.fixedDeltaTime;
            float run = Mathf.Max(CurrentSpeed, 0f);
            float v;
            if (_bigDash)
            {
                // big dash: keep accelerating to a higher peak, cruise, then the same zero-slope ease-out to run speed
                _bigT += Time.fixedDeltaTime;
                if (_bigT < BIG_ACC) { float k = _bigT / BIG_ACC; v = Mathf.Lerp(_bigV0, BIG_PEAK, k * k * (3f - 2f * k)); }
                else if (_bigT < BIG_ACC + BIG_CRUISE) v = BIG_PEAK;
                else { float u = Mathf.Clamp01((_bigT - BIG_ACC - BIG_CRUISE) / BIG_EASE); v = run + (BIG_PEAK - run) * (1f - u) * (1f - u); }
            }
            else if (_dashElapsed < DASH_RAMP) { float k = _dashElapsed / DASH_RAMP; v = Mathf.Lerp(_dashV0, dashForce * _peakMul, k * k * (3f - 2f * k)); }
            else { float u = Mathf.Clamp01((_dashElapsed - DASH_RAMP) / Mathf.Max(0.05f, dashDuration * _durMul - DASH_RAMP)); float vEnd = Mathf.Max(run, _dashEndV); v = vEnd + (dashForce * _peakMul - vEnd) * (1f - u) * (1f - u); }
            _curDashV = v;
            if (_body != null) _body.IntentVx = _dashDir * v;
            rb.linearVelocity = new Vector2(_dashDir * v, rb.linearVelocity.y);
        }
        // dash-jump apex hang: near the top of the arc gravity drops to 30 % for a moment (longer while jump is held)
        if (_superAir && _hangT > 0f && !isGrounded && Mathf.Abs(rb.linearVelocity.y) < HANG_VY)
        {
            if (!_hangStarted) { _hangStarted = true; if (_jumpHeldNow) _hangT = HANG_T_HELD; }
            float g = -Physics2D.gravity.y * rb.gravityScale;
            rb.linearVelocity += new Vector2(0f, g * (1f - HANG_G) * Time.fixedDeltaTime);
            _hangT -= Time.fixedDeltaTime;
        }
        if (RacerBody.Heads == 'a' && _body != null) { if (_headOn != null && canControl) _body.HeadsAFixed(_headOn, moveInput); else _body.HeadsAOff(); }
        if (!isDashing && canControl)
        {
            if (wallJumpLockTimer > 0f)
                rb.linearVelocity = new Vector2(_kickVx, rb.linearVelocity.y);   // hold the wall kick
            else if (isWallSliding)
                // Don't push into the wall — let gravity pull the player down freely.
                // Setting vx=0 removes horizontal fighting against the wall surface.
                rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
            else
            {
                // KRIS 22:18: speed-pad / boost-orb bonus counts only HALF in the air (eased over ~0.1 s after take-off),
                // so a boosted jump gains half the extra distance it used to (run 13.5: 12.7 → 10.1 u; plain 7.5 u)
                _padK = isGrounded ? 1f : Mathf.MoveTowards(_padK, 0.5f, 5f * Time.fixedDeltaTime);
                float ivx = moveInput * Mathf.Min(moveSpeed + (padBonus + orbBonus) * _padK + skillBonus, 13.5f);
                if (!isGrounded) ivx *= AIR_CARRY;   // Kris 2026-12-19: jumps reach a bit farther (air speed, not height)
                // ICE zone: on the ground you don't stop or turn instantly — you slide (top speed unchanged)
                _iceTake = isGrounded ? _onIce : _iceTake;
                if (isGrounded && OnIce()) { _slideVx = Mathf.MoveTowards(_slideVx, ivx, (Mathf.Abs(ivx) > 0.1f && Mathf.Sign(ivx) == Mathf.Sign(_slideVx) ? 26f : 12f) * Time.fixedDeltaTime); ivx = _slideVx; }
                else if (!isGrounded && _iceAir)
                {
                    if (IceAirOld) ivx = Mathf.Abs(ivx) > 0.1f ? Mathf.MoveTowards(_slideVx, ivx, 30f * Time.fixedDeltaTime) : _slideVx;   // before: the slide kept steering the whole hop
                    // KRIS 12-29 19:4x: ice acts on the ground only. In the air control is the normal one: any held direction
                    // answers at once (turn-around and release exactly as off normal ground). Only a hop with NO direction
                    // held keeps the slide it left the ice with (momentum), fading out in ~0.35 s — it is not steering.
                    else if (Mathf.Abs(moveInput) > 0.1f) _iceAir = false;
                    else { _slideVx *= Mathf.Exp(-Time.fixedDeltaTime / 0.35f); ivx = _slideVx; if (Mathf.Abs(_slideVx) < 0.3f) _iceAir = false; }
                }
                _slideVx = ivx; _iceAir = !isGrounded ? _iceAir : _onIce;
                if (IceLog) IceProbe(ivx);
                // P0: inertia carry — the velocity we left the dash with decays exponentially toward the air input
                // (no snap, no overwrite); holding forward faster than the carry simply hands over to the input
                if (_kickArm) { _kickArm = false; _kickCarry = true; _superVx = _kickVx; _superT = KICK_CARRY_T; }
                if (_kickCarry && isGrounded) { _kickCarry = false; _superT = 0f; }
                if (_superT > 0f)
                {
                    if (Mathf.Abs(ivx) > 0.1f && Mathf.Sign(ivx) == Mathf.Sign(_superVx) && Mathf.Abs(ivx) >= Mathf.Abs(_superVx)) _superT = 0f;
                    else
                    {
                        float tau = !_kickCarry ? _carryTau : Mathf.Abs(ivx) < 0.1f ? KICK_TAU_FREE : KICK_TAU_BACK;
                        _superVx = ivx + (_superVx - ivx) * Mathf.Exp(-Time.fixedDeltaTime / tau);
                        if (Mathf.Abs(_superVx - ivx) < 0.05f) _superT = 0f;
                        ivx = _superVx; _superT -= Time.fixedDeltaTime;
                        if (_superT <= 0f) _kickCarry = false;
                    }
                }
                if (_body == null) _body = GetComponent<RacerBody>();
                // combat slice 1: swinging costs a little speed (RacerAttack.MoveMul), a hit from behind = 0.3 s stumble (×0.5)
                if (_atk == null) _atk = GetComponent<RacerAttack>();
                if (_atk != null) ivx *= _atk.MoveMul;
                if (_body != null && Time.time < _body.StumbleUntil) ivx *= 0.5f;
                if (_body != null && Time.time < _body.DuckUntil) ivx *= 0.7f;   // heads B: stomped
                if (_body != null) { _body.IntentVx = ivx; ivx = _body.NetBlocked(ivx); }   // ORCH 21:5x: online, a player's body ahead blocks the run
                if (_body != null && Time.time < _body.KnockUntil) ivx *= 0.35f;   // T9: launched — only a little steering until you land
                float ext = _body != null ? _body.ExtVx : 0f;
                if (Mathf.Abs(ivx) > 0.1f && ivx * ext < 0f && (_body == null || Time.time >= _body.KnockUntil)) ext *= _body != null && _body.Sliding ? 0.8f : 0.4f;   // KRIS 21:1x: a shove's momentum is hard to fight   // review-2 #5: holding against a shove fights it
                rb.linearVelocity = new Vector2(ivx + ext, rb.linearVelocity.y);
            }
        }

        // Wall slide: gravity still acts, but we cap the fall to a slow glide
        if (isWallSliding)
        {
            float vy = Mathf.Max(rb.linearVelocity.y, -wallSlideSpeed);
            rb.linearVelocity = new Vector2(rb.linearVelocity.x, vy);
        }

        // plan #35: on a climb rope with no left/right held you HANG on it: the run-up / kick carry stops and the body eases
        // onto the rope line (so tapping jump climbs straight up); holding a direction = normal air control (leave the rope)
        if (!isGrounded && !isDashing && ClimbRope.All.Count > 0 && Mathf.Abs(moveInput) < 0.1f && wallJumpLockTimer <= 0f)
        {
            if (_col == null) _col = GetComponent<Collider2D>();
            var hang = _col != null ? ClimbRope.At(_col.bounds, ClimbRope.CATCH) : null;
            if (hang != null)
            {
                _superT = 0f; _kickCarry = false; _kickArm = false;
                float want = Mathf.Clamp((hang.transform.position.x - rb.position.x) * 6f, -3f, 3f);
                rb.linearVelocity = new Vector2(want, rb.linearVelocity.y);   // grab: the run-up stops at the rope
            }
        }
        if (_dashLog && !isGrounded && !isDashing) Debug.Log($"[DashLog] traj sa={(_superAir ? 1 : 0)} x={rb.position.x:F2} y={rb.position.y:F2} vx={rb.linearVelocity.x:F1} vy={rb.linearVelocity.y:F1}");
        // Hard velocity limits every tick
        float vx      = Mathf.Clamp(rb.linearVelocity.x, -MAX_H_SPEED, MAX_H_SPEED);
        float vyClamped = Mathf.Clamp(rb.linearVelocity.y, MAX_FALL, MAX_RISE);
        rb.linearVelocity = new Vector2(vx, vyClamped);
    }

    /// Same two-ray side check as the wall detection below (used inside the dash, which returns before it).
    bool TouchingWall(float dir)
    {
        const float hw = 0.42f, cd = 0.18f;
        Vector2 top = (Vector2)transform.position + Vector2.up * 0.25f, bot = (Vector2)transform.position - Vector2.up * 0.25f;
        Vector2 d = dir >= 0f ? Vector2.right : Vector2.left;
        return WallRay(top + d * hw, d, cd) || WallRay(bot + d * hw, d, cd);
    }
    bool TouchingWall()
    {
        const float hw = 0.42f, cd = 0.18f;
        Vector2 top = (Vector2)transform.position + Vector2.up * 0.25f, bot = (Vector2)transform.position - Vector2.up * 0.25f;
        return WallRay(top + Vector2.right * hw, Vector2.right, cd) || WallRay(bot + Vector2.right * hw, Vector2.right, cd)
            || WallRay(top - Vector2.right * hw, Vector2.left, cd) || WallRay(bot - Vector2.right * hw, Vector2.left, cd);
    }

    // ── KRIS 12-28 14:1x: real-wall test ─────────────────────────────────────
    // A side contact is a wall (slide / kick / dash-into-wall) only if the touched face is solid (no trigger, no one-way
    // PlatformEffector plank) and at least WALL_MIN_FACE tall where we touch it. Thin slabs (moving platforms, crumbling /
    // blinking slabs, crates < 1.2 u, plank ends) never count. Tall box colliders pass on their bounds; anything else
    // (stacked blocks, composites) is measured by parallel rays up/down from the contact.
    public const float WALL_MIN_FACE = 1.2f;
    static readonly RaycastHit2D[] _wrHits = new RaycastHit2D[6];
    ContactFilter2D _wrFilter; bool _wrInit;
    bool WallRay(Vector2 o, Vector2 d, float dist)
    {
        if (!_wrInit) { _wrFilter = new ContactFilter2D { useTriggers = false }; _wrFilter.SetLayerMask(groundLayer); _wrInit = true; }
        int n = Physics2D.Raycast(o, d, _wrFilter, _wrHits, dist);
        for (int i = 0; i < n; i++)
        {
            var c = _wrHits[i].collider;
            if (c == null || c.isTrigger || IsOneWay(c)) continue;
            if (Mathf.Abs(_wrHits[i].normal.x) < 0.7f && _wrHits[i].fraction > 0f) continue;   // a corner / top, not a side face
            return FaceTall(c, _wrHits[i].point, o, d, dist);
        }
        return false;
    }
    static bool IsOneWay(Collider2D c) => c.usedByEffector && c.TryGetComponent<PlatformEffector2D>(out var pe) && pe.useOneWay;
    bool FaceTall(Collider2D c, Vector2 p, Vector2 o, Vector2 d, float dist)
    {
        if (c is BoxCollider2D && Mathf.Abs(c.transform.eulerAngles.z) < 0.5f && c.bounds.size.y >= WALL_MIN_FACE) return true;
        const float step = 0.15f; float span = step;
        for (int dir = -1; dir <= 1; dir += 2)
            for (float off = step; off <= WALL_MIN_FACE + 0.01f; off += step)
            {
                if (!SolidSide(new Vector2(o.x, p.y + dir * off), d, dist + 0.06f)) break;
                span += step; if (span >= WALL_MIN_FACE) return true;
            }
        return span >= WALL_MIN_FACE;
    }
    bool SolidSide(Vector2 o, Vector2 d, float dist)
    {
        int n = Physics2D.Raycast(o, d, _wrFilter, _wrHits, dist);
        for (int i = 0; i < n; i++) { var c = _wrHits[i].collider; if (c != null && !c.isTrigger && !IsOneWay(c)) return true; }
        return false;
    }

    void EndDash()
    {
        isDashing = false; _dashEndTimer = COMBO_WINDOW;
        // an air dash that ends faster than the air speed hands its momentum over smoothly (carry decay) instead of snapping
        if (!isGrounded && Mathf.Abs(rb.linearVelocity.x) > CurrentSpeed * AIR_CARRY + 0.5f) { _superVx = rb.linearVelocity.x; _superT = CARRY_MAX_T; _carryTau = 0.25f; _kickCarry = _kickArm = false; }
        if (_dashLog) Debug.Log($"[DashLog] dash end x={rb.position.x:F2} dist={Mathf.Abs(rb.position.x - _dashX0):F2} t={Time.time - _dashT0:F3} vx={rb.linearVelocity.x:F1} ext={(_body != null ? _body.ExtVx : 0f):F1}");
    }
    float _dashX0, _dashT0 = -9f, _dashEndV; bool _groundBoost;

    /// A6 DASH + JUMP: up and forward with 60 % of the dash speed, ~4 u apex (plain jump ≈ 3.2 u). One per dash,
    /// spends a jump exactly like the plain jump would (never a free extra one).
    void SuperJump()
    {
        bool wasDash = isDashing || _dashEndTimer > 0f;
        isDashing = false; _comboUsed = true; _dashEndTimer = 0f; Achievements.Bump("super");
        // slide speed → height: s = 0 at run speed (end of the slide / combo window) … 1 at the peak of the slide
        float run = Mathf.Max(CurrentSpeed, 0.1f);
        float spd = wasDash ? Mathf.Max(_curDashV, Mathf.Abs(rb.linearVelocity.x)) : run;
        float s = Mathf.Clamp01((spd - run) / Mathf.Max(0.1f, (_bigDash ? BIG_PEAK : dashForce) - run));
        // keep the CURRENT horizontal velocity (never overwrite / zero it) and ADD the upward impulse
        float vx0 = rb.linearVelocity.x;
        if (wasDash && Mathf.Sign(vx0) == _dashDir && Mathf.Abs(vx0) < _curDashV) vx0 = _dashDir * _curDashV;   // physics step lag
        if (!wasDash || Mathf.Abs(vx0) < 0.1f) vx0 = _dashDir * Mathf.Max(Mathf.Abs(vx0), run * AIR_CARRY);
        _kickCarry = _kickArm = false; _superVx = vx0; _superT = CARRY_MAX_T; _carryTau = _bigDash ? BIG_TAU : SUPER_TAU;
        float imp = jumpForce * Mathf.Lerp(SUPER_VY_MIN, _bigDash ? BIG_VY_MAX : SUPER_VY_MAX, s);
        rb.linearVelocity = new Vector2(_superVx, Mathf.Min(imp + Mathf.Max(0f, rb.linearVelocity.y) * 0.5f, MAX_RISE));
        _hangT = HANG_T; _hangStarted = false;
        jumpsRemaining--; jumpBufferTimer = 0f; coyoteTimer = 0f;
        _walkedOff = false; _jumpT = Time.time; _cutPending = false; _superAir = true;
        if (_dashLog) { Debug.Log($"[DashLog] SUPER at x={rb.position.x:F2} t={Time.time - _dashT0:F3} slide={spd:F1} s={s:F2} vy={rb.linearVelocity.y:F1} vx={_superVx:F1}"); }
        var feet = groundCheck != null ? groundCheck.position : transform.position;
        JoinPuff.Burst(feet, sr.sortingOrder + 1, -_dashDir);
        Sfx.PlayPitched("dash", 0.85f, 1.45f, 0f, 0.03f);
    }

    void StartBigDash()
    {
        _bigDash = true; _bigT = 0f; _bigV0 = _curDashV;
        _charges = Mathf.Max(0f, _charges - 1f);
        if (_dashLog) Debug.Log($"[DashLog] BIG dash at x={rb.position.x:F2} v0={_bigV0:F1} charges={_charges:F2}");
        var feet = groundCheck != null ? groundCheck.position : transform.position;
        JoinPuff.Burst(feet, sr.sortingOrder + 1, -_dashDir);
        Sfx.PlayPitched("dash", 1.15f, 1.3f, 0f, 0.03f);
    }

    /// Raw horizontal input right now (keyboard or touch), -1/0/+1.
    float ReadMoveX()
    {
        var kb = Keyboard.current; float m = 0f;
        if ((kb != null && (kb.aKey.isPressed || kb.leftArrowKey.isPressed)) || TouchInput.moveLeft)  m = -1f;
        if ((kb != null && (kb.dKey.isPressed || kb.rightArrowKey.isPressed)) || TouchInput.moveRight) m =  1f;
        if (m == 0f && RaceManager.InHub && Opts.AutoRun) m = _facing < 0f ? -1f : 1f;   // S1: auto-run in the lobby hub (turn with ◀ / ▶)
        return m;
    }

    /// P7: the dash fired opposite to the movement (dash is polled before the move input / facing update, and the
    /// facing could be stale after spawn/round start). Direction = live input, else current motion, else facing.
    float DashDirNow()
    {
        float m = wallJumpLockTimer > 0 ? 0f : ReadMoveX();
        float vx = rb.linearVelocity.x;
        float dir = m != 0f ? m : Mathf.Abs(vx) > 0.5f ? Mathf.Sign(vx) : _facing;
        _facing = dir; sr.flipX = dir < 0f;
        if (_dashLog) Debug.Log($"[DashLog] dir={dir:+0;-0} input={m:+0;-0;0} vx={vx:F1}");
        return dir;
    }

    RacePlayer _rp;
    void StartDash()
    {
        // KRIS 19:0x P4: kick first, dash a moment later (≤ 0.15 s, still rising) = the same WALL BOOST up the wall
        if (!_oldKick && !isGrounded && !_wallBoostUsed && Time.time - _lastKickT < WALL_BOOST_WIN && rb.linearVelocity.y > 0f)
        {
            _charges = Mathf.Max(0f, _charges - 1f); _wallBoostUsed = true; _dashT0 = Time.time;
            rb.linearVelocity = new Vector2(rb.linearVelocity.x, Mathf.Max(rb.linearVelocity.y, jumpForce * WALL_BOOST_VY));
            WallBoostFx(); MatchLog.Dash();
            if (_dashLog) Debug.Log($"[DashLog] WALL BOOST (kick→dash) at x={rb.position.x:F2} y={rb.position.y:F2}");
            return;
        }
        bool chain = isDashing; _djPending = false;
        float dir = DashDirNow();
        // ramp from the speed we already have in the dash direction (a chained second dash keeps the slide going)
        _dashV0 = Mathf.Max(0f, rb.linearVelocity.x * dir);
        // KRIS 19:0x P4: slide → jump → dash keeps the run-up — an air dash eases back to the speed it started with (≤ 15)
        _dashEndV = !isGrounded ? Mathf.Min(_dashV0, 15f) : 0f;
        if (!chain) { _dashX0 = rb.position.x; _dashT0 = Time.time; }
        _superT = 0f; _kickCarry = _kickArm = false; isDashing = true; _comboUsed = false; _dashElapsed = 0f; _dashDir = dir; _curDashV = _dashV0;
        _bigDash = false; _bigT = 0f; _dashHeldSinceStart = true;
        if (Time.time < SkillDashUntil) { _durMul = 1.2f; _peakMul = 1.05f; SkillDashUntil = -9f; } else if (!chain) { _durMul = 1f; _peakMul = 1f; }
        // review-2 #1: a normal 80-200 ms thumb tap must stay a TAP (one charge); touch needs a longer hold for the big dash
        { var kb = Keyboard.current; _holdT = (kb != null && kb.leftShiftKey.isPressed) ? HOLD_T : HOLD_T_TOUCH; }
        _charges = Mathf.Max(0f, _charges - 1f);
        if (_dashLog) Debug.Log($"[DashLog] dash start x={rb.position.x:F2} y={rb.position.y:F2} grounded={isGrounded} chain={chain} charges={_charges:F2}");
        if (!chain) rb.linearVelocity = new Vector2(dir * _dashV0, rb.linearVelocity.y * 0.5f);
        if (_body == null) _body = GetComponent<RacerBody>();
        if (_body != null) _body.IntentVx = dir * _dashV0;
        StartCoroutine(DashFlash());
        if (_rp == null) _rp = GetComponent<RacePlayer>();
        if (_rp != null && _rp.isHuman) DashTrail.Fire(gameObject);   // U36: shop dash trail (human only)
        Sfx.Play("dash", 0.6f); MatchLog.Dash(); Achievements.Bump("dash");
    }

    // ── Visuals ──────────────────────────────────────────────────────────────

    void UpdateVisuals()
    {
        float s = Time.deltaTime * 15f;

        if (isWallSliding)
        {
            // Squish flat against wall, stretch tall — classic wall-cling look
            if (!isBoosted) sr.color = Color.Lerp(BaseColor(), Color.green, 0.45f); // lime tint
        }
        else if (!isGrounded && rb.linearVelocity.y > 0.5f)
        {
            if (!isBoosted) sr.color = BaseColor();
        }
        else if (!isGrounded && rb.linearVelocity.y < -0.5f)
        {
            if (!isBoosted) sr.color = BaseColor();
        }
        else
        {
            if (!isBoosted) sr.color = BaseColor();
        }

        if (!wasGrounded && isGrounded)
        {
            float fallSpeed = Mathf.Abs(rb.linearVelocity.y);
            // (no camera shake on landing — it fired on almost every jump and made the screen feel jittery)
        }
    }

    System.Collections.IEnumerator WallJumpFlash()
    {
        sr.color = new Color(0.4f, 1f, 0.5f);
        yield return new WaitForSeconds(0.1f);
        sr.color = BaseColor();
    }

    System.Collections.IEnumerator DoubleJumpFlash()
    {
        sr.color = new Color(1f, 1f, 0.3f);
        yield return new WaitForSeconds(0.12f);
        sr.color = BaseColor();
    }

    System.Collections.IEnumerator DashFlash()
    {
        sr.color = new Color(0.6f, 0.9f, 1f);
        yield return new WaitForSeconds(dashDuration);
        sr.color = BaseColor();
    }

    // ── Public API ───────────────────────────────────────────────────────────

    public void TakeDamage() { }
    public void BounceUp() { rb.linearVelocity = new Vector2(rb.linearVelocity.x, jumpForce * 0.8f); }
    public void UpdateSpawnPoint(Vector3 pos) => spawnPoint = pos;
    /// T9 «Сбрось!»: a hit gives the dash back (the only way home after a launch — no air jump)
    public void GrantDash() { _charges = DASH_CHARGES; }
    RacerAttack _atk;
    /// combat slice 1: a LUNGE that connects ends the dash — the attacker bounces off at run speed instead of passing through
    public void CancelDash()
    {
        if (!isDashing) return;
        EndDash(); _dashEndTimer = 0f; _comboUsed = true; _superT = 0f;
        rb.linearVelocity = new Vector2(_dashDir * Mathf.Min(Mathf.Abs(rb.linearVelocity.x), CurrentSpeed), rb.linearVelocity.y);
    }
    public float Facing => _facing;
    /// KRIS 19:0x dive-kick bounce / heads variant A: one jump is allowed for this long even in the air (coyote-style)
    public void GrantJumpWindow(float t) { coyoteTimer = Mathf.Max(coyoteTimer, t); jumpsRemaining = Mathf.Max(jumpsRemaining, 1); _walkedOff = false; }
    /// heads variant B: jump held now or pressed within the buffer (a stomp then gives the full jump)
    public bool JumpHeldOrBuffered => _jumpHeldNow || jumpBufferTimer > 0f;
    /// heads variant B: carry this horizontal speed through the bounce (decays toward the input like a kick carry)
    public void BoostCarry(float vx) { _superVx = vx; _superT = 0.55f; _carryTau = 0.45f; _kickCarry = _kickArm = false; }
    RacerBody _headOn; public RacerBody HeadOn => _headOn;
    public void RefillAirJump() { jumpsRemaining = Mathf.Max(jumpsRemaining, MAX_JUMPS - 1); }   // after letting go of a rope ((D): no air jump with MAX_JUMPS 1)

    void Respawn()
    {
        // one respawn path: the race's own (checkpoint, sfx, hurt pose, shove/boost cleared); own spawn only outside a race
        if (TryGetComponent<RacePlayer>(out var rp)) { rp.Respawn(); return; }
        Teleport(spawnPoint);
        ResetMotion();
    }
    /// Everything that must not survive a respawn: ice slide, pending jump-cut, pad/orb boosts.
    public void ResetMotion()
    {
        rb.linearVelocity = Vector2.zero; _slideVx = 0f; _iceAir = false; _cutPending = false; _djPending = false; jumpBufferTimer = 0f;
        isDashing = false; _bigDash = false; _superT = 0f; _kickCarry = _kickArm = false; _superAir = false; _dashEndTimer = 0f; _hangT = 0f; _charges = DASH_CHARGES; _wallBoostUsed = false; _groundBoost = false; _dashEndV = 0f;
        padBonus = 0f; orbBonus = 0f; isBoosted = false;
        _facing = 1f; _dashDir = 1f; _superVx = 0f; moveInput = 0f; if (sr != null) sr.flipX = false;   // P7: spawn faces the course
    }

    void OnDrawGizmosSelected()
    {
        if (groundCheck != null)
        {
            Gizmos.color = Color.green;
            Gizmos.DrawWireSphere(groundCheck.position, groundCheckRadius);
        }
        // Wall check rays
        Gizmos.color = Color.cyan;
        Gizmos.DrawRay(transform.position, Vector2.right * wallCheckDist);
        Gizmos.DrawRay(transform.position, Vector2.left  * wallCheckDist);
    }

    /// Move a rigidbody racer instantly. With interpolation on, writing only transform.position gets
    /// overwritten by the interpolated pose → the racer stays where it died (respawn loop).
    void Teleport(Vector3 p)
    {
        var body = GetComponent<Rigidbody2D>();
        if (body != null) { body.position = p; body.linearVelocity = Vector2.zero; }
        transform.position = p;
    }
}
