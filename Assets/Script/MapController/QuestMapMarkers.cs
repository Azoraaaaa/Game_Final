using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Marks on the big map where the current quests lead: the masters to visit, the item to fetch, the Chief to report to,
// then the dock. Each row follows one quest. The markers are worked out afresh from quest status and the bag each time
// the map opens, and again whenever either changes while it is open, so they never depend on the order of events.
// They stand where the player arrow would stand at the same place in the level.
[RequireComponent(typeof(RectTransform))]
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
        [Tooltip("Icon for the giver, and for the speaker in Then Go To.")]
        public Sprite icon;
        [Tooltip("Icon while the marker points at the fetch item.")]
        public Sprite itemIcon;
    }

    private sealed class Marker
    {
        public RectTransform root;
        public Image icon;
        public TextMeshProUGUI label;
        public Transform target;
        public string caption;
        public RectTransform captionBox;
    }

    [Tooltip("The player arrow on this map. Markers use its landmark fit, so both agree on where a place is.")]
    [SerializeField] private MapPlayerMarker projection;
    [Tooltip("One row for each quest the map leads the player through.")]
    [SerializeField] private Row[] rows;
    [SerializeField] private Level3QuestGuide level3;
    [SerializeField] private Sprite mainGoalIcon;

    [Header("Look")]
    [Tooltip("Drawn behind every icon. Leave empty for icons alone.")]
    [SerializeField] private Sprite ring;
    [SerializeField] private Color ringColor = Color.white;
    [Tooltip("Width and height of each marker, in map units. The map is 3840 x 2160.")]
    [SerializeField, Min(1f)] private float size = 150f;
    [Tooltip("Icon size as a share of the marker. Keeps the icon inside the ring.")]
    [SerializeField, Range(0.1f, 1f)] private float iconScale = 0.6f;
    [Tooltip("Writes the NPC's speaker name under its marker; for an item, its bag name, or the quest objective's description " +
        "when the bag has no name of its own for it (Herb1 shows as Moonshade Bloom).")]
    [SerializeField] private bool showNames = true;
    [SerializeField] private TMP_FontAsset nameFont;
    [SerializeField, Min(1f)] private float nameSize = 60f;
    [SerializeField] private Color nameColor = new Color(0.25f, 0.13f, 0.06f);

    private readonly List<Marker> markers = new List<Marker>();
    private int shown;
    private QuestManager quests;
    private InventoryController bag;
    private bool dirty;
    private float nextWorldRefresh;

    // Markers listen only while the map is open; opening the map works them out again.
    private void OnEnable()
    {
        dirty = true;
        Refresh();
    }

    private void OnDisable() => Follow(null, null);

    private void LateUpdate()
    {
        Refresh();
        Place();
    }

    private void Refresh()
    {
        var level = QuestManager.Instance;
        Follow(level != null && level.gameObject.scene == gameObject.scene ? level : null, InventoryController.instance);
        if (level3 != null && Time.unscaledTime >= nextWorldRefresh)
        {
            dirty = true;
            nextWorldRefresh = Time.unscaledTime + 0.25f;
        }
        if (!dirty) return;
        dirty = false;
        Resolve();
    }

    // The bag outlives the level, so the map lets go of it when it closes or unloads.
    private void Follow(QuestManager nextQuests, InventoryController nextBag)
    {
        if (quests != nextQuests)
        {
            if (quests != null) quests.StatusChanged -= OnQuestChanged;
            quests = nextQuests;
            if (quests != null) quests.StatusChanged += OnQuestChanged;
            dirty = true;
        }
        if (bag != nextBag)
        {
            if (bag != null) bag.ItemsChanged -= OnBagChanged;
            bag = nextBag;
            if (bag != null) bag.ItemsChanged += OnBagChanged;
            dirty = true;
        }
    }

    // A picked-up item still counts in the level when the bag reports it, so the work waits for LateUpdate.
    private void OnQuestChanged(string questID, QuestStatus status) => dirty = true;
    private void OnBagChanged() => dirty = true;

    private void Resolve()
    {
        shown = 0;
        if (level3 != null)
        {
            level3.Refresh();
            if (level3.MainTarget != null)
                Show(level3.MainTarget, mainGoalIcon, level3.MainLabel);
            if (level3.Stage == Level3QuestGuide.Phase.GatherGems)
                foreach (var gem in level3.Gems)
                    if (gem.Target != null) Show(gem.Target, gem.icon, gem.MapLabel);
            if (level3.Stage != Level3QuestGuide.Phase.Complete && level3.OptionalPage != null)
                Show(level3.OptionalPage, StoryManager.instance != null ? StoryManager.instance.PageIcon(5) : mainGoalIcon,
                    "Page 5 (optional)");
        }
        else if (quests != null && rows != null)
        {
            var player = PlayerController.instance;
            Vector3 from = player != null ? player.transform.position : Vector3.zero;
            foreach (var row in rows)
                if (row != null && TryResolve(row, from, out var target, out var icon, out var name))
                    Show(target, icon, name);
        }
        for (int i = shown; i < markers.Count; i++)
        {
            markers[i].target = null;
            markers[i].root.gameObject.SetActive(false);
        }
    }

    private bool TryResolve(Row row, Vector3 from, out Transform target, out Sprite icon, out string name)
    {
        target = null;
        icon = row.icon;
        name = null;
        if (!HasId(row.quest)) return false;
        var status = quests.GetQuestStatus(row.quest.questID);
        if (status == QuestStatus.Completed)
            return !string.IsNullOrEmpty(row.thenGoTo) && FindSpeaker(row.thenGoTo, out target, out name);
        if (status == QuestStatus.InProgress && row.quest.questID == QuestManager.CampQuest)
        {
            var guard = quests.RemainingGuard;
            if (guard != null)
            {
                target = guard.transform;
                name = "Hilltop camp";
                return true;
            }
        }
        // An errand for a quest that is already over leads nowhere.
        if (HasId(row.offeredDuring) && quests.GetQuestStatus(row.offeredDuring.questID) == QuestStatus.Completed)
            return false;
        // A taken quest with things to fetch leads to them first, then to whoever they are for.
        if (status == QuestStatus.InProgress && HasErrand(row))
            return TryErrand(row, from, ref icon, out target, out name);
        if (row.waitFor != null && row.waitFor.Length > 0)
            return AllComplete(row.waitFor) && FindRowGiver(row, out target, out name);
        if (status == QuestStatus.InProgress)
            return FindRowGiver(row, out target, out name);
        // Not taken yet: lead the player to the giver once the quest that opens this one has been taken,
        if (HasId(row.offeredAfter) && IsTaken(row.offeredAfter))
            return FindRowGiver(row, out target, out name);
        // or while the quest that sends them there is under way.
        return HasId(row.offeredDuring) && quests.GetQuestStatus(row.offeredDuring.questID) == QuestStatus.InProgress &&
            FindRowGiver(row, out target, out name);
    }

    private static bool HasId(QuestData quest) => quest != null && !string.IsNullOrEmpty(quest.questID);

    private bool IsTaken(QuestData quest)
    {
        var status = quests.GetQuestStatus(quest.questID);
        return status == QuestStatus.InProgress || status == QuestStatus.Completed;
    }

    private static bool HasErrand(Row row)
    {
        foreach (string key in Errand(row)) return true;
        return false;
    }

    // The bag keys in Fetch Item and Also Fetch.
    private static IEnumerable<string> Errand(Row row)
    {
        if (!string.IsNullOrEmpty(row.fetchItem)) yield return row.fetchItem;
        if (row.alsoFetch == null) yield break;
        foreach (string key in row.alsoFetch)
            if (!string.IsNullOrEmpty(key)) yield return key;
    }

    // The giver counts what the bag holds, so an item is marked only until the bag holds as many as the quest asks for.
    // Of the items still lacking, the nearest one lying in the level is marked. With nothing lacking, Deliver To is marked,
    // or else the giver. Without a bag, or with nothing lacking that lies in the level, the giver is marked too.
    private bool TryErrand(Row row, Vector3 from, ref Sprite icon, out Transform target, out string name)
    {
        if (bag != null)
        {
            bool lacking = false;
            string nearestKey = null;
            Transform nearest = null;
            float best = float.PositiveInfinity;
            foreach (string key in Errand(row))
            {
                if (bag.GetItemCount(key) >= Needed(row.quest, key)) continue;
                lacking = true;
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
                if (row.itemIcon != null) icon = row.itemIcon;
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
    private static int Needed(QuestData quest, string item)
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
                return string.IsNullOrWhiteSpace(objective.description) ? name : objective.description;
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
        foreach (var offer in FindObjectsByType<TimelineCondition>(FindObjectsInactive.Exclude))
        {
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
        foreach (var npc in FindObjectsByType<TimelineTrigger>(FindObjectsInactive.Exclude))
        {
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
        foreach (var item in FindObjectsByType<Item>(FindObjectsInactive.Exclude))
        {
            if (!item.isActiveAndEnabled || item.itemName != key || item.quantity <= 0 ||
                item.gameObject.scene != gameObject.scene) continue;
            float distance = (item.transform.position - from).sqrMagnitude;
            if (distance >= nearest) continue;
            nearest = distance;
            target = item.transform;
        }
        return target != null;
    }

    private void Show(Transform target, Sprite icon, string name)
    {
        for (int i = 0; i < shown; i++)
            if (markers[i].target == target) return;
        if (shown == markers.Count) markers.Add(Create());
        var marker = markers[shown++];
        marker.target = target;
        marker.icon.sprite = icon;
        marker.icon.enabled = icon != null;
        if (marker.label != null && marker.caption != name)
        {
            marker.caption = name;
            marker.label.text = name ?? "";
            if (marker.captionBox != null)
                marker.captionBox.sizeDelta = new Vector2(marker.label.preferredWidth + nameSize * .85f, nameSize * 1.5f);
        }
    }

    // Every frame while open, so a marker keeps to its target. One whose target has gone is worked out again.
    private void Place()
    {
        var player = PlayerController.instance;
        bool sameLevel = projection != null && player != null && player.gameObject.scene == gameObject.scene;
        var space = projection != null ? projection.transform.parent : null;
        Vector2 arrow = default;
        bool avoidArrow = level3 != null && sameLevel && projection.TryProject(player.transform.position, out arrow);
        for (int i = 0; i < shown; i++)
        {
            var marker = markers[i];
            var target = marker.target;
            bool present = target != null && target.gameObject.activeInHierarchy;
            if (!present) dirty = true;
            Vector2 spot = default;
            bool visible = sameLevel && present && space != null && projection.TryProject(target.position, out spot);
            marker.root.gameObject.SetActive(visible);
            if (!visible) continue;
            Vector3 local = transform.InverseTransformPoint(space.TransformPoint(spot));
            if (marker.captionBox != null)
            {
                // The player can stand directly under the objective, where the label normally goes.
                bool nearby = avoidArrow && (arrow - spot).sqrMagnitude < size * size * 2.25f;
                var box = marker.captionBox;
                float side = spot.x > 0f ? -1f : 1f;
                if (nearby && Mathf.Abs(arrow.x - spot.x) > size * .45f)
                    side = arrow.x > spot.x ? -1f : 1f;
                box.anchoredPosition = nearby
                    ? new Vector2(side * (size * .8f + box.sizeDelta.x * .5f), size * .5f + box.sizeDelta.y * .5f)
                    : Vector2.zero;
            }
            marker.root.localPosition = new Vector3(local.x, local.y, 0f);
        }
    }

    private Marker Create()
    {
        var root = new GameObject("Quest marker", typeof(RectTransform)).GetComponent<RectTransform>();
        root.SetParent(transform, false);
        root.anchorMin = root.anchorMax = root.pivot = new Vector2(0.5f, 0.5f);
        root.sizeDelta = new Vector2(size, size);
        if (ring != null) AddImage(root, "Ring", ring, ringColor, size);
        var marker = new Marker { root = root, icon = AddImage(root, "Icon", null, Color.white, ring != null ? size * iconScale : size) };
        if (showNames)
        {
            var label = new GameObject("Name", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            var box = label.rectTransform;
            box.SetParent(root, false);
            box.anchorMin = box.anchorMax = new Vector2(0.5f, 0f);
            box.pivot = new Vector2(0.5f, 1f);
            box.anchoredPosition = Vector2.zero;
            box.sizeDelta = new Vector2(size * 4f, nameSize * 1.4f);
            if (nameFont != null) label.font = nameFont;
            label.fontSize = nameSize;
            label.fontStyle = FontStyles.Bold;
            label.color = nameColor;
            label.alignment = TextAlignmentOptions.Top;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.raycastTarget = false;
            marker.label = label;
            if (level3 != null)
            {
                // Draw behind the lettering, including where the map's mountain hatching is dark.
                var plate = AddImage(root, "Caption", null, new Color32(233, 197, 150, 235), size).rectTransform;
                plate.anchorMin = plate.anchorMax = box.anchorMin;
                plate.pivot = box.pivot;
                box.SetParent(plate, false);
                box.anchorMin = Vector2.zero;
                box.anchorMax = Vector2.one;
                box.offsetMin = box.offsetMax = Vector2.zero;
                label.alignment = TextAlignmentOptions.Center;
                marker.captionBox = plate;
            }
        }
        return marker;
    }

    // Markers never take clicks, so the map's own buttons beneath them still work.
    private static Image AddImage(RectTransform parent, string name, Sprite sprite, Color color, float side)
    {
        var image = new GameObject(name, typeof(RectTransform)).AddComponent<Image>();
        image.rectTransform.SetParent(parent, false);
        image.rectTransform.sizeDelta = new Vector2(side, side);
        image.sprite = sprite;
        image.color = color;
        image.preserveAspect = true;
        image.raycastTarget = false;
        return image;
    }
}
