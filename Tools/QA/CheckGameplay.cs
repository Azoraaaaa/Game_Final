// Read-only Unity CLI check. See Docs/三关实走与碰撞回归.md for the command and route.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class GameplaySceneChecks
{
    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    // GetComponentsInChildren(false) still searches the object it is called on.
    private static IEnumerable<T> Components<T>(Scene scene, bool inactive = false) where T : Component =>
        scene.GetRootGameObjects().Where(root => inactive || root.activeInHierarchy)
            .SelectMany(root => root.GetComponentsInChildren<T>(inactive));

    private static string PathOf(Transform obj) =>
        obj.parent == null ? obj.name : PathOf(obj.parent) + "/" + obj.name;

    private static void CheckScene(Scene scene)
    {
        foreach (var t in Components<Transform>(scene, true))
            if (GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject) != 0)
                throw new InvalidOperationException("Missing script on " + PathOf(t));

        foreach (var c in Components<Collider>(scene, true))
        {
            if (c is MeshCollider mesh && mesh.sharedMesh == null)
                throw new InvalidOperationException("Missing collision mesh on " + PathOf(c.transform));
            if (!(c is BoxCollider)) continue;
            var scale = c.transform.lossyScale;
            if (scale.x < 0 || scale.y < 0 || scale.z < 0)
                throw new InvalidOperationException("Mirrored box on " + PathOf(c.transform));
        }

        // A solid hand pushes the player during the animation and can block the route after death.
        foreach (var contact in Components<EnemyAttack>(scene))
        {
            Require(contact.GetComponentInParent<EnemyController>() != null,
                "No enemy controller on " + PathOf(contact.transform));
            Require(contact.TryGetComponent<Collider>(out var shape) && shape.enabled && shape.isTrigger,
                "Invalid enemy contact on " + PathOf(contact.transform));
            Require(contact.TryGetComponent<Rigidbody>(out var rb) && rb.isKinematic && !rb.useGravity,
                "Animation does not own " + PathOf(contact.transform));
        }

        foreach (var item in Components<Item>(scene))
            Require(!string.Equals(item.itemName, "Test", StringComparison.OrdinalIgnoreCase),
                "Test pickup in a gameplay scene at " + PathOf(item.transform));

        var player = Components<PlayerController>(scene).Single();
        Require(player.TryGetComponent<CharacterController>(out var body) && body.enabled, "Player capsule disabled");
        var physics = scene.GetPhysicsScene();
        var start = player.transform.position;
        int mask = player.surfaceLayer;
        Require(physics.Raycast(start + Vector3.up * .1f, Vector3.down, out _, .5f, mask,
            QueryTriggerInteraction.Ignore), "No ground at the player start");

        // These volumes previously went through solid models. Exclude triggers and unrelated ground.
        var hits = new Collider[32];
        void ExpectBlock(Vector3 p, string path, bool ship = false)
        {
            int n = ship
                ? physics.OverlapBox(p + Vector3.up * .35f, new Vector3(.72f, .35f, .72f), hits,
                    Quaternion.identity, mask, QueryTriggerInteraction.Ignore)
                : physics.OverlapCapsule(p + Vector3.up * .38f, p + Vector3.up * 1.47f, .18f, hits,
                    mask, QueryTriggerInteraction.Ignore);
            Require(n < hits.Length && hits.Take(n).Any(hit => PathOf(hit.transform).Contains(path)),
                $"Expected {path} to block the old route at {p}");
        }

        switch (scene.name)
        {
            case "Level1":
                ExpectBlock(new Vector3(149.47f, 14.09f, 114.43f), "/Birch 1");
                foreach (var part in new[] { "Base", "Doors", "Stairs" })
                    Require(Components<Collider>(scene).Any(c => c.enabled && !c.isTrigger &&
                        PathOf(c.transform) == "Environment/House/House1_LOD2/" + part), "Missing house " + part);
                break;
            case "Level2":
                ExpectBlock(new Vector3(237.79f, 47f, 93.43f), "/Galleon_LODed/", true);
                ExpectBlock(new Vector3(231.08f, 47f, 43.53f), "/RC3", true);
                ExpectBlock(new Vector3(232.784f, 120.65f, 228.079f), "/TribalBanner");
                // The pier mesh includes barrels, a short rail and a crate above its original deck box.
                float[] pierOffsets = { 0f, 7.11f, 14.4f };
                foreach (float offset in pierOffsets)
                {
                    ExpectBlock(new Vector3(102.31f, 47.30f, 166.16f - offset), "/PH_21");
                    ExpectBlock(new Vector3(101.27f, 47.30f, 163.67f - offset), "/PH_21");
                    ExpectBlock(new Vector3(100.99f, 47.30f, 168.29f - offset), "/PH_21");
                    ExpectBlock(new Vector3(102.50f, 47.30f, 164.07f - offset), "/PH_21");
                }
                const float lane = 101.84f;
                Require(!physics.CapsuleCast(new Vector3(lane, 47.66f, 149f), new Vector3(lane, 48.78f, 149f),
                    .30f, Vector3.forward, out _, 20f, mask, QueryTriggerInteraction.Ignore),
                    "Blocked walking lane along the north pier");
                CheckCampAndDocks(scene);
                break;
            case "Level3":
                ExpectBlock(new Vector3(-98.66f, -.44f, 88.78f), "/AbandonedShip");
                Require(Components<MeshCollider>(scene).Any(c => c.enabled && !c.isTrigger &&
                    c.name == "SM_Rock_C_LOD0 (6)" && c.transform.root.name == "Environment"),
                    "Missing cave bend collider");
                CheckAltars(scene, physics, mask);
                break;
        }
    }

    private static void CheckCampAndDocks(Scene scene)
    {
        using var quest = new SerializedObject(Components<QuestManager>(scene).Single());
        var guards = quest.FindProperty("campGuards");
        Require(guards != null && guards.arraySize == 4, "M02 needs four camp guards");
        var unique = new HashSet<EnemyHealthController>();
        for (int i = 0; i < guards.arraySize; ++i)
        {
            var guard = guards.GetArrayElementAtIndex(i).objectReferenceValue as EnemyHealthController;
            Require(guard != null && guard.isActiveAndEnabled && unique.Add(guard), $"Invalid camp guard {i}");
            using var npc = new SerializedObject(guard);
            var animator = npc.FindProperty("anim").objectReferenceValue as Animator;
            Require(animator != null && animator.transform.IsChildOf(guard.transform), $"Incorrect animator on {guard.name}");
        }

        var docks = Components<DockingPoint>(scene).ToArray();
        Require(docks.Length == 4, "Expected four docks");
        foreach (var dock in docks)
        {
            using var point = new SerializedObject(dock);
            Require(point.FindProperty("exitPoint").objectReferenceValue != null, "Missing exit on " + PathOf(dock.transform));
        }
    }

    private static void CheckAltars(Scene scene, PhysicsScene physics, int mask)
    {
        var guide = Components<Level3QuestGuide>(scene).Single();
        var altar = guide.GetComponent<AreaManager>();
        Require(altar != null && altar.zones.Length == 4 && altar.bossUnlockTimeline != null, "Invalid altar setup");
        var names = new HashSet<string>();
        var sockets = new HashSet<AreaZone>();
        var hits = new Collider[16];
        using var so = new SerializedObject(guide);
        var gems = so.FindProperty("gems");
        Require(gems != null && gems.arraySize == 4, "Expected four gem objectives");
        for (int i = 0; i < gems.arraySize; ++i)
        {
            var goal = gems.GetArrayElementAtIndex(i);
            var zone = goal.FindPropertyRelative("pedestal").objectReferenceValue as InteractionZone;
            var socket = goal.FindPropertyRelative("socket").objectReferenceValue as AreaZone;
            Require(zone != null && zone.isActiveAndEnabled && zone.hiddenObject != null, $"Invalid gem target {i}");
            Require(socket != null && sockets.Add(socket) && altar.zones.Contains(socket), $"Invalid socket {i}");
            using var prompt = new SerializedObject(zone);
            string item = prompt.FindProperty("requiredItemName").stringValue;
            Require(!string.IsNullOrEmpty(item) && names.Add(item), $"Missing or duplicate gem {item}");
            var box = zone.GetComponent<BoxCollider>();
            Require(box != null && box.enabled && box.isTrigger, $"Missing interaction trigger for {item}");

            // Test a standing approach from every side. The trigger must remain reachable outside the plinth.
            for (int step = 0; step < 8; ++step)
            {
                var direction = Quaternion.Euler(0f, 45f * step, 0f) * Vector3.forward;
                var p = zone.transform.position + direction * 1.65f;
                int count = physics.OverlapCapsule(p - Vector3.up * .3f, p + Vector3.up * .55f, .25f,
                    hits, mask, QueryTriggerInteraction.Ignore);
                Require(count == 0 && box.bounds.Contains(p), $"Blocked {item} trigger at {p}");
                Require(physics.Raycast(p, -direction, out var hit, 1.65f, mask, QueryTriggerInteraction.Ignore) &&
                    hit.transform.name.StartsWith("收集台", StringComparison.Ordinal), $"No solid {item} plinth at {p}");
            }
        }
    }

    public static string Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
            throw new InvalidOperationException("Run in Edit Mode after compilation finishes.");

        string[] order = { "Home", "Level1", "Level2", "Level3" };
        var levels = EditorBuildSettings.scenes.Where(entry => entry.enabled).Select(entry => entry.path);
        Require(levels.Take(order.Length).SequenceEqual(order.Select(n => $"Assets/Scenes/{n}.unity")),
            "Build scene order no longer matches the level exits");

        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/StoryManager.prefab");
        var story = prefab != null ? prefab.GetComponent<StoryManager>() : null;
        Require(story != null && story.goodEnding != null && story.badEnding != null &&
            story.goodEnding != story.badEnding, "Missing or duplicate ending");
        foreach (var ending in new[] { story.goodEnding, story.badEnding })
            Require(ending.GetComponent<Canvas>() != null && ending.GetComponent<UnityEngine.UI.CanvasScaler>() != null,
                "Invalid ending canvas on " + ending.name);

        for (int i = 1; i <= 3; ++i)
        {
            var scene = EditorSceneManager.OpenPreviewScene($"Assets/Scenes/Level{i}.unity");
            try
            {
                Physics.SyncTransforms();
                CheckScene(scene);
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException($"Level{i} check failed. {ex.Message}", ex);
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }
        return "Passed all three scenes, four M02 guards, four dock exits, 12 pier props, the walking lane and 32 altar approaches.";
    }
}

return GameplaySceneChecks.Run();
