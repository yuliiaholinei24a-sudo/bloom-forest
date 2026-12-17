using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(CanvasRenderer))]
public class PondGhost : MaskableGraphic
{
    const int Rows = 16;
    const float Stiffness = 90f;
    const float Damping = 9f;
    const float SwingPerSpeed = 0.00009f;
    const float MaxBend = 0.55f;
    const float MaxTilt = 18f;

    Sprite sprite;
    Rect uv;
    float bend;
    float bendVel;
    Vector3 lastPos;
    bool hasLast;
    float smoothedVx;
    float age;
    Sprite[] frames;
    int frameIndex = -1;
    float hierarchyScale = 1f;
    float tilt, tiltVel;

    int introFrames = 0;
    float framesPerSecond = 7f;
    static readonly Dictionary<string, Vector2> settingsCache = new Dictionary<string, Vector2>();
    float grabPivotY = 0.55f;
    static readonly Dictionary<string, float> pivotCache = new Dictionary<string, float>();

    static readonly Dictionary<string, Sprite[]> frameCache = new Dictionary<string, Sprite[]>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOnPlay() { frameCache.Clear(); settingsCache.Clear(); pivotCache.Clear(); }

    static Vector2 LoadSettings(string folder)
    {
        Vector2 s = new Vector2(0f, 7f);
        if (string.IsNullOrEmpty(folder)) return s;
        Vector2 cached;
        if (settingsCache.TryGetValue(folder, out cached)) return cached;
        string path = Path.Combine(Path.Combine(Application.streamingAssetsPath, folder), "grab.txt");
        if (File.Exists(path))
        {
            foreach (string line in File.ReadAllLines(path))
            {
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;
                float v;
                if (!float.TryParse(line.Substring(eq + 1).Trim(), System.Globalization.NumberStyles.Float,
                                    System.Globalization.CultureInfo.InvariantCulture, out v)) continue;
                string key = line.Substring(0, eq).Trim();
                if (key == "intro") s.x = v;
                else if (key == "fps") s.y = v;
                else if (key == "pivot") pivotCache[folder] = v;
            }
        }
        settingsCache[folder] = s;
        return s;
    }

    static Sprite[] LoadFrames(string folder)
    {
        if (string.IsNullOrEmpty(folder)) return null;
        Sprite[] cached;
        if (frameCache.TryGetValue(folder, out cached)) return cached;

        List<Sprite> list = new List<Sprite>();
        string dir = Path.Combine(Application.streamingAssetsPath, folder);
        for (int i = 0; i < 64; i++)
        {
            string path = Path.Combine(dir, "grab_" + i + ".png");
            if (!File.Exists(path)) break;
            Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (!tex.LoadImage(File.ReadAllBytes(path), false)) { Destroy(tex); break; }
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.name = folder + "_grab_" + i;
            Sprite s = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f, 0,
                                     SpriteMeshType.FullRect);
            s.name = tex.name;
            list.Add(s);
        }
        cached = list.Count > 0 ? list.ToArray() : null;
        frameCache[folder] = cached;
        return cached;
    }

    public override Texture mainTexture
    {
        get { return sprite != null ? sprite.texture : s_WhiteTexture; }
    }

    public static RectTransform Create(Sprite sprite, Transform parent, float alpha, string framesFolder = null,
                                       Transform sizeRef = null)
    {
        GameObject go = new GameObject("PondGhost", typeof(RectTransform), typeof(CanvasRenderer), typeof(PondGhost));
        go.transform.SetParent(parent, false);
        go.transform.SetAsLastSibling();

        PondGhost g = go.GetComponent<PondGhost>();
        g.raycastTarget = false;
        g.color = new Color(1f, 1f, 1f, alpha);
        g.frames = LoadFrames(framesFolder);
        Vector2 st = LoadSettings(framesFolder);
        g.framesPerSecond = Mathf.Max(1f, st.y);
        float pv;
        if (framesFolder != null && pivotCache.TryGetValue(framesFolder, out pv)) g.grabPivotY = Mathf.Clamp01(pv);
        g.introFrames = g.frames != null ? Mathf.Clamp((int)st.x, 0, g.frames.Length - 1) : 0;
        g.hierarchyScale = 1f;
        if (sizeRef != null && parent != null && parent.lossyScale.y > 0.0001f)
            g.hierarchyScale = sizeRef.lossyScale.y / parent.lossyScale.y;
        if (g.frames != null) g.SetupFrames(sprite);
        else g.Setup(sprite);
        return (RectTransform)go.transform;
    }

    void Setup(Sprite s)
    {
        sprite = s;
        RectTransform rt = rectTransform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);

        if (s == null) { rt.sizeDelta = new Vector2(150f, 150f); return; }

        RectInt box = PondSkin.VisibleBox(s);
        float scale = PondSkin.PortraitScale(s) * hierarchyScale;
        Rect tr = s.textureRect;
        Texture t = s.texture;
        uv = new Rect((tr.x + box.x) / t.width, (tr.y + box.y) / t.height,
                      box.width / (float)t.width, box.height / (float)t.height);
        rt.sizeDelta = new Vector2(box.width * scale, box.height * scale);
        rt.pivot = new Vector2(0.5f, 0.96f);
        rt.localScale = new Vector3(0.9f, 0.9f, 1f);
    }

    void SetupFrames(Sprite idle)
    {
        Sprite f0 = frames[0];
        float scale;
        float framesArea = 0f;
        for (int i = 0; i < frames.Length; i++) framesArea += PondSkin.OpaqueCount(frames[i]);
        framesArea /= frames.Length;
        float idleArea = idle != null ? PondSkin.OpaqueCount(idle) : 0f;
        if (idle != null && idleArea > 0f && framesArea > 0f)
            scale = PondSkin.PortraitScale(idle) * Mathf.Sqrt(idleArea / framesArea);
        else
        {
            RectInt fb = PondSkin.VisibleBox(f0);
            scale = 150f / Mathf.Max(1f, fb.height);
        }
        scale *= hierarchyScale;

        RectTransform rt = rectTransform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(f0.rect.width * scale, f0.rect.height * scale);
        rt.pivot = new Vector2(0.5f, grabPivotY);
        rt.localScale = new Vector3(0.94f, 0.94f, 1f);
        ShowFrame(0);
    }

    void ShowFrame(int i)
    {
        if (frames == null || i == frameIndex) return;
        frameIndex = i;
        sprite = frames[i];
        Rect tr = sprite.textureRect;
        Texture t = sprite.texture;
        uv = new Rect(tr.x / t.width, tr.y / t.height, tr.width / t.width, tr.height / t.height);
        SetMaterialDirty();
        SetVerticesDirty();
    }

    void UpdateFrames(float dt)
    {
        int n = (int)(age * framesPerSecond);
        int loop = frames.Length - introFrames;
        ShowFrame(n < introFrames ? n : introFrames + (n - introFrames) % loop);

        Vector3 p = transform.position;
        if (!hasLast) { lastPos = p; hasLast = true; }
        float vx = (p.x - lastPos.x) / dt;
        lastPos = p;
        smoothedVx = Mathf.Lerp(smoothedVx, vx, 1f - Mathf.Exp(-dt * 12f));

        float target = Mathf.Clamp(smoothedVx * 0.004f, -7f, 7f);
        tiltVel += (target - tilt) * 60f * dt;
        tiltVel *= Mathf.Exp(-8f * dt);
        tilt += tiltVel * dt;
        transform.localRotation = Quaternion.Euler(0f, 0f, tilt);

        float s = Mathf.Lerp(0.94f, 1f, Mathf.Clamp01(age / 0.12f));
        transform.localScale = new Vector3(s, s, 1f);
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        Rect r = GetPixelAdjustedRect();
        Color32 c = color;
        float h = r.height;

        for (int i = 0; i <= Rows; i++)
        {
            float v = i / (float)Rows;
            float hang = 1f - v;
            float dx = bend * h * hang * hang;
            if (frames == null) dx += Mathf.Sin(age * 11f) * h * 0.012f * hang * hang * hang;
            float y = r.yMin + v * h;
            float uy = uv.yMin + v * uv.height;
            vh.AddVert(new Vector3(r.xMin + dx, y), c, new Vector2(uv.xMin, uy));
            vh.AddVert(new Vector3(r.xMax + dx, y), c, new Vector2(uv.xMax, uy));
        }
        for (int i = 0; i < Rows; i++)
        {
            int a = i * 2;
            vh.AddTriangle(a, a + 2, a + 3);
            vh.AddTriangle(a, a + 3, a + 1);
        }
    }

    void Update()
    {
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        if (dt <= 0f) return;
        age += dt;
        if (frames != null) { UpdateFrames(dt); return; }

        Vector3 p = transform.position;
        if (!hasLast) { lastPos = p; hasLast = true; }
        float vx = (p.x - lastPos.x) / dt;
        lastPos = p;
        smoothedVx = Mathf.Lerp(smoothedVx, vx, 1f - Mathf.Exp(-dt * 18f));

        float target = Mathf.Clamp(-smoothedVx * SwingPerSpeed * rectTransform.rect.height * 0.01f, -MaxBend, MaxBend);
        bendVel += (target - bend) * Stiffness * dt;
        bendVel *= Mathf.Exp(-Damping * dt);
        bend = Mathf.Clamp(bend + bendVel * dt, -MaxBend, MaxBend);

        transform.localRotation = Quaternion.Euler(0f, 0f, bend * MaxTilt / MaxBend * 0.6f);

        float pop = Mathf.Clamp01(age / 0.18f);
        float stretch = Mathf.Lerp(0.9f, 1.10f, EaseOutBack(pop));
        float sy = stretch + Mathf.Abs(bend) * 0.08f;
        float sx = 1f / Mathf.Max(0.5f, sy) * 1.0f;
        transform.localScale = new Vector3(sx, sy, 1f);

        SetVerticesDirty();
    }

    static float EaseOutBack(float t)
    {
        const float k = 1.70158f;
        t -= 1f;
        return t * t * ((k + 1f) * t + k) + 1f;
    }
}
