using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerController : MonoBehaviour
{
    public static PlayerController instance;
    public float movementSpeed = 3f;
    public Camera cam;

    public float rotSpeed = 450f;

    Animator anim;
    CharacterController CC;
    private Transform leftFoot;
    private Transform rightFoot;
    private Vector3 spawnPosition;
    private Quaternion spawnRotation;

    public bool canMove;

    [Header("SurfaceCheck")]
    public float surfaceCheckRadius = 0.1f;
    public Vector3 surfaceCheckOffset;
    public LayerMask surfaceLayer;
    public bool onSurface;

    [Header("Falling Gravity")]
    [SerializeField] float fallingSpeed;
    [Tooltip("Falling below this world height uses the normal checkpoint recovery. Set above the seabed for island levels.")]
    [SerializeField] private float fallLimit = -40f;
    [SerializeField] Vector3 moveDir;

    [Header("Weapon Switch")]
    public Weapon activeWeapon;
    public List<Weapon> allWeapons = new List<Weapon>();
    public int currentWeapon = -1;
    private PlayerAttack attack;
    internal CombatFeedback Feedback { get; private set; }
    private bool PerformingMove => isRolling || isDashing || isJumping;
    internal bool CanAttack => instance == this && canMove && CC.enabled && !PerformingMove &&
        !ActionsLocked && Time.timeScale > 0f;

    [Header("Jump / Dash / Roll Settings")]
    public float jumpForce = 5f;
    public float dashSpeed = 15f;
    public float dashDuration = 0.5f;
    public float rollSpeed = 7f;
    public float rollDuration = 0.5f;

    private bool isJumping = false;
    private const float JumpBufferTime = 0.13f;
    private float jumpExpiresAt = -1f;
    private bool isDashing = false;
    private bool isRolling = false;
    private Vector3 actionVelocity;
    private float slowUntil;
    private float slowMultiplier = 1f;
    private float WalkMultiplier => Time.time < slowUntil ? slowMultiplier : 1f;
    private Vector3 standingCenter;
    private float standingHeight;
    private readonly Collider[] headroom = new Collider[12];
    public bool IsClimbing { get; private set; }
    // Without animation root motion a climb cannot move the body. Leave Space for a normal jump.
    public bool CanStartParkour => canMove && onSurface && CC.enabled && anim != null && anim.applyRootMotion && !ActionsLocked &&
                                   !PerformingMove && (attack == null || !attack.Busy);

    [Header("技能使用")]
    [SerializeField] private float dashSkillCost = 30f;

    private void Awake()
    {
        CC = GetComponent<CharacterController>();
        Feedback = GetComponent<CombatFeedback>();
        standingCenter = CC.center;
        standingHeight = CC.height;
        anim = GetComponent<Animator>();
        if (anim != null && anim.isHuman)
        {
            leftFoot = anim.GetBoneTransform(HumanBodyBones.LeftFoot);
            rightFoot = anim.GetBoneTransform(HumanBodyBones.RightFoot);
        }
        if (activeWeapon == null) currentWeapon = -1;
        spawnPosition = transform.position;
        spawnRotation = transform.rotation;
    }

    private void OnEnable()
    {
        instance = this;
    }

    private void OnDisable()
    {
        if (attack != null) attack.Suspend();
        if (instance == this) instance = null;
    }

    // Equipment and ice apply independent multipliers. Neither writes the player's base speed.
    internal void ApplySlowEffect(float multiplier, float duration)
    {
        slowMultiplier = Mathf.Clamp01(multiplier);
        slowUntil = Time.time + Mathf.Max(0f, duration);
    }

    public void Relocate(Vector3 position, Quaternion rotation)
    {
        slowUntil = 0f;
        HaltMoves();
        onSurface = false;
        var parent = transform.parent;
        if (parent != null && parent.TryGetComponent<Boat>(out var boat) &&
            boat.TryDisembark(this, position, rotation)) return;

        bool restoreController = CC.enabled;
        if (restoreController) CC.enabled = false;
        transform.SetPositionAndRotation(position, rotation);
        if (restoreController) CC.enabled = true;
    }

    public void RespawnAtStart()
    {
        Relocate(spawnPosition, spawnRotation);
    }

    // Where the player started this scene (RespawnAtStart puts the player back here).
    internal Vector3 SpawnPosition => spawnPosition;

    private void Start()
    {
        Cursor.lockState = CursorLockMode.Locked;
        canMove = true; // 默认允许移动
    }

    // Menus, lessons, cinematics and any open conversation (also while it waits behind the shop) hold the
    // player in place: no walking, jumping, dashing, weapon switching or attacking. The camera stays free.
    internal static bool ControlLocked =>
        UIController.BlocksGameplayInput ||
        (TimelineManager.Instance != null &&
         (TimelineManager.Instance.IsPlayingLesson || TimelineManager.Instance.IsPlayingTimeline)) ||
        (DialogueManager.Instance != null && DialogueManager.Instance.IsOpen);

    // Set by Boat while the player rides it: the body stays on the deck and the keys steer the boat.
    internal bool IsAboard { get; set; }

    // Everything the body does (walking, jumping, dashing, rolling, weapons, parkour) also stops aboard.
    internal static bool ActionsLocked => ControlLocked || (instance != null && (instance.IsAboard || instance.IsClimbing));

    // Update is called once per frame
    void Update()
    {
        // Only the current scene's player can act on the shared health pool.
        if (instance != this) return;
        if (ActionsLocked)
        {
            if (attack != null) attack.Suspend();
            jumpExpiresAt = -1f;
            anim.SetFloat("Speed", 0);
            return;
        }
        if (CC.enabled && transform.position.y < fallLimit && PlayerHealthSystem.instance != null)
        {
            var health = PlayerHealthSystem.instance;
            health.TakeDamage(health.CurrentHealth);
            return;
        }
        if (!PerformingMove) DoAttack();
        PlayerMovement();
        SurfaceCheck();

        // Jump
        var keys = Keyboard.current;
        if (keys == null || !CC.enabled) return;
        // A key press can land one frame before the capsule regains support on a sloped rock.
        if (keys.spaceKey.wasPressedThisFrame && !isRolling && !isDashing)
            jumpExpiresAt = Time.time + JumpBufferTime;
        if (onSurface && Time.time <= jumpExpiresAt && !isJumping && !isDashing && !isRolling)
        {
            jumpExpiresAt = -1f;
            StartCoroutine(Jump());
        }

        // Dash
        if (keys.leftShiftKey.wasPressedThisFrame && onSurface && !isDashing && !isJumping && !isRolling)
        {
            if (PlayerHealthSystem.instance.HasEnoughSkillPoints(dashSkillCost))
            {
                if (PlayerHealthSystem.instance.ConsumeSkillPoints(dashSkillCost))
                {
                    StartCoroutine(Dash());
                }
            }
            else
            { 
                if (UIManager.instance != null)
                {
                    UIManager.instance.ShowNotification("Insufficient skill points!", 2f);
                }
            }
        }

        // Roll
        if (keys.leftCtrlKey.wasPressedThisFrame && onSurface && !isRolling && !isJumping && !isDashing)
        {
            StartCoroutine(Roll());
        }
    }

    // Check again after menus, timeline triggers and movement have processed this frame.
    private void OnApplicationFocus(bool focused)
    {
        if (!focused && attack != null) attack.Suspend();
    }

    // WASD or the arrow keys, plus the gamepad's left stick, read through the Input System.
    internal static Vector2 ReadMovement()
    {
        Vector2 steer = Vector2.zero;
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null)
        {
            if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed) steer.y += 1f;
            if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed) steer.y -= 1f;
            if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed) steer.x += 1f;
            if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed) steer.x -= 1f;
        }

        Gamepad gamepad = Gamepad.current;
        if (gamepad != null) steer += gamepad.leftStick.ReadValue();

        return Vector2.ClampMagnitude(steer, 1f);
    }

    internal Vector3 ViewHeading
    {
        get
        {
            var forward = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up);
            return forward.sqrMagnitude > .0001f ? forward.normalized : transform.forward;
        }
    }

    internal static Vector3 WorldDirection(Vector2 input, Vector3 heading) =>
        heading * input.y + Vector3.Cross(Vector3.up, heading) * input.x;

    void PlayerMovement()
    {
        // 检查是否允许移动
        if (!canMove)
        {
            // 如果不能移动，设置动画速度为0并返回
            anim.SetFloat("Speed", 0, 0.2f, Time.deltaTime);
            return;
        }

        Vector2 input = ReadMovement();

        var camForward = ViewHeading;
        var movement = WorldDirection(input, camForward);
        float movementAmount = Mathf.Clamp01(movement.magnitude);

        // Rolling and dashing keep gravity on slopes and over ledges.
        bool inAction = isRolling || isDashing;
        float scale = inAction ? 1f : WalkMultiplier * (attack != null ? attack.MovementScale : 1f);
        Vector3 finalMove = inAction ? actionVelocity : movement.normalized * (movementSpeed * scale);

        bool blocked = false;
        if (CC.enabled)
        {
            var flags = MoveWithGravity(finalMove, Time.deltaTime);
            // Facing a wall must still turn the player, but a full running stride puts a foot through it.
            if ((flags & CollisionFlags.Sides) != 0 && !isJumping && !isDashing && !isRolling)
            {
                var horizontal = Vector3.ProjectOnPlane(CC.velocity, Vector3.up);
                blocked = horizontal.sqrMagnitude < 0.01f;
            }
        }

        // A planted step stops translation. The player can still direct
        // the wind-up, then the contact pose keeps its committed heading.
        bool attacking = attack && attack.Busy;
        var facing = attacking ? attack.Facing(movement, camForward) : movement;
        if (facing.sqrMagnitude > .0001f && (scale > 0f || attacking))
        {
            float turn = attacking ? Mathf.Max(rotSpeed, 1440f) : rotSpeed;
            transform.rotation = Quaternion.RotateTowards(transform.rotation,
                Quaternion.LookRotation(facing), turn * Time.deltaTime);
        }

        if (blocked) anim.SetFloat("Speed", 0f);
        else anim.SetFloat("Speed", movementAmount * scale, 0.2f, Time.deltaTime);
    }

    private CollisionFlags MoveWithGravity(Vector3 velocity, float elapsed)
    {
        // A hitch can consume the entire upward impulse before the first Move. Integrate
        // airborne motion in short intervals so the controller follows the arc of the jump.
        bool grounded = onSurface && fallingSpeed <= 0f;
        int steps = grounded ? 1 : Mathf.Clamp(Mathf.RoundToInt(elapsed * 60f), 1, 32);
        float dt = elapsed / steps;
        CollisionFlags flags = CollisionFlags.None;
        for (int i = 0; i < steps && CC.enabled; ++i)
        {
            fallingSpeed = grounded ? -2f : fallingSpeed + Physics.gravity.y * 2f * dt;
            velocity.y = fallingSpeed;
            flags = (flags & ~CollisionFlags.Below) | MoveBody(velocity * dt);
            if ((flags & CollisionFlags.Above) != 0 && fallingSpeed > 0f) fallingSpeed = 0f;
            grounded = (flags & CollisionFlags.Below) != 0 && fallingSpeed <= 0f;
            if (grounded) fallingSpeed = -2f;
        }
        return flags;
    }

    private CollisionFlags MoveBody(Vector3 displacement)
    {
        // A long frame can span both sides of a narrow crest. Sample the slope within the move.
        float stride = Mathf.Max(CC.radius, 0.1f);
        int steps = Mathf.Clamp(Mathf.CeilToInt(displacement.magnitude / stride), 1, 32);
        if (steps == 1) return CC.Move(displacement);

        var step = displacement / steps;
        CollisionFlags flags = CollisionFlags.None;
        for (int i = 0; i < steps; ++i)
        {
            // Keep side and ceiling contacts, but only the last step can still be supporting the player.
            flags = (flags & ~CollisionFlags.Below) | CC.Move(step);
            if (step.y > 0f && (flags & CollisionFlags.Above) != 0) step.y = 0f;
        }
        return flags;
    }

    void SurfaceCheck()
    {
        // A wall or trigger touching the foot is not a floor.
        onSurface = CC.enabled && fallingSpeed <= 0f && (CC.isGrounded ||
            (Physics.Raycast(transform.TransformPoint(surfaceCheckOffset) + Vector3.up * surfaceCheckRadius,
                 Vector3.down, out var hit, surfaceCheckRadius + surfaceCheckOffset.y + CC.skinWidth,
                 surfaceLayer, QueryTriggerInteraction.Ignore) && hit.normal.y >= Mathf.Cos(CC.slopeLimit * Mathf.Deg2Rad)));
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawSphere(transform.TransformPoint(surfaceCheckOffset), surfaceCheckRadius);
    }

    public void SetControl(bool hasControl)
    {
        if (!hasControl) HaltMoves();
        IsClimbing = !hasControl;
        fallingSpeed = 0f;
    }

    // Timeline owns its authored poses. Gameplay root motion must respect solid geometry.
    private void OnAnimatorMove()
    {
        if (anim == null || !anim.applyRootMotion) return;
        var timeline = TimelineManager.Instance;
        if (IsAboard || !CC.enabled || (timeline != null && timeline.IsPlayingCinematic))
        {
            anim.ApplyBuiltinRootMotion();
            return;
        }
        if (ControlLocked || PerformingMove || (attack != null && attack.Busy)) return;
        Vector3 delta = anim.deltaPosition;
        if (!IsClimbing) delta.y = 0f;
        if (delta.sqrMagnitude > 0.000001f) MoveBody(delta);
        transform.rotation *= anim.deltaRotation;
    }

    // The capsule stands on the slope at its centre. A planted foot can still sink on the uphill side.
    private void OnAnimatorIK(int layerIndex)
    {
        if (layerIndex != 0 || anim == null || !anim.isHuman) return;
        // On downhill strides and descending jumps a foot can touch the slope before the capsule lands.
        bool checkFeet = CC.enabled && (onSurface || fallingSpeed < 0f) &&
                         !ActionsLocked && !isRolling && !isDashing;
        LiftFoot(AvatarIKGoal.LeftFoot, leftFoot, anim.leftFeetBottomHeight, checkFeet);
        LiftFoot(AvatarIKGoal.RightFoot, rightFoot, anim.rightFeetBottomHeight, checkFeet);
    }

    private void LiftFoot(AvatarIKGoal foot, Transform bone, float soleHeight, bool checkFeet)
    {
        anim.SetIKPositionWeight(foot, 0f);
        if (!checkFeet || bone == null) return;
        // During a landing blend the IK goal can be over the low side of a ledge
        // while the animated ankle is still above the high side. Sample at the ankle.
        var ankle = bone.position;
        var root = transform.position;
        var scene = Physics.defaultPhysicsScene;
        var target = ankle;
        bool raised = ankle.y > root.y + CC.radius;
        if ((raised && onSurface && !isJumping) || (CC.collisionFlags & CollisionFlags.Sides) != 0)
            target = LimitFootReach(scene, root, ankle, CC.radius, surfaceLayer);
        if (target == ankle)
            target = GroundFoot(scene, CC, root, ankle, soleHeight, surfaceLayer);

        if (target == ankle) return;
        anim.SetIKPosition(foot, target);
        anim.SetIKPositionWeight(foot, 1f);
    }

    private static Vector3 GroundFoot(PhysicsScene scene, CharacterController body, Vector3 root,
        Vector3 ankle, float soleHeight, int mask)
    {
        // The trailing foot can be a step uphill when a run blends into a landing.
        // Start the ray above the correction range to keep its origin outside the slope.
        const float maxLift = 0.42f;
        float castHeight = maxLift + body.skinWidth;
        if (!scene.Raycast(ankle + Vector3.up * castHeight, Vector3.down, out var ground,
                castHeight + soleHeight, mask, QueryTriggerInteraction.Ignore) || ground.normal.y < .35f)
            return ankle;

        float lift = ground.point.y + soleHeight - ankle.y;
        if (lift <= 0f || lift > maxLift + soleHeight) return ankle;

        // A raised foot can still need support on a slope. Reject overhead planks
        // that are too high to reach from the body on a walkable grade plus one step.
        if (ankle.y > root.y + body.radius)
        {
            var rise = ground.point - root;
            rise.y -= body.stepOffset;
            if (rise.y > rise.magnitude * Mathf.Sin(body.slopeLimit * Mathf.Deg2Rad)) return ankle;
        }
        return ankle + Vector3.up * Mathf.Min(lift, maxLift);
    }

    // Sweep at ankle height. A low foot needs a smaller sphere to clear the floor.
    private static Vector3 LimitFootReach(PhysicsScene scene, Vector3 root, Vector3 ankle, float radius, int mask)
    {
        bool raised = ankle.y > root.y + radius;
        root.y = ankle.y;
        var offset = ankle - root;
        float minReach = raised ? radius : radius * .7f;
        if (offset.sqrMagnitude <= minReach * minReach) return ankle;

        // Allow for the shoe and the gap between the wreck's visible and collision meshes.
        float footRadius = raised ? .22f : .08f;
        float reach = offset.magnitude;
        var direction = offset / reach;
        if (!scene.SphereCast(root, footRadius, direction, out var hit, reach, mask, QueryTriggerInteraction.Ignore) ||
            hit.normal.y >= .35f || hit.rigidbody != null || hit.collider is CharacterController ||
            (hit.collider is CapsuleCollider && hit.collider.GetComponentInParent<IDamageable>() != null)) return ankle;

        return root + direction * Mathf.Max(0f, hit.distance - .05f);
    }

    // The departure takes the body: any jump, dash or roll in flight stops, and the player stands still.
    internal void HaltMoves()
    {
        if (attack != null) attack.Suspend();
        StopAllCoroutines();
        jumpExpiresAt = -1f;
        IsClimbing = false;
        if (isRolling) RestoreHeight();
        isJumping = isDashing = isRolling = false;
        fallingSpeed = 0f;
        if (anim == null) return;
        anim.SetBool("isJumping", false);
        anim.SetBool("isDashing", false);
        anim.SetBool("isRolling", false);
        anim.SetFloat("Speed", 0f);
    }

    internal void ConfirmHit(Vector3 point)
    {
        if (Feedback) Feedback.Impact(point);
        if (WeaponManager.instance) WeaponManager.instance.ConfirmHit();
    }

    internal static bool WeaponAttackPressed() => !ActionsLocked && Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;

    private Weapon TrainingWeapon(TrainingSkill skill)
    {
        int index = (int)skill;
        return index >= 0 && index < allWeapons.Count ? allWeapons[index] : null;
    }

    internal bool HasTrainingWeapon(TrainingSkill skill)
    {
        var weapon = TrainingWeapon(skill);
        if (weapon == null) return false;
        if (skill == TrainingSkill.Fist)
            return weapon.TryGetComponent<FistFight>(out var fist) && fist.anim != null;
        return skill == TrainingSkill.Sword && weapon.TryGetComponent<SwordManager>(out var sword) &&
               sword.playerCon == this && sword.anim != null && sword.sword != null &&
               sword.sword.TryGetComponent<Collider>(out _);
    }

    internal void SetTrainingWeaponUnlocked(TrainingSkill skill, bool learned)
    {
        var weapon = TrainingWeapon(skill);
        if (weapon == null) return;
        weapon.isUnlocked = learned;
        if (learned) return;
        if (activeWeapon == weapon) PutAway();
        else if (weapon.gameObject.activeSelf) weapon.gameObject.SetActive(false);
    }

    internal bool IsTrainingWeaponEquipped(TrainingSkill skill)
    {
        return activeWeapon != null && activeWeapon == TrainingWeapon(skill) && activeWeapon.isUnlocked;
    }

    private void PutAway()
    {
        if (attack != null) attack.Unequip();
        if (activeWeapon != null) activeWeapon.gameObject.SetActive(false);
        activeWeapon = null;
        attack = null;
        currentWeapon = -1;
        if (WeaponManager.instance != null) WeaponManager.instance.changeWeaponUI(-1);
    }

    public void SwitchWeaponTo(int weaponIndex)
    {
        if (!CanAttack || (uint)weaponIndex >= (uint)allWeapons.Count) return;
        var next = allWeapons[weaponIndex];
        if (next == null || !next.isUnlocked) return;
        if (activeWeapon == next)
        {
            PutAway();
            return;
        }

        // Validate before replacing the current slot. A broken binding must not lock the player.
        if (!next.TryGetComponent<PlayerAttack>(out var behaviour) ||
            !behaviour.enabled || !behaviour.CanEquip(this))
        {
            Debug.LogWarning($"Attack slot {weaponIndex + 1} is missing a required binding.", next);
            return;
        }
        if (activeWeapon != null) PutAway();
        currentWeapon = weaponIndex;
        activeWeapon = next;
        attack = behaviour;
        next.gameObject.SetActive(true);
        attack.Equip(this);
        if (WeaponManager.instance != null) WeaponManager.instance.changeWeaponUI(currentWeapon);
    }

    // Resolve the digit before the mouse, even if both were pressed on the same frame.
    public void DoAttack()
    {
        var keyboard = Keyboard.current;
        if (keyboard != null)
        {
            if (keyboard.digit1Key.wasPressedThisFrame) SwitchWeaponTo(0);
            else if (keyboard.digit2Key.wasPressedThisFrame) SwitchWeaponTo(1);
            else if (keyboard.digit3Key.wasPressedThisFrame) SwitchWeaponTo(2);
            else if (keyboard.digit4Key.wasPressedThisFrame) SwitchWeaponTo(3);
            else if (keyboard.digit5Key.wasPressedThisFrame) SwitchWeaponTo(4);
        }

        if (attack == null) return;
        if (!attack.isActiveAndEnabled) PutAway();
        else if (CanAttack) attack.Tick(Mouse.current);
        else attack.Suspend();
    }

    private static readonly int JumpState = Animator.StringToHash("Base Layer.NormalJump");
    private static readonly int DashState = Animator.StringToHash("Base Layer.Running");
    private static readonly int RollState = Animator.StringToHash("Base Layer.Sprinting Forward Roll");

    // Armed locomotion lives outside MovementTree. Blend straight into
    // traversal instead of inserting an idle pose between attack and dodge.
    private void InterruptForMovement(int state)
    {
        if (!attack) return;
        attack.Suspend(false);
        anim.CrossFadeInFixedTime(state, .075f, 0, 0f);
    }

    IEnumerator Jump()
    {
        InterruptForMovement(JumpState);
        isJumping = true;
        anim.SetBool("isJumping", true);

        fallingSpeed = jumpForce;
        onSurface = false;

        // The exit animation is driven by contact, not by a timer that can fire halfway down a ledge.
        do { yield return null; } while (!onSurface);

        anim.SetBool("isJumping", false);
        isJumping = false;
    }

    IEnumerator Dash()
    {
        InterruptForMovement(DashState);
        isDashing = true;
        anim.SetBool("isDashing", true);

        var input = ReadMovement();
        Vector3 dashDirection = Quaternion.Euler(0f, cam.transform.eulerAngles.y, 0f) * new Vector3(input.x, 0f, input.y).normalized;
        if (dashDirection == Vector3.zero) dashDirection = transform.forward; 

        actionVelocity = dashDirection * dashSpeed;
        yield return new WaitForSeconds(dashDuration);

        anim.SetBool("isDashing", false);
        isDashing = false;
    }



    IEnumerator Roll()
    {
        InterruptForMovement(RollState);
        isRolling = true;
        anim.SetBool("isRolling", true);

        // Keep the feet in place and only shorten the player's capsule. Rocks stay solid.
        float height = Mathf.Clamp(1f, 2f * CC.radius, standingHeight);
        CC.height = height;
        CC.center = standingCenter - Vector3.up * ((standingHeight - height) * .5f);
        actionVelocity = transform.forward * rollSpeed;
        yield return new WaitForSeconds(rollDuration);
        // When a roll ends under a low rock, allow steering out before standing up.
        while (!CanStand())
        {
            var input = ReadMovement();
            actionVelocity = Quaternion.Euler(0f, cam.transform.eulerAngles.y, 0f) *
                new Vector3(input.x, 0f, input.y) * (movementSpeed * WalkMultiplier);
            yield return null;
        }
        RestoreHeight();

        anim.SetBool("isRolling", false);
        isRolling = false;
    }

    private bool CanStand()
    {
        Vector3 up = Vector3.up * CC.radius;
        var low = transform.TransformPoint(CC.center + Vector3.up * (CC.height * .5f) - up);
        var high = transform.TransformPoint(standingCenter + Vector3.up * (standingHeight * .5f) - up);
        int count = Physics.OverlapCapsuleNonAlloc(low, high, CC.radius - CC.skinWidth, headroom,
            ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
            if (!headroom[i].transform.IsChildOf(transform) &&
                !Physics.GetIgnoreLayerCollision(gameObject.layer, headroom[i].gameObject.layer)) return false;
        return count < headroom.Length;
    }

    private void RestoreHeight()
    {
        CC.center = standingCenter;
        CC.height = standingHeight;
    }

}
