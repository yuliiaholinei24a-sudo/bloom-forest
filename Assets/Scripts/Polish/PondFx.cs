using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class PondFx
{
    readonly PondPanel panel;
    readonly RectTransform root;
    readonly CardView[] slots;

    const int RingFrames = 10;
    Sprite[] padRings;
    Sprite[] smallRings;
    Sprite[] stoneRings;

    class Ripple { public Image img; public Sprite[] frames; public Vector2 at; public float start, dur, strength; }
    readonly List<Ripple> ripples = new List<Ripple>();
    readonly List<Image> ripplePool = new List<Image>();
    float[] nextIdle;
    bool[] wasLifted;
    bool[] wasActive;

    class Bit { public RectTransform rt; public Image img; public Vector2 from, vel; public float start, dur, alpha; public Vector2 size; public float gravity; }
    readonly List<Bit> bits = new List<Bit>();
    readonly List<Bit> bitPool = new List<Bit>();
    static readonly Vector4[] Falls = { new Vector4(1235f, 1140f, 1280f, 1188f), new Vector4(1409f, 1140f, 1442f, 1188f) };
    float nextDrop, nextSplash, nextGlint;

    Image frog;
    Vector2 frogFeet;
    float frogNext, frogStart = -10f;
    const float Crouch = 0.14f, Air = 0.46f, Land = 0.16f;

    readonly List<PondWind> winds = new List<PondWind>();

    struct PropDef
    {
        public string file; public int kind; public Vector2 topLeft, pivot;
        public PropDef(string file, int kind, float left, float top, float px, float py)
        { this.file = file; this.kind = kind; topLeft = new Vector2(left, top); pivot = new Vector2(px, py); }
    }
    const int Reed = 0, Butterfly = 1, Mushroom = 2;
    static readonly PropDef[] PropDefs =
    {
        new PropDef("pond_reed1", 0, 7f, 1260f, 20f, 1345f),
        new PropDef("pond_reed2", 0, 523f, 1362f, 545f, 1432f),
        new PropDef("pond_reed3", 0, 597f, 1381f, 601f, 1440f),
        new PropDef("pond_reed4", 0, 2192f, 1459f, 2200f, 1518f),
        new PropDef("pond_reed5", 0, 2217f, 1431f, 2226f, 1518f),
        new PropDef("pond_reed6", 0, 2647f, 1201f, 2660f, 1292f),
        new PropDef("pond_reed7", 0, 2670f, 1186f, 2681f, 1300f),
        new PropDef("pond_butterfly", 1, 127f, 1423f, 156f, 1450f),
        new PropDef("pond_mush1", 2, 2555f, 1418f, 2598f, 1519f),
        new PropDef("pond_mush2", 2, 2503f, 1469f, 2530f, 1519f),
        new PropDef("pond_mush3", 2, 2397f, 1485f, 2420f, 1519f),
    };
    class Prop { public Image img; public PropDef def; public float phase; }
    readonly List<Prop> props = new List<Prop>();
    float nextSpore;

    readonly System.Random rnd = new System.Random(11);
    float R(float a, float b) { return a + (float)rnd.NextDouble() * (b - a); }

    public PondFx(PondPanel panel, RectTransform parent, CardView[] slots)
    {
        this.panel = panel;
        this.slots = slots;
        root = UiKit.Rect("PondFx", parent);
        UiKit.Stretch(root);
        root.SetAsFirstSibling();

        padRings = MakeRings(172f, 72f, 220f, 94f, 2, 22, new Color32(0xC6, 0xF2, 0xEC, 0xFF));
        smallRings = MakeRings(8f, 3f, 26f, 8f, 2, 9, new Color32(0xD8, 0xFA, 0xF4, 0xFF));
        stoneRings = MakeRings(80f, 22f, 108f, 32f, 2, 16, new Color32(0xB8, 0xE0, 0xF0, 0xFF));

        int n = slots != null ? slots.Length : 0;
        nextIdle = new float[n];
        wasLifted = new bool[n];
        wasActive = new bool[n];
        for (int i = 0; i < n; i++) nextIdle[i] = Time.unscaledTime + 0.4f + i * 0.7f;

        AddWind(new Rect(0f, 1378f, 478f, 141f), 4.5f, 0.8f);

        for (int i = 0; i < PropDefs.Length; i++)
        {
            Sprite sp = UiKit.Load(PropDefs[i].file);
            if (sp == null) continue;
            Image img = UiKit.Picture(root, "Prop_" + PropDefs[i].file, sp, 1);
            Vector2 rel = PropDefs[i].pivot - PropDefs[i].topLeft;
            img.rectTransform.pivot = new Vector2(rel.x / sp.rect.width, 1f - rel.y / sp.rect.height);
            props.Add(new Prop { img = img, def = PropDefs[i], phase = i * 1.37f });
        }

        Sprite frogSprite = UiKit.Load("pond_frog");
        if (frogSprite != null)
        {
            frog = UiKit.Picture(root, "Frog", frogSprite, 1);
            frog.rectTransform.pivot = new Vector2(0.5f, 0f);
            frogFeet = PondPanel.ConfigPoint("frog", new Vector2(2469f, 1296f));
            frogNext = Time.unscaledTime + R(3f, 6f);
        }
    }

    void AddWind(Rect art, float amp, float speed)
    {
        GameObject go = new GameObject("Wind", typeof(RectTransform));
        RectTransform rt = (RectTransform)go.transform;
        rt.SetParent(root, false);
        PondWind w = go.AddComponent<PondWind>();
        w.raycastTarget = false;
        w.art = art;
        w.amp = amp;
        w.speed = speed;
        w.phase = art.x * 0.01f;
        winds.Add(w);
    }

    public void Tick()
    {
        float now = Time.unscaledTime;
        float k = panel.ArtScale();
        if (k <= 0f) return;
        float cs = panel.CanvasScale;
        Sprite bg = panel.BackgroundSprite;

        for (int i = 0; i < winds.Count; i++)
        {
            PondWind w = winds[i];
            if (w == null) continue;
            w.bgSprite = bg;
            RectTransform rt = w.rectTransform;
            rt.anchorMin = rt.anchorMax = Vector2.zero;
            rt.pivot = Vector2.zero;
            rt.position = panel.ArtPoint(new Vector2(w.art.x, w.art.y + w.art.height));
            rt.sizeDelta = w.art.size * k / cs;
            w.SetVerticesDirty();
        }

        if (slots != null)
        {
            for (int i = 0; i < slots.Length; i++)
            {
                CardView s = slots[i];
                Vector2 pad = PondPanel.ConfigPoint("pad" + (i + 1), new Vector2(833f + 338f * i, 1312f));
                bool active = s != null && s.gameObject.activeInHierarchy;
                bool lifted = active && s.IsLifted;
                if (active && (lifted != wasLifted[i] || !wasActive[i])) Burst(pad, now);
                wasLifted[i] = lifted;
                wasActive[i] = active;
                if (now >= nextIdle[i])
                {
                    nextIdle[i] = now + R(2.2f, 3.2f);
                    Spawn(padRings, pad, now, 1.9f, lifted ? 0.5f : 0.3f);
                }
            }
        }

        if (now >= nextDrop)
        {
            nextDrop = now + 0.035f;
            Vector4 f = Falls[rnd.Next(Falls.Length)];
            float x = Mathf.Round(R(f.x, f.z));
            float len = R(4f, 9f);
            AddBit(new Vector2(x, f.y), new Vector2(0f, R(95f, 130f)), 0f, (f.w - f.y) / 110f, new Vector2(2f, len), R(0.45f, 0.8f), new Color32(0xE6, 0xFF, 0xFA, 0xFF), now);
        }
        if (now >= nextSplash)
        {
            nextSplash = now + 0.32f;
            for (int j = 0; j < Falls.Length; j++)
            {
                Vector4 f = Falls[j];
                Vector2 c = new Vector2(R(f.x + 4f, f.z - 4f), f.w + R(0f, 4f));
                Spawn(smallRings, c, now, 0.9f, 0.7f);
                for (int m = 0; m < 2; m++)
                    AddBit(c, new Vector2(R(-30f, 30f), R(-70f, -40f)), 260f, 0.45f, new Vector2(2f, 2f), 0.85f, new Color32(0xF0, 0xFF, 0xFC, 0xFF), now);
            }
        }
        if (now >= nextGlint)
        {
            nextGlint = now + 0.22f;
            Vector4 f = Falls[rnd.Next(Falls.Length)];
            Vector2 c = new Vector2(R(f.x - 20f, f.z + 20f), f.w + R(6f, 22f));
            AddBit(c, new Vector2(R(-12f, 12f), R(14f, 24f)), 0f, R(1.2f, 2f), new Vector2(Mathf.Round(R(6f, 12f)), 2f), 0.45f, new Color32(0xBE, 0xEE, 0xE6, 0xFF), now);
        }

        UpdateProps(now, k, cs);

        if (frog != null) UpdateFrog(now, k, cs);

        for (int i = ripples.Count - 1; i >= 0; i--)
        {
            Ripple r = ripples[i];
            float age = (now - r.start) / r.dur;
            if (age >= 1f)
            {
                r.img.gameObject.SetActive(false);
                ripplePool.Add(r.img);
                ripples.RemoveAt(i);
                continue;
            }
            if (age < 0f) { r.img.enabled = false; continue; }
            r.img.enabled = true;
            int fi = Mathf.Min(r.frames.Length - 1, (int)(age * r.frames.Length));
            r.img.sprite = r.frames[fi];
            RectTransform rt = r.img.rectTransform;
            rt.sizeDelta = r.frames[fi].rect.size * k / cs;
            rt.position = panel.ArtPoint(r.at);
            float a = r.strength * Mathf.Sin(Mathf.Min(1f, age * 6f) * Mathf.PI * 0.5f) * (1f - age);
            r.img.color = new Color(1f, 1f, 1f, a);
        }

        for (int i = bits.Count - 1; i >= 0; i--)
        {
            Bit b = bits[i];
            float t = now - b.start;
            if (t >= b.dur)
            {
                b.rt.gameObject.SetActive(false);
                bitPool.Add(b);
                bits.RemoveAt(i);
                continue;
            }
            Vector2 p = b.from + b.vel * t + new Vector2(0f, 0.5f * b.gravity * t * t);
            p = new Vector2(Mathf.Round(p.x), Mathf.Round(p.y));
            b.rt.position = panel.ArtPoint(p);
            b.rt.sizeDelta = b.size * k / cs;
            float u = t / b.dur;
            Color c = b.img.color;
            c.a = b.alpha * Mathf.Min(1f, u * 8f) * (1f - u * u);
            b.img.color = c;
        }
    }

    void Burst(Vector2 pad, float now)
    {
        for (int j = 0; j < 3; j++) Spawn(padRings, pad, now + j * 0.16f, 1.15f, 0.95f - j * 0.15f);
    }

    void Spawn(Sprite[] frames, Vector2 at, float start, float dur, float strength)
    {
        Image img;
        if (ripplePool.Count > 0)
        {
            img = ripplePool[ripplePool.Count - 1];
            ripplePool.RemoveAt(ripplePool.Count - 1);
            img.gameObject.SetActive(true);
        }
        else
        {
            img = UiKit.Picture(root, "Ripple", frames[0], 1);
            img.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        }
        img.rectTransform.SetSiblingIndex(winds.Count);
        img.enabled = false;
        ripples.Add(new Ripple { img = img, frames = frames, at = at, start = start, dur = dur, strength = strength });
    }

    void AddBit(Vector2 from, Vector2 vel, float gravity, float dur, Vector2 size, float alpha, Color32 color, float now)
    {
        Bit b;
        if (bitPool.Count > 0)
        {
            b = bitPool[bitPool.Count - 1];
            bitPool.RemoveAt(bitPool.Count - 1);
            b.rt.gameObject.SetActive(true);
        }
        else
        {
            b = new Bit();
            b.img = UiKit.Solid(root, "Drop", Color.white);
            b.rt = b.img.rectTransform;
            b.rt.anchorMin = b.rt.anchorMax = b.rt.pivot = new Vector2(0.5f, 0.5f);
        }
        b.rt.SetAsLastSibling();
        b.from = from; b.vel = vel; b.gravity = gravity; b.dur = dur; b.size = size; b.alpha = alpha; b.start = now;
        Color c = color; c.a = 0f;
        b.img.color = c;
        bits.Add(b);
    }

    void UpdateProps(float now, float k, float cs)
    {
        bool spore = now >= nextSpore;
        if (spore) nextSpore = now + 0.45f;
        int sporeAt = spore ? rnd.Next(3) : -1;
        int mush = 0;
        for (int i = 0; i < props.Count; i++)
        {
            Prop p = props[i];
            RectTransform rt = p.img.rectTransform;
            rt.sizeDelta = p.img.sprite.rect.size * k / cs;
            Vector2 at = p.def.pivot;
            float ph = p.phase;
            if (p.def.kind == Reed)
            {
                float gust = 1f + 0.8f * Mathf.Max(0f, Mathf.Sin(now * 0.37f + ph * 0.3f));
                float ang = (3.5f * Mathf.Sin(now * 1.5f + ph) + 1.2f * Mathf.Sin(now * 2.9f + ph * 2.1f)) * gust;
                rt.localRotation = Quaternion.Euler(0f, 0f, ang);
            }
            else if (p.def.kind == Butterfly)
            {
                float c = (now + ph) % 11f;
                float fly = Smooth(2.5f, 3.6f, c) * (1f - Smooth(9.6f, 11f, c));
                Vector2 off = new Vector2(55f * Mathf.Sin(now * 0.7f) + 18f * Mathf.Sin(now * 1.9f),
                                          -22f * Mathf.Abs(Mathf.Sin(now * 1.3f)) + 8f * Mathf.Sin(now * 0.9f)) * fly;
                at += new Vector2(Mathf.Round(off.x), Mathf.Round(off.y));
                float flap = fly > 0.05f ? Mathf.Abs(Mathf.Cos(now * 12f)) : Mathf.Abs(Mathf.Cos(now * 2.2f));
                float sx = Mathf.Lerp(0.72f, 0.25f, fly) + (1f - Mathf.Lerp(0.72f, 0.25f, fly)) * flap;
                rt.localScale = new Vector3(sx, 1f, 1f);
                rt.SetAsLastSibling();
            }
            else
            {
                float s = 0.5f + 0.5f * Mathf.Sin(now * 1.6f + ph);
                rt.localScale = new Vector3(1f + 0.025f * s, 1f + 0.045f * s, 1f);
                if (mush == sporeAt)
                {
                    Vector2 size = p.img.sprite.rect.size;
                    Vector2 from = p.def.topLeft + new Vector2(R(0.2f, 0.8f) * size.x, R(0.1f, 0.35f) * size.y);
                    Color32 col = rnd.Next(2) == 0 ? new Color32(0xFF, 0xC8, 0xF0, 0xFF) : new Color32(0xB4, 0xFF, 0xF0, 0xFF);
                    AddBit(from, new Vector2(R(-6f, 6f), R(-22f, -12f)), 0f, R(2f, 3.2f), new Vector2(3f, 3f), 0.9f, col, now);
                }
                mush++;
            }
            rt.position = panel.ArtPoint(at);
        }
    }

    static float Smooth(float a, float b, float x)
    {
        float t = Mathf.Clamp01((x - a) / (b - a));
        return t * t * (3f - 2f * t);
    }

    void UpdateFrog(float now, float k, float cs)
    {
        if (now >= frogNext && now - frogStart > Crouch + Air + Land)
        {
            frogStart = now;
            frogNext = now + R(4.5f, 9f);
        }

        float t = now - frogStart;
        float lift = 0f, sx = 1f, sy = 1f;
        if (t < Crouch)
        {
            float q = Mathf.Sin(t / Crouch * Mathf.PI * 0.5f);
            sy = 1f - 0.12f * q; sx = 1f + 0.08f * q;
        }
        else if (t < Crouch + Air)
        {
            float q = (t - Crouch) / Air;
            lift = 30f * 4f * q * (1f - q);
            sy = 1f + 0.1f * (1f - q); sx = 1f - 0.06f * (1f - q);
        }
        else if (t < Crouch + Air + Land)
        {
            float q = (t - Crouch - Air) / Land;
            float s = Mathf.Sin(q * Mathf.PI);
            sy = 1f - 0.1f * s; sx = 1f + 0.07f * s;
        }

        bool landedNow = t >= Crouch + Air && t - Time.unscaledDeltaTime < Crouch + Air;
        if (landedNow)
        {
            Spawn(stoneRings, frogFeet + new Vector2(0f, 4f), now, 1.1f, 0.8f);
            Spawn(stoneRings, frogFeet + new Vector2(0f, 4f), now + 0.2f, 1.1f, 0.5f);
        }

        RectTransform rt = frog.rectTransform;
        rt.position = panel.ArtPoint(frogFeet - new Vector2(0f, Mathf.Round(lift)));
        rt.sizeDelta = frog.sprite.rect.size * k / cs;
        rt.localScale = new Vector3(sx, sy, 1f);
        rt.SetAsLastSibling();
    }

    static Sprite[] MakeRings(float rx0, float ry0, float rx1, float ry1, int thick, int dashes, Color32 col)
    {
        int w = Mathf.CeilToInt(rx1 * 2f) + 6, h = Mathf.CeilToInt(ry1 * 2f) + 6;
        Sprite[] result = new Sprite[RingFrames];
        for (int f = 0; f < RingFrames; f++)
        {
            float q = (float)f / (RingFrames - 1);
            float rx = Mathf.Lerp(rx0, rx1, q), ry = Mathf.Lerp(ry0, ry1, q);
            Color32[] px = new Color32[w * h];
            int steps = Mathf.CeilToInt((rx + ry) * 4f);
            for (int s = 0; s < steps; s++)
            {
                float ang = s * Mathf.PI * 2f / steps;
                if (Mathf.Sin(ang * dashes + q * 2f) < -0.25f) continue;
                int x = Mathf.RoundToInt(w * 0.5f + Mathf.Cos(ang) * rx);
                int y = Mathf.RoundToInt(h * 0.5f + Mathf.Sin(ang) * ry);
                for (int d = 0; d < thick; d++)
                {
                    int xx = x + d;
                    if (xx >= 0 && xx < w && y >= 0 && y < h) px[y * w + xx] = col;
                }
            }
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.SetPixels32(px);
            tex.Apply();
            result[f] = Sprite.Create(tex, new Rect(0f, 0f, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
        }
        return result;
    }
}

public class PondWind : MaskableGraphic
{
    public Sprite bgSprite;
    public Rect art;
    public float amp = 3f;
    public float speed = 1f;
    public float phase;

    const int GX = 16, GY = 20;

    public override Texture mainTexture
    {
        get { return bgSprite != null ? bgSprite.texture : s_WhiteTexture; }
    }

    static float Smooth(float a, float b, float x)
    {
        float t = Mathf.Clamp01((x - a) / (b - a));
        return t * t * (3f - 2f * t);
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        if (bgSprite == null) return;
        Texture tex = bgSprite.texture;
        Rect r = rectTransform.rect;
        Rect tr = bgSprite.textureRect;
        float sh = bgSprite.rect.height;
        float t = Time.unscaledTime;

        for (int j = 0; j <= GY; j++)
        {
            float fy = (float)j / GY;
            float env = Mathf.Pow(fy, 1.1f) * (1f - Smooth(0.82f, 1f, fy));
            for (int i = 0; i <= GX; i++)
            {
                float fx = (float)i / GX;
                float ax = art.x + fx * art.width;
                float ay = art.y + art.height * (1f - fy);
                float wx = Smooth(0f, 0.12f, fx) * Smooth(0f, 0.12f, 1f - fx);
                float s = Mathf.Sin(t * 1.4f * speed + phase + ax * 0.013f) * 0.75f
                        + Mathf.Sin(t * 2.5f * speed + phase * 1.7f + ax * 0.033f) * 0.25f;
                float du = amp * s * env * wx;
                Vector2 uv = new Vector2((tr.x + ax - du) / tex.width, (tr.y + (sh - ay)) / tex.height);
                vh.AddVert(new Vector3(r.xMin + fx * r.width, r.yMin + fy * r.height), color, uv);
            }
        }
        for (int j = 0; j < GY; j++)
        {
            for (int i = 0; i < GX; i++)
            {
                int a = j * (GX + 1) + i;
                vh.AddTriangle(a, a + GX + 1, a + GX + 2);
                vh.AddTriangle(a, a + GX + 2, a + 1);
            }
        }
    }
}
