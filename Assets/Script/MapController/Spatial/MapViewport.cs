using UnityEngine;

namespace Game.Maps
{
    /// <summary>
    /// North is +Z. UI coordinates are measured from the viewport centre in Canvas units.
    /// Both views use the same projection and UV rectangle, including outside the terrain.
    /// </summary>
    public struct MapViewport
    {
        public const float MaxZoom = 5f;
        public const float TextureSpan = 1.24f;

        public static Rect Expand(Rect bounds)
        {
            Vector2 size = bounds.size * TextureSpan;
            return new Rect(bounds.center - size * .5f, size);
        }
        public Rect Bounds { get; private set; }
        public Vector2 Size { get; private set; }
        public Vector2 Center { get; private set; }
        public float Zoom { get; private set; }
        public float Scale => fit * Zoom;
        private float fit;

        public static Vector2 Ground(Vector3 position) => new(position.x, position.z);
        public static float Yaw(Vector3 forward) => -Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;

        public void Fit(Rect bounds, Vector2 size, float inset)
        {
            Bounds = bounds;
            Size = size;
            fit = Mathf.Min(Mathf.Max(1f, size.x - 2 * inset) / bounds.width,
                            Mathf.Max(1f, size.y - 2 * inset) / bounds.height);
            Center = bounds.center;
            Zoom = 1;
        }

        // Unlike the atlas, the compass must be allowed to follow the player up to the shoreline.
        public void Follow(Vector2 center, float range, float diameter)
        {
            Size = new Vector2(diameter, diameter);
            Center = center;
            fit = diameter / (2 * range);
            Zoom = 1;
        }

        public Vector2 Project(Vector2 world) => (world - Center) * Scale;
        public Vector2 Unproject(Vector2 local) => Center + local / Scale;

        public Rect TextureUV(Rect textureBounds)
        {
            Vector2 from = Unproject(-Size * .5f) - textureBounds.min;
            Vector2 span = Size / Scale;
            return new Rect(from.x / textureBounds.width, from.y / textureBounds.height,
                            span.x / textureBounds.width, span.y / textureBounds.height);
        }

        public void Reset()
        {
            Zoom = 1;
            Center = Bounds.center;
        }

        public void ZoomAt(float zoom, Vector2 cursor)
        {
            Vector2 anchor = Unproject(cursor);
            Zoom = Mathf.Clamp(zoom, 1, MaxZoom);
            Center = Constrain(anchor - cursor / Scale);
        }

        public void Pan(Vector2 drag) => Center = Constrain(Center - drag / Scale);

        public void Focus(Vector2 world)
        {
            Zoom = Mathf.Max(Zoom, 2.2f);
            Center = Constrain(world);
        }

        // When fully zoomed out the chart is centred. Once zoomed in, leave room for
        // labels and allow a point on the boundary to be centred, but never lose the map.
        private Vector2 Constrain(Vector2 p)
        {
            var extent = Bounds.size * (.5f * Mathf.Clamp01(Zoom - 1));
            Vector2 from = Bounds.center - extent;
            Vector2 to = Bounds.center + extent;
            return new Vector2(Mathf.Clamp(p.x, from.x, to.x), Mathf.Clamp(p.y, from.y, to.y));
        }

        // Intersect the ray from the centre with the inset rectangle. Independent
        // per-axis clamping would send diagonal targets to the wrong bearing.
        public Vector2 ClampToFrame(Vector2 delta, float inset, out bool offscreen)
        {
            var limits = Vector2.Max(Vector2.one, Size * .5f - Vector2.one * inset);
            float ratio = Mathf.Max(Mathf.Abs(delta.x) / limits.x, Mathf.Abs(delta.y) / limits.y);
            offscreen = ratio > 1;
            return offscreen ? delta / ratio : delta;
        }

        public static Vector2 ClampToCircle(Vector2 delta, float radius, out bool offscreen)
        {
            offscreen = delta.sqrMagnitude > radius * radius;
            return offscreen ? delta.normalized * radius : delta;
        }
    }
}
