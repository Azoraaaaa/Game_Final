using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class ButtonInfo : MonoBehaviour
{
    public int ItemID;
    public Image itemImage;
    public TextMeshProUGUI shopItemName;
    public TextMeshProUGUI des;
    public TextMeshProUGUI PriceText;

    [Header("ItemInfo")]
    public string itemName;
    public int quantity = 1;
    public Sprite sprite;
    public string itemDescription;

    internal string DisplayedKey { get; private set; }

    internal void Display(string key, string name, Sprite image, string description, string action)
    {
        DisplayedKey = key;
        itemImage.sprite = image;
        shopItemName.text = name;
        des.text = description;
        PriceText.text = action;
    }

    public void SelectForTrade()
    {
        GetComponentInParent<ShopController>()?.SelectListing(this);
    }
}
