using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using TMPro;
using UnityEngine.UI;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;

public class DialogueManager : MonoBehaviour
{
    public static DialogueManager Instance { get; private set; }

    [Header("UI References")]
    public TMP_Text speakerNameText;
    public TMP_Text dialogueText;
    public GameObject dialogueBox;
    public Transform choiceButtonsContainer;
    public GameObject choiceButtonPrefab;
    public Button continueButton; // 新增：自定义继续按钮

    private DialogueNode currentNode;
    private List<GameObject> activeChoiceButtons = new List<GameObject>();

    // 新增：多段台词播放相关变量
    private int currentSentenceIndex = 0;
    private bool isTyping = false;
    private bool finishSentence;
    private int typingStartFrame = -1;
    private bool resumeTimeline;
    private string questProgress;
    private string questActionLabel;
    private UnityAction questAction;
    private bool isQuestReminder;
    private UIController passageWallet;
    private PlayerChoice passageOffer;
    // The node this conversation opened with. Esc and choices that lead back to it show its options again.
    private DialogueNode startNode;
    // While the shop is open, the conversation waits behind it and then shows this node.
    private bool waitingForShop;
    private DialogueNode afterShop;
    // The option that opened the shop. It is highlighted again when the shop closes on the same options.
    private int shopChoice = -1;
    private GameObject lastChoice;

    public bool IsQuestReminder => isQuestReminder && dialogueBox != null && dialogueBox.activeInHierarchy;
    internal bool IsOpen => dialogueBox != null && dialogueBox.activeInHierarchy;

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
        }
        else
        {
            Instance = this;
            dialogueBox.SetActive(false);
            choiceButtonsContainer.gameObject.SetActive(false);
            if (continueButton != null) continueButton.gameObject.SetActive(false);
        }
    }

    public void StartDialogue(DialogueNode startNode)
    {
        BeginDialogue(startNode, true, null, null, null);
    }

    public void StartQuestReminder(DialogueNode node, string progress, string actionLabel = null, UnityAction onConfirm = null)
    {
        BeginDialogue(node, false, progress, actionLabel, onConfirm);
    }

    private void BeginDialogue(DialogueNode node, bool pauseTimeline, string progress, string actionLabel, UnityAction onConfirm)
    {
        passageWallet = null;
        passageOffer = null;
        resumeTimeline = pauseTimeline && TimelineManager.Instance != null;
        isQuestReminder = !pauseTimeline;
        questProgress = progress;
        questActionLabel = actionLabel;
        questAction = onConfirm;
        startNode = node;
        StopWaitingForShop();
        if (resumeTimeline)
            TimelineManager.Instance.PauseForDialogue(node.finishTimelineOnExit);
        dialogueBox.SetActive(true);
        // Options can be clicked, so the pointer is free while anyone is talking.
        UIController.RefreshCursor();
        ShowNode(node);
    }

    private void ShowNode(DialogueNode node)
    {
        // A line still typing for an earlier node must not write over this one.
        StopAllCoroutines();
        isTyping = false;
        currentNode = node;
        currentSentenceIndex = 0; // 重置句子索引
        ClearButtons();

        // 开始播放第一句台词
        StartCoroutine(PlayNextSentence());
    }

    // Shows a node's last line and its options at once, for options the player has already heard.
    private void ShowOptions(DialogueNode node)
    {
        StopAllCoroutines();
        isTyping = false;
        currentNode = node;
        ClearButtons();
        int last = node.sentences != null ? node.sentences.Length - 1 : -1;
        currentSentenceIndex = Mathf.Max(0, last);
        for (int i = last; i >= 0; i--)
        {
            string line = ComposeSentence(i);
            if (string.IsNullOrEmpty(line)) continue;
            currentSentenceIndex = i;
            UpdateSpeakerName();
            dialogueText.text = line;
            break;
        }
        DisplayChoicesOrContinue();
    }

    private void ClearButtons()
    {
        foreach (GameObject button in activeChoiceButtons)
            Destroy(button);
        activeChoiceButtons.Clear();
        lastChoice = null;
        choiceButtonsContainer.gameObject.SetActive(false);
        if (continueButton != null) continueButton.gameObject.SetActive(false);
    }

    private IEnumerator PlayNextSentence()
    {
        if (currentNode.sentences == null || currentSentenceIndex >= currentNode.sentences.Length)
        {
            // 所有台词播放完毕，显示选择或结束
            DisplayChoicesOrContinue();
            yield break;
        }

        string currentSentence = ComposeSentence(currentSentenceIndex);
        if (string.IsNullOrEmpty(currentSentence))
        {
            // 跳过空句子
            currentSentenceIndex++;
            yield return StartCoroutine(PlayNextSentence());
            yield break;
        }

        // 更新当前句子的发言人姓名
        UpdateSpeakerName();

        // 播放当前句子
        yield return StartCoroutine(TypeSentence(currentSentence));

        // 检查是否还有更多句子
        if (currentSentenceIndex + 1 < currentNode.sentences.Length)
        {
            // 还有更多句子，显示继续按钮
            if (continueButton != null)
            {
                continueButton.gameObject.SetActive(true);
                continueButton.onClick.RemoveAllListeners();
                continueButton.onClick.AddListener(OnContinueClicked);
                Focus(continueButton);
            }
        }
        else
        {
            // 所有句子播放完毕，显示选择或结束
            DisplayChoicesOrContinue();
        }
    }

    // The final line also carries the quest progress and the passage balance.
    private string ComposeSentence(int index)
    {
        string sentence = currentNode.sentences[index];
        bool final = index == currentNode.sentences.Length - 1;
        if (final && !string.IsNullOrEmpty(questProgress))
            sentence += "\n" + questProgress;
        if (final && currentNode.showPassageBalance)
            sentence += PassageBalance();
        return sentence;
    }

    /// <summary>
    /// 更新当前句子的发言人姓名显示
    /// </summary>
    private void UpdateSpeakerName()
    {
        if (currentNode != null && speakerNameText != null)
        {
            string speakerName = currentNode.GetSpeakerName(currentSentenceIndex);
            speakerNameText.text = speakerName;
        }
    }

    private void OnContinueClicked()
    {
        if (isTyping || UIController.MenuOpen) return; // 如果正在打字，忽略点击

        currentSentenceIndex++;
        if (continueButton != null) continueButton.gameObject.SetActive(false);
        StartCoroutine(PlayNextSentence());
    }

    private IEnumerator TypeSentence(string sentence)
    {
        isTyping = true;
        finishSentence = false;
        typingStartFrame = Time.frameCount;
        dialogueText.text = "";
        foreach (char letter in sentence.ToCharArray())
        {
            if (finishSentence) break;
            dialogueText.text += letter;
            yield return null;
        }
        // Enter shows the rest of this line at once. The next line still waits for the player.
        dialogueText.text = sentence;
        isTyping = false;
    }

    private void Update()
    {
        if (!IsOpen) return;
        // The shop, the pause menu and the bag own the keyboard and the pointer while they are in front.
        SetBoxInert(waitingForShop || UIController.MenuOpen);
        if (waitingForShop)
        {
            if (!ShopIsOpen()) ReturnFromShop();
            return;
        }
        if (UIController.MenuOpen) return;
        // The press that chose an option or a line starts typing; only a later press completes it.
        if (isTyping && Time.frameCount > typingStartFrame && SubmitPressed())
            finishSentence = true;
        KeepFocus();
    }

    private static bool SubmitPressed()
    {
        var events = EventSystem.current;
        if (events != null && events.currentInputModule is InputSystemUIInputModule module &&
            module.submit != null && module.submit.action != null)
            return module.submit.action.WasPressedThisFrame();
        var keyboard = Keyboard.current;
        return keyboard != null && keyboard.enterKey.wasPressedThisFrame;
    }

    // One option always stays highlighted for the keyboard, even after a click on empty space.
    private void KeepFocus()
    {
        var events = EventSystem.current;
        if (events == null) return;
        var selected = events.currentSelectedGameObject;
        bool continueShown = continueButton != null && continueButton.gameObject.activeInHierarchy;
        if (choiceButtonsContainer.gameObject.activeInHierarchy && activeChoiceButtons.Count > 0)
        {
            if (selected != null && activeChoiceButtons.Contains(selected))
            {
                lastChoice = selected;
                return;
            }
            if (selected != null && continueShown && selected == continueButton.gameObject) return;
            events.SetSelectedGameObject(lastChoice != null && activeChoiceButtons.Contains(lastChoice)
                ? lastChoice : activeChoiceButtons[0]);
        }
        else if (continueShown && selected != continueButton.gameObject)
            events.SetSelectedGameObject(continueButton.gameObject);
    }

    private void DisplayChoicesOrContinue()
    {
        if (questAction != null)
        {
            UnityAction confirm = questAction;
            AddChoiceButton(questActionLabel, () =>
            {
                EndDialogue();
                confirm();
            });
            AddChoiceButton("Later", EndDialogue);
        }
        else if (currentNode.choices == null || currentNode.choices.Count == 0)
        {
            // 没有分支，显示"继续"按钮（结束对话）
            if (continueButton != null)
            {
                continueButton.gameObject.SetActive(true);
                continueButton.onClick.RemoveAllListeners();
                continueButton.onClick.AddListener(EndDialogue);
                Focus(continueButton);
            }
            return;
        }
        else
        {
            // 有分支，显示选项按钮
            foreach (PlayerChoice choice in currentNode.choices)
                AddChoiceButton(choice.choiceText, () => OnChoiceSelected(choice));
        }
        LinkChoices();
        choiceButtonsContainer.gameObject.SetActive(true);
        Focus(activeChoiceButtons[0].GetComponent<Button>());
    }

    // A menu that opens while a line is typing keeps the keyboard. KeepFocus picks the options up once it closes.
    private static void Focus(Selectable target)
    {
        if (!UIController.MenuOpen) target.Select();
    }

    private void FocusChoice(int index)
    {
        if (index < 0 || index >= activeChoiceButtons.Count) return;
        lastChoice = activeChoiceButtons[index];
        Focus(lastChoice.GetComponent<Button>());
    }

    private void AddChoiceButton(string label, UnityAction action)
    {
        GameObject button = Instantiate(choiceButtonPrefab, choiceButtonsContainer);
        activeChoiceButtons.Add(button);
        var text = button.GetComponentInChildren<TMP_Text>();
        text.text = label;
        var pick = button.GetComponent<Button>();
        SelectionHighlight.Attach(pick, true, text);
        pick.onClick.AddListener(() =>
        {
            // Destroy is deferred. An old click must not act on the next conversation,
            // and nothing here acts while a menu is in front.
            if (!UIController.MenuOpen && activeChoiceButtons.Contains(button) && button.activeInHierarchy)
                action();
        });
    }

    // Up and Down move through the options, and "continue" when it is offered with them, and wrap around.
    // Nothing else on screen takes the focus.
    private void LinkChoices(Selectable extra = null)
    {
        var chain = new List<Selectable>(activeChoiceButtons.Count + 1);
        foreach (GameObject option in activeChoiceButtons)
            chain.Add(option.GetComponent<Button>());
        if (extra != null) chain.Add(extra);
        int count = chain.Count;
        for (int i = 0; i < count; i++)
        {
            chain[i].navigation = new Navigation
            {
                mode = Navigation.Mode.Explicit,
                selectOnUp = chain[(i + count - 1) % count],
                selectOnDown = chain[(i + 1) % count]
            };
        }
    }

    private void OnChoiceSelected(PlayerChoice choice)
    {
        // 事件分发
        switch (choice.eventType)
        {
            case DialogueChoiceEventType.OfferPassage:
                var wallet = UIController.instance;
                if (wallet == null || choice.nextNode == null || !choice.nextNode.IsValid() ||
                    !int.TryParse(choice.stringParameter, out int fare) || fare != UIController.PassageFare)
                {
                    dialogueText.text = "This fare quote is unavailable. Cancel or trade with Marro." + PassageBalance();
                    return;
                }
                passageWallet = wallet;
                passageOffer = choice;
                break;
            case DialogueChoiceEventType.PayPassage:
                string reason = "This fare quote has expired. Cancel and speak to Marro again.";
                if (passageWallet == null || passageWallet != UIController.instance || choice.nextNode == null ||
                    !choice.nextNode.IsValid() || !int.TryParse(passageOffer?.stringParameter, out int quotedFare) ||
                    !passageWallet.TryPayFare(quotedFare, out reason))
                {
                    dialogueText.text = reason + PassageBalance();
                    return;
                }
                passageOffer = null;
                passageWallet = null;
                break;
            case DialogueChoiceEventType.OpenShop:
                if (UIManager.instance == null || !UIManager.instance.TryOpenShopPanel(choice.stringParameter == "Sell"))
                {
                    dialogueText.text = "Trading is unavailable. Choose again or leave.";
                    return;
                }
                // The conversation waits behind the shop. Closing the shop returns to these options,
                // or to the choice's next node when it has one.
                WaitForShop(choice.nextNode != null ? choice.nextNode : currentNode, currentNode.choices.IndexOf(choice));
                return;
            case DialogueChoiceEventType.OpenBag:
                UIManager.instance.OpenBagPanel();
                break;
            case DialogueChoiceEventType.CloseShop:
                UIManager.instance.CloseShopPanel();
                break;
            case DialogueChoiceEventType.CloseBag:
                UIManager.instance.CloseBagPanel();
                break;

            case DialogueChoiceEventType.StartQuest:
                bool accepted = QuestManager.Instance != null && !string.IsNullOrEmpty(choice.stringParameter)
                    && QuestManager.Instance.StartQuest(choice.stringParameter);
                if (!accepted && choice.retryQuestOnFailure)
                {
                    dialogueText.text = $"Could not accept quest {choice.stringParameter}. Choose again to retry, or continue to leave.";
                    if (continueButton != null)
                    {
                        continueButton.onClick.RemoveAllListeners();
                        continueButton.onClick.AddListener(EndDialogue);
                        continueButton.gameObject.SetActive(true);
                        LinkChoices(continueButton);
                    }
                    return;
                }
                break;
            // 可扩展更多事件
            // case DialogueChoiceEventType.CloseShopAndEnd:
            //     UIManager.instance.CloseShopPanelAndEndDialogue();
            //     break;
            // case DialogueChoiceEventType.CloseBagAndEnd:
            //     UIManager.instance.CloseBagPanelAndEndDialogue();
            //     break;
        }

        // 跳转下一个节点或结束
        if (choice.nextNode == null)
            EndDialogue();
        else if (choice.nextNode == startNode)
            BackToStart();
        else
        {
            // A paid fare or an accepted quest cannot be taken back. Esc and the shop return to what follows it.
            if (choice.eventType == DialogueChoiceEventType.PayPassage ||
                choice.eventType == DialogueChoiceEventType.StartQuest)
                startNode = choice.nextNode;
            ShowNode(choice.nextNode);
        }
    }

    // Esc in a conversation goes back to the options it opened with. Those options themselves, and
    // conversations without options, leave Esc to the pause menu.
    internal bool TryStepBack()
    {
        if (!IsOpen || waitingForShop || questAction != null || startNode == null ||
            currentNode == startNode || startNode.choices == null || startNode.choices.Count == 0)
            return false;
        BackToStart();
        return true;
    }

    private void BackToStart()
    {
        // A fare quote is made again when the player asks for it again.
        passageOffer = null;
        passageWallet = null;
        ShowOptions(startNode);
    }

    private void WaitForShop(DialogueNode next, int option)
    {
        afterShop = next;
        shopChoice = option;
        waitingForShop = true;
        SetBoxVisible(false);
        SetBoxInert(true);
    }

    private void StopWaitingForShop()
    {
        waitingForShop = false;
        afterShop = null;
        SetBoxVisible(true);
        SetBoxInert(UIController.MenuOpen);
    }

    private void ReturnFromShop()
    {
        var next = afterShop;
        int option = next == currentNode ? shopChoice : -1;
        StopWaitingForShop();
        if (next == null) EndDialogue();
        else if (next == currentNode)
        {
            ShowOptions(next);
            FocusChoice(option);
        }
        else if (next == startNode) BackToStart();
        else ShowNode(next);
    }

    private static bool ShopIsOpen()
    {
        var run = UIController.instance;
        return run != null && run.ShopScreen != null && run.ShopScreen.activeInHierarchy;
    }

    // The box stays open behind the shop, so nothing else starts a conversation, but it is not drawn.
    private void SetBoxVisible(bool visible)
    {
        if (dialogueBox == null) return;
        if (dialogueBox.TryGetComponent<Canvas>(out var canvas))
        {
            canvas.enabled = visible;
            if (dialogueBox.TryGetComponent<GraphicRaycaster>(out var raycaster)) raycaster.enabled = visible;
            return;
        }
        var group = dialogueBox.GetComponent<CanvasGroup>();
        if (group == null)
        {
            if (visible) return;
            group = dialogueBox.AddComponent<CanvasGroup>();
        }
        group.alpha = visible ? 1f : 0f;
    }

    // Options behind the shop or a menu can be neither reached with the arrow keys nor pressed.
    private void SetBoxInert(bool inert)
    {
        if (dialogueBox == null) return;
        if (!dialogueBox.TryGetComponent<CanvasGroup>(out var group))
        {
            if (!inert) return;
            group = dialogueBox.AddComponent<CanvasGroup>();
        }
        if (group.interactable != inert && group.blocksRaycasts != inert) return;
        group.interactable = !inert;
        group.blocksRaycasts = !inert;
    }

    public void EndDialogue()
    {
        StopAllCoroutines();
        isTyping = false;
        passageOffer = null;
        passageWallet = null;
        isQuestReminder = false;
        questAction = null;
        startNode = null;
        StopWaitingForShop();
        dialogueBox.SetActive(false);
        ClearButtons();
        UIController.RefreshCursor();
        if (resumeTimeline && TimelineManager.Instance != null)
        {
            resumeTimeline = false;
            TimelineManager.Instance.EndDialogue();
        }
    }

    public void CancelTimelineDialogue()
    {
        if (!resumeTimeline) return;
        StopAllCoroutines();
        isTyping = false;
        resumeTimeline = false;
        EndDialogue();
    }

    private static string PassageBalance()
    {
        var wallet = UIController.instance;
        return wallet == null ? "" :
            $"\nWallet: {wallet.Coins} gold ({wallet.SpendableCoins} spendable, {wallet.ReservedFare} reserved for passage).";
    }
}
