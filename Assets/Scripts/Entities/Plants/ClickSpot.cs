using UnityEngine;
using UnityEngine.EventSystems;

// takes the pointer for a plant whose own collider is off: the Iris beside the plant she guards (Tommy, 2026-12-30: "she should still
// be considered a separate entity"). hovering, clicking and the shovel work on her through it as on any plant. it is no part of her
// and touches nothing, so no shot or insect ever meets it. she says each frame whether the pointer is on what can be seen of her
public class ClickSpot : MonoBehaviour
{
    private Plant _plant;
    private BoxCollider2D _box;

    public static ClickSpot For(Plant plant)
    {
        ClickSpot spot = new GameObject("ClickSpot").AddComponent<ClickSpot>();
        spot._plant = plant;
        spot._box = spot.gameObject.AddComponent<BoxCollider2D>();
        spot._box.isTrigger = true;
        spot._box.excludeLayers = ~0;
        // wide enough for any part of her, as it is only on while the pointer is on one
        spot._box.size = new Vector2(3f, 3f);
        spot._box.enabled = false;
        return spot;
    }

    public bool Under
    {
        set { if (_box.enabled != value) _box.enabled = value; }
    }

    private void OnMouseEnter()
    {
        if (_plant != null) _plant.SetCarryHover(true);
    }

    private void OnMouseExit()
    {
        if (_plant != null) _plant.SetCarryHover(false);
    }

    private void OnMouseDown()
    {
        if (EventSystem.current.IsPointerOverGameObject()) return;
        if (_plant != null) _plant.ClickedOnField();
    }
}
