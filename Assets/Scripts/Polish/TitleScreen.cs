using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;
using UnityEngine.UI;

public class TitleScreen : MonoBehaviour
{
    const float BgW = 1344f;
    const float BgH = 756f;

    const float BridgeFeetY = 557f;
    const float WalkSpeed = 0.06f;
    const float WalkFps = 7f;
    const float WalkSaturation = 1.3f;
    const float WalkContrast = 1.12f;
    const float WalkGap = 0.016f;
    static readonly string[] WalkerDirs = { "Puff", "Prickles", "Buzz", "Sprout" };
    static readonly float[] WalkerHeights = { 0.162f, 0.13f, 0.097f, 0.142f };
    static readonly float[] WalkerLift = { 0f, 0f, 45f, 0f };

    const float FrogX = 905f;
    const float FrogFeetY = 554f;
    const float FrogScale = 2.6f;
    const float HopTime = 0.35f;
    const float HopHeight = 10f;

    const int ButterflyCount = 8;
    const float ButterflyScale = 1.4f;
    static readonly Rect ButterflyArea = new Rect(40f, 190f, 560f, 330f);
    const int FireflyCount = 22;
    static readonly Rect FireflyArea = new Rect(720f, 170f, 600f, 370f);

    System.Action onStart;
    RectTransform stage;
    RectTransform px;
    float clock;

    class Sway { public Image image; public Sprite[] frames; public float fps; }
    class Lily { public RectTransform rt; public Vector2 home; public float p1, p2, sp; }
    class Spark { public Image image; public float phase, speed; }
    class Walker { public RectTransform rt; public Image image; public Sprite[] frames; public float scale, offset, lift, phase; }
    class Fly { public RectTransform rt; public Image image; public Sprite[] frames; public Vector2 center; public Vector3 fx, fy, ax, ay; public float[] p; }
    class Firefly { public RectTransform rt; public Image image; public Vector2 home; public float ax, ay, fx, fy, phase, period, offset; }

    readonly List<Sway> sways = new List<Sway>();
    readonly List<Lily> lilies = new List<Lily>();
    readonly List<Spark> sparks = new List<Spark>();
    readonly List<Walker> walkers = new List<Walker>();
    readonly List<Fly> flies = new List<Fly>();
    readonly List<Firefly> fireflies = new List<Firefly>();
    float columnWidth;

    Image glow, rays, tap;
    RectTransform title;
    float titleY;
    RectTransform frog;
    Image frogImage;
    Sprite frogOpen, frogBlink;
    float frogBlinkTimer = 2f, frogBlinkLeft, frogHopTimer = 5f, frogHopLeft;

    static string Dir { get { return Path.Combine(Application.streamingAssetsPath, "TitleScreen"); } }

    public static bool TryBuild(RectTransform parent, System.Action onStart)
    {
        string manifest = Path.Combine(Dir, "title.txt");
        if (!File.Exists(manifest) || !File.Exists(Path.Combine(Dir, "plate.png"))) return false;

        GameObject go = new GameObject("TitleScreen", typeof(RectTransform));
        go.transform.SetParent(parent, false);
        TitleScreen ts = go.AddComponent<TitleScreen>();
        ts.onStart = onStart;
        ts.Build((RectTransform)go.transform, File.ReadAllLines(manifest));
        return true;
    }

    void Build(RectTransform root, string[] manifest)
    {
        Stretch(root);

        Image plate = root.gameObject.AddComponent<Image>();
        plate.sprite = LoadSprite(Path.Combine(Dir, "plate.png"), FilterMode.Point);
        plate.raycastTarget = true;
        stage = root;
        AspectRatioFitter fit = root.gameObject.AddComponent<AspectRatioFitter>();
        fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        fit.aspectRatio = BgW / BgH;
        Button button = root.gameObject.AddComponent<Button>();
        button.transition = Selectable.Transition.None;
        button.onClick.AddListener(() => { if (onStart != null) onStart(); });

        px = NewRect("Pixels", root);
        px.anchorMin = px.anchorMax = new Vector2(0.5f, 0.5f);
        px.pivot = new Vector2(0.5f, 0.5f);
        px.sizeDelta = new Vector2(BgW, BgH);

        List<string[]> lines = new List<string[]>();
        foreach (string raw in manifest)
        {
            string line = raw.Trim();
            if (line.Length == 0 || line.StartsWith("#")) continue;
            lines.Add(line.Split(new[] { ' ', '\t' }, System.StringSplitOptions.RemoveEmptyEntries));
        }

        foreach (string[] p in lines)
        {
            if (p[0] == "sway" && p.Length >= 6)
            {
                int n = Mathf.RoundToInt(F(p[4]));
                Sprite[] frames = new Sprite[n];
                for (int i = 0; i < n; i++) frames[i] = LoadSprite(Path.Combine(Dir, p[1] + "_" + i.ToString("00") + ".png"), FilterMode.Point);
                if (frames[0] == null) continue;
                Sway s = new Sway();
                s.frames = frames;
                s.fps = F(p[5]);
                s.image = Place(p[1], frames[0], F(p[2]), F(p[3]), 1f);
                sways.Add(s);
            }
            else if (p[0] == "lily" && p.Length >= 4)
            {
                Sprite sp = LoadSprite(Path.Combine(Dir, p[1] + ".png"), FilterMode.Point);
                if (sp == null) continue;
                Lily l = new Lily();
                l.rt = Place(p[1], sp, F(p[2]), F(p[3]), 1f).rectTransform;
                l.home = l.rt.anchoredPosition;
                l.p1 = Random.Range(0f, 6.28f); l.p2 = Random.Range(0f, 6.28f); l.sp = Random.Range(0.45f, 0.8f);
                lilies.Add(l);
            }
            else if (p[0] == "spark" && p.Length >= 5)
            {
                Image im = NewImage("Spark", px, null);
                Pin(im.rectTransform, F(p[1]), F(p[2]), new Vector2(2f, 1f));
                im.color = new Color(0.92f, 0.98f, 1f, 0f);
                Spark s = new Spark(); s.image = im; s.phase = F(p[3]); s.speed = F(p[4]);
                sparks.Add(s);
            }
        }

        foreach (string[] p in lines)
        {
            if (p[0] == "glow") glow = Place("Glow", LoadSprite(Path.Combine(Dir, p[1] + ".png"), FilterMode.Bilinear), F(p[2]), F(p[3]), 1f);
            else if (p[0] == "rays") rays = Place("Rays", LoadSprite(Path.Combine(Dir, p[1] + ".png"), FilterMode.Bilinear), F(p[2]), F(p[3]), 1f);
        }

        BuildFrog();
        BuildWalkers();
        BuildButterflies();
        BuildFireflies();

        foreach (string[] p in lines)
        {
            if (p[0] == "title")
            {
                title = Place("Title", LoadSprite(Path.Combine(Dir, p[1] + ".png"), FilterMode.Point), F(p[2]), F(p[3]), 1f).rectTransform;
                titleY = title.anchoredPosition.y;
            }
            else if (p[0] == "tap") tap = Place("TapToStart", LoadSprite(Path.Combine(Dir, p[1] + ".png"), FilterMode.Point), F(p[2]), F(p[3]), 1f);
        }
    }

    void BuildFrog()
    {
        string decor = Path.Combine(Application.streamingAssetsPath, "Decor_px");
        frogOpen = LoadSprite(Path.Combine(decor, "frog_0.png"), FilterMode.Point);
        frogBlink = LoadSprite(Path.Combine(decor, "frog_1.png"), FilterMode.Point);
        if (frogOpen == null) return;
        if (frogBlink == null) frogBlink = frogOpen;
        float w = frogOpen.rect.width * FrogScale, h = frogOpen.rect.height * FrogScale;
        frogImage = Place("Frog", frogOpen, FrogX - w * 0.5f, FrogFeetY - h, FrogScale);
        frog = frogImage.rectTransform;
        frogHopTimer = Random.Range(4f, 8f);
    }

    void BuildWalkers()
    {
        float offset = 0f;
        for (int i = 0; i < WalkerDirs.Length; i++)
        {
            float scale;
            Sprite[] frames = LoadWalkFrames(WalkerDirs[i], WalkerHeights[i] * BgH, out scale);
            if (frames == null) continue;

            Image im = NewImage("Walker_" + WalkerDirs[i], px, frames[0]);
            RectTransform rt = im.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.sizeDelta = frames[0].rect.size * scale;

            Walker w = new Walker();
            w.rt = rt; w.image = im; w.frames = frames; w.scale = scale;
            w.lift = WalkerLift[i]; w.phase = i * 0.37f;
            float width = frames[0].rect.width * scale / BgW;
            w.offset = offset + width * 0.5f;
            offset += width + WalkGap;
            walkers.Add(w);
        }
        columnWidth = offset;
    }

    void BuildButterflies()
    {
        string amb = Path.Combine(Application.streamingAssetsPath, "Ambient_px");
        string[] colors = { "yellow", "pink", "blue", "yellow", "pink", "yellow", "blue", "pink" };
        for (int i = 0; i < ButterflyCount; i++)
        {
            string c = colors[i % colors.Length];
            Sprite[] frames = new Sprite[3];
            for (int k = 0; k < 3; k++) frames[k] = LoadSprite(Path.Combine(amb, "bfly_" + c + "_" + k + ".png"), FilterMode.Point);
            if (frames[0] == null) continue;
            for (int k = 1; k < 3; k++) if (frames[k] == null) frames[k] = frames[0];

            Image im = NewImage("Butterfly", px, frames[0]);
            im.rectTransform.anchorMin = im.rectTransform.anchorMax = new Vector2(0f, 1f);
            im.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            im.rectTransform.sizeDelta = frames[0].rect.size * ButterflyScale;

            Fly f = new Fly();
            f.rt = im.rectTransform; f.image = im; f.frames = frames;
            f.center = new Vector2(Random.Range(ButterflyArea.xMin + 120f, ButterflyArea.xMax - 120f), Random.Range(ButterflyArea.yMin + 60f, ButterflyArea.yMax - 60f));
            f.fx = new Vector3(Random.Range(0.05f, 0.12f), Random.Range(0.05f, 0.12f), Random.Range(0.05f, 0.12f));
            f.fy = new Vector3(Random.Range(0.06f, 0.15f), Random.Range(0.06f, 0.15f), Random.Range(0.06f, 0.15f));
            f.ax = new Vector3(Random.Range(25f, 75f), Random.Range(25f, 75f), Random.Range(25f, 75f));
            f.ay = new Vector3(Random.Range(15f, 45f), Random.Range(15f, 45f), Random.Range(15f, 45f));
            f.p = new float[6];
            for (int k = 0; k < 6; k++) f.p[k] = Random.Range(0f, 6.28f);
            flies.Add(f);
        }
    }

    void BuildFireflies()
    {
        const int size = 9;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;
        Color core = new Color(0.91f, 1f, 0.59f, 1f);
        Color halo = new Color(0.71f, 0.94f, 0.43f, 1f);
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float r = Mathf.Sqrt((x - 4) * (x - 4) + (y - 4) * (y - 4));
                Color c = new Color(0f, 0f, 0f, 0f);
                if (r < 0.1f) c = core;
                else if (r <= 1.01f) { c = core; c.a = 0.8f; }
                else if (r <= 1.5f) { c = halo; c.a = 0.45f; }
                else if (r <= 4.3f) { c = halo; c.a = 0.32f * (1f - r / 4.6f); }
                tex.SetPixel(x, y, c);
            }
        tex.Apply();
        Sprite sprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);

        for (int i = 0; i < FireflyCount; i++)
        {
            Image im = NewImage("Firefly", px, sprite);
            im.rectTransform.anchorMin = im.rectTransform.anchorMax = new Vector2(0f, 1f);
            im.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            im.rectTransform.sizeDelta = new Vector2(27f, 27f);
            Firefly f = new Firefly();
            f.rt = im.rectTransform; f.image = im;
            f.home = new Vector2(Random.Range(FireflyArea.xMin, FireflyArea.xMax), Random.Range(FireflyArea.yMin, FireflyArea.yMax));
            f.ax = Random.Range(12f, 30f); f.ay = Random.Range(10f, 22f);
            f.fx = Random.Range(0.07f, 0.16f); f.fy = Random.Range(0.09f, 0.2f);
            f.phase = Random.Range(0f, 9f); f.period = Random.Range(2.6f, 4.5f); f.offset = Random.Range(0f, 5f);
            fireflies.Add(f);
        }
    }

    void Update()
    {
        if (stage == null) return;
        float dt = Time.unscaledDeltaTime;
        clock += dt;
        float t = clock;

        float k = stage.rect.width / BgW;
        if (k > 0.01f) px.localScale = new Vector3(k, k, 1f);

        foreach (Sway s in sways) s.image.sprite = s.frames[Mathf.FloorToInt(t * s.fps) % s.frames.Length];

        foreach (Lily l in lilies)
        {
            float dx = Mathf.Round(1.6f * Mathf.Sin(t * l.sp + l.p1));
            float dy = Mathf.Round(0.9f * Mathf.Sin(t * l.sp * 1.3f + l.p2));
            l.rt.anchoredPosition = l.home + new Vector2(dx, -dy);
        }

        foreach (Spark s in sparks)
        {
            float v = Mathf.Sin(t * s.speed + s.phase);
            Color c = s.image.color;
            c.a = v > 0.75f ? (v - 0.75f) / 0.25f : 0f;
            s.image.color = c;
        }

        if (glow != null) glow.color = new Color(1f, 1f, 1f, 0.35f + 0.3f * Mathf.Sin(t * 2f));
        if (rays != null) rays.color = new Color(1f, 1f, 1f, 0.10f + 0.07f * Mathf.Sin(t * 1.1f));

        UpdateFrog(dt);
        UpdateWalkers(t);
        UpdateButterflies(t);
        UpdateFireflies(t);

        if (title != null) title.anchoredPosition = new Vector2(title.anchoredPosition.x, titleY - Mathf.Round(4f * Mathf.Sin(t * 2f * Mathf.PI / 4f)));
        if (tap != null) tap.color = new Color(1f, 1f, 1f, 0.4f + 0.6f * (0.5f + 0.5f * Mathf.Sin(t * 2f * Mathf.PI / 1.6f)));
    }

    void UpdateFrog(float dt)
    {
        if (frog == null) return;
        if (frogBlinkLeft > 0f)
        {
            frogBlinkLeft -= dt;
            if (frogBlinkLeft <= 0f) frogImage.sprite = frogOpen;
        }
        else
        {
            frogBlinkTimer -= dt;
            if (frogBlinkTimer <= 0f)
            {
                frogImage.sprite = frogBlink;
                frogBlinkLeft = 0.15f;
                frogBlinkTimer = Random.value < 0.25f ? 0.3f : Random.Range(2.5f, 5f);
            }
        }

        float oy = 0f;
        if (frogHopLeft > 0f)
        {
            frogHopLeft -= dt;
            float u = 1f - Mathf.Clamp01(frogHopLeft / HopTime);
            oy = HopHeight * 4f * u * (1f - u);
        }
        else
        {
            frogHopTimer -= dt;
            if (frogHopTimer <= 0f) { frogHopLeft = HopTime; frogHopTimer = Random.Range(8f, 15f); }
        }
        float w = frog.sizeDelta.x, h = frog.sizeDelta.y;
        frog.anchoredPosition = new Vector2(Mathf.Round(FrogX - w * 0.5f), -Mathf.Round(FrogFeetY - h - oy));
    }

    void UpdateWalkers(float t)
    {
        if (walkers.Count == 0) return;
        float span = 1f + columnWidth + 0.1f;
        float head = Mathf.Repeat(t * WalkSpeed, span) - 0.05f;
        int frame = Mathf.FloorToInt(t * WalkFps);
        for (int i = 0; i < walkers.Count; i++)
        {
            Walker w = walkers[i];
            Sprite s = w.frames[(frame + i) % w.frames.Length];
            if (w.image.sprite != s) w.image.sprite = s;
            float x = (head - w.offset) * BgW;
            float y = BridgeFeetY - w.lift;
            if (w.lift > 0f) y += Mathf.Sin(t * 3f + w.phase) * 3f;
            w.rt.anchoredPosition = new Vector2(Mathf.Round(x), -Mathf.Round(y));
        }
    }

    Vector2 FlyPos(Fly f, float t)
    {
        float x = f.center.x + f.ax.x * Mathf.Sin(t * f.fx.x * 6.28f + f.p[0]) + f.ax.y * Mathf.Sin(t * f.fx.y * 6.28f + f.p[1]) + f.ax.z * Mathf.Sin(t * f.fx.z * 6.28f + f.p[2]);
        float y = f.center.y + f.ay.x * Mathf.Sin(t * f.fy.x * 6.28f + f.p[3]) + f.ay.y * Mathf.Sin(t * f.fy.y * 6.28f + f.p[4]) + f.ay.z * Mathf.Sin(t * f.fy.z * 6.28f + f.p[5])
                  + 4f * Mathf.Sin(t * 11f + f.p[0]);
        return new Vector2(Mathf.Clamp(x, ButterflyArea.xMin, ButterflyArea.xMax), Mathf.Clamp(y, ButterflyArea.yMin, ButterflyArea.yMax));
    }

    void UpdateButterflies(float t)
    {
        foreach (Fly f in flies)
        {
            Vector2 pos = FlyPos(f, t);
            Vector2 before = FlyPos(f, t - 0.05f);
            f.image.sprite = f.frames[Mathf.FloorToInt(t * 12f + f.p[1] * 3f) % f.frames.Length];
            float sx = pos.x < before.x ? -1f : 1f;
            f.rt.localScale = new Vector3(sx, 1f, 1f);
            f.rt.anchoredPosition = new Vector2(Mathf.Round(pos.x), -Mathf.Round(pos.y));
        }
    }

    void UpdateFireflies(float t)
    {
        foreach (Firefly f in fireflies)
        {
            float x = f.home.x + f.ax * Mathf.Sin(t * f.fx * 6.28f + f.phase) + 9f * Mathf.Sin(t * 0.9f + f.phase * 2f);
            float y = f.home.y + f.ay * Mathf.Sin(t * f.fy * 6.28f + f.phase * 1.7f);
            float u = ((t + f.offset) % f.period) / f.period;
            float a = u < 0.72f ? Mathf.Pow(Mathf.Max(0f, Mathf.Sin(u * Mathf.PI * 1.4f)), 1.5f) : 0f;
            f.image.enabled = a > 0.02f;
            f.image.color = new Color(1f, 1f, 1f, a);
            f.rt.anchoredPosition = new Vector2(Mathf.Round(x / 3f) * 3f, -Mathf.Round(y / 3f) * 3f);
        }
    }

    static float F(string s) { return float.Parse(s, CultureInfo.InvariantCulture); }

    static RectTransform NewRect(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
    }

    static Image NewImage(string name, Transform parent, Sprite sprite)
    {
        RectTransform rt = NewRect(name, parent);
        Image im = rt.gameObject.AddComponent<Image>();
        im.sprite = sprite;
        im.raycastTarget = false;
        return im;
    }

    Image Place(string name, Sprite sprite, float x, float y, float scale)
    {
        Image im = NewImage(name, px, sprite);
        RectTransform rt = im.rectTransform;
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.sizeDelta = sprite != null ? sprite.rect.size * scale : Vector2.zero;
        rt.anchoredPosition = new Vector2(x, -y);
        return im;
    }

    static void Pin(RectTransform rt, float x, float y, Vector2 size)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.sizeDelta = size;
        rt.anchoredPosition = new Vector2(x, -y);
    }

    static Sprite LoadSprite(string path, FilterMode filter, bool mips = false)
    {
        if (!File.Exists(path)) return null;
        Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, mips);
        if (!tex.LoadImage(File.ReadAllBytes(path), false)) { Destroy(tex); return null; }
        tex.filterMode = filter;
        tex.wrapMode = TextureWrapMode.Clamp;
        return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
    }

    static void Punch(Color32[] p)
    {
        for (int i = 0; i < p.Length; i++)
        {
            if (p[i].a == 0) continue;
            float r = p[i].r / 255f, g = p[i].g / 255f, b = p[i].b / 255f;
            float l = 0.299f * r + 0.587f * g + 0.114f * b;
            r = l + (r - l) * WalkSaturation; g = l + (g - l) * WalkSaturation; b = l + (b - l) * WalkSaturation;
            r = 0.5f + (r - 0.5f) * WalkContrast; g = 0.5f + (g - 0.5f) * WalkContrast; b = 0.5f + (b - 0.5f) * WalkContrast;
            p[i].r = (byte)Mathf.Clamp(Mathf.RoundToInt(r * 255f), 0, 255);
            p[i].g = (byte)Mathf.Clamp(Mathf.RoundToInt(g * 255f), 0, 255);
            p[i].b = (byte)Mathf.Clamp(Mathf.RoundToInt(b * 255f), 0, 255);
        }
    }

    static Sprite[] LoadWalkFrames(string dir, float heightPx, out float scale)
    {
        scale = 1f;
        string folder = Path.Combine(Application.streamingAssetsPath, dir);
        List<Texture2D> texs = new List<Texture2D>();
        int top = 0, bottom = int.MaxValue, left = int.MaxValue, right = 0;
        for (int i = 0; i < 32; i++)
        {
            string path = Path.Combine(folder, "move_" + i + ".png");
            if (!File.Exists(path)) break;
            Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, true);
            if (!tex.LoadImage(File.ReadAllBytes(path), false)) { Destroy(tex); break; }
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;
            texs.Add(tex);
            Color32[] p = tex.GetPixels32();
            int w = tex.width, h = tex.height;
            Punch(p);
            tex.SetPixels32(p);
            tex.Apply(true);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    if (p[y * w + x].a < 40) continue;
                    if (y < bottom) bottom = y;
                    if (y > top) top = y;
                    if (x < left) left = x;
                    if (x > right) right = x;
                }
        }
        if (texs.Count == 0 || bottom == int.MaxValue) return null;

        Rect r = new Rect(left, bottom, right - left + 1, top - bottom + 1);
        scale = heightPx / r.height;
        Sprite[] frames = new Sprite[texs.Count];
        for (int i = 0; i < texs.Count; i++) frames[i] = Sprite.Create(texs[i], r, new Vector2(0.5f, 0f), 100f, 0, SpriteMeshType.FullRect);
        return frames;
    }
}
