using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Text))]
public class PixelCenter : BaseMeshEffect
{
    public bool horizontal = true;
    public bool bold;
    public float pixel = 3f;

    static readonly List<UIVertex> verts = new List<UIVertex>();
    static readonly List<UIVertex> outVerts = new List<UIVertex>();

    public override void ModifyMesh(VertexHelper vh)
    {
        if (!IsActive() || vh.currentVertCount == 0) return;
        verts.Clear();
        vh.GetUIVertexStream(verts);

        float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
        for (int i = 0; i + 5 < verts.Count; i += 6)
        {
            float qx0 = float.MaxValue, qy0 = float.MaxValue, qx1 = float.MinValue, qy1 = float.MinValue;
            for (int k = 0; k < 6; k++)
            {
                Vector3 p = verts[i + k].position;
                qx0 = Mathf.Min(qx0, p.x); qx1 = Mathf.Max(qx1, p.x);
                qy0 = Mathf.Min(qy0, p.y); qy1 = Mathf.Max(qy1, p.y);
            }
            if (qx1 - qx0 < 0.01f || qy1 - qy0 < 0.01f) continue;
            minX = Mathf.Min(minX, qx0); maxX = Mathf.Max(maxX, qx1);
            minY = Mathf.Min(minY, qy0); maxY = Mathf.Max(maxY, qy1);
        }
        if (minX > maxX) return;

        float boldPx = bold ? pixel : 0f;
        Rect r = graphic.rectTransform.rect;
        float dx = horizontal ? Mathf.Round(r.center.x - (minX + maxX + boldPx) * 0.5f) : 0f;
        float dy = Mathf.Round(r.center.y - (minY + maxY) * 0.5f);

        outVerts.Clear();
        if (bold)
            for (int i = 0; i < verts.Count; i++)
            {
                UIVertex v = verts[i];
                v.position += new Vector3(dx + boldPx, dy, 0f);
                outVerts.Add(v);
            }
        for (int i = 0; i < verts.Count; i++)
        {
            UIVertex v = verts[i];
            v.position += new Vector3(dx, dy, 0f);
            outVerts.Add(v);
        }
        vh.Clear();
        vh.AddUIVertexTriangleStream(outVerts);
    }
}
