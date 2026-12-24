using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

// screen shake (Tommy, 2026-12-24: "make it so that a method call shakes the screen. can be a one-tick thing, or a
// longtime shake"). call it from anywhere (the acorn knight's shield hits and the sunflower's sunray do):
//   ScreenShake.Bump(pixels)               one jolt that springs back and settles in BumpSeconds (0.15 s)
//   ScreenShake.Bump(pixels, 0)            the view jumps for a single frame only
//   ScreenShake.Shake(pixels, seconds)     a shake that keeps going that long, easing out over its last part
//   int shake = ScreenShake.Begin(pixels)  a shake that keeps going until ScreenShake.End(shake), then eases out
//                                          (for something whose length isn't known when it starts, like a beam)
//   ScreenShake.StopAll()                  ends every shake now
// pixels is how far the view may move, in game pixels (64 to a unit), and it moves by whole game pixels, so the art
// stays crisp. a long shake set under 1 pixel moves a whole pixel on an even share of its steps (0.5 every other step;
// Tommy halved the sunray's 1 to 0.5, 2026-12-24, see Steady). shakes at the same time don't add up: the strongest one
// at each moment shows. it runs on real time, so the game speed doesn't change it, and it waits while the game is
// paused (the view rests meanwhile). only the world shakes: the camera is moved after everything else has moved it this
// frame but before the HUD is laid out (a HUD drawn through the camera follows it and stays put on screen), and put
// back as soon as the frame is drawn, so the HUD, mouse clicks and the camera's own panning (CameraFit) never see it.
// the view also closes in by the shake's size while it shakes (about half a percent for 3 pixels), so a view that shows
// the map edge to edge never shows past the map. it lives on each scene's main camera, added the first time it's
// needed. to try it in the editor or a development build: Alt+K bumps, Alt+L shakes for 2 seconds
[DisallowMultipleComponent]
[DefaultExecutionOrder(10000)]
public class ScreenShake : MonoBehaviour
{
    // how long a bump takes to settle, in seconds
    public const float BumpSeconds = 0.15f;
    // the game's pixels in a world unit
    private const float PixelsPerUnit = 64f;
    // how fast a long shake moves about
    private const float ShakeSpeed = 18f;
    // a long shake eases out over its last part: this many seconds, or half of it when it is shorter
    private const float MaxEaseOut = 0.3f;

    private struct Wave
    {
        public float pixels, seconds, elapsed, seed;
        public bool bump;
        // what Begin handed out for it, 0 for the rest and once it is ended
        public int id;
        public Vector2 direction;
    }

    private readonly List<Wave> waves = new List<Wave>();
    private static int lastId;
    private Camera cam;
    // the camera as the game left it this frame, and as the shake set it, while a shake has it moved
    private bool moved;
    private Vector3 restPosition, shakenPosition;
    private float restSize, shakenSize;

    // one jolt: the view jumps that many game pixels in a random way, springs back past the middle and settles within
    // seconds (0 or less: it jumps for one frame only)
    public static void Bump(float pixels = 3f, float seconds = BumpSeconds)
    {
        ScreenShake shaker = OnMainCamera(true);
        if (shaker == null || pixels <= 0f) return;
        float angle = Random.value * Mathf.PI * 2f;
        shaker.waves.Add(new Wave
        {
            pixels = pixels,
            seconds = Mathf.Max(0f, seconds),
            bump = true,
            direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)),
        });
    }

    // a shake of up to that many game pixels that keeps going for seconds, easing out at the end
    public static void Shake(float pixels, float seconds)
    {
        ScreenShake shaker = OnMainCamera(true);
        if (shaker == null || pixels <= 0f || seconds <= 0f) return;
        shaker.waves.Add(new Wave { pixels = pixels, seconds = seconds, seed = Random.value * 100f });
    }

    // a shake of up to that many game pixels that keeps going until End is called with what this returns; 0 when there
    // is no camera to shake (End takes 0 and does nothing)
    public static int Begin(float pixels)
    {
        ScreenShake shaker = OnMainCamera(true);
        if (shaker == null || pixels <= 0f) return 0;
        int id = ++lastId;
        shaker.waves.Add(new Wave { pixels = pixels, seconds = float.PositiveInfinity, seed = Random.value * 100f, id = id });
        return id;
    }

    // ends a shake Begin started: it eases out over the next MaxEaseOut seconds
    public static void End(int shake)
    {
        if (shake == 0) return;
        ScreenShake shaker = OnMainCamera(false);
        if (shaker == null) return;
        for (int i = 0; i < shaker.waves.Count; i++)
        {
            Wave wave = shaker.waves[i];
            if (wave.id != shake) continue;
            wave.seconds = wave.elapsed + MaxEaseOut;
            wave.id = 0;
            shaker.waves[i] = wave;
            return;
        }
    }

    public static void StopAll()
    {
        ScreenShake shaker = OnMainCamera(false);
        if (shaker != null) shaker.waves.Clear();
    }

    private static ScreenShake OnMainCamera(bool add)
    {
        Camera main = Camera.main;
        if (main == null) return null;
        ScreenShake shaker = main.GetComponent<ScreenShake>();
        if (shaker == null && add) shaker = main.gameObject.AddComponent<ScreenShake>();
        return shaker;
    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    // so the keys work before anything has shaken: every scene's main camera gets its shaker once the scene is in
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AddForTrying()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        OnMainCamera(true);
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => OnMainCamera(true);
#endif

    private void Awake() => cam = GetComponent<Camera>();

    private void OnEnable() => RenderPipelineManager.endCameraRendering += OnCameraDrawn;

    private void OnDisable()
    {
        RenderPipelineManager.endCameraRendering -= OnCameraDrawn;
        PutBack();
    }

    private void LateUpdate()
    {
        // still moved from a frame that wasn't drawn: back to rest before this frame's shake
        PutBack();
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        if (DebugKeys.Pressed(UnityEngine.InputSystem.Key.K)) Bump();
        if (DebugKeys.Pressed(UnityEngine.InputSystem.Key.L)) Shake(3f, 2f);
#endif
        if (waves.Count == 0 || cam == null || Time.timeScale <= 0f) return;

        // the strongest wave this frame: its size now, and the whole game pixels it moves the view
        float strongest = 0f;
        Vector2 offset = Vector2.zero;
        float dt = Time.unscaledDeltaTime;
        for (int i = waves.Count - 1; i >= 0; i--)
        {
            Wave wave = waves[i];
            bool oneFrame = wave.seconds <= 0f;
            if (!oneFrame && wave.elapsed >= wave.seconds)
            {
                waves.RemoveAt(i);
                continue;
            }

            float size;
            Vector2 step;
            if (wave.bump)
            {
                float done = oneFrame ? 0f : wave.elapsed / wave.seconds;
                float left = 1f - done;
                size = wave.pixels * left * left;
                // out, back past the middle, and in again as it settles. one set under a pixel moves a whole one only
                // where its way reaches past 1 minus half its size (PastEdge)
                Vector2 unit = wave.direction * Mathf.Cos(done * 3f * Mathf.PI);
                step = wave.pixels >= 1f
                    ? new Vector2(Mathf.Round(unit.x * size), Mathf.Round(unit.y * size))
                    : new Vector2(PastEdge(unit.x, size), PastEdge(unit.y, size));
            }
            else
            {
                float ease = Mathf.Clamp01((wave.seconds - wave.elapsed) / Mathf.Min(MaxEaseOut, wave.seconds * 0.5f));
                size = wave.pixels * ease * ease;
                step = wave.pixels >= 1f ? Wander(wave, size) : Steady(wave, size);
            }
            if (size > strongest)
            {
                strongest = size;
                offset = step;
            }

            if (oneFrame) waves.RemoveAt(i);
            else
            {
                wave.elapsed += dt;
                waves[i] = wave;
            }
        }

        // a frame that comes to no move still closes in, so the view doesn't step in and out
        if (strongest <= 0f) return;

        restPosition = transform.position;
        restSize = cam.orthographicSize;
        transform.position = restPosition + (Vector3)(offset / PixelsPerUnit);
        // closed in by at least the shake's size, so the moved view stays inside the one at rest
        if (cam.orthographic) cam.orthographicSize = Mathf.Max(0.01f, restSize - Mathf.Ceil(strongest) / PixelsPerUnit);
        shakenPosition = transform.position;
        shakenSize = cam.orthographicSize;
        moved = true;
    }

    // a whole pixel to v's side when v reaches past 1 minus half the size, none otherwise: at size 1 the same as rounding,
    // smaller sizes move less often, and size 0 never (a bump set under a pixel)
    private static float PastEdge(float v, float size) => Mathf.Abs(v) > 1f - size * 0.5f ? Mathf.Sign(v) : 0f;

    // a long shake of a pixel or more wanders on perlin noise, its own on each axis, rounded to whole pixels
    private static Vector2 Wander(Wave wave, float size)
    {
        float x = Mathf.PerlinNoise(wave.seed, wave.elapsed * ShakeSpeed) * 2f - 1f;
        float y = Mathf.PerlinNoise(wave.seed + 31.7f, wave.elapsed * ShakeSpeed) * 2f - 1f;
        // perlin noise stays near its middle, so it is stretched to reach the full size now and then
        return new Vector2(Mathf.Round(Mathf.Clamp(x * 1.6f, -1f, 1f) * size), Mathf.Round(Mathf.Clamp(y * 1.6f, -1f, 1f) * size));
    }

    // a long shake set under a pixel can't move part of one: it moves a whole pixel up, down, left or right (picked by
    // the step) on an even share of its steps, ShakeSpeed of them a second, the share its size is (0.5: every other step,
    // so 9 moves a second). spread evenly it keeps a steady buzz; moving where noise passed a line (PastEdge) came in bursts
    // with still gaps between (Tommy, 2026-12-24: "it looks like it stops for a bit then shakes, then stop")
    private static Vector2 Steady(Wave wave, float size)
    {
        int step = Mathf.FloorToInt(wave.elapsed * ShakeSpeed);
        if (Mathf.FloorToInt((step + 1) * size) <= Mathf.FloorToInt(step * size)) return Vector2.zero;
        uint h = (uint)step * 0x9E3779B1u + (uint)(wave.seed * 7919f);
        h ^= h >> 16;
        h *= 0x85EBCA6Bu;
        h ^= h >> 13;
        switch (h & 3u)
        {
            case 0u: return Vector2.right;
            case 1u: return Vector2.left;
            case 2u: return Vector2.up;
            default: return Vector2.down;
        }
    }

    private void OnCameraDrawn(ScriptableRenderContext context, Camera drawn)
    {
        if (drawn == cam) PutBack();
    }

    // back where the game had the camera, unless something else has moved or zoomed it since
    private void PutBack()
    {
        if (!moved) return;
        moved = false;
        if (transform.position == shakenPosition) transform.position = restPosition;
        if (cam != null && Mathf.Approximately(cam.orthographicSize, shakenSize)) cam.orthographicSize = restSize;
    }
}
