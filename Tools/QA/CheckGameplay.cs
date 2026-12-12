// Read-only Unity CLI check. See Docs/三关实走与碰撞回归.md for the command and route.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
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
                // The near tree looked correct while two more distant LODs used HDRP.
                foreach (var renderer in Components<MeshRenderer>(scene))
                {
                    if (renderer.name != "Birch4_LOD2" && renderer.name != "Leaves1_LOD1") continue;
                    string path = PathOf(renderer.transform);
                    if (!path.Contains("/Birch_4/") && !path.Contains("/TheGreatAshTree/")) continue;
                    var material = renderer.sharedMaterial;
                    Require(material != null && material.GetTag("RenderPipeline", false) == "UniversalPipeline",
                        "Wrong tree LOD material on " + path);
                }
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
                // The four supports have inward-facing triangles. Check the outside of each post.
                foreach (var center in new[] {
                    new Vector3(105.844f, 46.3f, 155.962f), new Vector3(105.595f, 46.3f, 160.927f),
                    new Vector3(115.918f, 46.3f, 155.647f), new Vector3(116.005f, 46.3f, 160.625f) })
                {
                    int count = physics.OverlapSphere(center, .04f, hits, mask, QueryTriggerInteraction.Ignore);
                    var post = hits.Take(count).OfType<CapsuleCollider>()
                        .Single(c => PathOf(c.transform).Contains("/PH_31/"));
                    foreach (var axis in new[] { Vector3.left, Vector3.right, Vector3.forward, Vector3.back })
                        Require(post.Raycast(new Ray(center + axis * .7f, -axis), out var h, .38f) &&
                            h.distance > .30f, $"Pier support does not match the model at {center}");
                }
                CheckCampAndDocks(scene);
                CheckLedgeJump(scene, player, body);
                // Both feet can be raised during the turn at the top of this slope.
                CheckGround(physics, body, mask, new Vector3(78.385f, 97.471f, 227.390f),
                    new Vector3(78.603f, 97.776f, 227.909f), true);
                CheckGround(physics, body, mask, new Vector3(78.318f, 97.452f, 227.384f),
                    new Vector3(78.602f, 97.805f, 227.899f), true);
                CheckGround(physics, body, mask, new Vector3(78.639f, 97.640f, 227.501f),
                    new Vector3(78.747f, 97.970f, 228.114f), true);
                CheckGround(physics, body, mask, new Vector3(78.410f, 97.483f, 227.398f),
                    new Vector3(78.674f, 97.789f, 227.929f), true);
                CheckGround(physics, body, mask, new Vector3(78.332f, 97.459f, 227.390f),
                    new Vector3(78.676f, 97.831f, 227.912f), true);
                CheckReach(player, physics, new Vector3(105.411f, 46.237f, 155.545f),
                    new Vector3(105.566f, 46.334f, 155.816f), .08f);
                CheckReach(player, physics, new Vector3(105.776f, 45.616f, 151.087f),
                    new Vector3(105.242f, 46.966f, 151.164f), .2f);
                break;
            case "Level3":
                ExpectBlock(new Vector3(-59.98f, 13.78f, 38.96f), "/SM_Shell");
                ExpectBlock(new Vector3(-98.66f, -.44f, 88.78f), "/AbandonedShip");
                CheckReach(player, physics, new Vector3(-97.367f, -.727f, 89.028f),
                    new Vector3(-98.239f, .35f, 89.714f), .5f);
                // Only the disposable preview scene is sampled. The first jump rock
                // starts overhead and settles into the player's path during the chase.
                var rock = Components<Animator>(scene).Single(a =>
                    a.transform.root.name == "Chase1" && a.transform.parent.name == "SM_Rock_B (2)");
                var fall = rock.runtimeAnimatorController.animationClips.Single(c => c.name == "Barrier3");
                fall.SampleAnimation(rock.gameObject, fall.length);
                Physics.SyncTransforms();
                CheckGround(physics, body, mask, new Vector3(18.771f, 4.692f, 102.818f),
                    new Vector3(19.146f, 4.994f, 102.612f), true);
                // A plank over a kick should never be mistaken for an uphill step.
                CheckGround(physics, body, mask, new Vector3(-97.367f, -.727f, 89.028f),
                    new Vector3(-97.840f, -.028f, 89.528f), false);
                CheckGround(physics, body, mask, new Vector3(-97.367f, -.727f, 89.028f),
                    new Vector3(-97.876f, -.032f, 89.541f), false);
                Require(Components<MeshCollider>(scene).Any(c => c.enabled && !c.isTrigger &&
                    c.name == "SM_Rock_C_LOD0 (6)" && c.transform.root.name == "Environment"),
                    "Missing cave bend collider");
                CheckAltars(scene, physics, mask);
                CheckGuardianIce(scene);
                break;
        }
    }

    // Replay measured ankle positions against the actual scene geometry. Keep the
    // runtime helpers private and exercise them without entering a game or saving a scene.
    private static void CheckReach(PlayerController player, PhysicsScene physics, Vector3 root,
        Vector3 ankle, float clearance)
    {
        var sweep = typeof(PlayerController).GetMethod("LimitFootReach", BindingFlags.Static | BindingFlags.NonPublic);
        float radius = player.GetComponent<CharacterController>().radius;
        var target = (Vector3)sweep.Invoke(null, new object[] { physics, root, ankle, radius, player.surfaceLayer.value });
        root.y = ankle.y;
        Require(Mathf.Abs(target.y - ankle.y) < .001f &&
            Vector3.Distance(root, target) + clearance <= Vector3.Distance(root, ankle),
            $"Foot reaches through scenery at {ankle}");
    }

    private static void CheckGround(PhysicsScene physics, CharacterController body, int mask, Vector3 root,
        Vector3 ankle, bool uphill)
    {
        const float sole = .087f;
        var method = typeof(PlayerController).GetMethod("GroundFoot", BindingFlags.Static | BindingFlags.NonPublic);
        var target = (Vector3)method.Invoke(null, new object[] { physics, body, root, ankle, sole, mask });
        Require(physics.Raycast(ankle + Vector3.up * .5f, Vector3.down, out var floor, .6f,
            mask, QueryTriggerInteraction.Ignore), $"Missing slope or plank near {ankle}");
        Require(uphill ? Mathf.Abs(target.y - floor.point.y - sole) < .002f : target == ankle,
            $"Unexpected foot height at {ankle}, target {target}, surface {floor.point}");
    }

    private static void CheckLedgeJump(Scene scene, PlayerController source, CharacterController original)
    {
        const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
        var type = typeof(PlayerController);
        var move = type.GetMethod("MoveWithGravity", flags);
        var speed = type.GetField("fallingSpeed", flags);
        var body = type.GetField("CC", flags);
        var start = new Vector3(235.816f, 50.210f, 221.216f);
        foreach (float angle in new[] { 35f, 43.85f, 45f })
        foreach (float firstFrame in new[] { 1f / 60f, 1f / 30f, .05f, .1f, .209f, .25f, 1f / 3f })
        {
            // A separate capsule in the preview scene, never the player in the game.
            var probe = new GameObject("Ledge jump probe")
                { hideFlags = HideFlags.HideAndDontSave, layer = source.gameObject.layer };
            try
            {
                SceneManager.MoveGameObjectToScene(probe, scene);
                probe.transform.position = start;
                probe.transform.localScale = source.transform.lossyScale;
                var cc = probe.AddComponent<CharacterController>();
                EditorUtility.CopySerialized(original, cc);
                var test = probe.AddComponent<PlayerController>();
                test.enabled = false;
                body.SetValue(test, cc);
                speed.SetValue(test, source.jumpForce);
                Physics.SyncTransforms();
                var forward = Quaternion.Euler(0, angle, 0) * Vector3.forward * source.movementSpeed;
                float peak = 0f;
                for (float t = 0f; t < .625f;)
                {
                    float dt = t == 0f ? firstFrame : 1f / 60f;
                    move.Invoke(test, new object[] { forward, dt });
                    test.onSurface = (float)speed.GetValue(test) <= 0 && cc.isGrounded;
                    peak = Mathf.Max(peak, probe.transform.position.y - start.y);
                    t += dt;
                }
                Require(peak > .45f && probe.transform.position.z > start.z + 1f,
                    $"Sea cave ledge blocked jump at {angle} degrees after a {firstFrame}s frame");
            }
            finally { UnityEngine.Object.DestroyImmediate(probe); }
        }
    }

    private static void CheckGuardianIce(Scene scene)
    {
        Require(Components<PlayerController>(scene).Single().CompareTag("Player"),
            "The guardian looks for a Player-tagged controller when ice bursts");
        using var boss = new SerializedObject(Components<BossController>(scene, true).Single());
        var ice = boss.FindProperty("iceOrbPrefab").objectReferenceValue as GameObject;
        Require(ice != null && ice.GetComponent<Projectile>() != null, "Missing guardian ice effect");
        using var projectile = new SerializedObject(ice.GetComponent<Projectile>());
        float multiplier = projectile.FindProperty("slowAmount").floatValue;
        Require(multiplier > 0f && multiplier < 1f && projectile.FindProperty("slowDuration").floatValue > 0f &&
            projectile.FindProperty("explosionRadius").floatValue > 0f, "Invalid ice slow settings");
        var burst = projectile.FindProperty("slowEffectPrefab").objectReferenceValue as GameObject;
        Require(burst != null, "Missing ice burst");
        foreach (var effect in new[] { ice, burst })
        {
            foreach (var renderer in effect.GetComponentsInChildren<ParticleSystemRenderer>(true))
            {
                if (renderer.renderMode != ParticleSystemRenderMode.Mesh) continue;
                var material = renderer.sharedMaterial;
                string path = PathOf(renderer.transform);
                // The old built-in surface shader reported isSupported even though URP drew it pink.
                Require(renderer.mesh != null && material != null && material.shader.isSupported &&
                    material.GetTag("RenderPipeline", false) == "UniversalPipeline",
                    "No URP ice mesh or material on " + path);
                Require(material.shader.name != "Universal Render Pipeline/Particles/Lit" || !renderer.enableGPUInstancing,
                    "Incorrect ice particle scale with mesh instancing on " + path);
            }
        }
    }

    private static void CheckCampAndDocks(Scene scene)
    {
        var campfire = Components<ParticleSystemRenderer>(scene).Single(r => r.name == "CampfireFlame");
        var fire = campfire.sharedMaterial;
        Require(fire != null && fire.shader.isSupported && fire.GetTag("RenderPipeline", false) == "UniversalPipeline",
            "The hilltop campfire needs a URP particle material");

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
        return "Passed three scenes, four M02 guards, campfire, four dock exits, 12 pier props, " +
            "four posts, the walking lane, 21 ledge jumps, eleven foot poses, the west slope shell, " +
            "32 altar approaches and guardian ice effects.";
    }
}

return GameplaySceneChecks.Run();
