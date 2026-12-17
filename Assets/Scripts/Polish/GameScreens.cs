using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class GameScreens : MonoBehaviour
{
    const string SceneName = "MainArena";

    public static bool SkipStartOnce;

    public static event System.Action MatchStarted;

    static bool hooked;

    enum Flow { Fall, Rise, Twinkle }

    class Mote
    {
        public RectTransform rt;
        public Image image;
        public Flow flow;
        public float x, y, speed, sway, swayRate, phase;
        public Color baseColor;
    }

    GameManager game;
    UnitSpawner spawner;
    EnergySystem energy;
    Canvas canvas;
    RectTransform root;

    Tower[] towers = new Tower[0];
    int playerTowerCount;
    int enemyTowerCount;

    RectTransform startRoot;
    CanvasGroup startGroup;
    RectTransform logoRt;
    RectTransform playRt;
    float logoBaseY;
    float playBaseY;
    bool starting;

    RectTransform endRoot;
    RectTransform rays;
    bool leaving;

    RectTransform muteRt;
    Image muteIcon;

    readonly List<Mote> motes = new List<Mote>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOnPlay()
    {
        hooked = false;
        SkipStartOnce = false;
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
        if (FindAnyObjectByType<GameScreens>() != null) return;

        if (!UiKit.HasAssets())
        {
            Debug.LogWarning("GameScreens: у Assets/StreamingAssets/UI не вистачає картинок, лишається старий екран результату.");
            return;
        }
        new GameObject("GameScreens").AddComponent<GameScreens>();
    }

    void Start()
    {
        game = FindAnyObjectByType<GameManager>();
        canvas = UiKit.FindOverlayCanvas();
        if (game == null || canvas == null)
        {
            Debug.LogError("GameScreens: не знайдено GameManager або головний Canvas (Screen Space - Overlay)");
            Destroy(gameObject);
            return;
        }

        spawner = FindAnyObjectByType<UnitSpawner>();
        energy = FindAnyObjectByType<EnergySystem>();
        towers = FindObjectsByType<Tower>();
        for (int i = 0; i < towers.Length; i++)
        {
            if (towers[i].Team == Team.Player) playerTowerCount++;
            else enemyTowerCount++;
        }

        UiKit.Font = game.UiFont;

        root = UiKit.Rect("GameScreens_UI", canvas.transform);
        UiKit.Stretch(root);
        root.SetAsLastSibling();

        game.Ended += OnEnded;
        BuildMuteButton();

        if (SkipStartOnce)
        {
            SkipStartOnce = false;
            SoundFx.PlayMusic("music_battle");
        }
        else
        {
            ShowStart();
            SoundFx.PlayMusic("music_menu");
        }
        RaiseMute();
    }

    void OnDestroy()
    {
        if (game != null) game.Ended -= OnEnded;
    }

    void Update()
    {
        if (root == null) return;

        float dt = Time.unscaledDeltaTime;
        float now = Time.unscaledTime;
        float w = root.rect.width;
        float h = root.rect.height;

        for (int i = 0; i < motes.Count; i++)
        {
            Mote m = motes[i];
            if (m.rt == null) continue;

            if (m.flow == Flow.Fall)
            {
                m.y -= m.speed * dt;
                if (m.y < -h * 0.5f - 24f)
                {
                    m.y = h * 0.5f + 24f;
                    m.x = Random.Range(-w * 0.5f, w * 0.5f);
                }
            }
            else if (m.flow == Flow.Rise)
            {
                m.y += m.speed * dt;
                if (m.y > h * 0.5f + 24f)
                {
                    m.y = -h * 0.5f - 24f;
                    m.x = Random.Range(-w * 0.5f, w * 0.5f);
                }
            }

            if (m.flow != Flow.Twinkle)
            {
                float px = m.x + Mathf.Sin(now * m.swayRate + m.phase) * m.sway;
                m.rt.anchoredPosition = new Vector2(Mathf.Round(px), Mathf.Round(m.y));
            }

            if (m.flow != Flow.Fall)
            {
                Color c = m.baseColor;
                c.a = m.baseColor.a * (0.3f + 0.7f * (0.5f + 0.5f * Mathf.Sin(now * m.swayRate * 2f + m.phase)));
                m.image.color = c;
            }
        }

        if (rays != null) rays.localRotation = Quaternion.Euler(0f, 0f, -now * 6f);

        if (logoRt != null) logoRt.anchoredPosition = new Vector2(0f, logoBaseY + Mathf.Round(Mathf.Sin(now * 1.6f) * 5f));
        if (playRt != null && !starting) playRt.anchoredPosition = new Vector2(0f, playBaseY + Mathf.Round(Mathf.Sin(now * 2.4f) * 3f));
    }

    void ShowStart()
    {
        Time.timeScale = 0f;

        startRoot = UiKit.Rect("StartScreen", root);
        UiKit.Stretch(startRoot);
        startGroup = startRoot.gameObject.AddComponent<CanvasGroup>();

        if (TitleScreen.TryBuild(startRoot, OnPlay)) return;

        Image sky = UiKit.Solid(startRoot, "Sky", Color.white);
        sky.sprite = UiKit.Gradient(24, UiKit.Night0, UiKit.Night2, UiKit.Plum2, UiKit.Plum3, UiKit.Lav0, UiKit.Rose2);
        UiKit.Stretch(sky.rectTransform);
        sky.raycastTarget = true;

        for (int i = 0; i < 46; i++)
        {
            float size = i % 7 == 0 ? 8f : 4f;
            Color32 tint = i % 3 == 0 ? UiKit.Gold3 : UiKit.Lav2;
            AddStar(startRoot, Random.value, Random.Range(0.4f, 0.99f), size, tint);
        }

        Image moon = UiKit.Picture(startRoot, "Moon", UiKit.Disc(24, UiKit.Cream, UiKit.Lav1), 6);
        moon.rectTransform.anchorMin = moon.rectTransform.anchorMax = new Vector2(0.86f, 0.8f);
        moon.rectTransform.anchoredPosition = Vector2.zero;

        RectTransform ground = UiKit.Rect("Ground", startRoot);
        Band(ground, 0f, 64f, UiKit.Mint0);
        Band(ground, 64f, 134f, UiKit.Mint1);
        Band(ground, 134f, 142f, UiKit.Mint2);
        ground.anchorMin = new Vector2(0f, 0f);
        ground.anchorMax = new Vector2(1f, 0f);
        ground.pivot = new Vector2(0.5f, 0f);
        ground.sizeDelta = new Vector2(0f, 142f);
        ground.anchoredPosition = Vector2.zero;

        Image ruinLeft = UiKit.Picture(startRoot, "RuinBloomHouse", UiKit.Load("ruin_bloomhouse"), 3);
        UiKit.Place(ruinLeft.rectTransform, new Vector2(0.5f, 0f), ruinLeft.rectTransform.sizeDelta, new Vector2(-560f, 96f));
        Image ruinRight = UiKit.Picture(startRoot, "RuinGloomHouse", UiKit.Load("ruin_gloomhouse"), 3);
        UiKit.Place(ruinRight.rectTransform, new Vector2(0.5f, 0f), ruinRight.rectTransform.sizeDelta, new Vector2(560f, 96f));

        Color32[] glow = { UiKit.Gold3, UiKit.Lav2, UiKit.Mint2 };
        AddMotes(startRoot, 24, Flow.Rise, glow, 6f, 10f, 18f, 40f, 30f, 0.9f);

        Image logo = UiKit.Picture(startRoot, "Logo", UiKit.Load("logo"), 3);
        logoRt = logo.rectTransform;
        logoBaseY = 190f;
        logoRt.anchoredPosition = new Vector2(0f, logoBaseY);

        Button play = UiKit.PictureButton(startRoot, "PlayButton", UiKit.Load("btn_play"), 3, OnPlay);
        playRt = (RectTransform)play.transform;
        playBaseY = -40f;
        playRt.anchoredPosition = new Vector2(0f, playBaseY);

        TMP_Text tagline = UiKit.Label(startRoot, "Tagline", "Protect Bloom House from the Gloom", 38f, UiKit.Cream,
                                       TextAlignmentOptions.Center, FontStyles.Bold);
        tagline.rectTransform.sizeDelta = new Vector2(1300f, 60f);
        tagline.rectTransform.anchoredPosition = new Vector2(0f, -150f);

        TMP_Text hint = UiKit.Label(startRoot, "Hint", "Pick a card, drag it onto a path and push back the Gloom", 28f,
                                    UiKit.Cream, TextAlignmentOptions.Center, FontStyles.Normal);
        hint.rectTransform.anchorMin = hint.rectTransform.anchorMax = new Vector2(0.5f, 0f);
        hint.rectTransform.sizeDelta = new Vector2(1600f, 44f);
        hint.rectTransform.anchoredPosition = new Vector2(0f, 34f);
    }

    void OnPlay()
    {
        if (startRoot == null || starting) return;
        starting = true;

        SoundFx.Play(SoundId.Click);
        SoundFx.Play(SoundId.Start);
        SoundFx.DuckMusic(0f);
        StartCoroutine(After(0.9f, () => SoundFx.PlayMusic("music_battle")));

        Time.timeScale = 1f;
        startGroup.interactable = false;
        startGroup.blocksRaycasts = false;

        StartCoroutine(Tween(0f, 0.4f, k => { startGroup.alpha = 1f - k; }, () =>
        {
            Destroy(startRoot.gameObject);
            startRoot = null;
            logoRt = null;
            playRt = null;
            motes.Clear();
        }));

        if (MatchStarted != null) MatchStarted();
    }

    void OnEnded(MatchOutcome outcome)
    {
        if (endRoot != null) return;
        ShowEnd(outcome);
    }

    void ShowEnd(MatchOutcome outcome)
    {
        bool win = outcome == MatchOutcome.Victory;
        bool lose = outcome == MatchOutcome.Defeat;

        motes.Clear();
        root.SetAsLastSibling();

        SoundFx.DuckMusic(0.2f);
        StartCoroutine(After(0.1f, () => SoundFx.Play(SoundId.Whoosh)));
        StartCoroutine(After(0.5f, () => SoundFx.Play(win ? SoundId.Victory : (lose ? SoundId.Defeat : SoundId.Draw))));

        {
            int eAlive = AliveTowers(Team.Enemy);
            int pAlive = AliveTowers(Team.Player);
            string[] bookLabels = { "Match time", "Towers destroyed", "Towers lost", "Friends sent", UiKit.EnergyName + " wasted" };
            string[] bookValues =
            {
                FormatTime(game.Elapsed),
                (enemyTowerCount - eAlive) + " / " + enemyTowerCount,
                (playerTowerCount - pAlive) + " / " + playerTowerCount,
                (spawner != null ? spawner.PlayerSpawned : 0).ToString(),
                Mathf.FloorToInt(energy != null ? energy.WastedEnergy : 0f).ToString()
            };
            endRoot = PaperUi.ShowEnd(root, outcome, bookLabels, bookValues, OnAgain, OnMenu);
            if (endRoot != null)
            {
                RaiseMute();
                return;
            }
        }

        endRoot = UiKit.Rect("EndScreen", root);
        UiKit.Stretch(endRoot);

        Color dimTarget = win ? new Color(0.09f, 0.06f, 0.16f, 0.72f)
                              : lose ? new Color(0.06f, 0.03f, 0.08f, 0.86f)
                                     : new Color(0.07f, 0.07f, 0.14f, 0.78f);
        Image dim = UiKit.Solid(endRoot, "Dim", new Color(dimTarget.r, dimTarget.g, dimTarget.b, 0f));
        UiKit.Stretch(dim.rectTransform);
        dim.raycastTarget = true;
        StartCoroutine(Tween(0f, 0.45f, k =>
        {
            Color c = dim.color;
            c.a = dimTarget.a * k;
            dim.color = c;
        }));

        if (win)
        {
            Image rayImage = UiKit.Picture(endRoot, "Rays", UiKit.Rays(256, 14), 1);
            rayImage.rectTransform.sizeDelta = new Vector2(1500f, 1500f);
            rayImage.rectTransform.anchoredPosition = new Vector2(0f, 20f);
            Color rayColor = UiKit.Gold3;
            rayColor.a = 0f;
            rayImage.color = rayColor;
            rays = rayImage.rectTransform;
            StartCoroutine(Tween(0.2f, 0.8f, k =>
            {
                Color c = rayImage.color;
                c.a = 0.42f * k;
                rayImage.color = c;
            }));

            Color32[] confetti = { UiKit.Gold3, UiKit.Rose1, UiKit.Mint2, UiKit.Lav1, UiKit.Teal1, UiKit.Gold2 };
            AddMotes(endRoot, 80, Flow.Fall, confetti, 8f, 16f, 220f, 480f, 70f, 1f);
        }
        else if (lose)
        {
            Color32[] ash = { UiKit.Lav0, UiKit.Plum3, UiKit.Lav1 };
            AddMotes(endRoot, 40, Flow.Fall, ash, 6f, 10f, 40f, 90f, 24f, 0.6f);
        }
        else
        {
            Color32[] sparks = { UiKit.Teal2, UiKit.Lav2 };
            AddMotes(endRoot, 24, Flow.Rise, sparks, 6f, 10f, 20f, 44f, 30f, 0.9f);
        }

        Image panel = UiKit.Frame(endRoot, "Panel", UiKit.Load("panel", 6), 3, new Vector2(640f, 680f));
        RectTransform panelRt = panel.rectTransform;
        panelRt.anchoredPosition = new Vector2(0f, -30f);
        panelRt.localScale = Vector3.zero;
        if (lose) panel.color = new Color(0.86f, 0.82f, 0.92f, 1f);
        StartCoroutine(Tween(0.1f, 0.45f, k => { panelRt.localScale = Vector3.one * EaseOutBack(k); }));

        string sub = win ? "The Gloom fades, and the sun is back!"
                         : lose ? "The Gloom won this time. The forest will bloom again!"
                                : "An even match. Who wins next time?";
        TMP_Text subtitle = UiKit.Label(panelRt, "Subtitle", sub, 30f, UiKit.Wood1, TextAlignmentOptions.Center, FontStyles.Bold);
        subtitle.enableAutoSizing = true;
        subtitle.fontSizeMin = 20f;
        subtitle.fontSizeMax = 30f;
        subtitle.rectTransform.sizeDelta = new Vector2(580f, 44f);
        subtitle.rectTransform.anchoredPosition = new Vector2(0f, 205f);

        int stars = win ? Mathf.Clamp(1 + AliveSideTowers(Team.Player), 1, 3) : (lose ? 0 : 1);
        Vector2[] starPos = { new Vector2(-100f, 100f), new Vector2(0f, 114f), new Vector2(100f, 100f) };
        for (int i = 0; i < 3; i++)
        {
            bool filled = i < stars;
            Image star = UiKit.Picture(panelRt, "Star" + i, UiKit.Load(filled ? "star_full" : "star_empty"), 4);
            star.rectTransform.anchoredPosition = starPos[i];

            if (filled)
            {
                RectTransform starRt = star.rectTransform;
                starRt.localScale = Vector3.zero;
                StartCoroutine(Tween(1.0f + i * 0.4f, 0.45f, k => { starRt.localScale = Vector3.one * EaseOutBack(k); }));

                int order = i;
                StartCoroutine(After(1.0f + i * 0.4f, () => SoundFx.Play(SoundId.Star, 1f, 1f + order * 0.12f)));
            }
            else
            {
                Image emptyStar = star;
                emptyStar.color = new Color(1f, 1f, 1f, 0f);
                StartCoroutine(Tween(1.0f, 0.4f, k => { emptyStar.color = new Color(1f, 1f, 1f, k); }));
            }
        }

        int enemyAlive = AliveTowers(Team.Enemy);
        int playerAlive = AliveTowers(Team.Player);
        string[] labels = { "Match time", "Towers destroyed", "Towers lost", "Friends sent", UiKit.EnergyName + " wasted" };
        string[] values =
        {
            FormatTime(game.Elapsed),
            (enemyTowerCount - enemyAlive) + " / " + enemyTowerCount,
            (playerTowerCount - playerAlive) + " / " + playerTowerCount,
            (spawner != null ? spawner.PlayerSpawned : 0).ToString(),
            Mathf.FloorToInt(energy != null ? energy.WastedEnergy : 0f).ToString()
        };
        for (int i = 0; i < labels.Length; i++)
        {
            RectTransform row = UiKit.Rect("Row" + i, panelRt);
            UiKit.Center(row, new Vector2(520f, 46f), new Vector2(0f, 20f - i * 46f));
            CanvasGroup rowGroup = row.gameObject.AddComponent<CanvasGroup>();
            rowGroup.alpha = 0f;

            TMP_Text label = UiKit.Label(row, "Label", labels[i], 30f, UiKit.Wood1, TextAlignmentOptions.Left, FontStyles.Normal);
            label.rectTransform.sizeDelta = new Vector2(380f, 50f);
            label.rectTransform.anchoredPosition = new Vector2(-70f, 0f);

            TMP_Text value = UiKit.Label(row, "Value", values[i], 34f, UiKit.Plum2, TextAlignmentOptions.Right, FontStyles.Bold);
            value.rectTransform.sizeDelta = new Vector2(160f, 50f);
            value.rectTransform.anchoredPosition = new Vector2(180f, 0f);

            Image line = UiKit.Solid(row, "Line", new Color32(0xCE, 0xB8, 0x92, 0xFF));
            UiKit.Center(line.rectTransform, new Vector2(520f, 2f), new Vector2(0f, -25f));

            StartCoroutine(Tween(0.75f + i * 0.12f, 0.25f, k => { rowGroup.alpha = k; }));
        }

        RectTransform buttons = UiKit.Rect("Buttons", panelRt);
        UiKit.Center(buttons, Vector2.zero, Vector2.zero);
        CanvasGroup buttonsGroup = buttons.gameObject.AddComponent<CanvasGroup>();
        buttonsGroup.alpha = 0f;
        buttonsGroup.blocksRaycasts = false;

        Button again = UiKit.PictureButton(buttons, "AgainButton", UiKit.Load("btn_again"), 3, OnAgain);
        ((RectTransform)again.transform).anchoredPosition = new Vector2(-123f, -250f);
        Button menu = UiKit.PictureButton(buttons, "MenuButton", UiKit.Load("btn_menu"), 3, OnMenu);
        ((RectTransform)menu.transform).anchoredPosition = new Vector2(153f, -250f);

        StartCoroutine(Tween(1.9f, 0.3f, k => { buttonsGroup.alpha = k; }, () => { buttonsGroup.blocksRaycasts = true; }));

        Image ribbon = UiKit.Picture(endRoot, "Ribbon",
                                     UiKit.Load(win ? "ribbon_victory" : (lose ? "ribbon_defeat" : "ribbon_draw")), 3);
        RectTransform ribbonRt = ribbon.rectTransform;
        float ribbonY = panelRt.anchoredPosition.y + 340f;
        ribbonRt.anchoredPosition = new Vector2(0f, ribbonY + 900f);
        StartCoroutine(Tween(0.45f, 0.6f, k =>
        {
            float fall = 1f - EaseOutBounce(k);
            ribbonRt.anchoredPosition = new Vector2(0f, ribbonY + Mathf.Round(fall * 900f));
        }));

        RaiseMute();
    }

    void OnAgain()
    {
        if (leaving) return;
        leaving = true;
        SoundFx.Play(SoundId.Click);
        game.Restart();
    }

    void OnMenu()
    {
        if (leaving) return;
        leaving = true;
        SoundFx.Play(SoundId.Click);
        SkipStartOnce = false;
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }

    void BuildMuteButton()
    {
        Sprite on = UiKit.Load("icon_sound_on");
        if (on == null) return;

        Button button = UiKit.PictureButton(root, "MuteButton", on, 3, OnMute);
        muteRt = (RectTransform)button.transform;
        muteRt.anchorMin = new Vector2(1f, 1f);
        muteRt.anchorMax = new Vector2(1f, 1f);
        muteRt.pivot = new Vector2(0.5f, 0.5f);
        muteRt.anchoredPosition = new Vector2(-52f, -52f);
        muteIcon = button.GetComponent<Image>();
        RefreshMuteIcon();
    }

    void OnMute()
    {
        SoundFx.Muted = !SoundFx.Muted;
        RefreshMuteIcon();
        SoundFx.Play(SoundId.Click);
    }

    void RefreshMuteIcon()
    {
        if (muteIcon == null) return;
        Sprite sprite = UiKit.Load(SoundFx.Muted ? "icon_sound_off" : "icon_sound_on");
        if (sprite != null) muteIcon.sprite = sprite;
    }

    void RaiseMute()
    {
        if (muteRt != null) muteRt.SetAsLastSibling();
    }

    int AliveTowers(Team team)
    {
        int alive = 0;
        for (int i = 0; i < towers.Length; i++)
        {
            Tower tower = towers[i];
            if (tower == null || tower.IsDead || tower.Team != team) continue;
            alive++;
        }
        return alive;
    }

    int AliveSideTowers(Team team)
    {
        int alive = 0;
        for (int i = 0; i < towers.Length; i++)
        {
            Tower tower = towers[i];
            if (tower == null || tower.IsDead || tower.IsMainBuilding || tower.Team != team) continue;
            alive++;
        }
        return alive;
    }

    static string FormatTime(float seconds)
    {
        int s = Mathf.Max(0, Mathf.FloorToInt(seconds));
        return (s / 60) + ":" + (s % 60).ToString("00");
    }

    static void Band(RectTransform parent, float yFrom, float yTo, Color color)
    {
        Image band = UiKit.Solid(parent, "Band", color);
        RectTransform rt = band.rectTransform;
        rt.anchorMin = new Vector2(0f, 0f);
        rt.anchorMax = new Vector2(1f, 0f);
        rt.pivot = new Vector2(0.5f, 0f);
        rt.offsetMin = new Vector2(0f, yFrom);
        rt.offsetMax = new Vector2(0f, yTo);
    }

    void AddStar(RectTransform parent, float u, float v, float size, Color32 tint)
    {
        Image image = UiKit.Solid(parent, "Star", tint);
        RectTransform rt = image.rectTransform;
        rt.anchorMin = rt.anchorMax = new Vector2(u, v);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(size, size);
        rt.anchoredPosition = Vector2.zero;

        Mote mote = new Mote();
        mote.rt = rt;
        mote.image = image;
        mote.flow = Flow.Twinkle;
        mote.swayRate = Random.Range(0.6f, 1.6f);
        mote.phase = Random.Range(0f, 6.28f);
        mote.baseColor = tint;
        motes.Add(mote);
    }

    void AddMotes(RectTransform parent, int count, Flow flow, Color32[] palette, float sizeMin, float sizeMax,
                  float speedMin, float speedMax, float sway, float alpha)
    {
        RectTransform holder = UiKit.Rect("Motes", parent);
        UiKit.Stretch(holder);

        Vector2 area = root.rect.size;
        if (area.x < 100f || area.y < 100f) area = new Vector2(1920f, 1080f);

        for (int i = 0; i < count; i++)
        {
            Color c = palette[i % palette.Length];
            c.a = alpha;

            Image image = UiKit.Solid(holder, "Mote", c);
            RectTransform rt = image.rectTransform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            float size = Mathf.Round(Random.Range(sizeMin, sizeMax) / 2f) * 2f;
            rt.sizeDelta = new Vector2(size, flow == Flow.Fall ? Mathf.Round(size * Random.Range(0.5f, 1f)) : size);

            Mote mote = new Mote();
            mote.rt = rt;
            mote.image = image;
            mote.flow = flow;
            mote.x = Random.Range(-area.x * 0.5f, area.x * 0.5f);
            mote.y = Random.Range(-area.y * 0.5f, area.y * 0.5f);
            mote.speed = Random.Range(speedMin, speedMax);
            mote.sway = Random.Range(sway * 0.4f, sway);
            mote.swayRate = Random.Range(0.8f, 2.2f);
            mote.phase = Random.Range(0f, 6.28f);
            mote.baseColor = c;
            motes.Add(mote);
        }
    }

    IEnumerator Tween(float delay, float duration, System.Action<float> step, System.Action done = null)
    {
        float clock = 0f;
        while (clock < delay)
        {
            clock += Time.unscaledDeltaTime;
            yield return null;
        }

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
        while (clock < delay)
        {
            clock += Time.unscaledDeltaTime;
            yield return null;
        }
        action();
    }

    static float EaseOutBack(float x)
    {
        const float c1 = 1.70158f;
        const float c3 = c1 + 1f;
        float u = x - 1f;
        return 1f + c3 * u * u * u + c1 * u * u;
    }

    static float EaseOutBounce(float x)
    {
        const float n1 = 7.5625f;
        const float d1 = 2.75f;
        if (x < 1f / d1) return n1 * x * x;
        if (x < 2f / d1) { x -= 1.5f / d1; return n1 * x * x + 0.75f; }
        if (x < 2.5f / d1) { x -= 2.25f / d1; return n1 * x * x + 0.9375f; }
        x -= 2.625f / d1;
        return n1 * x * x + 0.984375f;
    }
}
