using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.SceneManagement;

// Authored destination for a travel point. Its discovery trigger, not an icon position,
// is the shared world anchor on both maps. Selection and travel are separate actions.
public sealed class MapLocation : MonoBehaviour
{
    public string locationID;
    public Transform teleportDestination;
    internal Transform Anchor { get; private set; }
    internal string Caption { get; private set; }
    private string key;

    internal static string DiscoveryKey(Scene scene, string id) => scene.path + ":" + id;
    internal bool Discovered => key != null && GameManager.Instance != null &&
        GameManager.Instance.discoveredLocations.Contains(key);

    internal void Bind(LocationTrigger trigger, string caption)
    {
        key = DiscoveryKey(gameObject.scene, locationID);
        Anchor = trigger.transform;
        Caption = caption;
    }

    internal string TravelRestriction
    {
        get
        {
            if (!Discovered) return "Visit this point to activate it.";
            if (teleportDestination == null) return "Destination unavailable.";
            if (PlayerController.instance != null && PlayerController.instance.IsAboard)
                return "Disembark before using fast travel.";
            if (!GameManager.Instance.isNearTeleporter) return "Stand at a travel point to depart.";
            return null;
        }
    }

    internal void Travel()
    {
        var map = MapController.Holding(transform);
        if (map == null || !map.IsOnTop || TravelRestriction != null) return;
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
