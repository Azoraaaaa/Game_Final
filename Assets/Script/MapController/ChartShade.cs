using UnityEngine;
using UnityEngine.UI;

// Fade the chart at its edges so the compass, scale and controls remain legible
// while panning over sand or snow. No additional texture or shader.
[RequireComponent(typeof(CanvasRenderer))]
public sealed class ChartShade : MaskableGraphic
{
    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        Rect rect = rectTransform.rect;
        Vector2 a = rect.min, c = rect.max, b = new(a.x, c.y), d = new(c.x, a.y);
        Edge(vh, a, b, Vector2.right * 135, .46f);
        Edge(vh, b, c, Vector2.down * 108, .47f);
        Edge(vh, c, d, Vector2.left * 110, .39f);
        Edge(vh, d, a, Vector2.up * 115, .62f);
    }

    private static void Edge(VertexHelper vh, Vector2 a, Vector2 b, Vector2 delta, float alpha)
    {
        int offset = vh.currentVertCount;
        var tint = MapUI.ColorOf(0x071a23, alpha);
        vh.AddVert(a, tint, Vector2.zero);
        vh.AddVert(b, tint, Vector2.zero);
        tint.a = 0;
        vh.AddVert(b + delta, tint, Vector2.zero);
        vh.AddVert(a + delta, tint, Vector2.zero);
        vh.AddTriangle(offset, offset + 1, offset + 2);
        vh.AddTriangle(offset, offset + 2, offset + 3);
    }
}
