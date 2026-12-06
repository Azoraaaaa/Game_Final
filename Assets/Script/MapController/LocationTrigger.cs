using UnityEngine;

public class LocationTrigger : MonoBehaviour, IWorldInteraction
{
    public static LocationTrigger instance;
    public string locationID;
    private bool playerIsInZone;
    private Collider zone;
    private string prompt;

    protected virtual void Awake() => instance = this;
    protected void OnEnable()
    {
        zone = GetComponent<Collider>();
        prompt = "E  Activate " + locationID;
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
        return playerIsInZone && WorldInteraction.StillInside(zone, player) &&
            GameManager.Instance != null && !GameManager.Instance.discoveredLocations.Contains(locationID);
    }

    public void Interact(PlayerController player)
    {
        if (!playerIsInZone || !GameManager.Instance.discoveredLocations.Add(locationID)) return;
        UIManager.instance?.ShowNotification("Teleportation Point Activated", 2f);
        OnActivated();
    }

    protected virtual void OnActivated() { }
}
