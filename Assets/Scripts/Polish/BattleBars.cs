using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class BattleBars : MonoBehaviour
{
    static readonly bool UnitBarsOnlyWhenHurt = true;
    static readonly bool TowerNumbers = true;
    static readonly bool DamageNumbers = true;
    static readonly bool HealNumbers = true;

    const string SceneName = "MainArena";
    const int Scale = 2;
    const int MaxFloaters = 60;
    const float ScanInterval = 0.1f;
    const float MergeWindow = 0.18f;
    const float FloatLife = 0.9f;
    const float FloatRise = 70f;

    sealed class BarSpec
    {
        public readonly string sprite;
        public readonly int w, h, innerX, innerY, innerW, innerH;
        public readonly int centerShift;
        public readonly float numberSize;

        public BarSpec(string sprite, int w, int h, int innerX, int innerY, int innerW, int innerH,
                       int centerShift, float numberSize)
        {
            this.sprite = sprite;
            this.w = w; this.h = h;
            this.innerX = innerX; this.innerY = innerY;
            this.innerW = innerW; this.innerH = innerH;
            this.centerShift = centerShift;
            this.numberSize = numberSize;
        }
    }

    static readonly BarSpec UnitSpec = new BarSpec("hp_unit", 32, 8, 7, 1, 21, 6, -2, 0f);
    static readonly BarSpec TowerSpec = new BarSpec("hp_tower", 50, 10, 7, 1, 38, 8, -1, 15f);
    static readonly BarSpec MainSpec = new BarSpec("hp_main", 82, 12, 9, 1, 67, 10, -2, 18f);

    static readonly Color32 AllyBase = new Color32(0xE8, 0x6A, 0x9A, 0xFF);
    static readonly Color32 AllyLight = new Color32(0xF7, 0xA8, 0xC6, 0xFF);
    static readonly Color32 AllyDark = new Color32(0xA8, 0x40, 0x6A, 0xFF);
    static readonly Color32 EnemyBase = new Color32(0x8E, 0x56, 0x70, 0xFF);
    static readonly Color32 EnemyLight = new Color32(0xAE, 0x70, 0x88, 0xFF);
    static readonly Color32 EnemyDark = new Color32(0x5A, 0x36, 0x4E, 0xFF);

    sealed class Bar
    {
        public BattleBars host;
        public Component owner;
        public Health health;
        public Transform anchor;
        public SpriteRenderer body;
        public float offsetX;
        public BarSpec spec;
        public bool ally;
        public bool isUnit;

        public RectTransform root;
        public RectTransform fillRt;
        public RectTransform trailRt;
        public Image fill;
        public TMP_Text number;
        public Color32 baseColor;

        public float trail = 1f;
        public float trailHold;
        public float flash;
        public bool wasFlashing;
        public int shownNumber = -1;
        public bool visible = true;
        public Floater last;

        public void OnDamaged(float amount)
        {
            flash = 1f;
            trailHold = 0.35f;
            if (host != null) host.SpawnNumber(this, amount, false);
        }

        public void OnHealed(float amount)
        {
            if (host != null) host.SpawnNumber(this, amount, true);
        }

        public void Unhook()
        {
            if (health == null) return;
            health.Damaged -= OnDamaged;
            health.Healed -= OnHealed;
        }
    }

    sealed class Floater
    {
        public RectTransform rt;
        public TMP_Text text;
        public Bar bar;
        public bool active;
        public bool heal;
        public float age;
        public float x, y;
        public float amount;
    }

    static bool hooked;

    public static bool ReplacesOldBars { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        hooked = false;
        ReplacesOldBars = false;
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
        if (FindAnyObjectByType<BattleBars>() != null) return;
        new GameObject("BattleBars").AddComponent<BattleBars>();
    }

    readonly List<Bar> bars = new List<Bar>();
    readonly HashSet<Component> known = new HashSet<Component>();
    readonly List<Floater> floaters = new List<Floater>();

    Camera cam;
    RectTransform barsRoot;
    RectTransform numbersRoot;
    float scanTimer;

    Sprite unitFrame, towerFrame, mainFrame;

    void Start()
    {
        unitFrame = UiKit.Load(UnitSpec.sprite);
        towerFrame = UiKit.Load(TowerSpec.sprite);
        mainFrame = UiKit.Load(MainSpec.sprite);
        if (unitFrame == null || towerFrame == null || mainFrame == null)
        {
            Debug.LogWarning("BattleBars: немає UI/hp_unit.png, hp_tower.png або hp_main.png. Лишаються старі шкали HP.");
            enabled = false;
            return;
        }

        Canvas canvas = UiKit.FindOverlayCanvas();
        if (canvas == null)
        {
            Debug.LogWarning("BattleBars: не знайдено головний Canvas (Screen Space - Overlay).");
            enabled = false;
            return;
        }

        if (UiKit.Font == null)
        {
            GameManager game = FindAnyObjectByType<GameManager>();
            if (game != null) UiKit.Font = game.UiFont;
        }

        barsRoot = UiKit.Rect("BattleBars_UI", canvas.transform);
        UiKit.Stretch(barsRoot);
        barsRoot.SetAsFirstSibling();

        numbersRoot = UiKit.Rect("DamageNumbers", barsRoot);
        UiKit.Stretch(numbersRoot);

        ReplacesOldBars = true;
        HealthBar[] olds = FindObjectsByType<HealthBar>();
        for (int i = 0; i < olds.Length; i++)
        {
            Canvas oldCanvas = olds[i].GetComponentInParent<Canvas>();
            if (oldCanvas != null) oldCanvas.enabled = false;
        }
    }

    void OnDestroy()
    {
        for (int i = 0; i < bars.Count; i++) bars[i].Unhook();
        ReplacesOldBars = false;
    }

    void LateUpdate()
    {
        if (barsRoot == null) return;

        if (cam == null) cam = Camera.main != null ? Camera.main : FindAnyObjectByType<Camera>();
        if (cam == null) return;

        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);

        scanTimer -= dt;
        if (scanTimer <= 0f)
        {
            scanTimer = ScanInterval;
            ScanForNew();
        }

        Vector2 canvasSize = barsRoot.rect.size;
        float kx = canvasSize.x / Mathf.Max(1, Screen.width);
        float ky = canvasSize.y / Mathf.Max(1, Screen.height);

        for (int i = bars.Count - 1; i >= 0; i--)
        {
            Bar b = bars[i];
            if (b.owner == null || b.health == null)
            {
                RemoveBar(i);
                continue;
            }
            UpdateBar(b, dt, kx, ky, canvasSize.y);
        }

        UpdateFloaters(dt);
    }

    void ScanForNew()
    {
        IReadOnlyList<ITargetable> all = UnitRegistry.All;
        for (int i = 0; i < all.Count; i++)
        {
            Component c = all[i] as Component;
            if (c == null || known.Contains(c)) continue;

            Unit unit = c as Unit;
            if (unit != null)
            {
                known.Add(c);
                AddBar(c, unit.Health, unit.Team == Team.Player, UnitSpec, unitFrame, true);
                continue;
            }

            Tower tower = c as Tower;
            if (tower != null)
            {
                known.Add(c);
                if (tower.IsMainBuilding) AddBar(c, tower.Health, tower.Team == Team.Player, MainSpec, mainFrame, false);
                else AddBar(c, tower.Health, tower.Team == Team.Player, TowerSpec, towerFrame, false);
            }
        }
    }

    void AddBar(Component owner, Health health, bool ally, BarSpec spec, Sprite frameSprite, bool isUnit)
    {
        if (health == null) return;

        if (!ally)
        {
            Sprite enemyFrame = UiKit.Load(spec.sprite + "_enemy");
            if (enemyFrame != null) frameSprite = enemyFrame;
        }

        Bar b = new Bar();
        b.host = this;
        b.owner = owner;
        b.health = health;
        b.spec = spec;
        b.ally = ally;
        b.isUnit = isUnit;
        b.baseColor = ally ? AllyBase : EnemyBase;
        b.body = owner.GetComponentInChildren<SpriteRenderer>();
        if (!isUnit) b.offsetX = ReadBarOffset(owner);

        HealthBar old = owner.GetComponentInChildren<HealthBar>(true);
        if (old != null)
        {
            b.anchor = old.transform;
            Canvas oldCanvas = old.GetComponentInParent<Canvas>();
            if (oldCanvas != null) oldCanvas.enabled = false;
        }

        b.root = UiKit.Rect("Bar", barsRoot);
        b.root.anchorMin = b.root.anchorMax = Vector2.zero;
        b.root.pivot = new Vector2(0.5f, 0.5f);
        b.root.sizeDelta = new Vector2(spec.w * Scale, spec.h * Scale);
        b.root.SetSiblingIndex(0);

        UiKit.Picture(b.root, "Frame", frameSprite, Scale);

        Image trailImage = UiKit.Solid(b.root, "Trail", UiKit.Cream);
        b.trailRt = trailImage.rectTransform;
        PlaceInner(b.trailRt, spec);

        b.fill = UiKit.Solid(b.root, "Fill", b.baseColor);
        b.fillRt = b.fill.rectTransform;
        PlaceInner(b.fillRt, spec);

        int lightRows = spec.innerH >= 9 ? 2 : 1;
        Image light = UiKit.Solid(b.fillRt, "Light", ally ? AllyLight : EnemyLight);
        Band(light.rectTransform, true, lightRows * Scale);
        Image dark = UiKit.Solid(b.fillRt, "Dark", ally ? AllyDark : EnemyDark);
        Band(dark.rectTransform, false, Scale);

        if (spec.numberSize > 0f && TowerNumbers)
        {
            TMP_Text t = UiKit.Label(b.root, "Hp", "", spec.numberSize, UiKit.Cream,
                                     TextAlignmentOptions.Center, FontStyles.Bold);
            t.outlineWidth = 0.3f;
            t.outlineColor = UiKit.DarkOutline;
            RectTransform tr = t.rectTransform;
            tr.anchorMin = tr.anchorMax = Vector2.zero;
            tr.pivot = new Vector2(0.5f, 0.5f);
            tr.sizeDelta = new Vector2(spec.innerW * Scale, spec.innerH * Scale + 10f);
            tr.anchoredPosition = new Vector2((spec.innerX + spec.innerW * 0.5f) * Scale,
                                              (spec.innerY + spec.innerH * 0.5f) * Scale);
            b.number = t;
        }

        health.Damaged += b.OnDamaged;
        health.Healed += b.OnHealed;

        b.visible = false;
        b.root.gameObject.SetActive(false);
        bars.Add(b);
    }

    static void PlaceInner(RectTransform rt, BarSpec spec)
    {
        rt.anchorMin = rt.anchorMax = Vector2.zero;
        rt.pivot = Vector2.zero;
        rt.anchoredPosition = new Vector2(spec.innerX * Scale, spec.innerY * Scale);
        rt.sizeDelta = new Vector2(spec.innerW * Scale, spec.innerH * Scale);
    }

    static void Band(RectTransform rt, bool top, float height)
    {
        float y = top ? 1f : 0f;
        rt.anchorMin = new Vector2(0f, y);
        rt.anchorMax = new Vector2(1f, y);
        rt.pivot = new Vector2(0.5f, y);
        rt.sizeDelta = new Vector2(0f, height);
        rt.anchoredPosition = Vector2.zero;
    }

    void RemoveBar(int index)
    {
        Bar b = bars[index];
        b.Unhook();
        if (b.owner != null) known.Remove(b.owner);
        else known.RemoveWhere(IsDestroyed);
        b.last = null;
        if (b.root != null) Destroy(b.root.gameObject);
        bars.RemoveAt(index);
    }

    static bool IsDestroyed(Component c)
    {
        return c == null;
    }

    void UpdateBar(Bar b, float dt, float kx, float ky, float canvasHeight)
    {
        Health health = b.health;
        float max = Mathf.Max(0.01f, health.MaxHp);
        float frac = Mathf.Clamp01(health.CurrentHp / max);

        bool show = !health.IsDead;
        if (show && b.isUnit && UnitBarsOnlyWhenHurt && frac >= 0.999f) show = false;

        if (show != b.visible)
        {
            b.visible = show;
            b.root.gameObject.SetActive(show);
        }
        if (!show) return;

        Vector2 cp = CanvasPoint(b, kx, ky);
        float x = Mathf.Round((cp.x + b.spec.centerShift * Scale) / Scale) * Scale;
        float y = Mathf.Round(cp.y / Scale) * Scale;
        float limit = canvasHeight - b.spec.h * Scale * 0.5f - 4f;
        if (y > limit) y = limit;
        b.root.anchoredPosition = new Vector2(x, y);

        int fillPx = Mathf.RoundToInt(frac * b.spec.innerW);
        if (frac > 0f && fillPx < 1) fillPx = 1;
        b.fillRt.sizeDelta = new Vector2(fillPx * Scale, b.spec.innerH * Scale);

        if (b.trail < frac)
        {
            b.trail = frac;
        }
        else if (b.trailHold > 0f)
        {
            b.trailHold -= dt;
        }
        else
        {
            b.trail = Mathf.MoveTowards(b.trail, frac, dt * 1.1f);
        }
        int trailPx = Mathf.Clamp(Mathf.CeilToInt(b.trail * b.spec.innerW), fillPx, b.spec.innerW);
        b.trailRt.sizeDelta = new Vector2(trailPx * Scale, b.spec.innerH * Scale);

        if (b.flash > 0f || b.wasFlashing)
        {
            b.flash = Mathf.MoveTowards(b.flash, 0f, dt * 6f);
            b.wasFlashing = b.flash > 0f;
            b.fill.color = Color.Lerp((Color)b.baseColor, Color.white, b.flash * 0.85f);
        }

        if (b.number != null)
        {
            int whole = Mathf.CeilToInt(health.CurrentHp);
            if (whole != b.shownNumber)
            {
                b.shownNumber = whole;
                b.number.text = whole.ToString();
            }
        }
    }

    static float ReadBarOffset(Component owner)
    {
        string folder = ArtStyle.Folder(owner.gameObject.name);
        string path = System.IO.Path.Combine(Application.streamingAssetsPath, folder, "info.txt");
        if (!System.IO.File.Exists(path)) return 0f;
        float barx = 0f, ppu = 0f;
        foreach (string line in System.IO.File.ReadAllLines(path))
        {
            string[] kv = line.Split('=');
            if (kv.Length != 2) continue;
            float v;
            if (!float.TryParse(kv[1].Trim(), System.Globalization.NumberStyles.Float,
                                System.Globalization.CultureInfo.InvariantCulture, out v)) continue;
            string key = kv[0].Trim();
            if (key == "barx") barx = v;
            else if (key == "ppu") ppu = v;
        }
        if (barx == 0f || ppu <= 0f) return 0f;
        return barx / ppu * owner.transform.lossyScale.x;
    }

    Vector2 CanvasPoint(Bar b, float kx, float ky)
    {
        Vector3 p = b.owner.transform.position;
        float worldY;
        if (b.anchor != null) worldY = b.anchor.position.y;
        else if (b.body != null) worldY = b.body.bounds.max.y + 0.25f;
        else worldY = p.y + 1.2f;

        Vector3 sp = cam.WorldToScreenPoint(new Vector3(p.x + b.offsetX, worldY, p.z));
        return new Vector2(sp.x * kx, sp.y * ky);
    }

    void SpawnNumber(Bar b, float amount, bool heal)
    {
        if (amount <= 0.01f || cam == null || numbersRoot == null) return;
        if (heal ? !HealNumbers : !DamageNumbers) return;

        Floater f = b.last;
        if (f != null && f.active && f.bar == b && f.heal == heal && f.age < MergeWindow)
        {
            f.amount += amount;
            f.age = Mathf.Min(f.age, 0.05f);
            StyleFloater(f, b.ally);
            return;
        }

        Vector2 canvasSize = barsRoot.rect.size;
        Vector2 cp = CanvasPoint(b, canvasSize.x / Mathf.Max(1, Screen.width), canvasSize.y / Mathf.Max(1, Screen.height));

        f = GetFloater();
        f.active = true;
        f.bar = b;
        f.heal = heal;
        f.age = 0f;
        f.amount = amount;
        f.x = cp.x + Random.Range(-16f, 16f);
        f.y = cp.y + b.spec.h * Scale * 0.5f + 8f;
        f.rt.gameObject.SetActive(true);
        StyleFloater(f, b.ally);
        PoseFloater(f, 0f);
        b.last = f;
    }

    static readonly Color32 DmgPink = new Color32(0xE8, 0x6A, 0x9A, 0xFF), DmgPinkLine = new Color32(0x6E, 0x22, 0x46, 0xFF);
    static readonly Color32 DmgLilac = new Color32(0xAE, 0x70, 0x88, 0xFF), DmgLilacLine = new Color32(0x3E, 0x22, 0x36, 0xFF);
    static readonly Color32 DmgMoss = new Color32(0x9C, 0xD0, 0x6A, 0xFF), DmgMossLine = new Color32(0x24, 0x4A, 0x22, 0xFF);
    static readonly Color32 DmgHoney = new Color32(0xFF, 0xD2, 0x5A, 0xFF), DmgHoneyLine = new Color32(0x6A, 0x3C, 0x12, 0xFF);
    const float BigHit = 100f;

    static void StyleFloater(Floater f, bool targetIsAlly)
    {
        int shown = Mathf.Max(1, Mathf.RoundToInt(f.amount));
        f.text.text = f.heal ? "+" + shown : shown.ToString();
        bool big = !f.heal && f.amount >= BigHit;
        f.text.fontSize = big ? 40f : 30f;
        Color32 fill = f.heal ? DmgMoss : big ? DmgHoney : targetIsAlly ? DmgLilac : DmgPink;
        Color32 line = f.heal ? DmgMossLine : big ? DmgHoneyLine : targetIsAlly ? DmgLilacLine : DmgPinkLine;
        f.text.color = fill;
        f.text.outlineColor = line;
    }

    Floater GetFloater()
    {
        for (int i = 0; i < floaters.Count; i++)
        {
            if (!floaters[i].active) return floaters[i];
        }

        if (floaters.Count < MaxFloaters)
        {
            Floater created = new Floater();
            created.text = UiKit.Label(numbersRoot, "Num", "", 28f, UiKit.Gold3,
                                       TextAlignmentOptions.Center, FontStyles.Bold);
            created.text.outlineWidth = 0.2f;
            created.rt = created.text.rectTransform;
            created.rt.anchorMin = created.rt.anchorMax = Vector2.zero;
            created.rt.pivot = new Vector2(0.5f, 0.5f);
            created.rt.sizeDelta = new Vector2(240f, 80f);
            floaters.Add(created);
            return created;
        }

        Floater oldest = floaters[0];
        for (int i = 1; i < floaters.Count; i++)
        {
            if (floaters[i].age > oldest.age) oldest = floaters[i];
        }
        return oldest;
    }

    void UpdateFloaters(float dt)
    {
        for (int i = 0; i < floaters.Count; i++)
        {
            Floater f = floaters[i];
            if (!f.active) continue;

            f.age += dt;
            if (f.age >= FloatLife)
            {
                f.active = false;
                f.rt.gameObject.SetActive(false);
                continue;
            }
            PoseFloater(f, f.age);
        }
    }

    static void PoseFloater(Floater f, float age)
    {
        float t = age / FloatLife;

        float rise = 1f - (1f - t) * (1f - t) * (1f - t);
        f.rt.anchoredPosition = new Vector2(f.x, f.y + rise * FloatRise);

        float pop = Mathf.Clamp01(age / 0.14f);
        float scale = Mathf.Lerp(1.3f, 1f, 1f - (1f - pop) * (1f - pop));
        f.rt.localScale = new Vector3(scale, scale, 1f);

        if (t > 0.65f) f.text.alpha = Mathf.Clamp01(1f - (t - 0.65f) / 0.35f);
    }
}
