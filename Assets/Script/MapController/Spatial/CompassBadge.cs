using UnityEngine;

namespace Game.Maps
{
    // Keep all world calculations north-up. Rotate just the HUD terrain and
    // the positions of its markers. Text, glyphs and floor hints stay upright.
    public readonly struct CompassFrame
    {
        public readonly float Rotation;
        private readonly Vector2 up;
        public Vector2 North => Rotate(CompassBadge.North);

        public CompassFrame(Vector3 camera, bool followCamera)
        {
            var forward = MapViewport.Ground(camera);
            up = followCamera && forward.sqrMagnitude > .0001f ? forward.normalized : Vector2.up;
            Rotation = followCamera ? Mathf.Atan2(up.x, up.y) * Mathf.Rad2Deg : 0;
        }

        public Vector2 Rotate(Vector2 point) =>
            new(up.y * point.x - up.x * point.y, up.x * point.x + up.y * point.y);
    }

    /// <summary>Screen-space footprints on the dial, in reference Canvas units.</summary>
    public readonly struct CompassBadge
    {
        public const float Diameter = 174;
        public const float Limit = Diameter * .5f - 13;
        public static readonly Vector2 North = new(0, Diameter * .5f + 4);
        public static readonly Vector2 Key = new(102, -80);

        // A dialogue trigger can be narrower than two metres. Keep the last
        // step visible, then stop rotating the bearing under the player's feet.
        public static bool AtDestination(Vector2 metres, bool followingTurn) =>
            !followingTurn && metres.sqrMagnitude < .5f * .5f;

        public readonly bool Visible, Arrow, Height;
        public readonly Vector2 Center, Tip, Layer;

        public CompassBadge(Vector2 offset, bool here, int floorDelta, bool showTurn)
            : this(offset, here, floorDelta, showTurn, North) { }

        public CompassBadge(Vector2 offset, bool here, int floorDelta, bool showTurn, Vector2 north)
        {
            Height = floorDelta != 0;
            Visible = !here || Height;
            if (here && Height) offset = Vector2.up * (floorDelta > 0 ? 28 : -28);
            var direction = offset.normalized;
            // Gradually move the pair inwards as it approaches the north emblem.
            // A hard angle threshold makes the badge jump when passing due north.
            float towardsNorth = Vector2.Dot(direction, north) / North.y;
            float inset = 21 * Mathf.InverseLerp(.86f, 1, towardsNorth);
            Center = MapViewport.ClampToCircle(offset, Limit - 4 - inset, out bool clipped);
            if (Visible && Center.sqrMagnitude < 28 * 28) Center = direction * 28;
            Arrow = Visible && (clipped || showTurn);
            Tip = Center + direction * 14;
            // Keep elevation to one side, never on top of the outward arrow.
            Layer = Center + new Vector2(direction.y, -direction.x) * 16;
        }

        public bool AllowsNearby(Vector2 point, float diameter) => AllowsNearby(point, diameter, North);

        public bool AllowsNearby(Vector2 point, float diameter, Vector2 north)
        {
            float radius = diameter * .5f;
            if (point.sqrMagnitude > Limit * Limit || Overlaps(point, Vector2.zero, radius + 15) ||
                Overlaps(point, north, radius + 16)) return false;
            if (!Visible) return true;
            return !Overlaps(point, Center, radius + 13) &&
                   (!Arrow || !Overlaps(point, Tip, radius + 11)) &&
                   (!Height || !Overlaps(point, Layer, radius + 7));
        }

        private static bool Overlaps(Vector2 a, Vector2 b, float sum) => (a - b).sqrMagnitude < sum * sum;
    }
}
