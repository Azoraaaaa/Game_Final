using System;
using UnityEngine;

// Queries run serially on the main thread. Grow only if a densely decorated scene fills the buffer.
internal static class CombatQuery
{
    private static RaycastHit[] contacts = new RaycastHit[24];

    private static Collider[] overlaps = new Collider[8];

    internal static IDamageable Recipient(Collider c)
    {
        // Some guards have a trigger as their main hurtbox. Skip the smaller
        // attacking hand/jaw triggers, quest volumes and area sensors.
        IDamageable target;
        if (c.isTrigger)
        {
            if (!c.TryGetComponent(out target))
            {
                if (!c.TryGetComponent<CombatHurtbox>(out var part) || !part.isActiveAndEnabled) return null;
                target = part.Target;
            }
        }
        else target = c.GetComponentInParent<IDamageable>();
        if (target is EnemyHealthController guard && guard.IsDead) return null;
        if (target is BossController boss && (boss.IsDead || !boss.isActiveAndEnabled ||
            (TimelineManager.Instance && TimelineManager.Instance.IsPlayingCinematic))) return null;
        return target;
    }

    // A cast starting inside a large trigger (for example the guardian) has
    // no entry surface. Check just once at spawn, inside the player capsule.
    internal static IDamageable AtLaunch(PlayerController player, Vector3 point, float radius)
    {
        int count;
        while ((count = Physics.OverlapSphereNonAlloc(point, radius, overlaps,
                   Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide)) == overlaps.Length)
            Array.Resize(ref overlaps, overlaps.Length * 2);
        for (int i = 0; i < count; i++)
        {
            var c = overlaps[i];
            if (c.transform.IsChildOf(player.transform)) continue;
            var recipient = Recipient(c);
            if (recipient != null) return recipient;
        }
        return null;
    }

    internal static bool Cast(PlayerController player, Ray ray, float distance, float radius,
        out RaycastHit closest, out IDamageable recipient)
    {
        closest = default;
        recipient = null;
        if (distance <= .0001f) return false;
        int count;
        do
        {
            count = radius > 0f
                ? Physics.SphereCastNonAlloc(ray, radius, contacts, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide)
                : Physics.RaycastNonAlloc(ray, contacts, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
            if (count < contacts.Length) break;
            Array.Resize(ref contacts, contacts.Length * 2);
        } while (true);

        float nearest = float.PositiveInfinity;
        for (int i = 0; i < count; i++)
        {
            ref var hit = ref contacts[i];
            if (hit.distance >= nearest) continue;
            var c = hit.collider;
            if (player != null && c.transform.IsChildOf(player.transform)) continue;
            var target = Recipient(c);
            if (c.isTrigger && target == null) continue;
            nearest = hit.distance;
            closest = hit;
            recipient = target;
        }
        return closest.collider != null;
    }

    internal static bool Blocked(Vector3 origin, Vector3 point, IDamageable target, PlayerController owner)
    {
        Vector3 offset = point - origin;
        return Cast(owner, new Ray(origin, offset), offset.magnitude, 0f, out _, out var other)
            && other != target;
    }
}
