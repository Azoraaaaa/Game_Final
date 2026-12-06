using UnityEngine;
using TMPro;

public class PlayerInteraction : MonoBehaviour, IWorldInteraction
{
    [SerializeField] private float interactRange = 2f;
    [SerializeField] private LayerMask interactLayer;
    [SerializeField] private TextMeshProUGUI promptText;
    [SerializeField] private Transform raycastOrigin;
    private IInteractable target;

    private void Start()
    {
        if (raycastOrigin == null)
        {
            var attachedCamera = GetComponentInChildren<Camera>();
            raycastOrigin = attachedCamera != null ? attachedCamera.transform : transform;
        }
        if (promptText != null) promptText.gameObject.SetActive(false);
    }

    private void OnEnable() => WorldInteraction.Register(this);
    private void OnDisable() => WorldInteraction.Unregister(this);

    public bool TryGetInteraction(PlayerController player, out Vector3 point, out string prompt)
    {
        point = default;
        prompt = "E  Interact";
        if (raycastOrigin == null || !Physics.Raycast(raycastOrigin.position, raycastOrigin.forward, out var hit, interactRange, interactLayer))
        {
            target = null;
            return false;
        }
        var next = hit.collider.GetComponent<IInteractable>();
        if (next == null || (next is TreasureChest chest && chest.IsOpened())) return false;
        point = hit.point;
        if (next is TreasureChest) prompt = "E  Open chest";
        if (target == next) return true;
        target = next;
        return false; // Show the new ray target before accepting its first key press.
    }

    public void Interact(PlayerController player) => target?.Interact();
}
