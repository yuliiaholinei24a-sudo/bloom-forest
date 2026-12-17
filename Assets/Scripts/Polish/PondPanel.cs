using System.Collections.Generic;
using System.Globalization;
using System.IO;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class PondPanel : MonoBehaviour
{
    const string SceneName = "MainArena";

    public static bool Active { get { return Config != null; } }

    static Dictionary<string, Vector2> config;
    static bool configRead;
    static bool hooked;

    static Dictionary<string, Vector2> Config
    {
        get
        {
            if (!configRead)
            {
                configRead = true;
                config = ReadConfig();
            }
            return config;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOnPlay()
    {
        config = null;
        configRead = false;
        hooked = false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (!hooked)
        {
            hooked = true;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }
        Spawn(SceneManager.GetActiveScene());
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        Spawn(scene);
    }

    static void Spawn(Scene scene)
    {
        if (scene.name != SceneName || !Active) return;
        if (FindAnyObjectByType<PondPanel>() != null) return;
        new GameObject("PondPanel").AddComponent<PondPanel>();
    }

    static Dictionary<string, Vector2> ReadConfig()
    {
        string path = Path.Combine(Path.Combine(Application.streamingAssetsPath, "Style"), "pond.txt");
        if (!File.Exists(path)) return null;

        var result = new Dictionary<string, Vector2>();
        foreach (string raw in File.ReadAllLines(path))
        {
            string line = raw.Trim();
            if (line.Length == 0 || line.StartsWith("#")) continue;
            int eq = line.IndexOf('=');
            if (eq <= 0) continue;
            string[] parts = line.Substring(eq + 1).Split(',');
            if (parts.Length < 2) continue;
            float x, y;
            if (!float.TryParse(parts[0].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out x)) continue;
            if (!float.TryParse(parts[1].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out y)) continue;
            result[line.Substring(0, eq).Trim()] = new Vector2(x, y);
        }
        return result.ContainsKey("pad1") ? result : null;
    }

    public static Vector2 ConfigPoint(string key, Vector2 fallback) { return Get(key, fallback); }

    static Vector2 Get(string key, Vector2 fallback)
    {
        Vector2 v;
        return Config != null && Config.TryGetValue(key, out v) ? v : fallback;
    }

    CardSystem cards;
    CardView[] slots;
    EnergySystem energy;
    GameManager game;
    SpriteRenderer background;
    Camera cam;
    Canvas canvas;

    RectTransform jarRoot;
    RectTransform jarFill;
    readonly List<RectTransform> fireflies = new List<RectTransform>();
    readonly List<Vector2> fireflyHome = new List<Vector2>();
    TMP_Text energyNumber;
    TMP_Text doubleText;
    int shownEnergy = -1;

    RectTransform nextRoot;
    Image nextIcon;
    TMP_Text nextCost;
    CardData shownNext;

    PondFx fx;
    readonly List<Image> costBadges = new List<Image>();
    bool nextDirty = true;

    static readonly Vector2 GlassMin = new Vector2(3f / 26f, 3f / 36f);
    static readonly Vector2 GlassMax = new Vector2(23f / 26f, 26f / 36f);
    const int PixelScale = 2;

    void Start()
    {
        cards = FindAnyObjectByType<CardSystem>();
        energy = FindAnyObjectByType<EnergySystem>();
        game = FindAnyObjectByType<GameManager>();
        canvas = UiKit.FindOverlayCanvas();
        cam = Camera.main;

        if (cards != null) slots = cards.Slots;
        if (slots != null && slots.Length > 0 && slots[0] != null)
        {
            LayoutGroup layout = slots[0].transform.parent != null ? slots[0].transform.parent.GetComponent<LayoutGroup>() : null;
            if (layout != null) layout.enabled = false;
            for (int i = 0; i < slots.Length; i++)
            {
                if (slots[i] == null) continue;
                RectTransform rt = (RectTransform)slots[i].transform;
                rt.pivot = new Vector2(0.5f, PondSkin.PadY / PondSkin.CardSize.y);
            }
        }

        if (canvas != null) Build();
    }

    void LateUpdate()
    {
        if (background == null || background.sprite == null) background = FindBackground();
        if (cam == null) cam = Camera.main;
        if (background == null || cam == null) return;

        if (slots != null)
        {
            for (int i = 0; i < slots.Length; i++)
            {
                if (slots[i] == null) continue;
                Vector2 pad = Get("pad" + (i + 1), new Vector2(833f + 338f * i, 1312f));
                slots[i].transform.position = ToScreen(pad);

                TMP_Text cost = slots[i].CostLabel;
                Image badge = i < costBadges.Count ? costBadges[i] : null;
                if (cost != null)
                {
                    Vector2 flower = Get("flower" + (i + 1), pad + new Vector2(-134f, -100f));
                    cost.rectTransform.position = ToScreen(flower);
                    if (badge != null) badge.rectTransform.position = cost.rectTransform.position;
                }
                if (badge != null)
                {
                    bool show = cost != null && cost.enabled && cost.gameObject.activeInHierarchy && cost.text.Length > 0;
                    if (badge.gameObject.activeSelf != show) badge.gameObject.SetActive(show);
                }
            }
        }

        if (jarRoot != null) jarRoot.position = ToScreen(Get("jar", new Vector2(330f, 1333f)));
        if (nextRoot != null) nextRoot.position = ToScreen(Get("next", new Vector2(524f, 1224f)));

        UpdateJar();
        UpdateNext();
        if (fx != null) fx.Tick();
    }

    public Vector3 ArtPoint(Vector2 px)
    {
        if (background == null || background.sprite == null || cam == null) return Vector3.zero;
        Sprite sp = background.sprite;
        float ppu = sp.pixelsPerUnit;
        Vector2 pivot = sp.pivot;
        Vector3 local = new Vector3((px.x - pivot.x) / ppu, ((sp.rect.height - px.y) - pivot.y) / ppu, 0f);
        Vector3 screen = cam.WorldToScreenPoint(background.transform.TransformPoint(local));
        return new Vector3(screen.x, screen.y, 0f);
    }

    public float ArtScale()
    {
        if (background == null || background.sprite == null || cam == null) return 0f;
        Vector2 a = new Vector2(1000f, 1300f);
        return (ArtPoint(a + new Vector2(100f, 0f)).x - ArtPoint(a).x) / 100f;
    }

    public float CanvasScale { get { return canvas != null && canvas.scaleFactor > 0f ? canvas.scaleFactor : 1f; } }

    public Sprite BackgroundSprite { get { return background != null ? background.sprite : null; } }

    Vector3 ToScreen(Vector2 px)
    {
        Sprite sp = background.sprite;
        float ppu = sp.pixelsPerUnit;
        Vector2 pivot = sp.pivot;
        Vector3 local = new Vector3((px.x - pivot.x) / ppu, ((sp.rect.height - px.y) - pivot.y) / ppu, 0f);
        Vector3 world = background.transform.TransformPoint(local);
        Vector3 screen = cam.WorldToScreenPoint(world);
        return new Vector3(Mathf.Round(screen.x), Mathf.Round(screen.y), 0f);
    }

    static SpriteRenderer FindBackground()
    {
        SpriteRenderer[] all = Object.FindObjectsByType<SpriteRenderer>();
        SpriteRenderer best = null;
        for (int i = 0; i < all.Length; i++)
        {
            SpriteRenderer sr = all[i];
            if (sr == null || sr.sprite == null) continue;
            if (sr.sprite.name == "arena_px") return sr;
            if (sr.bounds.size.x < 25f) continue;
            if (best == null || sr.sortingOrder < best.sortingOrder) best = sr;
        }
        return best;
    }

    void Build()
    {
        RectTransform root = UiKit.Rect("PondPanel_UI", canvas.transform);
        UiKit.Stretch(root);
        root.SetAsFirstSibling();

        BuildJar(root);
        BuildNext(root);
        fx = new PondFx(this, root, slots);
    }

    void BuildCostBadges(RectTransform root)
    {
        if (slots == null) return;
        Sprite badge = UiKit.Load("pond_cost");
        if (badge == null) return;
        for (int i = 0; i < slots.Length; i++)
        {
            Image img = UiKit.Picture(root, "CostBadge" + (i + 1), badge, PixelScale);
            costBadges.Add(img);
        }
    }

    void BuildJar(RectTransform root)
    {
        if (energy == null) return;

        jarRoot = UiKit.Rect("EnergyJar", root);
        jarRoot.sizeDelta = Vector2.zero;

        Sprite jar = UiKit.Load("pond_jar");
        Vector2 jarSize = jar != null ? jar.rect.size * PixelScale : new Vector2(52f, 72f);

        RectTransform body = UiKit.Rect("Body", jarRoot);
        body.anchorMin = body.anchorMax = new Vector2(0.5f, 0.5f);
        body.pivot = new Vector2(0.5f, 0f);
        body.sizeDelta = jarSize;
        body.anchoredPosition = new Vector2(0f, -6f);

        Image fill = UiKit.Solid(body, "Glow", new Color32(0xC8, 0xF0, 0x78, 0x9A));
        RectTransform glass = fill.rectTransform;
        glass.anchorMin = GlassMin;
        glass.anchorMax = new Vector2(GlassMax.x, GlassMin.y);
        glass.offsetMin = glass.offsetMax = Vector2.zero;
        jarFill = glass;

        if (jar != null)
        {
            Image img = UiKit.Picture(body, "Glass", jar, PixelScale);
            UiKit.Stretch(img.rectTransform);
        }

        Sprite fly = UiKit.Load("pond_firefly");
        int max = Mathf.Max(1, Mathf.RoundToInt(energy.maxEnergy));
        System.Random rnd = new System.Random(7);
        for (int i = 0; i < max; i++)
        {
            Image f = fly != null ? UiKit.Picture(body, "Firefly" + i, fly, PixelScale)
                                  : UiKit.Solid(body, "Firefly" + i, new Color32(0xFA, 0xFF, 0xBE, 0xFF));
            RectTransform rt = f.rectTransform;
            rt.anchorMin = rt.anchorMax = Vector2.zero;
            rt.pivot = new Vector2(0.5f, 0.5f);
            if (fly == null) rt.sizeDelta = new Vector2(6f, 6f);
            float tx = Mathf.Lerp(GlassMin.x + 0.08f, GlassMax.x - 0.08f, (float)rnd.NextDouble());
            float ty = Mathf.Lerp(GlassMin.y + 0.06f, GlassMax.y - 0.06f, (i + 0.5f) / max);
            Vector2 home = new Vector2(tx * jarSize.x, ty * jarSize.y);
            rt.anchoredPosition = home;
            fireflies.Add(rt);
            fireflyHome.Add(home);
        }

        energyNumber = MakeText(jarRoot, "EnergyNumber", 38f, 0.3f);
        UiKit.ApplyNumberFont(energyNumber);
        Place(energyNumber.rectTransform, new Vector2(jarSize.x * 0.5f + 26f, jarSize.y * 0.45f), new Vector2(60f, 46f));
        TMP_Text max10 = MakeText(jarRoot, "EnergyMax", 20f, 0.25f);
        UiKit.ApplyNumberFont(max10);
        max10.text = "/" + max;
        Place(max10.rectTransform, new Vector2(jarSize.x * 0.5f + 28f, jarSize.y * 0.45f - 30f), new Vector2(60f, 26f));

        doubleText = MakeText(jarRoot, "DoubleEnergy", 30f, 0.3f);
        doubleText.text = "×2";
        doubleText.color = UiKit.Gold3;
        Place(doubleText.rectTransform, new Vector2(0f, jarSize.y + 18f), new Vector2(70f, 36f));
        doubleText.gameObject.SetActive(false);
    }

    void BuildNext(RectTransform root)
    {
        if (cards == null) return;

        nextRoot = UiKit.Rect("NextOnLog", root);
        nextRoot.sizeDelta = Vector2.zero;

        nextIcon = UiKit.Solid(nextRoot, "NextIcon", Color.white);
        nextIcon.preserveAspect = true;
        RectTransform icon = nextIcon.rectTransform;
        icon.anchorMin = icon.anchorMax = new Vector2(0.5f, 0.5f);
        icon.pivot = new Vector2(0.5f, 0f);
        icon.sizeDelta = new Vector2(70f, 70f);
        icon.anchoredPosition = new Vector2(0f, 2f);

        Vector2 costAt = new Vector2(44f, 58f);
        nextCost = MakeText(nextRoot, "NextCost", 24f, 0.3f);
        nextCost.color = PondSkin.CostGreen;
        UiKit.ApplyNumberFont(nextCost);
        Place(nextCost.rectTransform, costAt + new Vector2(0f, 1f), new Vector2(40f, 32f));

        TMP_Text label = MakeText(nextRoot, "NextLabel", 20f, 0.25f);
        label.text = "Next";
        label.color = UiKit.Gold3;
        Place(label.rectTransform, new Vector2(0f, -34f), new Vector2(100f, 28f));
    }

    void UpdateJar()
    {
        if (energy == null || jarFill == null) return;

        float max = Mathf.Max(0.01f, energy.maxEnergy);
        float fraction = Mathf.Clamp01(energy.currentEnergy / max);
        jarFill.anchorMax = new Vector2(GlassMax.x, Mathf.Lerp(GlassMin.y, GlassMax.y, fraction));

        int whole = energy.GetCurrentEnergyInt();
        if (whole != shownEnergy)
        {
            shownEnergy = whole;
            energyNumber.text = whole.ToString();
        }

        float t = Time.unscaledTime;
        for (int i = 0; i < fireflies.Count; i++)
        {
            bool on = i < whole;
            if (fireflies[i].gameObject.activeSelf != on) fireflies[i].gameObject.SetActive(on);
            if (!on) continue;
            Vector2 wob = new Vector2(Mathf.Sin(t * 1.3f + i * 1.7f), Mathf.Cos(t * 1.1f + i * 2.3f)) * 3f;
            fireflies[i].anchoredPosition = fireflyHome[i] + new Vector2(Mathf.Round(wob.x), Mathf.Round(wob.y));
            float blink = 0.65f + 0.35f * Mathf.Sin(t * 3f + i);
            fireflies[i].localScale = new Vector3(blink, blink, 1f) * 1.1f;
        }

        if (doubleText != null && game != null)
        {
            bool on = game.DoubleEnergy;
            if (doubleText.gameObject.activeSelf != on) doubleText.gameObject.SetActive(on);
        }
    }

    void UpdateNext()
    {
        if (cards == null || nextRoot == null) return;
        CardData next = cards.NextCard;
        if (!nextDirty && next == shownNext) return;
        nextDirty = false;
        shownNext = next;

        nextRoot.gameObject.SetActive(next != null);
        if (next == null) return;

        Sprite sprite = CardView.SpriteFor(next);
        nextIcon.sprite = sprite;
        nextIcon.enabled = sprite != null;
        nextIcon.color = Color.white;
        PondSkin.FitInto(nextIcon, sprite, 62f, 70f, 2f);
        nextCost.text = next.cost.ToString();
    }

    TMP_Text MakeText(RectTransform parent, string name, float size, float outline)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        RectTransform rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        TextMeshProUGUI text = go.GetComponent<TextMeshProUGUI>();
        if (game != null) UiKit.Font = game.UiFont;
        text.fontSize = size;
        text.fontStyle = FontStyles.Bold;
        UiKit.ApplyFont(text, true);
        text.alignment = TextAlignmentOptions.Center;
        text.color = UiKit.Cream;
        text.overflowMode = TextOverflowModes.Overflow;
        text.raycastTarget = false;
        text.outlineWidth = outline;
        text.outlineColor = UiKit.DarkOutline;
        return text;
    }

    static void Place(RectTransform rt, Vector2 position, Vector2 size)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = size;
        rt.anchoredPosition = position;
    }
}

public static class PondSkin
{
    public static readonly Vector2 CardSize = new Vector2(200f, 230f);
    public const float PadY = 70f;
    const float FeetY = PadY + 4f;
    const float MaxHeight = 150f;
    const float MaxWidth = 180f;

    public static readonly Color SelectedTint = new Color(1f, 0.95f, 0.78f, 1f);

    public static Color CostGreen { get { return UiKit.Cream; } }
    static readonly Color32 NameFill = new Color32(0xFF, 0xFA, 0xE6, 0xFF);
    static readonly Color32 NameOutline = new Color32(0x28, 0x5A, 0x28, 0xFF);

    public static bool Active { get { return PondPanel.Active; } }

    static readonly Dictionary<Sprite, RectInt> bboxCache = new Dictionary<Sprite, RectInt>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOnPlay()
    {
        bboxCache.Clear();
        areaCache.Clear();
    }

    public static void Apply(Image background, Image portrait, TMP_Text nameText, TMP_Text costText)
    {
        if (background != null)
        {
            background.sprite = null;
            background.color = new Color(1f, 1f, 1f, 0f);
            background.raycastTarget = true;
            RectTransform rt = background.rectTransform;
            rt.sizeDelta = CardSize;
        }

        if (portrait != null)
        {
            portrait.raycastTarget = false;
            portrait.transform.SetSiblingIndex(0);
        }

        if (nameText != null)
        {
            RectTransform rt = nameText.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(250f, 40f);
            rt.anchoredPosition = new Vector2(0f, 14f);

            nameText.enableAutoSizing = true;
            nameText.fontSizeMin = 18f;
            nameText.fontSizeMax = 30f;
            nameText.fontStyle = FontStyles.Bold;
            UiKit.ApplyFont(nameText, true);
            nameText.alignment = TextAlignmentOptions.Center;
            nameText.color = NameFill;
            nameText.outlineWidth = 0.32f;
            nameText.outlineColor = NameOutline;
            Material m = nameText.fontMaterial;
            m.EnableKeyword(ShaderUtilities.Keyword_Underlay);
            m.SetColor(ShaderUtilities.ID_UnderlayColor, new Color(0f, 0f, 0f, 0.6f));
            m.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, 0.4f);
            m.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, -0.6f);
            m.SetFloat(ShaderUtilities.ID_UnderlayDilate, 0.6f);
            nameText.raycastTarget = false;
            nameText.transform.SetAsLastSibling();
        }

        if (costText != null)
        {
            RectTransform rt = costText.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(56f, 56f);
            rt.anchoredPosition = new Vector2(-90f, 150f);

            costText.enableAutoSizing = false;
            costText.fontSize = 34f;
            costText.fontStyle = FontStyles.Bold;
            UiKit.ApplyNumberFont(costText);
            costText.alignment = TextAlignmentOptions.Center;
            costText.color = CostGreen;
            costText.outlineWidth = 0.35f;
            costText.outlineColor = UiKit.DarkOutline;
            costText.raycastTarget = false;
            costText.transform.SetAsLastSibling();
        }
    }

    public static void FitPortrait(Image portrait, Sprite sprite)
    {
        if (portrait == null || sprite == null) return;
        portrait.preserveAspect = false;

        RectTransform rt = portrait.rectTransform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
        rt.pivot = new Vector2(0.5f, 0f);
        rt.localScale = Vector3.one;

        RectInt box = OpaqueBox(sprite);
        float w = sprite.rect.width, h = sprite.rect.height;
        float scale;
        if (Mathf.Max(box.width, box.height) <= 48) scale = 3f;
        else scale = Mathf.Min(MaxHeight / box.height, MaxWidth / box.width);

        rt.sizeDelta = new Vector2(w * scale, h * scale);
        float boxCenter = box.x + box.width * 0.5f;
        rt.anchoredPosition = new Vector2((w * 0.5f - boxCenter) * scale, FeetY - box.y * scale);
    }

    public static void FitInto(Image image, Sprite sprite, float maxW, float maxH, float bottom)
    {
        if (image == null || sprite == null) return;
        image.preserveAspect = false;
        RectTransform rt = image.rectTransform;
        RectInt box = OpaqueBox(sprite);
        float w = sprite.rect.width, h = sprite.rect.height;
        float scale = Mathf.Min(maxW / Mathf.Max(1, box.width), maxH / Mathf.Max(1, box.height));
        rt.sizeDelta = new Vector2(w * scale, h * scale);
        float boxCenter = box.x + box.width * 0.5f;
        rt.anchoredPosition = new Vector2((w * 0.5f - boxCenter) * scale, bottom - box.y * scale);
    }

    public static void SetSelected(Image portrait, bool selected)
    {
        if (portrait == null) return;
        portrait.color = selected ? SelectedTint : Color.white;
        float s = selected ? 1.12f : 1f;
        portrait.rectTransform.localScale = new Vector3(s, s, 1f);
    }

    public static void SetLifted(Image portrait, TMP_Text nameText, bool lifted)
    {
        if (portrait != null) portrait.enabled = !lifted && portrait.sprite != null;
        if (nameText != null) nameText.enabled = !lifted;
    }

    public static System.Collections.IEnumerator Hop(Image portrait)
    {
        if (portrait == null) yield break;
        RectTransform rt = portrait.rectTransform;
        float t = 0f, dur = 0.28f;
        while (t < dur && portrait != null)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / dur);
            float sy = 1f + Mathf.Sin(k * Mathf.PI * 2f) * 0.12f * (1f - k);
            float sx = 1f / sy;
            rt.localScale = new Vector3(sx, sy, 1f);
            yield return null;
        }
        if (portrait != null) rt.localScale = Vector3.one;
    }

    public static float PortraitScale(Sprite sprite)
    {
        if (sprite == null) return 1f;
        RectInt box = OpaqueBox(sprite);
        if (Mathf.Max(box.width, box.height) <= 48) return 3f;
        return Mathf.Min(MaxHeight / box.height, MaxWidth / box.width);
    }

    static readonly Dictionary<Sprite, int> areaCache = new Dictionary<Sprite, int>();

    public static int OpaqueCount(Sprite sprite)
    {
        if (sprite == null) return 0;
        int n;
        if (areaCache.TryGetValue(sprite, out n)) return n;
        n = 0;
        Texture2D tex = sprite.texture;
        Rect r = sprite.rect;
        if (tex != null && tex.isReadable)
        {
            try
            {
                Color32[] px = tex.GetPixels32();
                int tw = tex.width;
                for (int y = (int)r.y; y < (int)(r.y + r.height); y++)
                    for (int x = (int)r.x; x < (int)(r.x + r.width); x++)
                        if (px[y * tw + x].a >= 110) n++;
            }
            catch (System.Exception) { n = 0; }
        }
        areaCache[sprite] = n;
        return n;
    }

    public static RectInt VisibleBox(Sprite sprite) { return OpaqueBox(sprite); }

    static RectInt OpaqueBox(Sprite sprite)
    {
        RectInt cached;
        if (bboxCache.TryGetValue(sprite, out cached)) return cached;

        Rect r = sprite.rect;
        RectInt box = new RectInt(0, 0, (int)r.width, (int)r.height);
        Texture2D tex = sprite.texture;
        if (tex != null && tex.isReadable)
        {
            try
            {
                Color32[] px = tex.GetPixels32();
                int tw = tex.width;
                int minX = int.MaxValue, minY = int.MaxValue, maxX = -1, maxY = -1;
                int x0 = (int)r.x, y0 = (int)r.y, x1 = (int)(r.x + r.width), y1 = (int)(r.y + r.height);
                for (int y = y0; y < y1; y++)
                {
                    int row = y * tw;
                    for (int x = x0; x < x1; x++)
                    {
                        if (px[row + x].a < 110) continue;
                        if (x < minX) minX = x;
                        if (x > maxX) maxX = x;
                        if (y < minY) minY = y;
                        if (y > maxY) maxY = y;
                    }
                }
                if (maxX >= 0) box = new RectInt(minX - x0, minY - y0, maxX - minX + 1, maxY - minY + 1);
            }
            catch (System.Exception)
            {
            }
        }
        bboxCache[sprite] = box;
        return box;
    }
}
