using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerController : MonoBehaviour
{
    [Header("Movement")]
    public float moveSpeed = 8f;
    const float AIR_CARRY = 1.12f;
    bool _walkedOff, _cutPending; float _jumpT = -9f;
    // temporary speed bonuses (speed pad / boost orb). Kept separate so they can't stack into a permanent overwrite.
    [System.NonSerialized] public float padBonus, orbBonus;
    public float CurrentSpeed => Mathf.Min(moveSpeed + padBonus + orbBonus, 13.5f);
    RacerBody _body;
    public float jumpForce = 15f;

    [Header("Dash")]
    public float dashForce = 22f;
    public float dashDuration = 0.29f;   // A6 (Kris 17:36): 22 u/s × 0.29 s ≈ 6.2-6.4 u in 0.02 s physics steps (was 0.18 s ≈ 4 u)
    public float dashCooldown = 1.5f;
    /// 0 = just used … 1 = ready (HUD dash button fill)
    // A6 super-jump: jump during a dash (or ≤ COMBO_WINDOW after it) = launch up + forward, once per dash
    const float COMBO_WINDOW = 0.12f, SUPER_VY_MUL = 1.13f, SUPER_VX_MUL = 0.6f, SUPER_CARRY = 0.4f;
    bool _comboUsed, _superAir; float _dashEndTimer, _dashDir = 1f, _superT, _superVx;
    public bool IsSuperJumping => _superAir;
    static bool _dashLog;
    public float DashReady01 => dashCooldown <= 0f ? 1f : Mathf.Clamp01(1f - dashCooldownTimer / dashCooldown);

    [Header("Ground Check")]
    public Transform groundCheck;
    public float groundCheckRadius = 0.2f;
    public LayerMask groundLayer;

    [Header("Wall")]
    public float wallSlideSpeed = 2.5f;   // max fall speed while sliding on wall
    public float wallJumpX     = 10f;     // horizontal kick on wall jump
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
    private SpriteRenderer sr;
    private Color _assignedColor = Color.white;  // color set by SceneSetup, theme-aware base
    private bool isGrounded, wasGrounded;
    public  bool IsGrounded => isGrounded;
    float _footW;
    public  bool IsDashing => isDashing;          // read by CharacterRunner (pose sprites)
    public  bool IsWallSliding => isWallSliding;
    public  int  WallDir => wallDir;
    private float moveInput;
    private float coyoteTimer, jumpBufferTimer;
    private Vector3 originalScale;
    private float dashTimer, dashCooldownTimer;
    private bool isDashing;
    private Vector3 spawnPoint;
    private int jumpsRemaining = 2;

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
    }

    // Returns the base color adjusted for the current world theme (B&W vs Standard)
    Color BaseColor()
    {
        if (WorldThemeManager.Instance != null)
            return WorldThemeManager.Instance.GetThemedColor(_assignedColor);
        return _assignedColor;
    }

    void Update()
    {
        if (!canControl) return;
        if (PauseManager.Instance != null && PauseManager.Instance.IsPaused) return;   // no input while paused

        var keyboard = Keyboard.current; // null on iPad — touch fills in below

        // ── Dash ────────────────────────────────────────────────────────────
        dashCooldownTimer -= Time.deltaTime;
        bool dashPressed = (keyboard != null && keyboard.leftShiftKey.wasPressedThisFrame)
                        || TouchInput.dashDown;
        if (dashPressed && dashCooldownTimer <= 0 && !isDashing)
            StartDash();

        _dashEndTimer -= Time.deltaTime;
        if (isDashing)
        {
            dashTimer -= Time.deltaTime;
            // audit 2026-12-22: a jump pressed during the dash was swallowed (one-frame input + early return).
            // A6: jump during the dash = SUPER JUMP (once per dash); without a combo left it cancels into a plain jump.
            bool jp = (keyboard != null && keyboard.spaceKey.wasPressedThisFrame) || TouchInput.jumpDown;
            // review-11 nit 1: dash into a wall in the air + jump = WALL KICK (not a super jump pushed into the wall):
            // end the dash and fall through to the normal wall-kick path below.
            if (jp && !isGrounded && TouchingWall()) { EndDash(); _dashEndTimer = 0f; }
            else if (jp && !_comboUsed && jumpsRemaining > 0) { SuperJump(); return; }
            if (jp && (jumpsRemaining > 0 || coyoteTimer > 0)) isDashing = false;
            else if (isDashing) { if (dashTimer <= 0) EndDash(); return; }
        }

        // ── Move ─────────────────────────────────────────────────────────────
        moveInput = 0f;
        if ((keyboard != null && (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed))
            || TouchInput.moveLeft)  moveInput = -1f;
        if ((keyboard != null && (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed))
            || TouchInput.moveRight) moveInput =  1f;

        // Lock horizontal control briefly after wall jump (so the player launches away)
        wallJumpLockTimer -= Time.deltaTime;
        if (wallJumpLockTimer > 0) moveInput = 0f;

        if (moveInput > 0) sr.flipX = false;
        else if (moveInput < 0) sr.flipX = true;

        // ── Ground ───────────────────────────────────────────────────────────
        wasGrounded = isGrounded;
        // feet box as wide as the body — standing on a ledge corner still counts as grounded
        if (_footW <= 0f) { var c2 = GetComponent<Collider2D>(); _footW = c2 != null ? c2.bounds.size.x * 0.9f : groundCheckRadius * 2f; }
        isGrounded = Physics2D.OverlapBox(groundCheck.position, new Vector2(_footW, groundCheckRadius * 1.2f), 0f, groundLayer);

        if (isGrounded)
            coyoteTimer = coyoteTime;
        else
            coyoteTimer -= Time.deltaTime;

        // Reset jumps ONLY on landing (wasGrounded false→true).
        // Resetting every frame while isGrounded caused 3+ jumps: the
        // OverlapCircle still touches ground for 1-2 frames after launch,
        // so a fast second press re-granted a jump before the player left.
        // walked off a ledge (no jump): once coyote time is over you only keep the air jump (review: 2 air jumps)
        if (wasGrounded && !isGrounded && rb.linearVelocity.y <= 0.5f) _walkedOff = true;
        if (_walkedOff && !isGrounded && coyoteTimer <= 0f) { if (jumpsRemaining > 1) jumpsRemaining = 1; _walkedOff = false; }
        if (!wasGrounded && isGrounded)
        { jumpsRemaining = 2; _superAir = false; _walkedOff = false; if (rb.linearVelocity.y < -6f || _lastAirVy < -6f) Sfx.Play("land", 0.6f); }
        if (!isGrounded) _lastAirVy = rb.linearVelocity.y;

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
            isWallRight = Physics2D.Raycast(top + Vector2.right * hw, Vector2.right, cd, groundLayer)
                       || Physics2D.Raycast(bot + Vector2.right * hw, Vector2.right, cd, groundLayer);
            isWallLeft  = Physics2D.Raycast(top - Vector2.right * hw, Vector2.left,  cd, groundLayer)
                       || Physics2D.Raycast(bot - Vector2.right * hw, Vector2.left,  cd, groundLayer);
        }
        else
        {
            isWallRight = false;
            isWallLeft  = false;
        }

        // Sliding: touching wall + pressing into it + falling (any speed)
        isWallSliding = false;
        if (isWallRight && moveInput > 0 && rb.linearVelocity.y < 0.5f) { isWallSliding = true; wallDir =  1; }
        if (isWallLeft  && moveInput < 0 && rb.linearVelocity.y < 0.5f) { isWallSliding = true; wallDir = -1; }

        // ── Jump input (keyboard or touch) ───────────────────────────────────
        bool jumpPressed  = (keyboard != null && keyboard.spaceKey.wasPressedThisFrame) || TouchInput.jumpDown;
        bool jumpReleased = (keyboard != null && keyboard.spaceKey.wasReleasedThisFrame) || TouchInput.jumpUp;

        // ── Jump buffer ──────────────────────────────────────────────────────
        if (jumpPressed) jumpBufferTimer = jumpBufferTime;
        else jumpBufferTimer -= Time.deltaTime;

        // ── Wall jump ────────────────────────────────────────────────────────
        // Kris 2026-12-18: touching a wall in the air (no need to hold into it) + jump = kick off to the
        // OPPOSITE side and up — so wells/chimneys are climbed by tapping jump wall to wall.
        if (isWallRight || isWallLeft) { _wallTouchT = 0.12f; _touchDir = isWallRight ? 1 : -1; }
        else _wallTouchT -= Time.deltaTime;
        bool wallKick = jumpPressed && !isGrounded && (isWallSliding || _wallTouchT > 0f);
        if (wallKick)
        {
            int wd = isWallSliding ? wallDir : _touchDir;
            // Kick away from wall + upward; the kick is held for a moment so input/FixedUpdate don't cancel it
            _kickVx            = -wd * wallJumpX;
            rb.linearVelocity  = new Vector2(_kickVx, jumpForce);
            wallJumpLockTimer  = 0.22f;   // briefly override horizontal input
            _wallTouchT        = 0f;
            jumpsRemaining     = 2;       // restore double jump after wall jump
            _walkedOff = false; _jumpT = Time.time; _cutPending = false;
            jumpBufferTimer    = 0f;
            isWallSliding      = false;
            StartCoroutine(WallJumpFlash()); Sfx.Play("jump", 0.45f);
            if (_dashLog) Debug.Log($"[DashLog] WALLKICK at x={rb.position.x:F2} vx={_kickVx:F1} wall={(wd > 0 ? "right" : "left")}");
        }
        // ── A6 super jump just after a dash ended (≤ 0.12 s) ─────────────────
        else if (jumpPressed && _dashEndTimer > 0f && !_comboUsed && jumpsRemaining > 0)
        {
            SuperJump();
        }
        // ── Normal / coyote jump ─────────────────────────────────────────────
        else if (jumpBufferTimer > 0 && coyoteTimer > 0 && jumpsRemaining > 0)
        {
            rb.linearVelocity = new Vector2(rb.linearVelocity.x, jumpForce);
            jumpBufferTimer   = 0;
            coyoteTimer       = 0;
            jumpsRemaining--; Sfx.Play("jump", 0.45f);
            _walkedOff = false; _jumpT = Time.time; _cutPending = false;
        }
        // ── Double jump (in air) ─────────────────────────────────────────────
        else if (jumpPressed && jumpsRemaining > 0 && !isGrounded && !isWallSliding)
        {
            rb.linearVelocity = new Vector2(rb.linearVelocity.x, jumpForce * 0.9f);
            jumpsRemaining--;
            StartCoroutine(DoubleJumpFlash()); Sfx.Play("djump", 0.5f);
            _jumpT = Time.time; _cutPending = false; _superAir = false;
        }

        // Short hop on release (not right after a wall kick — the kick is a full jump)
        // Review: a phone tap is ~0.05 s → the old instant ×0.5 cut gave 57% of the jump. Now a release only
        // takes effect after 0.15 s of rise, and is softer (×0.65): taps still hop lower, holds go full height.
        // (the super jump is a committed launch: no short-hop cut)
        if (jumpReleased && rb.linearVelocity.y > 0 && !isWallSliding && wallJumpLockTimer <= 0f && !_superAir) _cutPending = true;
        if (_cutPending && Time.time - _jumpT >= 0.15f)
        {
            _cutPending = false;
            if (rb.linearVelocity.y > 0 && !isWallSliding && wallJumpLockTimer <= 0f)
                rb.linearVelocity = new Vector2(rb.linearVelocity.x, rb.linearVelocity.y * 0.65f);
        }

        UpdateVisuals();

        // ?dashlog=1 review aid: jump apex above the floor it left from (logged on landing)
        if (_dashLog)
        {
            if (!wasGrounded && isGrounded) Debug.Log($"[DashLog] land peak={_peakY - _takeoffY:F2} super={_lastWasSuper}");
            if (isGrounded && Time.time - _jumpT > 0.12f) { _takeoffY = transform.position.y; _peakY = _takeoffY; }
            else _peakY = Mathf.Max(_peakY, transform.position.y);
            if (!isGrounded) _lastWasSuper = _superAir;
        }
        if (transform.position.y < -12f) Respawn();
    }
    float _peakY, _takeoffY; bool _lastWasSuper;

    float _lastAirVy;
    float _slideVx; bool _onIce, _iceAir; float _iceT;
    bool OnIce()
    {
        _iceT -= Time.fixedDeltaTime;
        if (_iceT <= 0f)
        {
            _iceT = 0.2f; _onIce = false;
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
        // A6: hold the dash speed for the whole dash (ground friction used to eat ~10 % of it)
        if (isDashing && canControl) rb.linearVelocity = new Vector2(_dashDir * dashForce, rb.linearVelocity.y);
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
                float ivx = moveInput * CurrentSpeed;
                if (!isGrounded) ivx *= AIR_CARRY;   // Kris 2026-12-19: jumps reach a bit farther (air speed, not height)
                // ICE zone: on the ground you don't stop or turn instantly — you slide (top speed unchanged)
                if (isGrounded && OnIce()) { _slideVx = Mathf.MoveTowards(_slideVx, ivx, (Mathf.Abs(ivx) > 0.1f && Mathf.Sign(ivx) == Mathf.Sign(_slideVx) ? 26f : 12f) * Time.fixedDeltaTime); ivx = _slideVx; }
                else if (!isGrounded && _iceAir) ivx = Mathf.Abs(ivx) > 0.1f ? Mathf.MoveTowards(_slideVx, ivx, 30f * Time.fixedDeltaTime) : _slideVx;   // keep the slide through a hop
                _slideVx = ivx; _iceAir = !isGrounded ? _iceAir : _onIce;
                // A6: the super jump keeps 60 % of the dash speed for a moment, easing back to normal air control
                if (_superT > 0f) { ivx = Mathf.Lerp(ivx, _superVx, _superT / SUPER_CARRY); _superT -= Time.fixedDeltaTime; }
                if (_body == null) _body = GetComponent<RacerBody>();
                if (_body != null) _body.IntentVx = ivx;
                rb.linearVelocity = new Vector2(ivx + (_body != null ? _body.ExtVx : 0f), rb.linearVelocity.y);
            }
        }

        // Wall slide: gravity still acts, but we cap the fall to a slow glide
        if (isWallSliding)
        {
            float vy = Mathf.Max(rb.linearVelocity.y, -wallSlideSpeed);
            rb.linearVelocity = new Vector2(rb.linearVelocity.x, vy);
        }

        // Hard velocity limits every tick
        float vx      = Mathf.Clamp(rb.linearVelocity.x, -MAX_H_SPEED, MAX_H_SPEED);
        float vyClamped = Mathf.Clamp(rb.linearVelocity.y, MAX_FALL, MAX_RISE);
        rb.linearVelocity = new Vector2(vx, vyClamped);
    }

    /// Same two-ray side check as the wall detection below (used inside the dash, which returns before it).
    bool TouchingWall()
    {
        const float hw = 0.42f, cd = 0.18f;
        Vector2 top = (Vector2)transform.position + Vector2.up * 0.25f, bot = (Vector2)transform.position - Vector2.up * 0.25f;
        return Physics2D.Raycast(top + Vector2.right * hw, Vector2.right, cd, groundLayer) || Physics2D.Raycast(bot + Vector2.right * hw, Vector2.right, cd, groundLayer)
            || Physics2D.Raycast(top - Vector2.right * hw, Vector2.left, cd, groundLayer) || Physics2D.Raycast(bot - Vector2.right * hw, Vector2.left, cd, groundLayer);
    }

    void EndDash()
    {
        isDashing = false; _dashEndTimer = COMBO_WINDOW;
        if (_dashLog) Debug.Log($"[DashLog] dash end x={rb.position.x:F2} dist={Mathf.Abs(rb.position.x - _dashX0):F2} t={Time.time - _dashT0:F3} vx={rb.linearVelocity.x:F1} ext={(_body != null ? _body.ExtVx : 0f):F1}");
    }
    float _dashX0, _dashT0;

    /// A6 DASH + JUMP: up and forward with 60 % of the dash speed, ~4 u apex (plain jump ≈ 3.2 u). One per dash,
    /// spends a jump exactly like the plain jump would (never a free extra one).
    void SuperJump()
    {
        isDashing = false; _comboUsed = true; _dashEndTimer = 0f;
        _superVx = _dashDir * dashForce * SUPER_VX_MUL; _superT = SUPER_CARRY;
        rb.linearVelocity = new Vector2(_superVx, Mathf.Min(jumpForce * SUPER_VY_MUL, MAX_RISE));
        jumpsRemaining--; jumpBufferTimer = 0f; coyoteTimer = 0f;
        _walkedOff = false; _jumpT = Time.time; _cutPending = false; _superAir = true;
        if (_dashLog) { Debug.Log($"[DashLog] SUPER at x={rb.position.x:F2} t={Time.time - _dashT0:F3} vy={rb.linearVelocity.y:F1}"); }
        var feet = groundCheck != null ? groundCheck.position : transform.position;
        JoinPuff.Burst(feet, sr.sortingOrder + 1, -_dashDir);
        Sfx.PlayPitched("dash", 0.85f, 1.45f, 0f, 0.03f);
    }

    void StartDash()
    {
        isDashing = true; _comboUsed = false; _dashX0 = rb.position.x; _dashT0 = Time.time;
        if (_dashLog) Debug.Log($"[DashLog] dash start x={rb.position.x:F2} y={rb.position.y:F2} grounded={isGrounded}");
        dashTimer = dashDuration;
        dashCooldownTimer = dashCooldown;
        float dir = sr.flipX ? -1f : 1f; _dashDir = dir;
        rb.linearVelocity = new Vector2(dir * dashForce, rb.linearVelocity.y * 0.5f);
        if (_body == null) _body = GetComponent<RacerBody>();
        if (_body != null) _body.IntentVx = dir * dashForce;
        StartCoroutine(DashFlash());
        Sfx.Play("dash", 0.6f);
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
    public void RefillAirJump() { jumpsRemaining = 1; }   // after letting go of a rope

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
        rb.linearVelocity = Vector2.zero; _slideVx = 0f; _iceAir = false; _cutPending = false;
        isDashing = false; _superT = 0f; _superAir = false; _dashEndTimer = 0f;
        padBonus = 0f; orbBonus = 0f; isBoosted = false;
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
