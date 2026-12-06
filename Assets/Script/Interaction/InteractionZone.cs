using UnityEngine;

public class InteractionZone : MonoBehaviour, IWorldInteraction
{
    public GameObject hiddenObject;
    private bool playerInZone;
    private Collider zone;

    private void Start()
    {
        zone = GetComponent<Collider>();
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
        prompt = "E  Interact";
        return playerInZone && WorldInteraction.StillInside(zone, player) && hiddenObject != null && !hiddenObject.activeSelf;
    }

    public void Interact(PlayerController player) => hiddenObject.SetActive(true);
}
