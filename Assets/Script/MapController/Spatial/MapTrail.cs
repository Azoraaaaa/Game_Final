using System;
using UnityEngine;

namespace Game.Maps
{
    // Optional, surveyed routes for places where the objective bearing would lead
    // straight into a cliff. All measurements use scene coordinates, including Y.
    [Serializable]
    public sealed class MapTrail
    {
        public string goal;
        [Min(1)] public float joinRadius = 12;
        [Min(1)] public float targetRadius = 10;
        public bool reversible;
        [Min(0), Tooltip("Extra points inside the destination, used only to guide the return through its exit.")]
        public int returnOnlyTail;
        public int OutboundCount => points == null ? 0 : points.Length - (reversible ? returnOnlyTail : 0);
        [Tooltip("Paint this route into the region's terrain art as a permanent road when baking.")]
        public bool paintRoad;
        [Tooltip("Keep the last turns to within 2m of a pickup behind a wall. Leave off for moving targets.")]
        public bool narrowApproach;
        [Tooltip("Optional approach instructions for this route in the objective panel.")]
        public string approachHint;
        public float ArrivalRadius => narrowApproach ? 2 : 9;
        public Vector3[] points;

        [Serializable]
        public struct Jump
        {
            [Min(1), Tooltip("Take-off point, using the same numbering as Survey preview.")]
            public int waypoint;
            [Range(1, 6), Tooltip("Show the cue within this many metres of the take-off point.")]
            public float radius;
        }

        [Tooltip("Optional take-off cues for the outbound direction.")]
        public Jump[] jumps;

        internal bool NearJump(Vector3 player)
        {
            if (jumps == null) return false;
            foreach (var jump in jumps)
            {
                int i = jump.waypoint - 1;
                if (i < 0 || i + 1 >= OutboundCount) continue;
                var offset = player - points[i];
                if (Mathf.Abs(offset.y) > 1.6f || offset.sqrMagnitude > jump.radius * jump.radius) continue;
                var direction = MapViewport.Ground(points[i + 1] - points[i]).normalized;
                // Do not suggest jumping again on the far side of the step.
                if (Vector2.Dot(MapViewport.Ground(offset), direction) < .8f) return true;
            }
            return false;
        }
    }

    /// <summary>A view over the remaining waypoints. No copying or reversing the asset.</summary>
    public readonly struct TrailSpan
    {
        private readonly MapTrail survey;
        private readonly int next, step;
        private readonly Vector3 entry;
        public int Count { get; }
        public bool Active => Count > 1;
        public Vector3 this[int index] => index == 0 ? entry : survey.points[next + (index - 1) * step];
        public string ApproachHint => survey?.approachHint;
        public bool CloseTurn(float remaining) => Active && survey.narrowApproach && remaining <= 16;

        private TrailSpan(MapTrail survey, Vector3 entry, int next, int step, int outboundCount)
        {
            this.survey = survey;
            this.entry = entry;
            this.next = next;
            this.step = step;
            Count = 1 + (step > 0 ? outboundCount - next : next + 1);
        }

        public bool Matches(TrailSpan other) =>
            survey == other.survey && next == other.next && step == other.step && Count == other.Count && entry == other.entry;

        // A quest key can have several destinations (e.g. islander, key, altar).
        // Only a path to the actual target and close to the player is eligible.
        public static TrailSpan Find(MapTrail[] trails, string key, Vector3 player, Vector3 target) =>
            Find(trails, key, player, target, out _);

        public static TrailSpan Find(MapTrail[] trails, string key, Vector3 player, Vector3 target, out bool jumpAhead)
        {
            jumpAhead = false;
            if (trails == null || string.IsNullOrEmpty(key)) return default;
            float range2 = (player - target).sqrMagnitude;
            TrailSpan result = default;
            float best = float.PositiveInfinity;
            foreach (var trail in trails)
            {
                if (trail == null || trail.goal != key || trail.points == null || trail.points.Length < 2) continue;
                var p = trail.points;
                int outbound = trail.OutboundCount;
                if (outbound < 2 || outbound > p.Length) continue;
                float forward = (target - p[outbound - 1]).sqrMagnitude;
                float backward = trail.reversible ? (target - p[0]).sqrMagnitude : float.PositiveInfinity;
                if (Mathf.Min(forward, backward) > trail.targetRadius * trail.targetRadius) continue;
                bool reverse = backward < forward;
                // A final jump can be inside the radius where the marker already
                // points at the object, so check it before releasing the path.
                if (!reverse && trail.NearJump(player)) jumpAhead = true;
                if (range2 < trail.ArrivalRadius * trail.ArrivalRadius) continue;
                int end = reverse ? p.Length : outbound;
                for (int i = 1; i < end; i++)
                {
                    var segment = p[i] - p[i - 1];
                    float length2 = segment.sqrMagnitude;
                    if (length2 < .0001f) continue;
                    float t = Mathf.Clamp01(Vector3.Dot(player - p[i - 1], segment) / length2);
                    var point = p[i - 1] + segment * t;
                    float distance = (point - player).sqrMagnitude;
                    if (distance > trail.joinRadius * trail.joinRadius || distance >= best) continue;
                    best = distance;
                    result = new TrailSpan(trail, point, reverse ? i - 1 : i, reverse ? -1 : 1, outbound);
                }
            }
            // End the guide at the surveyed entrance. Nearby moving targets are
            // better approached using their live icon than a fixed final bearing.
            if (result.Count == 2)
            {
                float release = result.survey.narrowApproach ? 2 : 5;
                if ((result[0] - result[1]).sqrMagnitude < release * release) return default;
            }
            return result;
        }

        // Include the short approach from the player and the final stretch
        // to a moving objective. The result is an estimate, not a NavMesh path.
        public float Estimate(Vector3 player, Vector3 target)
        {
            if (!Active) return Vector3.Distance(player, target);
            float distance = Vector3.Distance(player, entry);
            for (int i = 1; i < Count; ++i)
                distance += Vector3.Distance(this[i - 1], this[i]);
            return distance + Vector3.Distance(this[Count - 1], target);
        }

        // Chevron spacing is measured in map space, independent of slope.
        public float GroundLength()
        {
            float length = 0;
            for (int i = 1; i < Count; i++)
                length += MapViewport.Ground(this[i] - this[i - 1]).magnitude;
            return length;
        }

        // A long look-ahead can point through the inside of a hairpin, even
        // when the path itself is correct. Lead up to the bend first. Once it
        // is close enough, the outgoing segment supplies the next bearing.
        public Vector2 GuidancePoint(Vector2 player, float remaining)
        {
            bool close = CloseTurn(remaining);
            float join = close ? 1.25f : 5f;
            Vector2 at = MapViewport.Ground(entry);
            float offset2 = (player - at).sqrMagnitude;
            if (offset2 > join * join) return at;
            // Long bearings are stable on the road. Shorten the lead rapidly
            // when a keyboard step takes us off it, without snapping sideways.
            float lead = close ? 2 : Mathf.Max(2, 14 / (1 + 4 * offset2));
            return Advance(lead, close ? .65f : 2);
        }

        // Even a visible destination may be separated by a bend on a narrow
        // bridge. Keep the live marker when the first leg agrees with its bearing.
        public bool TryGetTurn(Vector2 player, Vector2 target, float remaining, bool beyondDial, out Vector2 direction)
        {
            direction = default;
            if (!Active) return false;
            var toTurn = GuidancePoint(player, remaining) - player;
            if (toTurn.sqrMagnitude < .16f) return false;
            direction = toTurn.normalized;
            return beyondDial || CloseTurn(remaining) ||
                   Vector2.Dot(direction, (target - player).normalized) < .985f;
        }

        public Vector2 LookAhead(float metres) => Advance(metres, float.PositiveInfinity);

        private Vector2 Advance(float metres, float approach)
        {
            var from = MapViewport.Ground(entry);
            Vector2 heading = default;
            float travelled = 0;
            for (int i = 1; i < Count; ++i)
            {
                var to = MapViewport.Ground(this[i]);
                Vector2 delta = to - from;
                float d = delta.magnitude;
                if (d < .001f) continue;
                var direction = delta / d;
                if (travelled > 0 && !float.IsPositiveInfinity(approach) &&
                    Vector2.Dot(heading, direction) < .9f)
                {
                    // Ease onto the next leg. A hard switch from aiming at the
                    // corner to looking 14 m past it can flip the arrow back
                    // and forth when the player crosses a tight switchback.
                    float beyond = Mathf.Max(0, approach - travelled) * 1.5f;
                    return from + direction * Mathf.Min(Mathf.Min(metres, d), beyond);
                }
                if (travelled < approach) heading = direction;
                if (d > metres) return from + direction * metres;
                travelled += d;
                metres -= d;
                from = to;
            }
            return from;
        }
    }
}
