using UnityEngine;

public enum SoundId
{
    Click,
    Select,
    Star,
    Whoosh,
    Spawn,
    SpawnEnemy,
    Hit,
    TowerHit,
    Death,
    TowerBreak,
    TowerCollapse,
    Spell,
    Heal,
    Shoot,
    Victory,
    Defeat,
    Draw,
    Start,
    LightFlicker,
    LightOff,
    LightOn,
    LightDie,
    SpellFire,
    SpellWater
}

public static class SoundFx
{
    const int Voices = 10;
    const string MuteKey = "bloomforest_muted";

    static readonly string[] files =
    {
        "click", "select", "star", "whoosh", "spawn", "spawn_enemy", "hit", "tower_hit", "death",
        "tower_break", "tower_collapse", "spell", "heal", "shoot", "victory", "defeat", "draw",
        "start", "light_flicker", "light_off", "light_on", "light_die",
        "spell_fire", "spell_water"
    };
    static readonly float[] volumes =
    {
        0.6f, 0.6f, 0.7f, 0.5f, 0.55f, 0.6f, 0.5f, 0.8f, 0.6f,
        0.85f, 1.0f, 0.75f, 0.45f, 0.4f, 0.9f, 0.8f, 0.8f,
        0.8f, 0.35f, 0.45f, 0.3f, 0.55f,
        0.85f, 0.75f
    };
    static readonly float[] minGaps =
    {
        0.03f, 0.05f, 0f, 0.1f, 0.08f, 0.08f, 0.05f, 0.1f, 0.08f,
        0.3f, 0.5f, 0.1f, 0.12f, 0.06f, 0f, 0f, 0f,
        0.5f, 0.03f, 0.3f, 0.3f, 0.5f,
        0.1f, 0.1f
    };

    public static float SfxVolume = 0.9f;
    public static float MusicVolume = 0.5f;

    static AudioClip[] clips;
    static float[] lastPlayed;
    static AudioSource[] voices;
    static SoundHost host;
    static int nextVoice;
    static bool muted;
    static bool mutedLoaded;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOnPlay()
    {
        clips = null;
        lastPlayed = null;
        voices = null;
        host = null;
        nextVoice = 0;
        mutedLoaded = false;
    }

    public static bool Muted
    {
        get
        {
            if (!mutedLoaded)
            {
                muted = PlayerPrefs.GetInt(MuteKey, 0) == 1;
                mutedLoaded = true;
            }
            return muted;
        }
        set
        {
            muted = value;
            mutedLoaded = true;
            PlayerPrefs.SetInt(MuteKey, value ? 1 : 0);
        }
    }

    public static void Play(SoundId id, float volume = 1f, float pitch = 1f)
    {
        if (Muted) return;
        if (!EnsureHost()) return;

        int index = (int)id;
        AudioClip clip = ClipFor(index);
        if (clip == null) return;

        float now = Time.unscaledTime;
        if (now - lastPlayed[index] < minGaps[index]) return;
        lastPlayed[index] = now;

        AudioSource source = voices[nextVoice];
        nextVoice = (nextVoice + 1) % Voices;
        source.clip = clip;
        source.pitch = pitch;
        source.volume = Mathf.Clamp01(volumes[index] * volume * SfxVolume);
        source.Play();
    }

    public static void PlaySpell(SpellData spell, float volume = 1f)
    {
        Play(spell != null && spell.effect == SpellEffect.Heal ? SoundId.SpellWater : SoundId.SpellFire, volume);
    }

    public static void PlayVaried(SoundId id, float volume = 1f, float spread = 0.08f)
    {
        Play(id, volume, 1f + Random.Range(-spread, spread));
    }

    public static void PlayMusic(string name)
    {
        if (!EnsureHost()) return;

        AudioClip clip = Resources.Load<AudioClip>("Audio/" + name);
        if (clip == null)
        {
            Debug.LogWarning("SoundFx: немає музики Audio/" + name + " (папка Assets/Resources/Audio)");
            return;
        }
        host.SetMusic(clip, MusicVolume);
    }

    public static void DuckMusic(float factor)
    {
        if (host != null) host.SetTarget(MusicVolume * Mathf.Clamp01(factor));
    }

    static AudioClip ClipFor(int index)
    {
        if (clips[index] == null)
        {
            clips[index] = Resources.Load<AudioClip>("Audio/" + files[index]);
            if (clips[index] == null) Debug.LogWarning("SoundFx: немає звуку Audio/" + files[index] + " (папка Assets/Resources/Audio)");
        }
        return clips[index];
    }

    static bool EnsureHost()
    {
        if (host != null) return true;

        GameObject go = new GameObject("SoundFx");
        Object.DontDestroyOnLoad(go);
        host = go.AddComponent<SoundHost>();

        voices = new AudioSource[Voices];
        for (int i = 0; i < Voices; i++)
        {
            AudioSource source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            voices[i] = source;
        }

        clips = new AudioClip[files.Length];
        for (int i = 0; i < files.Length; i++)
        {
            clips[i] = Resources.Load<AudioClip>("Audio/" + files[i]);
            if (clips[i] != null && clips[i].loadState == AudioDataLoadState.Unloaded) clips[i].LoadAudioData();
        }

        AudioSource music = go.AddComponent<AudioSource>();
        music.playOnAwake = false;
        music.spatialBlend = 0f;
        music.loop = true;
        music.volume = 0f;
        host.Init(music);

        lastPlayed = new float[files.Length];
        for (int i = 0; i < lastPlayed.Length; i++) lastPlayed[i] = -10f;
        return true;
    }

    class SoundHost : MonoBehaviour
    {
        AudioSource music;
        AudioClip pending;
        float target;

        public void Init(AudioSource source)
        {
            music = source;
        }

        public void SetMusic(AudioClip clip, float volume)
        {
            target = volume;
            if (music.clip != clip) pending = clip;
            else pending = null;
        }

        public void SetTarget(float volume)
        {
            target = volume;
        }

        void Update()
        {
            if (music == null) return;
            float dt = Time.unscaledDeltaTime;

            if (pending != null)
            {
                music.volume = Mathf.MoveTowards(music.volume, 0f, dt * 2f);
                if (music.volume <= 0.001f)
                {
                    music.clip = pending;
                    pending = null;
                    if (!Muted) music.Play();
                }
                return;
            }

            float goal = Muted ? 0f : target;
            music.volume = Mathf.MoveTowards(music.volume, goal, dt * 0.8f);

            if (!Muted && music.clip != null && !music.isPlaying) music.Play();
            if (Muted && music.isPlaying && music.volume <= 0.001f) music.Pause();
        }
    }
}
