using UnityEngine;

public class EnemyTrigger : MonoBehaviour
{
    public bool isPlayerNear = false;

    private void Awake()
    {
        // The combat guards share the chase prefab. Their gems come from their normal death.
        if (TryGetComponent<EnemyHealthController>(out var enemy) && enemy.dropItemPrefabs?.Count > 0)
            enabled = false;
    }

    // Update is called once per frame
    void Update()
    {
        if (isPlayerNear && Time.timeScale > 0f && PlayerController.WeaponAttackPressed())
        {
            Destroy(gameObject);
        }
        
    }
    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Player"))
        {
            isPlayerNear = true;
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (other.CompareTag("Player")) isPlayerNear = false;
    }
}
