using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[DefaultExecutionOrder(-50)]
public class UIController : MonoBehaviour
{
    public static UIController instance { get; private set; }

    [SerializeField, Min(0)] private int coins;
    private enum PassageState { Unclaimed, Reserved, Paid }
    [SerializeField] private PassageState passage;
    public const int PassageFare = 50;
    internal const string ChiefQuestId = "M01";
    public int Coins => coins;
    public bool FareGranted => passage != PassageState.Unclaimed;
    public bool FarePaid => passage == PassageState.Paid;
    public int ReservedFare => passage == PassageState.Reserved ? PassageFare : 0;
    public int SpendableCoins => coins - ReservedFare;
    public GameObject BagScreen;
    public GameObject StoryScreen;
    public GameObject ShopScreen;

    [Header("Run prefabs")]
    public GameObject inventoryCanvasPrefab;
    public GameObject storyManagerPrefab;
    public GameObject storyCanvasPrefab;
    public GameObject weaponCanvasPrefab;
    public InventoryController Inventory { get; private set; }

    [Header("Reward and pickup feedback")]
    [Tooltip("Shown in the pickup notice when the Chief's fare reaches the wallet.")]
    [SerializeField] private Sprite coinIcon;
    [Tooltip("A font with Chinese glyphs, for the Chief's reward notice.")]
    [SerializeField] private TMP_FontAsset rewardFont;
    [Tooltip("A 2D source on this object. It plays the feedback sounds below.")]
    [SerializeField] private AudioSource feedbackAudio;
    [Tooltip("The Chief's reward and every coin pickup.")]
    [SerializeField] private AudioClip coinClip;
    [Tooltip("Every other item or journal page picked up from the ground.")]
    [SerializeField] private AudioClip pickupClip;
    // How many times each sound has played in this run, for checking that one event plays one sound.
    internal int CoinSoundPlays { get; private set; }
    internal int PickupSoundPlays { get; private set; }

    private readonly HashSet<string> introducedItems = new HashSet<string>();
    internal bool MarkItemIntroduced(string key) => introducedItems.Add(key);

    private Scene boundScene;
    private readonly List<GameObject> openPanels = new List<GameObject>(4);
    private GameObject endingScreen;
    private float previousTimeScale;
    private GameObject previousSelection;
    private int panelChangeFrame = -1;
    public static bool BlocksGameplayInput =>
        (GameManager.Instance != null && GameManager.Instance.IsVictory()) ||
        (TimelineManager.Instance != null && TimelineManager.Instance.IsPlayingCinematic) ||
        (instance != null && (instance.openPanels.Count != 0 || instance.panelChangeFrame == Time.frameCount));
    internal static bool MenuOpen => instance != null && instance.openPanels.Count != 0;
    internal bool IsTopPanel(GameObject panel) => openPanels.Count != 0 && openPanels[openPanels.Count - 1] == panel;
    // The run's UI is bound to this scene, so the scene's panels can join the list.
    internal bool IsBoundTo(Scene scene) => scene.IsValid() && boundScene == scene;

    // Menus and conversations need the pointer for their buttons; exploring keeps it locked for the camera.
    internal static void RefreshCursor()
    {
        var dialogue = DialogueManager.Instance;
        bool free = MenuOpen || (dialogue != null && dialogue.IsOpen);
        Cursor.lockState = free ? CursorLockMode.None : CursorLockMode.Locked;
        Cursor.visible = free;
    }

    private void OnEnable()
    {
        if (instance == null) instance = this;
    }

    private void OnDisable()
    {
        if (instance != this) return;
        ClearPanels();
        instance = null;
        boundScene = default;
        Inventory = null;
        BagScreen = null;
        StoryScreen = null;
        ShopScreen = null;
    }

    public void BindSceneUI(Scene scene, GameObject inventoryCanvasRoot, GameObject storyCanvasRoot)
    {
        if (instance != this || !scene.IsValid() || scene.buildIndex <= 0) return;

        var localUI = UIManager.instance;
        if (localUI != null && localUI.gameObject.scene != scene) localUI = null;
        var shop = localUI != null ? localUI.shopPanel : null;
        if (shop == null || shop.scene != scene) shop = null;
        if (localUI != null)
        {
            localUI.shopPanel = shop;
            localUI.bagPanel = inventoryCanvasRoot;
        }
        if (boundScene == scene && BagScreen == inventoryCanvasRoot &&
            StoryScreen == storyCanvasRoot && ReferenceEquals(ShopScreen, shop))
        {
            RestoreCompletedReport();
            RedeemStoredMoney();
            return;
        }

        ClearPanels();
        boundScene = scene;
        BagScreen = inventoryCanvasRoot;
        StoryScreen = storyCanvasRoot;
        ShopScreen = shop;
        Inventory = BagScreen != null ? BagScreen.GetComponent<InventoryController>() : null;

        if (BagScreen != null) BagScreen.SetActive(false);
        if (StoryScreen != null) StoryScreen.SetActive(false);
        if (ShopScreen != null) ShopScreen.SetActive(false);
        RestoreCompletedReport();
        RedeemStoredMoney();
        RefreshCoinLabels();
    }

    internal void UnbindSceneUI(Scene scene)
    {
        if (boundScene != scene) return;
        ClearPanels();
        ShopScreen = null;
        boundScene = default;
    }

    // Keep underlying menus open, but let only the top canvas draw and receive clicks.
    internal void PanelChanged(GameObject panel, bool open)
    {
        if (panel == null || !boundScene.IsValid()) return;
        if (open)
        {
            if (openPanels.Contains(panel)) return;
            if (openPanels.Count == 0)
            {
                previousTimeScale = Time.timeScale;
                previousSelection = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            }
            else SetPanelVisible(openPanels[openPanels.Count - 1], false);
            openPanels.Add(panel);
        }
        else
        {
            if (!openPanels.Remove(panel)) return;
            SetPanelVisible(panel, true);
        }
        panelChangeFrame = Time.frameCount;
        bool hasMenu = openPanels.Count > 0;
        if (hasMenu) SetPanelVisible(openPanels[openPanels.Count - 1], true);
        if (EventSystem.current != null)
        {
            var focus = !hasMenu && previousSelection != null && previousSelection.activeInHierarchy ? previousSelection : null;
            EventSystem.current.SetSelectedGameObject(focus);
        }
        if (!hasMenu) previousSelection = null;
        Time.timeScale = hasMenu ? 0f : previousTimeScale;
        RefreshCursor();
    }

    internal bool ShowEnding(GameObject prefab)
    {
        if (endingScreen != null) return true;
        if (prefab == null || !IsBoundTo(SceneManager.GetActiveScene())) return false;
        CloseAllPanels();
        endingScreen = Instantiate(prefab);
        endingScreen.GetComponent<Canvas>().sortingOrder = short.MaxValue;
        endingScreen.GetComponent<CanvasScaler>().screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        // Cover the whole screen, including the margins outside the original parchment.
        endingScreen.AddComponent<Image>().color = new Color32(26, 23, 23, 255);
        var menu = AddEndingMenuButton(endingScreen.transform);
        endingScreen.SetActive(true);
        PanelChanged(endingScreen, true);
        menu.Select();
        return true;
    }

    private static Button AddEndingMenuButton(Transform parent)
    {
        var root = new GameObject("Return to main menu", typeof(RectTransform), typeof(Image), typeof(Button));
        var image = root.GetComponent<Image>();
        var rect = image.rectTransform;
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1f, 0f);
        rect.anchoredPosition = new Vector2(-64f, 48f);
        rect.sizeDelta = new Vector2(650f, 120f);
        image.color = new Color32(89, 66, 47, 255);

        var label = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
        label.transform.SetParent(rect, false);
        label.rectTransform.anchorMin = Vector2.zero;
        label.rectTransform.anchorMax = Vector2.one;
        label.rectTransform.sizeDelta = Vector2.zero;
        label.alignment = TextAlignmentOptions.Center;
        label.fontSize = 52f;
        label.raycastTarget = false;
        label.text = "Main Menu  [Enter]";

        var button = root.GetComponent<Button>();
        button.targetGraphic = image;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        button.onClick.AddListener(GameManager.Instance.ReturnToHome);
        return button;
    }

    private static void SetPanelVisible(GameObject panel, bool visible)
    {
        if (panel == null) return;
        if (panel.TryGetComponent<Canvas>(out var canvas)) canvas.enabled = visible;
        if (panel.TryGetComponent<GraphicRaycaster>(out var raycaster)) raycaster.enabled = visible;
    }

    private void ClearPanels()
    {
        foreach (var panel in openPanels) SetPanelVisible(panel, true);
        // Menus dropped without closing (a new level, an unloaded scene) must not leave the game frozen.
        if (openPanels.Count != 0) Time.timeScale = previousTimeScale;
        openPanels.Clear();
        if (endingScreen != null) Destroy(endingScreen);
        endingScreen = null;
        previousSelection = null;
        panelChangeFrame = -1;
    }

    private void HandleEscape()
    {
        var pause = InputManager.Instance;
        if (openPanels.Count == 0)
        {
            // In a conversation, Esc first steps back to the options it opened with.
            var dialogue = DialogueManager.Instance;
            if (dialogue != null && dialogue.TryStepBack()) return;
            if (pause != null && Time.timeScale > 0f) pause.SetUIMode();
            return;
        }
        var top = openPanels[openPanels.Count - 1];
        if (top == BagScreen) Inventory.SetBagOpen(false);
        else if (top == StoryScreen) StoryManager.instance.ToggleStoryScreen();
        else if (top == ShopScreen) CloseShop();
        // A big map on top closes and the pause menu stays shut. Otherwise the top panel is the pause menu.
        else if (!MapController.TryCloseFrom(top) && pause != null) pause.SetGameMode();
    }

    // A cinematic starts: one Esc per open menu closes them all, top first.
    internal void CloseAllPanels()
    {
        for (int left = openPanels.Count; left > 0 && openPanels.Count > 0; left--) HandleEscape();
    }

    private void Update()
    {
        if (instance != this || SceneManager.GetActiveScene() != boundScene) return;

        var keyboard = Keyboard.current;
        if (keyboard == null) return;
        if (endingScreen != null)
        {
            if (panelChangeFrame != Time.frameCount && (keyboard.enterKey.wasPressedThisFrame ||
                keyboard.numpadEnterKey.wasPressedThisFrame || keyboard.escapeKey.wasPressedThisFrame))
                GameManager.Instance.ReturnToHome();
            return;
        }
        if (GameManager.Instance != null && GameManager.Instance.IsVictory()) return;
        var timelines = TimelineManager.Instance;
        if (timelines != null && timelines.IsPlayingCinematic)
        {
            // In a cinematic only Esc works, pausing and resuming it. Once the departure has finished, Esc waits too.
            if (keyboard.escapeKey.wasPressedThisFrame && !timelines.IsLeavingLevel) HandleEscape();
            return;
        }
        if (keyboard.escapeKey.wasPressedThisFrame)
        {
            HandleEscape();
            return;
        }
        if (openPanels.Count == 0 && Time.timeScale == 0f) return;
        if (keyboard.tabKey.wasPressedThisFrame && Inventory != null)
            Inventory.ToggleBagScreen();
        else if (keyboard.uKey.wasPressedThisFrame && StoryScreen != null && StoryManager.instance != null)
            StoryManager.instance.ToggleStoryScreen();

#if UNITY_EDITOR || DEBUG
        // Dev keys: F7 loads Level2, F8 readies Level2's fist and sword for testing, F9 loads Level3.
        // The top-row 1-5 keys belong to weapon switching.
        var game = GameManager.Instance;
        if (game != null && !PlayerController.ControlLocked)
        {
            if (keyboard.f7Key.wasPressedThisFrame) game.LoadDebugScene(2);
            else if (keyboard.f9Key.wasPressedThisFrame) game.LoadDebugScene(3);
            else if (keyboard.f8Key.wasPressedThisFrame) game.ReadyLevel2MeleeForTest();
        }
#endif
    }

    private void SetCoins(int value, bool itemsChanged = false)
    {
        coins = value;
        RefreshCoinLabels();
        if (itemsChanged) Inventory.NotifyItemsChanged();
    }

    private void RefreshCoinLabels()
    {
        if (Inventory != null) ShowBalance(Inventory.CoinsText);
        if (ShopScreen != null && ShopScreen.TryGetComponent<ShopController>(out var shop))
            ShowBalance(shop.CoinsText);
    }

    internal void ShowBalance(TextMeshProUGUI label)
    {
        if (label == null) return;
        label.enableAutoSizing = true;
        label.fontSizeMin = 12f;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.text = $"Spendable: {SpendableCoins}\nReserved fare: {ReservedFare}";
    }

    private QuestManager Level1Quests
    {
        get
        {
            var quests = QuestManager.Instance;
            return instance == this && boundScene == SceneManager.GetActiveScene() &&
                boundScene.path == "Assets/Scenes/Level1.unity" && quests != null &&
                quests.gameObject.scene == boundScene ? quests : null;
        }
    }

    internal const string HerbQuestId = "S11";

    // Herran's herb quest is still ahead in this Level1 run (not yet accepted, or accepted and not delivered).
    internal bool HerbQuestPending
    {
        get
        {
            var quests = Level1Quests;
            if (quests == null) return false;
            var status = quests.GetQuestStatus(HerbQuestId);
            return status == QuestStatus.NotStarted || status == QuestStatus.InProgress;
        }
    }

    // How many of this item Herran's herb quest asks for in this Level1 run (0 outside Level1 or for other items).
    internal int GetHerbRequirement(string itemName)
    {
        var quests = Level1Quests;
        if (quests == null || string.IsNullOrEmpty(itemName)) return 0;
        var quest = quests.GetQuestData(HerbQuestId);
        int required = 0;
        if (quest != null && quest.objectives != null)
            foreach (var objective in quest.objectives)
                if (objective != null && objective.objectiveID == itemName && objective.requiredAmount > 0)
                    required += objective.requiredAmount;
        return required;
    }

    // While Herran's herb quest is in progress, how many of this item its delivery takes.
    internal int GetActiveRequirement(string itemName)
    {
        var quests = Level1Quests;
        if (quests == null || quests.GetQuestStatus(HerbQuestId) != QuestStatus.InProgress) return 0;
        return GetHerbRequirement(itemName);
    }

    private void RestoreCompletedReport()
    {
        var quests = Level1Quests;
        if (!FareGranted && quests != null && quests.GetQuestStatus(ChiefQuestId) == QuestStatus.Completed)
            TrySettleTrainingReport(quests.GetQuestData(ChiefQuestId), out _, out _);
    }

    // Returns true for the first report and for every later visit. Only the call that puts
    // the fare in the wallet sets credited.
    internal bool TrySettleTrainingReport(QuestData report, out string reason, out bool credited)
    {
        credited = false;
        reason = "Your training report is unavailable. Return to the Chief in the village.";
        var quests = Level1Quests;
        if (quests == null || report == null || quests.GetQuestData(ChiefQuestId) != report) return false;

        var status = quests.GetQuestStatus(ChiefQuestId);
        if (status == QuestStatus.InProgress)
        {
            reason = quests.GetChiefProgress(out bool ready);
            if (!ready) return false;
        }
        else if (status != QuestStatus.Completed) return false;

        if (!FareGranted)
        {
            if (coins > int.MaxValue - PassageFare)
            {
                reason = $"Make room in your wallet for the {PassageFare} gold boat fare and return to the Chief.";
                return false;
            }
            // CompleteQuest sets the status before notifying the quest UI and map.
            // Those observers must see the new balance and the matching receipt together.
            coins += PassageFare;
            passage = PassageState.Reserved;
            credited = true;
        }
        if (status == QuestStatus.InProgress) quests.CompleteQuest(ChiefQuestId);
        RefreshCoinLabels();
        reason = null;
        return true;
    }

    // The Chief's fare has just reached the wallet: the pickup notice shows the gift and the coins clink once.
    internal void ShowChiefReward()
    {
        if (instance != this) return;
        UIManager.instance?.ShowReward($"村长赠予 · 金币 +{PassageFare}", coinIcon, rewardFont);
        PlayCoinSound();
    }

    internal void PlayCoinSound()
    {
        if (PlayFeedback(coinClip)) CoinSoundPlays++;
    }

    internal void PlayPickupSound()
    {
        if (PlayFeedback(pickupClip)) PickupSoundPlays++;
    }

    // The source lives on this run object, so a pickup that is destroyed at once does not cut its sound short.
    private bool PlayFeedback(AudioClip clip)
    {
        if (instance != this || clip == null || feedbackAudio == null) return false;
        feedbackAudio.PlayOneShot(clip);
        return true;
    }

    private bool HasReportedTraining(out string reason)
    {
        var quests = Level1Quests;
        reason = "Return to the village and report your training to the Chief before boarding.";
        return quests != null && quests.GetQuestStatus(ChiefQuestId) == QuestStatus.Completed;
    }

    internal bool TryPayFare(int quotedPrice, out string reason)
    {
        if (!HasReportedTraining(out reason)) return false;
        if (FarePaid)
        {
            reason = "Your passage is already paid. You can board the boat.";
            return false;
        }
        if (quotedPrice != PassageFare)
        {
            reason = "The fare quote is no longer valid. Ask Marro for a new quote.";
            return false;
        }
        if (passage != PassageState.Reserved)
        {
            reason = $"Return to the Chief to collect the {PassageFare} gold reserved for your passage.";
            return false;
        }
        if (coins < PassageFare)
        {
            reason = $"Your wallet is short of the reserved fare by {PassageFare - coins} gold. Collect it and return to Marro.";
            return false;
        }
        passage = PassageState.Paid;
        SetCoins(coins - PassageFare);
        reason = null;
        return true;
    }

    internal bool CanDepartLevel1(out string reason)
    {
        if (!HasReportedTraining(out reason)) return false;
        if (!FarePaid)
        {
            reason = FareGranted
                ? $"Speak to Marro at the dock and pay the {PassageFare} gold fare before boarding."
                : "Collect your boat fare from the Chief in the village, then pay Marro at the dock.";
            return false;
        }
        reason = null;
        return true;
    }

    public bool TryCreditCoins(int amount)
    {
        if (instance != this || amount <= 0 || amount > int.MaxValue - coins) return false;
        SetCoins(coins + amount);
        return true;
    }

    private void RedeemStoredMoney()
    {
        if (Inventory == null) return;
        int redeemed = Inventory.TakeStoredMoney(int.MaxValue - coins);
        if (redeemed > 0) SetCoins(coins + redeemed, true);
    }

    internal bool TryBuyOne(string itemName, Sprite sprite, string description, int price, out string reason)
    {
        reason = "This product is unavailable.";
        if (instance != this || Inventory == null || price <= 0 || string.IsNullOrEmpty(itemName) ||
            itemName == InventoryController.MoneyKey || sprite == null) return false;
        if (SpendableCoins < price)
        {
            reason = $"Not enough gold. You have {SpendableCoins} spendable gold. This item costs {price}.";
            if (ReservedFare > 0) reason += $" The other {ReservedFare} gold is reserved for Marro's boat.";
            return false;
        }
        // Adding a single unit through the normal stacking rules either fits completely or changes nothing.
        if (Inventory.StoreItems(itemName, 1, sprite, description, "Untagged") != 0)
        {
            reason = "Your bag has no room for this item.";
            return false;
        }
        SetCoins(coins - price, true);
        UIManager.instance?.ShowFirstPickup(itemName, sprite, InventoryController.GetDisplayName(itemName),
            Inventory.PickupPurpose(itemName, description));
        reason = null;
        return true;
    }

    internal bool TrySellOne(string itemName, int price, out string reason)
    {
        reason = "This item is unavailable.";
        if (instance != this || Inventory == null || price <= 0 || string.IsNullOrEmpty(itemName) ||
            itemName == InventoryController.MoneyKey) return false;
        if (price > int.MaxValue - coins)
        {
            reason = "Your wallet cannot hold the proceeds.";
            return false;
        }
        if (!Inventory.TryRemoveOne(itemName))
        {
            reason = "You no longer have this item.";
            return false;
        }
        SetCoins(coins + price, true);
        reason = null;
        return true;
    }

    public void CloseShop()
    {
        if (instance == this && UIManager.instance != null)
            UIManager.instance.CloseShopPanel();
    }

    public void Find()
    {
        BindSceneUI(SceneManager.GetActiveScene(), DontDestroy.GetRunObject(DontDestroy.InventorySlot),
            DontDestroy.GetRunObject(DontDestroy.StoryCanvasSlot));
    }
}
