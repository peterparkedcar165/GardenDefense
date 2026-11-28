using UnityEngine;
using UnityEngine.InputSystem;
using TMPro;

public class EncyclopediaManager : MonoBehaviour
{
    [Header("Panels")]
    [SerializeField] private GameObject mainPanel;
    [SerializeField] private GameObject plantsPanel;
    [SerializeField] private GameObject insectsPanel;
    [SerializeField] private GameObject miscPanel;

    [Header("Sub-panels")]
    [SerializeField] private PlantsPanelUI plantsPanelUI;

    [Header("UI")]
    [SerializeField] private TMP_Text titleText;

    private GameObject currentPanel;
    private bool isOnSubPanel = false;
    // the mockup's screen (Tommy, 2026-11-28), built over the canvas in place of the old panels when its data is there
    private EncyclopediaScreen screen;

    void Start()
    {
        Canvas canvas = titleText != null && titleText.canvas != null ? titleText.canvas.rootCanvas : FindAnyObjectByType<Canvas>();
        screen = EncyclopediaScreen.Create(canvas, GoToMainMenu);
        if (screen != null)
        {
            foreach (Transform child in canvas.transform)
                if (child != screen.transform) child.gameObject.SetActive(false);
            return;
        }

        if (plantsPanel)  plantsPanel.SetActive(false);
        if (insectsPanel) insectsPanel.SetActive(false);
        if (miscPanel)    miscPanel.SetActive(false);
        ShowPanel(mainPanel, "Encyclopedia");
    }

    void Update()
    {
        if (Keyboard.current.escapeKey.wasPressedThisFrame && !SceneTransition.IsTransitioning && !TutorialManager.BlocksEscape)
            OnBack();
    }

    public void OnPlants()
    {
        ShowPanel(plantsPanel, "Plants");
        isOnSubPanel = true;
    }

    public void OnInsects()
    {
        ShowPanel(insectsPanel, "Insects");
        isOnSubPanel = true;
    }

    public void OnMiscellaneous()
    {
        ShowPanel(miscPanel, "Miscellaneous");
        isOnSubPanel = true;
    }

    public void OnBack()
    {
        if (screen != null)
        {
            screen.Back();
            return;
        }

        if (plantsPanelUI != null && plantsPanelUI.TryUnpin())
            return;

        if (isOnSubPanel)
        {
            ShowPanel(mainPanel, "Encyclopedia");
            isOnSubPanel = false;
        }
        else
        {
            GoToMainMenu();
        }
    }

    private void ShowPanel(GameObject panel, string title = "")
    {
        if (currentPanel != null)
            currentPanel.SetActive(false);

        currentPanel = panel;
        currentPanel.SetActive(true);

        if (titleText)
            titleText.text = title;
    }

    private void GoToMainMenu()
    {
        // a second Back while the fade runs does nothing
        if (SceneTransition.IsTransitioning) return;
        SceneTransition transition = FindAnyObjectByType<SceneTransition>();
        if (transition != null)
            transition.StartCoroutine(transition.FadeToScene("MainMenu"));
    }
}
