using System.Collections.Generic;
using UnityEngine;

public interface IDamageable
{
    void TakeDamage(float amount);
}

// One recipient per attack, even when several limbs or colliders make contact.
internal sealed class AttackHits
{
    private readonly HashSet<IDamageable> targets = new();

    internal void Clear() => targets.Clear();

    internal void Hit(Collider collider, float amount)
    {
        var target = collider.GetComponentInParent<IDamageable>();
        if (target != null && targets.Add(target))
            target.TakeDamage(amount);
    }
}
