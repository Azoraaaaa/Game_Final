using Game.Maps;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.UI;

// A single UI mesh regardless of the number of turns. The atlas is clipped by
// RectMask2D. The compass discards chevrons at its rim and under the player.
[RequireComponent(typeof(CanvasRenderer))]
public sealed class TrailGraphic : MaskableGraphic
{
    private static readonly ProfilerMarker BuildTrailMesh = new("Maps.BuildTrailMesh");
    private MapViewport view;
    private TrailSpan route;
    private bool compass;
    private float groundLength;
    private static readonly Color32 Outline = new(12, 44, 49, 235);
    private static readonly Color32 Fill = new(131, 255, 218, 255);

    internal static TrailGraphic Create(Transform parent, bool compass)
    {
        var rect = MapUI.Node(parent, "Trail", MapUI.Center, 0, 0, 0, 0);
        MapUI.Stretch(rect);
        var trail = rect.gameObject.AddComponent<TrailGraphic>();
        trail.compass = compass;
        trail.raycastTarget = false;
        return trail;
    }

    internal void Display(MapViewport projection, TrailSpan span)
    {
        if (!span.Active && !route.Active) return;
        bool changed = !route.Matches(span);
        if (!changed && view.Center == projection.Center && view.Scale == projection.Scale) return;
        if (changed) groundLength = span.GroundLength();
        view = projection;
        route = span;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        if (!route.Active) return;
        using var sample = BuildTrailMesh.Auto();
        // Anchor spacing at the destination so the chevrons stay fixed as the
        // player moves along the first segment. Do not restart spacing at a bend.
        float stride = compass ? 16 : 30;
        float total = groundLength * view.Scale;
        float offset = total % stride;
        if (offset < .001f) offset = stride;
        // Show only the next 1.4 radii of travel on the compass. A later
        // switchback may be just metres away in XZ but high above the player.
        float limit = Mathf.Min(total - .01f, compass ? view.Size.x * .7f : total);
        float covered = 0;
        var start = view.Project(MapViewport.Ground(route[0]));
        for (int i = 1; i < route.Count && covered < limit; ++i)
        {
            var end = view.Project(MapViewport.Ground(route[i]));
            float length = (end - start).magnitude;
            if (length < .001f) continue;
            var direction = (end - start) / length;
            for (; offset < length && covered + offset < limit; offset += stride)
            {
                var p = start + direction * offset;
                if (compass && (p.sqrMagnitude < 21 * 21 || p.sqrMagnitude > 68 * 68)) continue;
                if (Mathf.Abs(p.x) > view.Size.x * .5f || Mathf.Abs(p.y) > view.Size.y * .5f) continue;
                Chevron(vh, p, direction * (compass ? 6 : 7.5f), Outline);
                Chevron(vh, p, direction * (compass ? 3.6f : 4.8f), Fill);
            }
            offset -= length;
            covered += length;
            start = end;
        }
    }

    private static void Chevron(VertexHelper vh, Vector2 p, Vector2 forward, Color32 ink)
    {
        var side = new Vector2(-forward.y, forward.x) * .81f;
        int i = vh.currentVertCount;
        vh.AddVert(p + forward * .93f, ink, Vector2.zero);
        vh.AddVert(p - forward * .66f + side, ink, Vector2.zero);
        vh.AddVert(p - forward * .24f, ink, Vector2.zero);
        vh.AddVert(p - forward * .66f - side, ink, Vector2.zero);
        vh.AddTriangle(i, i + 1, i + 2);
        vh.AddTriangle(i, i + 2, i + 3);
    }
}
