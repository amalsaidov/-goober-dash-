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
    public Color normal   = new Color(0f, 0.02f, 0.06f, 0.55f);
    public Color selected = new Color(1f, 0.78f, 0.30f, 0.95f);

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
            nameLabel.color = on ? new Color(1f, 0.85f, 0.42f) : new Color(0.78f, 0.80f, 0.90f);
        transform.localScale = on ? Vector3.one * 1.1f : Vector3.one;
    }
}
