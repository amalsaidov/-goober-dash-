using UnityEngine;
using UnityEngine.UI;

/// U11: small racer card — tap a name on the podium or in the finish feed (once you are no longer racing) → portrait,
/// nickname, hero, level, wins, matches. Bots get stable numbers derived from their nickname (same nick → same card
/// every time); the human gets the real local profile. Tap outside (or Esc) closes it. Kit style (LobbyV2 helpers).
public class RacerCard : MonoBehaviour
{
    static GameObject _open;
    public static bool IsOpen => _open != null;

    float _t0; RectTransform _card;

    public static void Close() { if (_open != null) Destroy(_open); _open = null; }

    public static void Show(RacePlayer p)
    {
        if (p == null) return;
        var cr = p.GetComponent<CharacterRunner>();
        int hero = p.isHuman ? Mathf.Max(0, CharacterRunner.PlayerChoice) : cr != null ? cr.setIndex : 0;
        Show(p.isHuman ? ProfilePanel.Nick : PlayerNameTag.NameOf(p.transform), hero, p.isHuman);
    }

    public static void Show(string nick, int hero, bool human)
    {
        Close();
        var canvas = GameObject.Find("GameCanvas");
        if (canvas == null) return;
        if (string.IsNullOrEmpty(nick)) nick = "?";
        int lv, wins, games;
        if (human) { lv = CoinHud.Level; wins = GameStats.Wins; games = GameStats.Games; }
        else
        {
            uint h = 2166136261u;   // FNV-1a of the nickname → deterministic bot profile
            foreach (char ch in nick.ToLowerInvariant()) { h ^= ch; h *= 16777619u; }
            lv = 2 + (int)(h % 37u);
            games = lv * 7 + (int)((h >> 8) % 60u);
            wins = games * (4 + (int)((h >> 16) % 14u)) / 100;
        }

        bool ru = LobbyV2.Ru;
        var root = LobbyV2.Go("RacerCard", canvas.transform, typeof(Image), typeof(Button));
        _open = root;
        var rr = (RectTransform)root.transform; LobbyV2.Stretch(rr); rr.SetAsLastSibling();
        var dim = root.GetComponent<Image>(); dim.color = new Color(0.02f, 0.02f, 0.05f, 0.55f);
        var db = root.GetComponent<Button>(); db.transition = Selectable.Transition.None; db.onClick.AddListener(() => { Sfx.Play("click", 0.6f); Close(); });
        var rc = root.AddComponent<RacerCard>(); rc._t0 = Time.unscaledTime;

        var card = LobbyV2.Panel(root.transform, "Card", LobbyV2.Pan, 14, true);   // raycast → taps on the card don't close
        card.GetComponent<Button>().interactable = true;
        var crt = LobbyV2.Place(card.gameObject, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(700, 300));
        rc._card = crt;
        var bar = LobbyV2.Go("y", card.transform, typeof(Image)).GetComponent<Image>(); bar.color = human ? UIKit.Pink : LobbyV2.Yel; bar.raycastTarget = false;
        var br = bar.rectTransform; br.anchorMin = new Vector2(0, 1); br.anchorMax = new Vector2(1, 1); br.pivot = new Vector2(0.5f, 1); br.offsetMin = new Vector2(30, -6); br.offsetMax = new Vector2(-30, 0);

        // portrait
        var pf = LobbyV2.Panel(card.transform, "Portrait", LobbyV2.In2, 10);
        LobbyV2.Place(pf.gameObject, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(34, 0), new Vector2(220, 220));
        var sets = CharacterRunner.SETS; string set = sets[Mathf.Abs(hero) % sets.Length];
        var av = LobbyV2.Go("ava", pf.transform, typeof(RawImage)).GetComponent<RawImage>(); av.raycastTarget = false;
        av.texture = human ? Customize.AvaTex() : Resources.Load<Texture2D>("UI2/ava_" + set);   // U9: your portrait + frame
        LobbyV2.Stretch(av.rectTransform, 10, 10, 10, 10);
        if (human) Customize.AddFrame(av.transform, Customize.FrameId);

        // name + hero
        float x0 = 282f;
        var nm = LobbyV2.T(card.transform, nick.ToUpperInvariant(), 46, LobbyV2.Txt, LobbyV2.Heavy);
        LobbyV2.Place(nm.gameObject, new Vector2(0, 1), new Vector2(0, 1), new Vector2(x0, -34), new Vector2(390, 56));
        while (nm.fontSize > 26 && nm.preferredWidth > 390f) nm.fontSize--;
        string hn = ProfilePanel.HERO_NAMES[Mathf.Abs(hero) % ProfilePanel.HERO_NAMES.Length];
        var ht = LobbyV2.T(card.transform, human ? Customize.Title : hn, 28, human ? UIKit.Pink : LobbyV2.Yel, LobbyV2.HeavyI);
        LobbyV2.Place(ht.gameObject, new Vector2(0, 1), new Vector2(0, 1), new Vector2(x0, -90), new Vector2(390, 36));
        while (ht.fontSize > 18 && ht.preferredWidth > 390f) ht.fontSize--;

        // three stats
        string[] cap = ru ? new[] { "УРОВЕНЬ", "ПОБЕД", "МАТЧЕЙ" } : new[] { "LEVEL", "WINS", "MATCHES" };
        int[] val = { lv, wins, games };
        for (int i = 0; i < 3; i++)
        {
            var b = LobbyV2.Panel(card.transform, "St" + i, LobbyV2.Btn, 8);
            LobbyV2.Place(b.gameObject, new Vector2(0, 0), new Vector2(0, 0), new Vector2(x0 + i * 134f, 34), new Vector2(122, 112));
            var v = LobbyV2.T(b.transform, val[i].ToString(), 42, i == 1 ? LobbyV2.Yel : LobbyV2.Txt, LobbyV2.F("ExtraBold"), TextAnchor.MiddleCenter);
            LobbyV2.Place(v.gameObject, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -12), new Vector2(120, 52));
            var c = LobbyV2.T(b.transform, cap[i], 18, LobbyV2.Mut, LobbyV2.Semi, TextAnchor.MiddleCenter);
            LobbyV2.Place(c.gameObject, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 14), new Vector2(120, 26));
        }
        Sfx.Play("click", 0.6f);
        rc.Update();
    }

    void Update()
    {
        if (transform.GetSiblingIndex() != transform.parent.childCount - 1) transform.SetAsLastSibling();   // stay above panels shown later
        if (_card != null)
        {
            float a = Opts.ReduceMotion ? 1f : Mathf.Clamp01((Time.unscaledTime - _t0) / 0.16f);
            float e = 1f - (1f - a) * (1f - a) * (1f - a);
            _card.localScale = Vector3.one * (1.3f * Mathf.Lerp(0.92f, 1f, e));   // 1.3: readable on a phone
        }
        var kb = UnityEngine.InputSystem.Keyboard.current;
        if (kb != null && kb.escapeKey.wasPressedThisFrame && Time.unscaledTime - _t0 > 0.1f) Close();
    }
}
