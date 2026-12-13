using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// Sample the hand and the final output of the Cinemachine brain (order 100) together.
[DefaultExecutionOrder(150)]
public class BowManager : PlayerAttack
{
    public GameObject arrowPrefab;
    public GameObject bow;
    public Transform firePoint;
    [Min(1f)] public float shootForce = 32f;
    private const float FreeRange = 14f;
    [Min(.05f)] public float minChargeTime = .3f;
    [Min(.1f)] public float fullChargeTime = .7f;

    private static readonly int Carry = Animator.StringToHash("Base Layer.BowArrow.BowArrowHoldingTree");
    private static readonly int Aim = Animator.StringToHash("Base Layer.BowArrow.Aim");
    private static readonly int Draw = Animator.StringToHash("Bow Action.Draw");
    private static readonly int Release = Animator.StringToHash("Bow Action.Release");
    private static readonly int StrafeX = Animator.StringToHash("BowX");
    private static readonly int StrafeY = Animator.StringToHash("BowY");
    private enum Phase { Carry, Drawing, Ready, Releasing }
    private Phase phase;
    private int upper;
    private BowAimCamera shoulder;
    private PlayerProjectile prefab, arrow;
    private readonly Stack<PlayerProjectile> inactive = new();
    private Transform chest, hand;
    private BowRig rig;
    private bool reloading;
    // Each pull remembers its own duration. A second tap can finish while
    // the hands are still drawing the first one, but no unbounded backlog.
    private struct Pull
    {
        private float start;
        public bool Held { get; private set; }
        public bool Released { get; private set; }
        public bool Active => Held || Released;
        public float Charge { get; private set; }

        public void Press()
        {
            start = Time.time;
            Held = true;
        }

        public void Sample(bool down, float duration)
        {
            if (!Held) return;
            Charge = Mathf.Clamp01((Time.time - start) / duration);
            if (down) return;
            Held = false;
            Released = true;
        }
    }

    private bool aiming;
    private Pull current, next;
    private float drawnAt, poseWeight, elevation;
    private Quaternion armCorrection = Quaternion.identity;
    protected override int Stance => Carry;
    protected override GameObject Prop => bow;
    internal override bool Busy => phase != Phase.Carry;
    internal override Vector3 Facing(Vector3 movement, Vector3 view) => view;
    internal override float MovementScale => Busy ? .36f : 1f;

    internal override bool CanEquip(PlayerController player)
    {
        if (!base.CanEquip(player) || !player.cam || !bow || !firePoint ||
            !bow.TryGetComponent(out rig) || !rig.IsBound ||
            !firePoint.IsChildOf(player.transform) || !arrowPrefab ||
            !arrowPrefab.TryGetComponent(out prefab) || prefab.gravity <= 0f || shootForce <= 0f || !anim.HasState(0, Aim))
            return false;

        upper = anim.GetLayerIndex("Bow Action");
        return upper > 0 && anim.HasState(upper, Draw) && anim.HasState(upper, Release);
    }

    protected override void OnEquipped()
    {
        if (!anim.isHuman) return;
        hand = anim.GetBoneTransform(HumanBodyBones.RightMiddleProximal);
        if (!hand) hand = anim.GetBoneTransform(HumanBodyBones.RightHand);
        chest = anim.GetBoneTransform(HumanBodyBones.Chest);
    }

    protected override void OnUnequipped() => shoulder = null;

    protected override void ReadInput(Mouse mouse)
    {
        if (mouse == null || !Owner.cam)
        {
            if (Busy) Lower(true);
            return;
        }

        bool right = mouse.rightButton.isPressed;
        var left = mouse.leftButton;

        if (left.wasPressedThisFrame)
        {
            if (!current.Active) current.Press();
            else if (current.Released && !next.Active && phase == Phase.Drawing) next.Press();
        }
        float duration = Mathf.Max(fullChargeTime, minChargeTime);
        current.Sample(left.isPressed, duration);
        next.Sample(left.isPressed, duration);

        // Releasing RMB while LMB is still held cancels. If LMB was already
        // released (including this frame), finish the requested aimed shot.
        if (aiming && !right && !current.Released)
        {
            if (shoulder) shoulder.End(false);
            aiming = false;
            if (phase != Phase.Releasing)
            {
                Lower(false);
                return;
            }
            current = next = default;
            if (WeaponManager.instance) WeaponManager.instance.SetAim(false, 0f, false, false);
        }
        aiming = right || (aiming && current.Released);
        if (aiming)
        {
            if (!shoulder) shoulder = BowAimCamera.Find(Owner);
            if (shoulder) shoulder.Aim(right ? mouse.delta.ReadValue() : Vector2.zero);
        }

        // Change phases before the Animator runs. Reading its new state on the
        // same LateUpdate as Play() would see the previous release and drop ADS.
        if (!Busy || (phase == Phase.Releasing && Pose(upper).normalizedTime >= .68f))
        {
            if (aiming || current.Active) BeginDraw();
            else if (Busy) Lower(false);
        }
        var axis = Busy ? PlayerController.ReadMovement() : Vector2.zero;
        anim.SetFloat(StrafeX, axis.x, .075f, Time.deltaTime);
        anim.SetFloat(StrafeY, axis.y, .075f, Time.deltaTime);
    }

    private void BeginDraw()
    {
        reloading = phase == Phase.Releasing;
        if (!Busy)
        {
            Blend(Aim, .16f);
            elevation = aiming ? Mathf.DeltaAngle(0f, Owner.cam.transform.eulerAngles.x) : 0f;
        }
        phase = Phase.Drawing;
        drawnAt = Time.time;
        // Skip the long idle lead-in. Keep the layer active between consecutive shots.
        if (reloading) anim.CrossFade(Draw, .19f, upper, .36f);
        else
        {
            anim.Play(Draw, upper, .36f);
            anim.SetLayerWeight(upper, .05f);
        }
    }

    protected override void EvaluatePose()
    {
        if (!Busy) return;
        if (phase == Phase.Releasing)
        {
            float progress = Pose(upper).normalizedTime;
            rig.Release(Mathf.InverseLerp(0f, .43f, progress));
            ApplyPitch(aiming ? 1f : 1f - Mathf.SmoothStep(0f, 1f, progress));
            if (chest)
                chest.rotation = Quaternion.Slerp(armCorrection, Quaternion.identity, progress * 2f) * chest.rotation;
            return;
        }
        float pull = 1f;
        if (phase == Phase.Drawing)
        {
            var draw = Pose(upper);
            if (draw.fullPathHash != Draw) { Lower(false); return; }
            float t = draw.normalizedTime;
            // Allow the authored draw to settle into the looping aim pose.
            float weight = (reloading ? 1f : Mathf.InverseLerp(.36f, .51f, t)) * (1f - Mathf.InverseLerp(.77f, .92f, t));
            pull = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.61f, .8f, t));
            anim.SetLayerWeight(upper, weight);
            if (t >= .92f && Time.time - drawnAt >= minChargeTime) phase = Phase.Ready;
        }
        ApplyPitch(1f);
        // Nock as the animated fingers reach the string, never in mid-air.
        if (pull <= 0f)
        {
            if (WeaponManager.instance) WeaponManager.instance.SetAim(aiming, current.Charge, false, false, aiming && current.Held);
            return;
        }
        if (!arrow) arrow = PlayerProjectile.Rent(prefab, Owner, inactive);

        var camera = Owner.cam;
        Vector3 body = Owner.transform.position + Vector3.up * 1.35f;
        // FreeLook points back at the character. A quick shot uses the
        // camera's horizontal heading from chest height, never the ground
        // under the character. Only the shoulder view uses centre-screen aim.
        var sight = aiming
            ? camera.ViewportPointToRay(new Vector3(.5f, .5f, 0f))
            : new Ray(body, Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up).normalized);
        float strength = Mathf.Lerp(.7f, 1f, current.Charge);
        float speed = shootForce * strength;
        float range = speed * arrow.lifetime;
        bool hit = CombatQuery.Cast(Owner, sight, range, 0f, out var centre, out var target);
        Vector3 tail = hand ? hand.position : firePoint.position - sight.direction * arrow.tipOffset * 2f;
        Vector3 point = hit ? centre.point : sight.GetPoint(FreeRange);
        bool behind = Vector3.Dot(point - tail, sight.direction) <= .01f;
        bool reachable = TryPath(tail, point, speed, out var path, out float travel);
        if (!reachable || behind)
        {
            // Keep the shot in the direction of the sight for sky or out-of-range
            // targets. No homing or corrections after the arrow has left the hand.
            point = sight.GetPoint(FreeRange);
            if (!TryPath(tail, point, speed, out path, out travel))
                path = new ProjectilePath(tail + sight.direction * (2f * arrow.tipOffset),
                    sight.direction * speed, arrow.gravity);
        }

        AlignArrow(tail, point, speed, pull, ref path, ref travel);

        // At arm's length an over-the-shoulder ray can touch the target
        // before it reaches the fingers. Limit the initial sweep to that
        // surface. The same chest-to-tip test still resolves cover first.
        if (aiming && target != null && (behind || travel <= 0f))
        {
            var offset = centre.point - body;
            float length = arrow.tipOffset * 2f;
            if (offset.sqrMagnitude <= length * length && Vector3.Dot(offset, Owner.transform.forward) > 0f)
                path = new ProjectilePath(centre.point, path.Velocity, path.Gravity);
        }

        Vector3 span = path.Tip - body;
        bool blocked = behind || (target != null && !reachable);
        bool onTarget = target != null;
        if (CombatQuery.Cast(Owner, new Ray(body, span), span.magnitude, arrow.radius, out var close, out var near))
        {
            blocked = near == null;
            onTarget = near != null;
            point = close.point;
        }
        else if (!blocked && onTarget)
        {
            // A low ceiling can catch the arc even with a clear centre ray.
            blocked = !path.Cast(Owner, 0f, travel, arrow.radius, out _, out var first, out _) || first != target;
        }
        if (WeaponManager.instance)
        {
            Vector3 anchor = aiming ? new Vector3(.5f, .5f) : camera.WorldToViewportPoint(point);
            WeaponManager.instance.SetAim(true, current.Charge, onTarget, blocked, aiming && current.Held, anchor);
        }
        if (!current.Released || phase != Phase.Ready) return;
        if (behind && target == null)
        {
            current = next;
            next = default;
            if (!aiming) Lower(false);
            return;
        }

        var shot = arrow;
        arrow = null;
        current = next;
        next = default;
        phase = Phase.Releasing;
        anim.Play(Release, upper, 0f);
        anim.SetLayerWeight(upper, 1f);
        rig.Release(0f);
        shot.Fly(path, strength);
        if (Owner.Feedback) Owner.Feedback.Release();
        if (WeaponManager.instance) WeaponManager.instance.SetAim(aiming, current.Charge, false, false, aiming && current.Held);
    }

    private void AlignArrow(Vector3 tail, Vector3 point, float speed, float pull,
        ref ProjectilePath path, ref float travel)
    {
        // Retargeting and the strafe blend change the angle between the hands.
        // Match that angle to the initial tangent, then solve once more from
        // the corrected fingertips. Keep extreme close shots anatomically bounded.
        var orientation = Quaternion.LookRotation(path.Velocity);
        if (hand && chest)
        {
            var correction = Quaternion.FromToRotation(rig.Shaft(tail, orientation), path.Velocity);
            armCorrection = Quaternion.RotateTowards(Quaternion.identity, correction, 14f * pull);
            chest.rotation = armCorrection * chest.rotation;
            tail = hand.position;
            if (TryPath(tail, point, speed, out var aligned, out float time))
            {
                path = aligned;
                travel = time;
                orientation = Quaternion.LookRotation(path.Velocity);
            }
        }
        elevation = Mathf.DeltaAngle(0f, orientation.eulerAngles.x);
        var direction = rig.Draw(tail, orientation, pull);
        arrow.transform.SetPositionAndRotation(tail + direction * arrow.tipOffset, Quaternion.LookRotation(direction));
    }

    private bool TryPath(Vector3 tail, Vector3 destination, float speed, out ProjectilePath path, out float time)
    {
        // The nocked arrow is almost a metre long. Account for the tip's
        // displacement when the bow tilts to compensate for the arc.
        float length = arrow.tipOffset * 2f;
        Vector3 forward = (destination - tail).normalized;
        var tip = tail + forward * length;
        if (Vector3.Dot(destination - tip, forward) <= 0f)
        {
            time = 0f;
            path = new ProjectilePath(tip, forward * speed, arrow.gravity);
            return forward.sqrMagnitude > .01f;
        }
        if (!ProjectilePath.TryAim(tip, destination, speed, arrow.gravity, arrow.lifetime, out path, out time))
            return false;
        tip = tail + path.Velocity.normalized * length;
        return ProjectilePath.TryAim(tip, destination, speed, arrow.gravity, arrow.lifetime, out path, out time);
    }

    // Animator has just written a fresh humanoid pose. Adjust only the upper
    // spine so the retargeted hands and bow follow steep camera angles together.
    private void ApplyPitch(float goal)
    {
        if (!chest) return;
        poseWeight = Mathf.MoveTowards(poseWeight, goal, 6f * Time.deltaTime);
        float pitch = elevation;
        chest.rotation = Quaternion.AngleAxis(Mathf.Clamp(pitch, -43f, 48f) * poseWeight,
            Owner.transform.right) * chest.rotation;
    }

    private void Lower(bool immediate)
    {
        if (shoulder) shoulder.End(immediate);
        if (arrow) arrow.Recycle();
        if (rig && rig.isActiveAndEnabled) rig.Release(1f);
        arrow = null;
        phase = Phase.Carry;
        aiming = false;
        current = next = default;
        poseWeight = elevation = 0f;
        armCorrection = Quaternion.identity;
        if (anim && anim.isActiveAndEnabled)
        {
            anim.SetLayerWeight(upper, 0f);
            anim.SetFloat(StrafeX, 0f);
            anim.SetFloat(StrafeY, 0f);
            if (!immediate) Blend(Carry, .16f);
        }
        if (WeaponManager.instance) WeaponManager.instance.SetAim(false, 0f, false, false);
    }

    protected override void CancelAction() => Lower(true);
}
