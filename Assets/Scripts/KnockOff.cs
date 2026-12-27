using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// TASKS40 #9 — two super-round finals on the floating temple (Resources/Levels/final_knock.json, Docs/handmaps/sh5_knock.py):
///   «Сбрось!» (knock-off, mode 5): 3 lives each. A dash into someone is a hit: +12..17 % to them, and the launch grows
///       with their % (k = 7 + 0.08·%, ×1.5 after 60 s). Leave the blast box (x 8..72, y 4..48) = −1 life, you drop back in
///       from a lantern with 0 % and 2 s of invulnerability. 0 lives = out; last one standing wins (timeout: lives, then %).
///   «Корона» (crown, mode 6): one crown on the temple. Touch it to take it, every second you hold it counts; a dash hit
///       on the holder hands the crown to the attacker (1.5 s guard after each change). Falling off = respawn (the crown
///       goes back to the middle). 60 s — most crown seconds wins.
/// A hit gives the victim's dash back (the human's only way home: there is no air jump). Bots never touch each other
/// physically, so every hit here is virtual: KnockOff tests dashers against everyone each physics tick.
/// Bots (DriveBot): pick a target (crown / its holder / the best hit), wind up 0.18 s, dash; dodge some dashes with a hop;
/// after a launch steer home and use their one air dash; the holder runs away from the nearest threat.
public class KnockOff : MonoBehaviour
{
    public static KnockOff Instance;
    public static bool Active => Instance != null && Instance.isActiveAndEnabled;
    public static bool CrownMode => Active && Instance.crown;
    public bool crown;

    public const float MAIN_X0 = 26f, MAIN_X1 = 54f, MAIN_TOP = 20f, CX = 40f;
    public const float BX0 = 8f, BX1 = 72f, BY0 = 4f, BY1 = 48f;
    public const int LIVES = 3;
    const float RUN = 7f, V0 = 15f, DASH_V = 15f, DASH_T = 0.24f, WIND = 0.18f;
    const float SUPER_AT = 60f;
    static readonly float[] RESPAWN_X = { 32f, 40f, 48f };
    const float RESPAWN_Y = 31f;

    class St
    {
        public int lives = LIVES; public float pct, invulUntil = -9f, crownT, hitT = -9f;
        public float atkUntil = -9f, atkCd, windUntil = -9f; public int atkDir = 1; public bool wasAtk;
        public readonly HashSet<RacePlayer> hit = new HashSet<RacePlayer>();
        public float skill, retarget; public RacePlayer tgt; public bool airDash, dodged; public float dodgeCheck, jumpCd;
        public TextMesh tag; public float floatUntil = -9f; public bool hidden;
    }
    readonly Dictionary<RacePlayer, St> _s = new Dictionary<RacePlayer, St>();
    readonly List<RacePlayer> _order = new List<RacePlayer>();   // HUD chip order (as they entered)
    float _t; bool _ran, _super;
    // crown
    public RacePlayer Holder => _holder;   // #14 bots (Hana/Yuki flee with the crown)
    RacePlayer _holder; Vector2 _crownFree = new Vector2(CX, MAIN_TOP + 1.1f); float _crownGuard; Transform _crownT; SpriteRenderer _crownGlow;
    public static bool BotLog => (Application.absoluteURL ?? "").Contains("botlog=1");

    void OnEnable() { Instance = this; CameraFollow.ArenaFrame = Frame; }
    /// the camera box: the temple + everyone still in (clamped inside the blast box)
    Rect Frame()
    {
        float x0 = MAIN_X0 - 1f, x1 = MAIN_X1 + 1f, y0 = MAIN_TOP - 3f, y1 = MAIN_TOP + 8.5f;
        var rm = RaceManager.Instance;
        if (rm != null)
            foreach (var p in rm.GetActivePlayers())
            {
                if (p == null || !p.isActiveAndEnabled) continue;
                Vector2 q = p.transform.position;
                x0 = Mathf.Min(x0, Mathf.Max(q.x, BX0 + 5f) - 2.5f); x1 = Mathf.Max(x1, Mathf.Min(q.x, BX1 - 5f) + 2.5f);
                y0 = Mathf.Min(y0, Mathf.Max(q.y, BY0 + 4f) - 2f); y1 = Mathf.Max(y1, Mathf.Min(q.y, BY1 - 6f) + 2.5f);
            }
        return Rect.MinMaxRect(x0, y0, x1, y1);
    }
    static bool Grounded(Rigidbody2D rb)
    {
        if (rb.linearVelocity.y > 0.5f) return false;
        var c = Physics2D.OverlapBox(new Vector2(rb.position.x, rb.position.y - Contraption.HALF_H - 0.06f), new Vector2(0.6f, 0.1f), 0f, LayerMask.GetMask("Ground"));
        return c != null && !c.isTrigger;
    }
    void OnDisable() { if (Instance == this) Instance = null; CameraFollow.ArenaFrame = null; foreach (var kv in _s) RestoreVis(kv.Key, kv.Value); if (_hud != null) Destroy(_hud.gameObject); }

    void Start()
    {
        foreach (var x in RESPAWN_X) Lantern(new Vector3(x, RESPAWN_Y + 1.6f, 0f));
        if (crown)
        {
            var go = new GameObject("knockCrown"); go.transform.SetParent(transform, false);
            _crownT = go.transform; _crownT.position = _crownFree;
            var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = TrialCrown.CrownSprite; sr.sortingOrder = 31;
            _crownGlow = Contraption.Part(go.transform, "glow", PowerUp.GlowSprite(), Vector3.zero, new Vector3(2.6f, 2.6f, 1f), 30);
            _crownGlow.color = new Color(1f, 0.85f, 0.3f, 0.4f);
        }
        BuildHud();
        Debug.Log($"[Knock] arena ready ({(crown ? "crown" : "knock-off")})");
    }

    St S(RacePlayer p)
    {
        if (!_s.TryGetValue(p, out var s))
        {
            s = new St { skill = Random.Range(0.45f, 0.95f) };
            _s[p] = s; _order.Add(p);
            s.tag = MakeTag(p);
        }
        return s;
    }
    public int Lives(RacePlayer p) => p != null && _s.TryGetValue(p, out var s) ? s.lives : 0;
    public float Pct(RacePlayer p) => p != null && _s.TryGetValue(p, out var s) ? s.pct : 0f;
    public float CrownSeconds(RacePlayer p) => p != null && _s.TryGetValue(p, out var s) ? s.crownT : 0f;
    /// timeout rank key (higher = better): crown seconds, or lives then lower %
    public float Key(RacePlayer p) => crown ? CrownSeconds(p) : Lives(p) * 1000f - Pct(p);

    // ── the round ───────────────────────────────────────────────────────────
    void FixedUpdate()
    {
        var rm = RaceManager.Instance; if (rm == null) return;
        var field = rm.GetActivePlayers();
        foreach (var p in field) if (p != null) S(p);
        if (!rm.IsRacing)
        {
            if (_ran) { foreach (var kv in _s) { RestoreVis(kv.Key, kv.Value); if (kv.Key != null && kv.Key.TryGetComponent<AIPlayer>(out var a)) a.ForceDash = false; } }
            return;
        }
        if (!_ran) { _ran = true; _t = 0f; Debug.Log($"[Knock] start {field.Count} racers"); }
        _t += Time.fixedDeltaTime;
        float now = Time.time;
        if (!crown && !_super && _t >= SUPER_AT)
        {
            _super = true;
            bool ru = Ru;
            UIManager.Instance?.ShowMessage(ru ? "СУПЕР-ФИНАЛ!\nВСЕ УДАРЫ ×1.5" : "SUPER FINAL!\nALL HITS ×1.5", new Color(1f, 0.4f, 0.35f), true);
            Sfx.Play("bonk", 0.7f);
            Debug.Log("[Knock] super final x1.5");
        }
        for (int i = 0; i < field.Count; i++)
        {
            var p = field[i]; if (p == null || !p.isActiveAndEnabled) continue;
            var s = S(p);
            var rb = p.GetComponent<Rigidbody2D>(); if (rb == null) continue;
            Vector2 pos = rb.position;
            // floating down from the lantern after a respawn
            if (now < s.floatUntil && rb.linearVelocity.y < -4.5f) rb.linearVelocity = new Vector2(rb.linearVelocity.x, -4.5f);
            // blast box
            if (pos.x < BX0 || pos.x > BX1 || pos.y < BY0 || pos.y > BY1)
            {
                p.Why = "blast";
                p.Respawn();   // → RaceManager.SurvivalKill → Survive()
                continue;
            }
            // a launch ends when you land (the flight itself carries on until then)
            if (p.TryGetComponent<RacerBody>(out var kb) && now < kb.KnockUntil && now - s.hitT > 0.15f && Grounded(rb)) { kb.KnockUntil = now; kb.ExtVx *= 0.3f; }
            else if (p.isHuman && kb != null && now < kb.KnockUntil && now - s.hitT > 0.3f + s.pct * 0.002f && (pos.x < MAIN_X0 || pos.x > MAIN_X1 || pos.y < MAIN_TOP - 0.5f)) kb.KnockUntil = now;   // stun over past the edge: full air control
            bool atk = Attacking(p, s, now);
            if (atk && !s.wasAtk) s.hit.Clear();
            s.wasAtk = atk;
            if (!atk) continue;
            int dir = p.isHuman ? (int)Mathf.Sign(Mathf.Abs(rb.linearVelocity.x) > 0.5f ? rb.linearVelocity.x : (p.transform.localScale.x >= 0f ? 1f : -1f)) : s.atkDir;
            for (int j = 0; j < field.Count; j++)
            {
                var q = field[j]; if (q == null || q == p || !q.isActiveAndEnabled) continue;
                var qs = S(q);
                if (now < qs.invulUntil || s.hit.Contains(q)) continue;
                Vector2 d = (Vector2)q.transform.position - pos;
                if (Mathf.Abs(d.y) < 1.15f && d.x * dir > -0.35f && Mathf.Abs(d.x) < 1.3f) { s.hit.Add(q); Hit(p, s, q, qs, dir); }
            }
        }
        if (crown) TickCrown(field, now);
        if (PosLog && now >= _posAt)
        {   // review aid ?knockpos=1: positions for the scripted test player (H = human, C = free crown)
            _posAt = now + 0.1f;
            var sb = new System.Text.StringBuilder("[KnockPos]");
            foreach (var p in field) if (p != null && p.isActiveAndEnabled) sb.Append(p.isHuman ? " | H " : $" | {p.name.Replace(' ', '_')} ").Append($"{p.transform.position.x:F1},{p.transform.position.y:F1}");
            if (crown && _holder == null) sb.Append($" | C {_crownFree.x:F1},{_crownFree.y:F1}");
            else if (crown && _holder != null && !_holder.isHuman) sb.Append($" | C {_holder.transform.position.x:F1},{_holder.transform.position.y:F1}");
            Debug.Log(sb.ToString());
        }
    }
    float _posAt;
    static bool PosLog => (Application.absoluteURL ?? "").Contains("knockpos=1");

    bool Attacking(RacePlayer p, St s, float now)
    {
        if (RacerSkill.IsSprinting(p)) return false;   // #14 YUKI: no attacks during the tailwind
        if (p.isHuman) return p.TryGetComponent<PlayerController>(out var pc) && pc.IsDashing;
        return now < s.atkUntil;
    }

    /// plan #14: a hero skill hit (GORO quake) goes through the same %-launch as a dash hit
    public static void SkillHit(RacePlayer att, RacePlayer vic, int dir, float mul)
    {
        var f = Instance; if (f == null || att == null || vic == null) return;
        var v = f.S(vic); if (Time.time < v.invulUntil) return;
        f.Hit(att, f.S(att), vic, v, dir, mul);
    }
    /// plan #14 REN second wind: a bot's dash attack is ready again at once
    public static void SkillRefresh(RacePlayer p)
    {
        var f = Instance; if (f == null || p == null) return;
        var s = f.S(p); s.atkCd = 0f; s.airDash = false;
    }

    void Hit(RacePlayer att, St a, RacePlayer vic, St v, int dir, float mul = 1f)
    {
        float now = Time.time;
        v.pct = Mathf.Min(300f, v.pct + Random.Range(12f, 17f));
        float k = (6f + v.pct * 0.1f) * (_super ? 1.5f : 1f) * mul;
        if (mul == 1f && att.TryGetComponent<RacerBody>(out var wb) && now < wb.ShoveBoostUntil) k *= 1.2f;   // #14 REN second wind
        if (vic.TryGetComponent<RacerSkill>(out var vsk) && vsk.Anchored) k *= 0.5f;                       // #14 GORO anchored
        if (vsk != null) k *= vsk.FragileMul;                                                               // #14 YUKI fragile mid-sprint
        if (crown) k = Mathf.Min(k, 13f);   // the crown round is about the crown, not ring-outs
        float vx = dir * k, vy = 4f + k * 0.6f;
        v.hitT = now;
        if (vic.TryGetComponent<RacerBody>(out var body)) { body.ExtVx = vx; body.KnockUntil = now + 1.6f; body.IntentVx = 0f; }
        if (vic.TryGetComponent<Rigidbody2D>(out var rb)) rb.linearVelocity = new Vector2(vx, vy);
        if (vic.TryGetComponent<PlayerController>(out var pc)) pc.GrantDash();
        v.airDash = false;   // bots: the dash home is back too
        if (vic.TryGetComponent<CharacterRunner>(out var cr)) cr.Hurt(0.4f);
        if (!att.isHuman) a.atkUntil = now;   // the dash stops in the hit
        if (att.TryGetComponent<RacerBody>(out var ab) && !att.isHuman) ab.ExtVx = -dir * 2f;
        if (att.isHuman || vic.isHuman)
        {
            if (att.isHuman) RacerBody.Bonks++; else RacerBody.Bonked++;
            Sfx.PlayPitched("bonk", 0.95f, Mathf.Lerp(1.15f, 0.8f, Mathf.Clamp01(v.pct / 150f)), 0.05f, 0.04f);
            CameraFollow.Instance?.Shake(Mathf.Lerp(0.1f, 0.28f, Mathf.Clamp01(v.pct / 150f)), 0.15f);
            HitStop.Do(Mathf.Lerp(0.04f, 0.09f, Mathf.Clamp01(v.pct / 150f)));
        }
        if (!crown) Pop(vic.transform.position + Vector3.up * 1.2f, $"+{Mathf.RoundToInt(v.pct)}%", PctColor(v.pct));
        else if (_holder == vic && now >= _crownGuard) Pop(vic.transform.position + Vector3.up * 1.6f, Ru ? "КОРОНА!" : "CROWN!", new Color(1f, 0.85f, 0.3f));
        if (crown && _holder == vic && now >= _crownGuard && att.isActiveAndEnabled) GiveCrown(att, vic);
        if (BotLog || att.isHuman || vic.isHuman) Debug.Log($"[Knock] hit {att.name} -> {vic.name} pct={v.pct:F0} k={k:F1}");
    }

    /// RaceManager.SurvivalKill asks: true = the racer stays in (respawned here), false = out.
    public bool Survive(RacePlayer p)
    {
        var s = S(p);
        if (!crown)
        {
            s.lives--;
            Debug.Log($"[Knock] {p.name} lost a life at ({p.transform.position.x:F1},{p.transform.position.y:F1}) pct={s.pct:F0}, {s.lives} left t={_t:F1}");
            if (p.isHuman) { Sfx.Play("death"); Haptics.Buzz(2); }
            if (s.lives <= 0) { RestoreVis(p, s); if (s.tag != null) s.tag.gameObject.SetActive(false); return false; }
        }
        else
        {
            if (_holder == p) { _holder = null; _crownFree = new Vector2(CX, MAIN_TOP + 1.1f); _crownGuard = Time.time + 0.6f; Debug.Log($"[Knock] crown back to the middle ({p.name} fell)"); }
        }
        s.pct = 0f;
        float x = RESPAWN_X[Random.Range(0, RESPAWN_X.Length)];
        p.PlaceAt(new Vector3(x, RESPAWN_Y, 0f));
        if (p.TryGetComponent<RacerBody>(out var body)) { body.ExtVx = 0f; body.IntentVx = 0f; body.KnockUntil = -9f; }
        if (p.TryGetComponent<PlayerController>(out var pc)) { pc.ResetMotion(); pc.GrantDash(); }
        s.invulUntil = Time.time + 2f; s.floatUntil = Time.time + 1.4f; s.airDash = false; s.atkUntil = -9f;
        if (p.TryGetComponent<CharacterRunner>(out var cr)) cr.ResetPose();
        Pop(new Vector3(x, RESPAWN_Y + 1.4f, 0f), crown ? (Ru ? "СНОВА!" : "AGAIN!") : (s.lives == 1 ? (Ru ? "ПОСЛЕДНЯЯ ЖИЗНЬ" : "LAST LIFE") : (Ru ? "−1 ЖИЗНЬ" : "−1 LIFE")), new Color(1f, 0.45f, 0.4f));
        return true;
    }

    // ── crown ─────────────────────────────────────────────────────────────────
    void TickCrown(IReadOnlyList<RacePlayer> field, float now)
    {
        if (_holder != null && (!_holder.isActiveAndEnabled || !Contains(field, _holder))) { _holder = null; _crownFree = new Vector2(CX, MAIN_TOP + 1.1f); }
        if (_holder == null)
        {
            if (now >= _crownGuard)
                foreach (var p in field)
                {
                    if (p == null || !p.isActiveAndEnabled) continue;
                    Vector2 d = (Vector2)p.transform.position - _crownFree;
                    if (Mathf.Abs(d.x) < 0.9f && Mathf.Abs(d.y) < 1.4f) { GiveCrown(p, null); break; }
                }
        }
        else S(_holder).crownT += Time.fixedDeltaTime;
    }
    void GiveCrown(RacePlayer to, RacePlayer from)
    {
        _holder = to; _crownGuard = Time.time + 1.5f;
        if (to.isHuman || (from != null && from.isHuman)) Sfx.Play(to.isHuman ? "coin" : "bonk", 0.8f);
        Debug.Log($"[Knock] crown -> {to.name}{(from != null ? " from " + from.name : "")}");
    }
    static bool Contains(IReadOnlyList<RacePlayer> l, RacePlayer p) { for (int i = 0; i < l.Count; i++) if (l[i] == p) return true; return false; }

    // ── visuals ─────────────────────────────────────────────────────────────
    void LateUpdate()
    {
        float now = Time.time;
        foreach (var kv in _s)
        {
            var p = kv.Key; var s = kv.Value; if (p == null) continue;
            bool alive = p.isActiveAndEnabled && (RaceManager.Instance == null || Contains(RaceManager.Instance.GetActivePlayers(), p));
            var cr = p.GetComponent<CharacterRunner>();
            var sr = cr != null ? cr.BodyRenderer : null;
            if (sr != null)
            {
                bool blinkOff = alive && now < s.invulUntil && Mathf.Repeat(now * 12f, 1f) < 0.4f;
                if (blinkOff != s.hidden) { s.hidden = blinkOff; var c = sr.color; c.a = blinkOff ? 0.25f : 1f; sr.color = c; }
            }
            if (s.tag != null)
            {
                s.tag.gameObject.SetActive(alive && !crown);
                if (alive && !crown)
                {
                    s.tag.transform.position = p.transform.position + new Vector3(0f, -1.25f, 0f);
                    s.tag.text = $"{Mathf.RoundToInt(s.pct)}%";
                    s.tag.color = PctColor(s.pct);
                }
            }
        }
        if (crown && _crownT != null)
        {
            Vector3 at = _holder != null ? _holder.transform.position + new Vector3(0f, 1.35f, 0f) : (Vector3)_crownFree + new Vector3(0f, Mathf.Sin(now * 3f) * 0.12f, 0f);
            _crownT.position = Vector3.Lerp(_crownT.position, at, _holder != null ? 0.6f : 0.25f);
            _crownT.localScale = Vector3.one * (_holder != null ? 0.85f : 1.05f + Mathf.Sin(now * 4f) * 0.05f);
            if (_crownGlow != null) _crownGlow.enabled = _holder == null || Mathf.Repeat(now, 0.5f) < 0.35f;
        }
        UpdateHud();
    }
    void RestoreVis(RacePlayer p, St s)
    {
        if (p == null || !s.hidden) return;
        var cr = p.GetComponent<CharacterRunner>(); var sr = cr != null ? cr.BodyRenderer : null;
        if (sr != null) { var c = sr.color; c.a = 1f; sr.color = c; }
        s.hidden = false;
    }

    static Color PctColor(float pct) => pct < 50f ? Color.Lerp(Color.white, new Color(1f, 0.85f, 0.3f), pct / 50f)
                                      : Color.Lerp(new Color(1f, 0.85f, 0.3f), new Color(1f, 0.25f, 0.2f), Mathf.Clamp01((pct - 50f) / 70f));
    static bool Ru => LocalizationManager.Instance != null && LocalizationManager.Instance.Current == LocalizationManager.Lang.Russian;

    TextMesh MakeTag(RacePlayer p)
    {
        var go = new GameObject("knockPct"); go.transform.SetParent(transform, false);
        var tm = go.AddComponent<TextMesh>();
        var f = UIKit.Font(); tm.font = f; go.GetComponent<MeshRenderer>().sharedMaterial = f.material;
        tm.fontSize = 48; tm.characterSize = 0.07f; tm.anchor = TextAnchor.UpperCenter; tm.alignment = TextAlignment.Center;
        go.GetComponent<MeshRenderer>().sortingOrder = 40;
        return tm;
    }
    void Pop(Vector3 at, string text, Color c)
    {
        var go = new GameObject("knockPop"); go.transform.SetParent(transform, false); go.transform.position = at;
        var tm = go.AddComponent<TextMesh>();
        var f = UIKit.Font(); tm.font = f; go.GetComponent<MeshRenderer>().sharedMaterial = f.material;
        tm.fontSize = 56; tm.characterSize = 0.075f; tm.anchor = TextAnchor.MiddleCenter; tm.text = text; tm.color = c;
        go.GetComponent<MeshRenderer>().sortingOrder = 41;
        go.AddComponent<KnockPop>();
    }
    void Lantern(Vector3 at)
    {
        var go = new GameObject("knockLantern"); go.transform.SetParent(transform, false); go.transform.position = at;
        var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = LanternSprite; sr.sortingOrder = 1;
        var g = Contraption.Part(go.transform, "glow", PowerUp.GlowSprite(), Vector3.zero, new Vector3(3.2f, 3.2f, 1f), 0);
        g.color = new Color(1f, 0.45f, 0.3f, 0.35f);
        // string up into the dark
        var str = Contraption.Part(go.transform, "string", Contraption.Tex(1, 1, (x, y) => Color.white, new Vector2(0.5f, 0f), 1f), new Vector3(0f, 0.7f, 0f), new Vector3(0.05f, 8f, 1f), 0);
        str.color = new Color(0.25f, 0.15f, 0.12f, 0.9f);
    }
    static Sprite _lantern;
    static Sprite LanternSprite => _lantern ??= Contraption.Tex(8, 11, (x, y) =>
    {
        // own pixel art: red paper lantern with gold caps and a warm core
        Color cap = new Color(0.95f, 0.75f, 0.25f), red = new Color(0.86f, 0.18f, 0.16f), dark = new Color(0.55f, 0.08f, 0.1f), core = new Color(1f, 0.6f, 0.3f);
        if (y == 0 || y == 10) return x >= 2 && x <= 5 ? cap : Contraption.C;
        int half = (y == 1 || y == 9) ? 3 : 4;
        if (x < 4 - half || x > 3 + half) return Contraption.C;
        if (y % 3 == 0) return dark;
        return (x >= 3 && x <= 4 && y >= 3 && y <= 7) ? core : red;
    }, new Vector2(0.5f, 0.5f), 7f);

    // ── HUD: one chip per racer along the bottom (name, % + lives / crown seconds) ──
    RectTransform _hud; readonly List<Chip> _chips = new List<Chip>();
    class Chip { public RacePlayer p; public RectTransform rt; public Image bg, rim; public Text name, big; public Image[] lives; public Image crownIcon; public CanvasGroup cg; }
    void BuildHud()
    {
        var go = new GameObject("KnockHud", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        var cv = go.GetComponent<Canvas>(); cv.renderMode = RenderMode.ScreenSpaceOverlay; cv.sortingOrder = 880;
        var sc = go.GetComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920, 1080); sc.matchWidthOrHeight = 1f;
        _hud = go.GetComponent<RectTransform>();
    }
    Chip MakeChip(RacePlayer p, int i)
    {
        var c = new Chip { p = p };
        var go = new GameObject("chip", typeof(RectTransform)); go.transform.SetParent(_hud, false);
        c.rt = go.GetComponent<RectTransform>(); c.rt.anchorMin = c.rt.anchorMax = new Vector2(0.5f, 1f); c.rt.pivot = new Vector2(0.5f, 1f);
        c.rt.sizeDelta = new Vector2(196, 96);
        c.cg = go.AddComponent<CanvasGroup>(); c.cg.blocksRaycasts = false; c.cg.interactable = false;
        c.rim = UIKit.Rounded(go.AddComponent<Image>(), p.isHuman ? UIKit.Pink : new Color(1f, 1f, 1f, 0.16f)); c.rim.raycastTarget = false;
        c.bg = UIKit.Inset(go.transform, "bg", new Color(0.07f, 0.08f, 0.12f, 0.88f), 3f); c.bg.raycastTarget = false;
        c.name = Label(go.transform, new Vector2(0, 30), 20, UIKit.Muted);
        string nm = p.isHuman ? (Ru ? "ТЫ" : "YOU") : PlayerNameTag.NameOf(p.transform);
        if (nm.Length > 11) nm = nm.Substring(0, 10) + ".";
        c.name.text = nm;
        c.big = Label(go.transform, new Vector2(crown ? 16 : 0, -2), 40, Color.white);
        if (crown)
        {
            var ig = new GameObject("crown", typeof(RectTransform)); ig.transform.SetParent(go.transform, false);
            var irt = ig.GetComponent<RectTransform>(); irt.anchoredPosition = new Vector2(-52, -2); irt.sizeDelta = new Vector2(36, 27);
            c.crownIcon = ig.AddComponent<Image>(); c.crownIcon.sprite = TrialCrown.CrownSprite; c.crownIcon.raycastTarget = false;
        }
        else
        {
            c.lives = new Image[LIVES];
            for (int k = 0; k < LIVES; k++)
            {
                var lg = new GameObject("life", typeof(RectTransform)); lg.transform.SetParent(go.transform, false);
                var lrt = lg.GetComponent<RectTransform>(); lrt.anchoredPosition = new Vector2((k - 1) * 22, -34); lrt.sizeDelta = new Vector2(14, 14);
                c.lives[k] = lg.AddComponent<Image>(); c.lives[k].sprite = UIKit.Round(); c.lives[k].raycastTarget = false;
            }
        }
        return c;
    }
    Text Label(Transform parent, Vector2 pos, int size, Color col)
    {
        var go = new GameObject("t", typeof(RectTransform)); go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>(); rt.anchoredPosition = pos; rt.sizeDelta = new Vector2(190, size + 10);
        var t = go.AddComponent<Text>(); t.font = UIKit.Font(); t.fontSize = size; t.color = col; t.alignment = TextAnchor.MiddleCenter; t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        var sh = go.AddComponent<Shadow>(); sh.effectColor = new Color(0f, 0f, 0f, 0.7f); sh.effectDistance = new Vector2(2, -2);
        return t;
    }
    void UpdateHud()
    {
        if (_hud == null) return;
        var rm = RaceManager.Instance;
        bool show = rm != null && (rm.IsRacing || _ran) && UIManager.Instance != null && UIManager.Instance.hudRoot != null && UIManager.Instance.hudRoot.activeInHierarchy;
        _hud.gameObject.SetActive(show);
        if (!show) return;
        while (_chips.Count < _order.Count) _chips.Add(MakeChip(_order[_chips.Count], _chips.Count));
        int n = _chips.Count;
        for (int i = 0; i < n; i++)
        {
            var c = _chips[i]; if (c.p == null) { c.cg.alpha = 0f; continue; }
            var s = _s[c.p];
            c.rt.anchoredPosition = new Vector2((i - (n - 1) * 0.5f) * 210f, -92f);
            bool alive = rm.GetActivePlayers() != null && Contains(rm.GetActivePlayers(), c.p);
            c.cg.alpha = alive ? 1f : 0.45f;
            if (crown)
            {
                c.big.text = $"{s.crownT:F1}";
                bool holds = _holder == c.p;
                c.big.color = holds ? new Color(1f, 0.85f, 0.3f) : Color.white;
                if (c.crownIcon != null) c.crownIcon.color = holds ? Color.white : new Color(1f, 1f, 1f, 0.3f);
            }
            else
            {
                c.big.text = alive ? $"{Mathf.RoundToInt(s.pct)}%" : (Ru ? "ВЫЛЕТ" : "OUT");
                c.big.fontSize = alive ? 40 : 30;
                c.big.color = alive ? PctColor(s.pct) : new Color(1f, 0.45f, 0.4f);
                for (int k = 0; k < LIVES; k++) c.lives[k].color = k < s.lives ? new Color(1f, 0.82f, 0.3f) : new Color(1f, 1f, 1f, 0.15f);
            }
        }
    }

    // ── bots ────────────────────────────────────────────────────────────────
    public static void DriveBot(RacePlayer p, Rigidbody2D rb)
    {
        var f = Instance; if (f == null) return;
        f.Bot(p, rb);
    }

    void Bot(RacePlayer p, Rigidbody2D rb)
    {
        var s = S(p);
        float now = Time.time;
        Vector2 pos = rb.position;
        float feet = pos.y - Contraption.HALF_H;
        float vy = rb.linearVelocity.y, vx = 0f;
        var body = p.GetComponent<RacerBody>();
        var ai = p.GetComponent<AIPlayer>();
        bool grounded = Grounded(rb);
        bool knocked = body != null && now < body.KnockUntil;
        bool onStageX = pos.x > MAIN_X0 + 0.2f && pos.x < MAIN_X1 - 0.2f;
        var field = RaceManager.Instance.GetActivePlayers();
        if (grounded) { s.airDash = false; }
        // hit-stun over and out past the edge → fight back home (the momentum stays, see below)
        if (knocked && now - s.hitT > 0.3f + s.pct * 0.002f && (!onStageX || feet < MAIN_TOP - 0.3f)) { body.KnockUntil = now; knocked = false; }

        if (now < s.atkUntil)
        {   // mid-dash: straight on
            vx = s.atkDir * DASH_V;
        }
        else if (knocked)
        {
            vx = body.ExtVx;
        }
        else if (!grounded && (!onStageX || feet < MAIN_TOP - 0.3f))
        {   // off the temple: steer home, air dash when it pays
            int dir = pos.x < CX ? 1 : -1;
            vx = Mathf.MoveTowards(rb.linearVelocity.x, dir * (RUN + RacerSkill.Sprint(p)), 10f * Time.fixedDeltaTime);   // air control, not a U-turn
            float edge = dir > 0 ? MAIN_X0 : MAIN_X1;
            float gap = Mathf.Abs(edge - pos.x);
            if (!s.airDash && gap > 0.8f && (vy < 1f || feet < MAIN_TOP) && Random.value < Mathf.Lerp(0.05f, 0.25f, s.skill))
            {
                s.airDash = true; s.atkDir = dir; s.atkUntil = now + DASH_T; s.hit.Clear();
                vx = dir * DASH_V; vy = Mathf.Max(vy * 0.5f, 1.5f);
                if (BotLog) Debug.Log($"[KnockBot] {p.name} air dash home gap={gap:F1}");
            }
        }
        else
        {
            if (now > s.retarget || s.tgt == null || !Contains(field, s.tgt) || s.tgt == p) { s.tgt = PickTarget(p, s, field); s.retarget = now + Random.Range(0.6f, 1.3f); }
            Vector2 goal = pos;
            bool holder = crown && _holder == p;
            if (crown && _holder == null) goal = _crownFree;
            else if (holder)
            {   // run from the nearest threat, stay on the temple
                RacePlayer th = null; float bd = 99f;
                foreach (var q in field) if (q != null && q != p) { float d = Vector2.Distance(q.transform.position, pos); if (d < bd) { bd = d; th = q; } }
                float away = th != null ? Mathf.Sign(pos.x - th.transform.position.x) : 1f;
                if (away == 0f) away = 1f;
                float tx = pos.x + away * 6f;
                if (tx < MAIN_X0 + 1.5f || tx > MAIN_X1 - 1.5f) tx = pos.x - away * 8f;   // cornered: break through the other way (hop over)
                goal = new Vector2(tx, pos.y);
                if (th != null && bd < 2.4f && grounded && now > s.dodgeCheck) { s.dodgeCheck = now + 1.2f; if (Random.value < 0.2f + 0.25f * s.skill) vy = V0; }
            }
            else if (s.tgt != null) goal = s.tgt.transform.position;
            float gx = Mathf.Clamp(goal.x, MAIN_X0 + 0.8f, MAIN_X1 - 0.8f);
            float dx = gx - pos.x, dy = goal.y - pos.y;
            if (now < s.windUntil) vx = 0f;   // wind-up: a readable beat before the dash
            else
            {
                vx = Mathf.Abs(dx) > 0.35f ? Mathf.Sign(dx) * (RUN + RacerSkill.Sprint(p)) * (holder ? 0.8f : 1f) : 0f;   // the crown is heavy: its holder runs 20 % slower
                if (grounded && dy > 1.2f && Mathf.Abs(dx) < 3.5f && now > s.jumpCd) { vy = V0; s.jumpCd = now + 0.5f; }   // up to a plank / after a hopper
            }
            // attack
            if (!holder && !RacerSkill.IsSprinting(p) && s.tgt != null && !(crown && _holder != s.tgt && _holder != null) && now > s.atkCd && now >= s.windUntil)
            {
                Vector2 d = (Vector2)s.tgt.transform.position - pos;
                var ts = S(s.tgt);
                bool safe = s.skill < 0.55f || (pos.x + Mathf.Sign(d.x) * 3.2f > MAIN_X0 - 0.5f && pos.x + Mathf.Sign(d.x) * 3.2f < MAIN_X1 + 0.5f);
                if (!grounded && Mathf.Abs(d.x) < 2.4f && Mathf.Abs(d.y) < 1.1f && now >= ts.invulUntil && safe && !s.airDash)
                {   // in the air next to them: dash at once (no wind-up), it's the one air dash
                    s.airDash = true; s.atkDir = d.x >= 0f ? 1 : -1; s.atkUntil = now + DASH_T; s.hit.Clear(); vx = s.atkDir * DASH_V; vy *= 0.5f;
                    s.atkCd = now + Mathf.Lerp(1.6f, 0.75f, s.skill) + Random.Range(0f, 0.6f);
                }
                else if (grounded && Mathf.Abs(d.x) < 2.6f && Mathf.Abs(d.y) < 1.2f && now >= ts.invulUntil && safe)
                {
                    if (s.windUntil < 0f || now > s.windUntil + 0.5f) { s.windUntil = now + WIND * Mathf.Lerp(1.3f, 0.8f, s.skill); s.atkDir = d.x >= 0f ? 1 : -1; vx = 0f; }
                }
            }
            if (s.windUntil > 0f && now >= s.windUntil && now < s.windUntil + 0.05f && now > s.atkCd)
            {
                s.atkUntil = now + DASH_T; s.hit.Clear(); vx = s.atkDir * DASH_V; vy *= 0.5f;
                s.atkCd = now + Mathf.Lerp(1.6f, 0.75f, s.skill) + Random.Range(0f, 0.6f);
                s.windUntil = -9f;
            }
            // dodge an incoming dash with a hop
            if (grounded && now > s.dodgeCheck)
                foreach (var q in field)
                {
                    if (q == null || q == p) continue;
                    var qs = S(q);
                    if (!Attacking(q, qs, now)) continue;
                    float ddx = pos.x - q.transform.position.x;
                    int qd = q.isHuman ? (int)Mathf.Sign(q.GetComponent<Rigidbody2D>().linearVelocity.x) : qs.atkDir;
                    if (Mathf.Abs(ddx) < 3.2f && ddx * qd > 0f && Mathf.Abs(q.transform.position.y - pos.y) < 1f)
                    {
                        s.dodgeCheck = now + 0.7f;
                        if (Random.value < 0.15f + 0.35f * s.skill) { vy = V0; if (BotLog) Debug.Log($"[KnockBot] {p.name} hops over {q.name}'s dash"); }
                        break;
                    }
                }
            // don't run off the edge
            if (grounded && !knocked && ((pos.x < MAIN_X0 + 0.5f && vx < 0f) || (pos.x > MAIN_X1 - 0.5f && vx > 0f)) && now >= s.atkUntil) vx = 0f;
        }
        rb.linearVelocity = new Vector2(vx, vy);
        if (body != null) { body.IntentVx = knocked ? 0f : vx; if (!knocked) body.ExtVx = 0f; }
        if (ai != null) ai.ForceDash = now < s.atkUntil;
        if (Mathf.Abs(vx) > 0.2f) { var sc = p.transform.localScale; float want = Mathf.Abs(sc.x) * Mathf.Sign(vx); if (!Mathf.Approximately(sc.x, want) && p.GetComponent<CharacterRunner>() == null) p.transform.localScale = new Vector3(want, sc.y, sc.z); }
        if (BotLog && Mathf.FloorToInt(now) != Mathf.FloorToInt(now - Time.fixedDeltaTime))
            Debug.Log($"[KnockBot] {p.name} at {pos.x:F1},{pos.y:F1} gr={grounded} kn={knocked} tgt={(s.tgt != null ? s.tgt.name : "-")} pct={s.pct:F0} lives={s.lives}");
    }

    RacePlayer PickTarget(RacePlayer p, St s, IReadOnlyList<RacePlayer> field)
    {
        if (crown && _holder != null && _holder != p) return _holder;
        RacePlayer best = null; float bs = float.MinValue;
        Vector2 me = p.transform.position;
        foreach (var q in field)
        {
            if (q == null || q == p || !q.isActiveAndEnabled) continue;
            Vector2 qp = q.transform.position;
            if (qp.x < MAIN_X0 || qp.x > MAIN_X1 || qp.y < MAIN_TOP - 1f) continue;   // never chase someone off the edge
            var qs = S(q);
            float sc = -Mathf.Abs(qp.x - me.x) - Mathf.Abs(qp.y - me.y) * 1.5f + qs.pct * 0.03f + (q.isHuman ? 2.5f : 0f) + Random.Range(0f, 3f)
                       + (Time.time < qs.invulUntil ? -6f : 0f);
            if (sc > bs) { bs = sc; best = q; }
        }
        return best;
    }
}

/// a "+37%" / "−1 LIFE" number that rises and fades
public class KnockPop : MonoBehaviour
{
    float _t; TextMesh _tm; Color _c;
    void Start() { _tm = GetComponent<TextMesh>(); _c = _tm.color; }
    void Update()
    {
        _t += Time.deltaTime;
        transform.position += Vector3.up * Time.deltaTime * 1.4f;
        float a = Mathf.Clamp01(1.6f - _t * 1.6f);
        _tm.color = new Color(_c.r, _c.g, _c.b, a);
        transform.localScale = Vector3.one * (1f + Mathf.Max(0f, 0.25f - _t) * 2f);
        if (_t > 1.0f) Destroy(gameObject);
    }
}
