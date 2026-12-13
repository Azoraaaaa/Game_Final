using UnityEngine;

// Only explicitly marked bone triggers can receive damage. An enemy's attack
// triggers and proximity sensors never expand the area a player can hit.
[DisallowMultipleComponent, RequireComponent(typeof(Collider))]
public sealed class CombatHurtbox : MonoBehaviour
{
    internal IDamageable Target { get; private set; }

    private void Awake() => Target = GetComponentInParent<IDamageable>();
}
