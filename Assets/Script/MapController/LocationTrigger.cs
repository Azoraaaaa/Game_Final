using UnityEngine;

public class LocationTrigger : MonoBehaviour, IWorldInteraction
{
    public static LocationTrigger instance;
    public string locationID;
    [SerializeField, Tooltip("Activate as soon as the player enters the area, with no E prompt. For a teleporter that " +
        "shares its object with another E interaction, such as the altar.")]
    private bool activateOnEnter;
    private bool playerIsInZone;
    private Collider zone;
    private string prompt;
    private string discoveryKey;

    protected virtual void Awake() => instance = this;
    protected void OnEnable()
    {
        zone = GetComponent<Collider>();
        prompt = "E  Activate " + locationID;
        discoveryKey = MapLocation.DiscoveryKey(gameObject.scene, locationID);
        WorldInteraction.Register(this);
    }

    protected void OnDisable()
    {
        WorldInteraction.Unregister(this);
        playerIsInZone = false;
    }

    protected void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag("Player") || GameManager.Instance == null) return;
        playerIsInZone = true;
        GameManager.Instance.isNearTeleporter = true;
        // Trigger messages reach a disabled component too, so only an enabled one activates.
        if (activateOnEnter && isActiveAndEnabled) Interact(other.GetComponent<PlayerController>());
    }

    protected void OnTriggerExit(Collider other)
    {
        if (!other.CompareTag("Player") || GameManager.Instance == null) return;
        playerIsInZone = false;
        GameManager.Instance.isNearTeleporter = false;
    }

    public bool TryGetInteraction(PlayerController player, out Vector3 point, out string text)
    {
        point = transform.position;
        text = prompt;
        return !activateOnEnter && playerIsInZone && WorldInteraction.StillInside(zone, player) &&
            GameManager.Instance != null && !GameManager.Instance.discoveredLocations.Contains(discoveryKey);
    }

    public void Interact(PlayerController player)
    {
        if (!playerIsInZone || !GameManager.Instance.discoveredLocations.Add(discoveryKey)) return;
        UIManager.instance?.ShowNotification("Teleportation Point Activated", 2f);
        OnActivated();
    }

    protected virtual void OnActivated() { }
}
