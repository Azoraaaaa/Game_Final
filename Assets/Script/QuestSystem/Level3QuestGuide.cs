using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// Both the quest bar and the map read the same live world and bag state.
public sealed class Level3QuestGuide : MonoBehaviour
{
    public enum Phase { MeetMermaid, GatherGems, FightBoss, Complete }

    [Serializable]
    public sealed class GemGoal
    {
        [SerializeField] internal InteractionZone pedestal;
        [SerializeField] internal AreaZone socket;
        [SerializeField] internal Sprite icon;
        internal EnemyHealthController guard;

        public string Name => pedestal.RequiredItemName;
        public bool Held { get; private set; }
        public bool Placed { get; private set; }
        public string Action { get; private set; }
        internal Transform Target { get; private set; }
        internal string MapLabel { get; private set; }
        private string place, collect, defeat, find, altarLabel, guardLabel;

        internal void Prepare()
        {
            string colorName = Name.Replace(" Gem", "");
            place = "Place " + Name;
            collect = "Collect " + Name;
            defeat = "Defeat the " + Name + " guard";
            find = "Find " + Name;
            altarLabel = colorName + " altar";
            guardLabel = colorName + " guard";
        }

        internal void Resolve(InventoryController bag, Item pickup)
        {
            Held = bag != null && bag.GetItemCount(Name) > 0;
            Placed = socket.HasGem || (pedestal.hiddenObject != null && pedestal.hiddenObject.activeSelf);
            Target = null;
            if (Placed) Action = "Placed";
            else if (Held)
            {
                Target = pedestal.transform;
                Action = place;
                MapLabel = altarLabel;
            }
            else if (pickup != null)
            {
                Target = pickup.transform;
                Action = collect;
                MapLabel = Name;
            }
            else if (guard != null && guard.isActiveAndEnabled && !guard.IsDead)
            {
                Target = guard.transform;
                Action = defeat;
                MapLabel = guardLabel;
            }
            else Action = find;
        }
    }

    [SerializeField] private Transform mermaid;
    [SerializeField] private Transform westSlope;
    [SerializeField] private BarrierTrigger1 lowRock;
    [SerializeField] private BossController boss;
    [SerializeField] private Story5 fifthPage;
    [SerializeField] private GemGoal[] gems;

    private static Level3QuestGuide current;
    private AreaManager altar;
    private Item[] pickups;
    private int lastFrame = -1;
    public Phase Stage { get; private set; }
    public IReadOnlyList<GemGoal> Gems => gems;
    public string NextAction { get; private set; }
    public bool PageCollected { get; private set; }
    internal Transform MainTarget { get; private set; }
    internal string MainLabel { get; private set; }
    internal Transform OptionalPage => !PageCollected && fifthPage != null && fifthPage.isActiveAndEnabled
        ? fifthPage.transform : null;

    public static Level3QuestGuide ForScene(Scene scene) =>
        current != null && current.gameObject.scene == scene ? current : null;

    private void Awake()
    {
        altar = GetComponent<AreaManager>();
        pickups = new Item[gems.Length];
        foreach (var gem in gems) gem.Prepare();
        // Enemies carry the actual pickup prefabs. Follow the guards until their drops register for E.
        foreach (var enemy in FindObjectsByType<EnemyHealthController>(FindObjectsInactive.Exclude))
        {
            if (enemy.gameObject.scene != gameObject.scene || enemy.dropItemPrefabs == null) continue;
            foreach (var loot in enemy.dropItemPrefabs)
                if (loot != null && loot.TryGetComponent<Item>(out var item))
                    foreach (var gem in gems)
                        if (gem.Name == item.itemName) gem.guard = enemy;
        }
    }

    private void OnEnable() { current = this; lastFrame = -1; }
    private void OnDisable() { if (current == this) current = null; }

    public void Refresh()
    {
        if (lastFrame == Time.frameCount) return;
        lastFrame = Time.frameCount;
        var player = PlayerController.instance;
        Vector3 from = player != null ? player.transform.position : transform.position;
        Array.Clear(pickups, 0, pickups.Length);
        foreach (var candidate in WorldInteraction.RegisteredTargets)
        {
            if (!(candidate is Item item) || item == null || !item.isActiveAndEnabled ||
                item.quantity <= 0 || item.gameObject.scene != gameObject.scene) continue;
            for (int i = 0; i < gems.Length; i++)
                if (gems[i].Name == item.itemName && (pickups[i] == null ||
                    (item.transform.position - from).sqrMagnitude < (pickups[i].transform.position - from).sqrMagnitude))
                    pickups[i] = item;
        }

        var bag = InventoryController.instance;
        for (int i = 0; i < gems.Length; i++) gems[i].Resolve(bag, pickups[i]);
        PageCollected = StoryManager.instance != null && StoryManager.instance.IsCollected(5);
        var quests = QuestManager.Instance;
        var status = quests != null ? quests.GetQuestStatus("M03") : QuestStatus.NotStarted;
        MainTarget = null;
        if ((boss != null && boss.IsDead) || status == QuestStatus.Completed)
        {
            Stage = Phase.Complete;
            NextAction = "The guardian is defeated";
        }
        else if (altar.IsUnlocked)
        {
            Stage = Phase.FightBoss;
            MainTarget = boss != null ? boss.transform : null;
            MainLabel = "Guardian";
            NextAction = from.y > 20f ? "Drop to the ruins below the altars" : "Defeat the guardian";
        }
        else if (status != QuestStatus.InProgress)
        {
            Stage = Phase.MeetMermaid;
            MainTarget = mermaid;
            MainLabel = "Mermaid";
            NextAction = "Speak to the mermaid";
        }
        else
        {
            Stage = Phase.GatherGems;
            NextAction = ChooseGemAction(from);
        }
    }

    private string ChooseGemAction(Vector3 from)
    {
        if (lowRock != null && lowRock.PlayerInside) return "Roll under the rock  [Left Ctrl]";
        if (ChaseTrigger.instance != null && ChaseTrigger.instance.isTriggered && from.y < 12f)
        {
            if (from.z > 89f && from.x > -13f && from.x < 69f)
                return "Run west. Jump over rocks  [Space]";
            if (from.z > 48f && from.x < -13f && from.x > -39f)
                return "Follow the tunnel south";
        }

        GemGoal missing = null, held = null;
        float toSource = float.PositiveInfinity, toAltar = float.PositiveInfinity;
        foreach (var gem in gems)
        {
            if (gem.Placed) continue;
            float distance = gem.Target != null ? (gem.Target.position - from).sqrMagnitude : float.PositiveInfinity;
            if (!gem.Held && (missing == null || distance < toSource))
            {
                missing = gem;
                toSource = distance;
            }
            if (gem.Held && distance < toAltar)
            {
                held = gem;
                toAltar = distance;
            }
        }

        // Upper altars sit directly over the ruins. Do not send players up and down for every gem.
        if (missing != null && toAltar > 8f * 8f)
        {
            if (from.x > 105f && from.z < -20f && missing.Name == "Green Gem")
                return "Go north, then west to the green guard";
            return missing.Action;
        }
        if (held == null) return "Awaken the guardian";
        if (from.y < 28f)
        {
            MainTarget = westSlope;
            MainLabel = "West slope";
            return "Climb the west slope to the altars";
        }
        if (from.x < -65f) return "Cross the bridge from the hill";
        return held.Action;
    }
}
