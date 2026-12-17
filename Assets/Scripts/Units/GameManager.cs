using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using TMPro;

public enum MatchOutcome { Victory, Defeat, Draw }

public class GameManager : MonoBehaviour
{
    [Header("Екран результату (скрипт сам вимкне його на старті)")]
    [Tooltip("Старий простий екран. Якщо працюють нові екрани (GameScreens), він лишається схованим.")]
    [SerializeField] GameObject resultPanel;
    [SerializeField] TMP_Text resultText;

    [Header("Написи")]
    [SerializeField] string victoryMessage = "Перемога!";
    [SerializeField] string defeatMessage = "Поразка";
    [SerializeField] string drawMessage = "Нічия";

    [Header("Обвал Головної споруди")]
    [Tooltip("Скільки секунд (справжнього часу) гра ще триває після знищення Головної споруди, перш ніж з'явиться екран результату. За цей час споруда встигає красиво зруйнуватися. 0 = показати результат одразу.")]
    [SerializeField] float endScreenDelay = 2f;

    [Header("Таймер матчу")]
    [Tooltip("Тривалість матчу в секундах (240 = 4 хвилини за ТЗ). Таймер іде від цього числа до нуля. Коли час вийшов, перемагає той, у кого більше сумарного HP веж, а при рівності буде нічия.")]
    [SerializeField] float matchSeconds = 240f;

    [Header("Подвійний нектар в кінці матчу")]
    [Tooltip("За скільки секунд до кінця матчу нектар починає відновлюватися швидше. 0 = вимкнути")]
    [SerializeField] float overtimeSeconds = 60f;
    [Tooltip("У скільки разів швидше відновлюється нектар в цей час (і в гравця, і в ворога)")]
    [SerializeField] float overtimeMultiplier = 2f;

    public bool IsGameOver { get; private set; }
    public float Elapsed { get; private set; }
    public float TimeLimit { get { return matchSeconds; } }

    public float EnergyMultiplier { get { return EnergyMultiplierAt(Elapsed, matchSeconds, overtimeSeconds, overtimeMultiplier); } }

    public bool DoubleEnergy { get { return !IsGameOver && EnergyMultiplier > 1.001f; } }

    public bool IsEnding { get { return ending; } }

    public static float EnergyMultiplierAt(float elapsed, float matchSeconds, float overtimeSeconds, float multiplier)
    {
        if (matchSeconds <= 0f || overtimeSeconds <= 0f || multiplier <= 1f) return 1f;
        return elapsed >= matchSeconds - overtimeSeconds ? multiplier : 1f;
    }

    public MatchOutcome Result { get; private set; }

    public event System.Action<MatchOutcome> Ended;

    public TMP_FontAsset UiFont { get { return resultText != null ? resultText.font : null; } }

    Tower[] towers = new Tower[0];
    bool ending;

    void Awake()
    {
        Time.timeScale = 1f;
        UnitRegistry.Clear();
        if (resultPanel != null) resultPanel.SetActive(false);
    }

    void Start()
    {
        towers = FindObjectsByType<Tower>();
        foreach (Tower tower in towers)
        {
            if (tower.IsMainBuilding) tower.Destroyed += OnMainBuildingDestroyed;
        }
    }

    void Update()
    {
        if (IsGameOver || ending) return;

#if ENABLE_INPUT_SYSTEM
        var kb = UnityEngine.InputSystem.Keyboard.current;
        if (kb != null)
        {
            if (kb.digit1Key.wasPressedThisFrame) { Finish(MatchOutcome.Victory); return; }
            if (kb.digit2Key.wasPressedThisFrame) { Finish(MatchOutcome.Defeat); return; }
            if (kb.digit3Key.wasPressedThisFrame) { Finish(MatchOutcome.Draw); return; }
        }
#endif

        Elapsed += Time.deltaTime;
        if (matchSeconds > 0f && Elapsed >= matchSeconds) EndByTime();
    }

    void OnMainBuildingDestroyed(Tower tower)
    {
        if (IsGameOver || ending) return;

        bool playerWon = tower.Team == Team.Enemy;
        MatchOutcome outcome = playerWon ? MatchOutcome.Victory : MatchOutcome.Defeat;

        if (endScreenDelay <= 0f)
        {
            Finish(outcome);
            return;
        }

        ending = true;
        StartCoroutine(FinishAfterDelay(outcome));
    }

    IEnumerator FinishAfterDelay(MatchOutcome outcome)
    {
        yield return new WaitForSecondsRealtime(endScreenDelay);
        Finish(outcome);
    }

    void EndByTime()
    {
        int playerKills = 0;
        int enemyKills = 0;
        float playerHp = 0f;
        float enemyHp = 0f;
        foreach (Tower tower in towers)
        {
            if (tower == null) continue;
            if (tower.Team == Team.Player)
            {
                playerHp += tower.CurrentHp;
                if (tower.IsDead) enemyKills++;
            }
            else
            {
                enemyHp += tower.CurrentHp;
                if (tower.IsDead) playerKills++;
            }
        }

        if (playerKills != enemyKills) Finish(playerKills > enemyKills ? MatchOutcome.Victory : MatchOutcome.Defeat);
        else if (Mathf.Approximately(playerHp, enemyHp)) Finish(MatchOutcome.Draw);
        else Finish(playerHp > enemyHp ? MatchOutcome.Victory : MatchOutcome.Defeat);
    }

    void Finish(MatchOutcome outcome)
    {
        IsGameOver = true;
        Result = outcome;

        string message = outcome == MatchOutcome.Victory ? victoryMessage
                       : outcome == MatchOutcome.Defeat ? defeatMessage
                       : drawMessage;
        if (resultText != null) resultText.text = message;

        if (Ended == null && resultPanel != null) resultPanel.SetActive(true);

        Time.timeScale = 0f;

        if (Ended != null) Ended(outcome);
    }

    public void Restart()
    {
        Time.timeScale = 1f;
        GameScreens.SkipStartOnce = true;
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }
}
