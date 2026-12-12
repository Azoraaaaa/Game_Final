using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Editors can audit serialized references after duplicating a scene, changing a level
// origin, or moving a portal. Preview scenes never replace or save the open scene.
public static class MapAtlasValidator
{
    private const string Menu = "Tools/Maps/Validate level maps";

    [MenuItem(Menu, true)]
    private static bool CanCheck() => !EditorApplication.isPlayingOrWillChangePlaymode;

    [MenuItem(Menu)]
    public static void Check()
    {
        var errors = new List<string>();
        int maps = 0, stations = 0;
        foreach (var entry in EditorBuildSettings.scenes)
        {
            if (!entry.enabled || !Path.GetFileNameWithoutExtension(entry.path).StartsWith("Level")) continue;
            Scene scene = EditorSceneManager.OpenPreviewScene(entry.path);
            try
            {
                stations += Inspect(scene, errors);
                ++maps;
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        if (maps == 0) errors.Add("No enabled Level scenes found in Build Settings.");
        if (errors.Count != 0) throw new InvalidDataException("Map validation failed\n" + string.Join("\n", errors));
        Debug.Log($"Map validation passed for {maps} levels and {stations} travel points.");
    }

    private static int ExecutionOrder(MonoBehaviour component)
    {
        int order = MonoImporter.GetExecutionOrder(MonoScript.FromMonoBehaviour(component));
        if (order != 0) return order;
        var declared = System.Attribute.GetCustomAttribute(component.GetType(), typeof(DefaultExecutionOrder));
        return (declared as DefaultExecutionOrder)?.order ?? 0;
    }

    private static int Inspect(Scene scene, List<string> errors)
    {
        var roots = scene.GetRootGameObjects();
        T[] All<T>() where T : Component => roots.SelectMany(root => root.GetComponentsInChildren<T>(true)).ToArray();
        void Issue(string message) => errors.Add(scene.name + " — " + message);

        var controllers = All<MapController>();
        if (controllers.Length != 1) { Issue($"Expected one map controller, found {controllers.Length}."); return 0; }
        var map = controllers[0];
        foreach (var brain in All<CinemachineBrain>())
            if (ExecutionOrder(map) <= ExecutionOrder(brain))
                Issue("MapController must run after CinemachineBrain to keep the compass in sync.");
        using var config = new SerializedObject(map);
        var atlas = config.FindProperty("atlas").objectReferenceValue as MapAtlas;
        if (atlas == null || map.mapUI == null || map.locationsContainer == null)
        {
            Issue("Missing region atlas, map canvas or locations container.");
            return 0;
        }
        var host = config.FindProperty("miniMapHost").objectReferenceValue as RectTransform;
        var mini = config.FindProperty("miniMapPrefab").objectReferenceValue as MiniMapController;
        if (host == null || host.GetComponentInParent<Canvas>(true) == null || mini == null)
            Issue("Assign both the HUD host under a Canvas and the minimap prefab.");
        if (!map.mapUI.TryGetComponent<Canvas>(out _) || !map.mapUI.TryGetComponent<GraphicRaycaster>(out _))
            Issue("The map needs a Canvas and GraphicRaycaster for mouse input.");
        if (map.mapUI.GetComponentsInChildren<QuestMapMarkers>(true).Length != 1)
            Issue("Expected one quest source under the map.");
        if (All<Camera>().Any(c => c.gameObject.name == "MiniMapCamera" || c.gameObject.tag == "MiniMapCamera") ||
            (mini != null && mini.GetComponentInChildren<Camera>(true) != null))
            Issue("Remove the legacy minimap camera.");
        if (All<RawImage>().Any(i => i.texture is RenderTexture rt && rt.name == "MiniMapRenderTexture"))
            Issue("Remove the legacy minimap RenderTexture display.");
        if (host != null && host.IsChildOf(map.mapUI.transform))
            Issue("The minimap must remain visible when the atlas is closed.");

        using var data = new SerializedObject(atlas);
        foreach (string key in new[] { "lower", "symbols", "heading" })
            if (data.FindProperty(key).objectReferenceValue == null) Issue($"Missing {key} on {atlas.name}.");
        var low = data.FindProperty("lower").objectReferenceValue as Texture2D;
        var high = data.FindProperty("upper").objectReferenceValue as Texture2D;
        if (atlas.survey != MapAtlas.Survey.HomeIsland && high == null)
            Issue($"Missing upper layer for {atlas.survey}.");
        if (high != null && (high == low || !float.IsFinite(data.FindProperty("splitHeight").floatValue) ||
            string.IsNullOrWhiteSpace(data.FindProperty("upperName").stringValue) ||
            data.FindProperty("lowerName").stringValue == data.FindProperty("upperName").stringValue))
            Issue("The two floors need different textures, labels and a finite elevation threshold.");
        foreach (var sheet in new[] { low, high })
            if (sheet != null && (sheet.width != sheet.height || sheet.wrapModeU != TextureWrapMode.Clamp ||
                sheet.wrapModeV != TextureWrapMode.Clamp))
                Issue($"{sheet.name} must be square and clamped at the edge of the chart.");
        if (!All<Terrain>().Any(t => t.terrainData != null && t.terrainData == atlas.terrainSource &&
            t.transform.position == new Vector3(atlas.Bounds.xMin, atlas.terrainBaseY, atlas.Bounds.yMin) &&
            new Vector2(t.terrainData.size.x, t.terrainData.size.z) == atlas.Bounds.size))
            Issue("Terrain source, XZ bounds or base height do not match the level.");

        if (atlas.SurveyTrails != null)
            foreach (var trail in atlas.SurveyTrails)
            {
                if (trail == null || string.IsNullOrWhiteSpace(trail.goal) || trail.points == null ||
                    trail.OutboundCount < 2 || trail.returnOnlyTail < 0 || (!trail.reversible && trail.returnOnlyTail != 0) ||
                    !(trail.joinRadius > 0) || !(trail.targetRadius > 0) ||
                    !float.IsFinite(trail.joinRadius) || !float.IsFinite(trail.targetRadius))
                {
                    Issue("A trail needs a goal, two outbound points, positive radii and a valid return tail.");
                    continue;
                }
                if (trail.jumps != null)
                {
                    var takeoffs = new HashSet<int>();
                    foreach (var jump in trail.jumps)
                        if (jump.waypoint < 1 || jump.waypoint >= trail.OutboundCount ||
                            !takeoffs.Add(jump.waypoint) || !(jump.radius >= 1 && jump.radius <= 6))
                            Issue($"Invalid or duplicate jump at waypoint {jump.waypoint} of '{trail.goal}'.");
                }
                for (int i = 0; i < trail.points.Length; ++i)
                {
                    var p = trail.points[i];
                    if (!atlas.Bounds.Contains(new Vector2(p.x, p.z)) || !float.IsFinite(p.y))
                        Issue($"Waypoint {i + 1} of '{trail.goal}' is outside the region.");
                    if (i > 0 && (p - trail.points[i - 1]).sqrMagnitude < .0001f)
                        Issue($"Waypoint {i + 1} of '{trail.goal}' duplicates its predecessor.");
                }
            }

        var triggers = All<LocationTrigger>();
        var destinations = new HashSet<Transform>();
        var ids = new HashSet<string>();
        var places = data.FindProperty("places");
        var captions = new HashSet<string>();
        for (int i = 0; i < places.arraySize; i++)
        {
            var place = places.GetArrayElementAtIndex(i);
            string id = place.FindPropertyRelative("id").stringValue;
            if (!captions.Add(id) || string.IsNullOrWhiteSpace(place.FindPropertyRelative("caption").stringValue))
                Issue($"Duplicate ID or missing label for '{id}'.");
        }

        foreach (var location in map.locationsContainer.GetComponentsInChildren<MapLocation>(true))
        {
            string id = location.locationID;
            if (!ids.Add(id) || !captions.Contains(id)) Issue($"Duplicate or unnamed station '{id}'.");
            if (!location.transform.IsChildOf(map.mapUI.transform)) Issue($"'{id}' is outside its owner's canvas.");
            var matches = triggers.Where(t => t.locationID == id).ToArray();
            if (matches.Length != 1) { Issue($"Expected one trigger for '{id}', found {matches.Length}."); continue; }
            var trigger = matches[0];
            if (!trigger.TryGetComponent<Collider>(out var collider) || !collider.enabled || !collider.isTrigger)
                Issue($"'{id}' has no enabled trigger collider.");
            Vector3 anchor = trigger.transform.position;
            if (!atlas.Bounds.Contains(new Vector2(anchor.x, anchor.z))) Issue($"'{id}' is outside the region.");
            Transform dest = location.teleportDestination;
            if (dest == null || dest.gameObject.scene != scene || !destinations.Add(dest))
                Issue($"'{id}' has a missing, shared or cross-scene destination.");
            else if ((dest.position - anchor).sqrMagnitude > 10 * 10)
                Issue($"'{id}' arrives more than 10 m from its discovery trigger.");
        }
        if (ids.Count == 0 || !ids.SetEquals(captions) || !ids.SetEquals(triggers.Select(t => t.locationID)))
            Issue("Atlas labels, stations and discovery triggers must have matching IDs.");
        return ids.Count;
    }
}
