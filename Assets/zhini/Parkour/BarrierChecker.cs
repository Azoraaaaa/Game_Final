using UnityEngine;

public class BarrierChecker : MonoBehaviour
{
    public Vector3 rayOffset = new Vector3(0, 0.2f, 0);
    public float rayLength = 0.9f;
    public LayerMask BarrierLayer;
    public float HeightRayLength = 6f;

    public BarrierInfo CheckBarrier() =>
        TryGetComponent<CharacterController>(out var body) ? CheckBarrier(body) : default;

    public BarrierInfo CheckBarrier(CharacterController body)
    {
        var info = new BarrierInfo();
        var origin = transform.TransformPoint(rayOffset);
        var forward = transform.forward;
        if (!Physics.Raycast(origin, forward, out info.hitInfo, rayLength, BarrierLayer, QueryTriggerInteraction.Ignore))
            return info;

        info.hitFound = true;
        var inward = Vector3.ProjectOnPlane(-info.hitInfo.normal, Vector3.up).normalized;
        if (Vector3.Dot(inward, forward) < 0.5f || Vector3.Angle(info.hitInfo.normal, Vector3.up) <= body.slopeLimit)
            return info;

        var bounds = body.bounds;
        float radius = Mathf.Min(bounds.extents.x, bounds.extents.z);
        float clearance = Mathf.Max(0.03f, body.skinWidth);
        var lip = info.hitInfo.point + inward * clearance;
        if (!FindTop(lip, info.hitInfo.collider, body.slopeLimit, out info.heightInfo)) return info;

        // Hands match the lip. The body needs room a full radius onto the same walkable surface.
        var standPoint = lip + inward * radius;
        if (!FindTop(standPoint, info.hitInfo.collider, body.slopeLimit, out var floor)) return info;
        float rise = floor.point.y - bounds.min.y;
        if (rise <= 0f) return info;

        int solid = Physics.AllLayers & ~LayerMask.GetMask("Player");
        var upper = new Vector3(bounds.center.x, bounds.max.y - radius, bounds.center.z);
        if (Physics.SphereCast(upper, radius, Vector3.up, out _, rise, solid, QueryTriggerInteraction.Ignore))
            return info;

        // Lift the query clear of the supporting slope while testing the standing capsule.
        float footClearance = clearance + radius * (1f / floor.normal.y - 1f);
        var lower = floor.point + Vector3.up * (radius + footClearance);
        var top = lower + Vector3.up * Mathf.Max(0f, bounds.size.y - 2f * radius);
        if (Physics.CheckCapsule(lower, top, radius, solid, QueryTriggerInteraction.Ignore)) return info;

        var approach = Vector3.ProjectOnPlane(floor.point - bounds.center, Vector3.up);
        info.HeightHitFound = !Physics.CapsuleCast(lower - approach, top - approach, radius,
            approach.normalized, out _, approach.magnitude, solid, QueryTriggerInteraction.Ignore);
        return info;
    }

    private bool FindTop(Vector3 point, Collider wall, float slopeLimit, out RaycastHit hit)
    {
        var origin = point + Vector3.up * HeightRayLength;
        return wall.Raycast(new Ray(origin, Vector3.down), out hit, HeightRayLength) &&
               hit.normal.y > 0f && Vector3.Angle(hit.normal, Vector3.up) <= slopeLimit;
    }

    public struct BarrierInfo
    {
        public bool hitFound;
        public RaycastHit hitInfo;
        public RaycastHit heightInfo;
        public bool HeightHitFound;
    }
}
