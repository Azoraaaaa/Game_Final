using UnityEngine;

public class EnemyAttack : MonoBehaviour
{
    [Header("攻击设置")]
    [SerializeField] private float attackDamage = 10f; // 攻击伤害
    [SerializeField] private string playerTag = "Player"; // 玩家标签
    
    private EnemyController enemyController;

    private void Awake()
    {
        enemyController = GetComponentInParent<EnemyController>();
    }

    private void OnTriggerEnter(Collider other)
    {
        if (enemyController != null && other is CharacterController && other.CompareTag(playerTag))
            enemyController.HitPlayer(attackDamage);
    }
}
