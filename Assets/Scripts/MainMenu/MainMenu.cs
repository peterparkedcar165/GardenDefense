using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class MainMenu : MonoBehaviour
{
    [SerializeField] private Button[] buttons;
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        // the buttons are saved in the scene by Tools > Garden Defense > Bake Planks in Open Scene; this runs
        // anyway (it changes nothing on an up to date scene), so a scene baked with older buttons still shows
        // the current ones
        SkinButtons();
        foreach (Button b in buttons)
            b.interactable = true;
    }

    // the menu's buttons big (Tommy, 2026-11-25): each button becomes a plank button in place
    // (PlankButton.Adopt, so its own onClick wiring stays), Tommy's large leafy button, at 1.5 times its
    // size (1 art px = 3 canvas units), all as wide as the widest (every word fits the art's own 119 px, so
    // it's drawn exactly as made), Play green, Exit red, the rest yellow; the NOT IMPLEMENTED note sits
    // beside its button. running it again changes nothing, so the editor's bake and the scene starting agree.
    // Tommy, 2026-11-29: Plant Growth only shows once a plant has earned exp, Exit moving up into its place;
    // the shown buttons are one evenly spaced column from Play's place down, every plank's edges on whole art
    // pixels (the planks are an odd number of art px wide and tall, so centred on a whole unit their edges
    // fell between screen pixels at 1080)
    private const float PlankScale = 1.5f;
    // 4 art px between two buttons
    private const float PlankGap = 12f;
    // canvas units per art pixel at PlankScale
    private const float ArtPx = 2f * PlankScale;

    private Transform MenuCanvas => buttons != null && buttons.Length > 0 && buttons[0] != null ? buttons[0].transform.parent : null;

    // Plant Growth waits for the first plant exp of the save. the editor's bake always shows it, so the scene
    // is saved with every button
    private static bool ShowsPlantGrowth =>
        !Application.isPlaying || SaveManager.instance == null || SaveManager.instance.saveData.HasAnyPlantExp;

    // a centre that puts the near edge of something halfSize across on a whole art pixel
    private static float OnArtPixels(float centre, float halfSize) => Mathf.Round((centre - halfSize) / ArtPx) * ArtPx + halfSize;

    public void SkinButtons()
    {
        Transform canvas = MenuCanvas;
        if (canvas == null) return;
        GameControlsStyle look = GameControlsStyle.Instance;
        TMPro.TMP_FontAsset font = InsectShowcaseStyle.Instance.font;

        // every shown button on the menu's canvas, top to bottom as the scene has them
        var rows = new System.Collections.Generic.List<(RectTransform rect, float y, PlankButton plank)>();
        foreach (Transform child in canvas)
        {
            Button button = child.GetComponent<Button>();
            if (button == null || !(child is RectTransform rect)) continue;
            GameControlsStyle.ButtonColors colors = child.name == "PlayButton" ? look.start : child.name == "QuitButton" ? look.danger : look.pause;
            PlankButton plank = PlankButton.Adopt(button, colors, font, true);
            // the Encyclopedia is Discoveries to players (Tommy, 2026-11-29: Encyclopedia implies a book)
            if (child.name == "EncyclopediaButton") plank.SetLabel("Discoveries");
            if (child.name == "SkillTree")
            {
                child.gameObject.SetActive(ShowsPlantGrowth);
                if (!ShowsPlantGrowth) continue;
            }
            rows.Add((rect, rect.anchoredPosition.y, plank));
        }
        if (rows.Count == 0) return;
        rows.Sort((a, b) => b.y.CompareTo(a.y));

        float width = 0f, height = 0f;
        foreach (var row in rows)
        {
            width = Mathf.Max(width, row.plank.Rect.sizeDelta.x);
            height = row.plank.Rect.sizeDelta.y;
        }
        float halfWidth = width * PlankScale * 0.5f, halfHeight = height * PlankScale * 0.5f;
        float pitch = height * PlankScale + PlankGap;
        float x = OnArtPixels(0f, halfWidth);
        // the top button keeps its place (Play), the rest follow it down
        float firstY = OnArtPixels(rows[0].y, halfHeight);
        for (int i = 0; i < rows.Count; i++)
        {
            RectTransform r = rows[i].rect;
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f);
            r.sizeDelta = new Vector2(width, height);
            r.localScale = Vector3.one * PlankScale;
            r.anchoredPosition = new Vector2(x, firstY - i * pitch);
        }

        // a NOT IMPLEMENTED note goes right of the button it stood beside (Settings). the one beside Discoveries
        // is hidden: Discoveries works (Tommy, 2026-11-29)
        foreach (Transform child in canvas)
        {
            if (!child.name.StartsWith("NotImplementedText") || !(child is RectTransform note)) continue;
            var nearest = rows[0];
            foreach (var row in rows)
                if (Mathf.Abs(row.y - note.anchoredPosition.y) < Mathf.Abs(nearest.y - note.anchoredPosition.y)) nearest = row;
            bool beside = nearest.rect.name != "EncyclopediaButton";
            note.gameObject.SetActive(beside);
            if (!beside) continue;
            note.pivot = new Vector2(0f, 0.5f);
            note.anchoredPosition = new Vector2(x + halfWidth + 24f, nearest.rect.anchoredPosition.y);
            TMPro.TMP_Text label = note.GetComponent<TMPro.TMP_Text>();
            if (label != null) label.horizontalAlignment = TMPro.HorizontalAlignmentOptions.Left;
        }
    }

    private void DisableAllButtons()
    {
        foreach (Button b in buttons)
            b.interactable = false;
    }

    private bool TryStartTransition(string scene)
    {
        if (SceneTransition.IsTransitioning) return false;
        DisableAllButtons();
        SceneTransition transition = FindAnyObjectByType<SceneTransition>();
        transition.StartCoroutine(transition.FadeToScene(scene));
        return true;
    }

    public void OnPlay()
    {
        TryStartTransition("LevelSelector");
    }

    public void OnShop()
    {
        TryStartTransition("Shop");
    }

    public void OnEncyclopedia()
    {
        TryStartTransition("Encyclopedia");
    }

    public void OnSkillTree()
    {
        TryStartTransition("SkillTree");
    }

    public void OnQuit()
    {
        Debug.Log("Quit clicked");
        Application.Quit();
    }
}
