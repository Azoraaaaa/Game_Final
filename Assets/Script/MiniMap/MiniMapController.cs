using System.Collections.Generic;
using Game.Maps;
using TMPro;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.UI;
using static MapUI;

// The main HUD owns this RectTransform, so cutscenes can hide it like any other HUD element.
[RequireComponent(typeof(RectTransform))]
public sealed class MiniMapController : MonoBehaviour
{
    private static readonly ProfilerMarker DrawMinimap = new("Maps.DrawMinimap");
    [SerializeField, Min(10)] private float footRange = 34;
    [SerializeField, Min(10)] private float sailingRange = 54;
    private const float Diameter = CompassBadge.Diameter;
    private CompassBadge targetBadge;
    private Vector2? trackedAnchor;
    private readonly List<MapBadge> nearby = new(12);
    private int count;
    private RectTransform root, hud, dial, compassRose, north, cone, playerArrow, rim;
    private CompassFrame frame;
    private RawImage altitude;
    private MapBadge destination, captionIcon;
    private TextMeshProUGUI caption, distance;
    private CompassChart field;
    private TrailGraphic trail;
    private MapNavigation navigation;
    private MapUI ui;
    private MapViewport view;
    private int lastDistance = -1;
    private bool lastGuided;
    private Transform captionBox, jumpHint;
    private Vector2 previousSize;

    internal void Initialize(MapNavigation model)
    {
        navigation = model;
        ui = new MapUI(model.Atlas);
        root = (RectTransform)transform;
        // Isolate the moving UV mesh from the static HUD's batching. This nested
        // Canvas inherits sorting and has no raycaster.
        if (!TryGetComponent<Canvas>(out _)) gameObject.AddComponent<Canvas>();
        hud = (RectTransform)root.parent;
        root.anchorMin = root.anchorMax = Vector2.one;
        root.pivot = Top;
        root.sizeDelta = new Vector2(242, 280);
        dial = Node(root, "Minimap", Top, 0, -100, Diameter, Diameter);
        compassRose = Node(dial, "Terrain", Center, 0, 0, Diameter, Diameter);
        field = compassRose.gameObject.AddComponent<CompassChart>();
        field.raycastTarget = false;
        cone = ui.Symbol(dial, MapSymbol.Cone, Center, 0, 0, 162).rectTransform;
        trail = TrailGraphic.Create(compassRose, true);
        var dots = Node(dial, "Nearby", Center, 0, 0, Diameter, Diameter);
        int capacity = model.Stations.Length + model.Enemies.Length + model.Boats.Length + 8;
        nearby.Capacity = capacity;
        for (int i = 0; i < capacity; i++)
        {
            var icon = new MapBadge(ui, dots, 17);
            icon.Rect.gameObject.SetActive(false);
            nearby.Add(icon);
        }
        destination = new MapBadge(ui, dial, 25);
        altitude = ui.Symbol(destination.Rect, MapSymbol.Higher, Center, 0, 0, 14);
        playerArrow = ui.Symbol(dial, MapSymbol.Player, Center, 0, 0, 31).rectTransform;
        ui.Symbol(dial, MapSymbol.Ring, Center, 0, 0, 193);
        north = ui.Symbol(dial, MapSymbol.North, Center, 0, 0, 32).rectTransform;
        rim = ui.Symbol(dial, MapSymbol.Rim, Center, 0, 0, 22).rectTransform;
        var key = Panel(dial, "Map key", Center, CompassBadge.Key.x, CompassBadge.Key.y, 25, 22, Ink);
        Text(key.transform, "M", Center, 0, 0, 24, 20, 14, Gold, bold: true);
        Panel(key.transform, "Edge", Bottom, 0, 0, 24, 1.5f, Gold);

        captionBox = Panel(root, "Destination", Top, 0, -226, 224, 33, ColorOf(0x091c25, .93f)).transform;
        Panel(captionBox, "Rule", Top, 0, 0, 220, 1, Rule);
        captionIcon = new MapBadge(ui, captionBox, 23);
        captionIcon.Rect.anchoredPosition = new Vector2(-95, 0);
        caption = Text(captionBox, "", Center, -13, 0, 133, 26, 15, Paper, TextAlignmentOptions.Left, true);
        caption.enableAutoSizing = true;
        caption.fontSizeMin = 12;
        caption.fontSizeMax = 15;
        distance = Text(captionBox, "", Center, 75, 0, 60, 26, 15, Gold, TextAlignmentOptions.Right, true);
        distance.enableAutoSizing = true;
        distance.fontSizeMin = 12;
        distance.fontSizeMax = 15;

        jumpHint = Panel(root, "Jump cue", Top, 0, -258, 190, 27, ColorOf(0x112631, .95f)).transform;
        var keycap = Panel(jumpHint, "Key", Left, 34, 0, 58, 19, Gold);
        Text(keycap.transform, "Space", Center, 0, 0, 54, 19, 13, Ink, bold: true);
        Text(jumpHint, "Jump ahead", Center, 29, 0, 110, 23, 14, Paper, bold: true);
    }

    internal void Show(bool visible)
    {
        Show(root, visible);
    }

    private static void Show(Transform element, bool value)
    {
        if (element.gameObject.activeSelf != value) element.gameObject.SetActive(value);
    }

    internal void Render(PlayerController player)
    {
        if (!isActiveAndEnabled) return;
        using var sample = DrawMinimap.Auto();
        Vector2 size = hud.rect.size;
        if (size != previousSize)
        {
            previousSize = size;
            float s = Mathf.Min(size.y / 720f, size.x / 1100f);
            root.localScale = Vector3.one * s;
            root.anchoredPosition = new Vector2(-134 * s, -8 * s);
        }

        var body = player.transform;
        var from = body.position;
        var atlas = navigation.Atlas;
        bool high = atlas.Upstairs(from.y);
        view.Follow(MapViewport.Ground(from), player.IsAboard ? sailingRange : footRange, Diameter);
        field.Display(atlas.Texture(high), view.TextureUV(atlas.TextureBounds));
        trail.Display(view, navigation.Trail);
        var look = player.cam != null ? player.cam.transform.forward : body.forward;
        frame = new CompassFrame(look, navigation.CameraUp);
        compassRose.localRotation = Quaternion.Euler(0, 0, frame.Rotation);
        north.anchoredPosition = frame.North;
        playerArrow.localRotation = Quaternion.Euler(0, 0, frame.Rotation + MapViewport.Yaw(body.forward));
        cone.localRotation = Quaternion.Euler(0, 0, frame.Rotation + MapViewport.Yaw(look));

        MapGoal tracked = navigation.Tracked;
        // Reserve the actual bearing first. On a switchback the badge may be
        // drawn on the opposite side of the compass from its world anchor.
        ShowDestination(tracked, high, from);
        Show(jumpHint, tracked.Valid && navigation.JumpAhead && !player.IsAboard && !player.IsClimbing && player.onSurface);
        int previous = count;
        count = 0;
        foreach (var goal in navigation.Goals)
            if (goal.Key != tracked.Key && goal.Valid && atlas.Upstairs(goal.Position.y) == high)
                Nearby(goal.Position, goal.Symbol, goal.Art != null ? 22 : 18, goal.Art);
        foreach (var place in navigation.Stations)
            if (place.Anchor != null && atlas.Upstairs(place.Anchor.position.y) == high)
                Nearby(place.Anchor.position, place.Discovered ? MapSymbol.Gate : MapSymbol.Locked, 17);
        foreach (var boat in navigation.Boats)
            if (boat != null && boat.isActiveAndEnabled && !boat.IsOccupied() && !high)
                Nearby(boat.transform.position, MapSymbol.Boat, 20);
        foreach (var enemy in navigation.Enemies)
            if (enemy != null && enemy.isActiveAndEnabled && !enemy.IsDead && Mathf.Abs(enemy.transform.position.y - from.y) < 8f)
                Nearby(enemy.transform.position, MapSymbol.Enemy, 13);
        for (int i = count; i < previous; ++i) Show(nearby[i].Rect, false);
    }

    private void Nearby(Vector3 at, MapSymbol symbol, float size, Sprite art = null)
    {
        var pos = frame.Rotate(view.Project(MapViewport.Ground(at)));
        if (count == nearby.Count || !targetBadge.AllowsNearby(pos, size, frame.North)) return;
        if (trackedAnchor.HasValue && (trackedAnchor.Value - pos).sqrMagnitude < 19 * 19) return;
        for (int i = 0; i < count; i++)
        {
            var other = nearby[i].Rect;
            float gap = (size + other.sizeDelta.x) * .5f;
            if ((other.anchoredPosition - pos).sqrMagnitude < gap * gap) return;
        }
        var icon = nearby[count++];
        Show(icon.Rect, true);
        icon.Set(symbol, art);
        icon.Rect.anchoredPosition = pos;
        if (icon.Rect.sizeDelta.x != size) icon.Rect.sizeDelta = Vector2.one * size;
    }

    private void ShowDestination(MapGoal goal, bool high, Vector3 from)
    {
        bool visible = goal.Valid;
        Show(captionBox, visible);
        if (!visible)
        {
            targetBadge = default;
            trackedAnchor = null;
            Show(destination.Rect, false);
            Show(rim, false);
            return;
        }

        var target = MapViewport.Ground(goal.Position);
        var offset = frame.Rotate(view.Project(target));
        trackedAnchor = offset;
        bool targetHigh = navigation.Atlas.Upstairs(goal.Position.y);
        int floorDelta = high == targetHigh ? 0 : targetHigh ? 1 : -1;
        bool detour = floorDelta != 0 || offset.sqrMagnitude > CompassBadge.Limit * CompassBadge.Limit ||
                      navigation.TrailMetres > (goal.Position - from).magnitude * 1.5f + 6;
        bool turn = navigation.Trail.TryGetTurn(view.Center, target, navigation.TrailMetres, detour, out var direction);
        bool close = turn && navigation.Trail.CloseTurn(navigation.TrailMetres);
        // A local turn should not make the icon jump to the rim and back.
        if (turn) offset = frame.Rotate(direction) * (close ? 28 : Mathf.Max(28, offset.magnitude));
        bool here = CompassBadge.AtDestination(target - view.Center, turn);

        targetBadge = new CompassBadge(offset, here, floorDelta, turn, frame.North);
        Show(destination.Rect, targetBadge.Visible);
        destination.Set(goal.Symbol, goal.Art);
        destination.Rect.anchoredPosition = targetBadge.Center;
        altitude.enabled = targetBadge.Height;
        if (targetBadge.Height)
        {
            SetSymbol(altitude, targetHigh ? MapSymbol.Higher : MapSymbol.Lower);
            altitude.rectTransform.anchoredPosition = targetBadge.Layer - targetBadge.Center;
        }
        Show(rim, targetBadge.Arrow);
        if (targetBadge.Arrow)
        {
            rim.anchoredPosition = targetBadge.Tip;
            rim.localRotation = Quaternion.Euler(0, 0, -Mathf.Atan2(offset.x, offset.y) * Mathf.Rad2Deg);
        }
        captionIcon.Set(goal.Symbol, goal.Art);
        if (caption.text != goal.Caption) caption.text = goal.Caption;
        bool guided = navigation.Trail.Active;
        int metres = guided ? navigation.TrailMetres : goal.DistanceFrom(from);
        if (lastDistance == metres && lastGuided == guided) return;
        lastDistance = metres;
        lastGuided = guided;
        distance.SetText(guided ? "~{0} m" : "{0} m", metres);
    }
}
