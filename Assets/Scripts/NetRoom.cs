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
    public static string MapTrial = "O";
    public static readonly string[] MAPS = { "O", "F", "H", "L", "R", "S", "M" };
    public static event Action Changed;

    public class Member { public byte id; public string name = ""; public int hero; public NetworkConnection conn; public bool ready; }
    public static readonly List<Member> Members = new List<Member>();

    St _st; bool _host, _race; string _code = "", _err = ""; byte _myId; byte _nextId = 1;
    NetworkDriver _drv; NetworkPipeline _rel; NetworkConnection _toHost; bool _drvOn;
    readonly List<NetworkConnection> _pending = new List<NetworkConnection>();
    string _token;
    float _sendAt, _helloAt;
    bool _go;

    // ── message ids ───────────────────────────────────────────────────────
    const byte HELLO = 1, ROSTER = 2, START = 3, STATE = 4, SNAP = 5, FIN = 6, READY = 7, GO = 8, BYE = 9;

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
    static int _autoStart;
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
        Shutdown(_err);
        _st = St.Failed;
        Debug.LogWarning("[Net] failed: " + en);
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
        if (_autoStart > 1 && _host && _st == St.Room && !_race && Members.Count >= _autoStart) { _autoStart = 0; StartRace(); }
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
        for (int i = Members.Count - 1; i >= 1; i--) if (Drain(Members[i].conn)) { Debug.Log("[Net] left: " + Members[i].name); Members.RemoveAt(i); BroadcastRoster(); Fire(); }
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
        switch (t)
        {
            case HELLO:
                if (m == null)
                {
                    if (Members.Count >= MAX || _race) { Send(c, true, BYE, (ref DataStreamWriter w) => { w.WriteByte(_race ? (byte)2 : (byte)1); }); _drv.ScheduleUpdate().Complete(); _drv.Disconnect(c); return true; }
                    m = new Member { id = _nextId++, conn = c };
                    Members.Add(m); _pending.Remove(c);
                }
                m.name = r.ReadFixedString64().ToString(); m.hero = r.ReadByte() % CharacterRunner.SETS.Length;
                Debug.Log($"[Net] joined: {m.name} hero {m.hero} ({Members.Count}/{MAX})");
                BroadcastRoster(); Fire();
                break;
            case STATE:
                if (m != null && _race) NetRace.OnState(m.id, ref r);
                break;
            case FIN:
                if (m != null && _race) NetRace.OnHumanFinished(m.id);
                break;
            case READY:
                if (m != null) m.ready = true;
                break;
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
                Send(_toHost, true, HELLO, (ref DataStreamWriter w) => { w.WriteFixedString64(Fs(nk)); w.WriteByte((byte)hero); });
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
                byte t = r.ReadByte();
                switch (t)
                {
                    case ROSTER:
                    {
                        _myId = r.ReadByte(); MapTrial = r.ReadFixedString32().ToString();
                        int n = r.ReadByte(); Members.Clear();
                        for (int i = 0; i < n; i++) Members.Add(new Member { id = r.ReadByte(), name = r.ReadFixedString64().ToString(), hero = r.ReadByte() });
                        if (_st != St.Room) Debug.Log($"[Net] in room {_code}: {Members.Count} players");
                        _st = St.Room; Fire();
                        break;
                    }
                    case START: OnStart(ref r); break;
                    case SNAP: if (_race) NetRace.OnSnap(ref r); break;
                    case FIN: { int slot = r.ReadByte(); if (_race) NetRace.OnSlotFinished(slot); break; }
                    case GO: _go = true; break;
                    case BYE:
                    {
                        int why = r.Length > 1 ? r.ReadByte() : 0;
                        if (why == 1) Fail("Комната заполнена", "The room is full");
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
            Debug.Log($"[Net] GO after {t:F1}s");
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
