using System.Collections.Generic;
using Game.Maps;
using TMPro;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.UI;
using static MapUI;

// One reusable slot per visible feature. All symbols and labels retain their UI size
// while the ground underneath is magnified. Only the chart surface receives map clicks.
internal sealed class MapMarkerLayer
{
    private static readonly ProfilerMarker LayoutMarkers = new("Maps.LayoutMarkers");
    internal sealed class Marker
    {
        public MapGoal Goal;
        public MapLocation Place;
        public string Caption;
        public readonly RectTransform Root, Line, Label;
        public readonly TextMeshProUGUI Text;
        public readonly MapBadge Badge;
        public readonly RawImage Level, Highlight;
        public float Radius;
        public bool ShowCaption;
        public Vector2 Center => Root.anchoredPosition;

        public Marker(MapUI ui, Transform parent)
        {
            Root = Node(parent, "Marker", MapUI.Center, 0, 0, 0, 0);
            Line = Panel(parent, "Leader", MapUI.Center, 0, 0, 0, 1.7f, Ink).rectTransform;
            Line.SetAsFirstSibling();
            Line.pivot = Left;
            Highlight = ui.Symbol(Root, MapSymbol.Focus, MapUI.Center, 0, 0, MapLayout.FocusDiameter);
            Badge = new MapBadge(ui, Root, 32);
            Level = ui.Symbol(Root, MapSymbol.Higher, MapUI.Center, 15, 11, 18);
            Label = Panel(Root, "Name", MapUI.Center, 0, 0, 110, 25, ColorOf(0x0d2029, .94f)).rectTransform;
            Text = MapUI.Text(Label, "", MapUI.Center, 0, 0, 0, 0, 15, Paper, bold: true);
            Stretch(Text.rectTransform, 4, 0, 4, 0);
        }

        public bool Hits(Vector2 point)
        {
            if ((point - Center).sqrMagnitude < Radius * Radius) return true;
            return Label.gameObject.activeSelf && Label.rect.Contains(point - Center - Label.anchoredPosition);
        }
    }

    private readonly MapUI ui;
    private readonly RectTransform root;
    private readonly List<Marker> slots = new(16);
    private readonly List<Text> regions = new();
    private readonly MapNavigation navigation;
    private readonly MapLayout layout = new();
    private readonly RawImage direction;
    private MapViewport view;
    private bool upper;
    private int used;
    private Marker hovered;

    internal MapMarkerLayer(MapNavigation model, MapUI ui, RectTransform parent)
    {
        navigation = model;
        this.ui = ui;
        root = parent;
        direction = ui.Symbol(parent, MapSymbol.Rim, MapUI.Center, 0, 0, MapLayout.ArrowSize);
        if (model.Atlas.labels == null) return;
        foreach (var label in model.Atlas.labels)
        {
            var name = ui.Serif(parent, label.caption.ToUpperInvariant(), MapUI.Center, 0, 0, 180, 14, Paper);
            var shadow = name.gameObject.AddComponent<Outline>();
            shadow.effectColor = ColorOf(0x112329, .9f);
            shadow.effectDistance = new Vector2(1, -1);
            regions.Add(name);
        }
    }

    internal Marker Hit(Vector2 point)
    {
        for (int i = 0; i < used; ++i)
            if (slots[i].Hits(point)) return slots[i];
        return null;
    }

    internal bool Hover(Vector2? point)
    {
        var next = point.HasValue ? Hit(point.Value) : null;
        if (next == hovered) return false;
        hovered = next;
        return true;
    }

    internal void Draw(MapViewport window, bool high, Transform player, MapLocation selected)
    {
        using var sample = LayoutMarkers.Auto();
        view = window;
        upper = high;
        direction.enabled = false;
        int previous = used;
        used = 0;
        layout.Begin(view.Size);
        layout.ReserveControls();

        var hero = Add(player.position, MapSymbol.Player, 36, "You");
        if (hero != null) hero.Badge.Rect.localRotation = Quaternion.Euler(0, 0, MapViewport.Yaw(player.forward));
        MapGoal active = navigation.Tracked;
        if (active.Valid) Goal(active, true);
        if (selected != null && selected.Anchor != null) Station(selected, true);
        foreach (var goal in navigation.Goals)
            if (goal.Valid && goal.Key != active.Key) Goal(goal, false);
        foreach (var station in navigation.Stations)
        {
            if (station == selected || station.Anchor == null || navigation.Atlas.Upstairs(station.Anchor.position.y) != upper)
                continue;
            Station(station, false);
        }
        foreach (var boat in navigation.Boats)
            if (boat != null && boat.isActiveAndEnabled && !boat.IsOccupied() && !upper)
                Add(boat.transform.position, MapSymbol.Boat, 27, "Boat");

        // Prewarm only the icon slots. Let all new labels receive TMP's first Awake
        // when the map opens, before measuring text or hiding unused captions.
        if (!root.gameObject.activeInHierarchy) return;
        if (hovered != null && slots.IndexOf(hovered) < used) TryLabel(hovered, Gold);
        for (int i = 0; i < used; i++)
        {
            var m = slots[i];
            if (m == hovered) continue;
            if (m.Goal.Valid) TryLabel(m, m.Highlight.enabled ? Gold : Paper);
            else if (m.Place != null && (m.Highlight.enabled || m.Place.Discovered || view.Zoom >= 1.65f))
                TryLabel(m, m.Place.Discovered ? Mint : Muted);
        }
        for (int i = 0; i < used; ++i)
        {
            var m = slots[i];
            if (m.Label.gameObject.activeSelf != m.ShowCaption)
                m.Label.gameObject.SetActive(m.ShowCaption);
        }
        for (int i = used; i < previous; i++)
        {
            slots[i].Root.gameObject.SetActive(false);
            slots[i].Line.gameObject.SetActive(false);
        }
        for (int i = 0; i < regions.Count; ++i)
        {
            var region = regions[i];
            Vector2 position = view.Project(navigation.Atlas.labels[i].position);
            bool show = view.Zoom < 2 && layout.Claim(position, new Vector2(region.preferredWidth + 12, 24));
            region.enabled = show;
            if (show) region.rectTransform.anchoredPosition = position;
        }
    }

    private void Goal(MapGoal goal, bool tracked)
    {
        Vector2 point = view.Project(MapViewport.Ground(goal.Position));
        // Visible destinations near a border use their real anchor and a leader.
        // Only a destination beyond the viewport warrants an outward arrow.
        bool showArrow = tracked && !new Rect(-view.Size * .5f, view.Size).Contains(point);
        var edge = showArrow
            ? layout.InsetIndicator(view.ClampToFrame(point, MapLayout.IndicatorRadius + 2, out _))
            : point;
        var m = Add(goal.Position, goal.Symbol, tracked ? 35 : 29, goal.Caption, tracked, goal.Art,
            showArrow ? edge : (Vector2?)null);
        if (m == null) return;
        m.Goal = goal;
        if (showArrow)
        {
            var bearing = (point - m.Center).normalized;
            direction.enabled = true;
            direction.rectTransform.anchoredPosition = m.Center + bearing * MapLayout.ArrowOffset;
            direction.rectTransform.localRotation = Quaternion.Euler(0, 0, -Mathf.Atan2(bearing.x, bearing.y) * Mathf.Rad2Deg);
            var size = Vector2.one * MapLayout.ArrowSize;
            layout.Reserve(new Rect(direction.rectTransform.anchoredPosition - size * .5f, size));
        }
    }

    private void Station(MapLocation station, bool selected)
    {
        var m = Add(station.Anchor.position, station.Discovered ? MapSymbol.Gate : MapSymbol.Locked,
            selected ? 33 : 26, station.Caption, selected);
        if (m != null) m.Place = station;
    }

    private Marker Add(Vector3 position, MapSymbol symbol, float size, string caption, bool active = false,
        Sprite art = null, Vector2? edge = null)
    {
        Vector2 anchor = edge ?? view.Project(MapViewport.Ground(position));
        bool higher = navigation.Atlas.Upstairs(position.y);
        float footprint = MapLayout.Footprint(size, active, higher != upper);
        Vector2 at = anchor;
        if (symbol == MapSymbol.Player)
        {
            if (!layout.ReservePlayer(at, footprint)) return null;
        }
        else if (!layout.TryIcon(anchor, footprint, out at, active)) return null;
        if (used == slots.Count) slots.Add(new Marker(ui, root));
        var m = slots[used++];
        m.Goal = default;
        m.Place = null;
        m.Caption = caption;
        m.Root.gameObject.SetActive(true);
        m.Root.anchoredPosition = at;
        m.Radius = footprint * .5f;
        m.Highlight.rectTransform.sizeDelta = Vector2.one * footprint;
        m.Highlight.enabled = active || m == hovered;
        m.Highlight.color = active ? Color.white : new Color(1, 1, 1, .72f);
        m.Badge.Set(symbol, art);
        m.Badge.Rect.sizeDelta = Vector2.one * size;
        m.Badge.Rect.localRotation = Quaternion.identity;
        m.Level.enabled = higher != upper;
        if (m.Level.enabled) SetSymbol(m.Level, higher ? MapSymbol.Higher : MapSymbol.Lower);
        m.ShowCaption = false;
        Vector2 delta = edge.HasValue ? Vector2.zero : anchor - at;
        m.Line.gameObject.SetActive(delta.sqrMagnitude > 1);
        if (delta.sqrMagnitude > 1)
        {
            m.Line.anchoredPosition = at;
            m.Line.sizeDelta = new Vector2(delta.magnitude, 1.75f);
            m.Line.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
        }
        return m;
    }

    private void TryLabel(Marker marker, Color textColor)
    {
        if (string.IsNullOrEmpty(marker.Caption)) return;
        if (marker.Text.text != marker.Caption) marker.Text.text = marker.Caption;
        Vector2 size = new(Mathf.Min(185, marker.Text.preferredWidth + 16), 24);
        if (!layout.TryCaption(marker.Center, marker.Radius + 3, size + new Vector2(3, 2), out var point)) return;
        marker.Label.anchoredPosition = point - marker.Center;
        marker.Label.sizeDelta = size;
        marker.Text.color = textColor;
        marker.ShowCaption = true;
    }
}
