using System.Collections.Generic;
using Unity.Collections;
using UnityEngine;

/// KRIS 00:31: one race of a friends room. Logical slots 0..N-1: humans first (room order, host = 0), then the host's
/// bots. Every screen maps slots onto its own 32 racers the same way: my slot = my runner, the other humans = the first
/// bots (sorted by name), bot slot s = sortedBots[s-1]. On the host the bots stay AI; everything else is a NetPuppet.
public static class NetRace
{
    public class Slot { public bool human; public byte hid; public string name = ""; public int hero; }
    static List<Slot> _plan;
    static RacePlayer[] _by;
    static int _mySlot = -1;
    public static bool Live => _by != null;
    public static int MySlot => _mySlot;

    struct Saved { public RacePlayer rp; public string tag; public Color col; public int hero; }
    static readonly List<Saved> _saved = new List<Saved>();
    static readonly Color FRIEND = new Color(1f, 0.82f, 0.25f);

    static RacePlayer Me()
    {
        foreach (var p in Object.FindObjectsByType<RacePlayer>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (p.isHuman) return p;
        return null;
    }
    static List<RacePlayer> Bots()
    {
        var l = new List<RacePlayer>();
        foreach (var p in Object.FindObjectsByType<RacePlayer>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (!p.isHuman) l.Add(p);
        l.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
        return l;
    }
    static PlayerNameTag TagOf(RacePlayer rp)
    {
        foreach (var t in Object.FindObjectsByType<PlayerNameTag>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (t.IsFollowing(rp.transform)) return t;
        return null;
    }

    public static List<Slot> HostPlan(List<NetRoom.Member> members)
    {
        var bots = Bots();
        if (Me() == null) return null;
        // human-looking bot nicknames (the solo path gets them in DifficultyManager.Select, which skips them online)
        Repos.Config.GetBotConfig(cfg =>
        {
            var pool = new List<string>(cfg.nicknames);
            foreach (var b in bots)
            {
                string nick = pool.Count > 0 ? pool[Random.Range(0, pool.Count)] : b.name; pool.Remove(nick);
                var tg = TagOf(b); if (tg != null) tg.SetTag(nick, new Color(0.96f, 0.92f, 0.79f));
            }
        });
        int total = 1 + bots.Count, h = Mathf.Min(members.Count, total);
        var plan = new List<Slot>();
        for (int i = 0; i < h; i++) plan.Add(new Slot { human = true, hid = members[i].id, name = members[i].name, hero = members[i].hero });
        for (int s = h; s < total; s++)
        {
            var b = bots[s - 1];
            var cr = b.GetComponent<CharacterRunner>();
            plan.Add(new Slot { human = false, name = PlayerNameTag.NameOf(b.transform), hero = cr != null ? cr.setIndex : 0 });
        }
        return plan;
    }
    public static void WritePlan(ref DataStreamWriter w, string map, List<Slot> plan)
    {
        w.WriteFixedString32(new FixedString32Bytes(map));
        w.WriteByte((byte)plan.Count);
        foreach (var s in plan)
        {
            w.WriteByte(s.human ? (byte)1 : (byte)0); w.WriteByte(s.hid);
            var f = new FixedString32Bytes(); f.CopyFromTruncated(s.name.Length > 14 ? s.name.Substring(0, 14) : s.name);
            w.WriteFixedString32(f); w.WriteByte((byte)s.hero);
        }
    }
    public static List<Slot> ReadPlan(ref DataStreamReader r, out string map)
    {
        map = r.ReadFixedString32().ToString();
        int n = r.ReadByte();
        var plan = new List<Slot>();
        for (int i = 0; i < n; i++) plan.Add(new Slot { human = r.ReadByte() == 1, hid = r.ReadByte(), name = r.ReadFixedString32().ToString(), hero = r.ReadByte() });
        return r.HasFailedReads ? null : plan;
    }

    /// map slots → racers, dress them (friend names/heroes), puppet the remote ones, then start the race like PLAY
    public static void Begin(string map, List<Slot> plan, byte myId)
    {
        Restore();
        var me = Me(); var bots = Bots();
        _mySlot = plan.FindIndex(s => s.human && s.hid == myId);
        if (me == null || _mySlot < 0) { Debug.LogWarning("[Net] no slot for me"); return; }
        int humans = 0; foreach (var s in plan) if (s.human) humans++;
        _plan = plan; AtkSent = AtkGot = HitSent = HitGot = HitFwd = 0; RacerBody.NetShoves = RacerBody.NetShoved = RacerBody.NetStomps = RacerBody.NetStomped = RacerBody.NetPushed = RacerBody.NetBumps = RacerBody.NetMutual = 0; RacerAttack.NetAtkPlayed = RacerAttack.NetHitsSent = RacerAttack.NetHitsTaken = 0;
        _by = new RacePlayer[plan.Count];
        int nextBot = 0;
        for (int s = 0; s < plan.Count; s++)
        {
            if (s == _mySlot) { _by[s] = me; continue; }
            int bi = plan[s].human ? nextBot++ : s - 1;
            if (bi >= 0 && bi < bots.Count) _by[s] = bots[bi];
        }
        bool host = NetRoom.IsHost;
        int puppets = 0;
        for (int s = 0; s < plan.Count; s++)
        {
            var rp = _by[s];
            if (rp == null || s == _mySlot) continue;
            var tag = TagOf(rp); var cr = rp.GetComponent<CharacterRunner>();
            var tm = tag != null ? tag.GetComponent<TextMesh>() : null;
            _saved.Add(new Saved { rp = rp, tag = tm != null ? tm.text : null, col = tm != null ? tm.color : Color.white, hero = cr != null ? cr.setIndex : 0 });
            if (tag != null) tag.SetTag(plan[s].name, plan[s].human ? FRIEND : (tm != null ? tm.color : Color.white));
            if (cr != null && cr.setIndex != plan[s].hero) cr.SetCharacter(plan[s].hero);
            if (!host || plan[s].human) { NetPuppet.Attach(rp); puppets++; }
            if (plan[s].human && rp.TryGetComponent<RacerBody>(out var hb)) hb.NetHuman = true;
        }
        Debug.Log($"[Net] race {map}: {plan.Count} racers, {humans} humans, my slot {_mySlot}, {puppets} puppets");
        FriendsPanel.Hide();
        // the ring (G) and the polygon (T) are sandboxes: only the room's players, no timer, no bots
        RaceManager.Mode = map == "G" || map == "T" ? RaceManager.MatchMode.Training : RaceManager.MatchMode.Quick;
        DefaultLevels.PickedTrial = map;
        MainMenuManager.QuickRace();
    }

    public static void Restore()
    {
        if (_by != null)
            foreach (var rp in _by) if (rp != null && rp.TryGetComponent<NetPuppet>(out var np)) np.Detach();
        foreach (var s in _saved)
        {
            if (s.rp == null) continue;
            var tag = TagOf(s.rp);
            if (tag != null && s.tag != null) tag.SetTag(s.tag, s.col);
            var cr = s.rp.GetComponent<CharacterRunner>();
            if (cr != null && cr.setIndex != s.hero) cr.SetCharacter(s.hero);
        }
        _saved.Clear(); _atkQ.Clear();
        _by = null; _plan = null; _mySlot = -1;
    }

    public static int SlotOf(RacePlayer p)
    {
        if (_by == null) return -1;
        for (int i = 0; i < _by.Length; i++) if (_by[i] == p) return i;
        return -1;
    }
    static int SlotOfHuman(byte hid) => _plan == null ? -1 : _plan.FindIndex(s => s.human && s.hid == hid);

    // ── state encoding: pos 2×float, vel 2×short (1/100), flags ──────────
    const byte F_ACT = 1, F_GND = 2, F_DASH = 4, F_WALL = 8, F_WR = 16, F_HURT = 32, F_SHIELD = 64, F_PUSH = 128;
    static byte Flags(RacePlayer rp)
    {
        byte f = 0;
        if (rp.gameObject.activeInHierarchy) f |= F_ACT;
        if (Time.time - rp.lastRespawnTime < 0.3f) f |= F_HURT;
        if (rp.TryGetComponent<PlayerController>(out var pc) && pc.enabled)
        {
            if (pc.IsGrounded) f |= F_GND; if (pc.IsDashing) f |= F_DASH;
            if (pc.IsWallSliding) { f |= F_WALL; if (pc.WallDir > 0) f |= F_WR; }
        }
        else if (rp.TryGetComponent<AIPlayer>(out var ai))
        {
            if (ai.IsGrounded) f |= F_GND; if (ai.IsDashing) f |= F_DASH;
        }
        if (rp.TryGetComponent<RacerBuffs>(out var bf) && bf.Shielded) f |= F_SHIELD;
        if (rp.TryGetComponent<RacerBody>(out var bd) && Time.time - bd.NetPushT < 0.12f) f |= F_PUSH;
        return f;
    }
    static void WriteBody(ref DataStreamWriter w, Vector2 p, Vector2 v, byte f, byte wp)
    {
        w.WriteFloat(p.x); w.WriteFloat(p.y);
        w.WriteShort((short)Mathf.Clamp(Mathf.RoundToInt(v.x * 100f), -32000, 32000));
        w.WriteShort((short)Mathf.Clamp(Mathf.RoundToInt(v.y * 100f), -32000, 32000));
        w.WriteByte(f); w.WriteByte(wp);
    }
    static void ReadBody(ref DataStreamReader r, out Vector2 p, out Vector2 v, out byte f, out byte wp)
    {
        p = new Vector2(r.ReadFloat(), r.ReadFloat());
        v = new Vector2(r.ReadShort() / 100f, r.ReadShort() / 100f);
        f = r.ReadByte(); wp = r.ReadByte();
    }
    static void Body(RacePlayer rp, out Vector2 p, out Vector2 v, out byte f, out byte wp)
    {
        wp = 0;
        if (rp.TryGetComponent<NetPuppet>(out var np) && np.HasRaw) { p = np.RawP; v = np.RawV; f = np.RawF; wp = np.RawW; return; }
        if (rp.TryGetComponent<RacerAttack>(out var ra)) wp = ra.NetWeaponByte;
        p = rp.transform.position;
        var rb = rp.GetComponent<Rigidbody2D>();
        v = rb != null ? rb.linearVelocity : Vector2.zero;
        f = Flags(rp);
    }

    public static void WriteSnap(ref DataStreamWriter w)
    {
        w.WriteByte((byte)_by.Length);
        for (int s = 0; s < _by.Length; s++)
        {
            w.WriteByte((byte)s);
            Vector2 p = Vector2.zero, v = Vector2.zero; byte f = 0, wp = 0;
            if (_by[s] != null) Body(_by[s], out p, out v, out f, out wp);
            WriteBody(ref w, p, v, f, wp);
        }
    }
    public static void WriteMine(ref DataStreamWriter w)
    {
        var me = _by[_mySlot];
        Body(me, out var p, out var v, out var f, out var wp);
        WriteBody(ref w, p, v, f, wp);
    }
    public static void OnSnap(ref DataStreamReader r)
    {
        if (_by == null) return;
        int n = r.ReadByte();
        for (int i = 0; i < n; i++)
        {
            int s = r.ReadByte();
            ReadBody(ref r, out var p, out var v, out var f, out var wp);
            if (r.HasFailedReads) return;
            if (s == _mySlot || s < 0 || s >= _by.Length || _by[s] == null) continue;
            if (_by[s].TryGetComponent<NetPuppet>(out var np)) np.Push(p, v, f, wp);
        }
    }
    public static void OnState(byte hid, ref DataStreamReader r)
    {
        if (_by == null) return;
        ReadBody(ref r, out var p, out var v, out var f, out var wp);
        if (r.HasFailedReads) return;
        int s = SlotOfHuman(hid);
        if (s >= 0 && _by[s] != null && _by[s].TryGetComponent<NetPuppet>(out var np)) np.Push(p, v, f, wp);
    }
    public static void OnHumanFinished(byte hid)
    {
        int s = SlotOfHuman(hid);
        if (s >= 0 && _by != null && _by[s] != null) RaceManager.Instance?.PlayerFinished(_by[s]);
    }
    public static void OnSlotFinished(int s)
    {
        if (_by == null || s == _mySlot || s < 0 || s >= _by.Length || _by[s] == null) return;
        RaceManager.Instance?.PlayerFinished(_by[s]);
    }
    // ── combat (KRIS 12-29 20:5x) ─────────────────────────────────────────
    // Every racer has ONE owner screen (a human = his own, a bot = the host). The owner runs the real attack and decides its hits.
    // ATK (unreliable): "slot s started move op/a" → the other screens replay it on the puppet, late by the puppet's own delay.
    // HIT (reliable): attacker's screen → host → the victim's owner, who applies shield / knockback / hurt on the real body.
    /// this racer is one of the room's players (mine or a friend's) in the live race
    public static bool IsHumanRacer(RacePlayer p) { int s = SlotOf(p); return s >= 0 && _plan != null && s < _plan.Count && _plan[s].human; }
    public static bool IsPuppet(Component c) => c != null && c.TryGetComponent<NetPuppet>(out _);
    public static int SlotOfHid(byte hid) => SlotOfHuman(hid);
    /// host: the room member who owns slot s (0 = the host himself / a host bot)
    public static byte OwnerHid(int s) => _plan != null && s >= 0 && s < _plan.Count && _plan[s].human ? _plan[s].hid : (byte)0;
    struct QA { public float t; public int s, op, a, dir, wk; public bool ch; }
    static readonly List<QA> _atkQ = new List<QA>();
    public static int AtkSent, AtkGot, HitSent, HitGot, HitFwd;
    static bool _nlog, _nlogRead;
    static float _teleAt;
    static bool NLog { get { if (!_nlogRead) { _nlogRead = true; var u = Application.absoluteURL ?? ""; _nlog = u.Contains("netlog=1") || u.Contains("atklog=1"); } return _nlog; } }

    public static void SendAtk(RacerAttack a, int op, int arg, int dir, bool chained, int wk)
    {
        if (_by == null || a == null) return;
        int s = SlotOf(a.GetComponent<RacePlayer>()); if (s < 0) return;
        AtkSent++;
        NetRoom.SendAtk((byte)s, (byte)op, (byte)arg, (byte)((dir > 0 ? 1 : 0) | (chained ? 2 : 0)), (byte)(wk + 1));
        if (NLog) Debug.Log($"[Net] ATK-SEND slot={s} op={op} a={arg} dir={dir} wk={wk}");
    }
    public static void OnAtk(int s, int op, int a, int fl, int wk1)
    {
        if (_by == null || s == _mySlot || s < 0 || s >= _by.Length || _by[s] == null) return;
        AtkGot++;
        _atkQ.Add(new QA { t = Time.unscaledTime + NetPuppet.DELAY, s = s, op = op, a = a, dir = (fl & 1) != 0 ? 1 : -1, ch = (fl & 2) != 0, wk = wk1 - 1 });
    }
    /// NetRoom.Update: play the queued moves whose (delayed) time has come
    public static void Tick()
    {
        if (_by == null) return;
        float now = Time.unscaledTime;
        if (NLog && now >= _teleAt && _plan != null)
        {   // review aid ?netlog=1: twice a second where THIS screen sees every human (the room test compares the two screens)
            _teleAt = now + 0.5f;
            var sb = new System.Text.StringBuilder("[NetT] me=" + _mySlot);
            for (int s = 0; s < _plan.Count && s < _by.Length; s++)
            {
                if (!_plan[s].human || _by[s] == null) continue;
                var tp = _by[s].transform.position; var ra = _by[s].GetComponent<RacerAttack>();
                sb.Append($" | {s}:{tp.x:F2},{tp.y:F2},w{(ra != null ? ra.WeaponKind : -1)},{(ra != null ? ra.DebugPh : "-")}");
            }
            sb.Append($" | atk {AtkSent}/{AtkGot} hit {HitSent}/{HitGot} fwd {HitFwd} played {RacerAttack.NetAtkPlayed}");
            sb.Append($" | body sh {RacerBody.NetShoves}/{RacerBody.NetShoved} st {RacerBody.NetStomps}/{RacerBody.NetStomped} push {RacerBody.NetPushed} bump {RacerBody.NetBumps} mut {RacerBody.NetMutual}");
            Debug.Log(sb.ToString());
        }
        if (_atkQ.Count == 0) return;
        for (int i = 0; i < _atkQ.Count; i++)
        {
            var q = _atkQ[i]; if (q.t > now) continue;
            _atkQ.RemoveAt(i--);
            var rp = q.s < _by.Length ? _by[q.s] : null;
            if (rp != null && IsPuppet(rp) && rp.TryGetComponent<RacerAttack>(out var ra)) ra.NetBegin(q.op, q.a, q.dir, q.ch, q.wk);
        }
    }
    public static void SendHit(RacerBody att, RacerBody vic, float kbx, float vy, bool sharp, float max, int kind, float hurt, bool stA, bool stB)
    {
        if (_by == null || att == null || vic == null) return;
        int sa = SlotOf(att.GetComponent<RacePlayer>()), sv = SlotOf(vic.GetComponent<RacePlayer>());
        if (sa < 0 || sv < 0) return;
        HitSent++;
        var h = new Hit { a = (byte)sa, v = (byte)sv, kbx = kbx, vy = vy, max = max, hurt = hurt, kind = (byte)kind, fl = (byte)((sharp ? 1 : 0) | (stA ? 2 : 0) | (stB ? 4 : 0)) };
        NetRoom.SendHit(h);
        if (NLog) Debug.Log($"[Net] HIT-SEND {att.name}({sa}) -> {vic.name}({sv}) kind={kind} kb={kbx:F1} vy={vy:F1}");
    }
    public struct Hit { public byte a, v, kind, fl; public float kbx, vy, max, hurt; }
    public static void WriteHit(ref DataStreamWriter w, Hit h)
    {
        w.WriteByte(h.a); w.WriteByte(h.v); w.WriteByte(h.kind); w.WriteByte(h.fl);
        w.WriteShort((short)Mathf.Clamp(Mathf.RoundToInt(h.kbx * 100f), -32000, 32000)); w.WriteShort((short)Mathf.Clamp(Mathf.RoundToInt(h.vy * 100f), -32000, 32000));
        w.WriteByte((byte)Mathf.Clamp(Mathf.RoundToInt(h.max * 4f), 0, 255)); w.WriteByte((byte)Mathf.Clamp(Mathf.RoundToInt(h.hurt * 100f), 0, 255));
    }
    public static bool ReadHit(ref DataStreamReader r, out Hit h)
    {
        h = new Hit { a = r.ReadByte(), v = r.ReadByte(), kind = r.ReadByte(), fl = r.ReadByte(), kbx = r.ReadShort() / 100f, vy = r.ReadShort() / 100f, max = r.ReadByte() / 4f, hurt = r.ReadByte() / 100f };
        return !r.HasFailedReads;
    }
    /// a hit arrived for slot h.v. true = it was for a racer of THIS screen and was applied; false = not mine (the host forwards it)
    public static bool OnHit(Hit h)
    {
        if (_by == null || h.v >= _by.Length || _by[h.v] == null) return true;
        var vic = _by[h.v];
        if (IsPuppet(vic)) return false;
        HitGot++;
        var att = h.a < _by.Length && _by[h.a] != null ? _by[h.a].GetComponent<RacerBody>() : null;
        RacerAttack.NetApply(att, vic.GetComponent<RacerBody>(), h.kbx, h.vy, (h.fl & 1) != 0, h.max, h.kind, h.hurt, (h.fl & 2) != 0, (h.fl & 4) != 0);
        return true;
    }

    public static void HostGone()
    {
        UIManager.Instance?.ShowMessage(LobbyV2.Ru ? "ХОСТ ВЫШЕЛ" : "THE HOST LEFT", new Color(1f, 0.5f, 0.4f), true);
    }
}
