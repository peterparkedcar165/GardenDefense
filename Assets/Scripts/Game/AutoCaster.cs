using System.Collections.Generic;
using UnityEngine;

// auto cast (Tommy, 2026-12-24, GD - Auto Cast Prompt): while the Auto Cast button is on (GameSettings.AutoCast), every
// plant whose skill is ready is asked for its best cast (Plant.PlanAutoCast) every quarter second of game time, the plants
// spread over the frames, and casts it once it scores the plant's PlantData.autoCastMinScore (Plant.TryAutoCast). only
// while a level runs: started, its first wave begun, not paused, not over, no tutorial up. a plant whose skill (or bond)
// the player is aiming right now is left alone. casting by hand works either way. one for the whole game, made on start
public class AutoCaster : MonoBehaviour
{
    public const float CheckInterval = 0.25f;

    private static AutoCaster instance;
    private readonly Dictionary<Plant, float> nextCheck = new Dictionary<Plant, float>();
    private readonly List<Plant> plants = new List<Plant>();
    private readonly List<Plant> gone = new List<Plant>();
    private int spread;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (instance != null) return;
        GameObject go = new GameObject("AutoCaster");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<AutoCaster>();
    }

    // a level is being played right now, the time when plants may cast by themselves
    public static bool LevelRunning
    {
        get
        {
            GameManager gm = GameManager.instance;
            if (gm == null || !gm.IsGameActive || !gm.HasStarted || gm.IsPaused || gm.IsLevelOver) return false;
            if (Time.timeScale <= 0f) return false;
            if (TutorialManager.instance != null && TutorialManager.instance.IsAnyTutorialActive) return false;
            ProceduralLevel level = ProceduralLevel.Instance;
            return level == null || level.CurrentWave >= 1;
        }
    }

    private void Update()
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        // Alt+A: every plant's plan and its score over it, to tune autoCastMinScore (DebugKeys, like the other cheats)
        if (DebugKeys.Pressed(UnityEngine.InputSystem.Key.A)) overlay = !overlay;
#endif
        bool casting = GameSettings.AutoCast && LevelRunning;
        if (!casting && !overlay) return;

        float now = Time.time;
        plants.Clear();
        plants.AddRange(Plant.allPlants);
        foreach (Plant plant in plants)
        {
            if (plant == null || !plant.IsAlive) continue;
            if (!nextCheck.TryGetValue(plant, out float due))
            {
                // its first check somewhere in the next quarter second, each new plant a step further on, so they don't
                // all think on one frame
                due = now + Mathf.Repeat(++spread * 0.618034f, 1f) * CheckInterval;
                nextCheck[plant] = due;
            }
            if (now < due) continue;
            nextCheck[plant] = now + CheckInterval;
            if (casting && plant.SkillReady) plant.TryAutoCast(true);
            else if (overlay) plant.TryAutoCast(false);
        }

        if (nextCheck.Count > plants.Count + 16) ForgetGone();
    }

    // plants destroyed since (uprooted, dead, the level left) are let go
    private void ForgetGone()
    {
        gone.Clear();
        foreach (Plant plant in nextCheck.Keys)
            if (plant == null) gone.Add(plant);
        foreach (Plant plant in gone) nextCheck.Remove(plant);
    }

    // ---------- the debug overlay (Alt+A, editor and development builds) ----------

    private bool overlay;

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    private GUIStyle label;
    private static readonly Color Casts = new Color(0.45f, 1f, 0.45f), Waits = new Color(1f, 0.85f, 0.35f), Idle = new Color(0.8f, 0.8f, 0.8f);

    private void OnGUI()
    {
        if (!overlay || Event.current.type != EventType.Repaint) return;
        Camera cam = Camera.main;
        if (cam == null) return;
        if (label == null)
        {
            label = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 13, fontStyle = FontStyle.Bold };
            label.normal.textColor = Color.white;
        }

        GUI.color = Color.white;
        GUI.Label(new Rect(10f, 10f, 520f, 22f), $"Auto Cast {(GameSettings.AutoCast ? "on" : "off")} (Alt+A hides this): score / bar", label);
        foreach (Plant plant in Plant.allPlants)
        {
            if (plant == null || !plant.IsAlive) continue;
            AutoCastPlan plan = plant.LastAutoCastPlan;
            float bar = plant.AutoCastMinScore;
            bool good = plan.CanCast && plan.score >= bar;
            string state = !plant.SkillUnlocked ? "locked" : !plant.SkillReady ? "charging" : good ? "casts" : "waits";
            Color colour = !plant.SkillReady ? Idle : good ? Casts : Waits;

            Vector3 head = cam.WorldToScreenPoint(plant.transform.position + Vector3.up * 0.9f);
            if (head.z < 0f) continue;
            Vector2 at = new Vector2(head.x, Screen.height - head.y);
            Shadowed(new Rect(at.x - 80f, at.y - 11f, 160f, 22f), $"{plan.score:0.#} / {bar:0.#} {state}", colour);

            if (!plan.hasAim) continue;
            Vector3 aimScreen = cam.WorldToScreenPoint(plan.aim);
            Vector2 aim = new Vector2(aimScreen.x, Screen.height - aimScreen.y);
            Vector3 footScreen = cam.WorldToScreenPoint(plant.transform.position);
            Line(new Vector2(footScreen.x, Screen.height - footScreen.y), aim, new Color(colour.r, colour.g, colour.b, 0.6f), 2f);
            Shadowed(new Rect(aim.x - 10f, aim.y - 11f, 20f, 22f), "X", colour);
        }
        GUI.color = Color.white;
    }

    private void Shadowed(Rect rect, string text, Color colour)
    {
        GUI.color = Color.black;
        GUI.Label(new Rect(rect.x + 1f, rect.y + 1f, rect.width, rect.height), text, label);
        GUI.color = colour;
        GUI.Label(rect, text, label);
    }

    private static void Line(Vector2 a, Vector2 b, Color colour, float width)
    {
        float length = Vector2.Distance(a, b);
        if (length < 1f) return;
        Matrix4x4 before = GUI.matrix;
        GUI.color = colour;
        GUIUtility.RotateAroundPivot(Mathf.Atan2(b.y - a.y, b.x - a.x) * Mathf.Rad2Deg, a);
        GUI.DrawTexture(new Rect(a.x, a.y - width * 0.5f, length, width), Texture2D.whiteTexture);
        GUI.matrix = before;
    }
#endif
}
