using UnityEngine;
using UnityEngine.UI;

/// Racing-HUD look for the HEROES screen so it matches the lobby (Kris's mockup #9):
/// chamfered hero cards (rim tinted by selection), slanted pink SELECTED chip, italic labels, slanted BACK chip.
/// Runtime re-skin of the panel SceneSetup builds — sprites from Docs/mkhud.py.
public class HeroesSkin : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (Application.isBatchMode) return;
        var p = UIManager.Instance != null ? UIManager.Instance.charSelectPanel : null;
        if (p != null && p.GetComponent<HeroesSkin>() == null) p.AddComponent<HeroesSkin>();
    }

    static Sprite Spr(string n)
    {
        var t = Resources.Load<Texture2D>("UI/" + n);
        return t != null ? Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), 100f) : null;
    }

    bool _done;
    /// KRIS 12-28 11:0x: rarity chip on a hero card (top-centre), tier colour, dark caption
    static void RarityChip(Transform card, int tier)
    {
        if (card.Find("Rarity") != null) return;
        var go = new GameObject("Rarity", typeof(RectTransform), typeof(Image));
        var rt = (RectTransform)go.transform; rt.SetParent(card, false);
        // bottom-left corner inside the card (the SELECTED tag owns the top edge)
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 0f); rt.pivot = new Vector2(0f, 0f);
        rt.sizeDelta = new Vector2(104, 22); rt.anchoredPosition = new Vector2(10, 7);
        var im = go.GetComponent<Image>(); im.color = Rarity.COL[Mathf.Clamp(tier, 1, 5)]; im.raycastTarget = false;
        if (tier == 5) go.AddComponent<RarityGlow>().tier = 5;
        var tg = new GameObject("t", typeof(RectTransform), typeof(Text)); var tr = (RectTransform)tg.transform; tr.SetParent(rt, false);
        tr.anchorMin = Vector2.zero; tr.anchorMax = Vector2.one; tr.offsetMin = tr.offsetMax = Vector2.zero;
        var tx = tg.GetComponent<Text>(); tx.font = UIKit.Font(); tx.fontSize = 15; tx.fontStyle = FontStyle.BoldAndItalic; tx.alignment = TextAnchor.MiddleCenter;
        tx.color = new Color(0.08f, 0.06f, 0.12f, 1f); tx.raycastTarget = false; tx.horizontalOverflow = HorizontalWrapMode.Overflow;
        LocalizedText.Pair(tx, Rarity.EN[Mathf.Clamp(tier, 1, 5)], Rarity.RU[Mathf.Clamp(tier, 1, 5)]);
    }
    void OnEnable() { if (!_done) Apply(); }

    void Apply()
    {
        _done = true;
        var card = Spr("hud_herocard"); var sel = Spr("hud_sel");
        foreach (var pick in GetComponentsInChildren<CharacterPick>(true))
        {
            var t = pick.transform;
            if (pick.bg != null && card != null) { pick.bg.sprite = card; pick.bg.type = Image.Type.Simple; }
            var fill = t.Find("Fill")?.GetComponent<Image>();
            if (fill != null && card != null) { fill.sprite = card; fill.type = Image.Type.Simple; fill.color = new Color(0.06f, 0.04f, 0.10f, 0.92f); }
            var floor = t.Find("Floor")?.GetComponent<Image>(); if (floor) floor.color = new Color(233 / 255f, 30 / 255f, 99 / 255f, 0.16f);
            if (pick.nameLabel != null) pick.nameLabel.fontStyle = FontStyle.Italic;
            if (pick.arrow != null)
            {
                var im = pick.arrow.GetComponent<Image>(); if (im && sel) { im.sprite = sel; im.type = Image.Type.Simple; im.color = Color.white; }
                var tx = pick.arrow.GetComponentInChildren<Text>(); if (tx) tx.fontStyle = FontStyle.Italic;
            }
            RarityChip(t, Rarity.Hero(pick.index));   // KRIS 11:0x
            pick.normal = new Color(0.55f, 0.5f, 0.65f, 0.45f);
            pick.SetSelected(pick.index == Mathf.Max(0, CharacterRunner.PlayerChoice));
        }
        foreach (var n in new[] { "CS_Title", "CS_Sub" }) { var tx = transform.Find(n)?.GetComponent<Text>(); if (tx) tx.fontStyle = FontStyle.Italic; }
        var back = transform.Find("CS_Back");
        if (back != null)
        {
            foreach (var o in back.GetComponents<Shadow>()) Destroy(o);
            var img = back.GetComponent<Image>(); var chip = Spr("hud_chip");
            if (img && chip) { img.sprite = chip; img.type = Image.Type.Simple; img.color = Color.white; }
            foreach (var tx in back.GetComponentsInChildren<Text>(true)) tx.fontStyle = FontStyle.Italic;
        }
        if ((Application.absoluteURL ?? "").Contains("lobby=old")) return;
        // design audit D073: the shared kit header (← · caption + HEROES ··· coins · ⌂) instead of BACK chip + centred title
        foreach (var n in new[] { "CS_Back", "CS_Title", "CS_Sub" }) { var c = transform.Find(n); if (c != null) c.gameObject.SetActive(false); }
        LobbyV2.AttachHead(transform, () => LobbyV2.L("TAP A RUNNER TO RACE AS THEM", "НАЖМИ НА БЕГУНА — ИГРАЕШЬ ИМ"), () => LobbyV2.L("HEROES", "ГЕРОИ"),
            () => UIManager.Instance?.HideCharSelect());
        Relayout();
    }

    /// design audit D074: the outfit row became 150-u tiles with a hero preview → the 3 + 2 card grid shrinks to 0.86 and moves
    /// up under the kit header so the row fits above the bottom edge on 16:9 and 19.5:9 alike.
    void Relayout()
    {
        CharacterPick.Scale = 0.86f;
        foreach (var pick in GetComponentsInChildren<CharacterPick>(true))
        {
            var r = (RectTransform)pick.transform; var p = r.anchoredPosition;
            bool top = pick.index < 3;
            r.anchoredPosition = new Vector2(420f + (p.x - 420f) * 0.86f, top ? 186f : -118f);
            pick.SetSelected(pick.index == Mathf.Max(0, CharacterRunner.PlayerChoice));
        }
        var shop = transform.Find("CS_Shop") as RectTransform;
        if (shop != null) shop.anchoredPosition = new Vector2(430f, -345f);
    }
}
