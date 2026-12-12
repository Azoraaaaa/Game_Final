using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

// CinemachineBrain writes the final camera transform at order 100. Sample it
// afterwards so the compass, view cone and camera agree on the rendered frame.
[DefaultExecutionOrder(200)]
public class MapController : MonoBehaviour
{
    public GameObject mapUI;
    public Transform locationsContainer;
    [SerializeField] private MapAtlas atlas;
    [SerializeField] private MiniMapController miniMapPrefab;
    [SerializeField] private RectTransform miniMapHost;
    private MiniMapController miniMap;
    private MapNavigation navigation;
    private WorldMapView world;
    private bool isMapOpen;

    // Enabled maps, so other scripts can ask about a level's big map without searching the scene every frame.
    private static readonly List<MapController> enabledMaps = new List<MapController>();

    void OnEnable()
    {
        enabledMaps.Add(this);
        navigation?.ObserveDefeats();
    }

    void OnDisable()
    {
        // Release both panels if this controller is disabled independently. During
        // scene teardown do not reactivate or toggle objects being destroyed.
        if (isMapOpen)
        {
            isMapOpen = false;
            if (gameObject.scene.isLoaded && mapUI != null && mapUI.activeSelf) mapUI.SetActive(false);
            UIController.instance?.PanelChanged(mapUI, false);
        }
        if (gameObject.scene.isLoaded && miniMap != null) miniMap.Show(false);
        navigation?.Dispose();
        enabledMaps.Remove(this);
    }

    void Start()
    {
        var source = mapUI != null ? mapUI.GetComponentInChildren<QuestMapMarkers>(true) : null;
        if (mapUI != null) mapUI.SetActive(false);
        if (source == null || atlas == null || atlas.lower == null || atlas.symbols == null ||
            miniMapPrefab == null || miniMapHost == null || locationsContainer == null)
        {
            Debug.LogError($"Map setup is incomplete in {gameObject.scene.name}.", this);
            enabled = false;
            return;
        }
        navigation = new MapNavigation(atlas, source, locationsContainer);
        miniMap = Instantiate(miniMapPrefab, miniMapHost, false);
        // Instantiation can precede the first LateUpdate by an input tick.
        // Keep the compass and jump cue hidden until the first real sample.
        miniMap.gameObject.SetActive(false);
        miniMap.Initialize(navigation);
        world = new WorldMapView(this, navigation, (RectTransform)mapUI.transform);
    }

    private void LateUpdate()
    {
        var player = PlayerController.instance;
        bool present = player != null && player.isActiveAndEnabled && player.gameObject.scene == gameObject.scene;
        bool showHud = present && !isMapOpen && !PlayerController.ControlLocked;
        miniMap.Show(showHud);
        if (!present) return;
        if (!showHud && !IsOnTop)
        {
            // A boss kill can finish the quest and hide the entire HUD in one frame.
            if (navigation.Pending) navigation.Refresh(player.transform.position);
            else if (!isMapOpen && !mapUI.activeSelf) world.Prepare(player);
            return;
        }

        navigation.Refresh(player.transform.position);
        if (showHud) miniMap.Render(player);
        else world.Render(player);
    }

    void Update()
    {
        // M opens and closes the big map. Like Tab, U and Esc, it is read through the Input System.
        var kb = Keyboard.current;
        if (kb == null) return;
        if (kb.mKey.wasPressedThisFrame) OnMapKey();
        else if (!isMapOpen && kb.nKey.wasPressedThisFrame && CanOpenMap) navigation.ToggleOrientation();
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

    // UIController owns pause and cursor state. Wait for this scene's UI binding and for
    // scripted movement to finish. Aboard a boat the character capsule is disabled,
    // but the player can still open the chart to plan the crossing.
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
            if (p == null || !p.isActiveAndEnabled || p.gameObject.scene != gameObject.scene) return false;
            return p.IsAboard || (!p.IsClimbing && p.TryGetComponent<CharacterController>(out var cc) && cc.enabled);
        }
    }

    // The map joins the panel list before its locations refresh, so M and Esc can close it even if refreshing fails.
    private void OpenMap()
    {
        isMapOpen = true;
        mapUI.SetActive(true);
        UIController.instance.PanelChanged(mapUI, true);
        RefreshNearTeleporter();
        var player = PlayerController.instance;
        navigation.Refresh(player.transform.position, true);
        world.Open(player);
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
        foreach (var trigger in navigation.Triggers)
        {
            if (trigger == null || !trigger.gameObject.activeInHierarchy ||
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
}
