using UnityEngine;
using UnityEngine.UI;

// A circular UV window into the same texture as the atlas. 80 triangles; no camera,
// RenderTexture, world-space canvas or extra stencil mask. Only movement changes the UVs.
[RequireComponent(typeof(CanvasRenderer))]
public sealed class CompassChart : MaskableGraphic
{
    private const int Segments = 80;
    private static readonly Vector2[] rim = MakeRim();
    private Texture chart;
    private Rect uv;
    public override Texture mainTexture => chart != null ? chart : base.mainTexture;

    internal void Display(Texture texture, Rect window)
    {
        if (chart != texture)
        {
            chart = texture;
            SetMaterialDirty();
        }
        if (uv == window) return;
        uv = window;
        SetVerticesDirty();
    }

    private static Vector2[] MakeRim()
    {
        var result = new Vector2[Segments];
        for (int i = 0; i < Segments; ++i)
        {
            float a = Mathf.PI * 2 * i / Segments;
            result[i] = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * .5f;
        }
        return result;
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        Rect rect = rectTransform.rect;
        vh.AddVert(rect.center, color, uv.center);
        for (int i = 0; i < Segments; ++i)
        {
            vh.AddVert(rect.center + Vector2.Scale(rect.size, rim[i]), color,
                uv.center + Vector2.Scale(uv.size, rim[i]));
            vh.AddTriangle(0, (i + 1) % Segments + 1, i + 1);
        }
    }
}
