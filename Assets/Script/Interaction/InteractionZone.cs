using UnityEngine;

public class InteractionZone : MonoBehaviour, IWorldInteraction
{
    public GameObject hiddenObject;
    [SerializeField] private string requiredItemName;
    internal string RequiredItemName => requiredItemName;
    private bool playerInZone;
    private Collider zone;
    private string interactionPrompt;

    private void Start()
    {
        zone = GetComponent<Collider>();
        interactionPrompt = string.IsNullOrEmpty(requiredItemName) ? "E  Interact" : $"E  Place {requiredItemName}";
        if (hiddenObject != null) hiddenObject.SetActive(false);
    }

    private void OnEnable() => WorldInteraction.Register(this);
    private void OnDisable()
    {
        WorldInteraction.Unregister(this);
        playerInZone = false;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Player")) playerInZone = true;
    }

    private void OnTriggerExit(Collider other)
    {
        if (other.CompareTag("Player")) playerInZone = false;
    }

    public bool TryGetInteraction(PlayerController player, out Vector3 point, out string prompt)
    {
        point = transform.position;
        prompt = interactionPrompt;
        return playerInZone && WorldInteraction.StillInside(zone, player) && hiddenObject != null && !hiddenObject.activeSelf;
    }

    public void Interact(PlayerController player)
    {
        if (!TryGetInteraction(player, out _, out _)) return;
        if (string.IsNullOrEmpty(requiredItemName))
        {
            hiddenObject.SetActive(true);
            return;
        }

        var bag = InventoryController.instance;
        if (bag == null || !bag.TryRemoveOne(requiredItemName))
        {
            UIManager.instance?.ShowPickupResult($"Bring the {requiredItemName} to this pedestal.");
            return;
        }
        hiddenObject.SetActive(true);
        bag.NotifyItemsChanged();
        UIManager.instance?.ShowPickupResult($"{requiredItemName} placed.");
    }
}
