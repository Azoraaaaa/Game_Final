using UnityEngine;

public class Item : WorldPickup
{
    public string itemName;
    public int quantity;
    public Sprite sprite;
    public string itemDescription;
    public float pickupDelay = 1f;

    private const float DropRadius = 0.3f;
    private const float IconHeight = 0.45f;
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
            // One sound for each pickup that takes something: coins clink, anything else pops. A full bag stays silent.
            var feedback = UIController.instance;
            if (accepted > 0 && feedback != null)
            {
                if (itemName == InventoryController.MoneyKey) feedback.PlayCoinSound();
                else feedback.PlayPickupSound();
            }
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
        var inventory = InventoryController.instance;
        var look = inventory != null ? inventory.FindDropModel(slot.itemName) : null;
        if (look == null && slot.sprite == null)
        {
            reason = "This item has nothing to show on the ground.";
            return false;
        }
        if (player == null || !player.TryGetComponent<CharacterController>(out var body) || !body.enabled)
        {
            reason = "Move to clear, level ground to drop an item.";
            return false;
        }

        // Built switched off, so nothing shows or answers E before it has a place.
        var dropped = new GameObject(slot.itemName);
        dropped.SetActive(false);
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

        SpriteRenderer icon = null;
        Bounds shape;
        if (look != null) shape = AddModel(dropped.transform, look);
        else
        {
            // Items with no world model, such as shop goods, still drop as their bag icon.
            icon = new GameObject("Icon").AddComponent<SpriteRenderer>();
            icon.transform.SetParent(dropped.transform, false);
            icon.transform.localPosition = Vector3.up * IconHeight;
            icon.sprite = slot.sprite;
            var size = slot.sprite.bounds.size;
            icon.transform.localScale = Vector3.one * (0.6f / Mathf.Max(size.x, size.y, 0.01f));
            shape = new Bounds(Vector3.up * IconHeight, Vector3.one * DropRadius * 2f);
        }
        if (!TryPlace(dropped.transform, shape, player, body))
        {
            Destroy(dropped);
            reason = "Move to clear, level ground to drop an item.";
            return false;
        }

        // The trigger covers the whole model, so E reaches it from any side.
        var trigger = dropped.AddComponent<BoxCollider>();
        trigger.isTrigger = true;
        trigger.center = shape.center;
        trigger.size = Vector3.Max(shape.size, Vector3.one * DropRadius * 2f);
        var physicsBody = dropped.AddComponent<Rigidbody>();
        physicsBody.isKinematic = true;
        physicsBody.useGravity = false;

        var item = dropped.AddComponent<Item>();
        item.quantity = 1;
        item.itemName = slot.itemName;
        item.sprite = slot.sprite;
        item.itemDescription = slot.itemDescription;
        item.droppedIcon = icon;
        dropped.SetActive(true);
        reason = null;
        return true;
    }

    // Copies the look of the item's world model onto the drop, resting on the root's origin.
    private static Bounds AddModel(Transform root, InventoryController.DropModel look)
    {
        var visual = Instantiate(look.model, root, false);
        visual.name = look.model.name;
        var t = visual.transform;
        t.localPosition = Vector3.zero;
        t.localRotation = Quaternion.Euler(look.rotation) * t.localRotation;
        t.localScale *= look.scale > 0f ? look.scale : 1f;
        // The drop brings its own trigger and pickup, so the copy keeps only what draws.
        foreach (var behaviour in visual.GetComponentsInChildren<MonoBehaviour>(true))
            if (behaviour != null) DestroyImmediate(behaviour);
        foreach (var collider in visual.GetComponentsInChildren<Collider>(true)) DestroyImmediate(collider);
        foreach (var body in visual.GetComponentsInChildren<Rigidbody>(true)) DestroyImmediate(body);
        if (look.material != null)
            foreach (var renderer in visual.GetComponentsInChildren<Renderer>(true))
            {
                var materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++) materials[i] = look.material;
                renderer.sharedMaterials = materials;
            }

        bool measured = false;
        var shape = new Bounds();
        var toRoot = root.worldToLocalMatrix;
        foreach (var filter in visual.GetComponentsInChildren<MeshFilter>(true))
        {
            var mesh = filter.sharedMesh;
            if (mesh == null) continue;
            var toLocal = toRoot * filter.transform.localToWorldMatrix;
            var b = mesh.bounds;
            for (int corner = 0; corner < 8; corner++)
            {
                var p = toLocal.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents, new Vector3(
                    (corner & 1) == 0 ? -1f : 1f, (corner & 2) == 0 ? -1f : 1f, (corner & 4) == 0 ? -1f : 1f)));
                if (measured) shape.Encapsulate(p);
                else
                {
                    shape = new Bounds(p, Vector3.zero);
                    measured = true;
                }
            }
        }
        if (!measured) return new Bounds(Vector3.up * IconHeight, Vector3.one * DropRadius * 2f);
        // Centre the model over the origin and stand its lowest point on it.
        var offset = new Vector3(-shape.center.x, -shape.min.y, -shape.center.z);
        t.localPosition += offset;
        shape.center += offset;
        return shape;
    }

    // Tries in front of the player, then right, behind and left: walkable ground, clear of walls, in sight.
    private static bool TryPlace(Transform root, Bounds shape, PlayerController player, CharacterController body)
    {
        var bounds = body.bounds;
        var feet = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
        int groundMask = player.surfaceLayer | LayerMask.GetMask("Dock");
        float reach = Mathf.Max(1.4f, bounds.extents.x + new Vector2(shape.extents.x, shape.extents.z).magnitude + 0.4f);
        var forward = Vector3.ProjectOnPlane(player.transform.forward, Vector3.up);
        forward = forward.sqrMagnitude > 0.0001f ? forward.normalized : Vector3.forward;
        // The ground under the drop is judged by its slope; only what stands on it can block the drop.
        float bottom = Mathf.Max(shape.min.y, 0.08f), top = Mathf.Max(shape.max.y, bottom + 0.05f);
        var space = new Bounds(new Vector3(shape.center.x, (bottom + top) * 0.5f, shape.center.z),
            new Vector3(shape.size.x, top - bottom, shape.size.z));
        for (int i = 0; i < 4; i++)
        {
            var direction = Quaternion.AngleAxis(i * 90f, Vector3.up) * forward;
            var target = feet + direction * reach;
            if (!Physics.Raycast(target + Vector3.up * 0.8f, Vector3.down, out var ground,
                    1.6f, groundMask, QueryTriggerInteraction.Ignore) ||
                Vector3.Angle(ground.normal, Vector3.up) > body.slopeLimit) continue;

            // Lie along the ground, facing away from the player.
            var rotation = Quaternion.FromToRotation(Vector3.up, ground.normal) * Quaternion.LookRotation(direction);
            if (Physics.CheckBox(ground.point + rotation * space.center, space.extents, rotation,
                    Physics.DefaultRaycastLayers & ~groundMask, QueryTriggerInteraction.Ignore) ||
                Physics.Linecast(bounds.center, ground.point + Vector3.up * IconHeight, Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore))
                continue;
            root.SetPositionAndRotation(ground.point, rotation);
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
