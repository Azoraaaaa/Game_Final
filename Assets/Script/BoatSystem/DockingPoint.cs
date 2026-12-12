using UnityEngine;
using TMPro;

public class DockingPoint : MonoBehaviour, IWorldInteraction
{
    [Header("码头设置")]
    [SerializeField] private string dockName = "码头";
    [SerializeField] private float interactRange = 2f;
    [SerializeField] private Transform exitPoint; // 下船点
    
    [Header("任务检查")]
    [SerializeField] private string requiredQuestId = "M01";
    [SerializeField] private bool requireQuestCompletion = true;
    [SerializeField] private bool debugBypassQuestCheck = false; // 调试选项：跳过任务检查
    
    [Header("UI设置")]
    [SerializeField] private TextMeshProUGUI promptText;
    
    [Header("调试")]
    [SerializeField] private bool showDebugLogs = true;
    
    private bool playerInRange = false;
    private bool boatInRange = false;
    private PlayerController nearbyPlayer;
    private Boat nearbyBoat;
    private Collider zone;
    private Collider boatCollider;

    // The exit point (or the dock itself) put down on the ground below it, so the player does not drop
    // from a point that floats above the floor (as the cave dock's point does).
    public Vector3 GetExitPosition()
    {
        Vector3 point = exitPoint != null ? exitPoint.position : transform.position;
        RaycastHit[] hits = Physics.RaycastAll(point + Vector3.up, Vector3.down, 6f,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        float nearest = float.MaxValue;
        Vector3 ground = point;
        foreach (RaycastHit hit in hits)
        {
            // Neither the boat nor the player (riding on it) counts as ground.
            if (hit.collider.GetComponentInParent<Boat>() != null ||
                hit.collider.GetComponentInParent<PlayerController>() != null) continue;
            if (hit.distance < nearest)
            {
                nearest = hit.distance;
                ground = hit.point + Vector3.up * 0.05f;
            }
        }
        return ground;
    }
    
    private void OnEnable() => WorldInteraction.Register(this);
    private void OnDisable() => WorldInteraction.Unregister(this);

    private void Start()
    {
        zone = GetComponent<Collider>();
        ValidateSetup();
        if (promptText != null) promptText.gameObject.SetActive(false);
    }
    
    private void ValidateSetup()
    {
        if (showDebugLogs)
        {
            if (exitPoint == null)
            {
                Debug.LogWarning($"[{gameObject.name}] 未设置下船点，将使用码头点位置作为下船点", this);
            }
            
            // 验证任务ID
            if (requireQuestCompletion && !debugBypassQuestCheck)
            {
                if (QuestManager.Instance == null)
                {
                    Debug.LogWarning($"[{gameObject.name}] 未找到任务管理器！", this);
                }
                else
                {
                    try
                    {
                        QuestManager.Instance.GetQuestStatus(requiredQuestId);
                    }
                    catch (System.Exception e)
                    {
                        Debug.LogError($"[{gameObject.name}] 任务ID '{requiredQuestId}' 无效！请检查任务ID是否正确。错误: {e.Message}", this);
                        // 自动启用调试模式跳过任务检查
                        debugBypassQuestCheck = true;
                        Debug.LogWarning($"[{gameObject.name}] 已自动启用调试模式跳过任务检查", this);
                    }
                }
            }
        }
    }
    
    private void OnTriggerEnter(Collider other)
    {
        if (showDebugLogs)
        {
            Debug.Log($"[{gameObject.name}] 触发器检测到物体: {other.name}", this);
        }
        
        // 检测玩家进入范围
        PlayerController player = other.GetComponent<PlayerController>();
        if (player != null)
        {
            playerInRange = true;
            nearbyPlayer = player;
            
            if (showDebugLogs)
            {
                Debug.Log($"[{gameObject.name}] 玩家进入范围", this);
            }
        }
        
        // 检测船只进入范围
        Boat boat = other.GetComponent<Boat>();
        if (boat != null)
        {
            boatInRange = true;
            nearbyBoat = boat;
            boatCollider = other;
            if (showDebugLogs)
            {
                Debug.Log($"[{gameObject.name}] 船只进入范围: {boat.name}", this);
            }
        }
        

    }
    
    private void OnTriggerExit(Collider other)
    {
        // 检测玩家离开范围
        PlayerController player = other.GetComponent<PlayerController>();
        if (player != null)
        {
            playerInRange = false;
            nearbyPlayer = null;
            
            if (showDebugLogs)
            {
                Debug.Log($"[{gameObject.name}] 玩家离开范围", this);
            }
        }
        
        // 检测船只离开范围
        Boat boat = other.GetComponent<Boat>();
        if (boat != null)
        {
            boatInRange = false;
            nearbyBoat = null;
            boatCollider = null;
            if (showDebugLogs)
            {
                Debug.Log($"[{gameObject.name}] 船只离开范围", this);
            }
        }
        

    }
    
    public bool TryGetInteraction(PlayerController player, out Vector3 point, out string prompt)
    {
        point = transform.position;
        prompt = "E  Board the ship";
        if (!boatInRange || nearbyBoat == null || !WorldInteraction.StillInside(zone, boatCollider)) return false;
        if (nearbyBoat.IsOccupied())
        {
            prompt = "E  Disembark";
            return nearbyBoat.GetPlayer() == player;
        }
        if (!playerInRange || nearbyPlayer != player || !WorldInteraction.StillInside(zone, player) ||
            !nearbyBoat.CanPlayerBoard()) return false;
        // The large mooring volume must reach a boat below the pier. On foot, use the boarding spot.
        var offset = player.transform.position - point;
        offset.y = 0f;
        if (offset.sqrMagnitude > interactRange * interactRange) return false;
        if (!CanUseBoat()) prompt = "E  Check boarding requirements";
        return true;
    }

    public void Interact(PlayerController player)
    {
        // Getting off is never held back by the dock's quest, so the player can't be stranded on the water.
        if (nearbyBoat.IsOccupied())
        {
            nearbyBoat.ExitBoat(this);
            return;
        }
        if (!CanUseBoat())
        {
            UIManager.instance?.ShowNotification("Complete the dock's quest before boarding.", 3f);
            return;
        }
        nearbyBoat.RememberBerth(this);
        nearbyBoat.BoardBoat(player);
    }

    private bool CanUseBoat()
    {
        // 如果不需要检查任务或者在调试模式下
        if (!requireQuestCompletion || debugBypassQuestCheck)
        {
            return true;
        }
        
        // 如果找不到任务系统
        if (QuestManager.Instance == null)
        {
            if (showDebugLogs)
            {
                Debug.LogWarning($"[{gameObject.name}] 未找到任务系统，默认允许使用船只", this);
            }
            return true;
        }
        
        try
        {
            bool questCompleted = QuestManager.Instance.GetQuestStatus(requiredQuestId) == QuestStatus.Completed;
            return questCompleted;
        }
        catch (System.Exception e)
        {
            if (showDebugLogs)
            {
                Debug.LogError($"[{gameObject.name}] 检查任务状态时出错: {e.Message}", this);
            }
            // 如果出错，允许使用船只以避免卡住
            return true;
        }
    }
    
    private void OnDrawGizmos()
    {
        // 显示交互范围
        Gizmos.color = Color.blue;
        Gizmos.DrawWireSphere(transform.position, interactRange);
        
        // 显示下船点
        if (exitPoint != null)
        {
            Gizmos.color = Color.green;
            Gizmos.DrawSphere(exitPoint.position, 0.3f);
            Gizmos.DrawLine(transform.position, exitPoint.position);
        }
    }
}
