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
    }
}
