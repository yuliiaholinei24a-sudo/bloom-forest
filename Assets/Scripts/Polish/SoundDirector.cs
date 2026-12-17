using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class SoundDirector : MonoBehaviour
{
    const string SceneName = "MainArena";
    const float ScanInterval = 0f;

    static bool hooked;

    readonly HashSet<ITargetable> seen = new HashSet<ITargetable>();
    float scanClock;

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
        if (FindAnyObjectByType<SoundDirector>() != null) return;
        new GameObject("SoundDirector").AddComponent<SoundDirector>();
    }

    void Start()
    {
        if (FindAnyObjectByType<GameScreens>() != null) return;
        SoundFx.PlayMusic("music_battle");
    }

    void Update()
    {
        scanClock -= Time.unscaledDeltaTime;
        if (scanClock > 0f) return;
        scanClock = ScanInterval;

        IReadOnlyList<ITargetable> all = UnitRegistry.All;
        for (int i = 0; i < all.Count; i++)
        {
            ITargetable target = all[i];
            if (target == null || seen.Contains(target)) continue;
            Watch(target);
        }
    }

    void Watch(ITargetable target)
    {
        seen.Add(target);

        Component component = target as Component;
        if (component == null) return;
        Health health = component.GetComponent<Health>();
        if (health == null) return;

        Tower tower = component as Tower;
        if (tower != null)
        {
            bool main = tower.IsMainBuilding;
            health.Damaged += amount => SoundFx.PlayVaried(SoundId.TowerHit, main ? 1f : 0.85f, 0.1f);
            health.Died += () => SoundFx.Play(main ? SoundId.TowerCollapse : SoundId.TowerBreak);
            return;
        }

        bool mine = target.Team == Team.Player;
        SoundFx.PlayVaried(mine ? SoundId.Spawn : SoundId.SpawnEnemy, 0.9f, 0.06f);
        health.Damaged += amount => SoundFx.PlayVaried(SoundId.Hit, 0.8f, 0.15f);
        health.Healed += amount => SoundFx.Play(SoundId.Heal, 0.6f);
        health.Died += () => SoundFx.PlayVaried(SoundId.Death, 0.9f, 0.1f);
    }
}
