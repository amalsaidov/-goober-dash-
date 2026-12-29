using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

/// A clickable character portrait in the main-menu roster. On click it sets the
/// human player's character (via CharacterRunner) and highlights the chosen card.
public class CharacterPick : MonoBehaviour, IPointerClickHandler
{
    public int        index;
    public Image      bg;            // card background: raycast target + highlight
    public GameObject arrow;         // ▼ indicator shown above the chosen card
    public Text       nameLabel;     // character name under the card
    public Color normal   = new Color(0.45f, 0.32f, 0.60f, 0.55f);   // dim lilac rim
    public Color selected = new Color(1f, 0.824f, 0.227f, 1f); // kit yellow rim
    /// design audit D074: the hero screen shrinks its card grid to make room for the bigger outfit tiles
    public static float Scale = 1f;

    public void OnPointerClick(PointerEventData e)
    {
        CharacterRunner.PlayerChoice = index;
        var pl = GameObject.Find("Player");
        if (pl != null)
        {
            var cr = pl.GetComponent<CharacterRunner>();
            if (cr != null) cr.SetCharacter(index);
        }
        foreach (var p in transform.parent.GetComponentsInChildren<CharacterPick>())
            p.SetSelected(p.index == index);
    }

    public void SetSelected(bool on)
    {
        if (bg != null) bg.color = on ? selected : normal;
        if (arrow != null) arrow.SetActive(on);
        if (nameLabel != null)
            nameLabel.color = on ? new Color(0.96f, 0.92f, 0.79f) : new Color(0.72f, 0.66f, 0.82f);
        transform.localScale = (on ? Vector3.one * 1.06f : Vector3.one) * Scale;
    }
}
