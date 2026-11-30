using UnityEngine;

public class WaterPot : MonoBehaviour
{
    private static readonly int[] _sunCosts = { 25, 20, 15, 10 };

    public static int SunCost
    {
        get
        {
            if (SaveManager.instance == null) return 25;
            int level = SaveManager.instance.saveData.waterPotLevel;
            return _sunCosts[Mathf.Clamp(level - 1, 0, _sunCosts.Length - 1)];
        }
    }

    public TileType originalTileType;

    // the water in a placed pot moves like the ponds' (Tommy, 2026-11-30, GD - Pots and Water Prompt): the 16 frames of
    // waterPot_water_anim (only the water, laid exactly over every look's opening) on a "Water" child of the pot's Visual,
    // drawn just over the pot and under the plant, on the water tiles' own clock (WaterTile: 8 frames a second from time 0
    // on real time), so it rises and falls with the ponds beside it and keeps moving while the game is paused. the shop and
    // the buttons keep the still sprites, their water drawn in
    [SerializeField] private Sprite[] waterFrames;
    [SerializeField] private float waterFps = 8f;
    private SpriteRenderer water;

    private void Start()
    {
        if (waterFrames == null || waterFrames.Length == 0) return;
        Transform visual = transform.Find("Visual");
        SpriteRenderer pot = visual != null ? visual.GetComponent<SpriteRenderer>() : null;
        if (pot == null) return;
        GameObject layer = new GameObject("Water");
        layer.layer = visual.gameObject.layer;
        layer.transform.SetParent(visual, false);
        water = layer.AddComponent<SpriteRenderer>();
        water.sharedMaterial = pot.sharedMaterial;
        water.sortingLayerID = pot.sortingLayerID;
        water.sortingOrder = pot.sortingOrder + 1;
        ShowFrame();
    }

    private void Update()
    {
        if (water != null) ShowFrame();
    }

    private void ShowFrame()
    {
        int frame = Mathf.FloorToInt(Time.unscaledTime * waterFps) % waterFrames.Length;
        water.sprite = waterFrames[Mathf.Max(0, frame)];
    }
}
