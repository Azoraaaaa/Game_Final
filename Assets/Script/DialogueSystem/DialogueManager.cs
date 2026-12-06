using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using TMPro;
using UnityEngine.UI;
using UnityEngine.Events;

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
    private bool resumeTimeline;
    private string questProgress;
    private string questActionLabel;
    private UnityAction questAction;
    private bool isQuestReminder;
    private UIController passageWallet;
    private PlayerChoice passageOffer;

    public bool IsQuestReminder => isQuestReminder && dialogueBox != null && dialogueBox.activeInHierarchy;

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
        if (resumeTimeline)
            TimelineManager.Instance.PauseForDialogue(node.finishTimelineOnExit);
        dialogueBox.SetActive(true);
        ShowNode(node);
    }

    private void ShowNode(DialogueNode node)
    {
        currentNode = node;
        currentSentenceIndex = 0; // 重置句子索引

        // 清理旧按钮
        foreach (GameObject button in activeChoiceButtons)
            Destroy(button);
        activeChoiceButtons.Clear();
        choiceButtonsContainer.gameObject.SetActive(false);
        if (continueButton != null) continueButton.gameObject.SetActive(false);

        // 开始播放第一句台词
        StartCoroutine(PlayNextSentence());
    }
    
    private IEnumerator PlayNextSentence()
    {
        if (currentNode.sentences == null || currentSentenceIndex >= currentNode.sentences.Length)
        {
            // 所有台词播放完毕，显示选择或结束
            DisplayChoicesOrContinue();
            yield break;
        }
        
        string currentSentence = currentNode.sentences[currentSentenceIndex];
        if (!string.IsNullOrEmpty(questProgress) && currentSentenceIndex == currentNode.sentences.Length - 1)
            currentSentence += "\n" + questProgress;
        if (currentNode.showPassageBalance && currentSentenceIndex == currentNode.sentences.Length - 1)
            currentSentence += PassageBalance();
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
                continueButton.Select();
            }
        }
        else
        {
            // 所有句子播放完毕，显示选择或结束
            DisplayChoicesOrContinue();
        }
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
        if (isTyping) return; // 如果正在打字，忽略点击
        
        currentSentenceIndex++;
        if (continueButton != null) continueButton.gameObject.SetActive(false);
        StartCoroutine(PlayNextSentence());
    }

    private IEnumerator TypeSentence(string sentence)
    {
        isTyping = true;
        dialogueText.text = "";
        foreach (char letter in sentence.ToCharArray())
        {
            dialogueText.text += letter;
            yield return null;
        }
        isTyping = false;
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
                continueButton.Select();
            }
            return;
        }
        else
        {
            // 有分支，显示选项按钮
            foreach (PlayerChoice choice in currentNode.choices)
                AddChoiceButton(choice.choiceText, () => OnChoiceSelected(choice));
        }
        choiceButtonsContainer.gameObject.SetActive(true);
        activeChoiceButtons[0].GetComponent<Button>().Select();
    }

    private void AddChoiceButton(string label, UnityAction action)
    {
        GameObject button = Instantiate(choiceButtonPrefab, choiceButtonsContainer);
        activeChoiceButtons.Add(button);
        button.GetComponentInChildren<TMP_Text>().text = label;
        button.GetComponent<Button>().onClick.AddListener(() =>
        {
            // Destroy is deferred. An old click must not act on the next conversation.
            if (activeChoiceButtons.Contains(button) && button.activeInHierarchy)
                action();
        });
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
                break;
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
        if (choice.nextNode != null)
            ShowNode(choice.nextNode);
        else
            EndDialogue();
    }

    public void EndDialogue()
    {
        passageOffer = null;
        passageWallet = null;
        isQuestReminder = false;
        questAction = null;
        dialogueBox.SetActive(false);
        choiceButtonsContainer.gameObject.SetActive(false);
        if (continueButton != null) continueButton.gameObject.SetActive(false);
        foreach (GameObject button in activeChoiceButtons)
            Destroy(button);
        activeChoiceButtons.Clear();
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
