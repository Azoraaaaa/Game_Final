using System.Collections.Generic;
using UnityEngine;

namespace Game.Maps
{
    /// <summary>
    /// Reserve high-priority icons before labels. Hidden labels never make a target
    /// inaccessible. Displaced icons are joined to their actual location by a leader line.
    /// </summary>
    public sealed class MapLayout
    {
        private readonly List<Rect> occupied = new(32);
        private Rect clip;

        public void Begin(Vector2 size)
        {
            clip = new Rect(-size * .5f, size);
            occupied.Clear();
        }

        // The chart controls and the marker tests share these hit areas.
        public void ReserveControls()
        {
            float x = clip.xMin, y = clip.yMin, right = clip.xMax, top = clip.yMax;
            Reserve(new Rect(x, top - 124, 115, 124));              // compass
            Reserve(new Rect(right - 74, -94, 74, 188));           // zoom
            Reserve(new Rect(right - 250, top - 76, 250, 76));     // floor and close
            Reserve(new Rect(x, y, 160, 88));                      // scale
            Reserve(new Rect(right - 254, y, 254, 76));            // minimap orientation
        }

        public void Reserve(Rect box) => occupied.Add(box);

        // The player stays at their exact coordinates, even next to the scale or
        // compass. Other icons can move aside. RectMask2D clips the visible edge.
        public bool ReservePlayer(Vector2 anchor, float diameter)
        {
            if (!clip.Contains(anchor)) return false;
            var size = Vector2.one * diameter;
            Reserve(new Rect(anchor - size * .5f, size));
            return true;
        }

        // Reserve the whole focus ring and any raised floor pip. Hovering may
        // change colour but must not move a hit target under the pointer.
        public const float FocusDiameter = 54;
        public const float ArrowSize = 24;
        // Keep both square bounds disjoint even at 45 degrees.
        public const float ArrowOffset = 56;
        public const float IndicatorRadius = ArrowOffset + ArrowSize * .5f;
        public static float Footprint(float diameter, bool highlight, bool floorPip) =>
            highlight ? FocusDiameter : Mathf.Max(diameter + 8, floorPip ? 48 : 0);

        public bool TryIcon(Vector2 anchor, float diameter, out Vector2 center, bool priority = false)
        {
            center = anchor;
            if (!clip.Contains(anchor)) return false;
            Vector2 size = Vector2.one * diameter;
            if (Claim(anchor, size)) return true;
            if (priority) return ClosestSlot(anchor, size, out center);
            // Limit ordinary markers to two rings so that their leader lines stay short.
            for (int ring = 1; ring <= 2; ++ring)
                for (int i = 0; i < 8; ++i)
                {
                    float a = ((i & 3) * 2 + (i >> 2)) * Mathf.PI * .25f;
                    Vector2 delta = new(Mathf.Cos(a), Mathf.Sin(a));
                    var candidate = anchor + delta * ((diameter + 5) * ring);
                    if (!Claim(candidate, size)) continue;
                    center = candidate;
                    return true;
                }
            return false;
        }

        // Important markers are placed first, while the only obstacles are
        // the controls, player and active target. For a rectangular footprint
        // the nearest free centre is on an edge or at two edges' intersection.
        private bool ClosestSlot(Vector2 anchor, Vector2 size, out Vector2 center)
        {
            center = anchor;
            var pad = size * .5f + Vector2.one;
            var min = clip.min + pad;
            var max = clip.max - pad;
            if (min.x > max.x || min.y > max.y) return false;
            var start = Vector2.Max(min, Vector2.Min(anchor, max));
            float best = float.PositiveInfinity;
            for (int i = -1; i < occupied.Count * 2; i++)
            {
                float x = i < 0 ? start.x : (i & 1) == 0 ?
                    occupied[i / 2].xMin - pad.x : occupied[i / 2].xMax + pad.x;
                if (x < min.x || x > max.x || (x - anchor.x) * (x - anchor.x) >= best) continue;
                for (int j = -1; j < occupied.Count * 2; j++)
                {
                    float y = j < 0 ? start.y : (j & 1) == 0 ?
                        occupied[j / 2].yMin - pad.y : occupied[j / 2].yMax + pad.y;
                    if (y < min.y || y > max.y) continue;
                    var candidate = new Vector2(x, y);
                    float d = (candidate - anchor).sqrMagnitude;
                    if (d >= best || !Available(new Rect(candidate - size * .5f, size))) continue;
                    best = d;
                    center = candidate;
                }
            }
            return !float.IsPositiveInfinity(best) && Claim(center, size);
        }

        public bool TryCaption(Vector2 icon, float radius, Vector2 size, out Vector2 center)
        {
            float x = radius + size.x * .5f, y = radius + size.y * .5f;
            if (Claim(center = icon + Vector2.down * y, size)) return true;
            if (Claim(center = icon + Vector2.up * y, size)) return true;
            if (Claim(center = icon + Vector2.right * x, size)) return true;
            return Claim(center = icon + Vector2.left * x, size);
        }

        // Move the whole off-screen badge (including its arrow) inward along
        // the original bearing. Checking only the icon can put the arrow under
        // the zoom controls. The caller claims the icon and arrow separately.
        public Vector2 InsetIndicator(Vector2 edge)
        {
            var direction = edge.normalized;
            var icon = Vector2.one * FocusDiameter;
            var arrow = Vector2.one * ArrowSize;
            for (float distance = edge.magnitude; distance > 0; distance -= 4f)
            {
                var point = direction * distance;
                // The space behind the badge can contain the player. Test both
                // footprints, without reserving a square around the entire pair.
                if (Available(new Rect(point - icon * .5f, icon)) &&
                    Available(new Rect(point + direction * ArrowOffset - arrow * .5f, arrow))) return point;
            }
            return edge;
        }

        private bool Available(Rect box)
        {
            if (!clip.Contains(box.min) || !clip.Contains(box.max)) return false;
            foreach (var other in occupied)
                if (other.Overlaps(box)) return false;
            return true;
        }

        public bool Claim(Vector2 center, Vector2 size)
        {
            var box = new Rect(center - size * .5f, size);
            if (!Available(box)) return false;
            occupied.Add(box);
            return true;
        }
    }
}
