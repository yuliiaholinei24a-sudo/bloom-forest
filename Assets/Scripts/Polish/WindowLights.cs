using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

public class WindowLights : MonoBehaviour
{
    class Window
    {
        public SpriteRenderer off;
        public SpriteRenderer glow;
    }

    Tower tower;
    SpriteRenderer reference;
    float until;
    bool poison;
    readonly List<Window> windows = new List<Window>();

    public static void TryAttach(Tower tower, SpriteRenderer reference, string folder)
    {
        if (tower == null || reference == null || string.IsNullOrEmpty(folder)) return;
        string dir = Path.Combine(Application.streamingAssetsPath, folder);
        string info = Path.Combine(dir, "info.txt");
        if (!File.Exists(info)) return;

        float ppu = 100f, px = 0.5f, py = 0.5f, count = 0f, until = 0.5f, mode = 0f;
        foreach (string line in File.ReadAllLines(info))
        {
            int eq = line.IndexOf('=');
            if (eq <= 0) continue;
            string key = line.Substring(0, eq).Trim();
            float value;
            if (!float.TryParse(line.Substring(eq + 1).Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out value)) continue;
            if (key == "ppu") ppu = Mathf.Max(1f, value);
            else if (key == "pivotx") px = value;
            else if (key == "pivoty") py = value;
            else if (key == "lights") count = value;
            else if (key == "lightsuntil") until = value;
            else if (key == "lightsmode") mode = value;
        }
        if (count < 1f) return;

        WindowLights wl = tower.gameObject.AddComponent<WindowLights>();
        wl.tower = tower;
        wl.reference = reference;
        wl.until = until;
        wl.poison = mode > 0.5f;
        Vector2 pivot = new Vector2(px, py);
        for (int k = 0; k < (int)count; k++)
        {
            Sprite off = Load(Path.Combine(dir, "win_" + k + ".png"), pivot, ppu);
            Sprite glow = Load(Path.Combine(dir, "glow_" + k + ".png"), pivot, ppu);
            if (off == null && glow == null) continue;

            Window w = new Window();
            w.off = wl.Layer("WindowOff_" + k, off, 2);
            w.glow = wl.Layer("WindowGlow_" + k, glow, 3);
            wl.windows.Add(w);
        }
    }

    SpriteRenderer Layer(string name, Sprite sprite, int orderOffset)
    {
        if (sprite == null) return null;
        GameObject go = new GameObject(name);
        go.transform.SetParent(reference.transform, false);
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sortingLayerID = reference.sortingLayerID;
        sr.sortingOrder = reference.sortingOrder + orderOffset;
        sr.flipX = reference.flipX;
        sr.enabled = false;
        return sr;
    }

    static Sprite Load(string path, Vector2 pivot, float ppu)
    {
        if (!File.Exists(path)) return null;
        Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        if (!tex.LoadImage(File.ReadAllBytes(path), true)) return null;
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;
        return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), pivot, ppu, 0, SpriteMeshType.FullRect);
    }

    bool on = true;
    float timer = 5f;
    int blinksLeft;
    static readonly bool SoundsOn = false;
    static void LightSound(SoundId id, float volume, float spread)
    {
        if (SoundsOn) SoundFx.PlayVaried(id, volume, spread);
    }

    bool longOff;
    bool wasAlive = true;
    bool[] sparkWas = new bool[0];

    void LightDieSound(bool alive)
    {
        if (wasAlive && !alive && tower != null && !tower.IsDead) LightSound(SoundId.LightDie, 1f, 0f);
        wasAlive = alive;
    }

    void Update()
    {
        float hp = tower != null && tower.Health != null ? tower.Health.Fraction : 0f;
        bool alive = tower != null && !tower.IsDead && hp > until;
        float dt = Time.deltaTime;
        float now = Time.time;

        if (poison)
        {
            UpdatePoison(alive, now);
            return;
        }

        LightDieSound(alive);

        timer -= dt;
        if (timer <= 0f)
        {
            if (on)
            {
                on = false;
                if (Random.value < 0.55f)
                {
                    blinksLeft = Random.Range(1, 3);
                    timer = Random.Range(0.06f, 0.16f);
                    if (alive) LightSound(SoundId.LightFlicker, 1f, 0.1f);
                }
                else
                {
                    blinksLeft = 0;
                    timer = Random.Range(1.5f, 4f);
                    if (alive) LightSound(SoundId.LightOff, 1f, 0.05f);
                    longOff = true;
                }
            }
            else
            {
                on = true;
                if (blinksLeft > 0)
                {
                    blinksLeft--;
                    timer = Random.Range(0.06f, 0.14f);
                }
                else
                {
                    timer = Random.Range(5f, 12f);
                    if (alive && longOff) LightSound(SoundId.LightOn, 1f, 0.05f);
                    longOff = false;
                }
            }
        }

        float candle = 0.85f + 0.1f * Mathf.Sin(now * 6.3f) + 0.05f * Mathf.Sin(now * 13.7f);
        for (int i = 0; i < windows.Count; i++)
        {
            Window w = windows[i];
            bool lit = alive && on;
            if (w.off != null)
            {
                w.off.enabled = alive && !on;
                w.off.flipX = reference.flipX;
            }
            if (w.glow != null)
            {
                w.glow.enabled = lit;
                w.glow.flipX = reference.flipX;
                w.glow.color = new Color(1f, 1f, 1f, candle);
            }
        }
    }

    static readonly Color PoisonViolet = new Color(0.78f, 0.45f, 1f, 1f);
    static readonly Color PoisonGreen = new Color(0.55f, 1f, 0.7f, 1f);
    static readonly Color PoisonPink = new Color(1f, 0.55f, 0.9f, 1f);

    void UpdatePoison(bool alive, float now)
    {
        LightDieSound(alive);
        if (sparkWas.Length != windows.Count) sparkWas = new bool[windows.Count];

        for (int i = 0; i < windows.Count; i++)
        {
            Window w = windows[i];
            if (w.off != null) w.off.enabled = false;
            if (w.glow == null) continue;
            w.glow.enabled = alive;
            if (!alive) continue;
            w.glow.flipX = reference.flipX;

            float slow = Mathf.PerlinNoise(now * 0.7f, i * 3.1f);
            float fast = Mathf.PerlinNoise(now * 6f, 7.7f + i);
            float spark = Mathf.PerlinNoise(now * 17f, 2.3f + i);
            float a = 0.45f + 0.45f * slow + 0.25f * (fast - 0.5f);
            if (spark > 0.78f) a *= 0.35f;
            bool glitch = spark > 0.78f;
            if (glitch && !sparkWas[i]) LightSound(SoundId.LightFlicker, 0.6f, 0.15f);
            sparkWas[i] = glitch;
            if (spark < 0.18f) a = Mathf.Min(1f, a * 1.35f);
            Color c = Color.Lerp(PoisonViolet, PoisonGreen, Mathf.Clamp01(Mathf.PerlinNoise(now * 0.4f, 11f + i) * 1.4f - 0.4f));
            c = Color.Lerp(c, PoisonPink, Mathf.Clamp01(Mathf.PerlinNoise(now * 0.9f, 23f) - 0.55f) * 2f);
            c.a = Mathf.Clamp01(a);
            w.glow.color = c;
        }
    }
}
