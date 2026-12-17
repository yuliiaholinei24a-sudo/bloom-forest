using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEngine.TextCore.LowLevel;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

public static class UiKit
{
    public const string EnergyName = "Nectar";
    public static readonly Color32 DarkOutline = new Color32(0x18, 0x10, 0x24, 0xFF);
    public static readonly Color32 Night0 = new Color32(0x0E, 0x0A, 0x1C, 0xFF);
    public static readonly Color32 Night1 = new Color32(0x1C, 0x14, 0x32, 0xFF);
    public static readonly Color32 Night2 = new Color32(0x2E, 0x22, 0x50, 0xFF);
    public static readonly Color32 Plum1 = new Color32(0x3A, 0x26, 0x4E, 0xFF);
    public static readonly Color32 Plum2 = new Color32(0x54, 0x38, 0x6C, 0xFF);
    public static readonly Color32 Plum3 = new Color32(0x7A, 0x56, 0x96, 0xFF);
    public static readonly Color32 Lav0 = new Color32(0xA6, 0x86, 0xC4, 0xFF);
    public static readonly Color32 Lav1 = new Color32(0xC8, 0xB0, 0xE0, 0xFF);
    public static readonly Color32 Lav2 = new Color32(0xE6, 0xD8, 0xF4, 0xFF);
    public static readonly Color32 Wood0 = new Color32(0x2C, 0x1C, 0x18, 0xFF);
    public static readonly Color32 Wood1 = new Color32(0x42, 0x2A, 0x20, 0xFF);
    public static readonly Color32 Gold2 = new Color32(0xE2, 0xB6, 0x48, 0xFF);
    public static readonly Color32 Gold3 = new Color32(0xFA, 0xDE, 0x82, 0xFF);
    public static readonly Color32 Gold4 = new Color32(0xFF, 0xF2, 0xBC, 0xFF);
    public static readonly Color32 Cream = new Color32(0xF3, 0xE9, 0xD0, 0xFF);
    public static readonly Color32 Mint0 = new Color32(0x46, 0x70, 0x54, 0xFF);
    public static readonly Color32 Mint1 = new Color32(0x6E, 0xA2, 0x6E, 0xFF);
    public static readonly Color32 Mint2 = new Color32(0xA6, 0xCE, 0x8C, 0xFF);
    public static readonly Color32 Rose1 = new Color32(0xE0, 0x78, 0x90, 0xFF);
    public static readonly Color32 Rose2 = new Color32(0xF8, 0xB0, 0xB8, 0xFF);
    public static readonly Color32 Teal1 = new Color32(0x68, 0xA8, 0xB0, 0xFF);
    public static readonly Color32 Teal2 = new Color32(0xA4, 0xD4, 0xD4, 0xFF);

    static TMP_FontAsset sceneFont, pixelFont, pixelBold, numberFont;
    static bool pixelTried, boldTried, numberTried;

    public static TMP_FontAsset Font
    {
        get { TMP_FontAsset f = Load(ref pixelFont, ref pixelTried, "Fonts/PixelifySans", 80); return f != null ? f : sceneFont; }
        set
        {
            if (value == null || value == pixelFont || value == pixelBold || value == numberFont) return;
            sceneFont = value;
            AddFallback(pixelFont, value); AddFallback(pixelBold, value); AddFallback(numberFont, value);
        }
    }

    public static TMP_FontAsset BoldFont
    {
        get { TMP_FontAsset f = Load(ref pixelBold, ref boldTried, "Fonts/PixelifySans-Bold", 80); return f != null ? f : Font; }
    }

    public const float NumberScale = 1.45f;
    const float NumberStep = 16f;

    static TMP_FontAsset Load(ref TMP_FontAsset cache, ref bool tried, string path, int samplingSize)
    {
        if (cache != null || tried) return cache;
        tried = true;
        Font ttf = Resources.Load<Font>(path);
        if (ttf != null)
            cache = TMP_FontAsset.CreateFontAsset(ttf, samplingSize, 8, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, true);
        if (cache == null) { Debug.LogWarning("UiKit: не знайдено Assets/Resources/" + path + ".ttf"); return null; }
        if (cache.material != null) cache.material.SetFloat(ShaderUtilities.ID_Sharpness, 0.5f);
        AddFallback(cache, sceneFont);
        AddFallback(cache, TMP_Settings.defaultFontAsset);
        return cache;
    }

    static void AddFallback(TMP_FontAsset font, TMP_FontAsset fallback)
    {
        if (font == null || fallback == null || font == fallback) return;
        if (font.fallbackFontAssetTable == null) font.fallbackFontAssetTable = new List<TMP_FontAsset>();
        if (!font.fallbackFontAssetTable.Contains(fallback)) font.fallbackFontAssetTable.Add(fallback);
    }

    public static void ApplyFont(TMP_Text t, bool bold)
    {
        if (t == null) return;
        TMP_FontAsset f = bold ? BoldFont : Font;
        if (f != null) t.font = f;
        if (bold && pixelBold != null) t.fontStyle &= ~FontStyles.Bold;
    }

    public static void ApplyNumberFont(TMP_Text t)
    {
        if (t == null) return;
        Font f = NumberTtf;
        if (f == null) { ApplyFont(t, true); return; }
        float size = Mathf.Max(NumberStep, Mathf.Round(t.fontSize * NumberScale / NumberStep) * NumberStep);
        PixelDigits.Attach(t, f, Mathf.RoundToInt(size));
    }

    static Font numberTtf;
    static bool numberTtfTried;
    static Font NumberTtf
    {
        get
        {
            if (numberTtf != null || numberTtfTried) return numberTtf;
            numberTtfTried = true;
            numberTtf = Resources.Load<Font>("Fonts/monogram");
            if (numberTtf == null) Debug.LogWarning("UiKit: не знайдено Assets/Resources/Fonts/monogram.ttf");
            return numberTtf;
        }
    }

    static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOnPlay()
    {
        cache.Clear();
        sceneFont = pixelFont = pixelBold = numberFont = null;
        pixelTried = boldTried = numberTried = false;
        numberTtf = null;
        numberTtfTried = false;
    }

    static string FilePath(string file)
    {
        return Path.Combine(Path.Combine(Application.streamingAssetsPath, "UI"), file + ".png");
    }

    public static bool HasAssets()
    {
        string[] need =
        {
            "logo", "panel", "btn_play", "btn_again", "btn_menu", "star_full", "star_empty",
            "ribbon_victory", "ribbon_defeat", "ribbon_draw", "ruin_bloomhouse", "ruin_gloomhouse"
        };
        for (int i = 0; i < need.Length; i++)
        {
            if (!File.Exists(FilePath(need[i]))) return false;
        }
        return true;
    }

    public static Sprite Load(string file, int border = 0)
    {
        string key = file + "@" + border;
        Sprite cached;
        if (cache.TryGetValue(key, out cached) && cached != null) return cached;

        string path = FilePath(file);
        if (!File.Exists(path)) return null;

        Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        if (!tex.LoadImage(File.ReadAllBytes(path), false))
        {
            Debug.LogWarning("UiKit: не вдалося прочитати " + path);
            Object.Destroy(tex);
            return null;
        }
        tex.name = file;
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;

        Sprite sprite = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f, 0,
                                      SpriteMeshType.FullRect, new Vector4(border, border, border, border));
        sprite.name = file;
        cache[key] = sprite;
        return sprite;
    }

    public static Sprite Gradient(int steps, params Color32[] keys)
    {
        steps = Mathf.Max(2, steps);
        Texture2D tex = new Texture2D(1, steps, TextureFormat.RGBA32, false);
        Color32[] px = new Color32[steps];
        for (int i = 0; i < steps; i++)
        {
            float t = 1f - (float)i / (steps - 1);
            float f = t * (keys.Length - 1);
            int a = Mathf.Min(keys.Length - 2, (int)f);
            px[i] = Color32.Lerp(keys[a], keys[a + 1], f - a);
        }
        tex.SetPixels32(px);
        tex.Apply();
        tex.name = "ui_gradient";
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;
        return Sprite.Create(tex, new Rect(0f, 0f, 1f, steps), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
    }

    public static Sprite Rays(int size, int count)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        Color32[] px = new Color32[size * size];
        float c = (size - 1) * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = x - c;
                float dy = y - c;
                float r = Mathf.Sqrt(dx * dx + dy * dy) / c;
                byte alpha = 0;
                if (r < 1f)
                {
                    float turn = Mathf.Atan2(dy, dx) / (2f * Mathf.PI) * count;
                    float inWedge = Mathf.Repeat(turn, 1f) < 0.5f ? 1f : 0f;
                    float fade = 1f - r;
                    alpha = (byte)(255f * inWedge * fade * fade);
                }
                px[y * size + x] = new Color32(255, 255, 255, alpha);
            }
        }
        tex.SetPixels32(px);
        tex.Apply();
        tex.name = "ui_rays";
        tex.filterMode = FilterMode.Bilinear;
        tex.wrapMode = TextureWrapMode.Clamp;
        return Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
    }

    public static Sprite Disc(int size, Color32 fill, Color32 shade)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        Color32[] px = new Color32[size * size];
        float c = (size - 1) * 0.5f;
        float r = size * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = x - c;
                float dy = y - c;
                if (dx * dx + dy * dy > r * r) continue;
                float sx = x - (c - size * 0.14f);
                float sy = y - (c + size * 0.12f);
                bool lit = sx * sx + sy * sy < (r * 0.92f) * (r * 0.92f);
                px[y * size + x] = lit ? fill : shade;
            }
        }
        tex.SetPixels32(px);
        tex.Apply();
        tex.name = "ui_disc";
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;
        return Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
    }

    public static RectTransform Rect(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        RectTransform rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        return rt;
    }

    public static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    public static void Place(RectTransform rt, Vector2 anchor, Vector2 size, Vector2 position)
    {
        rt.anchorMin = anchor;
        rt.anchorMax = anchor;
        rt.pivot = anchor.y <= 0f ? new Vector2(0.5f, 0f) : new Vector2(0.5f, 0.5f);
        rt.sizeDelta = size;
        rt.anchoredPosition = position;
    }

    public static void Center(RectTransform rt, Vector2 size, Vector2 position)
    {
        Place(rt, new Vector2(0.5f, 0.5f), size, position);
    }

    public static Image Solid(RectTransform parent, string name, Color color)
    {
        RectTransform rt = Rect(name, parent);
        Image image = rt.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    public static Image Picture(RectTransform parent, string name, Sprite sprite, int scale)
    {
        RectTransform rt = Rect(name, parent);
        Image image = rt.gameObject.AddComponent<Image>();
        image.sprite = sprite;
        image.raycastTarget = false;
        if (sprite != null)
        {
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = sprite.rect.size * scale;
        }
        return image;
    }

    public static Image Frame(RectTransform parent, string name, Sprite sliced, int scale, Vector2 size)
    {
        RectTransform rt = Rect(name, parent);
        Image image = rt.gameObject.AddComponent<Image>();
        image.sprite = sliced;
        image.type = Image.Type.Sliced;
        image.pixelsPerUnitMultiplier = 1f / Mathf.Max(1, scale);
        image.raycastTarget = false;
        image.fillCenter = true;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = size;
        return image;
    }

    public static TMP_Text Label(RectTransform parent, string name, string text, float size, Color color,
                                 TextAlignmentOptions align, FontStyles style)
    {
        RectTransform rt = Rect(name, parent);
        TextMeshProUGUI t = rt.gameObject.AddComponent<TextMeshProUGUI>();
        t.text = text;
        t.fontSize = size;
        t.fontStyle = style;
        ApplyFont(t, (style & FontStyles.Bold) != 0);
        t.color = color;
        t.alignment = align;
        t.overflowMode = TextOverflowModes.Overflow;
        t.raycastTarget = false;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(600f, size * 1.4f);
        return t;
    }

    public static Button PictureButton(RectTransform parent, string name, Sprite sprite, int scale, UnityAction onClick)
    {
        Image image = Picture(parent, name, sprite, scale);
        image.raycastTarget = true;

        Button button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.transition = Selectable.Transition.ColorTint;

        Navigation nav = new Navigation();
        nav.mode = Navigation.Mode.None;
        button.navigation = nav;

        ColorBlock colors = button.colors;
        colors.normalColor = new Color(0.92f, 0.92f, 0.92f, 1f);
        colors.highlightedColor = Color.white;
        colors.pressedColor = new Color(0.7f, 0.7f, 0.7f, 1f);
        colors.selectedColor = new Color(0.92f, 0.92f, 0.92f, 1f);
        colors.disabledColor = new Color(0.6f, 0.6f, 0.6f, 0.7f);
        colors.colorMultiplier = 1f;
        colors.fadeDuration = 0.06f;
        button.colors = colors;

        if (onClick != null) button.onClick.AddListener(onClick);
        return button;
    }

    public static Canvas FindOverlayCanvas()
    {
        Canvas[] all = Object.FindObjectsByType<Canvas>();
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i].isRootCanvas && all[i].renderMode == RenderMode.ScreenSpaceOverlay) return all[i];
        }
        return null;
    }
}
