using System.Collections.Generic;
using UnityEngine;

public class UnitShadow : MonoBehaviour
{
    const float ArtPixel = 0.066f;
    const int Order = -3;
    static readonly Color ShadowColor = new Color(0.04f, 0.05f, 0.04f, 0.72f);

    static readonly Dictionary<Sprite, Vector2> measured = new Dictionary<Sprite, Vector2>();
    static readonly Dictionary<int, Sprite> ovals = new Dictionary<int, Sprite>();

    SpriteRenderer body;
    SpriteRenderer shadow;
    float feetLocal;
    float baseAlpha;

    public static void Attach(Transform unit, SpriteRenderer body, bool flying)
    {
        if (unit == null || body == null || body.sprite == null) return;

        Vector2 m = Measure(body.sprite);
        float lossy = Mathf.Max(0.0001f, Mathf.Abs(unit.lossyScale.y));
        float width = Mathf.Clamp(m.y * lossy * (flying ? 0.38f : 0.55f), 0.6f, 1.9f);

        GameObject go = new GameObject("Shadow");
        go.transform.SetParent(unit, false);
        UnitShadow us = go.AddComponent<UnitShadow>();
        us.body = body;
        us.feetLocal = m.x + (flying ? -0.45f / lossy : 0.04f / lossy);
        us.baseAlpha = ShadowColor.a * (flying ? 0.65f : 1f);

        us.shadow = go.AddComponent<SpriteRenderer>();
        us.shadow.sprite = Oval(Mathf.Max(6, Mathf.RoundToInt(width / ArtPixel)));
        us.shadow.color = ShadowColor;
        us.shadow.sortingLayerID = body.sortingLayerID;
        us.shadow.sortingOrder = Order;
        us.LateUpdate();
    }

    void LateUpdate()
    {
        if (body == null) { Destroy(gameObject); return; }

        Transform unit = transform.parent;
        Vector3 lossy = unit.lossyScale;
        transform.localScale = new Vector3(1f / Mathf.Max(0.0001f, Mathf.Abs(lossy.x)), 1f / Mathf.Max(0.0001f, Mathf.Abs(lossy.y)), 1f);
        transform.localPosition = new Vector3(0f, feetLocal, 0f);
        transform.localRotation = Quaternion.identity;

        Color c = ShadowColor;
        c.a = baseAlpha * body.color.a * (body.enabled ? 1f : 0f);
        shadow.color = c;
    }

    static Vector2 Measure(Sprite sprite)
    {
        Vector2 result;
        if (measured.TryGetValue(sprite, out result)) return result;

        Bounds b = sprite.bounds;
        result = new Vector2(b.min.y, b.size.x * 0.8f);
        try
        {
            Texture2D tex = sprite.texture;
            Rect r = sprite.textureRect;
            int x0 = (int)r.x, y0 = (int)r.y, w = (int)r.width, h = (int)r.height;
            Color32[] px = tex.GetPixels32();
            int tw = tex.width;
            int low = -1, minX = w, maxX = -1;
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    if (px[(y0 + y) * tw + x0 + x].a <= 40) continue;
                    if (low < 0) low = y;
                    if (x < minX) minX = x;
                    if (x > maxX) maxX = x;
                }
            }
            if (low >= 0)
            {
                float ppu = sprite.pixelsPerUnit;
                result = new Vector2((low - sprite.pivot.y) / ppu, (maxX - minX + 1) / ppu);
            }
        }
        catch (UnityException) { }

        measured[sprite] = result;
        return result;
    }

    static Sprite Oval(int w)
    {
        Sprite cached;
        if (ovals.TryGetValue(w, out cached) && cached != null) return cached;

        int h = Mathf.Max(3, Mathf.RoundToInt(w * 0.32f));
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;
        Color32[] px = new Color32[w * h];
        float cx = (w - 1) * 0.5f, cy = (h - 1) * 0.5f;
        float rx = w * 0.5f, ry = h * 0.5f;
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                float dx = (x - cx) / rx, dy = (y - cy) / ry;
                float v = dx * dx + dy * dy;
                byte a = v <= 0.5f ? (byte)255 : v <= 1f ? (byte)190 : (byte)0;
                px[y * w + x] = new Color32(255, 255, 255, a);
            }
        }
        tex.SetPixels32(px);
        tex.Apply(false);
        Sprite s = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 1f / ArtPixel, 0, SpriteMeshType.FullRect);
        s.name = "unit_shadow_" + w;
        ovals[w] = s;
        return s;
    }
}
