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

    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Enemy"))
        {
            if (owner != null && !owner.IsTrainingWeaponEquipped(TrainingSkill.Sword)) return;
            EnemyHealthController enemy = other.GetComponent<EnemyHealthController>();
            if (enemy != null)
            {
                enemy.TakeDamage(damage);
                Debug.Log("Hit enemy with fist!");
            }
        }
    }
}
