using System.Collections.Generic;
using UnityEngine;

public class Boat : MonoBehaviour
{
    [Header("船只设置")]
    [SerializeField] private float boatSpeed = 5f;
    [SerializeField] private float rotationSpeed = 100f;
    [SerializeField] private Transform playerStandPoint;
    
    [Header("检测设置")]
    [SerializeField] private float dockingDistance = 2f;
    [SerializeField] private LayerMask dockLayer;
    
    [Header("调试")]
    [SerializeField] private bool showDebugLogs = true;
    
    private bool isOccupied = false;
    private PlayerController playerController;
    
    // 保存玩家原始状态
    private Transform originalPlayerParent;
    private bool originalCanMove;
    private CharacterController playerCC;
    private Animator playerAnimator;
    private BoxCollider hull;
    private readonly Collider[] obstacles = new Collider[32];

    // Where the boat lay when it was boarded or left at each dock; a respawn or a map teleport brings the
    // empty boat back to one.
    private readonly Dictionary<DockingPoint, Pose> berths = new Dictionary<DockingPoint, Pose>();
    
    private void Start()
    {
        hull = GetComponent<BoxCollider>();
        ValidateSetup();
    }
    
    private void LateUpdate()
    {
        if (isOccupied)
        {
            HandleBoatMovement();
            
            // 确保玩家始终在正确位置和姿态
            UpdatePlayerPosition();
        }
    }

    private void UpdatePlayerPosition()
    {
        if (playerController != null && playerStandPoint != null)
        {
            // 确保CharacterController禁用
            if (playerCC != null && playerCC.enabled)
            {
                playerCC.enabled = false;
            }

            // 直接设置位置和旋转
            playerController.transform.position = playerStandPoint.position;
            playerController.transform.rotation = playerStandPoint.rotation;

            // 确保动画正确
            if (playerAnimator != null)
            {
                playerAnimator.SetFloat("Speed", 0);
            }
        }
    }
    
    private void HandleBoatMovement()
    {
        if (!isOccupied || playerController == null) return;

        // Dialogue, menus and lessons hold the boat still, as they hold the player on foot.
        if (PlayerController.ControlLocked) return;

        // 获取输入
        Vector2 steer = PlayerController.ReadMovement();
        float horizontal = steer.x;
        float vertical = steer.y;

        if (Mathf.Abs(horizontal) > 0.1f || Mathf.Abs(vertical) > 0.1f)
        {
            // Steer relative to the passenger's camera, or the main camera when the player has none.
            Camera view = playerController.cam != null ? playerController.cam : Camera.main;
            if (view == null) return;

            // 获取相机的前向和右向量（忽略Y轴）
            Vector3 cameraForward = view.transform.forward;
            cameraForward.y = 0;
            cameraForward.Normalize();

            Vector3 cameraRight = view.transform.right;
            cameraRight.y = 0;
            cameraRight.Normalize();

            // 计算移动方向
            Vector3 moveDirection = (cameraForward * vertical + cameraRight * horizontal).normalized;

            if (moveDirection.sqrMagnitude > 0f) Steer(moveDirection, Time.deltaTime);
        }
    }

    // A kinematic boat can otherwise turn its stern through a pier, even with a cast at the bow.
    // Check the whole hull after each small turn and each step, including on long frames.
    private void Steer(Vector3 direction, float seconds)
    {
        if (hull == null || seconds <= 0f) return;
        var position = transform.position;
        var rotation = transform.rotation;
        var target = Quaternion.LookRotation(direction);
        int steps = Mathf.Max(1, Mathf.CeilToInt(seconds * Mathf.Max(boatSpeed / 0.2f, rotationSpeed / 3f)));
        float dt = seconds / steps;
        for (int i = 0; i < steps; i++)
        {
            var turn = Quaternion.RotateTowards(rotation, target, rotationSpeed * dt);
            bool canTurn = CanOccupy(position, turn);
            if (canTurn) rotation = turn;
            var forward = rotation * Vector3.forward;

            // Turn in place on a U-turn. At a tight berth, allow backing or pushing away first.
            if (canTurn && Vector3.Dot(forward, direction) < 0.5f) continue;
            var step = position + (canTurn ? forward : direction) * (boatSpeed * dt);
            if (CanOccupy(step, rotation)) position = step;
        }
        transform.SetPositionAndRotation(position, rotation);
    }

    private bool CanOccupy(Vector3 position, Quaternion rotation)
    {
        var scale = transform.lossyScale;
        var centre = position + rotation * Vector3.Scale(hull.center, scale);
        var halfSize = Vector3.Scale(hull.size, scale) * 0.5f;
        int count = Physics.OverlapBoxNonAlloc(centre, halfSize, obstacles, rotation,
            playerController.surfaceLayer, QueryTriggerInteraction.Ignore);
        if (count == obstacles.Length) return false;
        for (int i = 0; i < count; i++)
            if (!obstacles[i].transform.IsChildOf(transform)) return false;
        return true;
    }

    public bool CanPlayerBoard()
    {
        return !isOccupied;
    }
    
    public void BoardBoat(PlayerController player)
    {
        if (!isOccupied && player != null)
        {
            isOccupied = true;
            playerController = player;
            
            // 缓存组件引用
            playerCC = player.GetComponent<CharacterController>();
            playerAnimator = player.GetComponent<Animator>();
            
            // A jump, dash or roll in flight stops here; while aboard the player's own update stands down.
            player.HaltMoves();
            player.IsAboard = true;

            // 保存玩家原始状态
            originalPlayerParent = player.transform.parent;
            originalCanMove = player.canMove;
            
            // 禁用玩家移动
            player.canMove = false;
            
            // 禁用CharacterController
            if (playerCC != null)
            {
                playerCC.enabled = false;
            }
            
            // 重置动画状态
            if (playerAnimator != null)
            {
                playerAnimator.SetFloat("Speed", 0);
            }
            
            // 设置父子关系
            player.transform.SetParent(transform);
            
            // 设置玩家在船上的位置
            if (playerStandPoint != null)
            {
                player.transform.position = playerStandPoint.position;
                player.transform.rotation = playerStandPoint.rotation;
            }
            
            if (showDebugLogs)
            {
                Debug.Log($"[{gameObject.name}] 玩家已上船: {player.name}", this);
            }
        }
    }
    
    public void ExitBoat(DockingPoint dockPoint)
    {
        if (dockPoint == null || !Release(playerController, dockPoint.GetExitPosition(), dockPoint.transform.rotation)) return;

        RememberBerth(dockPoint);
        if (showDebugLogs)
        {
            Debug.Log($"[{gameObject.name}] 玩家已在码头点下船: {dockPoint.name}", this);
        }
    }

    // PlayerController.Relocate (respawn, map teleport) takes the passenger off wherever the boat is;
    // the empty boat then goes to a remembered berth near where the player was put, or to the one nearest
    // the spawn point when none lies within BerthReach (ReturnToBerthNear).
    internal bool TryDisembark(PlayerController passenger, Vector3 position, Quaternion rotation)
    {
        if (!Release(passenger, position, rotation)) return false;

        ReturnToBerthNear(position, passenger.SpawnPosition);
        return true;
    }

    private bool Release(PlayerController passenger, Vector3 position, Quaternion rotation)
    {
        if (!isOccupied || passenger == null || playerController != passenger) return false;

        isOccupied = false;
        passenger.IsAboard = false;
        if (playerCC != null && playerCC.enabled) playerCC.enabled = false;
        passenger.transform.SetParent(originalPlayerParent);
        passenger.transform.SetPositionAndRotation(position, rotation);
        // Off the boat the player is on foot again, so the controller always goes back on.
        // (While aboard, a landing coroutine started before boarding may switch it on; UpdatePlayerPosition
        // switches it off again in the same frame.)
        if (playerCC != null) playerCC.enabled = true;
        passenger.canMove = originalCanMove;

        if (playerAnimator != null)
        {
            playerAnimator.SetFloat("Speed", 0);
        }

        playerController = null;
        playerCC = null;
        playerAnimator = null;
        originalPlayerParent = null;
        return true;
    }
    
    public PlayerController GetPlayer()
    {
        return playerController;
    }

    // The departure Timeline carries the player on this point of the deck.
    internal Transform StandPoint => playerStandPoint;
    
    // Remembers where the boat lies now as its berth at this dock (called on boarding and on leaving it there).
    internal void RememberBerth(DockingPoint dock)
    {
        if (dock != null) berths[dock] = new Pose(transform.position, transform.rotation);
    }

    // How far a berth may lie from where the player was put and still count as near. In Level2 the map's
    // Dock, Cun and Cave teleport points are about 10-20 m from their docks' berths, while Enemy is about 82 m
    // from the nearest berth (the cave's) and Ruin about 117 m from the start berth; the cave dock cannot be
    // reached on foot from the plateau. Spot 2 is about 39 m from the SE island's berth, but it cannot be
    // discovered yet and that margin depends on where the boat was left, so re-check it once Spot 2 can be
    // a teleport destination.
    private const float BerthReach = 40f;

    // Puts the empty boat at the remembered berth nearest to `position` (3D distance), so a player put back
    // on land can reach it. When no berth lies within BerthReach, it goes to the berth nearest to `home`
    // (the player's spawn point) instead.
    internal bool ReturnToBerthNear(Vector3 position, Vector3 home)
    {
        if (isOccupied || berths.Count == 0) return false;

        Pose berth = NearestBerth(position);
        if ((berth.position - position).sqrMagnitude > BerthReach * BerthReach) berth = NearestBerth(home);
        transform.SetPositionAndRotation(berth.position, berth.rotation);
        return true;
    }

    private Pose NearestBerth(Vector3 position)
    {
        Pose nearest = default;
        float best = float.MaxValue;
        foreach (Pose berth in berths.Values)
        {
            float distance = (berth.position - position).sqrMagnitude;
            if (distance < best)
            {
                best = distance;
                nearest = berth;
            }
        }
        return nearest;
    }

    // After a respawn or a map teleport, each empty boat in the player's scene goes to a remembered berth near
    // the player, or to the one nearest the spawn point when none lies within BerthReach (ReturnToBerthNear).
    // A boat the player was riding already did this when Relocate took the player off it.
    internal static void RecallEmptyBoats(PlayerController player)
    {
        if (player == null) return;

        foreach (Boat boat in FindObjectsByType<Boat>(FindObjectsInactive.Exclude))
        {
            if (boat.isActiveAndEnabled && boat.gameObject.scene == player.gameObject.scene)
                boat.ReturnToBerthNear(player.transform.position, player.SpawnPosition);
        }
    }
    
    public bool IsOccupied()
    {
        return isOccupied;
    }
    
    public bool CanDock()
    {
        return Physics.CheckSphere(transform.position, dockingDistance, dockLayer);
    }
    
    private void ValidateSetup()
    {
        if (showDebugLogs)
        {
            if (playerStandPoint == null)
            {
                Debug.LogError($"[{gameObject.name}] 未设置玩家站立点！", this);
            }
        }
    }
    
    private void OnDrawGizmos()
    {
        // 显示靠岸检测范围
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, dockingDistance);
        
        // 显示玩家站立点
        if (playerStandPoint != null)
        {
            Gizmos.color = Color.red;
            Gizmos.DrawSphere(playerStandPoint.position, 0.3f);
            Gizmos.DrawLine(transform.position, playerStandPoint.position);
        }
        
        // 显示移动方向（仅在运行时）
        if (Application.isPlaying && isOccupied)
        {
            Gizmos.color = Color.blue;
            Gizmos.DrawLine(transform.position, transform.position + transform.forward * 2f);
        }
    }
}



