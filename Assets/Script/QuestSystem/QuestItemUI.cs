using UnityEngine;
using TMPro;
using System.Linq;

public class QuestItemUI : MonoBehaviour
{
    [Header("UI Elements")]
    public TMP_Text titleText;
    
    private QuestData questData;
    public string QuestID => questData?.questID;
    
    public void SetupQuest(QuestData quest)
    {
        questData = quest;
        if (quest != null && titleText != null) titleText.text = quest.questTitle;
    }
    
    // Each objective shows what the bag holds against what the giver asks for, counted the way the giver checks.
    public void ShowObjective()
    {
        if (questData == null || titleText == null) return;
        string goal = questData.questDescription;
        if (questData.objectives != null && questData.objectives.Count > 0)
        {
            var bag = InventoryController.instance;
            goal = string.Join(" · ", questData.objectives.Where(o => o != null).Select(o => Progress(o, bag)));
        }
        if (!string.IsNullOrWhiteSpace(goal))
            titleText.text = $"{questData.questTitle}\n<size=80%>{goal}</size>";
    }

    private static string Progress(QuestObjective objective, InventoryController bag)
    {
        int held = bag != null ? bag.GetItemCount(objective.objectiveID) : 0;
        return $"{objective.description} {Mathf.Min(held, objective.requiredAmount)}/{objective.requiredAmount}";
    }
}
