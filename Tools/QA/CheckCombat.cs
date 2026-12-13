// Run in Unity CLI Edit Mode. Checks use disposable preview scenes, never the open scene.
using System;
using System.Linq;
using System.Reflection;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class CombatSceneChecks
{
    private static int checks;
    private static void Require(bool ok, string error)
    {
        if (!ok) throw new InvalidOperationException(error);
        ++checks;
    }

    private static T[] Find<T>(Scene scene) where T : Component =>
        scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<T>(true)).ToArray();

    private static void VerifyProjectile(GameObject prefab, bool arrow)
    {
        var shot = prefab ? prefab.GetComponent<PlayerProjectile>() : null;
        Require(shot && shot.damage > 0 && shot.radius > 0 && shot.lifetime > 0, "Invalid projectile");
        Require((arrow && shot.gravity > 0f) || (!arrow && shot.gravity == 0f),
            $"Unexpected gravity on {prefab.name}");
        Require((shot.tipOffset > 0f) == arrow, $"Wrong tip offset on {prefab.name}");
        Require(!prefab.GetComponent<Collider>() && !prefab.GetComponent<Rigidbody>() &&
            !prefab.GetComponent<FistDamage>(), $"Duplicate physics damage path on {prefab.name}");
        var mesh = prefab.GetComponent<MeshRenderer>();
        Require(mesh && mesh.sharedMaterial && mesh.sharedMaterial.shader.isSupported, $"Missing material on {prefab.name}");
    }

    private static void VerifyAnimator(Animator anim)
    {
        Require(anim && anim.isHuman && anim.avatar.isValid, "Player needs a valid humanoid");
        anim.Rebind();
        anim.Update(0f);
        var controller = (AnimatorController)anim.runtimeAnimatorController;
        int layer = anim.GetLayerIndex("Bow Action");
        Require(layer > 0 && controller.layers[layer].defaultWeight == 0f, "Bow layer overlaps non-bow actions");
        var mask = controller.layers[layer].avatarMask;
        Require(mask && mask.GetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftArm) &&
            mask.GetHumanoidBodyPartActive(AvatarMaskBodyPart.RightArm) &&
            !mask.GetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftLeg) &&
            !mask.GetHumanoidBodyPartActive(AvatarMaskBodyPart.RightLeg) &&
            !mask.GetHumanoidBodyPartActive(AvatarMaskBodyPart.Root), "Invalid bow upper body mask");
        var state = controller.layers[0].stateMachine.stateMachines.Single(x => x.stateMachine.name == "BowArrow")
            .stateMachine.states.Single(x => x.state.name == "Aim").state;
        var tree = state.motion as BlendTree;
        Require(tree && tree.blendParameter == "BowX" && tree.blendParameterY == "BowY" &&
            tree.children.Length == 9 && tree.children.Select(c => c.position).Distinct().Count() == 9,
            "Missing aim directions");
        Require(tree.children.All(c => c.motion is AnimationClip clip && clip.isLooping &&
            clip.humanMotion && clip.name.EndsWith("_L")), "Mixed or non-looping aim clips");
        foreach (var name in new[] { "NormalJump", "Sprinting Forward Roll", "Running", "MovementTree" })
            Require(anim.HasState(0, Animator.StringToHash("Base Layer." + name)), "Missing traversal state " + name);
    }

    private static void VerifyChase(Scene scene)
    {
        var chase = Find<ChaseController>(scene).Single();
        var entry = Find<ChaseTrigger>(scene).Single();
        Require(entry.triggerArea.activeSelf && entry.triggerArea.GetComponent<BoxCollider>().size.y >= 3f,
            "The optional Cave beacon must not gate the chase");
        Require(chase.originalMonster && chase.monster && chase.monster != chase.originalMonster,
            "The chase needs both its intro and pursuit actors");
        var pursuer = chase.monster.GetComponent<Animator>();
        Require(!chase.monster.GetComponent<UnityEngine.AI.NavMeshAgent>() &&
                !chase.monster.GetComponent<EnemyController>(), "Gameplay movement competes with Timeline");
        var states = ((AnimatorController)pursuer.runtimeAnimatorController).layers[0].stateMachine.states;
        Require(pursuer.applyRootMotion && pursuer.cullingMode == AnimatorCullingMode.AlwaysAnimate &&
            states.Any(state => state.state.name == "Fallen" && state.state.motion && state.state.speed == 0f), "Missing chase end pose");
        using var settings = new SerializedObject(chase);
        var gates = settings.FindProperty("encounters");
        Require(gates.arraySize == 4, "Missing chase gate");
        for (int i = 0; i < gates.arraySize; ++i)
        {
            var gate = gates.GetArrayElementAtIndex(i).objectReferenceValue as TimelineCondition;
            Require(gate && gate.GetComponent<TimelineTrigger>().isChase && gate.timelineStates.Length == 1 &&
                !gate.timelineStates[0].canRepeat, $"Chase gate {i} must be automatic and play once");
            var director = gate.timelineStates[0].timeline;
            var actor = i == 0 ? chase.originalMonster.GetComponent<Animator>() : pursuer;
            Require(director && director.playableAsset.outputs.Any(output =>
                    director.GetGenericBinding(output.sourceObject) == actor),
                $"Chase director {i} does not bind the right actor");
        }
    }

    private static int ExecutionOrder(MonoBehaviour component)
    {
        int order = MonoImporter.GetExecutionOrder(MonoScript.FromMonoBehaviour(component));
        return order != 0 ? order : component.GetType().GetCustomAttribute<DefaultExecutionOrder>()?.order ?? 0;
    }

    private static void VerifyScene(Scene scene)
    {
        var player = Find<PlayerController>(scene).Single();
        var anim = player.GetComponent<Animator>();
        Require(!player.activeWeapon && player.currentWeapon == -1, "Player should start with no slot equipped");
        Require(!Find<HealthSystemExample>(scene).Any(example => example.enabled && example.gameObject.activeInHierarchy),
            "The health demonstration also consumes digits 1–3");
        VerifyAnimator(anim);
        if (scene.name == "Level3") VerifyChase(scene);
        Require(anim.cullingMode == AnimatorCullingMode.AlwaysAnimate,
            "Animated contact points must update while the player is off camera");
        foreach (var actor in Find<EnemyController>(scene))
        {
            var nav = actor.GetComponent<UnityEngine.AI.NavMeshAgent>();
            if (!nav) continue;
            using var settings = new SerializedObject(actor);
            bool stationary = actor.TryGetComponent<EnemyHealthController>(out var health) &&
                health.dropItemPrefabs != null && health.dropItemPrefabs.Any(prefab =>
                    prefab && prefab.TryGetComponent<Item>(out var item) && item.itemName == "Purple Gem");
            bool start = settings.FindProperty("startAgentWithScene").boolValue;
            Require(start != stationary, $"{actor.name} has the wrong navigation startup mode");
            Require(!nav.enabled, $"{actor.name} registers before the scene surface");
        }
        Require(player.cam && player.cam.GetComponent<CinemachineBrain>(), "Missing camera brain");
        Require(Find<CinemachineCamera>(scene).Any(camera => camera.Follow &&
            camera.Follow.IsChildOf(player.transform) && camera.GetComponent<CinemachineOrbitalFollow>()),
            "No shoulder-compatible FreeLook following the player");
        var fx = player.GetComponent<CombatFeedback>();
        Require(fx, "Missing feedback component");
        var data = new SerializedObject(fx);
        foreach (string property in new[] { "stroke", "spell", "hit", "release" })
            Require(data.FindProperty(property)?.objectReferenceValue, "Missing feedback asset " + property);

        var slots = player.allWeapons;
        var types = new[] { typeof(FistFight), typeof(SwordManager), typeof(BowManager), typeof(BombThrow), typeof(MagicAttack) };
        Require(slots.Count == types.Length && slots.Distinct().Count() == types.Length, "Missing or repeated slot");
        for (int i = 0; i < slots.Count; i++)
        {
            Require(slots[i] && !slots[i].gameObject.activeSelf, $"Slot {i + 1} already active at scene load");
            var attack = slots[i].GetComponents<PlayerAttack>().Single();
            Require(attack && attack.GetType() == types[i] && attack.enabled && attack.anim == anim,
                $"Wrong handler/animator in slot {i + 1}");
            if (i >= 2) Require(slots[i].isUnlocked, $"Slot {i + 1} unexpectedly locked");
            // Exercise the same preflight as a real digit press (including all move hashes).
            var equip = attack.GetType().GetMethod("CanEquip", BindingFlags.NonPublic | BindingFlags.Instance);
            Require(equip != null && (bool)equip.Invoke(attack, new object[] { player }),
                $"Slot {i + 1} cannot be equipped. Check player, animation, prefab and launch point references.");
            if (attack is MagicAttack spell)
            {
                // Reproduce the old Level2 binding failure only in this disposable preview.
                var saved = spell.magicArea;
                try
                {
                    spell.magicArea = null;
                    Require(!(bool)equip.Invoke(attack, new object[] { player }),
                        "A missing cast point must reject the slot before it replaces the current equipment");
                }
                finally { spell.magicArea = saved; }
            }
        }

        // The first level owns the persistent HUD. Direct loads use the shared prefab.
        var hud = scene.name == "Level1" ? Find<WeaponManager>(scene).Single() :
            AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/WeaponCanvas.prefab").GetComponent<WeaponManager>();
        Require(hud.selectedUI.Count == 5 && hud.unselectedUI.Count == 5 &&
            hud.selectedUI.All(o => o) && hud.unselectedUI.All(o => o), "Missing slot graphics");
        var bow = slots[2].GetComponent<BowManager>();
        Require(bow.minChargeTime > 0f && bow.fullChargeTime > bow.minChargeTime, "Invalid charge times");
        VerifyProjectile(bow.arrowPrefab, true);
        var arrow = bow.arrowPrefab.GetComponent<PlayerProjectile>();
        Require(bow.shootForce * bow.shootForce * .49f > arrow.gravity * 14f,
            "A hip tap cannot reach its reference distance");
        Require(ExecutionOrder(bow) > ExecutionOrder(player.cam.GetComponent<CinemachineBrain>()),
            "Bow pose must run after the output camera");
        VerifyProjectile(slots[4].GetComponent<MagicAttack>().magicPrefab, false);
        var bomb = slots[3].GetComponent<BombThrow>().bombPrefab.GetComponent<Bomb>();
        Require(bomb && bomb.bombTimer > 0 && bomb.radius > 0 && bomb.giveDamage > 0 && bomb.explosionEffect,
            "Invalid throw effect");
        Require(Find<FistDamage>(scene).Count(c => c.transform.IsChildOf(player.transform) &&
            c.damage > 0f && c.GetComponent<SphereCollider>()) == 4, "Missing limb contact shape");
        var sword = slots[1].GetComponent<SwordManager>().sword;
        Require(sword.GetComponent<SwordDamage>().damage > 0f && sword.GetComponent<BoxCollider>(),
            "Invalid sword contact shape");
        if (scene.name == "Level3")
        {
            var guards = Find<EnemyHealthController>(scene);
            Require(guards.Length > 0, "Missing gem guards");
            foreach (var guard in guards)
            {
                var torso = guard.GetComponent<CapsuleCollider>();
                Require(torso && !torso.isTrigger && torso.enabled &&
                    (torso.center.y + torso.height * .5f) * torso.transform.lossyScale.y >= 1.7f,
                    $"{guard.name} needs a solid torso collider");
                Require(guard.anim && !guard.anim.applyRootMotion, $"{guard.name} can slide through the player");
                var head = guard.GetComponentsInChildren<CombatHurtbox>(true).Single();
                Require(head.TryGetComponent<SphereCollider>(out var shape) && shape.isTrigger &&
                    shape.enabled && shape.radius > 0f && ReferenceEquals(head.GetComponentInParent<IDamageable>(), guard) &&
                    !head.GetComponent<EnemyAttack>(), $"Invalid head contact on {guard.name}");
            }
        }
    }

    public static string Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
            throw new InvalidOperationException("Run in Edit Mode after compilation.");
        checks = 0;
        for (int i = 1; i <= 3; ++i)
        {
            var scene = EditorSceneManager.OpenPreviewScene($"Assets/Scenes/Level{i}.unity");
            try { VerifyScene(scene); }
            catch (Exception ex) { throw new InvalidOperationException($"Level{i}: {ex.Message}", ex); }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }
        return $"PASS: {checks} checks across Level1, Level2 and Level3.";
    }
}

return CombatSceneChecks.Run();
