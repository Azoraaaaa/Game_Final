
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class MapController : MonoBehaviour
{
    public GameObject mapUI; // 指向你的大地图UI面板
    public Transform locationsContainer; // 指向地图上所有地点的父物体
    private bool isMapOpen = false;

    // Enabled maps, so other scripts can ask about a level's big map without searching the scene every frame.
    private static readonly List<MapController> enabledMaps = new List<MapController>();

    void OnEnable() => enabledMaps.Add(this);
    void OnDisable() => enabledMaps.Remove(this);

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
        // 按下M键打开/关闭大地图
        if (Input.GetKeyDown(KeyCode.M) && CanToggleMap)
        {
            isMapOpen = !isMapOpen;
            mapUI.SetActive(isMapOpen);

            if (isMapOpen)
            {
                UpdateMapLocations();
            }
        }
    }

    // Cinematics, menus and the pause leave the big map as it is.
    internal static bool CanToggleMap => !UIController.BlocksGameplayInput && Time.timeScale > 0f;

    // Whether a big map of the scene is on screen, however it was opened or closed: M, CloseMap, a cinematic or SetActive.
    internal static bool IsOpenIn(Scene scene)
    {
        foreach (var map in enabledMaps)
            if (map.gameObject.scene == scene && map.mapUI != null && map.mapUI.activeInHierarchy) return true;
        return false;
    }

    // Closes the big map and keeps the M key's state in step.
    public void CloseMap()
    {
        isMapOpen = false;
        if (mapUI != null) mapUI.SetActive(false);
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