using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class ShopController : MonoBehaviour
{
    public TextMeshProUGUI CoinsText;
    public int price1, price2, price3, price4;

    [Serializable]
    private struct SalePrice
    {
        public string itemName;
        [Min(1)] public int gold;
    }

    [SerializeField] private SalePrice[] salePrices;
    [SerializeField] private ButtonInfo[] listings;
    [SerializeField] private Button buyTab, sellTab, previousPage, nextPage, confirmButton;
    [SerializeField] private TextMeshProUGUI feedback, pageLabel;

    public static ShopController instance { get; private set; }

    private readonly List<ItemSlot> saleItems = new List<ItemSlot>();
    private readonly HashSet<string> seenKeys = new HashSet<string>();
    private UIController wallet;
    private InventoryController inventory;
    private bool selling;
    private int page;
    private int selectionVersion;
    private TMP_Text confirmLabel;
    private string confirmText;

    private void Awake()
    {
        confirmLabel = confirmButton != null ? confirmButton.GetComponentInChildren<TMP_Text>(true) : null;
        if (confirmLabel != null) confirmText = confirmLabel.text;
    }

    private void OnEnable()
    {
        wallet = UIController.instance;
        if (wallet == null || wallet.ShopScreen != gameObject) return;
        instance = this;
        inventory = wallet.Inventory;
        if (inventory != null) inventory.ItemsChanged += RefreshInventory;
        wallet.ShowBalance(CoinsText);
        ShowBuy();
    }

    private void OnDisable()
    {
        if (instance != this) return;
        ClearSelection();
        if (inventory != null) inventory.ItemsChanged -= RefreshInventory;
        instance = null;
        wallet = null;
        inventory = null;
    }

    public void CloseShop()
    {
        if (instance == this) wallet.CloseShop();
    }

    public void ShowBuy() => SetMode(false);

    public void ShowSell() => SetMode(true);

    private void SetMode(bool sell)
    {
        if (instance != this) return;
        selling = sell;
        page = 0;
        buyTab.interactable = selling;
        sellTab.interactable = !selling;
        ClearSelection();
        feedback.text = selling ? "Select an item from your bag." : "Select an item to buy.";
        RefreshListings();
        if (selling && saleItems.Count == 0) feedback.text = "Your bag is empty.";
    }

    public void PreviousPage() => ChangePage(-1);

    public void NextPage() => ChangePage(1);

    private void ChangePage(int direction)
    {
        if (instance != this || !selling) return;
        page += direction;
        ClearSelection();
        feedback.text = "Select an item from your bag.";
        RefreshListings();
    }

    private void RefreshInventory()
    {
        if (selling) RefreshListings();
    }

    private void RefreshListings()
    {
        saleItems.Clear();
        seenKeys.Clear();
        if (selling && inventory != null)
        {
            foreach (var slot in inventory.itemSlot)
            {
                if (slot != null && slot.quantity > 0 && seenKeys.Add(slot.itemName))
                    saleItems.Add(slot);
            }
            // Keep items the merchant actually buys on the first pages.
            saleItems.Sort((a, b) =>
            {
                int byEligibility = (SaleGold(b.itemName, out _) > 0).CompareTo(SaleGold(a.itemName, out _) > 0);
                return byEligibility != 0 ? byEligibility : string.CompareOrdinal(a.itemName, b.itemName);
            });
        }

        int pages = Mathf.Max(1, Mathf.CeilToInt((float)saleItems.Count / listings.Length));
        page = Mathf.Clamp(page, 0, pages - 1);
        for (int i = 0; i < listings.Length; i++)
        {
            var row = listings[i];
            int index = page * listings.Length + i;
            row.transform.parent.gameObject.SetActive(!selling || index < saleItems.Count);
            if (!selling)
            {
                int price = BuyGold(row);
                row.Display(row.itemName, InventoryController.GetDisplayName(row.itemName),
                    row.sprite, row.itemDescription, price > 0 ? price + " G" : "View");
            }
            else if (index < saleItems.Count)
            {
                var slot = saleItems[index];
                int price = SaleGold(slot.itemName, out string reason);
                string name = InventoryController.GetDisplayName(slot.itemName);
                row.Display(slot.itemName, name + " x" + inventory.GetItemCount(slot.itemName), slot.sprite,
                    price > 0 ? $"Sell one for {price} gold." : reason, price > 0 ? price + " G" : "View");
            }
        }
        previousPage.gameObject.SetActive(selling && pages > 1);
        nextPage.gameObject.SetActive(selling && pages > 1);
        pageLabel.gameObject.SetActive(selling && pages > 1);
        previousPage.interactable = page > 0;
        nextPage.interactable = page + 1 < pages;
        pageLabel.text = $"{page + 1}/{pages}";
    }

    private int BuyGold(ButtonInfo row)
    {
        if (row.quantity != 1 || row.sprite == null || string.IsNullOrEmpty(row.itemName)) return 0;
        switch (row.ItemID)
        {
            case 1: return price1;
            case 2: return price2;
            case 3: return price3;
            case 4: return price4;
            default: return 0;
        }
    }

    private int SaleGold(string key, out string reason)
    {
        switch (key)
        {
            case "Luminseeds": reason = "Training material for Herran. Keep it for delivery."; return 0;
            case "Sword": reason = "Kaelen needs to see Virelith. Keep the ancient sword."; return 0;
        }
        foreach (var offer in salePrices)
        {
            if (offer.itemName == key && offer.gold > 0)
            {
                reason = null;
                return offer.gold;
            }
        }
        reason = "The merchant does not buy this item.";
        return 0;
    }

    internal void SelectListing(ButtonInfo row)
    {
        if (instance != this || !row.isActiveAndEnabled || Array.IndexOf(listings, row) < 0) return;
        ClearSelection();
        string key = row.DisplayedKey;
        string reason = "This product is unavailable.";
        int price = selling ? SaleGold(key, out reason) : BuyGold(row);
        if (price <= 0)
        {
            feedback.text = reason;
            return;
        }
        string name = InventoryController.GetDisplayName(key);
        int required = 0, held = 0;
        bool warned = selling && WouldLeaveQuestShort(key, out required, out held);
        if (warned)
        {
            // The sale stays allowed. The quote says what it costs and the button says so too.
            feedback.text = $"Herran still needs {required} {name} for your training. Selling one leaves " +
                $"you {held - 1}/{required}. Sell anyway for {price} gold?";
            if (confirmLabel != null) confirmLabel.text = "Sell anyway";
        }
        else feedback.text = selling ? $"Sell 1 {name} for {price} gold?" : $"Buy 1 {name} for {price} gold?";
        int version = selectionVersion;
        confirmButton.interactable = true;
        confirmButton.onClick.AddListener(() => Confirm(version, row, key, price, warned));
    }

    // True when this sale takes the bag from enough to short of what Herran's open quest needs.
    private bool WouldLeaveQuestShort(string key, out int required, out int held)
    {
        required = wallet != null ? wallet.GetActiveRequirement(key) : 0;
        held = required > 0 && inventory != null ? inventory.GetItemCount(key) : 0;
        return required > 0 && held >= required && held - 1 < required;
    }

    private void ClearSelection()
    {
        selectionVersion++;
        confirmButton.interactable = false;
        if (confirmLabel != null) confirmLabel.text = confirmText;
        // A delayed callback from an earlier quote cannot submit a later selection.
        confirmButton.onClick = new Button.ButtonClickedEvent();
    }

    private void Confirm(int version, ButtonInfo row, string key, int price, bool warned)
    {
        if (instance != this || version != selectionVersion) return;
        ClearSelection();
        string reason = "This offer changed. Select the item again.";
        int currentPrice = selling ? SaleGold(key, out reason) : BuyGold(row);
        // A sale quoted without the quest warning must not go through once it would need one.
        if (currentPrice != price || (!selling && row.itemName != key) ||
            (selling && !warned && WouldLeaveQuestShort(key, out _, out _)))
        {
            feedback.text = reason ?? "This offer changed. Select the item again.";
            return;
        }
        string name = InventoryController.GetDisplayName(key);
        bool success = selling ? wallet.TrySellOne(key, price, out reason)
            : wallet.TryBuyOne(key, row.sprite, row.itemDescription, price, out reason);
        if (!success) feedback.text = reason;
        else if (!selling) feedback.text = $"Bought 1 {name} for {price} gold.";
        else
        {
            feedback.text = $"Sold 1 {name} for {price} gold.";
            int required = wallet.GetActiveRequirement(key);
            int left = inventory != null ? inventory.GetItemCount(key) : 0;
            if (required > left) feedback.text += $" You have {left}/{required} for Herran.";
        }
    }
}
