
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

public class MapController : MonoBehaviour
{
    public GameObject mapUI; // 指向你的大地图UI面板
    public Transform locationsContainer; // 指向地图上所有地点的父物体
    private bool isMapOpen = false;

    // Enabled maps, so other scripts can ask about a level's big map without searching the scene every frame.
    private static readonly List<MapController> enabledMaps = new List<MapController>();

    void OnEnable() => enabledMaps.Add(this);

    void OnDisable()
    {
        // An open map leaves the panel list without SetActive: when the scene unloads, its objects are being destroyed.
        // UIController may be disabled before or after this. Either way the panel list ends up empty and time runs
        // again, because UIController clears its panels and restores the time scale when it is disabled.
        if (isMapOpen)
        {
            isMapOpen = false;
            UIController.instance?.PanelChanged(mapUI, false);
        }
        enabledMaps.Remove(this);
    }

    void Start()
    {
        if (mapUI == null)
        {
            Debug.LogError("Map UI is not assigned in the MapController.");
            return;
        }
        mapUI.SetActive(false); // 游戏开始时默认关闭地图
    }

    void Update()
    {
        // M opens and closes the big map. Like Tab, U and Esc, it is read through the Input System.
        var kb = Keyboard.current;
        if (kb != null && kb.mKey.wasPressedThisFrame) OnMapKey();
    }

    private void OnMapKey()
    {
        if (isMapOpen)
        {
            var ui = UIController.instance;
            // Only the map on top closes; under the bag or the story screen M waits. A map that has left the
            // panel list (it should not) still closes.
            if (ui == null || !UIController.MenuOpen || ui.IsTopPanel(mapUI)) CloseMap();
            return;
        }
        if (CanOpenMap) OpenMap();
    }

    // The open map is a panel in UIController's list: the game pauses, the pointer is free for the teleport buttons
    // and the player is held. So it opens only from plain exploring, on foot or aboard: not over a menu or the pause,
    // nor in a cinematic, a lesson, a conversation or any Timeline still playing (a conversation's starts before its
    // dialogue box opens). The level's UI must be bound, or PanelChanged would leave the map off the list.
    // Climbing and the end of a landing switch the CharacterController off and move the body themselves; a teleport
    // made then would be undone when they carry on, so the map waits. Aboard the controller is always off.
    private bool CanOpenMap
    {
        get
        {
            var ui = UIController.instance;
            if (mapUI == null || ui == null || !ui.IsBoundTo(gameObject.scene) || Time.timeScale <= 0f ||
                PlayerController.ControlLocked) return false;
            var timelines = TimelineManager.Instance;
            if (timelines != null && timelines.IsPlayingTimeline) return false;
            var p = PlayerController.instance;
            return p == null || p.IsAboard || (p.TryGetComponent<CharacterController>(out var cc) && cc.enabled);
        }
    }

    // The map joins the panel list before its locations refresh, so M and Esc can close it even if refreshing fails.
    private void OpenMap()
    {
        isMapOpen = true;
        mapUI.SetActive(true);
        UIController.instance.PanelChanged(mapUI, true);
        RefreshNearTeleporter();
        UpdateMapLocations();
    }

    // The near-teleporter flag is cleared only by walking out of a teleporter, so a teleport, a respawn or boarding
    // can leave it set. Where the player stands when the map opens decides it instead; the open map pauses the game,
    // so it cannot change until the map closes. A disabled LocationTrigger still counts, as its trigger messages do.
    // Aboard the CharacterController is off, so the player is never inside one.
    private void RefreshNearTeleporter()
    {
        var game = GameManager.Instance;
        var player = PlayerController.instance;
        if (game == null || player == null) return;
        bool near = false;
        foreach (var trigger in FindObjectsByType<LocationTrigger>(FindObjectsInactive.Exclude))
        {
            if (trigger.gameObject.scene != player.gameObject.scene ||
                !trigger.TryGetComponent<Collider>(out var zone) || !WorldInteraction.StillInside(zone, player)) continue;
            near = true;
            break;
        }
        game.isNearTeleporter = near;
    }

    // Whether a big map of the scene is on screen, however it was opened or closed: M, CloseMap, a cinematic or SetActive.
    internal static bool IsOpenIn(Scene scene)
    {
        foreach (var map in enabledMaps)
            if (map.gameObject.scene == scene && map.mapUI != null && map.mapUI.activeInHierarchy) return true;
        return false;
    }

    // The map is open and nothing has been opened over it.
    internal bool IsOnTop => isMapOpen && UIController.instance != null && UIController.instance.IsTopPanel(mapUI);

    // The map whose panel holds this transform. In all three levels MapController sits at the scene root, not
    // above the locations, so GetComponentInParent would not find it.
    internal static MapController Holding(Transform t)
    {
        foreach (var map in enabledMaps)
            if (map.mapUI != null && t.IsChildOf(map.mapUI.transform)) return map;
        return null;
    }

    // Esc on the top panel: a big map closes. Returns false when the panel is not a big map.
    internal static bool TryCloseFrom(GameObject panel)
    {
        if (panel == null) return false;
        foreach (var map in enabledMaps)
        {
            if (map.mapUI != panel) continue;
            map.CloseMap();
            return true;
        }
        return false;
    }

    // Closes the big map and takes it off the panel list, so time runs and the pointer locks again.
    // Safe to call again: a map that is not on the list is ignored there.
    public void CloseMap()
    {
        isMapOpen = false;
        if (mapUI == null) return;
        mapUI.SetActive(false);
        UIController.instance?.PanelChanged(mapUI, false);
    }

    public void UpdateMapLocations()
    {
        if (locationsContainer == null)
        {
            Debug.LogError("Locations container is not assigned in the MapController.");
            return;
        }

        foreach (Transform location in locationsContainer)
        {
            MapLocation mapLocation = location.GetComponent<MapLocation>();
            if (mapLocation != null)
            {
                bool isDiscovered = GameManager.Instance.discoveredLocations.Contains(mapLocation.locationID);
                mapLocation.SetDiscovered(isDiscovered);
            }
        }
    }
} 