using Game.Maps;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static MapUI;

// All input is gated by UIController's top panel. The atlas is paused, so its layout is
// event-driven. It redraws on selection, data change, navigation or a resized game view.
internal sealed class WorldMapView
{
    private readonly MapController owner;
    private readonly MapNavigation navigation;
    private readonly MapUI ui;
    private readonly RawImage ground;
    private readonly RectTransform viewport, scaleBar;
    private readonly MapSidebar sidebar;
    private readonly TrailGraphic trail;
    private readonly MapMarkerLayer markers;
    private readonly TextMeshProUGUI layerText, scaleLabel, orientationLabel;
    private readonly Button closer, farther;
    private MapViewport view;
    private MapLocation selected;
    private Vector2 previousSize;
    private bool dirty, high;
    private int revision = -1;
    private const float Footer = 55;
    private const float Inset = 36;

    internal WorldMapView(MapController owner, MapNavigation navigation, RectTransform root)
    {
        this.owner = owner;
        this.navigation = navigation;
        ui = new MapUI(navigation.Atlas);
        Fill(root, "Atlas backdrop", Ink);
        var body = Node(root, "Atlas", Center, 0, 0, 0, 0);
        Stretch(body, 0, Footer);
        viewport = Node(body, "Chart", Center, 0, 0, 0, 0);
        Stretch(viewport, MapSidebar.Width);
        viewport.gameObject.AddComponent<RectMask2D>();
        ground = viewport.gameObject.AddComponent<RawImage>();
        viewport.gameObject.AddComponent<MapSurface>().Owner = this;
        var shade = Node(viewport, "Chart shadow", Center, 0, 0, 0, 0);
        Stretch(shade);
        shade.gameObject.AddComponent<ChartShade>().raycastTarget = false;
        trail = TrailGraphic.Create(viewport, false);
        markers = new MapMarkerLayer(navigation, ui, viewport);
        sidebar = new MapSidebar(navigation, this, ui, body);

        Frame();
        ui.Symbol(viewport, MapSymbol.Compass, NW, 65, -77, 76);
        ui.Serif(viewport, "N", NW, 65, -30, 30, 17, Gold);
        IconButton("Close", Vector2.one, -46, -46, MapSymbol.Close, owner.CloseMap);
        closer = IconButton("Zoom in", Right, -46, 48, MapSymbol.Plus, () => Wheel(Vector2.zero, 1));
        farther = IconButton("Zoom out", Right, -46, 0, MapSymbol.Minus, () => Wheel(Vector2.zero, -1));
        IconButton("Locate player", Right, -46, -54, MapSymbol.Locate, Locate);
        if (navigation.Atlas.HasFloors)
        {
            var layers = Panel(viewport, "Change floor", Vector2.one, -161, -46, 172, 40, ColorOf(0x112631, .96f));
            Button(layers, ChangeFloor);
            ui.Symbol(layers.transform, MapSymbol.Layers, Left, 22, 0, 23, Gold);
            layerText = Text(layers.transform, "", Center, 12, 0, 132, 30, 16, Paper, bold: true);
        }
        scaleBar = Node(viewport, "Scale", Vector2.zero, 87, 38, 100, 2);
        Fill(scaleBar, "Line", Gold);
        Panel(scaleBar, "Start", Left, 0, 3, 2, 8, Gold);
        Panel(scaleBar, "End", Right, 0, 3, 2, 8, Gold);
        scaleLabel = Text(scaleBar, "", Center, 0, 17, 100, 21, 15, Paper, bold: true);
        var compass = Panel(viewport, "Minimap orientation", SE, -134, 45, 218, 38, ColorOf(0x112631, .96f));
        Button(compass, ToggleOrientation);
        var key = Panel(compass.transform, "Key", Left, 23, 0, 25, 22, Gold);
        Text(key.transform, "N", Center, 0, 0, 24, 20, 14, Ink, bold: true);
        orientationLabel = Text(compass.transform, "", Left, 129, 0, 164, 28, 14, Paper, TextAlignmentOptions.Left, true);
        Controls(root);
    }

    private void Frame()
    {
        Color rule = ColorOf(0xc9a870, .58f);
        var edges = new[] { Bottom, Top, Left, Right };
        var corners = new[] { NW, Vector2.zero, SE, Vector2.one };
        for (int i = 0; i < 4; i++)
        {
            Vector2 anchor = edges[i];
            var edge = Panel(viewport, "Frame", anchor, 0, 0, 1, 1, rule).rectTransform;
            edge.anchorMin = i < 2 ? new Vector2(0, anchor.y) : new Vector2(anchor.x, 0);
            edge.anchorMax = i < 2 ? new Vector2(1, anchor.y) : new Vector2(anchor.x, 1);
            edge.sizeDelta = i < 2 ? new Vector2(-26, 1) : new Vector2(1, -26);
            edge.anchoredPosition = (Center - anchor) * 24;
            Vector2 at = corners[i];
            var corner = ui.Symbol(viewport, MapSymbol.Border, at, (Center.x - at.x) * 56,
                (Center.y - at.y) * 56, 37, Gold);
            corner.rectTransform.localRotation = Quaternion.Euler(0, 0, 90 * i);
        }
    }

    private Button IconButton(string name, Vector2 anchor, float x, float y, MapSymbol symbol,
        UnityEngine.Events.UnityAction action)
    {
        var frame = Panel(viewport, name, anchor, x, y, 42, 42, Rule);
        var fill = Panel(frame.transform, "Button", Center, 0, 0, 40, 40, ColorOf(0x142d36));
        ui.Symbol(fill.transform, symbol, Center, 0, 0, 24, Paper);
        return Button(fill, action);
    }

    private void Controls(RectTransform root)
    {
        var strip = Panel(root, "Map controls", Bottom, 0, Footer / 2, 0, Footer, ColorOf(0x08171f)).rectTransform;
        strip.anchorMin = Vector2.zero;
        strip.anchorMax = SE;
        var line = Panel(strip, "Rule", Top, 0, 0, 0, 1, Rule).rectTransform;
        line.anchorMin = NW;
        line.anchorMax = Vector2.one;
        var back = Panel(strip, "Back", Left, 85, 0, 130, 37, Ink);
        Button(back, owner.CloseMap);
        Text(back.transform, "Esc    Close", Center, 0, 0, 126, 34, 16, Paper, bold: true);

        var hints = Node(strip, "Hints", Center, navigation.Atlas.HasFloors ? 108 : 166, 0, 0, 0);
        void Hint(float x, string value, MapSymbol symbol, string key = null)
        {
            if (key == null) ui.Symbol(hints, symbol, Center, x, 0, 23, Gold);
            else Text(hints, key, Center, x, 0, 26, 24, 16, Gold, bold: true);
            Text(hints, value, Center, x + 83, 0, 129, 26, 16, Paper, TextAlignmentOptions.Left);
        }
        Hint(-475, "Drag", MapSymbol.Drag);
        Hint(-358, "Zoom", MapSymbol.Scroll);
        Hint(-230, "Place / clear pin", MapSymbol.RightClick);
        Hint(-23, "Locate", default, "R");
        Hint(109, "Overview", default, "H");
        if (navigation.Atlas.HasFloors) Hint(269, "Change floor", default, "F");
    }

    internal void Open(PlayerController player)
    {
        high = navigation.Atlas.Upstairs(player.transform.position.y);
        selected = null;
        previousSize = Vector2.zero;
        markers.Hover(null);
        dirty = true;
    }

    // Spend at most two idle ticks behind a cinematic. Never enable a panel,
    // change the cursor, or carry preview geometry into the interactive view.
    private enum Warmup { Objectives, Markers, Complete }
    private Warmup warmup;

    internal void Prepare(PlayerController player)
    {
        if (warmup == Warmup.Complete || revision >= 0) return;
        if (warmup == Warmup.Objectives)
        {
            sidebar.Draw(player.transform.position, null);
            warmup = Warmup.Markers;
            return;
        }

        warmup = Warmup.Complete;
        // Before its first activation the Canvas may still have a zero rect.
        var scaler = viewport.GetComponentInParent<CanvasScaler>(true);
        if (scaler == null) return;
        var size = scaler.referenceResolution - new Vector2(MapSidebar.Width, Footer);
        if (size.x <= 0 || size.y <= 0) return;
        var preview = new MapViewport();
        preview.Fit(navigation.Atlas.bounds, size, Inset);
        markers.Draw(preview, navigation.Atlas.Upstairs(player.transform.position.y), player.transform, null);
    }

    internal void Render(PlayerController player)
    {
        var size = viewport.rect.size;
        if (size.x <= 0 || size.y <= 0) return;
        if (size != previousSize)
        {
            previousSize = size;
            view.Fit(navigation.Atlas.bounds, size, Inset);
            dirty = true;
        }

        HandleKeys();
        if (dirty || revision != navigation.Revision)
        {
            ground.texture = navigation.Atlas.Texture(high);
            ground.uvRect = view.TextureUV(navigation.Atlas.TextureBounds);
            var route = navigation.Trail;
            bool visible = route.Active && (navigation.Atlas.Upstairs(route[0].y) == high ||
                navigation.Atlas.Upstairs(route[route.Count - 1].y) == high);
            trail.Display(view, visible ? route : default);
            if (revision != navigation.Revision) markers.Hover(null);
            markers.Draw(view, high, player.transform, selected);
            if (layerText != null) layerText.text = navigation.Atlas.FloorName(high);
            orientationLabel.text = navigation.CameraUp ? "Minimap   Camera up" : "Minimap   North up";
            closer.interactable = view.Zoom < MapViewport.MaxZoom;
            farther.interactable = view.Zoom > 1;
            int metres = view.Scale < 2.6f ? 50 : view.Scale < 5.4f ? 25 : 10;
            scaleBar.sizeDelta = new Vector2(view.Scale * metres, 2);
            scaleLabel.SetText("{0} m", metres);
        }
        if (revision != navigation.Revision) sidebar.Draw(player.transform.position, selected);
        revision = navigation.Revision;
        dirty = false;
    }

    private void HandleKeys()
    {
        var k = Keyboard.current;
        if (k == null) return;
        if (k.rKey.wasPressedThisFrame) Locate();
        if (k.hKey.wasPressedThisFrame) { view.Reset(); dirty = true; }
        if (k.fKey.wasPressedThisFrame) ChangeFloor();
        if (k.nKey.wasPressedThisFrame) ToggleOrientation();
        if (k.deleteKey.wasPressedThisFrame) ClearPin();
        if (k.equalsKey.wasPressedThisFrame || k.numpadPlusKey.wasPressedThisFrame) Wheel(Vector2.zero, 1);
        if (k.minusKey.wasPressedThisFrame || k.numpadMinusKey.wasPressedThisFrame) Wheel(Vector2.zero, -1);
        Vector2 input = new(k.leftArrowKey.ReadValue() - k.rightArrowKey.ReadValue(),
            k.downArrowKey.ReadValue() - k.upArrowKey.ReadValue());
        if (input.sqrMagnitude > 0) Drag(input * (520 * Time.unscaledDeltaTime));
    }

    private void Locate()
    {
        if (!owner.IsOnTop) return;
        var player = PlayerController.instance;
        if (player == null) return;
        high = navigation.Atlas.Upstairs(player.transform.position.y);
        view.Focus(MapViewport.Ground(player.transform.position));
        SetStation(null);
    }

    private void ToggleOrientation()
    {
        if (owner.IsOnTop) navigation.ToggleOrientation();
    }

    private void ChangeFloor()
    {
        if (!owner.IsOnTop || !navigation.Atlas.HasFloors) return;
        high = !high;
        SetStation(null);
    }

    internal void Drag(Vector2 delta)
    {
        if (!owner.IsOnTop || view.Zoom <= 1) return;
        view.Pan(delta);
        markers.Hover(null);
        dirty = true;
    }

    internal void Wheel(Vector2 point, float delta)
    {
        if (!owner.IsOnTop) return;
        float zoom = view.Zoom * (delta > 0 ? 1.25f : .8f);
        view.ZoomAt(zoom, point);
        markers.Hover(null);
        dirty = true;
    }

    internal void Hover(Vector2? point)
    {
        if (owner.IsOnTop && markers.Hover(point)) dirty = true;
    }

    internal void Click(Vector2 at, bool right)
    {
        if (!owner.IsOnTop) return;
        var marker = markers.Hit(at);
        if (right)
        {
            if (marker != null && marker.Goal.IsPin) ClearPin();
            else
            {
                navigation.PlacePin(view.Unproject(at), high);
                SetStation(null);
            }
        }
        else if (marker != null && marker.Goal.Valid) Select(marker.Goal);
        else SetStation(marker?.Place);
    }

    internal void Select(MapGoal goal)
    {
        if (!owner.IsOnTop || !goal.Valid) return;
        navigation.Track(goal);
        high = navigation.Atlas.Upstairs(goal.Position.y);
        if (view.Zoom > 1) view.Focus(MapViewport.Ground(goal.Position));
        SetStation(null);
    }

    internal void TogglePageHints()
    {
        if (!owner.IsOnTop) return;
        navigation.TogglePageHints();
        SetStation(null);
    }

    internal void AutoTrack()
    {
        if (!owner.IsOnTop) return;
        navigation.Track(default);
        SetStation(null);
    }

    internal void ClearPin()
    {
        if (!owner.IsOnTop) return;
        navigation.ClearPin();
        SetStation(null);
    }

    private void SetStation(MapLocation location)
    {
        selected = location;
        markers.Hover(null);
        revision = -1;
        dirty = true;
    }
}
