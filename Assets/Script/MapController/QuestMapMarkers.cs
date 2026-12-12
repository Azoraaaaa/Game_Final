using System;
using System.Collections.Generic;
using UnityEngine;

// Designer-authored quest rules. Resolve into the shared navigation model even while
// the atlas Canvas is closed. This component does not own visuals or UI subscriptions.
public sealed class QuestMapMarkers : MonoBehaviour
{
    [Serializable]
    internal sealed class Row
    {
        [Tooltip("The quest this row follows. Its giver is the NPC named in Giver, or else the NPC whose Timeline Condition offers it (Offered Quest).")]
        public QuestData quest;
        [Tooltip("Optional speaker name of the giver, as on the NPC's Timeline Trigger, such as Chief. " +
            "Leave empty to find the giver by Offered Quest.")]
        public string giver;
        [Tooltip("Optional. While this quest is in progress, the giver is marked before the row's quest is taken. " +
            "Once this quest is complete, the row marks nothing until its own quest is complete.")]
        public QuestData offeredDuring;
        [Tooltip("Optional. Once this quest has been taken, in progress or complete, the giver is marked before the row's quest is taken.")]
        public QuestData offeredAfter;
        [Tooltip("Optional. The giver is marked once all of these quests are complete, whether or not the row's quest has been taken, and not before. " +
            "Once the row's quest is taken, its items in Fetch Item and Also Fetch come first.")]
        public QuestData[] waitFor;
        [Tooltip("Optional bag key, such as Sword. While the quest is in progress and the bag holds fewer than the quest asks for " +
            "(the Required Amounts of its objectives with this ID added up, or one if none has it), " +
            "the nearest one lying in the level is marked instead of the giver.")]
        public string fetchItem;
        [Tooltip("Optional. More bag keys the same quest asks for, each counted like Fetch Item. The nearest one still lacking is marked.")]
        public string[] alsoFetch;
        [Tooltip("Optional speaker name, such as Altar. Once the bag holds everything the quest asks for, this speaker is marked instead of the giver.")]
        public string deliverTo;
        [Tooltip("Optional speaker name, as on the NPC's Timeline Trigger, such as Marro. Marked once the quest is complete.")]
        public string thenGoTo;
        [Tooltip("Show this giver before the quest starts (the Chief on arrival).")]
        public bool onArrival;
        [Tooltip("Show alongside the main route. Never displace a required objective automatically.")]
        public bool optional;
    }

    [SerializeField] private Row[] rows;
    [SerializeField] private Level3QuestGuide level3;

    private TimelineCondition[] offers;
    private TimelineTrigger[] speakers;
    private QuestManager quests;
    private InventoryController bag;
    private WorldInteraction interaction;
    private Item focusedItem;

    internal Level3QuestGuide Guide => level3;

    internal void Resolve(List<MapGoal> results, QuestManager manager, InventoryController inventory, Vector3 from)
    {
        quests = manager;
        bag = inventory;
        if (level3 != null)
        {
            level3.Refresh();
            if (level3.MainTarget != null)
                results.Add(new MapGoal("M03", level3.MainLabel, level3.MainTarget, MapSymbol.Quest));
            if (level3.Stage == Level3QuestGuide.Phase.GatherGems)
            {
                var gems = level3.Gems;
                for (int i = 0; i < gems.Count; i++)
                {
                    var gem = gems[i];
                    if (gem.Target != null)
                        results.Add(new MapGoal(gem.Name, gem.MapLabel, gem.Target, MapSymbol.Gem,
                            level3.NextAction == gem.Action ? 0 : gem.Held ? 2 : 1, gem.icon));
                }
            }
            if (level3.Stage != Level3QuestGuide.Phase.Complete && level3.OptionalPage != null)
                results.Add(new MapGoal("Story5", "Page 5", level3.OptionalPage, MapSymbol.Page, 4));
            return;
        }

        if (manager == null || rows == null) return;
        // Scene-authored speakers do not respawn. Inventory pickups, on the other hand,
        // are dynamic and are looked up in WorldInteraction's live registry.
        offers ??= FindObjectsByType<TimelineCondition>(FindObjectsInactive.Include);
        speakers ??= FindObjectsByType<TimelineTrigger>(FindObjectsInactive.Include);
        // Match the actual E prompt if two different plants are within reach.
        // Keep that choice while the menu itself suppresses world prompts.
        if (!UIController.MenuOpen)
        {
            if (interaction == null && UIManager.instance != null)
                UIManager.instance.TryGetComponent(out interaction);
            focusedItem = interaction != null ? interaction.CurrentTarget as Item : null;
        }
        foreach (var row in rows)
        {
            if (row == null || !TryResolve(row, from, out var target, out var symbol, out var name)) continue;
            bool duplicate = false;
            foreach (var shown in results) if (shown.Target == target) { duplicate = true; break; }
            if (duplicate) continue;
            int rank = row.optional ? 3 : quests.GetQuestStatus(row.quest.questID) == QuestStatus.InProgress ? 0 : 1;
            results.Add(new MapGoal(row.quest.questID, name ?? row.quest.questTitle, target, symbol, rank));
        }
    }

    private bool TryResolve(Row row, Vector3 from, out Transform target, out MapSymbol symbol, out string name)
    {
        target = null;
        symbol = row.optional ? MapSymbol.Side : MapSymbol.Quest;
        name = null;
        if (!HasId(row.quest)) return false;
        var status = quests.GetQuestStatus(row.quest.questID);
        if (status == QuestStatus.Completed)
            return !string.IsNullOrEmpty(row.thenGoTo) && FindSpeaker(row.thenGoTo, out target, out name);
        if (status == QuestStatus.NotStarted && row.onArrival)
            return FindRowGiver(row, out target, out name);
        if (status == QuestStatus.InProgress && row.quest.questID == QuestManager.CampQuest)
        {
            var guard = quests.RemainingGuard;
            if (guard != null)
            {
                target = guard.transform;
                name = "Camp guard";
                symbol = MapSymbol.Guard;
                return true;
            }
        }
        if (HasId(row.offeredDuring) && quests.GetQuestStatus(row.offeredDuring.questID) == QuestStatus.Completed)
            return false;
        if (status == QuestStatus.InProgress && HasErrand(row))
            return TryErrand(row, from, ref symbol, out target, out name);
        if (row.waitFor != null && row.waitFor.Length > 0)
            return AllComplete(row.waitFor) && FindRowGiver(row, out target, out name);
        if (status == QuestStatus.InProgress)
            return FindRowGiver(row, out target, out name);
        if (HasId(row.offeredAfter) && IsTaken(row.offeredAfter))
            return FindRowGiver(row, out target, out name);
        return HasId(row.offeredDuring) && quests.GetQuestStatus(row.offeredDuring.questID) == QuestStatus.InProgress &&
            FindRowGiver(row, out target, out name);
    }

    private static bool HasId(QuestData quest) => quest != null && !string.IsNullOrEmpty(quest.questID);

    private bool IsTaken(QuestData quest)
    {
        var status = quests.GetQuestStatus(quest.questID);
        return status == QuestStatus.InProgress || status == QuestStatus.Completed;
    }

    private static bool HasErrand(Row row) => !string.IsNullOrEmpty(row.fetchItem) ||
        (row.alsoFetch != null && row.alsoFetch.Length > 0);

    // The giver counts what the bag holds, so an item is marked only until the bag holds as many as the quest asks for.
    // Of the items still lacking, the nearest one lying in the level is marked. With nothing lacking, Deliver To is marked,
    // or else the giver. Without a bag, or with nothing lacking that lies in the level, the giver is marked too.
    private bool TryErrand(Row row, Vector3 from, ref MapSymbol symbol, out Transform target, out string name)
    {
        if (bag != null)
        {
            bool lacking = false;
            string nearestKey = null;
            Transform nearest = null;
            float best = float.PositiveInfinity;
            int count = row.alsoFetch?.Length ?? 0;
            for (int i = -1; i < count; ++i)
            {
                string key = i < 0 ? row.fetchItem : row.alsoFetch[i];
                if (string.IsNullOrEmpty(key)) continue;
                if (bag.GetItemCount(key) >= Needed(row.quest, key)) continue;
                lacking = true;
                if (focusedItem != null && focusedItem.itemName == key && focusedItem.quantity > 0 &&
                    focusedItem.isActiveAndEnabled && focusedItem.gameObject.scene == gameObject.scene)
                {
                    nearest = focusedItem.transform;
                    nearestKey = key;
                    break;
                }
                if (!FindItem(key, from, out var item)) continue;
                float distance = (item.position - from).sqrMagnitude;
                if (distance >= best) continue;
                best = distance;
                nearest = item;
                nearestKey = key;
            }
            if (nearest != null)
            {
                target = nearest;
                symbol = MapSymbol.Item;
                name = ItemName(row.quest, nearestKey);
                return true;
            }
            if (!lacking && !string.IsNullOrEmpty(row.deliverTo) && FindSpeaker(row.deliverTo, out target, out name))
                return true;
        }
        return FindRowGiver(row, out target, out name);
    }

    // The row's giver: the speaker named in Giver, or else the NPC whose conversation offers the quest.
    private bool FindRowGiver(Row row, out Transform target, out string name) =>
        !string.IsNullOrEmpty(row.giver) ? FindSpeaker(row.giver, out target, out name) : FindGiver(row.quest, out target, out name);

    // How many of the item the quest asks for: the Required Amounts of its objectives with that ID added up.
    // With no such objective, one in the bag is enough.
    internal static int Needed(QuestData quest, string item)
    {
        int needed = 0;
        if (quest.objectives != null)
            foreach (var objective in quest.objectives)
                if (objective != null && objective.objectiveID == item && objective.requiredAmount > 0)
                    needed += objective.requiredAmount;
        return needed > 0 ? needed : 1;
    }

    // The item's bag name. Where the bag has no name of its own for it (GetDisplayName hands the key back),
    // the name the quest gives it: the description of its first objective with that ID, such as Moonshade Bloom for Herb1.
    private static string ItemName(QuestData quest, string key)
    {
        string name = InventoryController.GetDisplayName(key);
        if (name != key || quest == null || quest.objectives == null) return name;
        foreach (var objective in quest.objectives)
            if (objective != null && objective.objectiveID == key)
            {
                // A trailing parenthesis is a location hint, not the item's name.
                string text = objective.description;
                if (string.IsNullOrWhiteSpace(text) || text.IndexOf(" (", StringComparison.Ordinal) > 0)
                    return name;
                return text;
            }
        return name;
    }

    private bool AllComplete(QuestData[] list)
    {
        foreach (var quest in list)
            if (HasId(quest) && quests.GetQuestStatus(quest.questID) != QuestStatus.Completed) return false;
        return true;
    }

    // The NPC whose conversation offers the quest, marked where the NPC stands.
    private bool FindGiver(QuestData quest, out Transform target, out string name)
    {
        foreach (var offer in offers)
        {
            if (offer == null || !offer.gameObject.activeInHierarchy) continue;
            var offered = offer.OfferedQuest;
            if (offered == null || offered.questID != quest.questID || offer.gameObject.scene != gameObject.scene) continue;
            var npc = offer.GetComponent<TimelineTrigger>();
            target = npc != null ? Where(npc) : offer.transform;
            name = npc != null ? npc.SpeakerName : null;
            return true;
        }
        target = null;
        name = null;
        return false;
    }

    private bool FindSpeaker(string speaker, out Transform target, out string name)
    {
        foreach (var npc in speakers)
        {
            if (npc == null || !npc.gameObject.activeInHierarchy) continue;
            if (npc.SpeakerName != speaker || npc.gameObject.scene != gameObject.scene) continue;
            target = Where(npc);
            name = speaker;
            return true;
        }
        target = null;
        name = null;
        return false;
    }

    // The NPC's body when it is in the level, otherwise the talk zone.
    private static Transform Where(TimelineTrigger npc) =>
        npc.TalkAnchor != null && npc.TalkAnchor.gameObject.activeInHierarchy ? npc.TalkAnchor : npc.transform;

    // Any pickup with the key counts, including one the player dropped. Found by its Item, never by object name.
    private bool FindItem(string key, Vector3 from, out Transform target)
    {
        target = null;
        float nearest = float.PositiveInfinity;
        foreach (var candidate in WorldInteraction.RegisteredTargets)
        {
            if (candidate is not Item item || item == null) continue;
            if (!item.isActiveAndEnabled || item.itemName != key || item.quantity <= 0 ||
                item.gameObject.scene != gameObject.scene) continue;
            float distance = (item.transform.position - from).sqrMagnitude;
            if (distance >= nearest) continue;
            nearest = distance;
            target = item.transform;
        }
        return target != null;
    }
}
