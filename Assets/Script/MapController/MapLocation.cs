
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class MapLocation : MonoBehaviour
{
    public string locationID; // 每个地点的唯一标识符
    public Transform teleportDestination; // 为该地点设置一个传送目标点
    public GameObject undiscoveredVisual; // 地点未被发现时的视觉效果
    public GameObject discoveredVisual; // 地点被发现后的视觉效果
    public Button teleportButton; // 传送按钮

    private bool isDiscovered = false;

    // Different levels have a Cave, Ruin and Spot1 of their own.
    internal static string DiscoveryKey(Scene scene, string id) => scene.path + ":" + id;

    internal void RefreshDiscovery()
    {
        var game = GameManager.Instance;
        SetDiscovered(game != null && game.discoveredLocations.Contains(DiscoveryKey(gameObject.scene, locationID)));
    }

    void Start()
    {
        if (string.IsNullOrEmpty(locationID))
        {
            Debug.LogError("Location ID is not set for " + gameObject.name);
        }

        // 初始化时，根据GameManager的数据设置状态
        if (GameManager.Instance != null)
        {
            RefreshDiscovery();
        }

        if (teleportButton != null)
        {
            teleportButton.onClick.AddListener(TeleportPlayer);
        }
    }

    // A teleport starts beside a teleporter, on foot. Aboard, the near-teleporter flag can be left over from the
    // shore: boarding switches the CharacterController off, so leaving the teleporter's area goes unnoticed.
    private static bool CanTeleportFromHere =>
        GameManager.Instance != null && GameManager.Instance.isNearTeleporter &&
        (PlayerController.instance == null || !PlayerController.instance.IsAboard);

    public void SetDiscovered(bool discovered)
    {
        isDiscovered = discovered;
        undiscoveredVisual.SetActive(!isDiscovered);
        discoveredVisual.SetActive(isDiscovered);

        // The button works for a discovered place with a destination, from beside a teleporter, on foot.
        // The open map pauses the game, so none of this changes while it is open: one check when it opens is enough.
        teleportButton.interactable = isDiscovered && CanTeleportFromHere && teleportDestination != null;
    }

    void TeleportPlayer()
    {
        // Only the map on top teleports. Under the bag or the story screen the buttons stay interactable, and
        // keyboard navigation (WASD or the arrow keys, then Enter) could still press one.
        var map = MapController.Holding(transform);
        if (map == null || !map.IsOnTop) return;
        if (!isDiscovered) return;

        // 检查玩家是否在传送点附近
        if (GameManager.Instance.isNearTeleporter)
        {
            if (teleportDestination == null)
            {
                Debug.LogError("Teleport destination not set for location: " + locationID);
                return;
            }

            var player = PlayerController.instance;
            if (player == null || GameManager.Instance.player != player.gameObject ||
                player.gameObject.scene != teleportDestination.gameObject.scene)
            {
                Debug.LogError("GameManager or Player not found!");
                return;
            }
            // The near-teleporter flag outlives boarding, so without this the boat could teleport at sea.
            if (player.IsAboard) return;

            Debug.Log("Teleporting player to " + locationID);

            // Everything happens now, in the click. The open map has paused the game, so a delay in scaled time
            // (Invoke, WaitForSeconds) would wait until the map closes.
            // A jump, dash or roll in flight would carry on along its old heading once time runs again.
            player.HaltMoves();
            player.Relocate(GroundBelow(teleportDestination.position, player), player.transform.rotation);
            // Teleporting away on foot must not strand the boat: an empty boat goes to a remembered berth
            // near the destination, or near home when none is (Boat.ReturnToBerthNear).
            Boat.RecallEmptyBoats(player);
            // The cameras stood still during the pause and would glide over from the old place for about a second
            // after the map closes. Forgetting their previous state makes their next update cut to the destination.
            CinemachineCore.ResetCameraState();
            map.CloseMap();
        }
        else
        {
            // 如果玩家不在传送点附近，则显示提示信息
            UIManager.instance.ShowNotification("需要先靠近一个传送点才能传送", 2f);
        }
    }

    // A destination sits inside its teleporter, about 2.5 m above the ground. The player's ground check counts that
    // trigger as ground, so a player put there would hang in the air until leaving it. Land on the real ground below
    // instead (the destination itself when nothing solid lies within 10 m).
    private static Vector3 GroundBelow(Vector3 point, PlayerController player)
    {
        int ground = player.surfaceLayer | LayerMask.GetMask("Dock");
        return Physics.Raycast(point + Vector3.up * 0.5f, Vector3.down, out var hit, 10f, ground, QueryTriggerInteraction.Ignore)
            ? hit.point + Vector3.up * 0.1f
            : point;
    }
}
