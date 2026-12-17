using System.Collections;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class PaperUi : MonoBehaviour
{
    const float BookW = 1344f, BookH = 756f, SpineX = 668f;
    static readonly float[] LineY = { 244f, 311f, 377f, 444f, 511f };
    const float LineX0 = 782f, LineX1 = 1116f;
    static readonly Vector2[] BookBtn = { new Vector2(801f, 548f), new Vector2(958f, 548f) };

    const float ScrollW = 864f, ScrollH = 1152f;
    static readonly Vector2 ScrollTitle = new Vector2(432f, 353f);
    static readonly Vector2[] ScrollBtn = { new Vector2(244f, 474f), new Vector2(244f, 595f), new Vector2(244f, 712f) };

    static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();
    static TMP_FontAsset font;
    static bool fontTried;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOnPlay()
    {
        cache.Clear();
        font = null;
        fontTried = false;
    }

    static string Dir { get { return Path.Combine(Path.Combine(Application.streamingAssetsPath, "UI"), "EndBook"); } }

    static Sprite Tex(string file, FilterMode filter = FilterMode.Bilinear)
    {
        Sprite s;
        if (cache.TryGetValue(file, out s) && s != null) return s;
        string path = Path.Combine(Dir, file + ".png");
        if (!File.Exists(path)) return null;
        Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        if (!tex.LoadImage(File.ReadAllBytes(path), false)) { Destroy(tex); return null; }
        tex.name = file;
        tex.filterMode = filter;
        tex.wrapMode = TextureWrapMode.Clamp;
        s = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
        s.name = file;
        cache[file] = s;
        return s;
    }

    public static Sprite Load(string file, FilterMode filter = FilterMode.Bilinear) { return Tex(file, filter); }

    static Sprite Part(Sprite whole, Rect rect, Vector2 pivot)
    {
        Sprite s = Sprite.Create(whole.texture, rect, pivot, 100f, 0, SpriteMeshType.FullRect);
        s.name = whole.name + "_part";
        return s;
    }

    static TMP_FontAsset PixelFont()
    {
        return UiKit.Font;
    }

    public static bool HasEndBook()
    {
        string[] need = { "book_victory", "book_defeat", "book_draw", "book_victory_btn0", "book_victory_btn1",
                          "book_defeat_btn0", "book_defeat_btn1", "book_draw_btn0", "book_draw_btn1", "petal_0" };
        for (int i = 0; i < need.Length; i++) if (!File.Exists(Path.Combine(Dir, need[i] + ".png"))) return false;
        return true;
    }

    public static bool HasScroll()
    {
        string[] need = { "scroll", "scroll_btn0", "scroll_btn1", "scroll_btn2" };
        for (int i = 0; i < need.Length; i++) if (!File.Exists(Path.Combine(Dir, need[i] + ".png"))) return false;
        return true;
    }

    public static RectTransform ShowEnd(RectTransform parent, MatchOutcome outcome, string[] labels, string[] values,
                                        UnityEngine.Events.UnityAction onRestart, UnityEngine.Events.UnityAction onMenu)
    {
        if (!HasEndBook()) return null;
        string kind = outcome == MatchOutcome.Victory ? "victory" : outcome == MatchOutcome.Defeat ? "defeat" : "draw";

        RectTransform root = UiKit.Rect("EndBook", parent);
        UiKit.Stretch(root);
        PaperUi ui = root.gameObject.AddComponent<PaperUi>();
        ui.BuildEnd(outcome, kind, labels, values, onRestart, onMenu);
        return root;
    }

    class Mote
    {
        public RectTransform rt;
        public Image image;
        public bool petal;
        public float x, y, speed, sway, swayRate, phase, spin, alpha;
    }

    readonly List<Mote> motes = new List<Mote>();
    RectTransform root;

    void BuildEnd(MatchOutcome outcome, string kind, string[] labels, string[] values,
                  UnityEngine.Events.UnityAction onRestart, UnityEngine.Events.UnityAction onMenu)
    {
        root = (RectTransform)transform;
        bool win = outcome == MatchOutcome.Victory;
        bool lose = outcome == MatchOutcome.Defeat;
        Vector2 area = Area();

        float dimA = lose ? 0.66f : 0.55f;
        Image dim = UiKit.Solid(root, "Dim", new Color(0.07f, 0.09f, 0.06f, 0f));
        UiKit.Stretch(dim.rectTransform);
        dim.raycastTarget = true;
        StartCoroutine(Tween(0f, 0.4f, k => { Color c = dim.color; c.a = dimA * k; dim.color = c; }));

        RectTransform back = UiKit.Rect("MotesBack", root);
        UiKit.Stretch(back);

        float scale = Mathf.Min(1.2f, 0.94f * area.x / BookW, 0.9f * area.y / BookH);
        RectTransform book = UiKit.Rect("Book", root);
        UiKit.Center(book, Vector2.zero, Vector2.zero);
        book.localScale = Vector3.one * scale;
        CanvasGroup bookGroup = book.gameObject.AddComponent<CanvasGroup>();
        bookGroup.alpha = 0f;

        Sprite whole = Tex("book_" + kind);
        RectTransform left = Half(book, "LeftPage", Part(whole, new Rect(0f, 0f, SpineX, BookH), new Vector2(1f, 0.5f)));
        RectTransform right = Half(book, "RightPage", Part(whole, new Rect(SpineX, 0f, BookW - SpineX, BookH), new Vector2(0f, 0.5f)));

        float slide = 700f;
        book.anchoredPosition = new Vector2(0f, -slide);
        left.localScale = new Vector3(0.12f, 0.96f, 1f);
        right.localScale = new Vector3(0.12f, 0.96f, 1f);
        StartCoroutine(Tween(0.05f, 0.5f, k =>
        {
            book.anchoredPosition = new Vector2(0f, -slide * (1f - EaseOutCubic(k)));
            bookGroup.alpha = Mathf.Clamp01(k * 2.5f);
        }));
        StartCoroutine(Tween(0.45f, 0.55f, k =>
        {
            float sx = Mathf.LerpUnclamped(0.12f, 1f, EaseOutBack(k));
            float sy = Mathf.Lerp(0.96f, 1f, k);
            left.localScale = new Vector3(sx, sy, 1f);
            right.localScale = new Vector3(sx, sy, 1f);
        }));
        StartCoroutine(After(0.45f, () => SoundFx.Play(SoundId.Whoosh, 0.8f, 0.9f)));

        Color textColor = lose ? new Color32(0x3A, 0x2A, 0x26, 0xFF) : new Color32(0x4A, 0x34, 0x28, 0xFF);
        Color num = win ? new Color32(0x9A, 0x3E, 0x56, 0xFF) : lose ? new Color32(0x5E, 0x34, 0x66, 0xFF) : new Color32(0x6E, 0x46, 0x34, 0xFF);
        int rows = Mathf.Min(labels.Length, LineY.Length);
        for (int i = 0; i < rows; i++)
        {
            float cy = LineY[i] - 19f;
            RectTransform row = UiKit.Rect("Row" + i, right);
            Pin(row, (LineX0 + LineX1) * 0.5f, cy, new Vector2(LineX1 - LineX0, 40f));
            CanvasGroup g = row.gameObject.AddComponent<CanvasGroup>();
            g.alpha = 0f;

            TMP_Text label = Text(row, "Label", labels[i], 25f, textColor, TextAlignmentOptions.Left);
            label.rectTransform.sizeDelta = new Vector2(240f, 40f);
            label.rectTransform.anchoredPosition = new Vector2(-(LineX1 - LineX0) * 0.5f + 120f, 0f);
            label.enableAutoSizing = true;
            label.fontSizeMin = 16f;
            label.fontSizeMax = 25f;

            TMP_Text value = Text(row, "Value", values[i], 28f, num, TextAlignmentOptions.Right);
            value.rectTransform.sizeDelta = new Vector2(110f, 40f);
            value.rectTransform.pivot = new Vector2(1f, 0.5f);
            value.rectTransform.anchoredPosition = new Vector2((LineX1 - LineX0) * 0.5f, 0f);
            value.fontStyle = FontStyles.Bold;
            UiKit.ApplyFont(value, true);
            RectTransform vrt = value.rectTransform;
            vrt.localScale = Vector3.zero;

            float at = 1.15f + i * 0.32f;
            Vector2 home = row.anchoredPosition;
            StartCoroutine(Tween(at, 0.28f, k =>
            {
                g.alpha = k;
                row.anchoredPosition = home + new Vector2(-24f * (1f - EaseOutCubic(k)), 0f);
            }));
            StartCoroutine(Tween(at + 0.14f, 0.3f, k => { vrt.localScale = Vector3.one * EaseOutBack(k); }));
            int order = i;
            StartCoroutine(After(at + 0.14f, () => SoundFx.Play(SoundId.Click, 0.55f, 1f + order * 0.08f)));
        }

        string[] names = { "Restart", "Menu" };
        UnityEngine.Events.UnityAction[] acts = { onRestart, onMenu };
        float btnAt = 1.15f + rows * 0.32f + 0.15f;
        for (int i = 0; i < 2; i++)
        {
            Sprite sp = Tex("book_" + kind + "_btn" + i);
            Button b = WoodButton(right, "Button" + names[i], sp, BookBtn[i], names[i], 25f, acts[i]);
            RectTransform brt = (RectTransform)b.transform;
            CanvasGroup g = b.gameObject.AddComponent<CanvasGroup>();
            g.alpha = 0f;
            g.blocksRaycasts = false;
            brt.localScale = Vector3.zero;
            float at = btnAt + i * 0.12f;
            StartCoroutine(Tween(at, 0.35f, k => { g.alpha = Mathf.Clamp01(k * 2f); brt.localScale = Vector3.one * EaseOutBack(k); },
                                 () => { g.blocksRaycasts = true; }));
        }

        RectTransform front = UiKit.Rect("MotesFront", root);
        UiKit.Stretch(front);

        if (win || !lose)
        {
            int n = win ? 46 : 22;
            for (int i = 0; i < n; i++) AddPetal(i % 3 == 0 ? front : back, area);
        }
        if (lose || !win)
        {
            int n = lose ? 40 : 20;
            for (int i = 0; i < n; i++) AddSpore(i % 3 == 0 ? front : back, area);
        }
    }

    RectTransform Half(RectTransform book, string name, Sprite sprite)
    {
        RectTransform pivot = UiKit.Rect(name, book);
        UiKit.Center(pivot, Vector2.zero, new Vector2(SpineX - BookW * 0.5f, 0f));
        Image img = UiKit.Solid(pivot, "Art", Color.white);
        img.sprite = sprite;
        RectTransform rt = img.rectTransform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = sprite.pivot / sprite.rect.size;
        rt.sizeDelta = sprite.rect.size;
        rt.anchoredPosition = Vector2.zero;
        return pivot;
    }

    static void Pin(RectTransform rt, float x, float y, Vector2 size)
    {
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = size;
        rt.anchoredPosition = new Vector2(x - SpineX, BookH * 0.5f - y);
    }

    public static bool BuildPause(RectTransform overlay, UnityEngine.Events.UnityAction onResume,
                                  UnityEngine.Events.UnityAction onRestart, UnityEngine.Events.UnityAction onMenu)
    {
        if (!HasScroll()) return false;

        Image dim = UiKit.Solid(overlay, "Dim", new Color(0.07f, 0.09f, 0.06f, 0.6f));
        UiKit.Stretch(dim.rectTransform);
        dim.raycastTarget = true;

        Vector2 area = overlay.rect.size;
        if (area.x < 100f || area.y < 100f) area = new Vector2(1920f, 1080f);
        float scale = Mathf.Min(1f, 0.95f * area.y / 930f);

        RectTransform scroll = UiKit.Rect("Scroll", overlay);
        UiKit.Center(scroll, Vector2.zero, new Vector2(0f, 10f));
        scroll.localScale = Vector3.one * scale;

        RectTransform inner = UiKit.Rect("Inner", scroll);
        UiKit.Center(inner, Vector2.zero, Vector2.zero);
        Image art = UiKit.Solid(inner, "Art", Color.white);
        art.sprite = Tex("scroll");
        UiKit.Center(art.rectTransform, new Vector2(ScrollW, ScrollH), Vector2.zero);

        TMP_Text title = Text(inner, "Title", "Paused", 50f, new Color32(0x4A, 0x34, 0x28, 0xFF), TextAlignmentOptions.Center);
        UiKit.ApplyFont(title, true);
        UiKit.Center(title.rectTransform, new Vector2(380f, 80f), ScrollPos(ScrollTitle.x, ScrollTitle.y));

        string[] names = { "Resume", "Restart", "Menu" };
        UnityEngine.Events.UnityAction[] acts = { onResume, onRestart, onMenu };
        for (int i = 0; i < 3; i++)
        {
            Button b = WoodButtonScroll(inner, "Button" + names[i], Tex("scroll_btn" + i), ScrollBtn[i], names[i], acts[i]);
            b.name = "Button" + names[i];
        }

        TMP_Text hint = Text(inner, "Hint", "Esc: resume", 26f, new Color32(0xF3, 0xE9, 0xD0, 0xFF), TextAlignmentOptions.Center);
        UiKit.Center(hint.rectTransform, new Vector2(400f, 40f), ScrollPos(432f, 1060f));

        ScrollOpen anim = scroll.gameObject.AddComponent<ScrollOpen>();
        anim.inner = inner;
        anim.dim = dim;
        return true;
    }

    const float HintW = 1493f, HintH = 640f;

    public class HintRefs
    {
        public RectTransform scroll;
        public CanvasGroup content;
        public TMP_Text title, body, hint;
        public Image[] dots;
    }

    public static bool HasHint() { return File.Exists(Path.Combine(Dir, "hint_scroll.png")); }

    static Vector2 HintPos(float x, float y) { return new Vector2(x - HintW * 0.5f, HintH * 0.5f - y); }

    public static HintRefs BuildHint(RectTransform root, Image dim, int steps)
    {
        if (!HasHint()) return null;
        HintRefs r = new HintRefs();

        Vector2 area = root.rect.size;
        if (area.x < 100f || area.y < 100f) area = new Vector2(1920f, 1080f);
        float scale = Mathf.Min(0.85f, 0.92f * area.x / HintW);

        r.scroll = UiKit.Rect("HintScroll", root);
        UiKit.Center(r.scroll, Vector2.zero, new Vector2(0f, 90f));
        r.scroll.localScale = Vector3.one * scale;

        RectTransform inner = UiKit.Rect("Inner", r.scroll);
        UiKit.Center(inner, Vector2.zero, Vector2.zero);
        Image art = UiKit.Solid(inner, "Art", Color.white);
        art.sprite = Tex("hint_scroll");
        UiKit.Center(art.rectTransform, new Vector2(HintW, HintH), Vector2.zero);

        RectTransform content = UiKit.Rect("Content", inner);
        UiKit.Center(content, Vector2.zero, Vector2.zero);
        r.content = content.gameObject.AddComponent<CanvasGroup>();

        Color textColor = new Color32(0x4A, 0x34, 0x28, 0xFF);
        r.title = Text(content, "Title", "", 40f, textColor, TextAlignmentOptions.Center);
        UiKit.ApplyFont(r.title, true);
        UiKit.Center(r.title.rectTransform, new Vector2(370f, 60f), HintPos(746f, 192f));
        r.title.enableAutoSizing = true;
        r.title.fontSizeMin = 24f;
        r.title.fontSizeMax = 40f;

        r.body = Text(content, "Body", "", 31f, textColor, TextAlignmentOptions.Center);
        UiKit.Center(r.body.rectTransform, new Vector2(820f, 160f), HintPos(746f, 325f));
        r.body.textWrappingMode = TextWrappingModes.Normal;
        r.body.enableAutoSizing = true;
        r.body.fontSizeMin = 20f;
        r.body.fontSizeMax = 31f;

        r.dots = new Image[steps];
        for (int i = 0; i < steps; i++)
        {
            Image dot = UiKit.Solid(inner, "Dot" + i, textColor);
            UiKit.Center(dot.rectTransform, new Vector2(12f, 12f), HintPos(746f + (i - (steps - 1) * 0.5f) * 28f, 428f));
            r.dots[i] = dot;
        }

        r.hint = Text(inner, "Hint", "Click to continue", 24f, new Color32(0x8A, 0x5E, 0x46, 0xFF), TextAlignmentOptions.Center);
        UiKit.Center(r.hint.rectTransform, new Vector2(600f, 36f), HintPos(746f, 466f));

        ScrollOpen anim = r.scroll.gameObject.AddComponent<ScrollOpen>();
        anim.inner = inner;
        anim.dim = dim;
        anim.dimAlpha = 0.5f;
        anim.horizontal = true;
        return r;
    }

    static Vector2 ScrollPos(float x, float y) { return new Vector2(x - ScrollW * 0.5f, ScrollH * 0.5f - y); }

    static Button WoodButtonScroll(RectTransform parent, string name, Sprite sprite, Vector2 topLeft, string text,
                                   UnityEngine.Events.UnityAction onClick)
    {
        Button b = MakeWood(parent, name, sprite, text, 40f, onClick);
        RectTransform rt = (RectTransform)b.transform;
        rt.anchoredPosition = ScrollPos(topLeft.x + sprite.rect.width * 0.5f, topLeft.y + sprite.rect.height * 0.5f);
        return b;
    }

    static Button WoodButton(RectTransform half, string name, Sprite sprite, Vector2 topLeft, string text, float size,
                             UnityEngine.Events.UnityAction onClick)
    {
        Button b = MakeWood(half, name, sprite, text, size, onClick);
        RectTransform rt = (RectTransform)b.transform;
        Pin(rt, topLeft.x + sprite.rect.width * 0.5f, topLeft.y + sprite.rect.height * 0.5f, sprite.rect.size);
        return b;
    }

    static Button MakeWood(RectTransform parent, string name, Sprite sprite, string text, float size, UnityEngine.Events.UnityAction onClick)
    {
        RectTransform rt = UiKit.Rect(name, parent);
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = sprite.rect.size;

        Image glow = UiKit.Solid(rt, "Glow", new Color(1f, 0.9f, 0.6f, 0f));
        glow.sprite = GlowSprite();
        UiKit.Center(glow.rectTransform, sprite.rect.size + new Vector2(40f, 34f), Vector2.zero);

        Image img = UiKit.Solid(rt, "Wood", Color.white);
        img.sprite = sprite;
        img.raycastTarget = true;
        UiKit.Center(img.rectTransform, sprite.rect.size, Vector2.zero);

        Button button = rt.gameObject.AddComponent<Button>();
        button.targetGraphic = img;
        button.transition = Selectable.Transition.ColorTint;
        Navigation nav = new Navigation();
        nav.mode = Navigation.Mode.None;
        button.navigation = nav;
        ColorBlock colors = button.colors;
        colors.normalColor = new Color(0.9f, 0.9f, 0.9f, 1f);
        colors.highlightedColor = Color.white;
        colors.pressedColor = new Color(0.72f, 0.72f, 0.72f, 1f);
        colors.selectedColor = new Color(0.9f, 0.9f, 0.9f, 1f);
        colors.disabledColor = new Color(0.6f, 0.6f, 0.6f, 0.7f);
        colors.colorMultiplier = 1f;
        colors.fadeDuration = 0.08f;
        button.colors = colors;
        if (onClick != null) button.onClick.AddListener(onClick);

        TMP_Text label = Text(rt, "Label", text, size, new Color32(0xFB, 0xEE, 0xD2, 0xFF), TextAlignmentOptions.Center);
        UiKit.Center(label.rectTransform, sprite.rect.size, new Vector2(0f, 2f));
        label.outlineWidth = 0.18f;
        label.outlineColor = new Color32(0x3A, 0x1E, 0x14, 0xFF);

        WobbleButton wob = rt.gameObject.AddComponent<WobbleButton>();
        wob.glow = glow;
        return button;
    }

    static TMP_Text Text(RectTransform parent, string name, string text, float size, Color color, TextAlignmentOptions align)
    {
        TMP_Text t = UiKit.Label(parent, name, text, size, color, align, FontStyles.Normal);
        TMP_FontAsset f = PixelFont();
        if (f != null) t.font = f;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        return t;
    }

    static Sprite glowSprite;
    static Sprite GlowSprite()
    {
        if (glowSprite != null) return glowSprite;
        const int size = 32;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        Color32[] px = new Color32[size * size];
        float c = (size - 1) * 0.5f;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float r = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / c;
                float a = Mathf.Clamp01(1f - r);
                px[y * size + x] = new Color32(255, 255, 255, (byte)(255f * a * a));
            }
        tex.SetPixels32(px);
        tex.Apply();
        tex.name = "paper_glow";
        tex.wrapMode = TextureWrapMode.Clamp;
        glowSprite = Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
        return glowSprite;
    }

    Vector2 Area()
    {
        Vector2 area = root.rect.size;
        if (area.x < 100f || area.y < 100f) area = new Vector2(1920f, 1080f);
        return area;
    }

    void AddPetal(RectTransform parent, Vector2 area)
    {
        Sprite sp = Tex("petal_" + Random.Range(0, 3), FilterMode.Point);
        if (sp == null) return;
        Image img = UiKit.Solid(parent, "Petal", Color.white);
        img.sprite = sp;
        RectTransform rt = img.rectTransform;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = sp.rect.size * Random.Range(3, 5);

        Mote m = new Mote();
        m.rt = rt; m.image = img; m.petal = true;
        m.x = Random.Range(-area.x * 0.5f, area.x * 0.5f);
        m.y = Random.Range(area.y * 0.5f, area.y * 1.6f);
        m.speed = Random.Range(70f, 150f);
        m.sway = Random.Range(20f, 60f);
        m.swayRate = Random.Range(0.7f, 1.8f);
        m.phase = Random.Range(0f, 6.28f);
        m.spin = Random.Range(-120f, 120f);
        m.alpha = Random.Range(0.75f, 1f);
        motes.Add(m);
        img.color = new Color(1f, 1f, 1f, m.alpha);
    }

    void AddSpore(RectTransform parent, Vector2 area)
    {
        Color[] palette =
        {
            new Color(0.78f, 0.55f, 0.95f), new Color(0.55f, 0.9f, 0.85f), new Color(0.85f, 0.95f, 0.6f), new Color(0.95f, 0.7f, 0.95f)
        };
        Image img = UiKit.Solid(parent, "Spore", palette[Random.Range(0, palette.Length)]);
        img.sprite = GlowSprite();
        RectTransform rt = img.rectTransform;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        float s = Random.Range(14f, 34f);
        rt.sizeDelta = new Vector2(s, s);

        Image core = UiKit.Solid(rt, "Core", Color.Lerp(img.color, Color.white, 0.6f));
        UiKit.Center(core.rectTransform, new Vector2(4f, 4f), Vector2.zero);

        Mote m = new Mote();
        m.rt = rt; m.image = img; m.petal = false;
        m.x = Random.Range(-area.x * 0.5f, area.x * 0.5f);
        m.y = Random.Range(-area.y * 0.9f, area.y * 0.4f);
        m.speed = Random.Range(14f, 40f);
        m.sway = Random.Range(18f, 50f);
        m.swayRate = Random.Range(0.3f, 0.9f);
        m.phase = Random.Range(0f, 6.28f);
        m.alpha = Random.Range(0.5f, 0.9f);
        motes.Add(m);
    }

    void Update()
    {
        if (root == null) return;
        float dt = Time.unscaledDeltaTime;
        float now = Time.unscaledTime;
        Vector2 area = Area();
        float hw = area.x * 0.5f, hh = area.y * 0.5f;

        for (int i = 0; i < motes.Count; i++)
        {
            Mote m = motes[i];
            if (m.rt == null) continue;
            if (m.petal)
            {
                m.y -= m.speed * dt;
                if (m.y < -hh - 30f) { m.y = hh + 30f; m.x = Random.Range(-hw, hw); }
                float px = m.x + Mathf.Sin(now * m.swayRate + m.phase) * m.sway;
                m.rt.anchoredPosition = new Vector2(px, m.y);
                m.rt.localRotation = Quaternion.Euler(0f, 0f, now * m.spin + m.phase * 57f);
                m.rt.localScale = new Vector3(0.35f + 0.65f * Mathf.Abs(Mathf.Sin(now * m.swayRate * 1.7f + m.phase)), 1f, 1f);
            }
            else
            {
                m.y += m.speed * dt;
                if (m.y > hh + 30f) { m.y = -hh - 30f; m.x = Random.Range(-hw, hw); }
                float px = m.x + Mathf.Sin(now * m.swayRate + m.phase) * m.sway;
                float py = m.y + Mathf.Cos(now * m.swayRate * 1.3f + m.phase) * m.sway * 0.3f;
                m.rt.anchoredPosition = new Vector2(px, py);
                Color c = m.image.color;
                c.a = m.alpha * (0.35f + 0.65f * (0.5f + 0.5f * Mathf.Sin(now * 2.2f + m.phase * 3f)));
                m.image.color = c;
            }
        }
    }

    IEnumerator Tween(float delay, float duration, System.Action<float> step, System.Action done = null)
    {
        float clock = 0f;
        while (clock < delay) { clock += Time.unscaledDeltaTime; yield return null; }
        clock = 0f;
        step(0f);
        while (clock < duration)
        {
            clock += Time.unscaledDeltaTime;
            step(Mathf.Clamp01(clock / duration));
            yield return null;
        }
        step(1f);
        if (done != null) done();
    }

    IEnumerator After(float delay, System.Action action)
    {
        float clock = 0f;
        while (clock < delay) { clock += Time.unscaledDeltaTime; yield return null; }
        action();
    }

    public static float EaseOutBack(float x)
    {
        const float c1 = 1.70158f;
        const float c3 = c1 + 1f;
        float u = x - 1f;
        return 1f + c3 * u * u * u + c1 * u * u;
    }

    public static float EaseOutCubic(float x)
    {
        float u = 1f - x;
        return 1f - u * u * u;
    }
}

public class ScrollOpen : MonoBehaviour
{
    public RectTransform inner;
    public Image dim;
    public float dimAlpha = 0.6f;
    public bool horizontal;
    float clock;

    void OnEnable()
    {
        clock = 0f;
        Apply(0f);
    }

    void Update()
    {
        if (clock >= 1f) return;
        clock = Mathf.Min(1f, clock + Time.unscaledDeltaTime / 0.38f);
        Apply(clock);
    }

    void Apply(float k)
    {
        if (inner != null)
        {
            float main = Mathf.LerpUnclamped(0.08f, 1f, PaperUi.EaseOutBack(k));
            float side = Mathf.Lerp(0.92f, 1f, PaperUi.EaseOutCubic(k));
            inner.localScale = horizontal ? new Vector3(main, side, 1f) : new Vector3(side, main, 1f);
        }
        if (dim != null)
        {
            Color c = dim.color;
            c.a = dimAlpha * Mathf.Clamp01(k * 2f);
            dim.color = c;
        }
    }
}

public class WobbleButton : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
{
    public Image glow;
    bool hover, pressed;
    float hoverClock;
    float scale = 1f, glowA;

    public void OnPointerEnter(PointerEventData e)
    {
        hover = true;
        hoverClock = 0f;
        SoundFx.Play(SoundId.Select, 0.35f, 1.2f);
    }

    public void OnPointerExit(PointerEventData e) { hover = false; pressed = false; }
    public void OnPointerDown(PointerEventData e) { pressed = true; }
    public void OnPointerUp(PointerEventData e) { pressed = false; }

    void OnDisable()
    {
        hover = pressed = false;
        scale = 1f;
        glowA = 0f;
        transform.localRotation = Quaternion.identity;
        transform.localScale = Vector3.one;
        if (glow != null) { Color c = glow.color; c.a = 0f; glow.color = c; }
    }

    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        hoverClock += dt;

        float target = pressed ? 0.95f : hover ? 1.07f : 1f;
        scale = Mathf.MoveTowards(scale, target, dt * 1.4f);

        float angle = 0f;
        if (hover)
        {
            angle = Mathf.Sin(hoverClock * 16f) * 4f * Mathf.Exp(-hoverClock * 4f)
                  + Mathf.Sin(hoverClock * 3f) * 0.8f;
        }
        transform.localRotation = Quaternion.Euler(0f, 0f, angle);

        if (transform.localScale.x > 0.98f || hover) transform.localScale = Vector3.one * scale;

        glowA = Mathf.MoveTowards(glowA, hover ? 0.55f : 0f, dt * 3f);
        if (glow != null) { Color c = glow.color; c.a = glowA; glow.color = c; }
    }
}
