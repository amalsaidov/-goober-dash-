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
        _plan = plan;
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
        }
        Debug.Log($"[Net] race {map}: {plan.Count} racers, {humans} humans, my slot {_mySlot}, {puppets} puppets");
        FriendsPanel.Hide();
        RaceManager.Mode = RaceManager.MatchMode.Quick;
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
        _saved.Clear();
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
    const byte F_ACT = 1, F_GND = 2, F_DASH = 4, F_WALL = 8, F_WR = 16, F_HURT = 32;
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
        return f;
    }
    static void WriteBody(ref DataStreamWriter w, Vector2 p, Vector2 v, byte f)
    {
        w.WriteFloat(p.x); w.WriteFloat(p.y);
        w.WriteShort((short)Mathf.Clamp(Mathf.RoundToInt(v.x * 100f), -32000, 32000));
        w.WriteShort((short)Mathf.Clamp(Mathf.RoundToInt(v.y * 100f), -32000, 32000));
        w.WriteByte(f);
    }
    static void ReadBody(ref DataStreamReader r, out Vector2 p, out Vector2 v, out byte f)
    {
        p = new Vector2(r.ReadFloat(), r.ReadFloat());
        v = new Vector2(r.ReadShort() / 100f, r.ReadShort() / 100f);
        f = r.ReadByte();
    }
    static void Body(RacePlayer rp, out Vector2 p, out Vector2 v, out byte f)
    {
        if (rp.TryGetComponent<NetPuppet>(out var np) && np.HasRaw) { p = np.RawP; v = np.RawV; f = np.RawF; return; }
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
            Vector2 p = Vector2.zero, v = Vector2.zero; byte f = 0;
            if (_by[s] != null) Body(_by[s], out p, out v, out f);
            WriteBody(ref w, p, v, f);
        }
    }
    public static void WriteMine(ref DataStreamWriter w)
    {
        var me = _by[_mySlot];
        Body(me, out var p, out var v, out var f);
        WriteBody(ref w, p, v, f);
    }
    public static void OnSnap(ref DataStreamReader r)
    {
        if (_by == null) return;
        int n = r.ReadByte();
        for (int i = 0; i < n; i++)
        {
            int s = r.ReadByte();
            ReadBody(ref r, out var p, out var v, out var f);
            if (r.HasFailedReads) return;
            if (s == _mySlot || s < 0 || s >= _by.Length || _by[s] == null) continue;
            if (_by[s].TryGetComponent<NetPuppet>(out var np)) np.Push(p, v, f);
        }
    }
    public static void OnState(byte hid, ref DataStreamReader r)
    {
        if (_by == null) return;
        ReadBody(ref r, out var p, out var v, out var f);
        if (r.HasFailedReads) return;
        int s = SlotOfHuman(hid);
        if (s >= 0 && _by[s] != null && _by[s].TryGetComponent<NetPuppet>(out var np)) np.Push(p, v, f);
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
    public static void HostGone()
    {
        UIManager.Instance?.ShowMessage(LobbyV2.Ru ? "ХОСТ ВЫШЕЛ" : "THE HOST LEFT", new Color(1f, 0.5f, 0.4f), true);
    }
}
