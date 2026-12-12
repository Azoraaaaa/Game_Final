using System;
using System.Collections.Generic;
using Game.Maps;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.SceneManagement;

// The order also indexes the symbol sheet, left to right from the top row.
internal enum MapSymbol
{
    Player, Quest, Side, Item, Page, Guard, Gate, Locked,
    Pin, Boat, Enemy, Gem, Rim, Focus, Higher, Lower,
    North, Compass, Ring, Cone, Plus, Minus, Locate, Close,
    Scroll, Drag, RightClick, Layers, Rosette, Border, Check, PinLine
}

internal readonly struct MapGoal
{
    public readonly string Key;
    public readonly string Caption;
    public readonly Transform Target;
    public readonly MapSymbol Symbol;
    public readonly int Rank;
    public readonly Sprite Art;
    private readonly Vector3 point;
    public bool IsPin => Symbol == MapSymbol.Pin;
    public bool Valid => IsPin || (Target != null && Target.gameObject.activeInHierarchy);
    public Vector3 Position => Target != null ? Target.position : point;

    public int DistanceFrom(Vector3 from)
    {
        Vector3 delta = Position - from;
        // A hand-placed pin has a floor, but no sampled world altitude.
        return Mathf.RoundToInt(IsPin ? MapViewport.Ground(delta).magnitude : delta.magnitude);
    }

    public MapGoal(string key, string caption, Transform target, MapSymbol symbol, int rank = 0, Sprite art = null)
    {
        Key = key;
        Caption = caption;
        Target = target;
        Symbol = symbol;
        Rank = rank;
        Art = art;
        point = default;
    }

    public MapGoal(Vector2 at, float height) : this("pin", "My pin", null, MapSymbol.Pin, 5) =>
        point = new Vector3(at.x, height, at.y);
}

// One scene, one selection. The HUD and atlas are consumers of this state. No unlocked
// flags, inventory copies or independent mission progress live on the map.
internal sealed class MapNavigation : IDisposable
{
    private static readonly ProfilerMarker RefreshGoals = new("Maps.RefreshGoals");
    public readonly MapAtlas Atlas;
    public readonly MapLocation[] Stations;
    public readonly LocationTrigger[] Triggers;
    public readonly EnemyHealthController[] Enemies;
    public readonly Boat[] Boats;
    public readonly List<MapGoal> Goals = new(8);
    public MapGoal Tracked { get; private set; }
    public TrailSpan Trail { get; private set; }
    public int TrailMetres { get; private set; }
    public bool JumpAhead { get; private set; }
    // A collected page may be destroyed without a quest or bag event. Never
    // keep the old route alive while waiting for the next proximity query.
    public bool Pending => dirty || (Tracked.Key != null && !Tracked.Valid);
    public MapGoal Pin { get; private set; }
    public int Revision { get; private set; }
    public Level3QuestGuide Guide => source.Guide;
    public QuestManager Quests => quests;
    public int InBag(string key) => bag != null ? bag.GetItemCount(key) : 0;
    public bool HasPin => Pin.IsPin;
    private const string CameraUpKey = "map.cameraUp";
    public bool CameraUp { get; private set; } = PlayerPrefs.GetInt(CameraUpKey, 0) == 1;
    public bool RevealPages { get; private set; }
    public int RemainingPages { get; private set; }
    public int PageCount => pages.Length;
    public bool Manual => followPin || selectedPage != null || selected != null;

    private readonly QuestMapMarkers source;
    private readonly Scene scene;
    private readonly (StoryPagePickup Page, MapGoal Goal)[] pages;
    private readonly List<MapGoal> next = new(8);
    private QuestManager quests;
    private InventoryController bag;
    private string selected;
    private string selectedPage;
    private string lastAutomatic;
    private bool followPin;
    private float nextSample;
    private Vector3 routeSample;
    private bool dirty = true;
    private int defeatFrame = -1;

    public MapNavigation(MapAtlas atlas, QuestMapMarkers source, Transform locations)
    {
        this.source = source;
        Atlas = atlas;
        scene = source.gameObject.scene;
        Stations = locations.GetComponentsInChildren<MapLocation>(true);
        Triggers = SceneObjects<LocationTrigger>();
        Enemies = SceneObjects<EnemyHealthController>();
        ObserveDefeats();
        Boats = SceneObjects<Boat>();
        var pickups = Guide == null ? SceneObjects<StoryPagePickup>() : Array.Empty<StoryPagePickup>();
        Array.Sort(pickups, (a, b) => a.PageNumber.CompareTo(b.PageNumber));
        pages = Array.ConvertAll(pickups, page => (page, new MapGoal($"Story{page.PageNumber}",
            $"Page {page.PageNumber}", page.transform, MapSymbol.Page, 4)));
        foreach (var place in Stations)
        {
            foreach (var trigger in Triggers)
                if (place.locationID == trigger.locationID)
                {
                    place.Bind(trigger, Atlas.PlaceName(place.locationID));
                    break;
                }
            if (place.Anchor == null)
                Debug.LogWarning($"Map: no discovery trigger for '{place.locationID}' in {scene.name}.", place);
        }
    }

    private T[] SceneObjects<T>() where T : Component =>
        Array.FindAll(UnityEngine.Object.FindObjectsByType<T>(FindObjectsInactive.Include), c => c.gameObject.scene == scene);

    public void ObserveDefeats()
    {
        foreach (var enemy in Enemies)
            if (enemy != null) enemy.Died += OnEnemyDied;
        dirty = true;
    }

    public void Dispose()
    {
        foreach (var enemy in Enemies)
            if (enemy != null) enemy.Died -= OnEnemyDied;
        Follow(null, null);
    }

    private void OnEnemyDied()
    {
        dirty = true;
        defeatFrame = Time.frameCount;
    }

    private void Follow(QuestManager manager, InventoryController inventory)
    {
        if (quests != manager)
        {
            if (quests != null) quests.StatusChanged -= OnQuestChanged;
            quests = manager;
            if (quests != null) quests.StatusChanged += OnQuestChanged;
            dirty = true;
        }
        if (bag != inventory)
        {
            if (bag != null) bag.ItemsChanged -= OnBagChanged;
            bag = inventory;
            if (bag != null) bag.ItemsChanged += OnBagChanged;
            dirty = true;
        }
    }

    private void OnQuestChanged(string id, QuestStatus status) => dirty = true;
    private void OnBagChanged() => dirty = true;

    public void Track(MapGoal goal)
    {
        // Page and pin detours can nest. Keep the underlying mission, even
        // when a different page replaces the current one before collection.
        followPin = goal.IsPin;
        if (!followPin)
        {
            selectedPage = goal.Symbol == MapSymbol.Page ? goal.Key : null;
            if (selectedPage == null) selected = goal.Key;
        }
        dirty = true;
    }

    public void ToggleOrientation()
    {
        CameraUp = !CameraUp;
        PlayerPrefs.SetInt(CameraUpKey, CameraUp ? 1 : 0);
        Revision++;
    }

    public void TogglePageHints()
    {
        // Players can ask for missing pages without spoiling the default route.
        // Returning to nearby hints still respects a manually selected page.
        RevealPages = !RevealPages;
        dirty = true;
    }

    public void PlacePin(Vector2 point, bool upper)
    {
        if (!Atlas.bounds.Contains(point)) return;
        Pin = new MapGoal(point, Atlas.splitHeight + (upper ? 1 : -1));
        Track(Pin);
    }

    public void ClearPin()
    {
        followPin = false;
        Pin = default;
        dirty = true;
    }

    // A dropped object registers after the inventory event. Sample in LateUpdate, never
    // from the event itself. Use the gameplay clock for the periodic proximity
    // query. While paused, user actions and change events still invalidate it.
    public void Refresh(Vector3 from, bool force = false)
    {
        var manager = QuestManager.Instance;
        Follow(manager != null && manager.gameObject.scene == scene ? manager : null, InventoryController.instance);
        if (!force && !Pending && Time.time < nextSample)
        {
            // A step can pass the entrance to a turn between two goal queries.
            // Reproject only the chosen route, without polling gameplay again.
            if ((Trail.Active || JumpAhead) && (from - routeSample).sqrMagnitude > .35f * .35f)
                UpdateRoute(from);
            return;
        }
        using var sample = RefreshGoals.Auto();
        nextSample = Time.time + .25f;
        next.Clear();
        source.Resolve(next, quests, bag, from);
        int remaining = 0;
        foreach (var (page, goal) in pages)
        {
            if (page == null || !page.CanCollect) continue;
            ++remaining;
            if (RevealPages || (goal.Position - from).sqrMagnitude < 24 * 24 || selectedPage == goal.Key) next.Add(goal);
        }
        if (RemainingPages != remaining) dirty = true;
        RemainingPages = remaining;
        if (HasPin)
        {
            if (!UIController.MenuOpen && Atlas.Upstairs(from.y) == Atlas.Upstairs(Pin.Position.y) &&
                MapViewport.Ground(Pin.Position - from).sqrMagnitude <= 2.5f * 2.5f)
                ClearPin();
            else next.Add(Pin);
        }

        bool changed = force || dirty || Goals.Count != next.Count;
        if (!changed)
            for (int i = 0; i < Goals.Count; i++)
            {
                var a = Goals[i];
                var b = next[i];
                if (a.Key != b.Key || a.Caption != b.Caption || a.Target != b.Target || a.Rank != b.Rank ||
                    a.Symbol != b.Symbol || a.Art != b.Art) { changed = true; break; }
            }
        Goals.Clear();
        Goals.AddRange(next);
        string previous = Tracked.Key;
        Tracked = Choose(from);
        UpdateRoute(from);
        if (changed || previous != Tracked.Key) Revision++;
        // A death can follow this frame's cached Level3QuestGuide.Refresh.
        // Resolve once more next frame, after the guard's drop has registered.
        dirty = Guide != null && defeatFrame == Time.frameCount;
    }

    private void UpdateRoute(Vector3 from)
    {
        routeSample = from;
        bool jump = false;
        Trail = Tracked.Valid && !Tracked.IsPin
            ? TrailSpan.Find(Atlas.trails, Tracked.Key, from, Tracked.Position, out jump) : default;
        JumpAhead = jump;
        TrailMetres = Trail.Active ? Mathf.RoundToInt(Trail.Estimate(from, Tracked.Position)) : 0;
    }

    private MapGoal Choose(Vector3 from)
    {
        if (followPin && HasPin) return Pin;
        if (selectedPage != null)
        {
            foreach (var goal in Goals)
                if (goal.Key == selectedPage && goal.Valid) return goal;
            selectedPage = null;
        }
        MapGoal best = default;
        float distance = float.PositiveInfinity;
        foreach (var goal in Goals)
        {
            if (!goal.Valid) continue;
            // A selection follows the quest/gem ID from speaker to pickup and back.
            if (selected == goal.Key) return goal;
            if (goal.Rank > best.Rank && best.Valid) continue;
            // A small hysteresis keeps equidistant targets from swapping every step.
            float d = Vector3.Distance(goal.Position, from) - (lastAutomatic == goal.Key ? 5f : 0);
            if (best.Valid && goal.Rank == best.Rank && d >= distance) continue;
            best = goal;
            distance = d;
        }
        selected = null;
        lastAutomatic = best.Key;
        return best;
    }
}
