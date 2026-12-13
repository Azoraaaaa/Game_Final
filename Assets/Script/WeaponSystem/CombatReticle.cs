using UnityEngine;
using UnityEngine.UI;

// One canvas mesh, no generated textures or per-tick GameObjects.
[RequireComponent(typeof(CanvasRenderer))]
public sealed class CombatReticle : MaskableGraphic
{
    private static readonly Color32 Ivory = new(255, 248, 220, 255);
    private static readonly Color32 Gold = new(255, 202, 107, 255);
    private static readonly Color32 Target = new(103, 254, 203, 255);
    private static readonly Color32 Obstructed = new(255, 112, 83, 255);
    private static readonly Color32 Shadow = new(20, 14, 11, 210);
    private const float HitDuration = .19f;
    private bool aiming, onTarget, blocked;
    private float charge, hit;

    internal void ResetFeedback()
    {
        aiming = false;
        // Hip shots temporarily position this whole mesh above the centre.
        // A later melee hit must not reuse the last arrow's projected point.
        rectTransform.anchorMin = rectTransform.anchorMax = new Vector2(.5f, .5f);
        charge = hit = 0f;
        SetVerticesDirty();
    }

    internal void SetAim(bool visible, float amount, bool target, bool cover)
    {
        if (visible == aiming && amount == charge && target == onTarget && cover == blocked) return;
        aiming = visible;
        charge = amount;
        onTarget = target;
        blocked = cover;
        SetVerticesDirty();
    }

    internal void ConfirmHit()
    {
        hit = HitDuration;
        SetVerticesDirty();
    }

    private void Update()
    {
        if (hit <= 0f) return;
        hit = PlayerController.ActionsLocked ? 0f : Mathf.Max(0f, hit - Time.deltaTime);
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        if (aiming)
        {
            var tint = blocked ? Obstructed : onTarget ? Target : Ivory;
            float gap = Mathf.Lerp(37f, 22f, charge);
            Stroke(vh, Vector2.down * 3f, Vector2.up * 3f, 10f, tint);
            Stroke(vh, Vector2.up * gap, Vector2.up * (gap + 21f), 5f, tint);
            Stroke(vh, Vector2.down * gap, Vector2.down * (gap + 21f), 5f, tint);
            Stroke(vh, Vector2.right * gap, Vector2.right * (gap + 21f), 5f, tint);
            Stroke(vh, Vector2.left * gap, Vector2.left * (gap + 21f), 5f, tint);
            if (blocked) Stroke(vh, new Vector2(-28,-28), new Vector2(28,28), 7f, Obstructed);
            else if (charge > 0f)
            {
                Arc(vh, 68f, 11f, 1f, Shadow);
                Arc(vh, 68f, 6f, charge, charge >= 1f ? Ivory : Gold);
            }
        }
        if (hit <= 0f) return;
        float opacity = Mathf.Clamp01(hit / .11f);
        var mark = Gold;
        mark.a = (byte)(255 * opacity);
        float start = 16f + 24f * hit / HitDuration;
        for (int i = 0; i < 4; ++i)
        {
            var diagonal = new Vector2((i & 1) == 0 ? 1 : -1, i < 2 ? 1 : -1).normalized;
            Stroke(vh, start * diagonal, (start + 28f) * diagonal, 8f, mark);
        }
    }

    private static void Stroke(VertexHelper vh, Vector2 a, Vector2 b, float width, Color32 color)
    {
        Vector2 step = (b - a).normalized;
        var normal = new Vector2(-step.y, step.x);
        var outline = Shadow;
        outline.a = (byte)(outline.a * color.a / 255);
        Quad(vh, a - step * 3f, b + step * 3f, normal * (width * .5f + 3f), outline);
        Quad(vh, a, b, normal * (width * .5f), color);
    }

    private static void Arc(VertexHelper vh, float radius, float width, float amount, Color32 color)
    {
        var last = Vector2.up * radius;
        int segments = Mathf.CeilToInt(64f * amount);
        for (int i = 1; i <= segments; i++)
        {
            float angle = Mathf.Min(i / 64f, amount) * Mathf.PI * 2f;
            var next = new Vector2(Mathf.Sin(angle), Mathf.Cos(angle)) * radius;
            Quad(vh, last, next, (last + next).normalized * (width * .5f), color);
            last = next;
        }
    }

    private static void Quad(VertexHelper vh, Vector2 a, Vector2 b, Vector2 half, Color32 color)
    {
        int first = vh.currentVertCount;
        vh.AddVert(a - half, color, Vector2.zero);
        vh.AddVert(a + half, color, Vector2.zero);
        vh.AddVert(b + half, color, Vector2.zero);
        vh.AddVert(b - half, color, Vector2.zero);
        vh.AddTriangle(first, first + 1, first + 2);
        vh.AddTriangle(first, first + 2, first + 3);
    }
}
