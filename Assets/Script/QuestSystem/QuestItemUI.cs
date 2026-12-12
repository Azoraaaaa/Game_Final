using UnityEngine;
using TMPro;
using System.Linq;
using UnityEngine.UI;

public class QuestItemUI : MonoBehaviour
{
    [Header("UI Elements")]
    public TMP_Text titleText;
    
    private QuestData questData;
    public string QuestID => questData?.questID;
    private const float AltarWidth = 1260f;
    private const float AltarPadding = 42f;
    private RectTransform altarContainer;
    private string shownAction;
    private Level3QuestGuide.Phase shownStage;
    private int shownRecovered = -1;
    private int shownPlaced = -1;
    
    public void SetupQuest(QuestData quest)
    {
        questData = quest;
        if (quest != null && titleText != null) titleText.text = quest.questTitle;
    }

    // Keep the quest artwork over a dark backing so the text holds up against bright coral and water.
    internal void FitAltarProgress()
    {
        var row = (RectTransform)transform;
        altarContainer = (RectTransform)row.parent;
        altarContainer.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, AltarWidth);
        row.anchorMin = Vector2.zero;
        row.anchorMax = Vector2.one;
        row.offsetMin = row.offsetMax = Vector2.zero;

        var background = GetComponentInChildren<Image>(true);
        if (background != null)
        {
            background.rectTransform.anchorMin = Vector2.zero;
            background.rectTransform.anchorMax = Vector2.one;
            background.rectTransform.offsetMin = background.rectTransform.offsetMax = Vector2.zero;
            background.raycastTarget = false;
        }
        var backing = gameObject.AddComponent<Image>();
        backing.color = new Color32(18, 22, 27, 226);
        backing.raycastTarget = false;
        titleText.rectTransform.anchorMin = Vector2.zero;
        titleText.rectTransform.anchorMax = Vector2.one;
        titleText.rectTransform.offsetMin = new Vector2(AltarPadding, 16f);
        titleText.rectTransform.offsetMax = new Vector2(-AltarPadding, -16f);
        titleText.enableAutoSizing = false;
        titleText.fontStyle = FontStyles.Normal;
        titleText.fontSize = 52f;
        titleText.alignment = TextAlignmentOptions.TopLeft;
        titleText.raycastTarget = false;
    }

    internal void ShowAltarProgress(Level3QuestGuide guide)
    {
        var gems = guide.Gems;
        int recovered = 0, placed = 0;
        for (int i = 0; i < gems.Count; i++)
        {
            var gem = gems[i];
            if (gem.Held || gem.Placed) recovered++;
            if (gem.Placed) placed++;
        }
        var stage = guide.Stage;
        string action = guide.NextAction;
        if (shownStage == stage && shownAction == action && shownRecovered == recovered && shownPlaced == placed) return;
        shownStage = stage;
        shownAction = action;
        shownRecovered = recovered;
        shownPlaced = placed;

        bool complete = stage == Level3QuestGuide.Phase.Complete;
        bool showCounts = !complete && (stage != Level3QuestGuide.Phase.MeetMermaid || recovered > 0);
        string mapHint = complete ? "" : "    <size=37><color=#DBD5CA>[M] Map</color></size>";
        string counts = showCounts
            ? $"\n<size=41><color=#D9D5CE>Gems recovered  <b><color=#FFDE9F>{recovered}/{gems.Count}</color></b>    On the altar  <b><color=#FFDE9F>{placed}/{gems.Count}</color></b></color></size>"
            : "";
        string content = $"<size=46><color=#E8C68C>{questData.questTitle}</color></size>{mapHint}\n<b>{action}</b>{counts}";
        titleText.text = content;
        // Measure at the authored canvas resolution; a longer objective gets a second line without shrinking the text.
        float height = titleText.GetPreferredValues(content, AltarWidth - 2f * AltarPadding, Mathf.Infinity).y;
        altarContainer.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, Mathf.Ceil(height) + 36f);
    }
    
    // Each objective shows what the bag holds against what the giver asks for, counted the way the giver checks.
    public void ShowObjective()
    {
        if (questData == null || titleText == null) return;
        string goal = questData.questDescription;
        var quests = QuestManager.Instance;
        if (QuestID == QuestManager.CampQuest && quests != null && quests.GuardCount > 0)
        {
            goal = quests.CampCleared
                ? "Return to the village chief."
                : $"Defeat the hilltop guards  {quests.GuardsDefeated}/{quests.GuardCount}";
        }
        else if (questData.objectives != null && questData.objectives.Count > 0)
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
