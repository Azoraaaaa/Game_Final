using UnityEngine;

public class FistDamage : MonoBehaviour
{
    public float damage;
    private PlayerController owner;
    private readonly AttackHits projectileHits = new();

    private void Awake()
    {
        // Hand and foot hitboxes belong to the player. Arrows and magic share this damage component.
        owner = GetComponentInParent<PlayerController>();
    }

    private void OnTriggerEnter(Collider other) => Hit(other);

    // A hand can already overlap the body when the next punch starts.
    private void OnTriggerStay(Collider other)
    {
        if (owner != null) Hit(other);
    }

    private void Hit(Collider other)
    {
        if (owner == null)
        {
            projectileHits.Hit(other, damage);
            return;
        }
        if (owner.IsTrainingWeaponEquipped(TrainingSkill.Fist) &&
            owner.activeWeapon.TryGetComponent<FistFight>(out var fist))
            fist.Hit(other, damage);
    }
}
