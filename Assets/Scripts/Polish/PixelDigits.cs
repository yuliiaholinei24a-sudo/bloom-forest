using TMPro;
using UnityEngine;

public class PixelDigits : MonoBehaviour
{
    TMP_Text source;
    UnityEngine.UI.Text target;
    UnityEngine.UI.Outline outline;
    PixelCenter center;
    PixelStyle style;
    Font font;

    public static void Attach(TMP_Text source, Font font, int size)
    {
        PixelDigits old = source.GetComponentInChildren<PixelDigits>(true);
        if (old != null && old.source == source) { old.target.fontSize = size; old.Sync(); return; }
        GameObject go = new GameObject("PixelDigits", typeof(RectTransform));
        RectTransform rt = (RectTransform)go.transform;
        rt.SetParent(source.rectTransform, false);
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = rt.offsetMax = Vector2.zero;

        UnityEngine.UI.Text text = go.AddComponent<UnityEngine.UI.Text>();
        text.font = font;
        text.fontSize = size;
        text.fontStyle = FontStyle.Normal;
        text.alignment = Anchor(source.alignment);
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.raycastTarget = false;
        text.supportRichText = false;

        PixelCenter c = go.AddComponent<PixelCenter>();
        c.horizontal = text.alignment == TextAnchor.MiddleCenter;

        PixelDigits d = go.AddComponent<PixelDigits>();
        d.source = source;
        d.target = text;
        d.center = c;
        d.font = font;
        source.enabled = false;
        d.Sync();
    }

    public static void MakeBold(TMP_Text source)
    {
        if (source == null) return;
        PixelDigits d = source.GetComponentInChildren<PixelDigits>(true);
        if (d == null || d.center == null) return;
        d.center.bold = true;
        d.target.SetVerticesDirty();
        d.Sync();
    }

    public static void MakeStyled(TMP_Text source)
    {
        if (source == null) return;
        PixelDigits d = source.GetComponentInChildren<PixelDigits>(true);
        if (d == null || d.style != null) return;
        if (d.outline != null) { DestroyImmediate(d.outline); d.outline = null; }
        if (d.center != null) d.center.bold = false;
        d.style = d.gameObject.AddComponent<PixelStyle>();
        d.style.pixel = Mathf.Max(1f, d.target.fontSize / 16f);
        d.Sync();
    }

    static TextAnchor Anchor(TextAlignmentOptions a)
    {
        switch (a)
        {
            case TextAlignmentOptions.Left:
            case TextAlignmentOptions.MidlineLeft: return TextAnchor.MiddleLeft;
            case TextAlignmentOptions.Right:
            case TextAlignmentOptions.MidlineRight: return TextAnchor.MiddleRight;
            default: return TextAnchor.MiddleCenter;
        }
    }

    void LateUpdate() { Sync(); }

    void Sync()
    {
        if (source == null || target == null) return;
        string s = source.text;
        if (target.text != s) target.text = s;
        if (target.color != source.color) target.color = source.color;

        if (center != null)
        {
            float px = Mathf.Max(1f, target.fontSize / 16f);
            if (center.pixel != px) { center.pixel = px; target.SetVerticesDirty(); }
        }

        bool wantOutline = style == null && source.outlineWidth > 0.01f;
        if (wantOutline && outline == null) outline = target.gameObject.AddComponent<UnityEngine.UI.Outline>();
        if (outline != null)
        {
            if (outline.enabled != wantOutline) outline.enabled = wantOutline;
            Color oc = source.outlineColor;
            oc.a *= source.color.a;
            if (outline.effectColor != oc) outline.effectColor = oc;
            float px = Mathf.Max(1f, target.fontSize / 16f);
            Vector2 dist = new Vector2(px, -px);
            if (outline.effectDistance != dist) outline.effectDistance = dist;
        }
        if (font != null && font.material != null && font.material.mainTexture != null
            && font.material.mainTexture.filterMode != FilterMode.Point)
            font.material.mainTexture.filterMode = FilterMode.Point;
    }
}
