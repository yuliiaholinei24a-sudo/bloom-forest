using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Text))]
public class PixelStyle : BaseMeshEffect
{
    public float pixel = 3f;
    public bool bold = true;
    public float lighten = 0.45f;
    public float outlineDarken = 0.32f;
    public Color shadow = new Color(0f, 0f, 0f, 0.35f);

    static readonly List<UIVertex> src = new List<UIVertex>();
    static readonly List<UIVertex> dst = new List<UIVertex>();

    public override void ModifyMesh(VertexHelper vh)
    {
        if (!IsActive() || vh.currentVertCount == 0) return;
        src.Clear(); dst.Clear();
        vh.GetUIVertexStream(src);

        float minY = float.MaxValue, maxY = float.MinValue;
        for (int i = 0; i < src.Count; i++) { minY = Mathf.Min(minY, src[i].position.y); maxY = Mathf.Max(maxY, src[i].position.y); }
        float h = Mathf.Max(0.001f, maxY - minY);

        for (int i = 0; i < src.Count; i++)
        {
            UIVertex v = src[i];
            Color c = v.color;
            float t = (v.position.y - minY) / h;
            Color top = Color.Lerp(c, Color.white, lighten);
            Color col = Color.Lerp(c, top, t);
            col.a = c.a;
            v.color = col;
            src[i] = v;
        }

        List<UIVertex> body = new List<UIVertex>(src);
        if (bold) AddCopy(body, src, new Vector2(pixel, 0f), null);

        Color baseCol = src.Count > 0 ? (Color)graphic.color : Color.black;
        Color outline = new Color(baseCol.r * outlineDarken, baseCol.g * outlineDarken, baseCol.b * outlineDarken, baseCol.a);
        Color sh = shadow; sh.a *= baseCol.a;

        AddCopy(dst, body, new Vector2(0f, -2f * pixel), sh);
        AddCopy(dst, body, new Vector2(pixel, -2f * pixel), sh);
        Vector2[] dirs = { new Vector2(-1, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(0, -1),
                           new Vector2(-1, 1), new Vector2(1, 1), new Vector2(-1, -1), new Vector2(1, -1) };
        for (int d = 0; d < dirs.Length; d++) AddCopy(dst, body, dirs[d] * pixel, outline);
        dst.AddRange(body);

        vh.Clear();
        vh.AddUIVertexTriangleStream(dst);
    }

    static void AddCopy(List<UIVertex> into, List<UIVertex> from, Vector2 offset, Color? color)
    {
        for (int i = 0; i < from.Count; i++)
        {
            UIVertex v = from[i];
            v.position += new Vector3(offset.x, offset.y, 0f);
            if (color.HasValue)
            {
                Color c = color.Value;
                v.color = c;
            }
            into.Add(v);
        }
    }
}
