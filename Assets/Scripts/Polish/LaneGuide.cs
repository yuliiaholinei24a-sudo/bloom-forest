using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class LaneGuide : MonoBehaviour
{
    const bool ShowLaneTags = false;

    const string SceneName = "MainArena";

    const int Scale = 3;
    const int MaxChevrons = 40;
    const int MaxSparks = 48;
    const int RingFrames = 4;
    const float Spacing = 100f;
    const float MarchSpeed = 45f;
    const float GroundDrop = 1.81f;
    const float FadeTime = 0.15f;
    static readonly Color StepGrey = new Color(0.36f, 0.34f, 0.33f, 1f);
    static readonly Color StepDark = new Color(0.09f, 0.06f, 0.05f, 1f);
    static readonly Color SpotDark = new Color(0.10f, 0.08f, 0.07f, 1f);
    const int ShadowFrames = 8;
    static readonly Color DustColor = new Color(0.55f, 0.47f, 0.40f, 1f);
    static readonly Color PetalColor = new Color(1f, 0.76f, 0.82f, 1f);
    const int TagPicks = 4;

    public static bool Replaces { get; private set; }

    static bool hooked;
    static LaneGuide instance;

    class LaneVisual
    {
        public Vector2 enemyStart;
        public bool hasEnemyStart;
        public RectTransform tag;
        public Image tagPlate;
        public TMP_Text tagName;
        public TMP_Text tagCost;
        public int tagCostShown = -1;
        public Image warnRing;
        public TMP_Text warnMark;
        public float warnLeft;
        public float warnTotal;
        public Vector2[] world = new Vector2[0];
        public Vector2[] poly = new Vector2[0];
        public float[] cum = new float[0];
        public Image[] chevrons;
        public Image ring;
        public Image preview;
    }

    class Spark
    {
        public Image image;
        public Vector2 pos;
        public Vector2 vel;
        public float life;
        public float maxLife;
    }

    CardSystem cards;
    UnitSpawner spawner;
    Canvas canvas;
    RectTransform canvasRect;
    Camera cam;

    RectTransform guideRoot;
    RectTransform burstRoot;
    CanvasGroup group;
    LaneVisual[] lanes;

    Sprite chevronSprite;
    Sprite[] shadowSprites;
    Sprite[] ringSprites;

    Spark[] sparks;
    int nextSpark;
    Image pulseRing;
    float pulseT = 1f;
    Vector2 pulsePos;

    float fade;
    int lastHovered = -1;
    int picks;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOnPlay()
    {
        hooked = false;
        Replaces = false;
        instance = null;
    }

    public static void Telegraph(int lane, float seconds)
    {
        if (instance != null) instance.StartWarn(lane, seconds);
    }

    void StartWarn(int lane, float seconds)
    {
        if (lanes == null || lane < 0 || lane >= lanes.Length || seconds <= 0f) return;
        lanes[lane].warnTotal = seconds;
        lanes[lane].warnLeft = seconds;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (!hooked)
        {
            hooked = true;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }
        Create(SceneManager.GetActiveScene());
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        Create(scene);
    }

    static void Create(Scene scene)
    {
        if (scene.name != SceneName) return;
        if (FindAnyObjectByType<LaneGuide>() != null) return;
        new GameObject("LaneGuide").AddComponent<LaneGuide>();
    }

    void Start()
    {
        cards = FindAnyObjectByType<CardSystem>();
        spawner = FindAnyObjectByType<UnitSpawner>();
        canvas = UiKit.FindOverlayCanvas();
        if (cards == null || spawner == null || canvas == null)
        {
            Debug.LogWarning("LaneGuide: не знайдено CardSystem, UnitSpawner або головний Canvas, лишається жовта підсвітка зон");
            Destroy(gameObject);
            return;
        }

        canvasRect = (RectTransform)canvas.transform;
        cam = Camera.main;
        BuildSprites();

        burstRoot = UiKit.Rect("LaneGuideBurst_UI", canvas.transform);
        UiKit.Stretch(burstRoot);
        burstRoot.SetAsFirstSibling();

        guideRoot = UiKit.Rect("LaneGuide_UI", canvas.transform);
        UiKit.Stretch(guideRoot);
        guideRoot.SetAsFirstSibling();
        group = guideRoot.gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = false;
        group.interactable = false;

        GameManager game = FindAnyObjectByType<GameManager>();
        if (UiKit.Font == null && game != null) UiKit.Font = game.UiFont;

        int laneCount = spawner.LaneCount;
        lanes = new LaneVisual[laneCount];
        for (int i = 0; i < laneCount; i++) lanes[i] = BuildLane(i);

        sparks = new Spark[MaxSparks];
        for (int i = 0; i < MaxSparks; i++)
        {
            Spark spark = new Spark();
            spark.image = UiKit.Solid(burstRoot, "Spark", UiKit.Gold3);
            spark.image.rectTransform.sizeDelta = new Vector2(9f, 9f);
            spark.image.enabled = false;
            sparks[i] = spark;
        }
        pulseRing = UiKit.Picture(burstRoot, "Pulse", ringSprites[0], Scale);
        pulseRing.enabled = false;

        cards.UnitPlayed += OnUnitPlayed;
        Replaces = true;
        instance = this;
    }

    void OnDestroy()
    {
        Replaces = false;
        if (instance == this) instance = null;
        if (cards != null) cards.UnitPlayed -= OnUnitPlayed;
    }

    LaneVisual BuildLane(int index)
    {
        LaneVisual lane = new LaneVisual();
        lane.world = OnGround(spawner.GetLanePath(index, Team.Player));
        lane.poly = new Vector2[lane.world.Length];
        lane.cum = new float[lane.world.Length];

        lane.chevrons = new Image[MaxChevrons];
        for (int k = 0; k < MaxChevrons; k++)
        {
            Image chevron = UiKit.Picture(guideRoot, "Chevron", chevronSprite, Scale);
            chevron.enabled = false;
            lane.chevrons[k] = chevron;
        }

        lane.ring = UiKit.Picture(guideRoot, "SpawnRing", ringSprites[0], Scale);

        lane.preview = UiKit.Picture(guideRoot, "SpawnPreview", null, 1);
        lane.preview.preserveAspect = true;
        lane.preview.rectTransform.pivot = new Vector2(0.5f, 0.1f);
        lane.preview.rectTransform.sizeDelta = new Vector2(120f, 120f);
        lane.preview.enabled = false;

        Sprite plate = UiKit.Load("plate", 7);
        if (plate != null && ShowLaneTags)
        {
            Image frame = UiKit.Frame(guideRoot, "LaneTag", plate, 2, new Vector2(184f, 76f));
            lane.tagPlate = frame;
            lane.tag = frame.rectTransform;

            lane.tagName = UiKit.Label(lane.tag, "Name", spawner.GetLaneName(index), 30f, new Color32(0x3B, 0x2A, 0x1E, 0xFF),
                                       TextAlignmentOptions.Center, FontStyles.Bold);
            lane.tagName.rectTransform.sizeDelta = new Vector2(170f, 36f);
            lane.tagName.rectTransform.anchoredPosition = new Vector2(0f, 12f);

            lane.tagCost = UiKit.Label(lane.tag, "Cost", "", 24f, new Color32(0x5A, 0x40, 0x30, 0xFF), TextAlignmentOptions.Center, FontStyles.Normal);
            lane.tagCost.rectTransform.sizeDelta = new Vector2(170f, 30f);
            lane.tagCost.rectTransform.anchoredPosition = new Vector2(0f, -16f);

            lane.tag.gameObject.SetActive(false);
        }

        Vector2[] enemyPath = OnGround(spawner.GetLanePath(index, Team.Enemy));
        if (enemyPath.Length > 0)
        {
            lane.enemyStart = enemyPath[0];
            lane.hasEnemyStart = true;
        }
        lane.warnRing = UiKit.Picture(burstRoot, "WarnRing", ringSprites[0], Scale);
        lane.warnRing.enabled = false;
        lane.warnMark = UiKit.Label(burstRoot, "WarnMark", "!", 54f, UiKit.Rose2, TextAlignmentOptions.Center, FontStyles.Bold);
        lane.warnMark.rectTransform.sizeDelta = new Vector2(80f, 70f);
        lane.warnMark.gameObject.SetActive(false);
        return lane;
    }

    static Vector2[] OnGround(Vector2[] path)
    {
        Vector2[] result = new Vector2[path.Length];
        for (int i = 0; i < path.Length; i++) result[i] = path[i] + new Vector2(0f, -GroundDrop);
        return result;
    }

    void Update()
    {
        if (group == null) return;

        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
        UpdateBursts(dt);
        UpdateWarnings();

        bool want = cards != null && cards.ChoosingLane && Time.timeScale > 0f;
        fade = Mathf.MoveTowards(fade, want ? 1f : 0f, dt / FadeTime);
        group.alpha = fade;
        if (fade <= 0.001f)
        {
            lastHovered = -1;
            return;
        }

        if (cam == null) cam = Camera.main;
        if (cam == null) return;

        int hovered = want ? cards.HoveredLane : -1;
        if (want && hovered != lastHovered)
        {
            if (hovered >= 0) SoundFx.Play(SoundId.Click, 0.3f, 1.5f);
            lastHovered = hovered;
        }

        float now = Time.unscaledTime;
        Sprite portrait = cards.SelectedPortrait;
        for (int i = 0; i < lanes.Length; i++)
        {
            DrawLane(lanes[i], i == hovered, hovered >= 0, now, portrait);
        }
    }

    void DrawLane(LaneVisual lane, bool hovered, bool anyHovered, float now, Sprite portrait)
    {
        int count = lane.world.Length;
        if (count == 0) return;

        for (int i = 0; i < count; i++) lane.poly[i] = ToCanvas(lane.world[i]);
        float total = 0f;
        lane.cum[0] = 0f;
        for (int i = 1; i < count; i++)
        {
            total += Vector2.Distance(lane.poly[i - 1], lane.poly[i]);
            lane.cum[i] = total;
        }

        Color baseColor;
        float baseAlpha;
        if (hovered) { baseColor = UiKit.Gold3; baseAlpha = 1f; }
        else if (anyHovered) { baseColor = StepGrey; baseAlpha = 0.3f; }
        else { baseColor = StepGrey; baseAlpha = 0.85f; }

        int scale = Scale + 1;
        Vector2 chevronSize = chevronSprite.rect.size * scale;
        float offset = Spacing * 0.6f;
        float wavePos = Mathf.Repeat(now * 0.7f, 1.5f) - 0.15f;
        int used = (count >= 2 && total > 1f) ? Mathf.Min(MaxChevrons, Mathf.CeilToInt(total / Spacing) + 1) : 0;

        for (int k = 0; k < lane.chevrons.Length; k++)
        {
            Image image = lane.chevrons[k];
            float s = offset + k * Spacing;
            if (k >= used || s >= total - 30f)
            {
                if (image.enabled) image.enabled = false;
                continue;
            }

            Vector2 pos;
            Vector2 dir;
            Sample(lane.poly, lane.cum, count, s, out pos, out dir);

            float angle = Mathf.Round(Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg / 45f) * 45f;
            RectTransform rt = image.rectTransform;
            rt.sizeDelta = chevronSize;
            rt.anchoredPosition = Snap(pos);
            rt.localRotation = Quaternion.Euler(0f, 0f, angle);

            float along = s / Mathf.Max(1f, total);
            float band = Mathf.Clamp01(1f - Mathf.Abs(along - wavePos) * 6f);
            float trail = 1f - 0.4f * along;
            Color color;
            float alpha;
            if (hovered) { color = Color.Lerp(StepDark, Color.black, band); alpha = Mathf.Min(1f, (0.78f + 0.22f * band) * trail + 0.25f * band); }
            else if (anyHovered) { color = StepGrey; alpha = 0.3f; }
            else { color = StepGrey; alpha = 0.75f * (1f - 0.35f * along); }
            float edge = Mathf.Clamp01(s / 40f) * Mathf.Clamp01((total - s) / 90f);
            color.a = alpha * edge;
            image.color = color;
            image.enabled = true;
        }

        Vector2 start = Snap(lane.poly[0] + new Vector2(0f, -8f));
        Sprite ringSprite = shadowSprites[(int)(now * 6f) % ShadowFrames];
        lane.ring.sprite = ringSprite;
        RectTransform ringRt = lane.ring.rectTransform;
        ringRt.sizeDelta = ringSprite.rect.size * Scale;
        ringRt.anchoredPosition = start;
        Color ringColor = SpotDark;
        ringColor.a = hovered ? 0.6f : (anyHovered ? 0.15f : 0.35f);
        lane.ring.color = ringColor;

        if (lane.tag != null && picks >= TagPicks)
        {
            if (lane.tag.gameObject.activeSelf) lane.tag.gameObject.SetActive(false);
        }
        else if (lane.tag != null)
        {
            if (!lane.tag.gameObject.activeSelf) lane.tag.gameObject.SetActive(true);
            lane.tag.anchoredPosition = Snap(lane.poly[0] + new Vector2(0f, -70f));

            int cost = cards.SelectedCost;
            if (cost != lane.tagCostShown)
            {
                lane.tagCostShown = cost;
                lane.tagCost.text = UiKit.EnergyName + ": " + cost;
            }

            lane.tagPlate.color = new Color(1f, 1f, 1f, hovered ? 1f : baseAlpha);
            Color nameColor = hovered ? (Color)UiKit.Gold3 : (Color)UiKit.Lav1;
            nameColor.a = hovered ? 1f : baseAlpha;
            lane.tagName.color = nameColor;
            Color costColor = UiKit.Cream;
            costColor.a = hovered ? 1f : baseAlpha;
            lane.tagCost.color = costColor;
        }

        if (hovered && portrait != null)
        {
            if (lane.preview.sprite != portrait) lane.preview.sprite = portrait;
            float bob = Mathf.Round(Mathf.Sin(now * 3f) * 3f);
            lane.preview.rectTransform.anchoredPosition = start + new Vector2(0f, 10f + bob);
            lane.preview.color = new Color(1f, 1f, 1f, 0.65f);
            lane.preview.enabled = true;
        }
        else if (lane.preview.enabled)
        {
            lane.preview.enabled = false;
        }
    }

    void UpdateWarnings()
    {
        if (lanes == null) return;
        if (cam == null) cam = Camera.main;
        float now = Time.unscaledTime;

        for (int i = 0; i < lanes.Length; i++)
        {
            LaneVisual lane = lanes[i];
            if (lane.warnRing == null) continue;

            if (lane.warnLeft <= 0f || cam == null || !lane.hasEnemyStart)
            {
                if (lane.warnRing.enabled)
                {
                    lane.warnRing.enabled = false;
                    lane.warnMark.gameObject.SetActive(false);
                }
                continue;
            }

            lane.warnLeft -= Time.deltaTime;
            float k = 1f - Mathf.Clamp01(lane.warnLeft / lane.warnTotal);
            Vector2 pos = Snap(ToCanvas(lane.enemyStart) + new Vector2(0f, -8f));

            Sprite sprite = shadowSprites[(int)(now * (6f + 10f * k)) % ShadowFrames];
            lane.warnRing.sprite = sprite;
            RectTransform ringRt = lane.warnRing.rectTransform;
            ringRt.sizeDelta = sprite.rect.size * Scale;
            ringRt.anchoredPosition = pos;
            Color ringColor = SpotDark;
            ringColor.a = 0.3f + 0.4f * k;
            lane.warnRing.color = ringColor;
            lane.warnRing.enabled = true;

            lane.warnMark.gameObject.SetActive(false);
        }
    }

    static void Sample(Vector2[] poly, float[] cum, int count, float s, out Vector2 pos, out Vector2 dir)
    {
        int i = 1;
        while (i < count - 1 && cum[i] < s) i++;
        float length = Mathf.Max(0.001f, cum[i] - cum[i - 1]);
        float t = Mathf.Clamp01((s - cum[i - 1]) / length);
        pos = Vector2.Lerp(poly[i - 1], poly[i], t);
        dir = (poly[i] - poly[i - 1]) / length;
    }

    Vector2 ToCanvas(Vector2 world)
    {
        Vector3 screen = cam.WorldToScreenPoint(new Vector3(world.x, world.y, 0f));
        Vector2 size = canvasRect.rect.size;
        return new Vector2((screen.x / Screen.width - 0.5f) * size.x, (screen.y / Screen.height - 0.5f) * size.y);
    }

    static Vector2 Snap(Vector2 p)
    {
        return new Vector2(Mathf.Round(p.x / Scale) * Scale, Mathf.Round(p.y / Scale) * Scale);
    }

    void OnUnitPlayed(int laneIndex)
    {
        picks++;
        if (lanes == null || laneIndex < 0 || laneIndex >= lanes.Length) return;
        LaneVisual lane = lanes[laneIndex];
        if (lane.world.Length == 0) return;
        if (cam == null) cam = Camera.main;
        if (cam == null) return;

        Vector2 point = Snap(ToCanvas(lane.world[0]) + new Vector2(0f, -8f));
        pulsePos = point;
        pulseT = 0f;
        pulseRing.enabled = true;

        for (int i = 0; i < 14; i++)
        {
            Spark spark = sparks[nextSpark];
            nextSpark = (nextSpark + 1) % sparks.Length;

            float angle = Random.Range(0f, Mathf.PI * 2f);
            float speed = Random.Range(90f, 220f);
            spark.pos = point + new Vector2(0f, 10f);
            spark.vel = new Vector2(Mathf.Cos(angle) * speed, Mathf.Abs(Mathf.Sin(angle)) * speed * 0.5f + 60f);
            spark.maxLife = Random.Range(0.4f, 0.7f);
            spark.life = spark.maxLife;
            spark.image.color = Random.value < 0.6f ? DustColor : PetalColor;
            spark.image.enabled = true;
        }
    }

    void UpdateBursts(float dt)
    {
        if (sparks == null) return;

        for (int i = 0; i < sparks.Length; i++)
        {
            Spark spark = sparks[i];
            if (spark.life <= 0f) continue;

            spark.life -= dt;
            if (spark.life <= 0f)
            {
                spark.image.enabled = false;
                continue;
            }

            spark.vel.y -= 380f * dt;
            spark.pos += spark.vel * dt;

            float k = spark.life / spark.maxLife;
            float size = k > 0.3f ? 9f : 6f;
            RectTransform rt = spark.image.rectTransform;
            rt.sizeDelta = new Vector2(size, size);
            rt.anchoredPosition = Snap(spark.pos);

            Color color = spark.image.color;
            color.a = Mathf.Clamp01(k * 2f);
            spark.image.color = color;
        }

        if (pulseT < 1f)
        {
            pulseT += dt / 0.45f;
            if (pulseT >= 1f)
            {
                pulseRing.enabled = false;
            }
            else
            {
                int multiplier = Scale + Mathf.FloorToInt(pulseT * 4f);
                Sprite spin = shadowSprites[(int)(Time.unscaledTime * 14f) % ShadowFrames];
                pulseRing.sprite = spin;
                RectTransform rt = pulseRing.rectTransform;
                rt.sizeDelta = spin.rect.size * multiplier;
                rt.anchoredPosition = pulsePos;
                Color color = SpotDark;
                color.a = 0.65f * (1f - pulseT);
                pulseRing.color = color;
            }
        }
    }

    void BuildSprites()
    {
        string[] rows =
        {
            ".........#.........",
            ".#..####...........",
            "###.######.........",
            ".##.####.##........",
            ".........#.........",
            ".................#.",
            ".........##.####.##",
            "........###.######.",
            ".........#..####...",
            ".................#.",
        };
        int w = rows[0].Length;
        int h = rows.Length;
        bool[,] fill = new bool[w, h];
        for (int r = 0; r < h; r++)
        {
            for (int x = 0; x < w; x++) fill[x, h - 1 - r] = rows[r][x] == '#';
        }
        chevronSprite = MakeSprite(fill, w, h, "lane_steps", new Color32(0, 0, 0, 0));

        shadowSprites = new Sprite[ShadowFrames];
        for (int f = 0; f < ShadowFrames; f++) shadowSprites[f] = MakeSpinShadow(f);

        ringSprites = new Sprite[RingFrames];
        for (int f = 0; f < RingFrames; f++) ringSprites[f] = MakeRing(f);
    }

    static Sprite MakeRing(int frame)
    {
        const int w = 31;
        const int h = 17;
        bool[,] fill = new bool[w, h];
        float cx = (w - 1) * 0.5f;
        float cy = (h - 1) * 0.5f;
        float phase = frame * (Mathf.PI * 2f / 6f) / RingFrames;

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                float dx = (x - cx) / 15f;
                float dy = (y - cy) / 8f;
                float v = dx * dx + dy * dy;
                if (v <= 1f && v >= 0.66f)
                {
                    float angle = Mathf.Atan2(dy, dx) + Mathf.PI + phase;
                    int segment = Mathf.FloorToInt(angle / (Mathf.PI * 2f / 12f));
                    if ((segment & 1) == 0) fill[x, y] = true;
                }
                if (Mathf.Abs(x - cx) / 3f + Mathf.Abs(y - cy) / 2f <= 1f) fill[x, y] = true;
            }
        }
        return MakeSprite(fill, w, h, "lane_ring" + frame);
    }

    static Sprite MakeSpinShadow(int frame)
    {
        const int w = 31;
        const int h = 17;
        bool[,] fill = new bool[w, h];
        float cx = (w - 1) * 0.5f;
        float cy = (h - 1) * 0.5f;
        float turn = frame * Mathf.PI * 2f / ShadowFrames;
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                float dx = (x - cx) / 15f;
                float dy = (y - cy) / 8f;
                float v = dx * dx + dy * dy;
                if (v > 1f) continue;
                float angle = Mathf.Repeat(Mathf.Atan2(dy, dx) - turn, Mathf.PI);
                bool cut = v > 0.42f && v < 0.68f && angle < Mathf.PI * 0.45f;
                if (!cut) fill[x, y] = true;
            }
        }
        return MakeSprite(fill, w, h, "lane_spin" + frame, new Color32(0, 0, 0, 0));
    }

    public static Sprite SpriteFromRows(string[] rows, string name)
    {
        int w = rows[0].Length;
        int h = rows.Length;
        bool[,] fill = new bool[w, h];
        for (int r = 0; r < h; r++)
        {
            for (int x = 0; x < w; x++) fill[x, h - 1 - r] = rows[r][x] == '#';
        }
        return MakeSprite(fill, w, h, name);
    }

    static bool IsSet(bool[,] fill, int w, int h, int x, int y)
    {
        return x >= 0 && y >= 0 && x < w && y < h && fill[x, y];
    }

    static Sprite MakeSprite(bool[,] fill, int w, int h, string name)
    {
        return MakeSprite(fill, w, h, name, UiKit.DarkOutline);
    }

    static Sprite MakeSprite(bool[,] fill, int w, int h, string name, Color32 outline)
    {
        const int pad = 1;
        int tw = w + pad * 2;
        int th = h + pad * 2;

        Texture2D tex = new Texture2D(tw, th, TextureFormat.RGBA32, false);
        tex.name = name;
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;

        Color32 clear = new Color32(0, 0, 0, 0);
        Color32 white = new Color32(255, 255, 255, 255);
        Color32[] pixels = new Color32[tw * th];

        for (int y = 0; y < th; y++)
        {
            for (int x = 0; x < tw; x++)
            {
                int fx = x - pad;
                int fy = y - pad;
                if (IsSet(fill, w, h, fx, fy))
                {
                    pixels[y * tw + x] = white;
                    continue;
                }

                bool near = false;
                for (int dy = -1; dy <= 1 && !near; dy++)
                {
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        if (IsSet(fill, w, h, fx + dx, fy + dy)) { near = true; break; }
                    }
                }
                pixels[y * tw + x] = near ? outline : clear;
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply(false);

        Sprite sprite = Sprite.Create(tex, new Rect(0f, 0f, tw, th), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
        sprite.name = name;
        return sprite;
    }
}
