using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

public class SquirrelWindow : MonoBehaviour
{
    const float OpenAfterThrow = 0.45f;
    const float BerrySpeed = 9f;
    const float MinFlight = 0.25f;
    const float MaxFlight = 0.7f;
    const float ArcHeight = 0.7f;
    const float BerrySize = 0.3f;
    const int BerryOrder = 860;

    static readonly Color Juice = new Color(0.86f, 0.08f, 0.2f, 1f);
    static readonly Color JuiceDark = new Color(0.55f, 0.04f, 0.12f, 1f);

    class Berry
    {
        public SpriteRenderer sr;
        public ITargetable target;
        public Vector2 start;
        public Vector2 end;
        public float age;
        public float flight;
        public float damage;
    }

    Tower tower;
    Transform anchor;
    SpriteRenderer windowOpen;
    Vector2 shotOffset;
    float until;
    float openTimer;
    readonly List<Berry> berries = new List<Berry>();
    Sprite openSprite;

    static Sprite berrySprite;
    static Sprite dropSprite;
    bool water;
    bool shroom;
    static Sprite shroomSprite;
    bool poison;
    static Sprite poisonSprite;
    static readonly Color Poison = new Color(0.72f, 0.45f, 0.95f, 1f);
    static readonly Color PoisonDark = new Color(0.42f, 0.22f, 0.62f, 1f);
    static readonly Color Shroom = new Color(0.62f, 0.38f, 0.58f, 1f);
    static readonly Color ShroomDark = new Color(0.36f, 0.22f, 0.34f, 1f);
    static readonly Color Water = new Color(0.45f, 0.78f, 0.95f, 1f);
    static readonly Color WaterDark = new Color(0.2f, 0.5f, 0.78f, 1f);

    public static SquirrelWindow TryAttach(Tower tower, SpriteRenderer layer, string folder)
    {
        if (tower == null || layer == null || string.IsNullOrEmpty(folder)) return null;
        string dir = Path.Combine(Application.streamingAssetsPath, folder);
        string info = Path.Combine(dir, "info.txt");
        string openPath = Path.Combine(dir, "open.png");
        if (!File.Exists(info) || !File.Exists(openPath)) return null;

        float ppu = 100f, sx = float.NaN, sy = float.NaN, until = 0f;
        bool isWater = false;
        bool isShroom = false;
        bool isPoison = false;
        Vector2 pivot = new Vector2(0.5f, 0.5f);
        foreach (string line in File.ReadAllLines(info))
        {
            int eq = line.IndexOf('=');
            if (eq <= 0) continue;
            string key = line.Substring(0, eq).Trim();
            float value;
            if (!float.TryParse(line.Substring(eq + 1).Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out value)) continue;
            if (key == "ppu") ppu = Mathf.Max(1f, value);
            else if (key == "pivotx") pivot.x = value;
            else if (key == "pivoty") pivot.y = value;
            else if (key == "shotx") sx = value;
            else if (key == "shoty") sy = value;
            else if (key == "openuntil") until = value;
            else if (key == "water") isWater = value > 0.5f;
            else if (key == "shroom") isShroom = value > 0.5f;
            else if (key == "poison") isPoison = value > 0.5f;
        }
        if (float.IsNaN(sx) || float.IsNaN(sy)) return null;

        Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        if (!tex.LoadImage(File.ReadAllBytes(openPath), true)) { Destroy(tex); return null; }
        tex.name = "squirrel_window";
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;

        SquirrelWindow sw = tower.gameObject.AddComponent<SquirrelWindow>();
        sw.tower = tower;
        sw.anchor = layer.transform;
        sw.shotOffset = new Vector2(sx / ppu, sy / ppu);
        sw.until = until;
        sw.water = isWater;
        sw.shroom = isShroom;
        sw.poison = isPoison;
        sw.openSprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), pivot, ppu, 0, SpriteMeshType.FullRect);

        GameObject go = new GameObject("SquirrelWindow");
        go.transform.SetParent(layer.transform, false);
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sw.openSprite;
        sr.sharedMaterial = layer.sharedMaterial;
        sr.sortingLayerID = layer.sortingLayerID;
        sr.sortingOrder = layer.sortingOrder + 2;
        sr.flipX = layer.flipX;
        sr.enabled = false;
        sw.windowOpen = sr;
        return sw;
    }

    bool WindowWhole
    {
        get { return tower != null && !tower.IsDead && tower.Health != null && tower.Health.Fraction > until; }
    }

    public void OnAttackStart()
    {
        openTimer = Mathf.Max(openTimer, OpenAfterThrow + 0.2f);
    }

    public void Throw(ITargetable target, float damage)
    {
        if (target == null) return;
        openTimer = Mathf.Max(openTimer, OpenAfterThrow);

        Vector2 start = anchor != null ? (Vector2)anchor.TransformPoint(shotOffset) : (Vector2)transform.position;
        Vector2 end = target.Position;

        GameObject go = new GameObject("Berry");
        go.transform.SetParent(transform, true);
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = water ? (poison ? GetPoisonSprite() : GetDropSprite()) : shroom ? GetShroomSprite() : GetBerrySprite();
        sr.sortingOrder = BerryOrder;
        go.transform.position = new Vector3(start.x, start.y, 0f);
        go.transform.localScale = Vector3.one * BerrySize;

        Berry b = new Berry();
        b.sr = sr;
        b.target = target;
        b.start = start;
        b.end = end;
        b.damage = damage;
        b.flight = Mathf.Clamp(Vector2.Distance(start, end) / BerrySpeed, MinFlight, MaxFlight);
        berries.Add(b);
    }

    void Update()
    {
        float dt = Time.deltaTime;

        openTimer = Mathf.Max(0f, openTimer - dt);
        if (windowOpen != null)
        {
            bool show = openTimer > 0f && WindowWhole;
            if (windowOpen.enabled != show) windowOpen.enabled = show;
            if (show)
            {
                float d = tower.Health != null ? 1f - tower.Health.Fraction : 0f;
                float k = Mathf.Lerp(1f, 0.72f, d);
                windowOpen.color = new Color(k, k * 0.98f, k * 0.96f, 1f);
            }
        }

        for (int i = berries.Count - 1; i >= 0; i--)
        {
            Berry b = berries[i];
            if (b.sr == null) { berries.RemoveAt(i); continue; }

            if (b.target != null && !b.target.IsDead) b.end = b.target.Position;

            b.age += dt;
            float t = Mathf.Clamp01(b.age / b.flight);
            Vector2 p = Vector2.Lerp(b.start, b.end, t);
            p.y += ArcHeight * 4f * t * (1f - t);
            b.sr.transform.position = new Vector3(p.x, p.y, 0f);
            if (!water) b.sr.transform.Rotate(0f, 0f, -540f * dt);

            if (t >= 1f)
            {
                if (b.target != null && !b.target.IsDead) b.target.TakeDamage(b.damage);
                Splash(p, water && !poison, shroom, poison);
                Destroy(b.sr.gameObject);
                berries.RemoveAt(i);
            }
        }
    }

    static void Splash(Vector2 p, bool water, bool shroom, bool poison)
    {
        Color main = poison ? Poison : water ? Water : shroom ? Shroom : Juice;
        Color dark = poison ? PoisonDark : water ? WaterDark : shroom ? ShroomDark : JuiceDark;
        PixelFx.Puff(p, dark, 0.38f, 0.5f);
        PixelFx.Burst(p, main, 8, 2.4f, 0.11f, 0.35f);
        for (int i = 0; i < 7; i++)
        {
            Vector2 v = new Vector2(Random.Range(-1.6f, 1.6f), Random.Range(1.2f, 3.2f));
            Color c = Random.value < 0.6f ? main : dark;
            PixelFx.Debris(p, c, Random.Range(0.07f, 0.12f), Random.Range(0.45f, 0.7f), v, false);
        }
    }

    static Sprite GetBerrySprite()
    {
        if (berrySprite != null) return berrySprite;
        string[] rows =
        {
            "....gg..",
            "...g....",
            "..RRRR..",
            ".RrwRRR.",
            ".RrRRRR.",
            ".RRRRRd.",
            "..RRdd..",
            "........",
        };
        Color outline = new Color(0.36f, 0.04f, 0.1f);
        Color body = new Color(0.86f, 0.1f, 0.2f);
        Color light = new Color(1f, 0.45f, 0.5f);
        Color white = new Color(1f, 0.9f, 0.9f);
        Color shade = new Color(0.6f, 0.05f, 0.14f);
        Color leaf = new Color(0.36f, 0.6f, 0.22f);
        const int N = 8;
        Texture2D tex = new Texture2D(N, N, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;
        Color[] px = new Color[N * N];
        for (int y = 0; y < N; y++)
        {
            string row = rows[N - 1 - y];
            for (int x = 0; x < N; x++)
            {
                char ch = row[x];
                Color c = Color.clear;
                if (ch == 'R') c = body;
                else if (ch == 'r') c = light;
                else if (ch == 'w') c = white;
                else if (ch == 'd') c = shade;
                else if (ch == 'g') c = leaf;
                px[y * N + x] = c;
            }
        }
        Color[] outlined = (Color[])px.Clone();
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                if (px[y * N + x].a > 0f) continue;
                bool near = false;
                for (int k = 0; k < 4 && !near; k++)
                {
                    int nx = x + (k == 0 ? 1 : k == 1 ? -1 : 0), ny = y + (k == 2 ? 1 : k == 3 ? -1 : 0);
                    if (nx < 0 || ny < 0 || nx >= N || ny >= N) continue;
                    Color n = px[ny * N + nx];
                    if (n.a > 0f && n != leaf) near = true;
                }
                if (near) outlined[y * N + x] = outline;
            }
        tex.SetPixels(outlined);
        tex.Apply();
        berrySprite = Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), N, 0, SpriteMeshType.FullRect);
        return berrySprite;
    }

    void OnDestroy()
    {
        foreach (Berry b in berries) if (b.sr != null) Destroy(b.sr.gameObject);
        berries.Clear();
        if (openSprite != null)
        {
            Texture2D tex = openSprite.texture;
            Destroy(openSprite);
            if (tex != null) Destroy(tex);
        }
    }

    static Sprite GetDropSprite()
    {
        if (dropSprite != null) return dropSprite;
        dropSprite = MakeDrop(new Color(0.16f, 0.36f, 0.6f), Water, WaterDark);
        return dropSprite;
    }

    static Sprite GetPoisonSprite()
    {
        if (poisonSprite != null) return poisonSprite;
        poisonSprite = MakeDrop(new Color(0.26f, 0.12f, 0.4f), Poison, PoisonDark);
        return poisonSprite;
    }

    static Sprite MakeDrop(Color outline, Color body, Color shade)
    {
        string[] rows =
        {
            "...O....",
            "..OBO...",
            "..OwBO..",
            ".OBwBBO.",
            ".OBBBdO.",
            ".OBBddO.",
            "..OddO..",
            "...OO...",
        };
        Color white = new Color(0.93f, 0.98f, 1f);
        const int N = 8;
        Texture2D tex = new Texture2D(N, N, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;
        Color[] px = new Color[N * N];
        for (int y = 0; y < N; y++)
        {
            string row = rows[N - 1 - y];
            for (int x = 0; x < N; x++)
            {
                char ch = row[x];
                Color c = Color.clear;
                if (ch == 'O') c = outline;
                else if (ch == 'B') c = body;
                else if (ch == 'w') c = white;
                else if (ch == 'd') c = shade;
                px[y * N + x] = c;
            }
        }
        tex.SetPixels(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), N, 0, SpriteMeshType.FullRect);
    }

    static Sprite GetShroomSprite()
    {
        if (shroomSprite != null) return shroomSprite;
        string[] rows =
        {
            "..OOOO..",
            ".OMwMMO.",
            "OMMMMwMO",
            "OMwMMMdO",
            ".OddddO.",
            "..OcsO..",
            "..OccO..",
            "...OO...",
        };
        Color outline = new Color(0.26f, 0.14f, 0.24f);
        Color white = new Color(0.95f, 0.9f, 0.93f);
        Color cream = new Color(0.93f, 0.88f, 0.78f);
        Color creamDark = new Color(0.75f, 0.68f, 0.6f);
        const int N = 8;
        Texture2D tex = new Texture2D(N, N, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;
        Color[] px = new Color[N * N];
        for (int y = 0; y < N; y++)
        {
            string row = rows[N - 1 - y];
            for (int x = 0; x < N; x++)
            {
                char ch = row[x];
                Color c = Color.clear;
                if (ch == 'O') c = outline;
                else if (ch == 'M') c = Shroom;
                else if (ch == 'd') c = ShroomDark;
                else if (ch == 'w') c = white;
                else if (ch == 'c') c = cream;
                else if (ch == 's') c = creamDark;
                px[y * N + x] = c;
            }
        }
        tex.SetPixels(px);
        tex.Apply();
        shroomSprite = Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), N, 0, SpriteMeshType.FullRect);
        return shroomSprite;
    }
}
