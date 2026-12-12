using Game.Maps;
using NUnit.Framework;
using UnityEngine;

public sealed class MapViewportTests
{
    private MapViewport view;
    private readonly Rect terrain = new(-150, -150, 300, 300);

    [TestCase(.76f, 1.80f, false, 0, true)] // Last step before the Level2 Chief prompt
    [TestCase(.20f, .10f, false, 0, false)]
    [TestCase(.20f, .10f, false, 1, true)]
    [TestCase(.20f, .10f, true, 0, true)]
    public void NearGoalKeepsItsBearingUntilArrival(float x, float z, bool turn, int floor, bool visible)
    {
        var delta = new Vector2(x, z);
        bool here = CompassBadge.AtDestination(delta, turn);
        var marker = new CompassBadge(turn ? Vector2.left * 28 : delta * 2, here, floor, turn);
        Assert.That(marker.Visible, Is.EqualTo(visible));
        if (visible) Assert.That(marker.Center.magnitude, Is.GreaterThanOrEqualTo(27.99f));
    }

    [SetUp]
    public void SetUp() => view.Fit(terrain, new Vector2(960, 720), 35);

    [TestCase(0f, 0f)]
    [TestCase(-111.84f, 93.54f)]
    [TestCase(119.3f, -102.6f)]
    [TestCase(150f, 150f)]
    public void ChartAndCompassSampleSameTexel(float x, float z)
    {
        Vector2 world = new(x, z);
        var texture = MapViewport.Expand(terrain);
        var expected = Rect.PointToNormalized(texture, world);
        view.Focus(world);
        Assert.That(Vector2.Distance(Texel(world, texture), expected), Is.LessThan(.00001f));
        view.Follow(world - Vector2.one * 10, 32, 164);
        Assert.That(Vector2.Distance(Texel(world, texture), expected), Is.LessThan(.00001f));
    }

    private Vector2 Texel(Vector2 world, Rect bounds)
    {
        Vector2 screen = view.Project(world);
        var normalized = Rect.PointToNormalized(new Rect(-view.Size * .5f, view.Size), screen);
        return Rect.NormalizedToPoint(view.TextureUV(bounds), normalized);
    }

    [TestCase(960, 720)]
    [TestCase(1500, 720)]
    [TestCase(660, 720)]
    public void FitKeepsProportionsAndAllFourEdges(int width, int height)
    {
        var size = new Vector2(width, height);
        view.Fit(terrain, size, 35);
        var corner = view.Project(terrain.max);
        Assert.That(corner.x, Is.EqualTo(corner.y).Within(.0001f));
        Assert.That(corner.x <= width * .5f - 34.99f && corner.y <= height * .5f - 34.99f);
        Assert.That(view.Project(terrain.min), Is.EqualTo(-corner));
    }

    [Test]
    public void ZoomAnchorsMouseAndPanScalesInCanvasUnits()
    {
        var cursor = new Vector2(231, -124);
        Vector2 hit = view.Unproject(cursor);
        view.ZoomAt(2.4f, cursor);
        Assert.That(Vector2.Distance(hit, view.Unproject(cursor)), Is.LessThan(.0001f));
        view.Pan(Vector2.up * 90);
        Assert.That(Vector2.Distance(cursor + Vector2.up * 90, view.Project(hit)), Is.LessThan(.0001f));
    }

    [Test]
    public void FarPanAndWheelCannotLoseTheChart()
    {
        view.ZoomAt(500, Vector2.zero);
        view.Pan(Vector2.one * 9000);
        Assert.That(view.Zoom, Is.EqualTo(MapViewport.MaxZoom));
        Assert.That(view.Center, Is.EqualTo(terrain.min));
        view.ZoomAt(-15, Vector2.right * 42);
        Assert.That(view.Zoom, Is.EqualTo(1));
        Assert.That(view.Center, Is.EqualTo(terrain.center));
    }

    [TestCase(0, 1, 0)]
    [TestCase(1, 0, -90)]
    [TestCase(-1, 0, 90)]
    public void FacingUsesTheSameNorthAsTheTerrain(float x, float z, float rotation)
    {
        Assert.That(MapViewport.Yaw(new Vector3(x, 0, z)), Is.EqualTo(rotation).Within(.001f));
    }

    [Test]
    public void DistantGoalStopsAtRimWithoutDividingByZeroAtArrival()
    {
        var clipped = MapViewport.ClampToCircle(new Vector2(-90, 120), 70, out bool outside);
        Assert.That(outside);
        Assert.That(clipped.magnitude, Is.EqualTo(70).Within(.001f));
        Assert.That(clipped.x, Is.EqualTo(-42).Within(.001f));
        Assert.That(MapViewport.ClampToCircle(Vector2.zero, 70, out outside), Is.EqualTo(Vector2.zero));
        Assert.That(!outside);
    }

    [Test]
    public void PlayerAndGoalAndStationCanShareOnePosition()
    {
        var layout = new MapLayout();
        layout.Begin(new Vector2(600, 400));
        var samePoint = new Vector2(32, 30);
        Assert.That(layout.TryIcon(samePoint, 34, out var player));
        Assert.That(layout.TryIcon(samePoint, 35, out var goal));
        Assert.That(layout.TryIcon(samePoint, 29, out var place));
        Assert.That(Vector2.Distance(goal, player), Is.GreaterThanOrEqualTo(34));
        Assert.That(Vector2.Distance(place, goal), Is.GreaterThanOrEqualTo(32));
        Assert.That(Vector2.Distance(place, player), Is.GreaterThanOrEqualTo(31));
        Assert.That(layout.TryCaption(goal, 20, new Vector2(118, 22), out _));
    }

    [TestCase(900f, -325f)]
    [TestCase(-550f, 900f)]
    [TestCase(0f, 940f)]
    public void OffscreenIndicatorRetainsBearing(float x, float y)
    {
        var goal = new Vector2(x, y);
        var edge = view.ClampToFrame(goal, 48, out bool outside);
        Assert.That(outside);
        Assert.That(Vector2.Distance(edge.normalized, goal.normalized), Is.LessThan(.00001f));
        Vector2 half = view.Size * .5f;
        float margin = Mathf.Min(half.x - Mathf.Abs(edge.x), half.y - Mathf.Abs(edge.y));
        Assert.That(margin, Is.EqualTo(48).Within(.001f));
        Assert.That(view.ClampToFrame(Vector2.zero, 48, out outside), Is.EqualTo(Vector2.zero));
        Assert.That(!outside);
    }

    [TestCase(900, 0)]
    [TestCase(900, 650)]
    [TestCase(-900, 650)]
    [TestCase(-900, -650)]
    [TestCase(900, -650)]
    public void EdgeArrowAvoidsControlsWithoutChangingBearing(float x, float y)
    {
        var layout = new MapLayout();
        layout.Begin(view.Size);
        layout.ReserveControls();
        var target = new Vector2(x, y);
        var frame = view.ClampToFrame(target, MapLayout.IndicatorRadius + 2, out _);
        var badge = layout.InsetIndicator(frame);
        Assert.That(badge.magnitude, Is.LessThan(frame.magnitude));
        Assert.That(Vector2.Distance(target.normalized, badge.normalized), Is.LessThan(.00001f));
        Assert.That(layout.TryIcon(badge, MapLayout.FocusDiameter, out var center));
        Assert.That(center, Is.EqualTo(badge));
        Assert.That(layout.Claim(center + target.normalized * MapLayout.ArrowOffset, Vector2.one * MapLayout.ArrowSize));
    }

    [Test]
    public void OffscreenGoalFitsBetweenThePlayerAndTheLayerButton()
    {
        var size = new Vector2(640, 600);
        var layout = new MapLayout();
        layout.Begin(size);
        layout.ReserveControls();
        layout.ReservePlayer(new Vector2(37.34f, 57.5f), 48);
        var edge = new Vector2(149.36f, 230);
        var center = layout.InsetIndicator(edge);
        Assert.That(Vector2.Distance(edge.normalized, center.normalized), Is.LessThan(.00001f));
        Assert.That(layout.Claim(center, Vector2.one * MapLayout.FocusDiameter));
        Assert.That(layout.Claim(center + edge.normalized * MapLayout.ArrowOffset,
            Vector2.one * MapLayout.ArrowSize));
    }

    [TestCase(-479, 359)] // Compass
    [TestCase(479, 359)]  // Floor selector
    [TestCase(479, 0)]    // Zoom tools
    [TestCase(-479, -359)] // Scale
    [TestCase(479, -359)]  // Minimap orientation
    public void TrackedDestinationSurvivesPanningBehindControls(int x, int y)
    {
        var layout = new MapLayout();
        layout.Begin(view.Size);
        var tools = new[] { new Rect(-480, 236, 115, 124), new Rect(230, 284, 250, 76),
            new Rect(406, -94, 74, 188), new Rect(-480, -360, 160, 88), new Rect(226, -360, 254, 76) };
        layout.ReserveControls();
        Vector2 anchor = new(x, y);
        float diameter = MapLayout.Footprint(35, true, true);
        Assert.That(diameter, Is.EqualTo(54));
        Assert.That(layout.TryIcon(anchor, diameter, out var at, priority: true));
        Assert.That(Vector2.Distance(anchor, at), Is.LessThan(150));
        var icon = new Rect(at - Vector2.one * 27, Vector2.one * 54);
        var frame = new Rect(-view.Size * .5f, view.Size);
        Assert.That(frame.Contains(icon.min) && frame.Contains(icon.max));
        foreach (var rect in tools) Assert.That(icon.Overlaps(rect), Is.False);
        Assert.That(layout.TryIcon(anchor * 1.1f, diameter, out _, priority: true), Is.False);
    }

    [Test]
    public void ATrackedTargetAtTheViewportEdgeStaysNearItsTrueLocation()
    {
        var layout = new MapLayout();
        layout.Begin(new Vector2(600, 400));
        Vector2 anchor = new(291, -100);
        Assert.That(layout.TryIcon(anchor, MapLayout.FocusDiameter, out var at, true));
        Assert.That(at.x, Is.InRange(270f, 273f));
        Assert.That(at.y, Is.EqualTo(anchor.y));
        // Moving the mouse over an ordinary marker must not displace its neighbour.
        float size = MapLayout.Footprint(29, false, true);
        Assert.That(size * .5f, Is.GreaterThanOrEqualTo(15 + 18 * .5f));
        Assert.That(layout.TryIcon(anchor, size, out var other));
        Assert.That(Mathf.Max(Mathf.Abs(at.x - other.x), Mathf.Abs(at.y - other.y)),
            Is.GreaterThanOrEqualTo(27 + size * .5f));
    }

    [Test]
    public void PlayerIsNeverDisplacedByMapControls()
    {
        var layout = new MapLayout();
        layout.Begin(new Vector2(500, 400));
        layout.Reserve(new Rect(200, 20, 42, 50));
        Assert.That(layout.ReservePlayer(new Vector2(234, 60), 36));
        Assert.That(!layout.ReservePlayer(new Vector2(290, 60), 36));
        Assert.That(!layout.Claim(new Vector2(222, 75), Vector2.one * 8));
    }

    [TestCase(1, 0)]
    [TestCase(-1, 0)]
    [TestCase(0, -1)]
    [TestCase(0, 1)]
    [TestCase(.5f, .8660254f)]
    public void CameraUpKeepsTheHorizonAndTheArrowInTheSameFrame(float x, float z)
    {
        Vector3 camera = new(x, -.8f, z);
        var compass = new CompassFrame(camera, true);
        var fixedNorth = new CompassFrame(camera, false);
        Vector2 forward = MapViewport.Ground(camera);
        Assert.That(Vector2.Distance(compass.Rotate(forward), Vector2.up), Is.LessThan(.00001f));
        Assert.That(fixedNorth.Rotate(forward), Is.EqualTo(forward));
        Assert.That(fixedNorth.North, Is.EqualTo(CompassBadge.North));
        Assert.That(Mathf.Abs(compass.Rotation + MapViewport.Yaw(camera)), Is.LessThan(.001f));
        Assert.That(Mathf.Abs(compass.Rotate(new Vector2(3, 4)).magnitude - 5), Is.LessThan(.00001f));
        Assert.That(Vector2.Distance(compass.North.normalized, new Vector2(-x, z)), Is.LessThan(.00001f));
    }

    [Test]
    public void ATopDownCameraDoesNotCollapseTheMap()
    {
        var frame = new CompassFrame(Vector3.down, true);
        Assert.That(frame.North, Is.EqualTo(CompassBadge.North));
        Assert.That(frame.Rotate(Vector2.right), Is.EqualTo(Vector2.right));
    }

    [Test]
    public void HeadingChangesMoveTheNorthExclusionZoneWithTheTerrain()
    {
        for (int i = 0; i < 360; i++)
        {
            float angle = i * Mathf.Deg2Rad;
            var frame = new CompassFrame(new Vector3(Mathf.Sin(angle), 0, Mathf.Cos(angle)), true);
            Assert.That(Vector2.Distance(frame.North, CompassBadge.Key), Is.GreaterThan(34));
            Assert.That(!default(CompassBadge).AllowsNearby(frame.North.normalized * 70, 18, frame.North));
            for (int j = 0; j < 360; j += 5)
            {
                float turn = j * Mathf.Deg2Rad;
                var offset = new Vector2(Mathf.Cos(turn), Mathf.Sin(turn)) * 200;
                var badge = new CompassBadge(frame.Rotate(offset), false, 1, true, frame.North);
                if (Vector2.Distance(badge.Tip, frame.North) <= 27 ||
                    Vector2.Distance(badge.Tip, CompassBadge.Key) <= 28 ||
                    Vector2.Distance(badge.Layer, frame.North) <= 23)
                    Assert.Fail($"Overlay at heading {i}, bearing {j}");
            }
        }
    }

    [Test]
    public void CompassKeepsTheBearingClearOfNorthAndTheMapKey()
    {
        var previous = new CompassBadge(Vector2.right * 300, false, 1, false);
        for (int i = 1; i <= 3600; ++i)
        {
            float a = i * .1f * Mathf.Deg2Rad;
            Vector2 direction = new(Mathf.Cos(a), Mathf.Sin(a));
            var badge = new CompassBadge(direction * 300, false, 1, false);
            Assert.That(badge.Visible && badge.Height && badge.Arrow);
            Assert.That(Vector2.Distance(direction, badge.Center.normalized), Is.LessThan(.00001f));
            Assert.That(Vector2.Distance(previous.Center, badge.Center), Is.LessThan(.25f));
            Assert.That(Vector2.Distance(badge.Tip, CompassBadge.North), Is.GreaterThan(27));
            Assert.That(Vector2.Distance(badge.Tip, CompassBadge.Key), Is.GreaterThan(28));
            Assert.That(Vector2.Distance(badge.Tip, badge.Layer), Is.GreaterThan(18));
            previous = badge;
        }
    }

    [Test]
    public void NearbyMarkersRespectThePlayerAndTheTurnActualScreenPosition()
    {
        var badge = new CompassBadge(new Vector2(0, 28), false, -1, true);
        Assert.That(!badge.AllowsNearby(Vector2.zero, 13));
        Assert.That(!badge.AllowsNearby(badge.Center, 13));
        Assert.That(!badge.AllowsNearby(badge.Tip + Vector2.up * 5, 17));
        Assert.That(!badge.AllowsNearby(badge.Layer + Vector2.right * 8, 17));
        Assert.That(badge.AllowsNearby(Vector2.down * 43, 22));
        Assert.That(default(CompassBadge).AllowsNearby(badge.Center, 17));
    }

    [Test]
    public void TargetDirectlyOverheadStaysVisibleUntilOnSameFloor()
    {
        var overhead = new CompassBadge(Vector2.zero, true, 1, false);
        var below = new CompassBadge(Vector2.zero, true, -1, false);
        Assert.That(overhead.Visible && overhead.Height && !overhead.Arrow);
        Assert.That(overhead.Center.y, Is.GreaterThan(25));
        Assert.That(below.Visible && below.Height && below.Center == -overhead.Center);
        Assert.That(!new CompassBadge(Vector2.zero, true, 0, false).Visible);
    }

    [Test]
    public void ReflowReleasesPreviousBoundsAndDoesNotLeakOffscreenMarkers()
    {
        var layout = new MapLayout();
        layout.Begin(new Vector2(640, 480));
        layout.Reserve(new Rect(-30, -30, 60, 60));
        Assert.That(!layout.TryIcon(new Vector2(400, 0), 30, out _));
        layout.Begin(new Vector2(400, 360));
        Assert.That(layout.TryIcon(Vector2.zero, 30, out Vector2 p));
        Assert.That(p, Is.EqualTo(Vector2.zero));
        Assert.That(!layout.TryCaption(Vector2.zero, 20, new Vector2(405, 20), out _));
    }
}
