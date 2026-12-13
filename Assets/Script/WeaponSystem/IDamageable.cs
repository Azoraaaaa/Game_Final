using System.Collections.Generic;
using UnityEngine;

public interface IDamageable
{
    void TakeDamage(float amount);
}

// Keep this set for the whole move, including multi-limb and multi-collider contacts.
internal sealed class AttackHits
{
    private readonly HashSet<IDamageable> targets = new();

    internal void Clear() => targets.Clear();

    internal void Hit(Collider collider, float amount, Vector3 origin, PlayerController owner, bool area = false)
    {
        var target = CombatQuery.Recipient(collider);
        if (target == null || targets.Contains(target) || amount <= 0f) return;

        // A ground-level effect must see the body, not just the feet behind
        // the next plank. A solid wall between it and the torso still blocks.
        Vector3 point = area ? collider.bounds.center :
            collider is MeshCollider mesh && !mesh.convex ? collider.bounds.ClosestPoint(origin) : collider.ClosestPoint(origin);
        // A backswing can pass through a second creature behind the player.
        if (!area && owner && Vector3.Dot(point - origin, owner.transform.forward) < -.05f) return;
        if (CombatQuery.Blocked(origin, point, target, owner)) return;
        targets.Add(target);
        target.TakeDamage(amount);
        if (owner != null) owner.ConfirmHit(point);
    }
}
