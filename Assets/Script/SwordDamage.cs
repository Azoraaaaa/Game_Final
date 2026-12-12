using UnityEngine;

public class SwordDamage : MonoBehaviour
{
    public static SwordDamage instance;
    private PlayerController owner;
    private void Awake()
    {
        instance = this;
        owner = GetComponentInParent<PlayerController>();
    }

    public float damage;
    private readonly AttackHits hits = new();
    private bool swinging;

    internal void BeginSwing()
    {
        hits.Clear();
        swinging = true;
    }

    internal void EndSwing() => swinging = false;

    private void OnDisable() => EndSwing();
    private void OnTriggerEnter(Collider other) => Hit(other);
    private void OnTriggerStay(Collider other) => Hit(other);

    private void Hit(Collider other)
    {
        if (swinging && !PlayerController.ActionsLocked && owner != null &&
            owner.IsTrainingWeaponEquipped(TrainingSkill.Sword))
            hits.Hit(other, damage);
    }
}
