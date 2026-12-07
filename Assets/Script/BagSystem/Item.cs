using UnityEngine;

public class Item : WorldPickup
{
    public string itemName;
    public int quantity;
    public Sprite sprite;
    public string itemDescription;
    public float pickupDelay = 1f;

    private const float DropRadius = 0.3f;
    private float readyAt;
    private bool collecting;
    private SpriteRenderer droppedIcon;
    // Set by the scene's GatherRespawner for natural gather points. Dropped items never have one.
    internal GatherRespawner respawner;

    protected override string PickupName => InventoryController.GetDisplayName(itemName);
    protected override bool Available => !collecting && quantity > 0 && Time.time >= readyAt &&
        InventoryController.instance != null;

    protected override void OnEnable()
    {
        base.OnEnable();
        readyAt = Time.time + pickupDelay;
    }

    protected override void Collect()
    {
        var inventory = InventoryController.instance;
        if (!Available) return;
        collecting = true;
        try
        {
            int remaining = inventory.AddItem(itemName, quantity, sprite, itemDescription, gameObject.tag);
            int accepted = quantity - remaining;
            quantity = remaining;
            string result = "";
            if (accepted > 0)
            {
                var wallet = UIController.instance;
                int needed = wallet != null && wallet.HerbQuestPending ? wallet.GetHerbRequirement(itemName) : 0;
                int held = inventory.GetItemCount(itemName);
                if (itemName == InventoryController.MoneyKey)
                    result = $"Collected {accepted} gold. Wallet: {UIController.instance.Coins}.";
                else if (needed > 0 && held <= needed)
                    result = $"{PickupName} +{accepted}  ({held}/{needed} for Herran).";
                else if (needed > 0 && itemName == "Dreamshroom")
                    result = $"{PickupName} +{accepted}  ({needed}/{needed} for Herran, {held - needed} spare{(held - needed == 1 ? "" : "s")} for Marro).";
                else if (needed > 0)
                    result = $"{PickupName} +{accepted}  ({needed}/{needed} for Herran).";
                else if (itemName == "Dreamshroom")
                    result = $"{PickupName} +{accepted}. Marro buys spares at the dock.";
                else result = $"Picked up {PickupName} x{accepted}.";
            }
            if (remaining > 0)
            {
                string capacity = itemName == InventoryController.MoneyKey
                    ? $"Wallet full. {remaining} gold left here." : $"Bag full. {PickupName} x{remaining} left here.";
                result = accepted > 0 ? result + " " + capacity : capacity;
            }
            var ui = UIManager.instance;
            if (accepted > 0 && ui != null)
                ui.ShowFirstPickup(itemName, sprite, PickupName, inventory.PickupPurpose(itemName, itemDescription));
            ui?.ShowPickupResult(result);
            if (remaining == 0)
            {
                if (respawner != null) respawner.Deplete(this);
                else Destroy(gameObject);
            }
        }
        finally { collecting = false; }
    }

    public static bool TrySpawnDropped(ItemSlot slot, PlayerController player, out string reason)
    {
        if (slot == null || slot.quantity <= 0 || string.IsNullOrEmpty(slot.itemName))
        {
            reason = "Select an item to drop.";
            return false;
        }
        if (slot.sprite == null)
        {
            reason = "This item has no drop icon.";
            return false;
        }
        if (player == null || !TryGetDropPosition(player, out var position))
        {
            reason = "Move to clear, level ground to drop an item.";
            return false;
        }

        var dropped = new GameObject(slot.itemName);
        try
        {
            dropped.tag = string.IsNullOrEmpty(slot.worldTag) ? "Untagged" : slot.worldTag;
        }
        catch (UnityException)
        {
            Destroy(dropped);
            reason = "This item's world tag is unavailable.";
            return false;
        }

        dropped.transform.position = position;
        var trigger = dropped.AddComponent<SphereCollider>();
        trigger.radius = DropRadius;
        trigger.isTrigger = true;
        var body = dropped.AddComponent<Rigidbody>();
        body.isKinematic = true;
        body.useGravity = false;

        var icon = new GameObject("Icon").AddComponent<SpriteRenderer>();
        icon.transform.SetParent(dropped.transform, false);
        icon.sprite = slot.sprite;
        var size = slot.sprite.bounds.size;
        icon.transform.localScale = Vector3.one * (0.6f / Mathf.Max(size.x, size.y, 0.01f));

        var item = dropped.AddComponent<Item>();
        item.quantity = 1;
        item.itemName = slot.itemName;
        item.sprite = slot.sprite;
        item.itemDescription = slot.itemDescription;
        item.droppedIcon = icon;
        reason = null;
        return true;
    }

    private static bool TryGetDropPosition(PlayerController player, out Vector3 position)
    {
        position = default;
        if (!player.TryGetComponent<CharacterController>(out var body) || !body.enabled) return false;
        var bounds = body.bounds;
        var feet = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
        int groundMask = player.surfaceLayer | LayerMask.GetMask("Dock");
        float reach = Mathf.Max(1.4f, bounds.extents.x + DropRadius + 0.4f);
        for (int i = 0; i < 4; i++)
        {
            var direction = Quaternion.AngleAxis(i * 90f, Vector3.up) * player.transform.forward;
            var target = feet + direction * reach;
            if (!Physics.Raycast(target + Vector3.up * 0.8f, Vector3.down, out var ground,
                    1.6f, groundMask, QueryTriggerInteraction.Ignore) ||
                Vector3.Angle(ground.normal, Vector3.up) > body.slopeLimit) continue;

            var candidate = ground.point + Vector3.up * 0.45f;
            if (Physics.CheckSphere(candidate, DropRadius, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ||
                Physics.Linecast(bounds.center, candidate, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                continue;
            position = candidate;
            return true;
        }
        return false;
    }

    protected override void LateUpdate()
    {
        base.LateUpdate();
        if (droppedIcon == null) return;
        var player = PlayerController.instance;
        if (player != null && player.cam != null)
            droppedIcon.transform.rotation = player.cam.transform.rotation;
    }
}
