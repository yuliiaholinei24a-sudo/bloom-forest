using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

public class DecorLife : MonoBehaviour
{
    const string SceneName = "MainArena";
    const string FolderName = "Decor_px";
    const float ArtPpu = 16.1f;
    const int OrderDecor = -5;
    const int OrderCritter = -4;
    const int OrderSway = -9;

    static bool hooked;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (!hooked)
        {
            hooked = true;
            SceneManager.sceneLoaded += (s, m) => Create(s);
        }
        Create(SceneManager.GetActiveScene());
    }

    static void Create(Scene scene)
    {
        if (scene.name != SceneName) return;
        if (FindAnyObjectByType<DecorLife>() != null) return;
        new GameObject("DecorLife").AddComponent<DecorLife>();
    }

    class Snail
    {
        public SpriteRenderer sr;
        public Sprite[] frames;
        public float x0, x1, y, speed, x, wait, fade = 1f;
        public float clock;
    }

    class Frog
    {
        public SpriteRenderer sr;
        public Sprite open, blink;
        public Vector2 pos;
        public float blinkTimer, blinkLeft, hopTimer, hopLeft;
    }

    const float HopTime = 0.35f;
    const float HopHeight = 0.18f;

    string dir;
    readonly Dictionary<string, Sprite> sprites = new Dictionary<string, Sprite>();
    readonly List<Snail> snails = new List<Snail>();
    readonly List<Frog> frogs = new List<Frog>();
    readonly List<SwayStrip> sways = new List<SwayStrip>();

    class SwayStrip
    {
        public SpriteRenderer sr;
        public Sprite[] frames;
        public float fps, clock;
    }
    readonly List<Texture2D> textures = new List<Texture2D>();

    void Start()
    {
        dir = Path.Combine(Application.streamingAssetsPath, FolderName);
        string list = Path.Combine(dir, "decor.txt");
        if (!File.Exists(list))
        {
            Debug.LogWarning("DecorLife: немає " + list + ", декор вимкнено.");
            enabled = false;
            return;
        }

        foreach (string raw in File.ReadAllLines(list))
        {
            string line = raw.Trim();
            int hash = line.IndexOf('#');
            if (hash >= 0) line = line.Substring(0, hash).Trim();
            if (line.Length == 0) continue;
            string[] p = line.Split(new[] { ' ', '\t' }, System.StringSplitOptions.RemoveEmptyEntries);

            if (p[0] == "item" && p.Length >= 6)
            {
                Sprite s = GetSprite(p[1]);
                if (s == null) continue;
                int order = p.Length >= 7 ? Mathf.RoundToInt(F(p[6])) : OrderDecor;
                SpriteRenderer sr = Spawn(p[1], s, F(p[2]), F(p[3]), F(p[4]), order);
                sr.flipX = p[5] == "1";
            }
            else if (p[0] == "snail" && p.Length >= 6)
            {
                Sprite a = GetSprite("snail_0"), b = GetSprite("snail_1");
                if (a == null || b == null) continue;
                Snail sn = new Snail();
                sn.frames = new[] { a, b };
                sn.x0 = F(p[1]); sn.x1 = F(p[2]); sn.y = F(p[3]); sn.speed = F(p[5]);
                sn.x = sn.x0;
                sn.sr = Spawn("Snail", a, sn.x, sn.y, F(p[4]), OrderCritter);
                sn.sr.flipX = p.Length >= 7 && p[6] == "1";
                snails.Add(sn);
            }
            else if (p[0] == "sway" && p.Length >= 7)
            {
                Sprite[] frames = LoadStrip(p[1], Mathf.RoundToInt(F(p[5])), F(p[4]));
                if (frames == null) continue;
                SwayStrip st = new SwayStrip();
                st.frames = frames;
                st.fps = Mathf.Max(1f, F(p[6]));
                st.clock = Random.value * frames.Length / st.fps;
                st.sr = Spawn(p[1], frames[0], F(p[2]), F(p[3]), 1f, OrderSway);
                sways.Add(st);
            }
            else if (p[0] == "frog" && p.Length >= 4)
            {
                Sprite a = GetSprite("frog_0"), b = GetSprite("frog_1");
                if (a == null || b == null) continue;
                Frog fr = new Frog();
                fr.open = a; fr.blink = b;
                fr.pos = new Vector2(F(p[1]), F(p[2]));
                fr.sr = Spawn("Frog", a, fr.pos.x, fr.pos.y, F(p[3]), OrderCritter);
                fr.blinkTimer = Random.Range(1.5f, 4f);
                fr.hopTimer = Random.Range(6f, 12f);
                frogs.Add(fr);
            }
        }
    }

    void Update()
    {
        float dt = Time.deltaTime;

        foreach (Snail s in snails)
        {
            s.clock += dt;
            if (s.wait > 0f)
            {
                s.wait -= dt;
                if (s.wait <= 0f) { s.x = s.x0; s.fade = 0f; }
                continue;
            }
            s.x += s.speed * dt;
            if (s.x >= s.x1)
            {
                s.fade -= dt;
                if (s.fade <= 0f) { s.fade = 0f; s.wait = Random.Range(3f, 6f); }
            }
            else if (s.fade < 1f) s.fade = Mathf.Min(1f, s.fade + dt);
            s.sr.sprite = s.frames[Mathf.FloorToInt(s.clock / 0.6f) % 2];
            s.sr.transform.position = new Vector3(s.x, s.y, 0f);
            s.sr.color = new Color(1f, 1f, 1f, s.fade);
        }

        foreach (SwayStrip st in sways)
        {
            st.clock += dt;
            st.sr.sprite = st.frames[Mathf.FloorToInt(st.clock * st.fps) % st.frames.Length];
        }

        foreach (Frog f in frogs)
        {
            if (f.blinkLeft > 0f)
            {
                f.blinkLeft -= dt;
                if (f.blinkLeft <= 0f) f.sr.sprite = f.open;
            }
            else
            {
                f.blinkTimer -= dt;
                if (f.blinkTimer <= 0f)
                {
                    f.sr.sprite = f.blink;
                    f.blinkLeft = 0.15f;
                    f.blinkTimer = Random.value < 0.25f ? 0.3f : Random.Range(2.5f, 5f);
                }
            }

            float oy = 0f;
            if (f.hopLeft > 0f)
            {
                f.hopLeft -= dt;
                float t = 1f - Mathf.Clamp01(f.hopLeft / HopTime);
                oy = HopHeight * 4f * t * (1f - t);
            }
            else
            {
                f.hopTimer -= dt;
                if (f.hopTimer <= 0f) { f.hopLeft = HopTime; f.hopTimer = Random.Range(8f, 15f); }
            }
            f.sr.transform.position = new Vector3(f.pos.x, f.pos.y + oy, 0f);
        }
    }

    SpriteRenderer Spawn(string name, Sprite sprite, float x, float y, float scale, int order)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(transform, false);
        go.transform.position = new Vector3(x, y, 0f);
        go.transform.localScale = new Vector3(scale, scale, 1f);
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sortingOrder = order;
        return sr;
    }

    Sprite GetSprite(string name)
    {
        Sprite s;
        if (sprites.TryGetValue(name, out s)) return s;
        string path = Path.Combine(dir, name + ".png");
        if (!File.Exists(path)) { Debug.LogWarning("DecorLife: немає картинки " + path); return null; }
        Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        if (!tex.LoadImage(File.ReadAllBytes(path), true)) { Destroy(tex); return null; }
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;
        textures.Add(tex);
        s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0f), ArtPpu, 0, SpriteMeshType.FullRect);
        sprites[name] = s;
        return s;
    }

    Sprite[] LoadStrip(string name, int count, float ppu)
    {
        string path = Path.Combine(dir, name + ".png");
        if (count < 1 || !File.Exists(path)) { Debug.LogWarning("DecorLife: немає картинки " + path); return null; }
        Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        if (!tex.LoadImage(File.ReadAllBytes(path), true)) { Destroy(tex); return null; }
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;
        textures.Add(tex);
        int w = tex.width / count;
        Sprite[] list = new Sprite[count];
        for (int i = 0; i < count; i++)
        {
            list[i] = Sprite.Create(tex, new Rect(i * w, 0, w, tex.height), new Vector2(0.5f, 0.5f), ppu, 0, SpriteMeshType.FullRect);
            sprites[name + "#" + i] = list[i];
        }
        return list;
    }

    static float F(string s)
    {
        return float.Parse(s, NumberStyles.Float, CultureInfo.InvariantCulture);
    }

    void OnDestroy()
    {
        foreach (Sprite s in sprites.Values) if (s != null) Destroy(s);
        foreach (Texture2D t in textures) if (t != null) Destroy(t);
    }
}
