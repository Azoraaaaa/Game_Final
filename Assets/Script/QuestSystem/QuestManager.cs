using System.Collections.Generic;
using UnityEngine;
using System.Linq;

public class QuestManager : MonoBehaviour
{
    public static QuestManager Instance { get; private set; }
    
    [Header("Quest Data")]
    public List<QuestData> allQuests;

    [Tooltip("Guards at the Level2 hill camp. Only these enemies count towards the chief's request.")]
    [SerializeField] private EnemyHealthController[] campGuards;
    internal const string CampQuest = "M02";
    internal int GuardCount => campGuards?.Length ?? 0;
    internal int GuardsDefeated { get; private set; }
    internal bool CampCleared => GuardCount > 0 && GuardsDefeated == GuardCount;
    internal EnemyHealthController RemainingGuard
    {
        get
        {
            if (campGuards != null)
                foreach (var guard in campGuards)
                    if (guard != null && !guard.IsDead) return guard;
            return null;
        }
    }
    
    [Header("UI References")]
    public QuestUI questUI;
    
    private Dictionary<string, QuestStatus> questStatuses = new Dictionary<string, QuestStatus>();
    private Dictionary<string, QuestData> questDataMap = new Dictionary<string, QuestData>();
    
    // Raised after a quest is taken or completed, once the quest bar and the map system have been told.
    // Each level has its own QuestManager, so listeners subscribe to the current instance.
    public event System.Action<string, QuestStatus> StatusChanged;

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
        }
        else
        {
            Instance = this;
            InitializeQuestSystem();
            // The hill is accessible before speaking to the chief. Count defeats from scene start.
            if (campGuards != null)
                foreach (var guard in campGuards)
                    if (guard != null) guard.Died += OnGuardDefeated;
        }
    }

    private void OnDestroy()
    {
        if (campGuards != null)
            foreach (var guard in campGuards)
                if (guard != null) guard.Died -= OnGuardDefeated;
        if (Instance == this) Instance = null;
    }

    private void OnGuardDefeated()
    {
        GuardsDefeated++;
        if (GetQuestStatus(CampQuest) == QuestStatus.InProgress)
            questUI?.UpdateQuestProgress(CampQuest);
    }
    
    void InitializeQuestSystem()
    {
        // 初始化任务数据映射
        foreach (var quest in allQuests)
        {
            if (quest == null || string.IsNullOrEmpty(quest.questID))
            {
                Debug.LogWarning("Ignoring an empty quest registration.", this);
                continue;
            }
            if (questDataMap.ContainsKey(quest.questID))
            {
                Debug.LogWarning($"Ignoring duplicate quest registration: {quest.questID}", this);
                continue;
            }
            questDataMap.Add(quest.questID, quest);
            questStatuses.Add(quest.questID, QuestStatus.NotStarted);
        }
    }
    
    public QuestData GetQuestData(string questID)
    {
        return !string.IsNullOrEmpty(questID) && questDataMap.TryGetValue(questID, out var quest)
            ? quest : null;
    }

    internal string GetChiefProgress(out bool ready)
    {
        var game = GameManager.Instance;
        bool fist = game != null && GetQuestStatus("S11") == QuestStatus.Completed && game.HasLearned(TrainingSkill.Fist);
        bool sword = game != null && GetQuestStatus("S12") == QuestStatus.Completed && game.HasLearned(TrainingSkill.Sword);
        ready = fist && sword;
        if (ready) return "Both masters have taught you. Tell me how your training went.";
        if (fist) return "You have learned from Herran. Seek out Master Kaelen to finish your sword training.";
        if (sword) return "You have learned from Kaelen. Seek out Master Herran to finish your fist training.";
        return "Seek out Master Herran and Master Kaelen and complete their training.";
    }

    // 开始任务
    public bool StartQuest(string questID)
    {
        QuestData quest = GetQuestData(questID);
        if (quest == null)
        {
            Debug.LogWarning($"Quest {questID} not found!");
            return false;
        }
        
        QuestStatus status = questStatuses[questID];
        if (status == QuestStatus.InProgress) return true;
        if (status == QuestStatus.Completed) return false;
        
        // 检查前置条件
        if (!CheckPrerequisites(quest))
        {
            Debug.LogWarning($"Prerequisites not met for quest {questID}");
            return false;
        }
        
        questStatuses[questID] = QuestStatus.InProgress;
        
        // 通知UI更新
        if (questUI != null)
        {
            questUI.UpdateQuestList();
        }
        
        // 通知地图系统
        if (quest.showOnMap)
        {
            MapSystem.Instance?.AddQuestMarker(quest);
        }
        
        StatusChanged?.Invoke(questID, QuestStatus.InProgress);
        Debug.Log($"Quest {questID} started!");
        return true;
    }
    
    // 更新任务目标进度
    public void UpdateQuestObjective(string questID, string objectiveID, int progress)
    {
        if (!questDataMap.ContainsKey(questID) || questStatuses[questID] != QuestStatus.InProgress)
            return;
            
        QuestData quest = questDataMap[questID];
        var objective = quest.objectives.Find(o => o.objectiveID == objectiveID);
        
        if (objective != null)
        {
            objective.currentAmount = Mathf.Min(objective.currentAmount + progress, objective.requiredAmount);
            objective.isCompleted = objective.currentAmount >= objective.requiredAmount;
            
            // 检查任务是否完成
            if (quest.objectives.All(o => o.isCompleted))
            {
                CompleteQuest(questID);
            }
            else
            {
                // 更新UI
                questUI?.UpdateQuestProgress(questID);
            }
        }
    }
    
    // 完成任务
    public void CompleteQuest(string questID)
    {
        if (!questDataMap.ContainsKey(questID) || questStatuses[questID] == QuestStatus.Completed)
            return;
            
        questStatuses[questID] = QuestStatus.Completed;
        
        QuestData quest = questDataMap[questID];
        
        // 给予奖励
        GiveQuestRewards(quest);
        
        // 更新地图标记
        if (quest.showOnMap)
        {
            MapSystem.Instance?.UpdateQuestMarker(quest, QuestStatus.Completed);
        }
        
        // 更新UI
        questUI?.UpdateQuestList();
        
        StatusChanged?.Invoke(questID, QuestStatus.Completed);
        Debug.Log($"Quest {questID} completed!");
    }
    
    // 检查前置条件
    private bool CheckPrerequisites(QuestData quest)
    {
        foreach (var prereq in quest.prerequisiteQuests)
        {
            if (GetQuestStatus(prereq.questID) != QuestStatus.Completed)
            {
                return false;
            }
        }
        return true;
    }
    
    // 给予任务奖励
    private void GiveQuestRewards(QuestData quest)
    {
        // 这里可以集成您的物品系统
        Debug.Log($"Giving rewards for quest {quest.questID}: {quest.experienceReward} XP, {quest.goldReward} Gold");
    }
    
    // 获取任务状态
    public QuestStatus GetQuestStatus(string questID)
    {
        return questStatuses.ContainsKey(questID) ? questStatuses[questID] : QuestStatus.NotStarted;
    }
    
    // 获取可用的任务
    public List<QuestData> GetAvailableQuests()
    {
        return questDataMap.Values.Where(q =>
            GetQuestStatus(q.questID) == QuestStatus.NotStarted && 
            CheckPrerequisites(q)
        ).ToList();
    }
    
    // 获取进行中的任务
    public List<QuestData> GetActiveQuests()
    {
        return questDataMap.Values.Where(q => GetQuestStatus(q.questID) == QuestStatus.InProgress).ToList();
    }
    
    // 获取已完成的任务
    public List<QuestData> GetCompletedQuests()
    {
        return questDataMap.Values.Where(q => GetQuestStatus(q.questID) == QuestStatus.Completed).ToList();
    }
}
