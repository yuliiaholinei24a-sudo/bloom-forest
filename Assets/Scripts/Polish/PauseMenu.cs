using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public class PauseMenu : MonoBehaviour
{
    const string SceneName = "MainArena";
    const float DuckedMusic = 0.35f;

    public static bool IsPaused { get; private set; }

    static bool hooked;

    GameManager game;
    Canvas canvas;
    RectTransform root;
    RectTransform buttonRt;
    RectTransform overlay;
    float resumeScale = 1f;
    bool leaving;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOnPlay()
    {
        hooked = false;
        IsPaused = false;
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
        if (FindAnyObjectByType<PauseMenu>() != null) return;
        if (!UiKit.HasAssets()) return;
        new GameObject("PauseMenu").AddComponent<PauseMenu>();
    }

    void Start()
    {
        IsPaused = false;
        game = FindAnyObjectByType<GameManager>();
        canvas = UiKit.FindOverlayCanvas();
        if (game == null || canvas == null)
        {
            Debug.LogError("PauseMenu: не знайдено GameManager або головний Canvas (Screen Space - Overlay)");
            Destroy(gameObject);
            return;
        }

        root = UiKit.Rect("PauseMenu_UI", canvas.transform);
        UiKit.Stretch(root);
        BuildButton();
    }

    void OnDestroy()
    {
        if (IsPaused)
        {
            IsPaused = false;
            Time.timeScale = 1f;
            SoundFx.DuckMusic(1f);
        }
    }

    void Update()
    {
        if (game == null || root == null) return;

        bool allowed = CanPause();
        if (buttonRt != null && buttonRt.gameObject.activeSelf != allowed) buttonRt.gameObject.SetActive(allowed);

        if (PausePressed()) Toggle();
    }

    bool CanPause()
    {
        if (leaving || game == null || game.IsGameOver || game.IsEnding) return false;
        return IsPaused || Time.timeScale > 0f;
    }

    void Toggle()
    {
        if (!CanPause()) return;
        if (IsPaused) Resume();
        else Pause();
    }

    void Pause()
    {
        if (IsPaused || !CanPause()) return;
        EnsureOverlay();
        ClearSelection();

        IsPaused = true;
        resumeScale = Time.timeScale;
        Time.timeScale = 0f;

        overlay.gameObject.SetActive(true);
        root.SetAsLastSibling();

        SoundFx.DuckMusic(DuckedMusic);
        SoundFx.Play(SoundId.Whoosh, 0.7f);
    }

    void Resume()
    {
        if (!IsPaused) return;
        ClearSelection();

        IsPaused = false;
        Time.timeScale = resumeScale > 0f ? resumeScale : 1f;
        if (overlay != null) overlay.gameObject.SetActive(false);

        SoundFx.DuckMusic(1f);
        SoundFx.Play(SoundId.Click);
    }

    void OnAgain()
    {
        if (leaving) return;
        leaving = true;
        IsPaused = false;
        SoundFx.Play(SoundId.Click);
        SoundFx.DuckMusic(1f);
        game.Restart();
    }

    void OnMenu()
    {
        if (leaving) return;
        leaving = true;
        IsPaused = false;
        SoundFx.Play(SoundId.Click);
        SoundFx.DuckMusic(1f);
        GameScreens.SkipStartOnce = false;
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }

    static void ClearSelection()
    {
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
    }

#if ENABLE_INPUT_SYSTEM
    static bool PausePressed()
    {
        Keyboard kb = Keyboard.current;
        return kb != null && (kb[Key.Escape].wasPressedThisFrame || kb[Key.P].wasPressedThisFrame);
    }
#else
    static bool PausePressed()
    {
        return Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.P);
    }
#endif

    void BuildButton()
    {
        Sprite icon = UiKit.Load("icon_pause");
        if (icon == null) return;

        Button button = UiKit.PictureButton(root, "PauseButton", icon, 3, Pause);
        buttonRt = (RectTransform)button.transform;
        buttonRt.anchorMin = new Vector2(1f, 1f);
        buttonRt.anchorMax = new Vector2(1f, 1f);
        buttonRt.pivot = new Vector2(0.5f, 0.5f);
        buttonRt.anchoredPosition = new Vector2(-136f, -52f);
    }

    void EnsureOverlay()
    {
        if (overlay != null) return;
        if (UiKit.Font == null) UiKit.Font = game.UiFont;

        overlay = UiKit.Rect("Overlay", root);
        UiKit.Stretch(overlay);

        if (PaperUi.BuildPause(overlay, Resume, OnAgain, OnMenu))
        {
            overlay.gameObject.SetActive(false);
            return;
        }

        Image dim = UiKit.Solid(overlay, "Dim", new Color(0.05f, 0.03f, 0.1f, 0.68f));
        UiKit.Stretch(dim.rectTransform);
        dim.raycastTarget = true;

        Image panel = UiKit.Frame(overlay, "Panel", UiKit.Load("panel", 6), 3, new Vector2(480f, 540f));
        panel.rectTransform.anchoredPosition = new Vector2(0f, 20f);

        TMP_Text title = UiKit.Label(overlay, "Title", "PAUSED", 64f, UiKit.Gold3, TextAlignmentOptions.Center, FontStyles.Bold);
        title.rectTransform.anchoredPosition = new Vector2(0f, 215f);

        Button resume = UiKit.PictureButton(overlay, "ContinueButton", UiKit.Load("btn_play"), 3, Resume);
        ((RectTransform)resume.transform).anchoredPosition = new Vector2(0f, 90f);
        Button again = UiKit.PictureButton(overlay, "AgainButton", UiKit.Load("btn_again"), 3, OnAgain);
        ((RectTransform)again.transform).anchoredPosition = new Vector2(0f, -30f);
        Button menu = UiKit.PictureButton(overlay, "MenuButton", UiKit.Load("btn_menu"), 3, OnMenu);
        ((RectTransform)menu.transform).anchoredPosition = new Vector2(0f, -150f);

        TMP_Text hint = UiKit.Label(overlay, "Hint", "Esc: resume", 28f, UiKit.Lav1, TextAlignmentOptions.Center, FontStyles.Normal);
        hint.rectTransform.anchoredPosition = new Vector2(0f, -292f);

        overlay.gameObject.SetActive(false);
    }
}
