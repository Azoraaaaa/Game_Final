using Game.Maps;
using NUnit.Framework;
using UnityEngine;

public sealed class MapTrailTests
{
    private readonly MapTrail road = new()
    {
        goal = "Gather",
        joinRadius = 5,
        targetRadius = 7,
        reversible = true,
        points = new[] { Vector3.zero, new Vector3(0, 0, 20), new Vector3(40, 0, 20) }
    };

    [Test]
    public void JoinAtTheNearestSegmentAndFollowTheBend()
    {
        var route = TrailSpan.Find(new[] { road }, "Gather", new Vector3(1, 0, 12), new Vector3(39, 0, 22));
        Assert.That(route.Count, Is.EqualTo(3));
        Assert.That(route[0], Is.EqualTo(new Vector3(0, 0, 12)));
        Assert.That(route.LookAhead(13), Is.EqualTo(new Vector2(5, 20)));
        Assert.That(route.LookAhead(100), Is.EqualTo(new Vector2(40, 20)));
    }

    [Test]
    public void EstimateIncludesTurnsAndOffsetsFromTheSurvey()
    {
        var player = new Vector3(1, 0, 12);
        var target = new Vector3(40, 0, 22);
        var route = TrailSpan.Find(new[] { road }, "Gather", player, target);
        Assert.That(route.Estimate(player, target), Is.EqualTo(1 + 8 + 40 + 2).Within(.001f));
        Assert.That(default(TrailSpan).Estimate(player, target), Is.EqualTo(Vector3.Distance(player, target)));
    }

    [Test]
    public void MapSpacingIgnoresElevationButDistanceAccountsForTheClimb()
    {
        var trek = new MapTrail
        {
            goal = "Ridge",
            points = new[] { Vector3.zero, new Vector3(0, 12, 5), new Vector3(15, 12, 5) }
        };
        var route = TrailSpan.Find(new[] { trek }, trek.goal, Vector3.zero, trek.points[2]);
        Assert.That(route.GroundLength(), Is.EqualTo(20).Within(.001f));
        Assert.That(route.Estimate(Vector3.zero, trek.points[2]), Is.EqualTo(28).Within(.001f));
        Assert.That(default(TrailSpan).GroundLength(), Is.EqualTo(0));
    }

    [Test]
    public void APatrolStopsAtTheGateButReturnsFromInsideTheCamp()
    {
        var start = Vector3.zero;
        var gate = new Vector3(0, 0, 80);
        var camp = new Vector3(30, 0, 80);
        var patrol = new MapTrail
        {
            goal = "Camp", reversible = true, returnOnlyTail = 1, targetRadius = 35,
            points = new[] { start, gate, camp }
        };
        var trails = new[] { patrol };
        var up = TrailSpan.Find(trails, patrol.goal, start, camp);
        Assert.That(up.Count, Is.EqualTo(2));
        Assert.That(up[1], Is.EqualTo(gate));
        var down = TrailSpan.Find(trails, patrol.goal, camp, start);
        Assert.That(down.Count, Is.EqualTo(3));
        Assert.That(down[1], Is.EqualTo(gate));
        Assert.That(down[2], Is.EqualTo(start));
        patrol.returnOnlyTail = 3;
        Assert.That(!TrailSpan.Find(trails, patrol.goal, camp, start).Active);
    }

    [Test]
    public void TheReturnTripDoesNotMutateTheAsset()
    {
        var route = TrailSpan.Find(new[] { road }, "Gather", new Vector3(12, 0, 20), Vector3.zero);
        Assert.That(route.Count, Is.EqualTo(3));
        Assert.That(route[2], Is.EqualTo(Vector3.zero));
        Assert.That(route.LookAhead(20), Is.EqualTo(new Vector2(0, 12)));
        Assert.That(road.points[0], Is.EqualTo(Vector3.zero));
        road.reversible = false;
        Assert.That(!TrailSpan.Find(new[] { road }, "Gather", new Vector3(12, 0, 20), Vector3.zero).Active);
        road.reversible = true;
    }

    [TestCase(0, 65, 12)] // camp above the channel
    [TestCase(7, 0, 6)]   // left the road
    [TestCase(37, 0, 21)] // already within sight
    public void OnlyGuideNearTheSurveyedCorridor(float x, float y, float z)
    {
        var route = TrailSpan.Find(new[] { road }, "Gather", new Vector3(x, y, z), road.points[2]);
        Assert.That(!route.Active);
    }

    [Test]
    public void CompassGraduallyStartsTheNextLegNearSharpCorners()
    {
        var trails = new[] { road };
        var before = TrailSpan.Find(trails, road.goal, new Vector3(0, 0, 12), road.points[2]);
        Assert.That(before.GuidancePoint(new Vector2(0, 12), 48), Is.EqualTo(new Vector2(0, 20)));
        var corner = TrailSpan.Find(trails, road.goal, new Vector3(0, 0, 19), road.points[2]);
        Assert.That(corner.GuidancePoint(new Vector2(0, 19), 41), Is.EqualTo(new Vector2(1.5f, 20)));
    }

    [Test]
    public void BearingShortensTheLeadAsThePlayerLeavesTheCenterLine()
    {
        var path = new[] { road };
        var onLine = TrailSpan.Find(path, road.goal, Vector3.zero, road.points[2]);
        var onEdge = TrailSpan.Find(path, road.goal, new Vector3(1, 0, 0), road.points[2]);
        Assert.That(onLine.GuidancePoint(Vector2.zero, 60).y, Is.EqualTo(14));
        Vector2 aim = onEdge.GuidancePoint(Vector2.right, 61);
        Assert.That(aim.x, Is.EqualTo(0));
        Assert.That(aim.y, Is.InRange(2f, 3f));
    }

    [Test]
    public void TakeoffCueWorksInsideTheArrivalRadiusAndOnlyOnApproach()
    {
        var bridge = new MapTrail
        {
            goal = "Altar", reversible = true, targetRadius = 6,
            points = new[] { Vector3.zero, new Vector3(0, 0, 16), new Vector3(0, 1, 20) },
            jumps = new[] { new MapTrail.Jump { waypoint = 2, radius = 3 } }
        };
        var all = new[] { bridge };
        bool Cue(Vector3 player, Vector3 goal)
        {
            TrailSpan.Find(all, bridge.goal, player, goal, out bool jump);
            return jump;
        }
        Vector3 end = bridge.points[2], start = bridge.points[0], step = bridge.points[1];
        var near = TrailSpan.Find(all, bridge.goal, step, end, out bool prompt);
        Assert.That(!near.Active && prompt);
        Assert.That(Cue(step - Vector3.forward * 2, end));
        Assert.That(!Cue(step, start));
        Assert.That(!Cue(step + Vector3.forward, end));
        Assert.That(!Cue(step + 3 * Vector3.up, end));
        Assert.That(!Cue(step, end + Vector3.right * 20));
        Assert.That(!Cue(step - 4 * Vector3.forward, end));
    }

    [Test]
    public void NarrowApproachKeepsTheTurnWhenThePageIsBehindAWall()
    {
        var player = new Vector3(0, 0, 16);
        var target = new Vector3(4, 0, 20);
        var page = new MapTrail { goal = road.goal, points = new[] { road.points[0], road.points[1], target } };
        var trails = new[] { page };
        Assert.That(!TrailSpan.Find(trails, road.goal, player, target).Active);
        page.narrowApproach = true;
        var route = TrailSpan.Find(trails, road.goal, player, target);
        Assert.That(route.Active && route.CloseTurn(8));
        Assert.That(route.Estimate(player, target), Is.EqualTo(8f));
        Assert.That(route.GuidancePoint(new Vector2(0, 16), 8), Is.EqualTo(new Vector2(0, 18)));
        Assert.That(!TrailSpan.Find(trails, road.goal, new Vector3(3, 0, 20), target).Active);
    }

    [Test]
    public void OffRoutePlayerIsDirectedBackToTheCorridor()
    {
        var wide = new MapTrail { goal = road.goal, joinRadius = 12, points = road.points };
        var start = new Vector3(-8, 0, 12);
        var route = TrailSpan.Find(new[] { wide }, road.goal, start, road.points[2]);
        Assert.That(route.GuidancePoint(new Vector2(-8, 12), 56), Is.EqualTo(new Vector2(0, 12)));
    }

    [Test]
    public void NearbyGoalAcrossAGapDoesNotCancelTheTurnOntoABridge()
    {
        var player = new Vector3(0, 0, 11);
        var goal = new Vector3(12, 0, 20);
        var bridge = new MapTrail { goal = road.goal, points = new[] { road.points[0], road.points[1], goal } };
        var route = TrailSpan.Find(new[] { bridge }, road.goal, player, goal);
        Assert.That(route.TryGetTurn(MapViewport.Ground(player), MapViewport.Ground(goal), 21, false, out var turn));
        Assert.That(turn, Is.EqualTo(Vector2.up));
        var straight = TrailSpan.Find(new[] { bridge }, road.goal, road.points[1], goal);
        Assert.That(!straight.TryGetTurn(new Vector2(0, 20), new Vector2(12, 20), 12, false, out _));
        Assert.That(!default(TrailSpan).TryGetTurn(Vector2.zero, Vector2.up, 80, true, out _));
    }

    [Test]
    public void RejectMismatchedQuestAndChangedDeliveryPoint()
    {
        Assert.That(!TrailSpan.Find(new[] { road }, "Pin", Vector3.zero, road.points[2]).Active);
        Assert.That(!TrailSpan.Find(new[] { road }, "Gather", Vector3.zero, new Vector3(40, 0, -20)).Active);
        Assert.That(!TrailSpan.Find(null, "Gather", Vector3.zero, road.points[2]).Active);
    }

    [Test]
    public void SkipDegeneratePointsAndChooseNearestApproach()
    {
        var bypass = new MapTrail
        {
            goal = "Gather",
            points = new[] { new Vector3(3, 0, 0), new Vector3(3, 0, 0), new Vector3(40, 0, 20) }
        };
        var route = TrailSpan.Find(new[] { null, road, bypass }, "Gather", new Vector3(3, 0, 0), road.points[2]);
        Assert.That(route.Count, Is.EqualTo(2));
        Assert.That(route[0], Is.EqualTo(new Vector3(3, 0, 0)));
        Assert.That(route.LookAhead(2).x, Is.GreaterThan(3));
    }
}
