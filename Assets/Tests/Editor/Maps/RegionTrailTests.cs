using Game.Maps;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

// The authored regions contain several approaches to the same quest, sometimes
// on top of each other. Exercise the actual assets, not just a synthetic bend.
public sealed class RegionTrailTests
{
    // Heights from the village, sea channel, highland ridge and the ruins.
    // A shared XZ projection must not sample the other floor by accident.
    [TestCase("Level1", 9.09f, 36f, false)]
    [TestCase("Level2", 47.39f, 114.65f, true)]
    [TestCase("Level3", 6.22f, 34.55f, true)]
    public void EachFloorUsesTheBakedChartForItsElevation(string region, float lowY, float highY, bool layered)
    {
        var atlas = AssetDatabase.LoadAssetAtPath<ScriptableObject>($"Assets/Maps/{region}.asset");
        Assert.That(atlas, Is.Not.Null);
        using var data = new SerializedObject(atlas);
        var low = data.FindProperty("lower").objectReferenceValue as Texture2D;
        var high = data.FindProperty("upper").objectReferenceValue as Texture2D;
        Assert.That(low, Is.Not.Null);
        Assert.That(AssetDatabase.GetAssetPath(low), Is.EqualTo($"Assets/Maps/{region}.jpg"));
        Assert.That(high != null, Is.EqualTo(layered));
        if (layered)
        {
            float split = data.FindProperty("splitHeight").floatValue;
            Assert.That(split, Is.GreaterThan(lowY).And.LessThanOrEqualTo(highY));
            Assert.That(AssetDatabase.GetAssetPath(high), Is.EqualTo($"Assets/Maps/{region}-Upper.jpg"));
            Assert.That(high.width, Is.EqualTo(low.width));
            Assert.That(high.height, Is.EqualTo(low.height));
        }
        foreach (var sheet in new[] { low, high })
        {
            if (sheet == null) continue;
            Assert.That(sheet.wrapModeU, Is.EqualTo(TextureWrapMode.Clamp));
            Assert.That(sheet.wrapModeV, Is.EqualTo(TextureWrapMode.Clamp));
            Assert.That(sheet.isReadable, Is.False, "No CPU pixel copy needed for the runtime map.");
        }
    }

    [TestCase("Level1")]
    [TestCase("Level2")]
    [TestCase("Level3")]
    public void FollowingTheSurveyKeepsTheCorrectRemainingDistance(string region)
    {
        var trails = LoadTrails(region);
        foreach (var trail in trails)
        {
            CheckApproach(trails, trail, false);
            if (trail.reversible) CheckApproach(trails, trail, true);
        }
    }

    // Actual positions where a straight bearing points into the wall. Start
    // east towards the opening, round the corner, then approach the page.
    [TestCase("Level1", "Story1", 34.4f, 9.09f, 126.88f, 35.02f, 9.61f, 131.64f)]
    [TestCase("Level2", "Story3", 22.78f, 118.59f, 177.2f, 20.6f, 118.96f, 175.99f)]
    public void BehindAWallStayOnTheApproachInsteadOfAimingAtThePage(
        string region, string goal, float x, float y, float z, float tx, float ty, float tz)
    {
        Vector3 player = new(x, y, z);
        Vector3 target = new(tx, ty, tz);
        var route = TrailSpan.Find(LoadTrails(region), goal, player, target);
        var remaining = route.Estimate(player, target);
        Assert.That(route.CloseTurn(remaining));
        Assert.That(remaining, Is.GreaterThan(Vector3.Distance(player, target) + 3));
        Vector2 here = MapViewport.Ground(player);
        var direction = (route.GuidancePoint(here, remaining) - here).normalized;
        Assert.That(direction.x, Is.GreaterThan(.8f));
    }

    // The same gem key also identifies a guard on a different floor. Check
    // the handoff from each pedestal to the next bridge in the upper ruins.
    [TestCase("Purple Gem", -44.5f, 34.6f, -36.9f, -30.9f, 33, 13.6f)]
    [TestCase("Yellow Gem", -30.9f, 33, 13.6f, 37.36f, 32.8f, 15.57f)]
    [TestCase("Blue Gem", 37.36f, 32.8f, 15.57f, 51.3f, 34.6f, -36.9f)]
    public void AltarRouteStaysOnTheBridgeAndIsUnavailableOnTheSeabed(
        string gem, float x, float y, float z, float tx, float ty, float tz)
    {
        var all = LoadTrails("Level3");
        Vector3 start = new(x, y, z), target = new(tx, ty, tz);
        var bridge = TrailSpan.Find(all, gem, start, target);
        Assert.That(bridge.Active);
        Assert.That(bridge.Estimate(start, target), Is.GreaterThan(Vector3.Distance(start, target) + 4));
        Assert.That(bridge.ApproachHint, Is.Not.Null.And.Not.Empty);
        for (int i = 0; i < bridge.Count; i++) Assert.That(bridge[i].y, Is.GreaterThan(30));
        Assert.That(!TrailSpan.Find(all, gem, new Vector3(x, 6, z), target).Active);
        Assert.That(!TrailSpan.Find(all, gem, start, new Vector3(tx, 6, tz)).Active);
    }

    [TestCase(49.34f, 34.55f, -35.57f, "east")]
    [TestCase(-55, 34.66f, -44, "west")]
    public void ARespawnChangesTheApproachToTheSameGuardian(float x, float y, float z, string side)
    {
        var trails = LoadTrails("Level3");
        Vector3 player = new(x, y, z);
        Vector3 boss = new(8.36f, 5.66f, -22.09f);
        var approach = TrailSpan.Find(trails, "M03", player, boss);
        Assert.That(approach.Active);
        Assert.That(approach.ApproachHint, Does.Contain(side));
        Assert.That(approach[0].y, Is.GreaterThan(30));
        Assert.That(approach[approach.Count - 1].y, Is.LessThan(10));
        Assert.That(approach.Estimate(player, boss), Is.GreaterThan(Vector3.Distance(player, boss)));
    }

    [Test]
    public void TwoKeyboardStepsAtTheWestAltarKeepMovingTowardsTheBridge()
    {
        // At this bend, switching straight from the entry to the far side
        // made alternating left/right key presses cancel one another out.
        var trails = LoadTrails("Level3");
        Vector3 target = new(-30.9f, 33, 13.6f);
        foreach (var x in new[] { -44.88f, -44.42f })
        {
            Vector3 player = new(x, 34.55f, -35.58f);
            var path = TrailSpan.Find(trails, "Purple Gem", player, target);
            Assert.That(path.TryGetTurn(MapViewport.Ground(player), MapViewport.Ground(target),
                path.Estimate(player, target), true, out Vector2 turn));
            Assert.That(turn.y, Is.GreaterThan(.5f), $"Heading at {player}");
        }
    }

    [TestCase("Level1")]
    [TestCase("Level2")]
    [TestCase("Level3")]
    public void EachAuthoredJumpIsVisibleOnlyAtItsOwnElevation(string region)
    {
        var all = LoadTrails(region);
        int count = 0;
        foreach (var trail in all)
        {
            if (trail.jumps == null) continue;
            foreach (var cue in trail.jumps)
            {
                var target = trail.points[trail.OutboundCount - 1];
                var point = trail.points[cue.waypoint - 1];
                TrailSpan.Find(all, trail.goal, point, target, out bool active);
                TrailSpan.Find(all, trail.goal, point + Vector3.up * 3, target, out bool above);
                TrailSpan.Find(all, trail.goal, point + Vector3.down * 3, target, out bool below);
                Assert.That(active && !above && !below, $"{trail.goal} #{cue.waypoint} at {point}");
                ++count;
            }
        }
        Assert.That(count, Is.Positive);
    }

    [Test]
    public void SecondSwitchbackApproachesTheOpeningBeforeHeadingUphill()
    {
        Vector3 player = new(168.61f, 71.52f, 203.39f);
        Vector3 camp = new(242, 121, 241);
        var path = TrailSpan.Find(LoadTrails("Level2"), "M02", player, camp);
        Assert.That(path.TryGetTurn(MapViewport.Ground(player), MapViewport.Ground(camp),
            path.Estimate(player, camp), true, out Vector2 turn));
        Assert.That(turn.x, Is.GreaterThan(.8f));
        Assert.That(turn.y, Is.LessThan(-.1f));
    }

    [Test]
    public void FirstArrivalOnThePierGuidesToChiefBeforeTheCamp()
    {
        var start = new Vector3(102.01f, 47.39f, 153.43f);
        var chief = new Vector3(106.04f, 48.13f, 189.86f);
        var path = TrailSpan.Find(LoadTrails("Level2"), "M02", start, chief);
        Assert.That(path.Active);
        Assert.That(path[1].x, Is.EqualTo(101.84f).Within(.01f));
        Assert.That(path.Estimate(start, chief), Is.InRange(35f, 41f));
        Assert.That(path[path.Count - 1], Is.EqualTo(chief));
    }

    [Test]
    public void TheBearingStaysOnThePierUntilBoardingIsInReach()
    {
        var player = new Vector3(101.84f, 47.36f, 158);
        var islander = new Vector3(99.72f, 48.8f, 44.96f);
        var path = TrailSpan.Find(LoadTrails("Level2"), "S23", player, islander);
        Assert.That(path.Active);
        var next = path.GuidancePoint(MapViewport.Ground(player), path.Estimate(player, islander));
        Assert.That(next.x, Is.EqualTo(101.84f).Within(.01f));
        Assert.That(next.y, Is.EqualTo(150.7f).Within(.01f));
    }

    [TestCase("Level1", "S12", 166.79f, 35.09f, 213.63f, 169.25f, 36, 212)]
    [TestCase("Level2", "S23", 105.64f, 47.05f, 187.69f, 99.72f, 48.8f, 44.96f)]
    [TestCase("Level2", "M02", 79.38f, 97.36f, 226.73f, 242, 121, 241)]
    [TestCase("Level3", "Yellow Gem", 23.84f, 4.76f, 102.28f, -24, 2, 33)]
    [TestCase("Level3", "Blue Gem", 27.15f, 31.44f, 2.92f, 51.3f, 34.6f, -36.9f)]
    [TestCase("Level3", "Blue Gem", 27.98f, 31.53f, 1.66f, 51.3f, 34.6f, -36.9f)]
    [TestCase("Level3", "Blue Gem", 38.65f, 33.26f, -30.77f, 51.3f, 34.6f, -36.9f)]
    public void TakeoffCueFollowsTheCurrentObjectiveAtSurveyedObstacles(
        string region, string goal, float x, float y, float z, float tx, float ty, float tz)
    {
        var trails = LoadTrails(region);
        TrailSpan.Find(trails, goal, new Vector3(x, y, z), new Vector3(tx, ty, tz), out bool jump);
        Assert.That(jump);
        TrailSpan.Find(trails, goal, new Vector3(x, y - 12, z), new Vector3(tx, ty, tz), out jump);
        Assert.That(!jump);
    }

    [Test]
    public void EastBridgeCueClearsAfterLandingBeforeTheBlueAltarJump()
    {
        var trails = LoadTrails("Level3");
        var player = new Vector3(27.48f, 31.57f, -4.54f);
        var altar = new Vector3(51.3f, 34.6f, -36.9f);
        var bridge = TrailSpan.Find(trails, "Blue Gem", player, altar, out bool cue);
        Assert.That(bridge.Active);
        Assert.That(cue, Is.False);
        Assert.That(bridge.GuidancePoint(MapViewport.Ground(player), bridge.Estimate(player, altar)).y,
            Is.LessThan(player.z));
    }

    // Locations reached by interacting with the page or NPC. The next marker
    // can be the same one seen before a detour, on the far side of a wall.
    [TestCase("Level1", "S12", 37.61f, 9.19f, 131.57f, 36.47f, 12.08f, 64.34f, "south")]
    [TestCase("Level1", "S12", 190.91f, 9.09f, 144.21f, 36.47f, 12.08f, 64.34f, "west")]
    [TestCase("Level1", "M01", 37.52f, 12.09f, 65.91f, 35.6f, 9.18f, 113.15f, "Chief")]
    [TestCase("Level1", "S11", 41.1f, 10.45f, 131.14f, 100.81f, 14.6f, 136.65f, "Herran")]
    [TestCase("Level2", "M02", 22.43f, 118.24f, 178.41f, 242, 121, 241, "ridge")]
    [TestCase("Level2", "S23", 37.27f, 47.85f, 63.48f, 233.59f, 50.6f, 220.81f, "boat")]
    public void TheNextObjectiveCanBeJoinedFromTheDetour(
        string region, string goal, float x, float y, float z, float tx, float ty, float tz, string hint)
    {
        var player = new Vector3(x, y, z);
        var target = new Vector3(tx, ty, tz);
        var path = TrailSpan.Find(LoadTrails(region), goal, player, target);
        Assert.That(path.Active);
        Assert.That(path.ApproachHint, Does.Contain(hint));
        Assert.That(path.Estimate(player, target), Is.GreaterThanOrEqualTo(Vector3.Distance(player, target)));
        Assert.That(Vector3.Distance(path[path.Count - 1], target), Is.LessThan(2));
    }

    [Test]
    public void PlantsBesideHerransTableDoNotUseTheRouteToHerran()
    {
        var lane = LoadTrails("Level1");
        var from = new Vector3(79, 13.2f, 135.5f);
        Assert.That(TrailSpan.Find(lane, "S11", from, new Vector3(100.81f, 14.6f, 136.65f)).Active);
        Assert.That(!TrailSpan.Find(lane, "S11", from, new Vector3(99.6f, 14.5f, 139.7f)).Active);
    }

    // Sample the routes at the obstruction, including the two approaches to
    // the same island boulder. The safe corridor is south of the rock or wall.
    [TestCase("Level1", "M01", 103, 14, 100.9f, 35.6f, 9.18f, 113.15f, 99.6f)]
    [TestCase("Level2", "M02", 188, 117.7f, 245.5f, 242, 121, 241, 244.6f)]
    [TestCase("Level3", "Yellow Gem", 90, 3.5f, 33, -24, 2, 33, 31.4f)]
    [TestCase("Level3", "Story5", 90, 3.5f, 33, 75, 2, 74, 31.4f)]
    public void ProjectedRouteClearsTheObstruction(string region, string goal, float x, float y,
        float z, float tx, float ty, float tz, float clearanceZ)
    {
        var path = TrailSpan.Find(LoadTrails(region), goal, new Vector3(x, y, z), new Vector3(tx, ty, tz));
        Assert.That(path.Active);
        Assert.That(path[0].z, Is.LessThan(clearanceZ));
    }

    // Terrain trees can be absent from a preview scene's overlap queries.
    // These trunks bracket the first walk west from Home. Leave space for
    // the character capsule and the lateral drift of eight-way movement.
    [TestCase(137.54f, 103.55f)]
    [TestCase(130.88f, 99.25f)]
    [TestCase(124.58f, 99.14f)]
    [TestCase(117.26f, 103.12f)]
    [TestCase(115.53f, 99.60f)]
    [TestCase(110.59f, 98.91f)]
    public void OpeningLaneLeavesClearanceBesideSpruceTrunks(float x, float z)
    {
        var trunk = new Vector3(x, 14, z);
        var path = TrailSpan.Find(LoadTrails("Level1"), "M01", trunk, new Vector3(35.60f, 9.18f, 113.15f));
        Assert.That(path.Active, Is.True);
        float clearance = Vector2.Distance(MapViewport.Ground(path[0]), MapViewport.Ground(trunk));
        Assert.That(clearance, Is.InRange(1.6f, 3f));
    }

    [TestCase(47.95f, 131.45f)]
    [TestCase(56.06f, 132.61f)]
    [TestCase(62.48f, 131.30f)]
    [TestCase(65.35f, 131.70f)]
    public void LeavingPageOneForHerranGoesSouthOfTheGrove(float x, float z)
    {
        var trunk = new Vector3(x, 13, z);
        var path = TrailSpan.Find(LoadTrails("Level1"), "S11", trunk, new Vector3(100.81f, 14.6f, 136.65f));
        Assert.That(path.Active, Is.True);
        Assert.That(path[0].z, Is.LessThan(z - 1.5f));
    }

    private static MapTrail[] LoadTrails(string region)
    {
        var atlas = AssetDatabase.LoadAssetAtPath<ScriptableObject>($"Assets/Maps/{region}.asset");
        Assert.That(atlas, Is.Not.Null);
        // The runtime atlas is in Assembly-CSharp. Read its serialized list here
        // so the test assembly only needs the shared spatial assembly.
        using var data = new SerializedObject(atlas);
        var routes = data.FindProperty("trails");
        Assert.That(routes, Is.Not.Null);
        Assert.That(routes.arraySize, Is.Positive);
        var trails = new MapTrail[routes.arraySize];
        for (int i = 0; i < trails.Length; i++)
        {
            trails[i] = (MapTrail)routes.GetArrayElementAtIndex(i).boxedValue;
            Assert.That(trails[i].OutboundCount, Is.InRange(2, trails[i].points.Length));
        }

        return trails;
    }

    private static void CheckApproach(MapTrail[] all, MapTrail trail, bool returning)
    {
        // Accumulate the known length from the destination towards the start,
        // independently of the runtime search for the closest segment.
        var path = trail.points;
        int destination = returning ? 0 : trail.OutboundCount - 1;
        int start = returning ? path.Length - 1 : 0;
        int step = returning ? 1 : -1;
        var target = path[destination];
        float remaining = 0;
        for (int i = destination; i != start; i += step)
        {
            var a = path[i];
            var b = path[i + step];
            float length = Vector3.Distance(a, b);
            int count = Mathf.Max(1, Mathf.CeilToInt(length / .25f));
            for (int j = 1; j <= count; j++)
            {
                float t = (float)j / count;
                var player = Vector3.Lerp(a, b, t);
                // Near a live objective the HUD intentionally drops the survey.
                if (Vector3.Distance(player, target) < trail.ArrivalRadius) continue;
                var span = TrailSpan.Find(all, trail.goal, player, target);
                float expected = remaining + t * length;
                float actual = span.Estimate(player, target);
                if (!span.Active || !float.IsFinite(actual) || Mathf.Abs(actual - expected) > .01f)
                    Assert.Fail($"{trail.goal} at {player}, returning={returning}, segment {i}. " +
                                $"Expected {expected:F3} m, got {actual:F3} m, active={span.Active}.");
            }
            remaining += length;
        }
    }
}
