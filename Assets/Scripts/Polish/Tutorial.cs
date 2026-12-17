using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public class Tutorial : MonoBehaviour
{
    const string SceneName = "MainArena";
    const string DoneKey = "bloomforest_tutorial_done";
    const int ArrowScale = 4;

    static bool hooked;

    static readonly string[] Titles =
    {
        "Pick a card",
        "Mind your " + UiKit.EnergyName.ToLowerInvariant(),
        "Push back the Gloom"
    };

    static readonly string[] Texts =
    {
        "Drag a card onto a path, and a forest friend will hurry out of Bloom House to help. " +
            "You can also click a card, then click a path.",
        "Every card costs " + UiKit.EnergyName.ToLowerInvariant() + ". The jar slowly fills by itself, " +
            "and twice as fast in the last minute of the match (look for x2 by the jar).",
        "Across the stream, the Gloom steals the light. Break its towers and the Gloom House on the right, " +
            "and keep Bloom House safe. Esc or || pauses, and H shows these hints again."
    };

    static readonly Vector2[] ArrowAnchor = { new Vector2(0.5f, 0f), new Vector2(0f, 0f), new Vector2(0.5f, 1f) };
    static readonly Vector2[] ArrowPos = { new Vector2(0f, 300f), new Vector2(200f, 150f), new Vector2(0f, -130f) };
    static readonly bool[] ArrowUp = { false, false, true };

    GameManager game;
    Canvas canvas;
    RectTransform root;
    TMP_Text titleText;
    TMP_Text bodyText;
    TMP_Text hintText;
    Image[] dots;
    RectTransform arrowRt;
    PaperUi.HintRefs paper;
    float stepClock;

    bool active;
    int step;
    float savedScale = 1f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOnPlay()
    {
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
        Create(SceneManager.GetActiveScene());
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        Create(scene);
    }

    static void Create(Scene scene)
    {
        if (scene.name != SceneName) return;
        if (FindAnyObjectByType<Tutorial>() != null) return;
        if (!UiKit.HasAssets()) return;
        new GameObject("Tutorial").AddComponent<Tutorial>();
    }

    void Start()
    {
        game = FindAnyObjectByType<GameManager>();
        canvas = UiKit.FindOverlayCanvas();
        if (game == null || canvas == null)
        {
            Destroy(gameObject);
            return;
        }
        GameScreens.MatchStarted += OnMatchStarted;
    }

    void OnDestroy()
    {
        GameScreens.MatchStarted -= OnMatchStarted;
        if (active)
        {
            active = false;
            Time.timeScale = 1f;
        }
    }

    void OnMatchStarted()
    {
        if (PlayerPrefs.GetInt(DoneKey, 0) == 1) return;
        Begin();
    }

    void Begin()
    {
        if (active || game == null || game.IsGameOver || game.IsEnding) return;

        EnsureUi();
        active = true;
        step = 0;
        savedScale = Time.timeScale > 0f ? Time.timeScale : 1f;
        Time.timeScale = 0f;

        root.gameObject.SetActive(true);
        root.SetAsLastSibling();
        SoundFx.Play(SoundId.Whoosh, 0.6f);
        ShowStep();
    }

    void Next()
    {
        if (!active) return;
        SoundFx.Play(SoundId.Click);
        step++;
        if (step >= Titles.Length) Finish();
        else ShowStep();
    }

    void Finish()
    {
        active = false;
        PlayerPrefs.SetInt(DoneKey, 1);
        PlayerPrefs.Save();
        Time.timeScale = savedScale;
        if (root != null) root.gameObject.SetActive(false);
    }

    void ShowStep()
    {
        stepClock = 0f;
        if (paper != null)
        {
            paper.title.text = Titles[step];
            paper.body.text = Texts[step];
            paper.hint.text = step < Titles.Length - 1 ? "Click to continue" : "Click to start the battle";
            paper.content.alpha = 0f;
            for (int i = 0; i < paper.dots.Length; i++)
            {
                Color c = paper.dots[i].color;
                c.a = i == step ? 1f : 0.3f;
                paper.dots[i].color = c;
            }
            PlaceArrow();
            return;
        }

        titleText.text = Titles[step];
        bodyText.text = Texts[step];
        hintText.text = step < Titles.Length - 1 ? "Click or press Space to continue" : "Click or press Space to start";

        for (int i = 0; i < dots.Length; i++)
        {
            Color color = i == step ? (Color)UiKit.Plum2 : (Color)UiKit.Plum3;
            color.a = i == step ? 1f : 0.45f;
            dots[i].color = color;
        }

        PlaceArrow();
    }

    RectTransform cardTarget, jarTarget;
    Tower enemyMain;
    bool targetsSearched;

    void FindTargets()
    {
        if (targetsSearched) return;
        targetsSearched = true;

        CardSystem cards = FindAnyObjectByType<CardSystem>();
        if (cards != null && cards.Slots != null && cards.Slots.Length > 0)
        {
            CardView mid = cards.Slots[cards.Slots.Length / 2];
            if (mid != null) cardTarget = (RectTransform)mid.transform;
        }

        foreach (RectTransform rt in canvas.GetComponentsInChildren<RectTransform>(true))
        {
            if (rt.name == "EnergyJar") { jarTarget = rt; break; }
        }

        foreach (Tower t in FindObjectsByType<Tower>())
        {
            if (t.Team == Team.Enemy && t.IsMainBuilding) { enemyMain = t; break; }
        }
    }

    bool FindTarget(int index, out Vector2 tip, out Vector2 dir)
    {
        tip = Vector2.zero;
        dir = Vector2.down;
        FindTargets();
        Rect r;
        if (index == 0) { if (!UiBounds(cardTarget, out r)) return false; }
        else if (index == 1) { if (!UiBounds(jarTarget, out r)) return false; }
        else { if (!WorldBounds(enemyMain, out r)) return false; }

        float arrowH = arrowRt.sizeDelta.y + 30f;
        float top = root.rect.yMax;
        if (r.yMax + arrowH < top)
        {
            tip = new Vector2(r.center.x, r.yMax);
            dir = Vector2.down;
        }
        else
        {
            tip = new Vector2(r.xMin, r.center.y);
            dir = Vector2.right;
        }
        return true;
    }

    bool UiBounds(RectTransform target, out Rect r)
    {
        r = new Rect();
        if (target == null || !target.gameObject.activeInHierarchy) return false;
        bool any = false;
        Vector2 min = Vector2.zero, max = Vector2.zero;
        Vector3[] corners = new Vector3[4];
        foreach (Graphic g in target.GetComponentsInChildren<Graphic>())
        {
            if (!g.enabled || g.color.a < 0.05f) continue;
            g.rectTransform.GetWorldCorners(corners);
            for (int i = 0; i < 4; i++)
            {
                Vector2 local;
                if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(root, corners[i], null, out local)) continue;
                if (!any) { min = max = local; any = true; }
                else { min = Vector2.Min(min, local); max = Vector2.Max(max, local); }
            }
        }
        if (!any) return false;
        r = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        return true;
    }

    bool WorldBounds(Tower tower, out Rect r)
    {
        r = new Rect();
        Camera cam = Camera.main;
        if (tower == null || cam == null) return false;
        bool any = false;
        Bounds b = new Bounds();
        foreach (SpriteRenderer sr in tower.GetComponentsInChildren<SpriteRenderer>())
        {
            if (!sr.enabled || sr.sprite == null) continue;
            if (!any) { b = sr.bounds; any = true; }
            else b.Encapsulate(sr.bounds);
        }
        if (!any) return false;

        Vector3 lo = cam.WorldToScreenPoint(new Vector3(b.min.x, b.min.y, b.center.z));
        Vector3 hi = cam.WorldToScreenPoint(new Vector3(b.max.x, b.min.y + b.size.y * 0.85f, b.center.z));
        Vector2 a, c;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(root, lo, null, out a)) return false;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(root, hi, null, out c)) return false;
        r = Rect.MinMaxRect(Mathf.Min(a.x, c.x), Mathf.Min(a.y, c.y), Mathf.Max(a.x, c.x), Mathf.Max(a.y, c.y));
        return true;
    }

    void PlaceArrow()
    {
        arrowRt.anchorMin = ArrowAnchor[step];
        arrowRt.anchorMax = ArrowAnchor[step];
        arrowRt.localRotation = Quaternion.Euler(0f, 0f, ArrowUp[step] ? 180f : 0f);
    }

    void Update()
    {
        if (game == null) return;

        if (active)
        {
            if (root == null) return;

            Vector2 tip, dir;
            if (FindTarget(step, out tip, out dir))
            {
                float push = Mathf.Round((0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 6f)) * 12f);
                arrowRt.anchorMin = arrowRt.anchorMax = new Vector2(0.5f, 0.5f);
                arrowRt.anchoredPosition = tip - dir * (6f + push);
                arrowRt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg + 90f);
            }
            else
            {
                float bounce = Mathf.Round(Mathf.Sin(Time.unscaledTime * 6f) * 8f);
                Vector2 pos = ArrowPos[step];
                pos.y += ArrowUp[step] ? -bounce : bounce;
                PlaceArrow();
                arrowRt.anchoredPosition = pos;
            }

            if (paper != null)
            {
                stepClock += Time.unscaledDeltaTime;
                paper.content.alpha = Mathf.Clamp01(stepClock / 0.25f);
                Color h = paper.hint.color;
                h.a = 0.35f + 0.65f * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 4f));
                paper.hint.color = h;
            }

            if (NextPressed()) Next();
            return;
        }

        if (HelpPressed() && Time.timeScale > 0f && !PauseMenu.IsPaused && !game.IsGameOver && !game.IsEnding) Begin();
    }

#if ENABLE_INPUT_SYSTEM
    static bool NextPressed()
    {
        Keyboard kb = Keyboard.current;
        return kb != null && (kb[Key.Space].wasPressedThisFrame || kb[Key.Enter].wasPressedThisFrame);
    }

    static bool HelpPressed()
    {
        Keyboard kb = Keyboard.current;
        return kb != null && kb[Key.H].wasPressedThisFrame;
    }
#else
    static bool NextPressed()
    {
        return Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return);
    }

    static bool HelpPressed()
    {
        return Input.GetKeyDown(KeyCode.H);
    }
#endif

    void EnsureUi()
    {
        if (root != null) return;
        if (UiKit.Font == null) UiKit.Font = game.UiFont;

        root = UiKit.Rect("Tutorial_UI", canvas.transform);
        UiKit.Stretch(root);

        Image dim = UiKit.Solid(root, "Dim", new Color(0.05f, 0.03f, 0.1f, 0.5f));
        UiKit.Stretch(dim.rectTransform);
        dim.raycastTarget = true;
        Button next = dim.gameObject.AddComponent<Button>();
        next.targetGraphic = dim;
        next.transition = Selectable.Transition.None;
        Navigation nav = new Navigation();
        nav.mode = Navigation.Mode.None;
        next.navigation = nav;
        next.onClick.AddListener(Next);

        paper = PaperUi.BuildHint(root, dim, Titles.Length);
        if (paper != null)
        {
            BuildArrow();
            root.gameObject.SetActive(false);
            return;
        }

        Image panel = UiKit.Frame(root, "Panel", UiKit.Load("panel", 6), 3, new Vector2(780f, 330f));
        RectTransform panelRt = panel.rectTransform;
        panelRt.anchoredPosition = new Vector2(0f, 70f);

        titleText = UiKit.Label(panelRt, "Title", "", 46f, UiKit.Plum2, TextAlignmentOptions.Center, FontStyles.Bold);
        titleText.rectTransform.sizeDelta = new Vector2(700f, 60f);
        titleText.rectTransform.anchoredPosition = new Vector2(0f, 110f);

        bodyText = UiKit.Label(panelRt, "Body", "", 30f, UiKit.Wood1, TextAlignmentOptions.Top, FontStyles.Normal);
        bodyText.rectTransform.sizeDelta = new Vector2(680f, 150f);
        bodyText.rectTransform.anchoredPosition = new Vector2(0f, 20f);

        hintText = UiKit.Label(panelRt, "Hint", "", 24f, UiKit.Plum3, TextAlignmentOptions.Center, FontStyles.Normal);
        hintText.rectTransform.sizeDelta = new Vector2(700f, 34f);
        hintText.rectTransform.anchoredPosition = new Vector2(0f, -112f);

        dots = new Image[Titles.Length];
        for (int i = 0; i < dots.Length; i++)
        {
            Image dot = UiKit.Solid(panelRt, "Dot" + i, UiKit.Plum2);
            UiKit.Center(dot.rectTransform, new Vector2(14f, 14f), new Vector2((i - (dots.Length - 1) * 0.5f) * 30f, -142f));
            dots[i] = dot;
        }

        BuildArrow();
        root.gameObject.SetActive(false);
    }

    void BuildArrow()
    {
        Sprite leaf = PaperUi.Load("tut_arrow", FilterMode.Point);
        if (leaf != null)
        {
            Image leafImage = UiKit.Solid(root, "Arrow", Color.white);
            leafImage.sprite = leaf;
            arrowRt = leafImage.rectTransform;
            arrowRt.anchorMin = arrowRt.anchorMax = new Vector2(0.5f, 0.5f);
            arrowRt.pivot = new Vector2(0.5f, 0f);
            arrowRt.sizeDelta = leaf.rect.size * 3f;
            return;
        }

        string[] arrow =
        {
            "..#####..",
            "..#####..",
            "..#####..",
            "..#####..",
            "#########",
            ".#######.",
            "..#####..",
            "...###...",
            "....#....",
        };
        Sprite arrowSprite = LaneGuide.SpriteFromRows(arrow, "tutorial_arrow");
        Image arrowImage = UiKit.Picture(root, "Arrow", arrowSprite, ArrowScale);
        arrowImage.color = UiKit.Gold3;
        arrowRt = arrowImage.rectTransform;
    }
}
