using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class ItemSlot : MonoBehaviour, IPointerClickHandler
{
    public string itemName;
    public int quantity;
    public Sprite sprite;
    public bool isFull;
    public string itemDescription;
    public string worldTag = "Untagged";
    public Sprite emptySprite;
    public int maxNumberOfItems;
    public Text quantityText;
    public Image itemImage;
    public GameObject selectedShader;
    public bool thisItemSelected;

    public Image itemDescriptionImage;
    public TextMeshProUGUI itemDescriptionNameText;
    public TextMeshProUGUI itemDescriptionText;

    public int AddItem(string itemName, int quantity, Sprite sprite, string itemDescription, string worldTag = "Untagged")
    {
        if (quantity <= 0 || string.IsNullOrEmpty(itemName) ||
            (this.quantity > 0 && (this.itemName != itemName || this.worldTag != worldTag))) return quantity;

        int accepted = Mathf.Min(quantity, maxNumberOfItems - this.quantity);
        if (accepted <= 0) return quantity;
        if (this.quantity == 0)
        {
            this.itemName = itemName;
            this.sprite = sprite;
            this.itemDescription = itemDescription;
            this.worldTag = worldTag;
        }
        this.quantity += accepted;
        RefreshStack();
        return quantity - accepted;
    }

    internal void RemoveForDelivery(int amount)
    {
        if (amount <= 0 || amount > quantity) return;
        quantity -= amount;
        if (quantity == 0)
        {
            itemName = "";
            itemDescription = "";
            sprite = null;
            worldTag = "Untagged";
        }
        RefreshStack();
    }

    private void RefreshStack()
    {
        bool occupied = quantity > 0;
        isFull = occupied && quantity >= maxNumberOfItems;
        if (quantityText != null)
        {
            quantityText.text = occupied ? quantity.ToString() : "";
            quantityText.enabled = occupied;
        }
        if (itemImage != null)
        {
            itemImage.sprite = occupied ? sprite : emptySprite;
            itemImage.enabled = occupied;
        }
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Left) OnLeftClick();
    }

    public void OnLeftClick()
    {
        if (InventoryController.instance != null)
            InventoryController.instance.SelectSlot(this);
    }
}
