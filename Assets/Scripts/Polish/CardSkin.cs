using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public static class CardSkin
{
    public const int Scale = 2;

    const float FeetY = 54f;
    const float WindowCenterY = 135f;

    public static readonly Color SelectedTint = new Color(1f, 0.93f, 0.62f, 1f);

    static readonly Dictionary<string, Sprite> idleCache = new Dictionary<string, Sprite>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOnPlay()
    {
        idleCache.Clear();
    }

    public static bool Active
    {
        get { return UiKit.Load("card_frame") != null; }
    }

    public static void Apply(Image background, Image portrait, TMP_Text nameText, TMP_Text costText)
    {
        if (!Active) return;

        Sprite frame = UiKit.Load("card_frame");
        if (background != null)
        {
            background.sprite = frame;
            background.type = Image.Type.Simple;
            background.preserveAspect = false;
            background.color = Color.white;
        }

        if (portrait != null)
        {
            portrait.raycastTarget = false;
            portrait.transform.SetSiblingIndex(0);
        }

        if (nameText != null)
        {
            RectTransform rt = nameText.rectTransform;
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(16f, 12f);
            rt.offsetMax = new Vector2(-16f, 48f);

            nameText.enableAutoSizing = true;
            nameText.fontSizeMin = 14f;
            nameText.fontSizeMax = 26f;
            nameText.fontStyle = FontStyles.Bold;
            UiKit.ApplyFont(nameText, true);
            nameText.alignment = TextAlignmentOptions.Center;
            nameText.color = UiKit.Cream;
            nameText.raycastTarget = false;
            nameText.transform.SetAsLastSibling();
        }

        if (costText != null)
        {
            RectTransform rt = costText.rectTransform;
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(56f, 56f);
            rt.anchoredPosition = new Vector2(34f, -34f);

            costText.enableAutoSizing = false;
            costText.fontSize = 36f;
            costText.fontStyle = FontStyles.Bold;
            UiKit.ApplyNumberFont(costText);
            costText.alignment = TextAlignmentOptions.Center;
            costText.color = UiKit.Cream;
            costText.outlineWidth = 0.3f;
            costText.outlineColor = UiKit.DarkOutline;
            costText.raycastTarget = false;
            costText.transform.SetAsLastSibling();
        }
    }

    public static void FitPortrait(Image portrait, Sprite sprite)
    {
        if (portrait == null || sprite == null || !Active) return;

        portrait.preserveAspect = false;
        RectTransform rt = portrait.rectTransform;

        const float MaxWindowWidth = 130f;
        const float MaxWindowHeight = 125f;

        float width = sprite.rect.width;
        float height = sprite.rect.height;

        float scale = 1f;
        if (Mathf.Max(width, height) <= 48f)
        {
            scale = Scale + 1;
            rt.anchorMin = new Vector2(0.5f, 0f);
            rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(width * scale, height * scale);
            rt.anchoredPosition = new Vector2(0f, WindowCenterY);
        }
        else
        {
            float scaleX = MaxWindowWidth / width;
            float scaleY = MaxWindowHeight / height;
            scale = Mathf.Min(Scale, Mathf.Min(scaleX, scaleY));

            rt.anchorMin = new Vector2(0.5f, 0f);
            rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.sizeDelta = new Vector2(width * scale, height * scale);
            rt.anchoredPosition = new Vector2(0f, FeetY);
        }
    }

    public static Sprite PixelPortrait(UnitData unit)
    {
        if (unit == null || string.IsNullOrEmpty(unit.framesFolder)) return null;

        Sprite cached;
        if (idleCache.TryGetValue(unit.framesFolder, out cached) && cached != null) return cached;

        string dir = Path.Combine(Application.streamingAssetsPath, unit.framesFolder);
        string path = Path.Combine(dir, "idle_0.png");
        if (!File.Exists(path)) path = Path.Combine(dir, "move_0.png");
        if (!File.Exists(path)) return null;

        Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        if (!tex.LoadImage(File.ReadAllBytes(path), false))
        {
            Object.Destroy(tex);
            return null;
        }
        tex.name = unit.framesFolder + "_portrait";
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;

        Sprite sprite = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0f), 100f, 0,
                                      SpriteMeshType.FullRect);
        sprite.name = tex.name;
        idleCache[unit.framesFolder] = sprite;
        return sprite;
    }
}
