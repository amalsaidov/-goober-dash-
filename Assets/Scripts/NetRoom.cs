using System;
using System.Collections;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Networking.Transport;
using Unity.Networking.Transport.Relay;
using UnityEngine;
using UnityEngine.Networking;

/// KRIS 00:31/00:44: play with friends ONLINE. A room = one Unity Relay allocation (WSS, works in the browser); the room
/// code IS the Relay join code (6 chars), the link = live URL + ?room=CODE. Own tiny protocol over Unity Transport
/// (no NGO objects): the host simulates the bots and the race, everybody sends their own runner, the host relays
/// a snapshot of all 32 racers 15× a second; finishes go through the host so every screen gets the same order.
/// Anonymous sign-in over REST (no services SDK). Up to 8 humans, the rest of the 32 are the host's bots.
public class NetRoom : MonoBehaviour
{
    const string PROJECT = "89302aed-7034-4cfd-88ac-70079a2f95e5";
    const string AUTH = "https://player-auth.services.api.unity.com/v1/authentication/anonymous";
    const string RELAY = "https://relay-allocations.services.api.unity.com/v1/";
    public const int MAX = 8;
    const float SEND_DT = 1f / 15f;

    public enum St { Off, Busy, Room, Failed }
    public static NetRoom I;
    public static St State => I == null ? St.Off : I._st;
    public static bool InRoom => State == St.Room;
    public static bool IsHost => I != null && I._host && I._st == St.Room;
    /// the race started from the room is on (from START until everybody is back in the room)
    public static bool InRace => I != null && I._race;
    public static string Code => I != null ? I._code : "";
    public static string Error => I != null ? I._err : "";
    public static byte MyId => I != null ? I._myId : (byte)0;
    /// map of the next room race (host picks, synced with the roster)
    public static string MapTrial = "M";
    /// KRIS 12-28 launch set: the race maps (the archived ones left the room list)
    public static readonly string[] MAPS = { "M", "C", "R", "O", "G", "T" };   // + the ring and the polygon: only the players, no bots
    public static event Action Changed;

    public class Member { public byte id; public string name = ""; public int hero; public NetworkConnection conn; public bool ready; public float seen; }
    public static readonly List<Member> Members = new List<Member>();

    St _st; bool _host, _race; string _code = "", _err = ""; byte _myId; byte _nextId = 1;
    NetworkDriver _drv; NetworkPipeline _rel; NetworkConnection _toHost; bool _drvOn;
    readonly List<NetworkConnection> _pending = new List<NetworkConnection>();
    string _token;
    float _sendAt, _helloAt, _pingAt, _hostSeen;
    bool _go;

    // ── message ids ───────────────────────────────────────────────────────
    const byte HELLO = 1, ROSTER = 2, START = 3, STATE = 4, SNAP = 5, FIN = 6, READY = 7, GO = 8, BYE = 9, ATK = 10, HIT = 11, END = 12, PING = 13;
    /// silence limits: a closed tab / a frozen phone is noticed in seconds, not after the transport's 30 s
    const float GUEST_SILENT = 10f, HOST_SILENT = 12f;
    /// KRIS 12-29 20:5x: both sides must run the same build (state / attack messages changed) — checked in HELLO and ROSTER
    const byte PROTO = 2;

    static void Fire() { try { Changed?.Invoke(); } catch (Exception e) { Debug.LogException(e); } }
    static NetRoom Ensure()
    {
        if (I == null) { var go = new GameObject("NetRoom"); DontDestroyOnLoad(go); I = go.AddComponent<NetRoom>(); }
        return I;
    }

    // ── public API ────────────────────────────────────────────────────────
    public static void Create() { var n = Ensure(); if (n._st == St.Busy || n._st == St.Room) return; n.StartCoroutine(n.HostRoutine()); }
    public static void Join(string code)
    {
        code = (code ?? "").Trim().ToUpperInvariant();
        var n = Ensure(); if (n._st == St.Busy || n._st == St.Room) return;
        n.StartCoroutine(n.JoinRoutine(code));
    }
    public static void Leave()
    {
        if (I == null) return;
        if (I._race) NetRace.Restore();
        I.Shutdown("");
        Fire();
    }
    public static void SetMap(string t)
    {
        if (!IsHost) return;
        MapTrial = t; I.BroadcastRoster(); Fire();
    }
    public static string Link => "https://amalsaidov.github.io/goober-dash-web/?room=" + Code;

    /// ?room=CODE in the page URL (null when absent)
    public static string UrlRoom()
    {
        var u = Application.absoluteURL ?? ""; int i = u.IndexOf("room=");
        if (i < 0) return null;
        string v = u.Substring(i + 5); int amp = v.IndexOfAny(new[] { '&', '#' }); if (amp >= 0) v = v.Substring(0, amp);
        v = v.Trim().ToUpperInvariant();
        return v.Length >= 4 && v.Length <= 10 ? v : null;
    }
    static bool _linkUsed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (BotSim.Active || _linkUsed) return;
        if (GameObject.Find("GameCanvas") == null) return;
        var u = Application.absoluteURL ?? "";
        if (UrlRoom() != null || u.Contains("nethost=1")) Ensure().StartCoroutine(I.LinkRoutine());
        // review aid: ?nethost=1&netstart=K opens a room and auto-STARTs once K players are in
        int ns = u.IndexOf("netstart="); if (ns >= 0 && ns + 9 < u.Length) int.TryParse(u.Substring(ns + 9, 1), out _autoStart);
        _endAfter = UrlNum(u, "netend="); _rematches = (int)UrlNum(u, "netrematch=");   // review aids: the host returns to the room N s after GO, then STARTs again K times
        int nm = u.IndexOf("nmp="); if (nm >= 0 && nm + 4 < u.Length) MapTrial = u.Substring(nm + 4, 1).ToUpperInvariant();   // review aid: the room's first map
    }
    /// opening a room link: once the lobby is up (after the first-run hero pick), open the friends room and join
    IEnumerator LinkRoutine()
    {
        float shown = 0f;
        while (shown < 1.2f)
        {
            yield return null;
            var ui = UIManager.Instance;
            bool menu = ui != null && ui.mainMenuPanel != null && ui.mainMenuPanel.activeInHierarchy && !Onboarding.Open && SplashController.Done;
            shown = menu ? shown + Time.unscaledDeltaTime : 0f;
        }
        if ((Application.absoluteURL ?? "").Contains("nethost=1") && UrlRoom() == null) { _linkUsed = true; FriendsPanel.Show(); Create(); }
        else OpenFromLink();
    }
    static int _autoStart, _autoStart0, _rematches; static float _endAfter, _goT = -1f, _restartAt = -1f;
    static float UrlNum(string u, string key)
    {
        int i = u.IndexOf(key); if (i < 0) return 0f;
        string v = u.Substring(i + key.Length); int e = v.IndexOfAny(new[] { '&', '#' }); if (e >= 0) v = v.Substring(0, e);
        return float.TryParse(v, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var f) ? f : 0f;
    }
    public static void OpenFromLink()
    {
        if (_linkUsed) return;
        string c = UrlRoom(); if (c == null) return;
        _linkUsed = true;
        Debug.Log("[Net] room link " + c);
        FriendsPanel.Show();
        Join(c);
    }

    // ── REST ──────────────────────────────────────────────────────────────
    [Serializable] class AuthResp { public string idToken; }
    [Serializable] class Ep { public string connectionType; public string host; public int port; }
    [Serializable] class Alloc { public string allocationId; public string allocationIdBytes; public string connectionData; public string hostConnectionData; public string key; public Ep[] serverEndpoints; }
    [Serializable] class AllocData { public Alloc allocation; public string joinCode; }
    [Serializable] class AllocResp { public AllocData data; }

    string _resp; long _code0;
    IEnumerator Post(string url, string body, bool auth)
    {
        _resp = null; _code0 = 0;
        using (var rq = new UnityWebRequest(url, "POST"))
        {
            rq.uploadHandler = new UploadHandlerRaw(System.Text.Encoding.UTF8.GetBytes(body));
            rq.downloadHandler = new DownloadHandlerBuffer();
            rq.SetRequestHeader("Content-Type", "application/json");
            rq.SetRequestHeader("ProjectId", PROJECT);
            if (auth && _token != null) rq.SetRequestHeader("Authorization", "Bearer " + _token);
            rq.timeout = 15;
            yield return rq.SendWebRequest();
            _code0 = rq.responseCode;
            if (rq.result == UnityWebRequest.Result.Success) _resp = rq.downloadHandler.text;
            else Debug.LogWarning($"[Net] {url.Substring(url.LastIndexOf('/') + 1)} -> {rq.responseCode} {rq.error} {(rq.downloadHandler != null ? rq.downloadHandler.text : "")}");
        }
    }
    IEnumerator SignIn()
    {
        if (_token != null) yield break;
        yield return Post(AUTH, "{}", false);
        if (_resp != null) { var a = JsonUtility.FromJson<AuthResp>(_resp); _token = a != null ? a.idToken : null; }
    }
    static string Region()
    {
        // nearest Relay region by the player's UTC offset (Bangkok +7 → Singapore); hosts pick, guests follow the host
        float h = TzHours();
        if (h >= 4.5f && h < 8.5f) return h < 6f ? "asia-south1" : "asia-southeast1";
        if (h >= 8.5f && h < 10f) return "asia-northeast1";
        if (h >= 10f) return "australia-southeast1";
        if (h >= 2.5f) return "europe-central2";
        if (h >= -1f) return "europe-west4";
        if (h >= -4f) return "southamerica-east1";
        if (h >= -6f) return "us-east1";
        return "us-central1";
    }
#if UNITY_WEBGL && !UNITY_EDITOR
    [System.Runtime.InteropServices.DllImport("__Internal")] static extern int NR_TzMinutes();
    [System.Runtime.InteropServices.DllImport("__Internal")] static extern int NR_Copy(string s);
    static float TzHours() { try { return NR_TzMinutes() / 60f; } catch { return 7f; } }
    public static bool CopyText(string s) { try { return NR_Copy(s) == 1; } catch { GUIUtility.systemCopyBuffer = s; return false; } }
#else
    static float TzHours() => (float)TimeZoneInfo.Local.GetUtcOffset(DateTime.Now).TotalHours;
    public static bool CopyText(string s) { GUIUtility.systemCopyBuffer = s; return true; }
#endif

    static byte[] B64(string s) => string.IsNullOrEmpty(s) ? new byte[0] : Convert.FromBase64String(s);
    static Ep Wss(Alloc a)
    {
        if (a == null || a.serverEndpoints == null) return null;
        foreach (var e in a.serverEndpoints) if (e != null && e.connectionType == "wss") return e;
        return null;
    }

    void Fail(string ru, string en)
    {
        _err = LobbyV2.Ru ? ru : en;
        bool wasRace = _race;
        Shutdown(_err);
        _st = St.Failed;
        Debug.LogWarning("[Net] failed: " + en);
        // KRIS 12-29 20:5x: the room died mid-race — out of the frozen race, puppets become bots again, the room screen says why
        if (NetRace.Live) NetRace.Restore();
        if (wasRace && RaceManager.Instance != null)
        {
            bool test = TestMenu.ReturnHere;
            RaceManager.Instance.ReturnToMainMenu();
            if (!test) FriendsPanel.Show();
        }
        Fire();
    }

    IEnumerator HostRoutine()
    {
        _st = St.Busy; _err = ""; _host = true; Fire();
        yield return SignIn();
        if (_token == null) { Fail("Нет связи с сервером", "Can't reach the server"); yield break; }
        string reg = Region();
        yield return Post(RELAY + "allocate", "{\"maxConnections\":" + (MAX - 1) + ",\"region\":\"" + reg + "\"}", true);
        if (_resp == null) yield return Post(RELAY + "allocate", "{\"maxConnections\":" + (MAX - 1) + "}", true);
        if (_resp == null) { Fail("Сервер комнат не ответил", "The room server didn't answer"); yield break; }
        var al = JsonUtility.FromJson<AllocResp>(_resp)?.data?.allocation;
        var ep = Wss(al);
        if (ep == null) { Fail("Сервер комнат не ответил", "The room server didn't answer"); yield break; }
        var aid = B64(al.allocationIdBytes); var cd = B64(al.connectionData); var key = B64(al.key);
        var rsd = new RelayServerData(ep.host, (ushort)ep.port, aid, cd, cd, key, true, true);
        if (!MakeDriver(ref rsd)) { Fail("Не удалось открыть комнату", "Couldn't open the room"); yield break; }
        if (_drv.Bind(NetworkEndpoint.AnyIpv4) != 0) { Fail("Не удалось открыть комнату", "Couldn't open the room"); yield break; }
        float t = 0f;
        while (_drv.GetRelayConnectionStatus() != RelayConnectionStatus.Established && t < 12f) { _drv.ScheduleUpdate().Complete(); t += Time.unscaledDeltaTime; yield return null; }
        if (_drv.GetRelayConnectionStatus() != RelayConnectionStatus.Established) { Fail("Сервер комнат не ответил", "The room server didn't answer"); yield break; }
        if (_drv.Listen() != 0) { Fail("Не удалось открыть комнату", "Couldn't open the room"); yield break; }
        yield return Post(RELAY + "joincode", "{\"allocationId\":\"" + al.allocationId + "\"}", true);
        var jc = _resp != null ? JsonUtility.FromJson<AllocResp>(_resp)?.data?.joinCode : null;
        if (string.IsNullOrEmpty(jc)) { Fail("Не удалось получить код", "Couldn't get a room code"); yield break; }
        _code = jc.ToUpperInvariant(); _myId = 0; _nextId = 1;
        Members.Clear();
        Members.Add(new Member { id = 0, name = Nick(), hero = Hero(), conn = default });
        _st = St.Room;
        Debug.Log($"[Net] hosting room {_code} region {reg}");
        Fire();
    }

    IEnumerator JoinRoutine(string code)
    {
        _st = St.Busy; _err = ""; _host = false; Fire();
        if (code.Length < 4) { Fail("Неверный код комнаты", "Wrong room code"); yield break; }
        yield return SignIn();
        if (_token == null) { Fail("Нет связи с сервером", "Can't reach the server"); yield break; }
        yield return Post(RELAY + "join", "{\"joinCode\":\"" + code + "\"}", true);
        if (_resp == null) { Fail(_code0 == 404 || _code0 == 400 ? "Комната не найдена — проверь код" : "Сервер комнат не ответил", _code0 == 404 || _code0 == 400 ? "Room not found — check the code" : "The room server didn't answer"); yield break; }
        var al = JsonUtility.FromJson<AllocResp>(_resp)?.data?.allocation;
        var ep = Wss(al);
        if (ep == null) { Fail("Сервер комнат не ответил", "The room server didn't answer"); yield break; }
        var rsd = new RelayServerData(ep.host, (ushort)ep.port, B64(al.allocationIdBytes), B64(al.connectionData), B64(al.hostConnectionData), B64(al.key), true, true);
        if (!MakeDriver(ref rsd)) { Fail("Не удалось войти", "Couldn't join"); yield break; }
        if (_drv.Bind(NetworkEndpoint.AnyIpv4) != 0) { Fail("Не удалось войти", "Couldn't join"); yield break; }
        _toHost = _drv.Connect(rsd.Endpoint);
        _code = code;
        float t = 0f;
        while (_st == St.Busy && t < 15f) { t += Time.unscaledDeltaTime; yield return null; }   // Update pumps the driver; ROSTER flips us to Room
        if (_st == St.Busy) Fail("Комната не отвечает", "The room doesn't answer");
    }

    bool MakeDriver(ref RelayServerData rsd)
    {
        try
        {
            var s = new NetworkSettings();
            s.WithRelayParameters(ref rsd);
            _drv = NetworkDriver.Create(new WebSocketNetworkInterface(), s);
            _rel = _drv.CreatePipeline(typeof(ReliableSequencedPipelineStage));
            _drvOn = true;
            return true;
        }
        catch (Exception e) { Debug.LogException(e); return false; }
    }

    void Shutdown(string why)
    {
        try
        {
            if (_drvOn && _drv.IsCreated)
            {
                if (_host) { foreach (var m in Members) if (m.id != 0 && m.conn.IsCreated) Send(m.conn, true, BYE, (ref DataStreamWriter w) => { }); }
                else if (_toHost.IsCreated) Send(_toHost, true, BYE, (ref DataStreamWriter w) => { });
                _drv.ScheduleUpdate().Complete();
                _drv.Dispose();
            }
        }
        catch (Exception e) { Debug.LogWarning("[Net] shutdown " + e.Message); }
        _drvOn = false; _pending.Clear(); _toHost = default;
        Members.Clear(); _code = ""; _st = St.Off; _race = false; _go = false;
        if (!string.IsNullOrEmpty(why)) _err = why;
    }

    void OnDestroy() { if (I == this) { Shutdown(""); I = null; } }
    void OnApplicationQuit() { Shutdown(""); }

    static string Nick() { var n = ProfilePanel.Nick ?? "Player"; return n.Length > 16 ? n.Substring(0, 16) : n; }
    static int Hero() => Mathf.Max(0, CharacterRunner.PlayerChoice) % CharacterRunner.SETS.Length;

    // ── send helpers ──────────────────────────────────────────────────────
    delegate void W(ref DataStreamWriter w);
    void Send(NetworkConnection c, bool reliable, byte type, W body)
    {
        if (!_drvOn || !c.IsCreated) return;
        int st = reliable ? _drv.BeginSend(_rel, c, out var w) : _drv.BeginSend(c, out w);
        if (st != 0) return;
        w.WriteByte(type);
        body(ref w);
        if (w.HasFailedWrites) { _drv.AbortSend(w); Debug.LogWarning("[Net] message too big " + type); return; }
        _drv.EndSend(w);
    }
    void ToAll(bool reliable, byte type, W body)
    {
        foreach (var m in Members) if (m.id != 0 && m.conn.IsCreated) Send(m.conn, reliable, type, body);
    }

    void BroadcastRoster()
    {
        if (!_host) return;
        foreach (var m in Members)
        {
            if (m.id == 0 || !m.conn.IsCreated) continue;
            byte you = m.id;
            Send(m.conn, true, ROSTER, (ref DataStreamWriter w) =>
            {
                w.WriteByte(you); w.WriteFixedString32(new FixedString32Bytes(MapTrial)); w.WriteByte((byte)Members.Count);
                foreach (var q in Members) { w.WriteByte(q.id); w.WriteFixedString64(Fs(q.name)); w.WriteByte((byte)q.hero); }
                w.WriteByte(PROTO);
            });
        }
    }
    static FixedString64Bytes Fs(string s)
    {
        var f = new FixedString64Bytes();
        if (s == null) return f;
        if (s.Length > 20) s = s.Substring(0, 20);
        f.CopyFromTruncated(s);
        return f;
    }

    // ── pump ──────────────────────────────────────────────────────────────
    void Update()
    {
        if (!_drvOn || !_drv.IsCreated) return;
        _drv.ScheduleUpdate().Complete();
        if (_host) HostPump(); else ClientPump();
        if (_race) NetRace.Tick();
        if (_st == St.Room && !_race && Time.unscaledTime >= _pingAt)
        {   // heartbeat while nobody races (in a race the state / snapshot stream is the heartbeat)
            _pingAt = Time.unscaledTime + 1f;
            if (_host) ToAll(false, PING, (ref DataStreamWriter w) => { }); else Send(_toHost, false, PING, (ref DataStreamWriter w) => { });
        }
        if (!_host && _st == St.Room && _hostSeen > 0f && Time.unscaledTime - _hostSeen > HOST_SILENT)
        {
            Debug.Log("[Net] host silent");
            if (_race) NetRace.HostGone();
            Fail("Хост не отвечает — комната закрыта", "The host doesn't answer — the room is closed"); return;
        }
        if (_autoStart > 1 && _host && _st == St.Room && !_race && Members.Count >= _autoStart && Time.unscaledTime >= _restartAt) { _autoStart0 = _autoStart; _autoStart = 0; StartRace(); }
        if (_host && _race && _endAfter > 0f && _goT > 0f && Time.unscaledTime - _goT >= _endAfter)
        {
            _goT = -1f; Debug.Log("[Net] review aid: back to the room");
            RaceManager.Instance?.ReturnToMainMenu();
            if (_rematches > 0) { _rematches--; _autoStart = _autoStart0; _restartAt = Time.unscaledTime + 3f; }
        }
        if (_race && Time.unscaledTime >= _sendAt)
        {
            _sendAt = Time.unscaledTime + SEND_DT;
            if (_host) SendSnap(); else SendState();
        }
    }

    void HostPump()
    {
        if (_st != St.Room) return;
        NetworkConnection c;
        while ((c = _drv.Accept()) != default) { _pending.Add(c); Debug.Log("[Net] guest connected"); }
        for (int i = _pending.Count - 1; i >= 0; i--) if (Drain(_pending[i])) _pending.RemoveAt(i);
        for (int i = Members.Count - 1; i >= 1; i--)
        {
            bool gone = Drain(Members[i].conn);
            if (!gone && Time.unscaledTime - Members[i].seen > GUEST_SILENT)
            {   // closed tab / frozen phone: no word for 10 s
                gone = true; var gc = Members[i].conn;
                Send(gc, true, BYE, (ref DataStreamWriter w) => { w.WriteByte(4); }); _drv.ScheduleUpdate().Complete(); _drv.Disconnect(gc);
            }
            if (gone) { Debug.Log("[Net] left: " + Members[i].name); Members.RemoveAt(i); BroadcastRoster(); Fire(); }
        }
    }

    /// reads every event of one connection; true = it disconnected
    bool Drain(NetworkConnection c)
    {
        if (!c.IsCreated) return true;
        NetworkEvent.Type ev;
        while ((ev = _drv.PopEventForConnection(c, out var r)) != NetworkEvent.Type.Empty)
        {
            if (ev == NetworkEvent.Type.Disconnect) return true;
            if (ev == NetworkEvent.Type.Data) { if (OnHostData(c, ref r)) return true; }
        }
        return false;
    }

    bool OnHostData(NetworkConnection c, ref DataStreamReader r)
    {
        byte t = r.ReadByte();
        var m = Members.Find(q => q.id != 0 && q.conn == c);
        if (m != null) m.seen = Time.unscaledTime;
        switch (t)
        {
            case HELLO:
            {
                string hn = r.ReadFixedString64().ToString(); int hh = r.ReadByte() % CharacterRunner.SETS.Length; int pv = r.ReadByte();
                if (m == null)
                {
                    if (pv != PROTO)
                    {   // an old page in the guest's browser cache: its messages would be read wrong
                        Debug.Log($"[Net] refused {hn}: other build ({pv})");
                        Send(c, true, BYE, (ref DataStreamWriter w) => { w.WriteByte(3); }); _drv.ScheduleUpdate().Complete(); _drv.Disconnect(c); return true;
                    }
                    if (Members.Count >= MAX || _race) { Send(c, true, BYE, (ref DataStreamWriter w) => { w.WriteByte(_race ? (byte)2 : (byte)1); }); _drv.ScheduleUpdate().Complete(); _drv.Disconnect(c); return true; }
                    m = new Member { id = _nextId++, conn = c, seen = Time.unscaledTime };
                    Members.Add(m); _pending.Remove(c);
                }
                m.name = hn; m.hero = hh;
                Debug.Log($"[Net] joined: {m.name} hero {m.hero} ({Members.Count}/{MAX})");
                BroadcastRoster(); Fire();
                break;
            }
            case STATE:
                if (m != null && _race) NetRace.OnState(m.id, ref r);
                break;
            case FIN:
                if (m != null && _race) NetRace.OnHumanFinished(m.id);
                break;
            case READY:
                if (m != null) m.ready = true;
                break;
            case ATK:
            {
                r.ReadByte(); byte op = r.ReadByte(), a = r.ReadByte(), fl = r.ReadByte(), wk = r.ReadByte();
                if (m == null || !_race || r.HasFailedReads) break;
                int s = NetRace.SlotOfHid(m.id); if (s < 0) break;
                NetRace.OnAtk(s, op, a, fl, wk);
                byte sb = (byte)s;
                foreach (var q in Members) if (q.id != 0 && q.id != m.id && q.conn.IsCreated) Send(q.conn, false, ATK, (ref DataStreamWriter w) => { w.WriteByte(sb); w.WriteByte(op); w.WriteByte(a); w.WriteByte(fl); w.WriteByte(wk); });
                break;
            }
            case HIT:
            {
                if (m == null || !_race || !NetRace.ReadHit(ref r, out var h)) break;
                int s = NetRace.SlotOfHid(m.id); if (s < 0) break;
                h.a = (byte)s;   // a guest only ever reports hits of his own runner
                if (!NetRace.OnHit(h))
                {   // the victim is another guest's runner: pass it on to him
                    byte own = NetRace.OwnerHid(h.v);
                    var to = own != 0 && own != m.id ? Members.Find(q => q.id == own) : null;
                    if (to != null && to.conn.IsCreated) { NetRace.HitFwd++; Send(to.conn, true, HIT, (ref DataStreamWriter w) => NetRace.WriteHit(ref w, h)); }
                }
                break;
            }
            case BYE:
                return true;
        }
        return false;
    }

    void ClientPump()
    {
        NetworkEvent.Type ev;
        while ((ev = _drv.PopEventForConnection(_toHost, out var r)) != NetworkEvent.Type.Empty)
        {
            if (ev == NetworkEvent.Type.Connect)
            {
                Debug.Log("[Net] connected to host");
                string nk = Nick(); int hero = Hero();
                Send(_toHost, true, HELLO, (ref DataStreamWriter w) => { w.WriteFixedString64(Fs(nk)); w.WriteByte((byte)hero); w.WriteByte(PROTO); });
            }
            else if (ev == NetworkEvent.Type.Disconnect)
            {
                bool wasRoom = _st == St.Room; bool race = _race;
                Debug.Log("[Net] disconnected from host");
                if (race) NetRace.HostGone();
                Fail(wasRoom ? "Хост закрыл комнату" : "Не удалось подключиться", wasRoom ? "The host closed the room" : "Couldn't connect");
                return;
            }
            else if (ev == NetworkEvent.Type.Data)
            {
                byte t = r.ReadByte(); _hostSeen = Time.unscaledTime;
                switch (t)
                {
                    case ROSTER:
                    {
                        _myId = r.ReadByte(); MapTrial = r.ReadFixedString32().ToString();
                        int n = r.ReadByte(); Members.Clear();
                        for (int i = 0; i < n; i++) Members.Add(new Member { id = r.ReadByte(), name = r.ReadFixedString64().ToString(), hero = r.ReadByte() });
                        if (r.ReadByte() != PROTO) { Fail("У хоста другая версия игры — обновите страницу оба", "The host runs another build — both reload the page"); return; }
                        if (_st != St.Room) Debug.Log($"[Net] in room {_code}: {Members.Count} players");
                        _st = St.Room; Fire();
                        break;
                    }
                    case START: OnStart(ref r); break;
                    case SNAP: if (_race) NetRace.OnSnap(ref r); break;
                    case FIN: { int slot = r.ReadByte(); if (_race) NetRace.OnSlotFinished(slot); break; }
                    case GO: _go = true; break;
                    case END:
                        if (_race)
                        {
                            Debug.Log("[Net] host ended the race");
                            if (RaceManager.Instance != null) RaceManager.Instance.ReturnToMainMenu(); else EndRace();
                            UIManager.Instance?.ShowMessage(LobbyV2.Ru ? "ХОСТ ВЕРНУЛСЯ В КОМНАТУ" : "THE HOST WENT BACK TO THE ROOM", new Color(1f, 0.85f, 0.4f));
                        }
                        break;
                    case ATK:
                    {
                        byte sl = r.ReadByte(), op = r.ReadByte(), a = r.ReadByte(), fl = r.ReadByte(), wk = r.ReadByte();
                        if (_race && !r.HasFailedReads) NetRace.OnAtk(sl, op, a, fl, wk);
                        break;
                    }
                    case HIT: if (_race && NetRace.ReadHit(ref r, out var h)) NetRace.OnHit(h); break;
                    case BYE:
                    {
                        int why = r.Length > 1 ? r.ReadByte() : 0;
                        if (why == 1) Fail("Комната заполнена", "The room is full");
                        else if (why == 3) Fail("У хоста другая версия игры — обновите страницу оба", "The host runs another build — both reload the page");
                        else if (why == 4) Fail("Связь с комнатой потеряна — зайди по ссылке ещё раз", "Lost the room — open the link again");
                        else if (why == 2) Fail("Забег уже идёт — подожди и зайди снова", "A race is on — try again in a minute");
                        else { if (_race) NetRace.HostGone(); Fail("Хост закрыл комнату", "The host closed the room"); }
                        return;
                    }
                }
            }
        }
    }

    // ── race ──────────────────────────────────────────────────────────────
    /// host: START → everybody loads the same map, the slot plan maps racers to humans / the host's bots
    public static void StartRace()
    {
        if (!IsHost || I._race) return;
        var plan = NetRace.HostPlan(Members);
        if (plan == null) return;
        foreach (var m in Members) m.ready = false;
        string map = MapTrial;
        I.ToAll(true, START, (ref DataStreamWriter w) => { NetRace.WritePlan(ref w, map, plan); });
        I._race = true; I._go = false; I._sendAt = 0f;
        NetRace.Begin(map, plan, 0);
        Fire();
    }
    void OnStart(ref DataStreamReader r)
    {
        var plan = NetRace.ReadPlan(ref r, out string map);
        if (plan == null) return;
        MapTrial = map;
        _race = true; _go = false; _sendAt = 0f;
        NetRace.Begin(map, plan, _myId);
        Fire();
    }
    /// everyone back in the room (results closed); the room stays open for the next START
    public static void EndRace()
    {
        if (I == null || !I._race) return;
        I._race = false;
        // KRIS 12-29 20:5x: the host going back to the room takes everybody back (guests were left in a frozen race)
        if (I._host) I.ToAll(true, END, (ref DataStreamWriter w) => { });
        NetRace.Restore();
        Fire();
    }

    /// countdown sync: every screen starts 3-2-1 on the host's GO (a flyover/loading on one phone can't put it ahead)
    public static IEnumerator SyncGo()
    {
        if (I == null || !I._race) yield break;
        float t = 0f;
        if (I._host)
        {
            while (t < 8f && Members.Exists(m => m.id != 0 && !m.ready)) { t += Time.unscaledDeltaTime; yield return null; }
            I.ToAll(true, GO, (ref DataStreamWriter w) => { });
            Debug.Log($"[Net] GO after {t:F1}s"); _goT = Time.unscaledTime;
        }
        else
        {
            I.Send(I._toHost, true, READY, (ref DataStreamWriter w) => { });
            while (t < 10f && !I._go && I._race) { t += Time.unscaledDeltaTime; yield return null; }
            Debug.Log($"[Net] GO received after {t:F1}s");
        }
    }

    void SendSnap()
    {
        if (!NetRace.Live) return;
        ToAll(false, SNAP, (ref DataStreamWriter w) => NetRace.WriteSnap(ref w));
    }
    void SendState()
    {
        if (!NetRace.Live || !_toHost.IsCreated) return;
        Send(_toHost, false, STATE, (ref DataStreamWriter w) => NetRace.WriteMine(ref w));
    }

    /// KRIS 12-29 20:5x: a racer of THIS screen started a move — the other screens replay it
    public static void SendAtk(byte slot, byte op, byte a, byte fl, byte wk)
    {
        if (I == null || !I._race) return;
        W body = (ref DataStreamWriter w) => { w.WriteByte(slot); w.WriteByte(op); w.WriteByte(a); w.WriteByte(fl); w.WriteByte(wk); };
        if (I._host) I.ToAll(false, ATK, body); else I.Send(I._toHost, false, ATK, body);
    }
    /// a hit decided on THIS screen on a racer that lives on another one: guest → host (applies or forwards), host → the owner
    public static void SendHit(NetRace.Hit h)
    {
        if (I == null || !I._race) return;
        W body = (ref DataStreamWriter w) => NetRace.WriteHit(ref w, h);
        if (!I._host) { I.Send(I._toHost, true, HIT, body); return; }
        byte own = NetRace.OwnerHid(h.v);
        var to = own != 0 ? Members.Find(q => q.id == own) : null;
        if (to != null && to.conn.IsCreated) I.Send(to.conn, true, HIT, body);
    }

    /// a racer crossed the line on THIS screen (RaceManager.PlayerFinished)
    public static void OnFinished(RacePlayer p)
    {
        if (I == null || !I._race || p == null) return;
        int slot = NetRace.SlotOf(p);
        if (slot < 0) return;
        if (I._host) { byte s = (byte)slot; I.ToAll(true, FIN, (ref DataStreamWriter w) => { w.WriteByte(s); }); }
        else if (p.isHuman) I.Send(I._toHost, true, FIN, (ref DataStreamWriter w) => { });
    }
}
