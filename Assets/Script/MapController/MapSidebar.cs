using System.Collections.Generic;
using Game.Maps;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static MapUI;

// The sidebar is also a way to select tightly grouped and off-floor objectives.
internal sealed class MapSidebar
{
    internal const float Width = 330;
    private const float Half = Width * .5f;
    private readonly MapNavigation model;
    private readonly WorldMapView owner;
    private readonly RectTransform panel;
    private readonly MapUI ui;
    private readonly TextMeshProUGUI stations, pages, title, note, detail;
    private readonly Button action, autoTrack;
    private readonly TextMeshProUGUI actionName, pageHintText;
    private readonly Image pageHint;
    private readonly List<Row> rows = new();
    private MapLocation station;
    private readonly GameObject empty;

    private sealed class Row
    {
        public MapGoal Goal;
        public Image Back, Edge;
        public MapBadge Badge;
        public TextMeshProUGUI Name, Distance;
        public RawImage Direction;
    }

    internal MapSidebar(MapNavigation navigation, WorldMapView owner, MapUI ui, RectTransform parent)
    {
        model = navigation;
        this.owner = owner;
        this.ui = ui;
        panel = Panel(parent, "Field notes", Left, Half, 0, Width, 0, ColorOf(0x0c1d26)).rectTransform;
        panel.anchorMin = Vector2.zero;
        panel.anchorMax = NW;
        ui.Symbol(panel, MapSymbol.Compass, Center, 0, -12, 182, new Color(1, 1, 1, .024f));
        var seam = Panel(panel, "Binding", Right, -1, 0, 2, 0, Rule).rectTransform;
        seam.anchorMin = SE;
        seam.anchorMax = Vector2.one;

        ui.Symbol(panel, MapSymbol.Rosette, NW, 37, -39, 25, Gold);
        var chapter = Text(panel, "CHAPTER  " + model.Atlas.chapter, NW, 132, -39, 150, 25, 15, Gold,
            TextAlignmentOptions.Left, true);
        chapter.characterSpacing = 5;
        Panel(panel, "Rule", NW, 248, -39, 108, 1, Rule);
        ui.Serif(panel, model.Atlas.region, NW, Half, -81, Width - 48, 35, Paper, TextAnchor.MiddleLeft);

        ui.Symbol(panel, MapSymbol.Gate, NW, 38, -125, 24);
        stations = Text(panel, "", NW, 113, -125, 117, 26, 15, Muted, TextAlignmentOptions.Left);
        ui.Symbol(panel, MapSymbol.Page, NW, 194, -125, 23);
        pages = Text(panel, "", NW, 257, -125, 93, 26, 15, Muted, TextAlignmentOptions.Left);
        Panel(panel, "Rule", Top, 0, -151, Width - 54, 1, Rule);
        Heading("OBJECTIVES", -180);
        pageHint = Panel(panel, "Page hints", NW, 242, -180, 122, 27, Ink);
        Button(pageHint, owner.TogglePageHints);
        ui.Symbol(pageHint.transform, MapSymbol.Page, Center, -47, 0, 18);
        pageHintText = Text(pageHint.transform, "", Center, 10, 0, 96, 22, 14, Paper, bold: true);
        empty = Text(panel, "No active objectives", NW, Half, -225, Width - 56, 26, 16, Muted,
            TextAlignmentOptions.Left).gameObject;

        const float divider = 212;
        Panel(panel, "Rule", Bottom, 0, divider, Width - 54, 1, Rule);
        title = Text(panel, "", Bottom, 0, 190, Width - 54, 24, 14, Gold, TextAlignmentOptions.Left, true);
        title.characterSpacing = 3;
        autoTrack = Button(Panel(panel, "Automatic tracking", Bottom, 84, 191, 108, 26, ColorOf(0x1b3941)), owner.AutoTrack);
        Text(autoTrack.transform, "Auto-track", Center, 0, 0, 106, 25, 14, Mint, bold: true);
        note = Text(panel, "", Bottom, 0, 145, Width - 54, 58, 16, Paper, TextAlignmentOptions.TopLeft);
        note.textWrappingMode = TextWrappingModes.Normal;
        detail = Text(panel, "", Bottom, 0, 120, Width - 54, 23, 14, Muted, TextAlignmentOptions.Left);
        action = Button(Panel(panel, "Action", Bottom, 0, 129, Width - 54, 34, ColorOf(0x2c5b58)), OnAction);
        actionName = Text(action.transform, "", Center, 0, 0, 244, 25, 16, Paper, bold: true);
        Panel(panel, "Rule", Bottom, 0, 95, Width - 54, 1, Rule);
        Legend(MapSymbol.Player, "You", 37, 64);
        Legend(MapSymbol.Pin, "My pin", 184, 64);
        Legend(MapSymbol.Gate, "Fast travel", 37, 29);
        Legend(MapSymbol.Locked, "Inactive", 184, 29);
    }

    private void Legend(MapSymbol symbol, string text, float x, float y)
    {
        ui.Symbol(panel, symbol, Vector2.zero, x, y, 23);
        Text(panel, text, Vector2.zero, x + 76, y, 114, 23, 15, Muted, TextAlignmentOptions.Left);
    }

    private void Heading(string value, float y)
    {
        Text(panel, value, NW, Half, y, Width - 54, 23, 14, Gold, TextAlignmentOptions.Left, true)
            .characterSpacing = 3;
    }

    private Row AddRow()
    {
        var row = new Row();
        var back = row.Back = Panel(panel, "Objective", Top, 0, -217 - 36 * rows.Count, Width - 36, 34, Ink);
        Button(back, () => owner.Select(row.Goal));
        row.Edge = Panel(back.transform, "Tracking", Left, 1.5f, 0, 3, 32, Gold);
        row.Badge = new MapBadge(ui, back.transform, 25);
        row.Badge.Rect.anchoredPosition = new Vector2(-125, 0);
        row.Name = Text(back.transform, "", Center, -24, 0, 162, 25, 16, Paper, TextAlignmentOptions.Left);
        row.Name.enableAutoSizing = true;
        row.Name.fontSizeMin = 13;
        row.Name.fontSizeMax = 16;
        row.Direction = ui.Symbol(back.transform, MapSymbol.Higher, Center, 66, 0, 16);
        row.Distance = Text(back.transform, "", Right, -44, 0, 63, 24, 15, Muted, TextAlignmentOptions.Right);
        rows.Add(row);
        return row;
    }

    internal void Draw(Vector3 from, MapLocation selected)
    {
        int found = 0, read = 0;
        foreach (var location in model.Stations) if (location.Discovered) ++found;
        if (StoryManager.instance != null)
            for (int page = 1; page <= 5; page++) if (StoryManager.instance.IsCollected(page)) ++read;
        stations.SetText("Travel  {0} / {1}", (float)found, model.Stations.Length);
        pages.SetText("Pages  {0} / 5", read);
        pageHint.gameObject.SetActive(model.RemainingPages > 0);
        pageHint.color = model.RevealPages ? ColorOf(0x523c5d) : ColorOf(0x21343c);
        pageHintText.text = model.RevealPages ? "Nearby only" : "Show pages";
        station = selected;
        empty.SetActive(model.Goals.Count == 0);
        for (int i = 0; i < model.Goals.Count; i++)
        {
            var row = i < rows.Count ? rows[i] : AddRow();
            var goal = row.Goal = model.Goals[i];
            row.Back.gameObject.SetActive(true);
            bool tracked = goal.Key == model.Tracked.Key;
            row.Back.color = tracked ? ColorOf(0x423d2c) : ColorOf(0x142a33);
            row.Edge.enabled = tracked;
            row.Badge.Set(goal.Symbol, goal.Art);
            row.Name.text = goal.Caption;
            row.Name.color = tracked ? Gold : Paper;
            row.Distance.color = tracked ? Gold : Muted;
            bool high = model.Atlas.Upstairs(goal.Position.y);
            row.Direction.enabled = high != model.Atlas.Upstairs(from.y);
            if (row.Direction.enabled) SetSymbol(row.Direction, high ? MapSymbol.Higher : MapSymbol.Lower);
            if (tracked && model.Trail.Active) row.Distance.SetText("~{0} m", model.TrailMetres);
            else row.Distance.SetText("{0} m", goal.DistanceFrom(from));
        }
        for (int i = model.Goals.Count; i < rows.Count; i++) rows[i].Back.gameObject.SetActive(false);
        Describe(from);
    }

    private void Describe(Vector3 from)
    {
        var goal = model.Tracked;
        action.gameObject.SetActive(false);
        autoTrack.gameObject.SetActive(station == null && goal.Valid && !goal.IsPin && model.Manual);
        detail.text = "";
        if (station != null)
        {
            title.text = station.Discovered ? "FAST TRAVEL" : "INACTIVE TRAVEL POINT";
            note.text = station.Caption;
            string restricted = station.TravelRestriction;
            if (restricted == null) Action("Travel here");
            else note.text += "\n" + restricted;
            return;
        }
        if (!goal.Valid)
        {
            title.text = "EXPLORATION";
            note.text = "Right-click the map to mark a destination.";
            return;
        }
        if (goal.IsPin)
        {
            title.text = "MY PIN";
            note.text = model.Atlas.FloorName(model.Atlas.Upstairs(goal.Position.y));
            Action("Clear pin");
            return;
        }

        title.text = goal.Symbol == MapSymbol.Page || goal.Rank == 3 ? "OPTIONAL" :
            model.Trail.Active ? "TRAIL GUIDE" : "TRACKING";
        if (goal.Symbol == MapSymbol.Page)
        {
            note.text = "Collect the page and read it in your journal with U.";
            if (model.PageCount > 0)
                detail.SetText("Pages here  {0} / {1}", (float)(model.PageCount - model.RemainingPages), model.PageCount);
        }
        else if (model.Guide != null) DescribeRuins(goal, from);
        else
        {
            var quests = model.Quests;
            var quest = quests != null ? quests.GetQuestData(goal.Key) : null;
            note.text = quest != null ? quest.questTitle : goal.Caption;
            if (quest != null && quests.GetQuestStatus(goal.Key) == QuestStatus.NotStarted)
                note.text = "Speak to " + goal.Caption + ".";
            else if (quests != null && goal.Key == QuestManager.CampQuest &&
                     quests.GetQuestStatus(goal.Key) == QuestStatus.InProgress && quests.GuardCount > 0)
            {
                if (quests.CampCleared)
                    note.text = "Return to Chief at the docks.";
                else
                    note.text = goal.DistanceFrom(from) <= 40
                        ? "Defeat the remaining guards in the summit camp."
                        : "Follow the winding cliff path to the summit camp.";
                detail.SetText("Guards defeated  {0} / {1}", (float)quests.GuardsDefeated, quests.GuardCount);
            }
            else if (quest != null && quests.GetQuestStatus(goal.Key) == QuestStatus.Completed)
                note.text = "Speak to " + goal.Caption + " at the dock.";
            else if (goal.Key == "S23" && goal.Symbol == MapSymbol.Item)
                note.text = "Sail into the channel under the eastern cliffs.";
            else if (goal.Key == "S23") note.text = "Take the key to the island altar.";
            else if (quest != null && goal.Symbol == MapSymbol.Item && goal.Key == "S11")
            {
                note.text = "Search behind Herran's table and near the great ash to the northwest.";
                detail.SetText("Dreamshroom {0}/{1}    Luminseeds {2}/{3}",
                    model.InBag("Dreamshroom"), QuestMapMarkers.Needed(quest, "Dreamshroom"),
                    model.InBag("Luminseeds"), QuestMapMarkers.Needed(quest, "Luminseeds"));
            }
            else if (goal.Symbol == MapSymbol.Item)
            {
                note.text = "Collect " + goal.Caption + ".";
                if (quest != null && goal.Key == "S21")
                    detail.SetText("Wine  {0} / {1}", (float)model.InBag("Wine"), QuestMapMarkers.Needed(quest, "Wine"));
                else if (quest != null && goal.Key == "S22" && quest.objectives != null)
                {
                    int found = 0;
                    foreach (var herb in quest.objectives)
                        if (herb != null && model.InBag(herb.objectiveID) >= herb.requiredAmount) ++found;
                    detail.SetText("Herbs  {0} / {1}", (float)found, quest.objectives.Count);
                }
            }
            else if (quest != null) note.text = "Return to " + goal.Caption + ".";
        }
        // Page and quest detours can share a destination but require different
        // directions. Keep the progress counter even when replacing the hint.
        if ((goal.Symbol == MapSymbol.Page || model.Guide == null) &&
            !string.IsNullOrEmpty(model.Trail.ApproachHint))
            note.text = model.Trail.ApproachHint;
        if (detail.text.Length == 0 && model.Atlas.HasFloors)
            detail.text = model.Atlas.FloorName(model.Atlas.Upstairs(goal.Position.y));
    }

    private void DescribeRuins(MapGoal goal, Vector3 from)
    {
        var guide = model.Guide;
        note.text = guide.NextAction;
        bool fighting = guide.Stage == Level3QuestGuide.Phase.FightBoss;
        if (guide.Stage != Level3QuestGuide.Phase.GatherGems && !fighting) return;
        int held = 0, placed = 0;
        for (int i = 0; i < guide.Gems.Count; ++i)
        {
            var gem = guide.Gems[i];
            if (gem.Held || gem.Placed) held++;
            if (gem.Placed) placed++;
            if (gem.Name == goal.Key && (model.Manual || string.IsNullOrEmpty(guide.NextAction)))
                note.text = gem.Action;
        }
        // The last placement changes the target immediately. Keep its 4/4
        // confirmation, and stop suggesting a drop once we land in the arena.
        if ((!fighting || model.Atlas.Upstairs(from.y)) && !string.IsNullOrEmpty(model.Trail.ApproachHint))
            note.text = model.Trail.ApproachHint;
        detail.SetText("Gems  {0} / {2}      Placed  {1} / {2}", held, placed, guide.Gems.Count);
    }

    private void Action(string caption)
    {
        actionName.text = caption;
        action.gameObject.SetActive(true);
    }

    private void OnAction()
    {
        if (station != null) station.Travel();
        else owner.ClearPin();
    }
}
