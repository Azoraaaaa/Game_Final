using Game.Maps;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Inspect a survey against the baked chart, then adjust a point in
/// the matching level. Only the asset is edited, through Unity's Undo system.</summary>
[CustomEditor(typeof(MapAtlas))]
public sealed class MapAtlasEditor : Editor
{
    private static readonly Color Road = new(.44f, .98f, .85f);
    private static readonly Color Tail = new(1f, .66f, .26f);
    private static readonly Color Jump = new(1f, .54f, .62f);
    private int pathIndex, pointIndex;
    private bool preview = true;
    private MapController sceneBinding;
    private MapAtlas Region => (MapAtlas)target;

    private void OnEnable()
    {
        SceneView.duringSceneGui += DrawScene;
        Undo.undoRedoPerformed += Refresh;
    }

    private void OnDisable()
    {
        SceneView.duringSceneGui -= DrawScene;
        Undo.undoRedoPerformed -= Refresh;
        if (sceneBinding != null) SceneView.RepaintAll();
    }

    private void Refresh()
    {
        Repaint();
        if (sceneBinding != null) SceneView.RepaintAll();
    }

    public override void OnInspectorGUI()
    {
        bool show = EditorGUILayout.Foldout(preview, "Survey preview", true);
        if (!show && preview) StopEditing();
        preview = show;
        var trails = Region.SurveyTrails;
        if (preview && trails != null && trails.Length > 0)
        {
            serializedObject.Update();
            var choices = new string[trails.Length];
            for (int i = 0; i < choices.Length; i++)
            {
                var t = trails[i];
                string end = t?.points?.Length > 1 && t.OutboundCount > 0 && t.OutboundCount <= t.points.Length
                    ? $"   →   {t.points[t.OutboundCount - 1]:F0}" : "";
                choices[i] = $"{i + 1}   {t?.goal}{end}";
            }
            pathIndex = Mathf.Clamp(pathIndex, 0, choices.Length - 1);
            int next = EditorGUILayout.Popup(pathIndex, choices);
            if (next != pathIndex)
            {
                pathIndex = next;
                pointIndex = 0;
                Refresh();
            }
            var path = trails[pathIndex];
            if (path?.points?.Length > 0) InspectorPath(path);
            else EditorGUILayout.HelpBox("Add points to this trail in the region data.", MessageType.Info);
            EditorGUILayout.Space(8);
        }
        if (DrawDefaultInspector()) Refresh();
    }

    private void InspectorPath(MapTrail path)
    {
        var points = path.points;
        pointIndex = Mathf.Clamp(pointIndex, 0, points.Length - 1);
        var high = serializedObject.FindProperty("upper").objectReferenceValue as Texture2D;
        bool upper = high != null && points[pointIndex].y >= serializedObject.FindProperty("splitHeight").floatValue;
        var image = upper ? high : serializedObject.FindProperty("lower").objectReferenceValue as Texture2D;
        var area = Region.Bounds;
        if (image != null && area.width > 0 && area.height > 0)
        {
            var box = GUILayoutUtility.GetAspectRect(area.width / area.height, GUILayout.MaxWidth(480));
            DrawChart(box, image, path);
        }
        EditorGUI.BeginChangeCheck();
        pointIndex = EditorGUILayout.IntSlider("Waypoint", pointIndex + 1, 1, points.Length) - 1;
        if (EditorGUI.EndChangeCheck()) Refresh();

        using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
        {
            EditorGUILayout.PropertyField(CurrentPoint(), new GUIContent("World position"));
            if (pointIndex + 1 < path.OutboundCount) DrawJump();
            if (serializedObject.ApplyModifiedProperties()) Refresh();
            using (new EditorGUILayout.HorizontalScope())
            {
                if (sceneBinding == null)
                {
                    if (GUILayout.Button("Edit in Scene view")) StartEditing();
                }
                else
                {
                    if (GUILayout.Button("Frame point")) Focus(points[pointIndex]);
                    if (GUILayout.Button("Finish editing")) StopEditing();
                }
            }
        }
    }

    private void DrawJump()
    {
        var jumps = serializedObject.FindProperty("trails").GetArrayElementAtIndex(pathIndex)
            .FindPropertyRelative("jumps");
        int found = -1;
        for (int i = 0; i < jumps.arraySize; ++i)
            if (jumps.GetArrayElementAtIndex(i).FindPropertyRelative("waypoint").intValue == pointIndex + 1)
                found = i;
        bool use = EditorGUILayout.Toggle("Jump from here", found >= 0);
        if (use && found < 0)
        {
            found = jumps.arraySize;
            jumps.arraySize++;
            var entry = jumps.GetArrayElementAtIndex(found);
            entry.FindPropertyRelative("waypoint").intValue = pointIndex + 1;
            entry.FindPropertyRelative("radius").floatValue = 3.5f;
        }
        if (use)
            EditorGUILayout.PropertyField(jumps.GetArrayElementAtIndex(found).FindPropertyRelative("radius"),
                new GUIContent("Cue radius (m)"));
        else if (found >= 0) jumps.DeleteArrayElementAtIndex(found);
    }

    private SerializedProperty CurrentPoint() => serializedObject.FindProperty("trails")
        .GetArrayElementAtIndex(pathIndex).FindPropertyRelative("points").GetArrayElementAtIndex(pointIndex);

    private void DrawChart(Rect rect, Texture2D image, MapTrail path)
    {
        var view = new MapViewport();
        view.Fit(Region.Bounds, rect.size, 0);
        GUI.DrawTextureWithTexCoords(rect, image, view.TextureUV(MapViewport.Expand(Region.Bounds)));
        var e = Event.current;
        bool click = e.type == EventType.MouseDown && e.button == 0 && rect.Contains(e.mousePosition);
        float best = 12 * 12;
        int hit = -1;
        float length = 0;
        Vector2 before = default, selected = default;
        for (int i = 0; i < path.points.Length; i++)
        {
            var point = view.Project(MapViewport.Ground(path.points[i]));
            var at = rect.center + new Vector2(point.x, -point.y);
            Color ink = i < path.OutboundCount ? Road : Tail;
            if (i == pointIndex) selected = at;
            if (i > 0)
            {
                if (i < path.OutboundCount) length += Vector3.Distance(path.points[i - 1], path.points[i]);
                if (e.type == EventType.Repaint)
                {
                    using (new Handles.DrawingScope(Color.black)) Handles.DrawLine(before, at, 4);
                    using (new Handles.DrawingScope(ink)) Handles.DrawLine(before, at, 2);
                }
            }
            bool takeoff = IsTakeoff(path, i);
            float r = takeoff ? 3.5f : 2;
            EditorGUI.DrawRect(new Rect(at.x - r, at.y - r, r * 2, r * 2), takeoff ? Jump : ink);
            before = at;
            if (!click) continue;
            float d = (at - e.mousePosition).sqrMagnitude;
            if (d >= best) continue;
            hit = i;
            best = d;
        }
        EditorGUI.DrawRect(new Rect(selected.x - 5, selected.y - 5, 10, 10), Color.black);
        EditorGUI.DrawRect(new Rect(selected.x - 4, selected.y - 4, 8, 8), Color.white);
        if (hit >= 0)
        {
            pointIndex = hit;
            e.Use();
            Refresh();
        }
        string tail = path.reversible && path.returnOnlyTail > 0 ? "   Gold = return" : "";
        if (path.jumps?.Length > 0) tail += "   Pink = jump";
        EditorGUILayout.LabelField($"{length:F1} m    •    {path.points.Length} points{tail}", EditorStyles.miniLabel);
    }

    private static bool IsTakeoff(MapTrail path, int index)
    {
        if (path.jumps != null)
            foreach (var jump in path.jumps)
                if (jump.waypoint == index + 1) return true;
        return false;
    }

    private void StartEditing()
    {
        var activeScene = SceneManager.GetActiveScene();
        foreach (var map in Object.FindObjectsByType<MapController>(FindObjectsInactive.Include))
        {
            if (map.gameObject.scene != activeScene) continue;
            using var data = new SerializedObject(map);
            if (data.FindProperty("atlas").objectReferenceValue != target) continue;
            sceneBinding = map;
            Focus(Region.SurveyTrails[pathIndex].points[pointIndex]);
            return;
        }
        Debug.LogWarning($"Open the level that uses {Region.name} before editing its waypoints in the scene.", target);
    }

    private static void Focus(Vector3 position)
    {
        var scene = SceneView.lastActiveSceneView;
        if (scene != null) scene.Frame(new Bounds(position, Vector3.one * 12), false);
    }

    private void StopEditing()
    {
        sceneBinding = null;
        SceneView.RepaintAll();
    }

    private void DrawScene(SceneView view)
    {
        if (sceneBinding == null || target == null || EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (sceneBinding.gameObject.scene != SceneManager.GetActiveScene()) return;
        var paths = Region.SurveyTrails;
        if (paths == null || pathIndex >= paths.Length) return;
        var path = paths[pathIndex];
        var points = path?.points;
        if (points == null || pointIndex >= points.Length) return;
        for (int i = 1; i < points.Length; i++)
            using (new Handles.DrawingScope(i < path.OutboundCount ? Road : Tail))
                Handles.DrawLine(points[i - 1], points[i], 3);
        if (path.jumps != null)
            using (new Handles.DrawingScope(Jump))
                foreach (var jump in path.jumps)
                    if (jump.waypoint > 0 && jump.waypoint <= points.Length)
                        Handles.DrawWireDisc(points[jump.waypoint - 1], Vector3.up, jump.radius);
        var p = points[pointIndex];
        Handles.Label(p + Vector3.up, $"{path.goal}   {pointIndex + 1} / {points.Length}");
        EditorGUI.BeginChangeCheck();
        Vector3 moved = Handles.PositionHandle(p, Quaternion.identity);
        if (!EditorGUI.EndChangeCheck()) return;
        serializedObject.Update();
        CurrentPoint().vector3Value = moved;
        serializedObject.ApplyModifiedProperties();
        Repaint();
    }
}
