using System.Collections.Generic;
using UnityEngine;
using TMPro;
using UnityEngine.UI;
using System.Linq;

public class QuestUI : MonoBehaviour
{
    [Header("UI References")]
    public GameObject questPanel;
    public Transform mainQuestContainer;
    public Transform sideQuestContainer;
    public GameObject questItemPrefab;
    [SerializeField] private bool showObjectives;
    
    private List<GameObject> activeQuestItems = new List<GameObject>();
    
    // The run's bag, followed while this panel is enabled. It outlives the level, so the panel lets go on unload.
    private InventoryController bag;
    private Level3QuestGuide altar;
    private QuestItemUI altarRow;
    private float nextAltarRefresh;

    private void OnEnable() => FollowBag();
    private void OnDisable() => SetBag(null);
    // The bag can be bound after this panel wakes, or rebound for a new run.
    private void LateUpdate()
    {
        if (bag != InventoryController.instance) FollowBag();
        if (altarRow == null) return;
        bool visible = !UIController.BlocksGameplayInput;
        if (altarRow.gameObject.activeSelf != visible) altarRow.gameObject.SetActive(visible);
        if (visible && Time.unscaledTime >= nextAltarRefresh) RefreshAltar();
    }

    private void FollowBag()
    {
        SetBag(InventoryController.instance);
        RefreshObjectives();
    }

    private void SetBag(InventoryController next)
    {
        if (bag == next) return;
        if (bag != null) bag.ItemsChanged -= RefreshObjectives;
        bag = next;
        if (bag != null) bag.ItemsChanged += RefreshObjectives;
    }

    // Held amounts follow the bag as items are picked up, dropped, used, sold or delivered.
    private void RefreshObjectives()
    {
        if (altarRow != null) RefreshAltar();
        if (!showObjectives) return;
        foreach (var item in activeQuestItems)
            if (item != null && item.TryGetComponent<QuestItemUI>(out var view) && view != altarRow) view.ShowObjective();
    }

    private void RefreshAltar()
    {
        altar.Refresh();
        altarRow.ShowAltarProgress(altar);
        nextAltarRefresh = Time.unscaledTime + 0.4f;
    }

    void Start()
    {
        if (questPanel != null)
        {
            // 默认显示任务面板，而不是隐藏
            questPanel.SetActive(true);
            // 初始化任务列表
            UpdateQuestList();
        }
    }
    
    // 更新任务列表
    public void UpdateQuestList()
    {
        ClearQuestItems();
        altarRow = null;
        
        if (QuestManager.Instance == null) return;

        // The mermaid is the first objective, before M03 is accepted. Keep its one HUD row through the fight.
        altar = Level3QuestGuide.ForScene(gameObject.scene);
        var altarQuest = altar != null ? QuestManager.Instance.GetQuestData("M03") : null;
        if (altarQuest != null)
        {
            altarRow = CreateQuestItem(altarQuest, mainQuestContainer);
            if (altarRow != null)
            {
                altarRow.FitAltarProgress();
                RefreshAltar();
            }
        }
        
        // 显示主线任务
        var mainQuests = QuestManager.Instance.GetActiveQuests().FindAll(q => q.questType == QuestType.Main);
        foreach (var quest in mainQuests)
        {
            if (quest != altarQuest || altarRow == null) CreateQuestItem(quest, mainQuestContainer);
        }
        
        // 显示支线任务
        var sideQuests = QuestManager.Instance.GetActiveQuests().FindAll(q => q.questType == QuestType.Side);
        foreach (var quest in sideQuests)
        {
            CreateQuestItem(quest, sideQuestContainer);
        }
    }
    
    // 创建任务项
    private QuestItemUI CreateQuestItem(QuestData quest, Transform container)
    {
        GameObject questItem = Instantiate(questItemPrefab, container);
        activeQuestItems.Add(questItem);
        
        // 设置任务信息
        var questItemUI = questItem.GetComponent<QuestItemUI>();
        if (questItemUI != null)
        {
            questItemUI.SetupQuest(quest);
            if (showObjectives) questItemUI.ShowObjective();
        }
        return questItemUI;
    }
    
    // (因为我们不再显示详细进度，这个方法可以暂时留空或移除)
    public void UpdateQuestProgress(string questID)
    {
        foreach (var item in activeQuestItems)
            if (item != null && item.TryGetComponent<QuestItemUI>(out var row) && row.QuestID == questID)
                row.ShowObjective();
    }
    
    // 清除任务项
    private void ClearQuestItems()
    {
        foreach (var item in activeQuestItems)
        {
            if (item == null) continue;
            item.SetActive(false);
            Destroy(item);
        }
        activeQuestItems.Clear();
    }
    
    // 显示/隐藏任务面板
    public void ToggleQuestPanel()
    {
        if (questPanel != null)
        {
            questPanel.SetActive(!questPanel.activeSelf);
            if (questPanel.activeSelf)
            {
                UpdateQuestList();
            }
        }
    }
    
    // 显示任务面板
    public void ShowQuestPanel()
    {
        if (questPanel != null)
        {
            questPanel.SetActive(true);
            UpdateQuestList();
        }
    }
    
    // 隐藏任务面板
    public void HideQuestPanel()
    {
        if (questPanel != null)
        {
            questPanel.SetActive(false);
        }
    }
}
