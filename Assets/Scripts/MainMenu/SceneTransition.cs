using UnityEngine;
using UnityEngine.SceneManagement;
using System.Collections;


public class SceneTransition : MonoBehaviour
{

    [SerializeField] private CanvasGroup canvasGroup;
    float fadeSpeed;

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        
    }

    // Update is called once per frame
    void Update()
    {
        
    }
    
    static SceneTransition instance;

    void Awake()
    {
        if (instance != null) { Destroy(gameObject); return; }
        instance = this;
        DontDestroyOnLoad(gameObject);
        canvasGroup.alpha = 0;
        canvasGroup.blocksRaycasts = false;
        fadeSpeed = 2.5f;
        // the fade covers everything, a level's end screens too (their overlay canvas is at 500; Tommy, 2026-11-29:
        // the Game Over screen should fade out with the screen): drawn as an overlay above them. it was a camera canvas
        // at 10, drawn under every overlay canvas
        Canvas canvas = canvasGroup.GetComponentInParent<Canvas>(true);
        if (canvas != null)
        {
            canvas = canvas.rootCanvas;
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 1000;
        }
    }

    public static bool IsTransitioning { get; private set; }
    private bool isTransitioning = false;

    public IEnumerator FadeToScene(string sceneName) => FadeAndLoad(() => SceneManager.LoadScene(sceneName));

    // the same, with something done just before the scene loads (a level's end screens start time again there)
    public IEnumerator FadeToScene(string sceneName, System.Action beforeLoad) => FadeAndLoad(() => { beforeLoad?.Invoke(); SceneManager.LoadScene(sceneName); });

#if UNITY_EDITOR
    // a scene that isn't in the build settings (an editor test copy, e.g. Level7_CliffTest), by its asset
    // path: editor only
    public IEnumerator FadeToScenePath(string path) => FadeAndLoad(() =>
        UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(path, new LoadSceneParameters(LoadSceneMode.Single)));
#endif

    // a fade to black and back with something done while the screen is dark and no scene loaded: a screen opened over
    // the scene as if it were a scene of its own (the Nursery, Tommy 2026-11-30: "nursery is a whole different scene")
    public IEnumerator FadeThrough(System.Action whileDark) => FadeAndLoad(whileDark);

    // the scene being played again behind the fade (Game Over's Restart), with something done just before it reloads
    public IEnumerator FadeToReload(System.Action beforeLoad) => FadeAndLoad(() => { beforeLoad?.Invoke(); ReloadActiveScene(); });

    // reloads the scene being played (restart). a test copy missing from the build settings can't be
    // loaded by name, so in the editor it's loaded by its path
    public static void ReloadActiveScene()
    {
        Scene scene = SceneManager.GetActiveScene();
#if UNITY_EDITOR
        if (SceneUtility.GetBuildIndexByScenePath(scene.path) < 0)
        {
            UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(scene.path, new LoadSceneParameters(LoadSceneMode.Single));
            return;
        }
#endif
        SceneManager.LoadScene(scene.name);
    }

    private IEnumerator FadeAndLoad(System.Action load)
    {
        if (isTransitioning) yield break;
        isTransitioning = true;
        IsTransitioning = true;
        canvasGroup.blocksRaycasts = true;

        while (canvasGroup.alpha < 1)
        {
            canvasGroup.alpha += fadeSpeed * Time.unscaledDeltaTime;
            yield return null;
        }

        load();

        while (canvasGroup.alpha > 0)
        {
            canvasGroup.alpha -= fadeSpeed * Time.unscaledDeltaTime;
            yield return null;
        }

        canvasGroup.blocksRaycasts = false;
        isTransitioning = false;
        IsTransitioning = false;
    }
}
