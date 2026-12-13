// Run via Unity CLI in a fresh Level2 Play Mode session after the opening timeline.
// Only keyboard and mouse drive gameplay. The receiver and cover exist only during this test.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public class CombatTestReceiver : MonoBehaviour, IDamageable
{
    public int hits;
    public float total;
    public void TakeDamage(float amount) { hits++; total += amount; }
}

public static class CombatInputChecks
{
    private const ushort Left = 1, Right = 2, Both = 3;
    private static PlayerController player;
    private static Keyboard keys;
    private static Mouse mouse;
    private static CombatTestReceiver receiver;
    private static GameObject wall, deck;
    private static int checks, frames;
    private static float remaining, fov, speed;
    private static bool done, keepZoom;
    private static Exception failure;
    private static IEnumerator<InputStep> steps;
    private static Camera View => player.cam;
    private static Vector3 Feet => player.transform.position;
    private static Vector3 Forward => player.transform.forward;
    private static T[] Active<T>() where T : Component => Object.FindObjectsByType<T>(FindObjectsInactive.Exclude);

    private readonly struct InputStep
    {
        public readonly float duration;
        public readonly Key key;
        public readonly ushort buttons;
        public readonly Vector2 delta;

        public InputStep(float seconds, Key key = Key.None, ushort buttons = 0, Vector2 delta = default)
        {
            duration = seconds;
            this.key = key;
            this.buttons = buttons;
            this.delta = delta;
        }
    }

    private static void Check(bool condition, string label)
    {
        if (!condition) throw new InvalidOperationException($"Frame {frames}: {label}");
        checks++;
    }

    private static void ClearFixture()
    {
        if (receiver) Object.Destroy(receiver.gameObject);
        if (wall) Object.Destroy(wall);
        if (deck) Object.Destroy(deck);
        receiver = null;
        wall = deck = null;
    }

    private static void Target(Vector3 point, bool small = false, bool bone = false, bool capsuleOnly = false)
    {
        ClearFixture();
        var obj = new GameObject("Temporary combat receiver");
        obj.transform.position = point;
        receiver = obj.AddComponent<CombatTestReceiver>();
        if (small)
        {
            var part = obj;
            if (bone)
            {
                part = new GameObject("Temporary moving hurtbox");
                part.transform.SetParent(obj.transform, false);
            }
            var sphere = part.AddComponent<SphereCollider>();
            sphere.radius = .2f;
            sphere.isTrigger = true;
            if (bone) part.AddComponent<CombatHurtbox>();
        }
        else
        {
            var capsule = obj.AddComponent<CapsuleCollider>();
            capsule.radius = capsuleOnly ? .32f : .43f;
            capsule.height = 2f;
            capsule.isTrigger = true;
            if (capsuleOnly)
            {
                Physics.SyncTransforms();
                return;
            }
            obj.AddComponent<BoxCollider>().isTrigger = true; // Same recipient, second shape.
            var part = new GameObject("Temporary child trigger");
            part.transform.SetParent(obj.transform, false);
            part.AddComponent<SphereCollider>().isTrigger = true;
            part.AddComponent<CombatHurtbox>();
        }
        Physics.SyncTransforms();
    }

    private static void Cover(float distance)
    {
        wall = new GameObject("Temporary combat cover");
        wall.transform.SetPositionAndRotation(Feet + Vector3.up * 1.2f + Forward * distance, player.transform.rotation);
        wall.AddComponent<BoxCollider>().size = new Vector3(.85f, 2.2f, .04f);
        Physics.SyncTransforms();
    }

    private static void CoverSight()
    {
        // Blocks the centre ray, without repositioning the camera via its terrain mask.
        Cover(1f);
        wall.layer = LayerMask.NameToLayer("Interactable");
        wall.transform.SetPositionAndRotation(View.transform.position + View.transform.forward * .92f, View.transform.rotation);
        Physics.SyncTransforms();
    }

    private static IEnumerable<InputStep> FacePier()
    {
        if (Mathf.Abs(Mathf.DeltaAngle(0f, View.transform.eulerAngles.y)) > 2f)
        {
            yield return new InputStep(.38f, Key.Digit3, Right);
            var yaw = Mathf.DeltaAngle(View.transform.eulerAngles.y, 0f);
            yield return new InputStep(.34f, buttons: Right, delta: new Vector2(yaw / .105f, 0));
            yield return new InputStep(.46f);
            yield return new InputStep(.2f, Key.Digit3);
            yield return new InputStep(.44f);
        }
    }

    private static IEnumerable<InputStep> Scenario()
    {
        yield return new InputStep(.25f);
        foreach (var step in FacePier()) yield return step;
        Target(Feet + Forward * .94f + Vector3.up);
        foreach (var key in new[] { Key.Digit1, Key.Digit2 })
        {
            int before = receiver.hits;
            var spacing = key == Key.Digit1 ? new[] { .31f, .46f, .46f, .54f, 1.3f } :
                new[] { .42f, .47f, .54f, .56f, 1.45f };
            for (int i = 0; i < spacing.Length; i++)
            {
                yield return new InputStep(.04f, i == 0 ? key : Key.None, Left);
                yield return new InputStep(spacing[i]);
            }
            Check(receiver.hits - before == 5, $"{key} expected 5 contacts, got {receiver.hits - before}");
            Check(Mathf.Approximately(player.movementSpeed, speed), "Base speed changed");
        }
        Check(receiver.total == 400f, "Duplicate damage from overlapping contact shapes");
        yield return new InputStep(.06f, Key.Digit5, Left);
        yield return new InputStep(1.25f);
        Check(receiver.hits == 11 && receiver.total == 450f, "Spell missing or duplicated");

        // Opposite the left casting hand, but still in front of the player.
        Target(Feet + Forward * 3.1f + player.transform.right * .31f + Vector3.up * 1.2f, small: true, bone: true);
        yield return new InputStep(.07f, buttons: Left);
        float releaseLimit = Time.time + .5f;
        while (!Active<PlayerProjectile>().Any() && Time.time < releaseLimit)
            yield return new InputStep(.001f);
        var orb = Active<PlayerProjectile>().FirstOrDefault();
        var palm = player.GetComponent<Animator>().GetBoneTransform(HumanBodyBones.LeftHand);
        Check(orb && palm && Vector3.Distance(orb.transform.position, palm.position) < .08f,
            "Spell did not launch from the casting hand");
        yield return new InputStep(1.16f);
        Check(receiver.hits == 1 && receiver.total == 50f, "Hand offset sent the spell past the target");
        Cover(.65f);
        yield return new InputStep(.07f, buttons: Left);
        yield return new InputStep(1.4f);
        Check(receiver.hits == 1 && Active<PlayerProjectile>().Length == 0, "Spell passed through cover");
        ClearFixture();
        // Use the open part of the pier before rolling past the mooring post.
        yield return new InputStep(.25f);
        yield return new InputStep(.24f, Key.Digit2);
        var strikeSide = Vector3.ProjectOnPlane(View.transform.right, Vector3.up).normalized;
        var strikeStart = Feet;
        Target(Feet + strikeSide * 1.02f + Vector3.up * 1.15f);
        yield return new InputStep(.23f, Key.D, Left);
        var facing = Vector3.Dot(Forward, strikeSide);
        var travel = Vector3.Distance(strikeStart, Feet);
        yield return new InputStep(.1f, Key.A);
        Check(Vector3.Dot(Forward, strikeSide) > .95f, "Sword reversed mid-swing");
        yield return new InputStep(.65f);
        Check(facing > .95f && receiver.hits == 1 && travel < .06f,
            $"Sword direction on simultaneous strafe and attack: dot {facing:F2}, hits {receiver.hits}, distance {travel:F3}");
        ClearFixture();
        yield return new InputStep(.12f, Key.Digit2);
        yield return new InputStep(.25f);

        yield return new InputStep(.32f, Key.Digit3);
        // First tap in the regular camera, before ADS has altered the orbit.
        var heading = Vector3.ProjectOnPlane(View.transform.forward, Vector3.up).normalized;
        Target(Feet + Vector3.up * 1.35f + heading * 9f, true);
        yield return new InputStep(.05f, buttons: Left);
        yield return new InputStep(1.25f);
        Check(receiver.hits == 1 && receiver.total >= 35 && receiver.total < 45,
            $"Hip tap missed: {receiver.hits} hits ({receiver.total})");
        Check(!Active<PlayerProjectile>().Any(), "Hip tap left a nocked arrow");
        ClearFixture();

        // Another complete click can arrive while the first tap is still
        // waiting for the draw animation. Retain exactly one follow-up.
        Target(Feet + Vector3.up * 1.35f + heading * 9f, true);
        yield return new InputStep(.05f, buttons: Left);
        yield return new InputStep(.08f);
        yield return new InputStep(.05f, buttons: Left);
        yield return new InputStep(1.85f);
        Check(receiver.hits == 2 && !Active<PlayerProjectile>().Any(),
            $"Two quick taps produced {receiver.hits} hits");
        ClearFixture();
        yield return new InputStep(.22f, Key.Digit2);
        var marks = WeaponManager.instance.GetComponentInChildren<CombatReticle>().rectTransform;
        Check(marks.anchorMin == new Vector2(.5f, .5f) && marks.anchorMax == marks.anchorMin,
            "A hip shot displaced the hit marker for the next slot");
        yield return new InputStep(.36f, Key.Digit3);
        var free = View.transform.rotation;
        for (int i = 0; i < 3; ++i)
        {
            yield return new InputStep(.38f, buttons: Right);
            float shift = Quaternion.Angle(free, View.transform.rotation);
            Check(shift < .6f, $"RMB rotated a stationary view by {shift:F2} degrees");
            yield return new InputStep(.44f);
            float drift = Quaternion.Angle(free, View.transform.rotation);
            Check(drift < .6f, $"Orbit drift after RMB {drift:F2} degrees");
        }

        yield return new InputStep(.52f, buttons: Right);
        Check(View.fieldOfView < fov - 5f, "RMB did not engage the shoulder camera");
        Check(Active<PlayerProjectile>().Length == 1 && !Active<PlayerProjectile>()[0].enabled, "RMB fired a shot");
        var reticle = WeaponManager.instance.GetComponentInChildren<CombatReticle>();
        Check(reticle && reticle.canvasRenderer.GetMesh().vertexCount > 0, "No rendered reticle");
        var aimedFov = View.fieldOfView;
        // A very close body can stand to the right of the hand, between
        // the tip and shoulder. A second shot must still respect side cover.
        float pitch = Mathf.DeltaAngle(0f, View.transform.eulerAngles.x);
        yield return new InputStep(.45f, buttons: Right, delta: new Vector2(0, (pitch - 49f) / .105f));
        var closeRay = View.ViewportPointToRay(new Vector3(.5f, .5f));
        Target(closeRay.GetPoint(2.42f), true);
        receiver.GetComponent<SphereCollider>().radius = .31f;
        Physics.SyncTransforms();
        yield return new InputStep(.8f, buttons: Both);
        yield return new InputStep(.65f, buttons: Right);
        Check(receiver.hits == 1, "Shoulder offset skipped a point-blank target");
        Cover(.22f);
        wall.transform.position += player.transform.right * .37f;
        var screen = wall.GetComponent<BoxCollider>();
        screen.size = new Vector3(.03f, 2f, .7f);
        Physics.SyncTransforms();
        Check(!screen.Raycast(closeRay, out _, 2.42f), "Test cover should only interrupt the launch");
        yield return new InputStep(.8f, buttons: Both);
        yield return new InputStep(.65f, buttons: Right);
        Check(receiver.hits == 1, "A point-blank shot ignored side cover");
        ClearFixture();
        // A single mouse delta levels the sight for a clear lane above the pier.
        pitch = Mathf.DeltaAngle(0f, View.transform.eulerAngles.x);
        yield return new InputStep(.3f, buttons: Right, delta: new Vector2(0, pitch / .105f));
        Target(View.ViewportPointToRay(new Vector3(.5f, .5f)).GetPoint(10f), true);
        keepZoom = true;
        for (int i = 1; i <= 2; i++)
        {
            yield return new InputStep(.8f, buttons: Both);
            yield return new InputStep(.72f, buttons: Right);
            Check(receiver.hits == i && receiver.total == i * 50f, "Charged shot missed the centre target");
            Check(Mathf.Abs(aimedFov - View.fieldOfView) < .1f, "Zoom drift");
        }
        // The tip rises and falls under gravity even when the target is
        // level. Use the current frame's heading and actual time step.
        Target(View.ViewportPointToRay(new Vector3(.5f, .5f)).GetPoint(16f), true);
        yield return new InputStep(.82f, buttons: Both);
        yield return new InputStep(.03f, buttons: Right);
        var moving = Active<PlayerProjectile>().Single(x => x.enabled);
        float firstY = moving.transform.forward.y;
        float firstH = moving.transform.position.y + firstY * moving.tipOffset;
        float firstT = Time.time;
        yield return new InputStep(.16f, buttons: Right);
        float secondY = moving.transform.forward.y;
        float secondH = moving.transform.position.y + secondY * moving.tipOffset;
        float elapsed = Time.time - firstT;
        float expectedH = firstH + firstY * player.activeWeapon.GetComponent<BowManager>().shootForce * elapsed
            - moving.gravity * .5f * elapsed * elapsed;
        Check(firstY > 0 && secondY < firstY && Mathf.Abs(secondH - expectedH) < .018f,
            $"Arrow did not follow gravity ({firstY:F3} to {secondY:F3}, h={secondH:F3} expected {expectedH:F3})");
        yield return new InputStep(.55f, buttons: Right);
        Check(receiver.hits == 1 && receiver.total == 50f, "Low arc missed the distant target");

        // Releasing both buttons together is a completed shot. The earlier
        // RMB-only release case below tests the cancel gesture.
        keepZoom = false;
        yield return new InputStep(.78f, buttons: Both);
        yield return new InputStep(.84f);
        Check(receiver.hits == 2 && receiver.total == 100f, "Simultaneous button-up swallowed the aimed shot");
        Check(Mathf.Approximately(View.fieldOfView, fov) && !Active<PlayerProjectile>().Any(),
            "Releasing both buttons stranded the camera or a nocked arrow");
        ClearFixture();
        yield return new InputStep(.48f, buttons: Right);
        pitch = Mathf.DeltaAngle(0f, View.transform.eulerAngles.x);
        yield return new InputStep(.32f, buttons: Right, delta: new Vector2(0, pitch / .105f));
        keepZoom = true;
        // Move the pointer on the same frame that LMB is released. A sight
        // one brain update behind the animation will miss this small target.
        const float turn = 8f;
        var aimPoint = View.ViewportPointToRay(new Vector3(.5f, .5f)).GetPoint(10f);
        Target(Feet + Quaternion.AngleAxis(turn, Vector3.up) * (aimPoint - Feet), true);
        yield return new InputStep(.8f, buttons: Both);
        yield return new InputStep(.75f, buttons: Right, delta: new Vector2(turn / .105f, 0f));
        Check(receiver.hits == 1 && receiver.total == 50f, "Arrow used the previous frame's sight");
        ClearFixture();
        yield return new InputStep(.24f, buttons: Right, delta: new Vector2(-turn / .105f, 0f));

        // A horizontal ray is clear. Only the raised middle of the arc can
        // touch this overhang. The preview should agree with the actual hit.
        var lane = View.ViewportPointToRay(new Vector3(.5f, .5f));
        Target(lane.GetPoint(19f), true);
        wall = new GameObject("Temporary low ceiling");
        wall.transform.SetPositionAndRotation(lane.GetPoint(11f) + Vector3.up * .62f, View.transform.rotation);
        var ceiling = wall.AddComponent<BoxCollider>();
        ceiling.size = new Vector3(2.4f, .26f, 3.8f);
        Physics.SyncTransforms();
        yield return new InputStep(.82f, buttons: Both);
        Check(!ceiling.Raycast(lane, out _, 19f), "Fixture obscures the sight");
        var colors = reticle.canvasRenderer.GetMesh().colors32;
        Check(colors.Any(c => c.r == 255 && c.g < 130 && c.b < 100), "Arc obstruction not shown on the sight");
        yield return new InputStep(1.85f, buttons: Right);
        Check(receiver.hits == 0 && !Active<PlayerProjectile>().Any(x => x.enabled),
            "Arrow passed through overhead cover or failed to settle");
        ClearFixture();
        // The target stays fixed. Release the next charge while sidestepping on the pier.
        var start = Feet;
        var side = View.transform.right;
        Target(View.ViewportPointToRay(new Vector3(.5f, .5f)).GetPoint(10f));
        yield return new InputStep(.65f, buttons: Both);
        yield return new InputStep(.12f, Key.D, Both);
        Check(Vector3.Dot(Feet - start, side) > .08f, "Holding the sight locked the feet");
        Check(Vector3.Dot(Forward, Vector3.ProjectOnPlane(View.transform.forward, Vector3.up).normalized) > .99f,
            "Strafing turned the player away from the reticle");
        yield return new InputStep(.58f, buttons: Right);
        Check(receiver.hits == 1 && receiver.total == 50f, "Sidestep broke the charged shot");
        yield return new InputStep(.12f, Key.A, Right);
        yield return new InputStep(.22f, buttons: Right);
        Cover(.65f);
        yield return new InputStep(.82f, buttons: Both);
        yield return new InputStep(.62f, buttons: Right);
        Check(receiver.hits == 1, "Shot passed through the wall next to the player");
        keepZoom = false;
        ClearFixture();
        yield return new InputStep(.3f, buttons: Both);
        yield return new InputStep(.35f, buttons: Left);
        yield return new InputStep(1.6f);
        Check(Mathf.Approximately(View.fieldOfView, fov), "Zoom did not reset");
        Check(Active<PlayerProjectile>().Length == 0, "Releasing RMB first fired a shot");

        // A wall behind the character may obscure the free camera. Only
        // cover in front of the character should block a hip shot.
        Target(Feet + Vector3.up * 1.35f + Vector3.ProjectOnPlane(View.transform.forward, Vector3.up).normalized * 8f, true);
        CoverSight();
        yield return new InputStep(.06f, buttons: Left);
        yield return new InputStep(.15f);
        var eye = View.ViewportPointToRay(new Vector3(.5f, .5f));
        Check(wall.GetComponent<Collider>().Raycast(eye, out _, Vector3.Distance(Feet, eye.origin) - 1f),
            "Cover must cross the camera ray behind the character");
        yield return new InputStep(1.1f);
        Check(receiver.hits == 1 && !Active<PlayerProjectile>().Any(), "A wall behind the player cancelled a hip shot");
        ClearFixture();

        yield return new InputStep(.52f, buttons: Right);
        CoverSight();
        yield return new InputStep(.36f, buttons: Both);
        yield return new InputStep(.38f, buttons: Right);
        var held = Active<PlayerProjectile>();
        Check(held.Length == 1 && !held[0].enabled && Mathf.Abs(View.fieldOfView - 44f) < .1f,
            "A blocked shot should keep the held shoulder view");
        ClearFixture();
        yield return new InputStep(.38f);
        Check(Active<PlayerProjectile>().Length == 0 && Mathf.Approximately(View.fieldOfView, fov),
            "Releasing the blocked sight left an arrow or a zoomed camera");

        // Cancels happen before the corresponding animation reaches its release frame.
        yield return new InputStep(.11f, Key.Digit4, Left);
        yield return new InputStep(.2f, Key.Digit5);
        Check(Active<Bomb>().Length == 0, "Cancelled throw left a prop");
        yield return new InputStep(.1f, buttons: Left);
        yield return new InputStep(.5f, Key.Digit1);
        Check(Active<PlayerProjectile>().Length == 0, "Spell emitted after a slot switch");

        Target(Feet + Vector3.up + Forward * 5.3f);
        yield return new InputStep(.06f, Key.Digit4, Left);
        yield return new InputStep(1.55f);
        Check(receiver.hits == 1 && receiver.total == 100f && Active<Bomb>().Length == 0,
            "Direct throw did not trigger exactly once");
        // Tiny differences in contact time can send a rolling prop over the
        // edge of the narrow pier. Use a level surface above its bollards so
        // the side wall is the only difference between these two trials.
        var sideTarget = Feet + Vector3.up * 1.6f + player.transform.right * 2.8f + Forward * 15.3f;
        foreach (bool covered in new[] { false, true })
        {
            Target(sideTarget);
            deck = new GameObject("Temporary flat test surface");
            deck.transform.SetPositionAndRotation(Feet + Forward * 15f + Vector3.up * .7f, player.transform.rotation);
            deck.AddComponent<BoxCollider>().size = new Vector3(7f, .2f, 24f);
            Physics.SyncTransforms();
            if (covered)
            {
                Cover(1f);
                wall.transform.position = sideTarget - player.transform.right * 1.4f;
                wall.GetComponent<BoxCollider>().size = new Vector3(.1f, 3.8f, 12f);
                Physics.SyncTransforms();
            }
            yield return new InputStep(.06f, buttons: Left);
            yield return new InputStep(1.3f);
            Check(receiver.hits == 0 && Active<Bomb>().Length == 1, "Ground contact ended the timer early");
            yield return new InputStep(1.65f);
            var rolling = Active<Bomb>().Single();
            var center = rolling.GetComponent<Collider>().bounds.center;
            var toReceiver = sideTarget - center;
            Check(toReceiver.magnitude < rolling.radius, "Fixture outside the area effect");
            Check(Physics.Raycast(center, toReceiver, toReceiver.magnitude, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore) == covered, "Unintended obstruction in the test lane");
            yield return new InputStep(.8f);
            Check(!Active<Bomb>().Any(), "Delayed throw did not expire");
            if (covered) Check(receiver.hits == 0, "Area effect passed through cover");
            else Check(receiver.hits == 1 && receiver.total == 100f, "No or duplicate delayed area contact");
        }
        ClearFixture();

        yield return new InputStep(.6f, Key.Digit3, Both);
        yield return new InputStep(.1f, Key.LeftCtrl, Both);
        Check(Active<PlayerProjectile>().Length == 0, "Dodge failed to cancel draw");
        yield return new InputStep(.78f);
        Check(Mathf.Approximately(View.fieldOfView, fov) && Mathf.Approximately(player.movementSpeed, speed),
            "Dodge left the camera or base speed in aim mode");
        yield return new InputStep(.1f, Key.Digit3);
        yield return new InputStep(.18f);
        Check(player.currentWeapon == -1 && !player.activeWeapon, "Slot did not holster");
        Check(Active<Bomb>().Length == 0 && Active<PlayerProjectile>().Length == 0, "Stale projectile");
    }

    // Run from a fresh Level2. All movement and aim changes are ordinary
    // keyboard/mouse input. Keep the four non-bow actions on the same course.
    private static IEnumerable<InputStep> Directions()
    {
        // Walk to the open end of the pier. The railings either side of
        // the spawn point intercept legitimate side throws.
        yield return new InputStep(.24f);
        foreach (var step in FacePier()) yield return step;
        float limit = Time.time + 7f;
        while (Feet.z < 171.1f && Time.time < limit)
        {
            Key key = Feet.x > 102f ? Key.A : Feet.x < 101.5f ? Key.D : Key.W;
            yield return new InputStep(.001f, key);
        }
        yield return new InputStep(.65f);
        Check(Feet.z >= 171f && player.onSurface, $"Did not reach the far end of the pier {Feet}");
        var front = Vector3.ProjectOnPlane(View.transform.forward, Vector3.up).normalized;
        var right = Vector3.Cross(Vector3.up, front);
        yield return new InputStep(.28f, Key.Digit1);
        Target(Feet + Vector3.up + right * 1.05f);
        yield return new InputStep(.001f, Key.D, Left);
        yield return new InputStep(.31f);
        Check(receiver.hits == 1 && Vector3.Dot(Forward, right) > .97f, "First jab did not reach the right side");
        Target(Feet + Vector3.up - right * 1.05f);
        yield return new InputStep(.001f, Key.A, Left);
        yield return new InputStep(1.4f);
        Check(receiver.hits == 1 && Vector3.Dot(Forward, -right) > .97f, "Buffered punch lost its own direction");
        ClearFixture();

        // A narrow body at the outside of the swing catches gaps between
        // poses. The same combo must still hit only once per move.
        yield return new InputStep(.28f, Key.Digit2);
        Target(Feet + Vector3.up * .96f + front * 1.55f, capsuleOnly: true);
        foreach (float spacing in new[] { .42f, .47f, .54f, .56f, 1.8f })
        {
            yield return new InputStep(.04f, buttons: Left);
            yield return new InputStep(spacing);
        }
        Check(receiver.hits == 5 && receiver.total == 150f, $"Sword edge hits {receiver.hits}/5");
        Target(Feet + Vector3.up - front * 1.05f);
        yield return new InputStep(.05f, buttons: Left);
        yield return new InputStep(1.25f);
        Check(receiver.hits == 0, "The backswing struck a target entirely behind the player");
        ClearFixture();

        foreach (var slot in new[] { Key.Digit1, Key.Digit2, Key.Digit4, Key.Digit5 })
        {
            yield return new InputStep(.28f, slot);
            float reach = slot == Key.Digit4 ? 4.15f : slot == Key.Digit5 ? 3.25f : 1.06f;
            float near = slot == Key.Digit4 || slot == Key.Digit5 ? 1.03f : .79f;
            float far = slot == Key.Digit1 ? 1.3f : slot == Key.Digit2 ? 1.52f : reach;
            float angle = slot == Key.Digit1 || slot == Key.Digit2 ? 15f : 6f;
            var probes = new (string name, Key key, float yaw, float distance, float hold)[]
            {
                ("front", Key.None, 0, reach, .017f),
                ("outer", Key.None, 0, far, .017f),
                ("close", Key.None, 0, near, .017f),
                ("left edge", Key.None, -angle, reach, .017f),
                ("right edge", Key.None, angle, reach, .017f),
                ("right", Key.D, 90, reach, .001f),
                ("camera after right", Key.None, 0, reach, .017f),
                ("left", Key.A, -90, reach, .001f),
                ("forward", Key.W, 0, reach, .001f),
                ("back", Key.S, 180, reach, .001f),
                ("moving", Key.W, 0, reach, .27f)
            };
            foreach (var probe in probes)
            {
                var view = Vector3.ProjectOnPlane(View.transform.forward, Vector3.up).normalized;
                var direction = Quaternion.AngleAxis(probe.yaw, Vector3.up) * view;
                Target(Feet + Vector3.up * 1.03f + direction * probe.distance);
                yield return new InputStep(probe.hold, probe.key, Left);
                yield return new InputStep(1.23f - probe.hold);
                string label = $"{slot} {probe.name}";
                Check(receiver.hits == 1, $"{label} registered {receiver.hits} hits");
                var facing = probe.key == Key.None ? view : direction;
                Check(Vector3.Dot(Forward, facing) > .98f, $"{label} ended {Vector3.Angle(facing, Forward):F1} degrees off");
                ClearFixture();
                yield return new InputStep(.16f);
            }
        }
        yield return new InputStep(.16f, Key.Digit5);
        yield return new InputStep(.28f);
        Check(player.currentWeapon == -1 && !Active<Bomb>().Any() && !Active<PlayerProjectile>().Any(),
            "Directional tests left a prop or projectile behind");
    }

    private static IEnumerable<InputStep> RapidSwitches()
    {
        yield return new InputStep(.3f);
        for (int i = 0; i < 24; i++)
        {
            // Switch on mouse-up, even after a full draw, before the pose is released.
            yield return new InputStep(i % 3 == 0 ? .82f : .27f, Key.Digit3, Both);
            Check(player.currentWeapon == 2, "Failed draw");
            yield return new InputStep(.07f, Key.Digit4);
            Check(!Active<PlayerProjectile>().Any(), "Switching fired a queued arrow");
            yield return new InputStep(.075f, buttons: Left);
            Check(Active<Bomb>().Length == 1, "Throw did not start");
            yield return new InputStep(.07f, Key.Digit5);
            Check(!Active<Bomb>().Any(), "Interrupted throw left a bomb");
            yield return new InputStep(.09f, buttons: Left);
            yield return new InputStep(.07f, Key.Digit2);
            yield return new InputStep(.08f, buttons: Left);
            yield return new InputStep(.06f, Key.Digit1);
            yield return new InputStep(.09f, buttons: Left);
            yield return new InputStep(.08f);
            Check(player.currentWeapon == 0 && Mathf.Abs(View.fieldOfView - fov) < .1f, "Slow or stuck zoom");
            Check(!Active<PlayerProjectile>().Any() && !Active<Bomb>().Any(), "Interrupted move fired");
        }
        yield return new InputStep(.82f, Key.Digit3, Both);
        yield return new InputStep(.12f, Key.M, Both);
        yield return new InputStep(.45f);
        Check(UIController.BlocksGameplayInput, "Map failed to open");
        Check(!Active<PlayerProjectile>().Any(), "Action leaked into the map");
        yield return new InputStep(.13f, Key.M);
        yield return new InputStep(.55f);
        Check(!UIController.BlocksGameplayInput && Mathf.Abs(View.fieldOfView - fov) < .1f, "Zoom/controls stayed stuck after map");
        Check(player.currentWeapon == 2 && !Active<PlayerProjectile>().Any(), "Map changed the slot or fired");
        yield return new InputStep(.1f, Key.Digit5);
        int maxCount = 0;
        for (int i = 0; i < 10; i++)
        {
            yield return new InputStep(.08f, buttons: Left);
            yield return new InputStep(.44f);
            maxCount = Mathf.Max(maxCount, Active<PlayerProjectile>().Length);
            yield return new InputStep(.52f);
            Check(player.currentWeapon == 4 && player.activeWeapon.GetComponent<MagicAttack>().isActiveAndEnabled, "Spell disabled");
        }
        yield return new InputStep(4.1f);
        Check(maxCount > 0 && !Active<PlayerProjectile>().Any(), "Spell did not release or recycle");
        var total = Object.FindObjectsByType<PlayerProjectile>(FindObjectsInactive.Include).Length;
        Check(total < 8, $"Too many projectile instances for these shots: {total}");
        yield return new InputStep(.12f, Key.Digit5);
        yield return new InputStep(.35f);
        Check(player.currentWeapon == -1 && Mathf.Approximately(player.movementSpeed, speed), "Final holster failed");
    }

    private static void Tick()
    {
        if (done || InputState.currentUpdateType != InputUpdateType.Dynamic) return;
        try
        {
            frames++;
            if (keepZoom && Mathf.Abs(View.fieldOfView - 44f) > .1f)
                throw new InvalidOperationException($"Zoom popped at frame {frames}");
            // M pauses the simulation. Continue sending actual input to close the map.
            remaining -= Time.timeScale == 0f ? Time.unscaledDeltaTime : Time.deltaTime;
            bool first = remaining <= 0f;
            if (first)
            {
                if (!steps.MoveNext()) { done = true; return; }
                remaining = steps.Current.duration;
            }
            var input = steps.Current;
            keys.MakeCurrent();
            mouse.MakeCurrent();
            InputState.Change(keys, input.key == Key.None ? new KeyboardState() : new KeyboardState(input.key));
            InputState.Change(mouse, new MouseState
            {
                position = new Vector2(Screen.width * .5f, Screen.height * .5f),
                delta = first ? input.delta : Vector2.zero,
                buttons = input.buttons
            });
        }
        catch (Exception ex) { failure = ex; done = true; }
    }

    public static async Task<string> Run(int fps, bool stress = false, bool directions = false)
    {
        player = PlayerController.instance;
        if (!Application.isPlaying || EditorApplication.isPaused || !player || !player.onSurface ||
            SceneManager.GetActiveScene().name != "Level2" || player.activeWeapon ||
            Vector3.Distance(Feet, new Vector3(102.01f, 47.39f, 153.43f)) > .25f ||
            UIController.BlocksGameplayInput || (TimelineManager.Instance && TimelineManager.Instance.IsPlayingCinematic))
            throw new InvalidOperationException("Start a fresh Level2, wait for the intro to finish and leave the player at spawn.");

        var previousKeys = Keyboard.current;
        var previousMouse = Mouse.current;
        int capture = Time.captureFramerate;
        bool background = Application.runInBackground;
        float start = Time.realtimeSinceStartup;
        checks = frames = 0;
        done = keepZoom = false;
        failure = null;
        remaining = 0f;
        fov = View.fieldOfView;
        speed = player.movementSpeed;
        try
        {
            Application.runInBackground = true;
            Time.captureFramerate = fps;
            keys = InputSystem.AddDevice<Keyboard>("Combat QA keyboard");
            mouse = InputSystem.AddDevice<Mouse>("Combat QA mouse");
            steps = (stress ? RapidSwitches() : directions ? Directions() : Scenario()).GetEnumerator();
            InputSystem.onAfterUpdate += Tick;
            while (!done && Application.isPlaying && !EditorApplication.isPaused &&
                Time.realtimeSinceStartup - start < 150f) await Task.Delay(50);
            if (failure != null) throw failure;
            if (!done) throw new InvalidOperationException($"Test interrupted at frame {frames}");
            return $"PASS: {checks} keyboard/mouse checks, {frames} frames, {fps} Hz simulation.";
        }
        finally
        {
            InputSystem.onAfterUpdate -= Tick;
            steps?.Dispose();
            ClearFixture();
            if (keys != null && keys.added) InputSystem.RemoveDevice(keys);
            if (mouse != null && mouse.added) InputSystem.RemoveDevice(mouse);
            if (previousKeys != null && previousKeys.added) previousKeys.MakeCurrent();
            if (previousMouse != null && previousMouse.added) previousMouse.MakeCurrent();
            Time.captureFramerate = capture;
            Application.runInBackground = background;
        }
    }
}

return await CombatInputChecks.Run(30);
