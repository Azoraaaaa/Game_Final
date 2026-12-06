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
    
    public void ShowObjective()
    {
        if (questData == null || titleText == null) return;
        string goal = questData.questDescription;
        if (questData.objectives != null && questData.objectives.Count > 0)
        {
            goal = string.Join(", ", questData.objectives.Select(o => $"{o.requiredAmount} {o.description}"));
        }
        if (!string.IsNullOrWhiteSpace(goal))
            titleText.text = $"{questData.questTitle}\n<size=80%>{goal}</size>";
    }
}
