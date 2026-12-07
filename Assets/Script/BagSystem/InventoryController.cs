using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class InventoryController : MonoBehaviour
{
    internal const string MoneyKey = "Money";
    public static InventoryController instance =>
        UIController.instance != null ? UIController.instance.Inventory : null;
    public event System.Action ItemsChanged;

    public ItemSlot[] itemSlot;
    public ItemSO[] itemSOs;
    public TextMeshProUGUI CoinsText;
    [SerializeField] private Button useButton;
    [SerializeField] private Button dropButton;
    [SerializeField] private Text actionFeedback;
    [Tooltip("3D models for items dropped from the bag. An item without one drops as its bag icon.")]
    [SerializeField] private DropModel[] dropModels;

    [System.Serializable]
    internal sealed class DropModel
    {
        public string itemName;
        [Tooltip("Prefab or model the item shows on the ground. Only its look is copied.")]
        public GameObject model;
        [Tooltip("Multiplies the model's own scale to match the item's size in the world.")]
        public float scale = 1f;
        [Tooltip("Extra turn for the model, such as laying a sword flat.")]
        public Vector3 rotation;
        [Tooltip("Optional material for every part of the model, when the world item uses a different one.")]
        public Material material;
    }

    private ItemSlot selected;

    public void ToggleBagScreen()
    {
        SetBagOpen(!gameObject.activeSelf);
    }

    public void SetBagOpen(bool open)
    {
        if (instance != this || gameObject.activeSelf == open) return;
        gameObject.SetActive(open);
        if (open)
        {
            UIController.instance.ShowBalance(CoinsText);
            DeselectAllSlots();
        }
        UIController.instance.PanelChanged(gameObject, open);
    }

    public static string GetDisplayName(string key)
    {
        if (key == "Sword") return "Virelith";
        return key == MoneyKey ? "Coin pouch" : key;
    }

    private ItemSO FindDefinition(string key)
    {
        if (itemSOs != null)
            foreach (var item in itemSOs)
                if (item != null && item.itemName == key) return item;
        return null;
    }

    internal DropModel FindDropModel(string key)
    {
        if (dropModels != null && !string.IsNullOrEmpty(key))
            foreach (var entry in dropModels)
                if (entry != null && entry.model != null && entry.itemName == key) return entry;
        return null;
    }

    private static string GetPurpose(string key, ItemSO definition)
    {
        switch (key)
        {
            case "Luminseeds": return "Bring 5 Luminseeds and 5 Dreamshroom to Herran for training.";
            case "Dreamshroom": return "Bring 5 Luminseeds and 5 Dreamshroom to Herran for training. " +
                "Marro at the dock buys spare Dreamshroom.";
            case "Sword": return "Show the ancient sword to Kaelen for training. You keep it.";
            default: return definition != null && definition.HasUseEffect
                ? definition.UseDescription() : "No inventory use.";
        }
    }

    internal string PickupPurpose(string key, string description)
    {
        if (key == MoneyKey) return "Each coin adds one gold to your wallet.";
        if (key == "Luminseeds") return $"Herran needs 5 {key} for your training.";
        if (key == "Dreamshroom") return $"Herran needs 5 {key} for your training. Marro buys spares at the dock.";
        if (key == "Sword") return GetPurpose(key, null);
        var definition = FindDefinition(key);
        return definition != null && definition.HasUseEffect ? definition.UseDescription() : description;
    }

    public void SelectSlot(ItemSlot slot)
    {
        if (!isActiveAndEnabled || instance != this || slot == null ||
            System.Array.IndexOf(itemSlot, slot) < 0) return;
        if (selected != null) SetHighlight(selected, false);
        selected = slot;
        SetHighlight(slot, slot.quantity > 0);
        SetFeedback("");
        RefreshDetails();
    }

    private static void SetHighlight(ItemSlot slot, bool highlight)
    {
        slot.thisItemSelected = highlight;
        if (slot.selectedShader != null) slot.selectedShader.SetActive(highlight);
    }

    private void RefreshDetails()
    {
        bool occupied = selected != null && selected.quantity > 0;
        // All registered slots reference the same authored detail panel.
        ItemSlot view = selected != null ? selected : (itemSlot != null && itemSlot.Length > 0 ? itemSlot[0] : null);
        ItemSO definition = occupied ? FindDefinition(selected.itemName) : null;
        if (useButton != null) useButton.interactable = occupied && definition != null && definition.HasUseEffect;
        if (dropButton != null) dropButton.interactable = occupied;
        if (view == null) return;

        if (view.itemDescriptionImage != null)
            view.itemDescriptionImage.sprite = occupied ? selected.sprite : view.emptySprite;
        if (view.itemDescriptionNameText != null)
            view.itemDescriptionNameText.text = occupied ? $"{GetDisplayName(selected.itemName)}  x{selected.quantity}" : "";
        if (view.itemDescriptionText != null)
        {
            string description = occupied ? selected.itemDescription : "";
            string purpose = occupied ? GetPurpose(selected.itemName, definition) : "Select an item to inspect it.";
            view.itemDescriptionText.text = string.IsNullOrWhiteSpace(description) ? purpose : description + "\n\n" + purpose;
        }
        if (selected != null) SetHighlight(selected, occupied);
    }

    private void SetFeedback(string message)
    {
        if (actionFeedback != null) actionFeedback.text = message;
    }

    public bool UseItem(string itemName)
    {
        var definition = FindDefinition(itemName);
        return definition != null && definition.UseItem();
    }

    public void UseSelectedItem()
    {
        if (!isActiveAndEnabled || instance != this || selected == null || selected.quantity <= 0) return;
        var definition = FindDefinition(selected.itemName);
        if (definition == null || !definition.HasUseEffect)
        {
            SetFeedback(GetPurpose(selected.itemName, definition));
            return;
        }
        bool used = definition.TryUse(out string message);
        if (used)
        {
            selected.RemoveForDelivery(1);
            NotifyItemsChanged();
        }
        SetFeedback(message);
    }

    public void DropSelectedItem()
    {
        if (!isActiveAndEnabled || instance != this || selected == null || selected.quantity <= 0) return;
        string name = GetDisplayName(selected.itemName);
        if (!Item.TrySpawnDropped(selected, PlayerController.instance, out string reason))
        {
            SetFeedback(reason);
            return;
        }
        selected.RemoveForDelivery(1);
        NotifyItemsChanged();
        SetFeedback($"Dropped 1 {name}.");
    }

    public int AddItem(string itemName, int quantity, Sprite sprite, string itemDescription, string worldTag = "Untagged")
    {
        if (string.IsNullOrEmpty(itemName) || quantity <= 0) return quantity;
        if (itemName == MoneyKey)
            return instance == this && UIController.instance.TryCreditCoins(quantity) ? 0 : quantity;
        int remaining = StoreItems(itemName, quantity, sprite, itemDescription, worldTag);
        if (remaining != quantity) NotifyItemsChanged();
        return remaining;
    }

    // Trade commits the balance and inventory before notifying either view.
    internal int StoreItems(string itemName, int quantity, Sprite sprite, string itemDescription, string worldTag)
    {
        if (itemSlot == null) return quantity;
        int remaining = quantity;
        // Top up matching stacks before opening new ones, even when an earlier slot is empty.
        foreach (var slot in itemSlot)
        {
            if (slot == null || slot.quantity <= 0 || slot.itemName != itemName) continue;
            remaining = slot.AddItem(itemName, remaining, sprite, itemDescription, worldTag);
            if (remaining == 0) break;
        }
        if (remaining > 0)
            foreach (var slot in itemSlot)
            {
                if (slot == null || slot.quantity != 0) continue;
                remaining = slot.AddItem(itemName, remaining, sprite, itemDescription, worldTag);
                if (remaining == 0) break;
            }
        return remaining;
    }

    internal void NotifyItemsChanged()
    {
        if (selected != null) RefreshDetails();
        ItemsChanged?.Invoke();
    }

    public int GetItemCount(string itemName)
    {
        if (itemSlot == null || string.IsNullOrEmpty(itemName)) return 0;
        int total = 0;
        foreach (var slot in itemSlot)
        {
            if (slot != null && slot.itemName == itemName && slot.quantity > 0)
                total += slot.quantity;
        }
        return total;
    }

    internal bool TryRemoveOne(string key)
    {
        if (itemSlot == null) return false;
        foreach (var slot in itemSlot)
        {
            if (slot == null || slot.itemName != key || slot.quantity <= 0) continue;
            slot.RemoveForDelivery(1);
            return true;
        }
        return false;
    }

    // Older runs could have one or more stacks of currency. Withdraw only if the entire credit will fit.
    internal int TakeStoredMoney(int walletCapacity)
    {
        if (itemSlot == null) return 0;
        int total = 0;
        HashSet<ItemSlot> stacks = null;
        foreach (var slot in itemSlot)
        {
            if (slot == null || slot.itemName != MoneyKey || slot.quantity <= 0) continue;
            if (stacks == null) stacks = new HashSet<ItemSlot>();
            if (!stacks.Add(slot)) continue;
            if (slot.quantity > walletCapacity - total) return 0;
            total += slot.quantity;
        }
        if (stacks == null) return 0;
        foreach (var slot in stacks) slot.RemoveForDelivery(slot.quantity);
        return total;
    }

    public bool TryConsumeQuestItems(QuestData quest, out string reason)
    {
        reason = null;
        if (quest == null || quest.objectives == null || quest.objectives.Count == 0 || itemSlot == null)
        {
            reason = "The delivery requirements or inventory are unavailable.";
            return false;
        }

        // Plan the full withdrawal before changing a slot. A failed confirmation costs nothing.
        var remaining = new Dictionary<string, int>();
        foreach (var objective in quest.objectives)
        {
            if (objective == null || string.IsNullOrEmpty(objective.objectiveID) || objective.requiredAmount <= 0)
            {
                reason = "The delivery requirements are unavailable.";
                return false;
            }
            remaining.TryGetValue(objective.objectiveID, out int previous);
            remaining[objective.objectiveID] = previous + objective.requiredAmount;
        }

        var withdrawals = new Dictionary<ItemSlot, int>();
        foreach (var slot in itemSlot)
        {
            if (slot == null || slot.quantity <= 0 || string.IsNullOrEmpty(slot.itemName) ||
                withdrawals.ContainsKey(slot) || !remaining.TryGetValue(slot.itemName, out int needed))
                continue;
            int take = Mathf.Min(needed, slot.quantity);
            withdrawals.Add(slot, take);
            if (take == needed) remaining.Remove(slot.itemName);
            else remaining[slot.itemName] = needed - take;
        }

        foreach (var missing in remaining)
        {
            reason = $"Still needed: {missing.Value} {missing.Key}.";
            return false;
        }
        foreach (var withdrawal in withdrawals)
            withdrawal.Key.RemoveForDelivery(withdrawal.Value);
        NotifyItemsChanged();
        return true;
    }

    public void DeselectAllSlots()
    {
        if (itemSlot != null)
            foreach (var slot in itemSlot)
                if (slot != null) SetHighlight(slot, false);
        selected = null;
        SetFeedback("");
        RefreshDetails();
    }

    public void RemoveItemByName(string itemName)
    {
        if (itemSlot == null || string.IsNullOrEmpty(itemName)) return;
        foreach (var slot in itemSlot)
        {
            if (slot == null || slot.quantity <= 0 || slot.itemName != itemName) continue;
            slot.RemoveForDelivery(slot.quantity);
            NotifyItemsChanged();
            return;
        }
    }
}
