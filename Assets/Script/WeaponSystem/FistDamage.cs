using UnityEngine;

public class FistDamage : MonoBehaviour
{
    public float damage;
    private PlayerController owner;

    private void Awake()
    {
        // Hand and foot hitboxes belong to the player. Arrows and magic share this damage component.
        owner = GetComponentInParent<PlayerController>();
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Enemy"))
        {
            if (owner != null && !owner.IsTrainingWeaponEquipped(TrainingSkill.Fist)) return;
            EnemyHealthController enemy = other.GetComponent<EnemyHealthController>();
            if (enemy != null)
            {
                enemy.TakeDamage(damage);
                Debug.Log("Hit enemy with fist!");
            }
        }
    }
}
