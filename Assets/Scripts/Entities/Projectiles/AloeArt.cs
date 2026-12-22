using UnityEngine;

// looks for the aloe vera (Tommy, 2026-12-11, GD - Aloe Vera Water Gun Prompt): her puddle is Tommy's art since
// 2026-12-19 (AloeVeraData.puddleSprite, PuddleFor), the round puddle drawn here only when her data has none; the wave crest
// is drawn in code. both in her puddle's mint gel (Tommy, 2026-12-19: the wave to match the new puddle; her blues before).
// each drawn one is made once and shared. they use her own sprite material, so they are lit like the plants
public static class AloeArt
{
    // colours of her puddle art: its body greens and its shine
    private static readonly Color32 Deep  = new Color32(0x89, 0xD1, 0x88, 0xFF);
    private static readonly Color32 Mid   = new Color32(0xAA, 0xE6, 0xAA, 0xFF);
    private static readonly Color32 Light = new Color32(0xD2, 0xF1, 0xCE, 0xFF);
    private static readonly Color32 Foam  = new Color32(0xEE, 0xFE, 0xF2, 0xFF);
    private static readonly Color32 Clear = new Color32(0, 0, 0, 0);

    private static Sprite _puddle, _wave;

    public const string PuddleLayer = "Non-Colliders_Ground";
    public const int PuddleOrder = 20;
    // the puddle again over the flower and water pots (Tommy, 2026-12-22: over the pots, still under the plants), shown
    // only where a pot is (PotMask): on the Plants layer over the pots (-4 and lower) and under the range circles (-1) and
    // the plants (0). the puddle itself stays under the insects and the plants' shadows
    public const string OverPotsLayer = "Plants";
    public const int OverPotsOrder = -3;
    public const string WaveLayer = "Plants";
    public const int WaveOrder = 50;

    // her puddle's sprite: her data's art, at full alpha, one tile across at scale 1 like the drawn one
    public static Sprite PuddleFor(AloeVeraData data) => data != null && data.puddleSprite != null ? data.puddleSprite : Puddle;

    // the old placeholder, 32 by 32 pixels, one tile across at scale 1: a flat round puddle, see through, with a light rim
    // and a few glints
    public static Sprite Puddle
    {
        get
        {
            if (_puddle != null) return _puddle;
            const int s = 32;
            Color32[] px = Fill(s, s, Clear);
            Color32 body = Mid; body.a = 0x8C;
            Color32 rim = Light; rim.a = 0xCC;
            Color32 shade = Deep; shade.a = 0x99;
            float c = (s - 1) * 0.5f, r = s * 0.5f;
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c));
                    if (d > r - 0.5f) continue;
                    Color32 col = d > r - 2f ? rim : body;
                    // the lower part a little deeper, like water lying in a dip
                    if (d <= r - 2f && y < c - r * 0.35f) col = shade;
                    Set(px, s, x, y, col);
                }
            Color32 glint = Foam; glint.a = 0xE6;
            int[,] glints = { { 10, 21 }, { 11, 21 }, { 12, 22 }, { 20, 12 }, { 21, 12 }, { 19, 24 } };
            for (int i = 0; i < glints.GetLength(0); i++) Set(px, s, glints[i, 0], glints[i, 1], glint);
            _puddle = Make(px, s, s, s, "AloePuddle");
            return _puddle;
        }
    }

    // 16 by 48 pixels, 16 a tile: three tiles across and one deep at scale 1. it faces right: a foam crest on the right
    // edge, bowed forward in the middle, the water behind it fading out to the left
    public static Sprite Wave
    {
        get
        {
            if (_wave != null) return _wave;
            const int w = 16, h = 48;
            Color32[] px = Fill(w, h, Clear);
            for (int y = 0; y < h; y++)
            {
                float across = (y - (h - 1) * 0.5f) / (h * 0.5f);
                // the crest's front column, further forward in the middle
                int front = Mathf.RoundToInt((w - 1) - 3f * across * across);
                bool edge = y < 2 || y > h - 3;
                for (int x = 0; x <= front; x++)
                {
                    int back = front - x;
                    Color32 col;
                    if (back == 0) col = Foam;
                    else if (back == 1) col = Light;
                    else if (back <= 4) col = Mid;
                    else col = Deep;
                    // fades out behind the crest
                    byte a = (byte)Mathf.Clamp(255 - Mathf.Max(0, back - 3) * 26, 0, 255);
                    if (edge) a = (byte)(a / 2);
                    col.a = a;
                    if (a > 0) Set(px, w, x, y, col);
                }
                // foam flecks just behind the crest
                if ((y * 7) % 5 == 0 && front - 3 >= 0) { Color32 f = Foam; f.a = 0xCC; Set(px, w, front - 3, y, f); }
            }
            _wave = Make(px, w, h, 16f, "AloeWave");
            return _wave;
        }
    }

    // a sprite renderer for one of these, lit like her own body
    public static SpriteRenderer AddRenderer(GameObject go, Sprite sprite, Plant like, string layer, int order)
    {
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        SpriteRenderer body = like != null ? like.MainRenderer : null;
        if (body != null && body.sharedMaterial != null) sr.sharedMaterial = body.sharedMaterial;
        sr.sortingLayerName = layer;
        sr.sortingOrder = order;
        return sr;
    }

    private static Color32[] Fill(int w, int h, Color32 c)
    {
        Color32[] px = new Color32[w * h];
        for (int i = 0; i < px.Length; i++) px[i] = c;
        return px;
    }

    private static void Set(Color32[] px, int w, int x, int y, Color32 c)
    {
        int i = y * w + x;
        if (x >= 0 && x < w && i >= 0 && i < px.Length) px[i] = c;
    }

    private static Sprite Make(Color32[] px, int w, int h, float ppu, string name)
    {
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.SetPixels32(px);
        tex.Apply();
        tex.name = name;
        Sprite sprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), ppu, 0, SpriteMeshType.FullRect);
        sprite.name = name;
        return sprite;
    }
}
