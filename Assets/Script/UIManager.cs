
using UnityEngine;
using TMPro;
using System.Collections;
using System.Collections.Generic;

public class UIManager : MonoBehaviour
{
    public static UIManager instance { get; private set; }

    public UIController runUIPrefab;

    [Header("UI Panels")]
    public GameObject shopPanel;
    public GameObject bagPanel;

    [Header("Notifications")]
    public TextMeshProUGUI notificationText;
    private Coroutine notificationCoroutine;
    private PickupNotice amountNotice;
    private PickupNotice introductionNotice;
    private PickupNotice rewardNotice;
    private readonly Queue<(string text, Sprite icon)> introductions = new Queue<(string, Sprite)>();
    private float amountUntil;
    private float introductionUntil;
    private float rewardUntil;
    // Rewards come with a conversation, so they sit above the dialogue box and the item introductions.
    private const float RewardHeight = 0.45f;
    private const float RewardSeconds = 3f;

    private void Awake()
    {
        if (!TryGetComponent<WorldInteraction>(out _)) gameObject.AddComponent<WorldInteraction>();
        if (!TryGetComponent<CinematicOverlay>(out _)) gameObject.AddComponent<CinematicOverlay>();
        if (notificationText != null)
        {
            notificationText.gameObject.SetActive(false);
        }
    }

    private void OnEnable()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;
    }

    private void OnDisable()
    {
        if (instance != this) return;
        if (UIController.instance != null)
            UIController.instance.UnbindSceneUI(gameObject.scene);
        instance = null;
    }

    internal void BindRunUI()
    {
        if (runUIPrefab == null) return;
        RegisterInactiveInventory();
        var controller = DontDestroy.GetOrCreateRunObject(runUIPrefab.gameObject).GetComponent<UIController>();
        var inventory = DontDestroy.GetOrCreateRunObject(controller.inventoryCanvasPrefab);
        var story = DontDestroy.GetOrCreateRunObject(controller.storyManagerPrefab).GetComponent<StoryManager>();
        var journal = DontDestroy.GetOrCreateRunObject(controller.storyCanvasPrefab);
        if (controller.weaponCanvasPrefab != null)
            DontDestroy.GetOrCreateRunObject(controller.weaponCanvasPrefab);

        story.BindView(journal.GetComponent<StoryCanvasView>());
        controller.BindSceneUI(gameObject.scene, inventory, journal);
    }

    private void RegisterInactiveInventory()
    {
        if (DontDestroy.GetRunObject(DontDestroy.InventorySlot) != null) return;

        // Level2 already contains an inactive inventory root. Let its Awake register it on direct launch.
        foreach (var root in gameObject.scene.GetRootGameObjects())
        {
            if (!root.activeSelf && root.TryGetComponent<InventoryController>(out _))
            {
                root.SetActive(true);
                return;
            }
        }
    }

    // --- Panel Management ---
    public void OpenShopPanel()
    {
        TryOpenShopPanel(false);
    }

    internal bool TryOpenShopPanel(bool startSelling)
    {
        var runUI = UIController.instance;
        if (instance != this || runUI == null || shopPanel == null || runUI.ShopScreen != shopPanel ||
            shopPanel.activeSelf || !shopPanel.TryGetComponent<ShopController>(out var shop)) return false;
        shopPanel.SetActive(true);
        runUI.PanelChanged(shopPanel, true);
        if (startSelling) shop.ShowSell();
        return true;
    }

    public void CloseShopPanel()
    {
        if (instance != this || shopPanel == null || !shopPanel.activeSelf) return;
        shopPanel.SetActive(false);
        UIController.instance?.PanelChanged(shopPanel, false);
    }

    public void CloseShopPanelAndEndDialogue()
    {
        CloseShopPanel();
        if(DialogueManager.Instance != null) DialogueManager.Instance.EndDialogue();
    }

    public void OpenBagPanel()
    {
        if (instance == this && InventoryController.instance != null)
            InventoryController.instance.SetBagOpen(true);
    }

    public void CloseBagPanel()
    {
        if (instance == this && InventoryController.instance != null)
            InventoryController.instance.SetBagOpen(false);
    }

    public void CloseBagPanelAndEndDialogue()
    {
        CloseBagPanel();
        if(DialogueManager.Instance != null) DialogueManager.Instance.EndDialogue();
    }


    // --- Notifications ---

    internal void ShowPickupResult(string message)
    {
        if (notificationText == null) return;
        amountNotice ??= new PickupNotice(notificationText, "Pickup feedback", 0.22f);
        amountNotice.Show(message, null);
        amountUntil = Time.time + 1.8f;
    }

    internal void ShowFirstPickup(string key, Sprite icon, string name, string purpose)
    {
        var run = UIController.instance;
        if (notificationText != null && run != null && run.MarkItemIntroduced(key))
            introductions.Enqueue(($"<b>{name}</b>\n{purpose}", icon));
    }

    // A gift in the pickup notice's look, shown at once with any icon and text. A font is needed for Chinese text.
    internal void ShowReward(string text, Sprite icon, TMP_FontAsset font)
    {
        if (notificationText == null || string.IsNullOrEmpty(text)) return;
        rewardNotice ??= new PickupNotice(notificationText, "Reward", RewardHeight, font);
        rewardNotice.Show(text, icon);
        rewardUntil = Time.time + RewardSeconds;
    }

    private void LateUpdate()
    {
        bool menuOpen = UIController.BlocksGameplayInput;
        if (notificationText != null) notificationText.enabled = !menuOpen;
        bool exploring = PlayerController.instance != null && Time.timeScale > 0f && !menuOpen;
        amountNotice?.SetVisible(exploring && Time.time < amountUntil);
        rewardNotice?.SetVisible(exploring && Time.time < rewardUntil);
        if (exploring && introductions.Count > 0 && Time.time >= introductionUntil)
        {
            var next = introductions.Dequeue();
            introductionNotice ??= new PickupNotice(notificationText, "Item introduction", 0.34f);
            introductionNotice.Show(next.text, next.icon);
            introductionUntil = Time.time + 3f;
        }
        introductionNotice?.SetVisible(exploring && Time.time < introductionUntil);
    }

    private sealed class PickupNotice
    {
        private readonly RectTransform panel;
        private readonly TextMeshProUGUI label;
        private UnityEngine.UI.Image icon;

        public PickupNotice(TextMeshProUGUI source, string name, float height, TMP_FontAsset font = null)
        {
            var background = new GameObject(name + " panel", typeof(RectTransform), typeof(UnityEngine.UI.Image))
                .GetComponent<UnityEngine.UI.Image>();
            background.raycastTarget = false;
            background.color = new Color32(19, 26, 33, 230);
            panel = background.rectTransform;
            panel.SetParent(source.transform.parent, false);
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, height);
            label = Instantiate(source, panel);
            label.name = name;
            label.enabled = true;
            label.gameObject.SetActive(true);
            label.raycastTarget = false;
            label.color = Color.white;
            if (font != null) label.font = font;
            label.fontSize = source.fontSize * 0.68f;
            label.rectTransform.anchorMin = Vector2.zero;
            label.rectTransform.anchorMax = Vector2.one;
        }

        public void SetVisible(bool visible)
        {
            if (panel.gameObject.activeSelf != visible) panel.gameObject.SetActive(visible);
        }

        public void Show(string text, Sprite sprite)
        {
            float padding = label.fontSize * 0.6f;
            float iconSize = sprite != null ? label.fontSize * 2.5f : 0f;
            float width = ((RectTransform)panel.parent).rect.width * 0.86f;
            var size = label.GetPreferredValues(text, Mathf.Max(1f, width - padding * 2f - iconSize), Mathf.Infinity);
            panel.sizeDelta = new Vector2(Mathf.Min(width, size.x + padding * 2f + iconSize),
                Mathf.Max(size.y, iconSize) + padding);
            label.rectTransform.offsetMin = new Vector2(padding * 0.5f + iconSize, 0f);
            label.rectTransform.offsetMax = new Vector2(-padding * 0.5f, 0f);
            label.alignment = sprite != null ? TextAlignmentOptions.MidlineLeft : TextAlignmentOptions.Center;
            label.text = text;
            if (sprite != null)
            {
                if (icon == null)
                {
                    icon = new GameObject("Item icon", typeof(RectTransform), typeof(UnityEngine.UI.Image))
                        .GetComponent<UnityEngine.UI.Image>();
                    icon.transform.SetParent(panel, false);
                    icon.rectTransform.anchorMin = icon.rectTransform.anchorMax = new Vector2(0f, 0.5f);
                    icon.preserveAspect = true;
                    icon.raycastTarget = false;
                }
                icon.sprite = sprite;
                icon.rectTransform.sizeDelta = Vector2.one * iconSize;
                icon.rectTransform.anchoredPosition = new Vector2((iconSize + padding) * 0.5f, 0f);
            }
            if (icon != null) icon.enabled = sprite != null;
            SetVisible(true);
        }
    }

    // 显示一条持续存在的提示
    public void ShowPersistentNotification(string message)
    {
        if (notificationCoroutine != null)
        {
            StopCoroutine(notificationCoroutine);
        }
        notificationText.text = message;
        notificationText.gameObject.SetActive(true);
    }

    // 显示一条会在几秒后自动消失的提示
    public void ShowNotification(string message, float duration)
    {
        if (notificationCoroutine != null)
        {
            StopCoroutine(notificationCoroutine);
        }
        notificationCoroutine = StartCoroutine(ShowNotificationCoroutine(message, duration));
    }

    private IEnumerator ShowNotificationCoroutine(string message, float duration)
    {
        notificationText.text = message;
        notificationText.gameObject.SetActive(true);
        yield return new WaitForSeconds(duration);
        notificationText.gameObject.SetActive(false);
    }

    // 隐藏提示
    public void HideNotification()
    {
        if (notificationCoroutine != null)
        {
            StopCoroutine(notificationCoroutine);
        }
        notificationText.gameObject.SetActive(false);
    }
}
