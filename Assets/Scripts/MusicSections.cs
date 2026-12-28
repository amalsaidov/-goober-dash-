using UnityEngine;
using UnityEngine.UI;

/// UI 2.0 U71 — the round's music in 3 sections. Section = how far the race has got: the leader's share of the way from the
/// start to the finish line, or the share of the round timer already used (whichever is further), only ever going up.
///   0 intro  (first third)  — the track alone
///   1 build  (second third) — a soft groove layer joins on top of the track: kick on beats 1 + 3, quiet off-beat hats
///   2 DROP   (last third)   — kick on every beat, claps on 2 + 4, louder hats; a crash + a short gold toast as it starts;
///                             spinning hazards (windmills, saw arms) turn 1.5× faster; beat tells blink harder; the downbeat
///                             pulse hits on every beat and a thin gold edge glow breathes on the downbeat (Reduce motion /
///                             «Пульс в такт» off = no glow, no pulse).
/// Only in race rounds (not the hub, not the survival / climb / saw finals). The groove is procedural (no new audio files),
/// played on the hazard beat grid (locked to the track by BeatClock), fired early by the calibrated latency like the metronome.
/// It only plays when the real track plays and is locked (music volume). Review aid: ?drop=1 jumps to the drop 2 s after GO.
[DefaultExecutionOrder(-880)]
public class MusicSections : MonoBehaviour
{
    public static MusicSections I { get; private set; }
    public static int Section { get; private set; }
    public static bool Drop => Section >= 2;
    /// 0→1 over half a second after the drop starts (for visuals)
    public static float DropK { get; private set; }

    const float SPIN = 1.5f;
    static float _spinT0;
    /// Windmill / SawArm: beat-time → "spin time" (1.5× faster from the drop on, continuous at the switch)
    public static float Spin(float t) => Section >= 2 ? t + (t - _spinT0) * (SPIN - 1f) : t;

    AudioSource _src;
    AudioClip _kick, _clap, _hat, _crash;
    bool _wasRacing; float _startX, _finishX, _total, _raceT0; int _eighth = int.MinValue;
    float _pulse; CanvasGroup _glowCg; RawImage[] _edges;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (I != null) return;
        var go = new GameObject("MusicSections"); DontDestroyOnLoad(go); I = go.AddComponent<MusicSections>();
    }

    void Awake()
    {
        _src = gameObject.AddComponent<AudioSource>(); _src.playOnAwake = false;
    }

    void Update()
    {
        var rm = RaceManager.Instance;
        bool racing = rm != null && rm.IsRacing && !RaceManager.InHub && !RaceManager.SurvivalOn && !RaceManager.ClimbFinal && !RaceManager.SawFinal;
        if (rm == null || RaceManager.InHub) { Section = 0; }
        if (racing && !_wasRacing) BeginRound(rm);
        _wasRacing = racing;

        if (racing)
        {
            float f = Mathf.Max(LeaderShare(rm), _total > 1f ? 1f - rm.TimeRemaining / _total : 0f);
            if ((Application.absoluteURL ?? "").Contains("drop=1") && Time.time - _raceT0 > 2f) f = 1f;
            int s = f >= 2f / 3f ? 2 : f >= 1f / 3f ? 1 : 0;
            if (s > Section)
            {
                if (s >= 2 && !RaceManager.Training) EnterDrop();   // cycle 34 note: no «THE DROP! FINAL THIRD» in the solo RING / training
                Section = s;
                Debug.Log($"[Music] section {s} at {Time.time - _raceT0:F1}s (share {f:F2})");
            }
            Groove();
        }
        else _eighth = int.MinValue;

        DropK = Drop && racing ? Mathf.MoveTowards(DropK, 1f, Time.deltaTime * 2f) : Mathf.MoveTowards(DropK, 0f, Time.deltaTime * 2f);
        Glow(racing);
    }

    void BeginRound(RaceManager rm)
    {
        Section = 0; _raceT0 = Time.time; _total = Mathf.Max(1f, rm.TimeRemaining); _startRem = -1f; _shareT = -9f; _shareV = 0f;
        var fl = FindAnyObjectByType<FinishLine>();
        _startX = float.MaxValue;
        var ps = rm.GetActivePlayers();
        for (int i = 0; i < ps.Count; i++) if (ps[i] != null) _startX = Mathf.Min(_startX, ps[i].transform.position.x);
        if (_startX == float.MaxValue) _startX = 0f;
        _finishX = fl != null ? fl.transform.position.x : _startX + 100f;
    }

    float _startRem = -1f, _shareT = -9f, _shareV;
    float LeaderShare(RaceManager rm)
    {
        // T60: snake maps (route folds back, finish in the middle) — X says nothing; use the bots' route seconds instead
        var g = NavGraph.Current;
        if (g != null && !NavGraph.Building && CustomMapRace.Current != null)
        {
            if (Time.time - _shareT < 0.25f) return _shareV;
            _shareT = Time.time;
            var pl = rm.GetActivePlayers(); float bestRem = float.MaxValue, worst = 0f;
            for (int i = 0; i < pl.Count; i++)
            {
                var p = pl[i]; if (p == null) continue;
                if (p.hasFinished) { bestRem = 0f; continue; }
                Vector2 feet = (Vector2)p.transform.position + Vector2.down * 0.5f;
                if (g.SurfaceAt(feet) == null) continue;   // mid-air snaps to whatever surface is nearest (start balcony → a roof beam)
                float r = g.Remaining(feet);
                if (r >= float.MaxValue) continue;
                bestRem = Mathf.Min(bestRem, r); worst = Mathf.Max(worst, r);
            }
            if (_startRem < 0f && worst > 0f) _startRem = worst;
            if (_startRem > 1f && bestRem < float.MaxValue) { _shareV = Mathf.Clamp01(1f - bestRem / _startRem); return _shareV; }
            return 0f;
        }
        float span = _finishX - _startX; if (span < 5f) return 0f;
        float best = 0f; var ps = rm.GetActivePlayers();
        for (int i = 0; i < ps.Count; i++)
        {
            var p = ps[i]; if (p == null) continue;
            float s = p.hasFinished ? 1f : (p.transform.position.x - _startX) / span;
            if (s > best) best = s;
        }
        return Mathf.Clamp01(best);
    }

    void EnterDrop()
    {
        _spinT0 = Beat.T;
        if (CanGroove()) _src.PlayOneShot(Crash, 0.55f * Opts.Pct("s_music"));
        bool ru = LocalizationManager.Instance != null && LocalizationManager.Instance.Current == LocalizationManager.Lang.Russian;
        if (!SpectateHud.Out) UIManager.Instance?.ShowMessage(ru ? "ДРОП! ПОСЛЕДНЯЯ ТРЕТЬ" : "THE DROP! FINAL THIRD", new Color(1f, 0.824f, 0.227f));
    }

    static bool CanGroove()
    {
        var m = Sfx.Music;
        return Sfx.MusicOn && m != null && m.isPlaying && BeatClock.Locked && Time.timeScale > 0f && !ResultsPanel.IsOpen;
    }

    // ── groove layer on the 8th-note grid ──
    void Groove()
    {
        if (!CanGroove() || Section == 0) { _eighth = int.MinValue; return; }
        int e = Mathf.FloorToInt((Beat.T + Mathf.Max(0, Opts.LatencyMs) * 0.001f * Beat.K) / (Beat.LEN * 0.5f));
        if (e == _eighth) return;
        bool first = _eighth == int.MinValue; _eighth = e;
        if (first) return;
        int p = ((e % 8) + 8) % 8; float v = 0.5f * Opts.Pct("s_music");
        if (Section == 1)
        {
            if (p == 0 || p == 4) _src.PlayOneShot(Kick, 0.55f * v);
            if ((p & 1) == 1) _src.PlayOneShot(Hat, 0.16f * v);
        }
        else
        {
            if ((p & 1) == 0) _src.PlayOneShot(Kick, (p == 0 ? 0.85f : 0.7f) * v);
            if (p == 2 || p == 6) _src.PlayOneShot(Clap, 0.5f * v);
            if ((p & 1) == 1) _src.PlayOneShot(Hat, 0.3f * v);
        }
    }

    // ── gold edge glow on the downbeat during the drop ──
    void Glow(bool racing)
    {
        bool calm = Opts.ReduceMotion || !Opts.BeatPulse || SpectateHud.Out;
        if (BeatClock.OnDownbeat && Drop) _pulse = 1f; else _pulse = Mathf.Max(0f, _pulse - Time.deltaTime * 3f);
        float a = calm || !racing ? 0f : DropK * (0.35f + 0.65f * _pulse * _pulse);
        if (a <= 0.001f) { if (_glowCg != null && _glowCg.alpha > 0f) _glowCg.alpha = 0f; return; }
        if (_glowCg == null) BuildGlow();
        _glowCg.alpha = a;
    }

    void BuildGlow()
    {
        var go = new GameObject("DropGlow", typeof(RectTransform)); go.transform.SetParent(transform, false);
        var cv = go.AddComponent<Canvas>(); cv.renderMode = RenderMode.ScreenSpaceOverlay; cv.sortingOrder = 1;
        var cs = go.AddComponent<CanvasScaler>(); cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        cs.referenceResolution = new Vector2(1920, 1080); cs.matchWidthOrHeight = 0.5f;
        _glowCg = go.AddComponent<CanvasGroup>(); _glowCg.blocksRaycasts = false; _glowCg.interactable = false; _glowCg.alpha = 0f;
        var v = Grad(true); var h = Grad(false);
        var gold = new Color(1f, 0.824f, 0.227f, 0.42f);
        _edges = new[]
        {
            Edge(go.transform, v, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 70), new Rect(0, 0, 1, 1), gold),    // top
            Edge(go.transform, v, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 70), new Rect(0, 1, 1, -1), gold),   // bottom
            Edge(go.transform, h, new Vector2(0, 0), new Vector2(0, 1), new Vector2(90, 0), new Rect(1, 0, -1, 1), gold),   // left
            Edge(go.transform, h, new Vector2(1, 0), new Vector2(1, 1), new Vector2(90, 0), new Rect(0, 0, 1, 1), gold),    // right
        };
    }

    static RawImage Edge(Transform p, Texture2D t, Vector2 aMin, Vector2 aMax, Vector2 size, Rect uv, Color c)
    {
        var go = new GameObject("edge", typeof(RectTransform), typeof(RawImage)); go.transform.SetParent(p, false);
        var r = go.GetComponent<RawImage>(); r.texture = t; r.uvRect = uv; r.color = c; r.raycastTarget = false;
        var rt = (RectTransform)go.transform; rt.anchorMin = aMin; rt.anchorMax = aMax; rt.pivot = new Vector2(aMin.x == aMax.x ? aMin.x : 0.5f, aMin.y == aMax.y ? aMin.y : 0.5f);
        rt.sizeDelta = size; rt.anchoredPosition = Vector2.zero;
        return r;
    }

    /// vertical: alpha 1 at the top → 0 at the bottom; horizontal: alpha 0 at the left → 1 at the right (squared falloff)
    static Texture2D Grad(bool vertical)
    {
        int n = 64; var t = new Texture2D(vertical ? 1 : n, vertical ? n : 1, TextureFormat.RGBA32, false);
        t.wrapMode = TextureWrapMode.Clamp; t.filterMode = FilterMode.Bilinear;
        for (int i = 0; i < n; i++)
        {
            float k = i / (n - 1f); k = k * k * k;
            var c = new Color(1, 1, 1, k);
            if (vertical) t.SetPixel(0, i, c); else t.SetPixel(i, 0, c);
        }
        t.Apply(false, true); return t;
    }

    // ── procedural drum clips ──
    static int Rate => AudioSettings.outputSampleRate > 0 ? AudioSettings.outputSampleRate : 44100;
    static AudioClip Make(string n, float sec, System.Func<float, System.Random, float> f)
    {
        int rate = Rate, len = Mathf.Max(1, (int)(rate * sec)); var d = new float[len]; var rnd = new System.Random(n.GetHashCode());
        for (int i = 0; i < len; i++) d[i] = Mathf.Clamp(f(i / (float)rate, rnd), -1f, 1f);
        var c = AudioClip.Create(n, len, 1, rate, false); c.SetData(d, 0); return c;
    }
    AudioClip Kick => _kick ??= Make("drop_kick", 0.26f, (t, r) =>
    {   // sine sweep 150 → 46 Hz with a click on top
        float ph = 2f * Mathf.PI * (46f * t + (150f - 46f) / 28f * (1f - Mathf.Exp(-t * 28f)));
        return Mathf.Sin(ph) * Mathf.Exp(-t * 11f) * Mathf.Min(1f, t * 3000f) * 0.95f + ((float)r.NextDouble() * 2f - 1f) * Mathf.Exp(-t * 400f) * 0.25f;
    });
    AudioClip Hat => _hat ??= MakeHat();
    AudioClip MakeHat()
    {
        float prev = 0f;
        return Make("drop_hat", 0.05f, (t, r) => { float n = (float)r.NextDouble() * 2f - 1f, o = n - prev; prev = n; return o * 0.45f * Mathf.Exp(-t * 90f); });
    }
    AudioClip Clap => _clap ??= Make("drop_clap", 0.2f, (t, r) =>
    {   // three quick noise bursts then a short tail
        float n = (float)r.NextDouble() * 2f - 1f, env = 0f;
        for (int k = 0; k < 3; k++) { float tk = t - k * 0.011f; if (tk >= 0f) env = Mathf.Max(env, Mathf.Exp(-tk * 160f)); }
        env = Mathf.Max(env, t > 0.022f ? 0.55f * Mathf.Exp(-(t - 0.022f) * 22f) : 0f);
        return n * env * 0.6f;
    });
    AudioClip Crash => _crash ??= MakeCrash();
    AudioClip MakeCrash()
    {
        float prev = 0f;
        return Make("drop_crash", 1.4f, (t, r) => { float n = (float)r.NextDouble() * 2f - 1f, o = n - 0.6f * prev; prev = n; return o * 0.5f * Mathf.Exp(-t * 3.2f) * Mathf.Min(1f, t * 800f); });
    }
}
