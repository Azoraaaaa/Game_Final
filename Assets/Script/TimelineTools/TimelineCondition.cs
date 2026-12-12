using UnityEngine;
using UnityEngine.Playables;
using System.Collections.Generic;

[System.Serializable]
public class TimelineState
{
    public PlayableDirector timeline;
    public bool isLevel1Departure;
    [Tooltip("This Timeline ends the level and then loads the next one. Its prompt shows even while the conditions below are unmet; " +
        "E then says what is missing. The Required Item only has to be in the bag and is not used up.")]
    public bool isLevelExit;
    public bool canRepeat = false;
    public bool hasPlayed = false;
    public string requiredItemId = "";
    public string requiredQuestId = "";
    public bool isQuestComplete = false;
    [Tooltip("Only offer the chief's final report when every guard in the hill camp has been defeated.")]
    public bool requiresClearedCamp;
    [Tooltip("Optional quest to finish after the exit sequence successfully starts.")]
    public string completeQuestOnExit;
    [Tooltip("Level exit only. Shown on E while the Required Quest is not yet as Is Quest Complete asks. Checked before the item.")]
    public string lockedQuestText;
    [Tooltip("Level exit only. Shown on E while the bag holds no Required Item.")]
    public string lockedItemText;
    [Tooltip("Level exit only. Where the player is put when the ending starts, turned to its heading on the ground plane. " +
        "Place it at the height the player stands at there (in Play Mode, read the player's Y): the player does not fall " +
        "while the ending plays. Left empty, the player stays where they stand.")]
    public Transform exitStandPoint;
}

public class TimelineCondition : MonoBehaviour
{
    public TimelineState[] timelineStates;
    private int currentStateIndex = 0;

    [Header("Quest conversation")]
    [SerializeField] private QuestData offeredQuest;
    [SerializeField] private PlayableDirector introduction;
    [SerializeField] private DialogueNode inProgressDialogue;
    [SerializeField] private DialogueNode completedDialogue;
    [SerializeField] private bool showInventoryProgress;
    [SerializeField] private PlayableDirector lesson;
    [SerializeField] private DialogueNode paidPassageDialogue;

    [Header("Later visits")]
    [Tooltip("After this run's first Timeline here, talking opens this conversation instead of replaying the Timeline.")]
    [SerializeField] private DialogueNode revisitDialogue;
    // Set when a Timeline here starts. Level1 loads fresh for each new run.
    private bool introduced;

    private const string FistQuestId = "S11";
    private const string SwordQuestId = "S12";

    // The quest map uses this to find the quest's giver.
    internal QuestData OfferedQuest => offeredQuest;

    internal bool IsInteractionAvailable()
    {
        var manager = TimelineManager.Instance;
        var dialogue = DialogueManager.Instance;
        if (manager == null || manager.IsPlayingLesson || manager.IsPlayingCinematic ||
            (dialogue != null && dialogue.dialogueBox.activeInHierarchy)) return false;
        if (offeredQuest != null)
        {
            if (dialogue == null || introduction == null || !introduction.isActiveAndEnabled ||
                introduction.state == PlayState.Playing) return false;
            var status = QuestManager.Instance != null ? QuestManager.Instance.GetQuestStatus(offeredQuest.questID) : QuestStatus.NotStarted;
            if (status == QuestStatus.InProgress) return inProgressDialogue != null;
            if (status == QuestStatus.Completed) return completedDialogue != null;
            return introduction.playableAsset != null;
        }
        if (paidPassageDialogue != null && UIController.instance != null && UIController.instance.FarePaid)
            return dialogue != null;
        if (introduced && revisitDialogue != null) return dialogue != null && CanRevisit();
        for (int i = currentStateIndex; timelineStates != null && i < timelineStates.Length; i++)
        {
            var state = timelineStates[i];
            if (state == null || state.timeline == null || !state.timeline.isActiveAndEnabled ||
                state.timeline.playableAsset == null || state.timeline.state == PlayState.Playing) continue;
            // The boat and a level exit also answer players who are not ready yet, with the next step or what is missing.
            if (state.isLevel1Departure || state.isLevelExit || CanPlayState(state)) return true;
        }
        return false;
    }

    public bool TryPlayTimeline() => TryPlayTimeline(false);

    internal bool TryPlayTimeline(bool chase)
    {
        var manager = TimelineManager.Instance;
        if (manager == null || manager.IsPlayingLesson || manager.IsPlayingCinematic)
            return false;
        if (offeredQuest != null)
            return TryQuestConversation();
        if (paidPassageDialogue != null && UIController.instance != null && UIController.instance.FarePaid)
        {
            var dialogue = DialogueManager.Instance;
            if (dialogue == null || dialogue.dialogueBox.activeInHierarchy) return false;
            dialogue.StartQuestReminder(paidPassageDialogue, null);
            return true;
        }
        if (introduced && revisitDialogue != null)
        {
            var dialogue = DialogueManager.Instance;
            if (dialogue == null || dialogue.dialogueBox.activeInHierarchy || !CanRevisit()) return false;
            dialogue.StartQuestReminder(revisitDialogue, null);
            return true;
        }

        Debug.Log(">>> TryPlayTimeline called");

        if (currentStateIndex >= timelineStates.Length)
            return false;

        var state = timelineStates[currentStateIndex];
        if (state.isLevel1Departure)
        {
            string reason = "The departure timeline is unavailable. Try the boat again.";
            if (manager != null && manager.TryPlayDeparture(state.timeline, out reason)) return true;
            if (UIManager.instance != null) UIManager.instance.ShowNotification(reason, 4f);
            return false;
        }
        // A level exit stays where it is: it neither marks itself played nor moves on to the next state.
        if (state.isLevelExit)
        {
            string reason = LockedReason(state);
            if (reason == null)
            {
                reason = "The way on is not ready. Try again.";
                if (manager != null && manager.TryPlayLevelExit(state.timeline, state.exitStandPoint, out reason))
                {
                    var quests = QuestManager.Instance;
                    if (quests != null && !string.IsNullOrEmpty(state.completeQuestOnExit) &&
                        quests.GetQuestStatus(state.completeQuestOnExit) == QuestStatus.InProgress)
                        quests.CompleteQuest(state.completeQuestOnExit);
                    return true;
                }
            }
            if (UIManager.instance != null) UIManager.instance.ShowNotification(reason, 4f);
            return false;
        }

        // 尝试播放当前状态
        if (CanPlayCurrentTimeline())
        {
            return PlayCurrentTimeline(chase);
        }
        else
        {
            // 如果当前状态无法播放，尝试自动推进到下一个可用状态
            Debug.Log($"Current state {currentStateIndex} cannot play, trying to advance...");
            return TryAdvanceToNextPlayableState(chase);
        }
    }

    private bool TryQuestConversation()
    {
        var dialogue = DialogueManager.Instance;
        if (dialogue == null || dialogue.dialogueBox.activeInHierarchy ||
            introduction == null || introduction.state == PlayState.Playing)
            return false;

        var status = QuestManager.Instance != null
            ? QuestManager.Instance.GetQuestStatus(offeredQuest.questID)
            : QuestStatus.NotStarted;
        if (status == QuestStatus.NotStarted || status == QuestStatus.Failed)
        {
            if (TimelineManager.Instance == null) return false;
            // Recreate dialogue clips on a retry, including their per-graph played flags.
            introduction.Stop();
            introduction.time = 0;
            TimelineManager.Instance.Play(introduction);
            return true;
        }

        var node = status == QuestStatus.InProgress ? inProgressDialogue : completedDialogue;
        if (node == null) return false;
        if (status == QuestStatus.InProgress && showInventoryProgress)
        {
            string progress = GetInventoryProgress(out bool ready);
            if (ready) dialogue.StartQuestReminder(node, progress, "Confirm delivery", ConfirmTraining);
            else dialogue.StartQuestReminder(node, progress);
        }
        else if (offeredQuest.questID == UIController.ChiefQuestId)
        {
            if (status == QuestStatus.Completed) ReportTraining();
            else
            {
                string progress = QuestManager.Instance.GetChiefProgress(out bool ready);
                if (ready) dialogue.StartQuestReminder(node, progress, "Report training", ReportTraining);
                else dialogue.StartQuestReminder(node, progress);
            }
        }
        else dialogue.StartQuestReminder(node, null);
        return true;
    }

    private string GetInventoryProgress(out bool ready)
    {
        ready = false;
        var inventory = InventoryController.instance;
        if (inventory == null) return "Your inventory is unavailable. Check back in a moment.";
        if (offeredQuest.objectives == null || offeredQuest.objectives.Count == 0)
            return "The delivery requirements are unavailable.";

        var lines = new List<string>();
        ready = true;
        foreach (var objective in offeredQuest.objectives)
        {
            if (objective == null || string.IsNullOrEmpty(objective.objectiveID) || objective.requiredAmount <= 0)
            {
                ready = false;
                return "The delivery requirements are unavailable.";
            }
            int held = inventory.GetItemCount(objective.objectiveID);
            int missing = Mathf.Max(0, objective.requiredAmount - held);
            string line = $"{objective.description}: {held}/{objective.requiredAmount}";
            if (missing > 0)
            {
                line += $" (need {missing} more)";
                ready = false;
            }
            lines.Add(line);
        }
        if (ready) lines.Add("You have everything. Ready to deliver.");
        return string.Join("\n", lines);
    }

    private bool CanSubmitQuest(out QuestManager quests)
    {
        quests = QuestManager.Instance;
        if (quests == null || offeredQuest == null || quests.GetQuestData(offeredQuest.questID) != offeredQuest)
        {
            DialogueManager.Instance.StartQuestReminder(inProgressDialogue, "This quest is unavailable. Please return later.");
            return false;
        }
        QuestStatus status = quests.GetQuestStatus(offeredQuest.questID);
        if (status == QuestStatus.InProgress) return true;
        if (status == QuestStatus.Completed)
            DialogueManager.Instance.StartQuestReminder(completedDialogue, null);
        else
            DialogueManager.Instance.StartQuestReminder(inProgressDialogue, "Accept the quest before reporting back.");
        return false;
    }

    private void ConfirmTraining()
    {
        if (!CanSubmitQuest(out var quests)) return;
        var dialogue = DialogueManager.Instance;
        string progress = GetInventoryProgress(out bool ready);
        if (!ready)
        {
            dialogue.StartQuestReminder(inProgressDialogue, progress);
            return;
        }

        var game = GameManager.Instance;
        bool isFist = offeredQuest.questID == FistQuestId;
        TrainingSkill skill = isFist ? TrainingSkill.Fist : TrainingSkill.Sword;
        if ((!isFist && offeredQuest.questID != SwordQuestId) || game == null || !game.CanGrantTraining(skill))
        {
            dialogue.StartQuestReminder(inProgressDialogue, "Your training equipment is unavailable. Please return later.");
            return;
        }
        var timelines = TimelineManager.Instance;
        string reason = "The lesson is unavailable. Please return later.";
        if (timelines == null || !timelines.CanPlayLesson(lesson, out reason))
        {
            dialogue.StartQuestReminder(inProgressDialogue, reason);
            return;
        }

        if (isFist && !InventoryController.instance.TryConsumeQuestItems(offeredQuest, out reason))
        {
            dialogue.StartQuestReminder(inProgressDialogue, reason);
            return;
        }
        game.GrantTraining(skill);
        quests.CompleteQuest(offeredQuest.questID);
        if (!timelines.PlayLesson(lesson))
            dialogue.StartQuestReminder(completedDialogue, "Your training has been recorded. The lesson could not play.");
    }

    private void ReportTraining()
    {
        if (this == null || gameObject.scene != UnityEngine.SceneManagement.SceneManager.GetActiveScene()) return;
        var wallet = UIController.instance;
        string reason = "Your wallet is unavailable. Please return to the Chief in a moment.";
        if (wallet != null && wallet.TrySettleTrainingReport(offeredQuest, out reason, out bool credited))
        {
            DialogueManager.Instance.StartQuestReminder(completedDialogue,
                wallet.FarePaid ? "Marro has received your fare. Your boat is ready to board." : null);
            // Later visits settle too, but only the visit that pays out shows the gift.
            if (credited) wallet.ShowChiefReward();
        }
        else
            DialogueManager.Instance.StartQuestReminder(inProgressDialogue, reason);
    }

    private bool TryAdvanceToNextPlayableState(bool chase)
    {
        int originalIndex = currentStateIndex;
        
        // 尝试推进到下一个状态
        while (currentStateIndex < timelineStates.Length)
        {
            currentStateIndex++;
            Debug.Log($"Advancing to state {currentStateIndex}");
            
            if (CanPlayCurrentTimeline())
            {
                if (PlayCurrentTimeline(chase)) return true;
                break;
            }
        }
        
        // 如果无法找到可播放的状态，恢复到原始索引
        currentStateIndex = originalIndex;
        Debug.Log("No playable state found, staying at original index");
        return false;
    }

    // The first meeting's Timeline must finish before the short conversation takes over.
    private bool CanRevisit()
    {
        if (!revisitDialogue.IsValid()) return false;
        if (timelineStates != null)
            foreach (var state in timelineStates)
                if (state != null && state.timeline != null && state.timeline.state == PlayState.Playing) return false;
        return true;
    }

    private bool PlayCurrentTimeline(bool chase)
    {
        TimelineState currentState = timelineStates[currentStateIndex];
        
        // 播放timeline
        if (!TimelineManager.Instance.TryPlay(currentState.timeline, chase)) return false;
        introduced = true;
        Debug.Log($"Playing timeline at index: {currentStateIndex}");

        // 如果不能重复播放，标记为已播放并移动到下一个状态
        if (!currentState.canRepeat)
        {
            currentState.hasPlayed = true;
            currentStateIndex++;
        }
        return true;
    }

    private bool CanPlayCurrentTimeline()
    {
        if (currentStateIndex >= timelineStates.Length)
            return false;

        return CanPlayState(timelineStates[currentStateIndex]);
    }

    private bool CanPlayState(TimelineState currentState)
    {
        if (currentState == null || currentState.timeline == null) return false;
        if (currentState.requiresClearedCamp &&
            (QuestManager.Instance == null || !QuestManager.Instance.CampCleared ||
             QuestManager.Instance.GetQuestStatus(currentState.requiredQuestId) != QuestStatus.InProgress))
            return false;

        // 如果已经播放过且不能重复，返回false
        if (currentState.hasPlayed && !currentState.canRepeat)
            return false;

        // 检查是否需要特定物品
        if (!string.IsNullOrEmpty(currentState.requiredItemId))
        {
            // 这里需要实现物品检查逻辑
            if (!HasRequiredItem(currentState.requiredItemId))
                return false;
        }

        // 检查任务状态
        if (!string.IsNullOrEmpty(currentState.requiredQuestId))
        {
            bool isCompleted = IsQuestCompleted(currentState.requiredQuestId);
            
            // 如果需要任务完成但未完成，或需要任务未完成但已完成，返回false
            if (currentState.isQuestComplete && !isCompleted)
                return false;
            if (!currentState.isQuestComplete && isCompleted)
                return false;
        }

        return true;
    }

    // The item only has to be in the bag. Nothing here uses it up.
    private bool HasRequiredItem(string itemId)
    {
        var bag = InventoryController.instance;
        return bag != null && bag.GetItemCount(itemId) > 0;
    }

    // What still keeps a level exit shut, the quest before the item. Null once nothing does.
    private string LockedReason(TimelineState state)
    {
        if (!string.IsNullOrEmpty(state.requiredQuestId) && IsQuestCompleted(state.requiredQuestId) != state.isQuestComplete)
            return string.IsNullOrEmpty(state.lockedQuestText) ? "The way on is still closed." : state.lockedQuestText;
        if (!string.IsNullOrEmpty(state.requiredItemId) && !HasRequiredItem(state.requiredItemId))
            return string.IsNullOrEmpty(state.lockedItemText) ? "Something is still missing." : state.lockedItemText;
        return null;
    }

    private bool IsQuestCompleted(string questId)
    {
        if (QuestManager.Instance != null)
        {
            return QuestManager.Instance.GetQuestStatus(questId) == QuestStatus.Completed;
        }
        return false;
    }

    // 添加一个公共方法来手动重置状态（用于调试）
    public void ResetState()
    {
        currentStateIndex = 0;
        foreach (var state in timelineStates)
        {
            state.hasPlayed = false;
        }
        Debug.Log("Timeline condition state reset");
    }

    // 添加一个公共方法来获取当前状态信息（用于调试）
    public string GetCurrentStateInfo()
    {
        if (offeredQuest != null)
            return $"{offeredQuest.questID}: {QuestManager.Instance?.GetQuestStatus(offeredQuest.questID)}";

        if (currentStateIndex >= timelineStates.Length)
            return "No more states available";
            
        var state = timelineStates[currentStateIndex];
        return $"State {currentStateIndex}: Timeline={state.timeline?.name}, HasPlayed={state.hasPlayed}, CanRepeat={state.canRepeat}";
    }
}
