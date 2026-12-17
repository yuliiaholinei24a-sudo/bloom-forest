using TMPro;
using UnityEngine;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public class MatchHud : MonoBehaviour
{
    public static bool DebugVisible { get; private set; }

    [Header("Шрифт")]
    [Tooltip("Шрифт цифр і підписів. Порожньо = шрифт напису результату (він точно вміє кирилицю)")]
    [SerializeField] TMP_FontAsset font;

    [Header("Кольори")]
    [SerializeField] Color plateTextColor = new Color32(0x3B, 0x2A, 0x1E, 0xFF);
    static readonly Color32 PlateTextGlow = new Color32(0xE8, 0xDC, 0xC4, 0xFF);
    [SerializeField] Color timerRedColor = new Color32(0x9A, 0x24, 0x1E, 0xFF);

    [Header("Таймер і рахунок (вгорі по центру, у пікселях Canvas 1920x1080)")]
    [Tooltip("Останні скільки секунд таймер червоніє й пульсує (працює, коли в GameManager задано ліміт часу)")]
    [SerializeField] float redSeconds = 60f;
    [SerializeField] Vector2 timerPlateSize = new Vector2(210f, 66f);
    [SerializeField] float timerTextSize = 40f;
    [SerializeField] bool showScore = true;
    [SerializeField] Vector2 scorePlateSize = new Vector2(130f, 66f);
    [SerializeField] float scoreTextSize = 40f;
    [SerializeField] float plateGap = 4f;
    [Tooltip("Відступ плашок від верхнього краю екрана")]
    [SerializeField] float topMargin = 6f;

    [Header("Шкала нектару (знизу зліва)")]
    [SerializeField] bool showEnergyBar = true;
    [Tooltip("Сховати старий напис EnergyText, який показує UIManager (нова шкала його замінює)")]
    [SerializeField] bool hideOldEnergyText = true;
    [SerializeField] Color energyColor = new Color32(0x8E, 0x6C, 0xFF, 0xFF);
    [SerializeField] Color energyFullColor = new Color32(0xFF, 0xB0, 0xEE, 0xFF);
    [SerializeField] Color energyBackColor = new Color32(0x1B, 0x12, 0x2E, 0xFF);
    [Tooltip("Відстань від лівого й нижнього краю екрана до кута шкали")]
    [SerializeField] Vector2 energyBarOffset = new Vector2(24f, 20f);
    [SerializeField] Vector2 energyBarSize = new Vector2(340f, 58f);

    [Header("Підказка «Наступна» (знизу зліва, над шкалою)")]
    [SerializeField] bool showNextCard = true;
    [SerializeField] Vector2 nextCardOffset = new Vector2(24f, 88f);
    [SerializeField] Vector2 nextCardSize = new Vector2(150f, 158f);

    [Header("Подвійний нектар (останні секунди матчу, див. GameManager)")]
    [Tooltip("Показувати позначку ×2 біля шкали нектару й напис-оголошення, коли нектар прискорюється")]
    [SerializeField] bool showDoubleEnergy = true;
    [SerializeField] Color doubleEnergyColor = new Color32(0xFA, 0xDE, 0x82, 0xFF);

    [Header("Налагодження")]
    [Tooltip("Чи видно таблицю під таймером на старті гри. Під час гри її вмикає й вимикає F3")]
    [SerializeField] bool debugPanelAtStart = false;
    [SerializeField] Vector2 debugSize = new Vector2(720f, 78f);
    [SerializeField] float debugFontSize = 19f;

    const int PlateScale = 2;
    const int PlateBorder = 7;
    const float PlateInset = 12f;

    static readonly Vector2 TopCenter = new Vector2(0.5f, 1f);
    static readonly Vector2 BottomLeft = Vector2.zero;

    GameManager game;
    UnitSpawner spawner;
    EnergySystem playerEnergy;
    AIController ai;
    CardSystem cards;
    Tower[] towers = new Tower[0];

    TMP_Text timerText;
    TMP_Text statsText;
    GameObject statsPanel;

    readonly int[] scores = new int[2];
    readonly float[] scorePop = new float[2];
    readonly TMP_Text[] scoreTexts = new TMP_Text[2];

    TMP_Text energyNumber;
    RectTransform energyFill;
    Image energyFillImage;
    int shownEnergy = -1;
    float shownFraction = -1f;

    GameObject nextPanel;
    Image nextIcon;
    TMP_Text nextName;
    TMP_Text nextCost;
    CardData shownNext;
    bool nextDirty = true;

    GameObject doubleBadge;
    TMP_Text doubleBadgeText;
    TMP_Text announceText;
    bool doubleShown;
    float announceTimer;

    int shownSeconds = -1;
    float statsTimer;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOnPlay()
    {
        DebugVisible = false;
    }

    void Start()
    {
        game = GetComponent<GameManager>();
        if (game == null) game = FindAnyObjectByType<GameManager>();
        spawner = FindAnyObjectByType<UnitSpawner>();
        playerEnergy = FindAnyObjectByType<EnergySystem>();
        ai = FindAnyObjectByType<AIController>();
        cards = FindAnyObjectByType<CardSystem>();

        Canvas canvas = UiKit.FindOverlayCanvas();
        if (game == null || canvas == null)
        {
            Debug.LogError("MatchHud: не знайдено GameManager або головний Canvas (Screen Space - Overlay)");
            enabled = false;
            return;
        }

        DebugVisible = debugPanelAtStart;
        Build(canvas);
        HideOldEnergyUi();

        towers = FindObjectsByType<Tower>();
        for (int i = 0; i < towers.Length; i++) towers[i].Destroyed += OnTowerDestroyed;
    }

    void OnDestroy()
    {
        for (int i = 0; i < towers.Length; i++)
        {
            if (towers[i] != null) towers[i].Destroyed -= OnTowerDestroyed;
        }
    }

    void Update()
    {
        HandleDebugKey();
        UpdateTimer();
        UpdateScorePop();
        if (showDoubleEnergy) UpdateDoubleEnergy();
        if (energyFill != null) UpdateEnergy();
        if (nextPanel != null) UpdateNextCard();

        if (statsPanel == null) return;
        statsPanel.SetActive(DebugVisible);
        if (DebugVisible) UpdateStats();
    }

    void HandleDebugKey()
    {
#if ENABLE_INPUT_SYSTEM
        Keyboard kb = Keyboard.current;
        if (kb != null && kb[Key.F3].wasPressedThisFrame) DebugVisible = !DebugVisible;
#else
        if (Input.GetKeyDown(KeyCode.F3)) DebugVisible = !DebugVisible;
#endif
    }

    void UpdateTimer()
    {
        bool countdown = game.TimeLimit > 0f;
        float value = countdown ? Mathf.Max(0f, game.TimeLimit - game.Elapsed) : game.Elapsed;
        int seconds = countdown ? Mathf.CeilToInt(value) : Mathf.FloorToInt(value);

        if (seconds != shownSeconds)
        {
            shownSeconds = seconds;
            timerText.text = (seconds / 60) + ":" + (seconds % 60).ToString("00");
        }

        bool warning = countdown && value <= redSeconds;
        timerText.color = warning ? timerRedColor : plateTextColor;

        float pulse = warning ? 1f + 0.08f * Mathf.Max(0f, Mathf.Sin(Time.unscaledTime * Mathf.PI * 2f)) : 1f;
        timerText.rectTransform.localScale = new Vector3(pulse, pulse, 1f);
    }

    void OnTowerDestroyed(Tower tower)
    {
        int side = tower.Team == Team.Enemy ? 0 : 1;
        scores[side]++;
        scorePop[side] = 1f;
        if (scoreTexts[side] != null) scoreTexts[side].text = scores[side].ToString();
    }

    void UpdateScorePop()
    {
        for (int side = 0; side < 2; side++)
        {
            if (scoreTexts[side] == null || scorePop[side] <= 0f) continue;
            scorePop[side] = Mathf.MoveTowards(scorePop[side], 0f, Time.unscaledDeltaTime * 3f);
            float s = 1f + 0.5f * scorePop[side];
            scoreTexts[side].rectTransform.localScale = new Vector3(s, s, 1f);
        }
    }

    void UpdateDoubleEnergy()
    {
        bool on = game.DoubleEnergy;
        if (on != doubleShown)
        {
            doubleShown = on;
            if (doubleBadge != null) doubleBadge.SetActive(on);
            if (on && announceText != null)
            {
                announceText.gameObject.SetActive(true);
                announceTimer = 2.8f;
                SoundFx.Play(SoundId.Whoosh, 0.9f);
            }
            else if (!on && announceText != null)
            {
                announceTimer = 0f;
                announceText.gameObject.SetActive(false);
            }
        }

        if (on && doubleBadgeText != null)
        {
            float pulse = 1f + 0.12f * Mathf.Max(0f, Mathf.Sin(Time.unscaledTime * Mathf.PI * 2f));
            doubleBadgeText.rectTransform.localScale = new Vector3(pulse, pulse, 1f);
        }

        if (announceText != null && announceTimer > 0f)
        {
            announceTimer -= Time.deltaTime;
            if (announceTimer <= 0f)
            {
                announceText.gameObject.SetActive(false);
                return;
            }

            float born = 2.8f - announceTimer;
            float pop = Mathf.Clamp01(born / 0.25f);
            float scale = Mathf.Lerp(1.6f, 1f, 1f - (1f - pop) * (1f - pop));
            announceText.rectTransform.localScale = new Vector3(scale, scale, 1f);
            announceText.alpha = Mathf.Clamp01(announceTimer / 0.6f);
        }
    }

    void UpdateEnergy()
    {
        float max = Mathf.Max(0.01f, playerEnergy.maxEnergy);
        float fraction = Mathf.Clamp01(playerEnergy.currentEnergy / max);

        if (Mathf.Abs(fraction - shownFraction) > 0.001f)
        {
            shownFraction = fraction;
            energyFill.anchorMax = new Vector2(fraction, 1f);
            energyFillImage.color = fraction >= 0.999f ? energyFullColor : energyColor;
        }

        int whole = playerEnergy.GetCurrentEnergyInt();
        if (whole != shownEnergy)
        {
            shownEnergy = whole;
            energyNumber.text = whole.ToString();
        }
    }

    void UpdateNextCard()
    {
        CardData next = cards != null ? cards.NextCard : null;
        if (!nextDirty && next == shownNext) return;
        nextDirty = false;
        shownNext = next;

        nextPanel.SetActive(next != null);
        if (next == null) return;

        Sprite sprite = CardView.SpriteFor(next);
        nextIcon.sprite = sprite;
        nextIcon.enabled = sprite != null;
        nextName.text = next.displayName;
        nextCost.text = next.cost.ToString();
    }

    void UpdateStats()
    {
        statsTimer -= Time.unscaledDeltaTime;
        if (statsTimer > 0f) return;
        statsTimer = 0.25f;

        string units = spawner != null
            ? "Units: you " + spawner.PlayerSpawned + " | enemy " + spawner.EnemySpawned
            : "Units: ?";
        string mineWasted = playerEnergy != null ? playerEnergy.WastedEnergy.ToString("0.0") : "?";
        string theirWasted = ai != null ? ai.WastedEnergy.ToString("0.0") : "?";
        string enemy = ai != null && ai.NextCard != null
            ? "Enemy: " + UiKit.EnergyName.ToLowerInvariant() + " " + ai.EnergyInt + " | next " + ai.NextCard.displayName + " (" + ai.NextCard.cost + ")"
              + " | spells " + ai.SpellsCast
            : "Enemy: ?";

        statsText.text = units + "     Wasted: you " + mineWasted + " | enemy " + theirWasted + "\n" + enemy;
    }

    void HideOldEnergyUi()
    {
        if (!hideOldEnergyText || (energyFill == null && !PondPanel.Active)) return;

        UIManager ui = FindAnyObjectByType<UIManager>();
        if (ui == null) return;
        if (ui.EnergyText != null) ui.EnergyText.gameObject.SetActive(false);
        if (ui.EnergyBar != null) ui.EnergyBar.gameObject.SetActive(false);
    }

    void Build(Canvas canvas)
    {
        GameObject root = new GameObject("MatchHud_UI", typeof(RectTransform));
        RectTransform rootRt = (RectTransform)root.transform;
        rootRt.SetParent(canvas.transform, false);
        Stretch(rootRt, 0f);
        rootRt.SetAsFirstSibling();

        Sprite plate = UiKit.Load("plate", PlateBorder);
        if (plate == null) plate = MakePlateSprite();

        RectTransform timerContent;
        MakePlate(rootRt, "TimerPlate", plate, TopCenter, timerPlateSize, new Vector2(0f, -topMargin), out timerContent);
        timerText = MakeText(timerContent, "TimerText", timerTextSize, FontStyles.Bold, 0.3f);
        UiKit.ApplyNumberFont(timerText);
        timerText.outlineWidth = 0f;
        PixelDigits.MakeBold(timerText);
        timerText.text = "0:00";

        if (showScore) BuildScore(rootRt, plate);

        RectTransform statsContent;
        Vector2 statsOffset = new Vector2(0f, -(topMargin + timerPlateSize.y + plateGap));
        RectTransform statsRt = MakePlate(rootRt, "DebugPanel", plate, TopCenter, debugSize, statsOffset, out statsContent);
        statsPanel = statsRt.gameObject;
        statsText = MakeText(statsContent, "DebugText", debugFontSize, FontStyles.Normal, 0.15f);
        statsPanel.SetActive(DebugVisible);

        if (showEnergyBar && playerEnergy != null && !PondPanel.Active) BuildEnergyBar(rootRt, plate);
        if (showNextCard && cards != null && !PondPanel.Active) BuildNextCard(rootRt, plate);
        if (showDoubleEnergy) BuildDoubleEnergy(rootRt, plate);
    }

    void BuildDoubleEnergy(RectTransform root, Sprite plate)
    {
        if (showEnergyBar && playerEnergy != null && !PondPanel.Active)
        {
            RectTransform content;
            Vector2 offset = new Vector2(energyBarOffset.x + energyBarSize.x + 6f, energyBarOffset.y);
            RectTransform badge = MakePlate(root, "DoubleEnergyBadge", plate, BottomLeft,
                                            new Vector2(92f, energyBarSize.y), offset, out content);
            doubleBadge = badge.gameObject;
            doubleBadgeText = MakeText(content, "DoubleEnergyText", 36f, FontStyles.Bold, 0.3f);
            doubleBadgeText.text = "×2";
            doubleBadgeText.color = doubleEnergyColor;
            doubleBadge.SetActive(false);
        }

        announceText = MakeText(root, "DoubleEnergyAnnounce", 46f, FontStyles.Bold, 0.35f);
        announceText.text = "DOUBLE " + UiKit.EnergyName.ToUpperInvariant() + "!";
        announceText.color = Color.white;
        announceText.enableVertexGradient = true;
        announceText.colorGradient = new VertexGradient(new Color32(0xFF, 0xF0, 0xA0, 0xFF), new Color32(0xFF, 0xF0, 0xA0, 0xFF),
                                                        new Color32(0xF0, 0x9A, 0x3C, 0xFF), new Color32(0xF0, 0x9A, 0x3C, 0xFF));
        announceText.outlineColor = new Color32(0x5C, 0x34, 0x1A, 0xFF);
        announceText.characterSpacing = 4f;
        Material am = announceText.fontMaterial;
        am.EnableKeyword(ShaderUtilities.Keyword_Underlay);
        am.SetColor(ShaderUtilities.ID_UnderlayColor, new Color(0f, 0f, 0f, 0.55f));
        am.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, 0.5f);
        am.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, -0.7f);
        am.SetFloat(ShaderUtilities.ID_UnderlayDilate, 0.4f);
        Place(announceText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
              new Vector2(900f, 64f), new Vector2(0f, -(topMargin + timerPlateSize.y + 14f)));
        announceText.gameObject.SetActive(false);
    }

    void BuildScore(RectTransform root, Sprite plate)
    {
        Sprite icon = UiKit.Load("icon_tower");
        float x = timerPlateSize.x * 0.5f + plateGap + scorePlateSize.x * 0.5f;

        for (int side = 0; side < 2; side++)
        {
            bool mine = side == 0;
            RectTransform content;
            MakePlate(root, mine ? "ScoreMine" : "ScoreEnemy", plate, TopCenter, scorePlateSize,
                      new Vector2(mine ? -x : x, -topMargin), out content);

            Sprite sideIcon = UiKit.Load(mine ? "icon_side_mine" : "icon_side_enemy");
            Sprite useIcon = sideIcon != null ? sideIcon : icon;
            if (useIcon != null)
            {
                int iconScale = sideIcon != null ? 3 : PlateScale;
                Image img = UiKit.Picture(content, "SideIcon", useIcon, iconScale);
                if (sideIcon == null)
                    img.color = mine ? new Color32(0xA8, 0x30, 0x6A, 0xFF) : new Color32(0x5A, 0x36, 0x4E, 0xFF);
                Vector2 mid = new Vector2(0.5f, 0.5f);
                Place(img.rectTransform, mid, mid, mid, useIcon.rect.size * iconScale, new Vector2(mine ? -22f : 22f, 0f));
            }

            TMP_Text number = MakeText(content, "ScoreNumber", scoreTextSize, FontStyles.Bold, 0.3f);
            number.text = "0";
            number.color = mine ? new Color32(0xA8, 0x30, 0x6A, 0xFF) : new Color32(0x5A, 0x36, 0x4E, 0xFF);
            number.alignment = TextAlignmentOptions.Midline;
            UiKit.ApplyNumberFont(number);
            number.outlineWidth = 0f;
            PixelDigits.MakeBold(number);
            Vector2 center = new Vector2(0.5f, 0.5f);
            Place(number.rectTransform, center, center, center, new Vector2(66f, 50f), new Vector2(mine ? 24f : -24f, 0f));
            scoreTexts[side] = number;
        }
    }

    void BuildEnergyBar(RectTransform root, Sprite plate)
    {
        RectTransform content;
        MakePlate(root, "EnergyPanel", plate, BottomLeft, energyBarSize, energyBarOffset, out content);

        energyNumber = MakeText(content, "EnergyNumber", 34f, FontStyles.Bold, 0.3f);
        UiKit.ApplyNumberFont(energyNumber);
        energyNumber.text = "0";
        Place(energyNumber.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
              new Vector2(46f, 0f), Vector2.zero);

        Image frame = MakeImage(content, "EnergyFrame", UiKit.DarkOutline);
        Inset(frame.rectTransform, 52f, 0f, 0f, 0f);

        Image back = MakeImage(frame.rectTransform, "EnergyBack", energyBackColor);
        Inset(back.rectTransform, 3f, 3f, 3f, 3f);

        energyFillImage = MakeImage(back.rectTransform, "EnergyFill", energyColor);
        energyFill = energyFillImage.rectTransform;
        Inset(energyFill, 0f, 0f, 0f, 0f);

        int segments = Mathf.Max(1, Mathf.RoundToInt(playerEnergy.maxEnergy));
        for (int i = 1; i < segments; i++)
        {
            Image tick = MakeImage(back.rectTransform, "Tick" + i, energyBackColor);
            float x = (float)i / segments;
            Place(tick.rectTransform, new Vector2(x, 0f), new Vector2(x, 1f), new Vector2(0.5f, 0.5f),
                  new Vector2(3f, 0f), Vector2.zero);
        }
    }

    void BuildNextCard(RectTransform root, Sprite plate)
    {
        RectTransform content;
        RectTransform panel = MakePlate(root, "NextCardPanel", plate, BottomLeft, nextCardSize, nextCardOffset, out content);
        nextPanel = panel.gameObject;

        TMP_Text label = MakeText(content, "NextLabel", 19f, FontStyles.Bold, 0.25f);
        label.text = "Next";
        label.color = UiKit.Gold3;
        Place(label.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
              new Vector2(0f, 26f), new Vector2(0f, -1f));

        nextIcon = MakeImage(content, "NextIcon", Color.white);
        nextIcon.preserveAspect = true;
        Place(nextIcon.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
              new Vector2(72f, 72f), new Vector2(0f, -28f));

        nextCost = MakeText(content, "NextCost", 26f, FontStyles.Bold, 0.3f);
        UiKit.ApplyNumberFont(nextCost);
        nextCost.color = UiKit.Lav1;
        Place(nextCost.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
              new Vector2(34f, 34f), new Vector2(2f, -26f));

        nextName = MakeText(content, "NextName", 18f, FontStyles.Normal, 0.2f);
        nextName.enableAutoSizing = true;
        nextName.fontSizeMin = 11f;
        nextName.fontSizeMax = 18f;
        Place(nextName.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
              new Vector2(0f, 34f), Vector2.zero);
    }

    RectTransform MakePlate(RectTransform parent, string name, Sprite sprite, Vector2 anchor, Vector2 size,
                            Vector2 offset, out RectTransform content)
    {
        Image frame = UiKit.Frame(parent, name, sprite, PlateScale, size);
        RectTransform rt = frame.rectTransform;
        rt.anchorMin = anchor;
        rt.anchorMax = anchor;
        rt.pivot = anchor;
        rt.sizeDelta = size;
        rt.anchoredPosition = offset;

        RectTransform inner = UiKit.Rect("Content", rt);
        Inset(inner, PlateInset, PlateInset, PlateInset, PlateInset);
        content = inner;
        return rt;
    }

    TMP_Text MakeText(RectTransform parent, string name, float size, FontStyles style, float outline)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        RectTransform rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        Stretch(rt, 2f);

        TextMeshProUGUI text = go.GetComponent<TextMeshProUGUI>();
        if (UiKit.Font == null && game != null) UiKit.Font = game.UiFont;
        text.fontSize = size;
        text.fontStyle = style;
        UiKit.ApplyFont(text, (style & FontStyles.Bold) != 0);
        if (UiKit.Font == null && font != null) text.font = font;
        text.alignment = TextAlignmentOptions.Center;
        text.color = plateTextColor;
        text.overflowMode = TextOverflowModes.Overflow;
        text.raycastTarget = false;
        text.outlineWidth = outline;
        text.outlineColor = PlateTextGlow;
        return text;
    }

    static Image MakeImage(RectTransform parent, string name, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);

        Image image = go.GetComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    static void Stretch(RectTransform rt, float inset)
    {
        Inset(rt, inset, inset, inset, inset);
    }

    static void Inset(RectTransform rt, float left, float bottom, float right, float top)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(left, bottom);
        rt.offsetMax = new Vector2(-right, -top);
    }

    static void Place(RectTransform rt, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot,
                      Vector2 size, Vector2 position)
    {
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.pivot = pivot;
        rt.sizeDelta = size;
        rt.anchoredPosition = position;
    }

    static Sprite MakePlateSprite()
    {
        const int n = 21;
        Color32 darkColor = UiKit.DarkOutline;
        Color32 bronzeLight = new Color32(0xBC, 0x8C, 0x5C, 0xFF);
        Color32 bronzeMid = new Color32(0x9C, 0x6C, 0x46, 0xFF);
        Color32 gold = new Color32(0xB0, 0x80, 0x28, 0xFF);

        Color32[] px = new Color32[n * n];
        for (int y = 0; y < n; y++)
        {
            for (int x = 0; x < n; x++)
            {
                int dTop = n - 1 - y;
                int d = Mathf.Min(Mathf.Min(x, y), Mathf.Min(n - 1 - x, dTop));
                bool lit = d == dTop || d == x;

                Color32 c;
                if (d == 0) c = darkColor;
                else if (d == 1) c = bronzeLight;
                else if (d == 2) c = bronzeMid;
                else if (d == 3) c = gold;
                else if (d == 4) c = darkColor;
                else if (d == 5) c = lit ? UiKit.Plum3 : UiKit.Plum1;
                else c = UiKit.Plum2;
                px[y * n + x] = c;
            }
        }

        int[] cut = { 0, 0, 1, 0, 0, 1 };
        for (int k = 0; k < cut.Length; k += 2)
        {
            int dx = cut[k];
            int dy = cut[k + 1];
            px[dy * n + dx] = default(Color32);
            px[dy * n + (n - 1 - dx)] = default(Color32);
            px[(n - 1 - dy) * n + dx] = default(Color32);
            px[(n - 1 - dy) * n + (n - 1 - dx)] = default(Color32);
        }
        px[1 * n + 1] = darkColor;
        px[1 * n + (n - 2)] = darkColor;
        px[(n - 2) * n + 1] = darkColor;
        px[(n - 2) * n + (n - 2)] = darkColor;

        px[3 * n + 3] = UiKit.Gold4;
        px[3 * n + (n - 4)] = UiKit.Gold4;
        px[(n - 4) * n + 3] = UiKit.Gold4;
        px[(n - 4) * n + (n - 4)] = UiKit.Gold4;

        Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        tex.name = "hud_plate";
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.SetPixels32(px);
        tex.Apply();

        return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f, 0,
                             SpriteMeshType.FullRect, new Vector4(PlateBorder, PlateBorder, PlateBorder, PlateBorder));
    }
}
