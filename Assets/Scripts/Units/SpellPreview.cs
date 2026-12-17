using System.Collections.Generic;
using UnityEngine;

public class SpellPreview : MonoBehaviour
{
    const int GlowPixels = 44;
    const int GlowFrames = 6;
    const float GlowFps = 8f;
    const int MaxMotes = 12;

    static readonly Dictionary<string, Sprite[]> glowCache = new Dictionary<string, Sprite[]>();

    SpriteRenderer glow;
    Sprite[] frames;
    bool water;
    float radius;
    Color main, accent;
    float t, moteTimer;

    class Mote { public SpriteRenderer sr; public Vector2 local; public float age, life, speed, drift; }
    readonly List<Mote> motes = new List<Mote>();

    public static SpellPreview Create(SpellData spell)
    {
        GameObject go = new GameObject("SpellPreview");
        SpellPreview preview = go.AddComponent<SpellPreview>();
        preview.Build(spell);
        return preview;
    }

    void Build(SpellData spell)
    {
        radius = spell.radius;
        main = spell.mainColor;
        accent = spell.accentColor;
        water = spell.effect == SpellEffect.Heal;
        frames = Glow(spell);
        glow = PixelSprites.Spawn(transform, "Glow", frames[0], Color.white, radius * 2f, 905);
    }

    public void MoveTo(Vector2 worldPoint)
    {
        transform.position = new Vector3(worldPoint.x, worldPoint.y, 0f);
    }

    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        t += dt;
        if (glow != null)
        {
            glow.sprite = frames[(int)(t * GlowFps) % frames.Length];
            float breath = 0.88f + 0.12f * Mathf.Sin(t * (water ? 3f : 6f));
            glow.color = new Color(1f, 1f, 1f, breath);
        }

        moteTimer -= dt;
        if (moteTimer <= 0f && motes.Count < MaxMotes)
        {
            moteTimer = water ? 0.16f : 0.09f;
            Mote m = new Mote();
            Vector2 p = Random.insideUnitCircle * radius * 0.8f;
            m.local = p;
            m.life = water ? Random.Range(0.8f, 1.2f) : Random.Range(0.45f, 0.75f);
            m.speed = water ? Random.Range(0.5f, 0.9f) : Random.Range(1.2f, 2f);
            m.drift = Random.Range(0f, 6.28f);
            Color c = Random.value < 0.5f ? accent : main;
            m.sr = PixelSprites.Spawn(transform, water ? "Bubble" : "Ember", water ? PixelSprites.Orb() : PixelSprites.Square(), c,
                                      water ? 0.2f : 0.12f, 906);
            motes.Add(m);
        }
        for (int i = motes.Count - 1; i >= 0; i--)
        {
            Mote m = motes[i];
            m.age += dt;
            if (m.sr == null || m.age >= m.life)
            {
                if (m.sr != null) Destroy(m.sr.gameObject);
                motes.RemoveAt(i);
                continue;
            }
            float k = m.age / m.life;
            float wobble = water ? Mathf.Sin(m.drift + m.age * 5f) * 0.12f : Mathf.Sin(m.drift + m.age * 11f) * 0.05f;
            Vector2 p = m.local + new Vector2(wobble, m.speed * m.age);
            float px = radius * 2f / GlowPixels;
            m.sr.transform.localPosition = new Vector3(Mathf.Round(p.x / px) * px, Mathf.Round(p.y / px) * px, 0f);
            Color c = m.sr.color;
            c.a = 1f - k * k;
            m.sr.color = c;
        }
    }

    public static Sprite[] Glow(SpellData spell)
    {
        return Glow(spell.effect == SpellEffect.Heal, spell.mainColor, spell.accentColor);
    }

    public static Sprite[] Glow(bool water, Color mainColor, Color accentColor)
    {
        string key = (water ? "w" : "f") + ColorUtility.ToHtmlStringRGB(mainColor) + ColorUtility.ToHtmlStringRGB(accentColor);
        Sprite[] cached;
        if (glowCache.TryGetValue(key, out cached) && cached != null && cached[0] != null) return cached;

        Sprite[] list = new Sprite[GlowFrames];
        for (int f = 0; f < GlowFrames; f++) list[f] = MakeGlow(water, f, mainColor, accentColor);
        glowCache[key] = list;
        return list;
    }

    static readonly float[] Bayer = { 0f, 0.5f, 0.75f, 0.25f };

    static Sprite MakeGlow(bool water, int frame, Color main, Color accent)
    {
        int n = GlowPixels;
        Color32[] px = new Color32[n * n];
        float c = (n - 1) * 0.5f;
        float R = n * 0.5f - 0.5f;
        float phase = frame * Mathf.PI * 2f / GlowFrames;

        Color[] colors = { main, Color.Lerp(main, accent, 0.3f), Color.Lerp(main, accent, 0.7f), Color.Lerp(accent, Color.white, 0.35f) };
        float[] alphas = { 0.14f, 0.3f, 0.5f, 0.75f };

        for (int y = 0; y < n; y++)
        {
            for (int x = 0; x < n; x++)
            {
                float dx = x - c, dy = y - c;
                float d = Mathf.Sqrt(dx * dx + dy * dy) / R;
                float a = Mathf.Atan2(dy, dx);

                float edge = water
                    ? 0.94f + 0.04f * Mathf.Sin(a * 6f + phase)
                    : 0.93f + 0.03f * Mathf.Sin(a * 7f + phase * 2f) + 0.025f * Mathf.Sin(a * 11f - phase * 3f + 1.7f);
                float v = d / edge;
                if (v > 1f) continue;

                Color col;
                float alpha;
                if (v > 0.9f)
                {
                    col = Color.Lerp(main, accent, 0.25f);
                    alpha = 0.55f;
                }
                else
                {
                    float level = (1f - v / 0.9f) * 4.4f + Bayer[(y & 1) * 2 + (x & 1)] - 0.5f;
                    int li = Mathf.Clamp(Mathf.FloorToInt(level), 0, 3);
                    col = colors[li];
                    alpha = alphas[li];
                }
                px[y * n + x] = new Color(col.r, col.g, col.b, alpha);
            }
        }

        Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        tex.name = "spell_glow";
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.SetPixels32(px);
        tex.Apply(false);
        Sprite s = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n, 0, SpriteMeshType.FullRect);
        s.name = "spell_glow";
        return s;
    }
}
