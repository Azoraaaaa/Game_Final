using System.Collections;
using System.Collections.Generic;
using System.Security.Cryptography;
using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerController : MonoBehaviour
{
    public static PlayerController instance;
    public float movementSpeed = 3f;
    public Camera cam;

    Quaternion requiredRotation;
    public float rotSpeed = 450f;

    Animator anim;
    CharacterController CC;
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
    [SerializeField] Vector3 moveDir;

    [Header("Weapon Switch")]
    public Weapon activeWeapon;
    public List<Weapon> allWeapons = new List<Weapon>();
    public int currentWeapon;
    public bool isSwitching = false;


    [Header("Jump / Dash / Roll Settings")]
    public float jumpForce = 5f;
    public float dashSpeed = 15f;
    public float dashDuration = 0.5f;
    public float rollSpeed = 7f;
    public float rollDuration = 0.5f;

    private bool isJumping = false;
    private bool isDashing = false;
    private bool isRolling = false;

    [Header("技能使用")]
    [SerializeField] private float dashSkillCost = 30f;
    [SerializeField] private float healSkillCost = 40f;
    [SerializeField] private float shieldSkillCost = 50f;


    private void Awake()
    {
        CC = GetComponent<CharacterController>();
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
        if (instance == this) instance = null;
    }

    public void Relocate(Vector3 position, Quaternion rotation)
    {
        fallingSpeed = 0f;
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
        anim = GetComponent<Animator>();
        canMove = true; // 默认允许移动
    }

    // Menus, lessons, cinematics and any open conversation (also while it waits behind the shop) hold the
    // player in place: no walking, jumping, dashing, weapon switching or attacking. The camera stays free.
    internal static bool ControlLocked =>
        UIController.BlocksGameplayInput ||
        (TimelineManager.Instance != null && TimelineManager.Instance.IsPlayingLesson) ||
        (DialogueManager.Instance != null && DialogueManager.Instance.IsOpen);

    // Set by Boat while the player rides it: the body stays on the deck and the keys steer the boat.
    internal bool IsAboard { get; set; }

    // Everything the body does (walking, jumping, dashing, rolling, weapons, parkour) also stops aboard.
    internal static bool ActionsLocked => ControlLocked || (instance != null && instance.IsAboard);

    // Update is called once per frame
    void Update()
    {
        if (ControlLocked || IsAboard)
        {
            anim.SetFloat("Speed", 0);
            return;
        }
        PlayerMovement();
        SurfaceCheck();
        //Debug.Log("Player on Surface" + onSurface);

        DoAttack();


        // Jump
        if (Input.GetKeyDown(KeyCode.Space) && onSurface && !isJumping && !isDashing && !isRolling)
        {
            StartCoroutine(Jump());
        }

        // Dash
        if (Input.GetKeyDown(KeyCode.LeftShift) && onSurface && !isDashing && !isJumping && !isRolling)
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
        if (Input.GetKeyDown(KeyCode.LeftControl) && onSurface && !isRolling && !isJumping && !isDashing)
        {
            StartCoroutine(Roll());
        }
    }

    void PlayerMovement()
    {
        // 检查是否允许移动
        if (!canMove)
        {
            // 如果不能移动，设置动画速度为0并返回
            anim.SetFloat("Speed", 0, 0.2f, Time.deltaTime);
            return;
        }

        float horizontal = Input.GetAxis("Horizontal");
        float vertical = Input.GetAxis("Vertical");

        Vector3 camForward = cam.transform.forward;
        camForward.y = 0f;
        camForward.Normalize();

        Vector3 camRight = cam.transform.right;
        camRight.y = 0f;
        camRight.Normalize();

        Vector3 MovementDirection = (camForward * vertical) + (camRight * horizontal);
        float movementAmount = Mathf.Clamp01(MovementDirection.magnitude);

        // Gravity Handling
        if (onSurface && !isJumping)
        {
            fallingSpeed = 0f;
        }
        else
        {
            fallingSpeed += (Physics.gravity.y * Time.deltaTime) * 2;
        }

        Vector3 finalMove = MovementDirection.normalized * movementSpeed;
        finalMove.y = fallingSpeed;

        if (CC.enabled && !isDashing && !isRolling)
        {
            CC.Move(finalMove * Time.deltaTime);
        }

        // Rotate to movement direction (not just forward)
        if (movementAmount > 0.01f)
        {
            Quaternion lookRotation = Quaternion.LookRotation(MovementDirection);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, lookRotation, rotSpeed * Time.deltaTime);
        }

        anim.SetFloat("Speed", movementAmount, 0.2f, Time.deltaTime);
    }

    void SurfaceCheck()
    {
        onSurface = Physics.CheckSphere(transform.TransformPoint(surfaceCheckOffset), surfaceCheckRadius, surfaceLayer);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawSphere(transform.TransformPoint(surfaceCheckOffset), surfaceCheckRadius);
    }

    public void SetControl(bool hasControl)
    {
        CC.enabled = hasControl;
    }

    // The departure takes the body: any jump, dash or roll in flight stops, and the player stands still.
    internal void HaltMoves()
    {
        StopAllCoroutines();
        isJumping = isDashing = isRolling = false;
        fallingSpeed = 0f;
        if (anim == null) return;
        anim.SetBool("isJumping", false);
        anim.SetBool("isDashing", false);
        anim.SetBool("isRolling", false);
        anim.SetFloat("Speed", 0f);
    }

    internal static bool WeaponAttackPressed() => !ActionsLocked && Input.GetMouseButtonDown(0);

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
        if (weapon.gameObject.activeSelf)
        {
            weapon.GetComponent<IWeaponHandler>()?.QuitWeapon();
            weapon.gameObject.SetActive(false);
        }
        if (activeWeapon == weapon)
        {
            activeWeapon = null;
            currentWeapon = -1;
        }
    }

    internal bool IsTrainingWeaponEquipped(TrainingSkill skill)
    {
        return activeWeapon != null && activeWeapon == TrainingWeapon(skill) && activeWeapon.isUnlocked;
    }

    public void SwitchWeaponTo(int weaponIndex)
    {
        if (weaponIndex == currentWeapon && activeWeapon != null)
        {
            var handler = activeWeapon.GetComponent<IWeaponHandler>();
            if (handler != null)
            {
                handler.QuitWeapon();
            }

            activeWeapon.gameObject.SetActive(false);
            activeWeapon = null;
            currentWeapon = -1;

            WeaponManager.instance.changeWeaponUI(-1);
            return;
        }

        if (weaponIndex >= 0 && weaponIndex < allWeapons.Count)
        {
            if (!allWeapons[weaponIndex].isUnlocked)
            {
                Debug.Log($"Weapon {weaponIndex} is not unlocked and cannot be switched to.");
                return;
            }

            if (activeWeapon != null)
            {
                var handler = activeWeapon.GetComponent<IWeaponHandler>();
                if (handler != null)
                {
                    handler.QuitWeapon();
                }

                activeWeapon.gameObject.SetActive(false);
            }

            currentWeapon = weaponIndex;
            activeWeapon = allWeapons[currentWeapon];
            activeWeapon.gameObject.SetActive(true);

            WeaponManager.instance.changeWeaponUI(currentWeapon);


            //UIController.instance.AmmoText.text = "Ammo: " + activeGun.currentAmmo;
        }
    }
    // Top-row keys 1-5 pick the fist, sword, bow, bomb and magic; the same key again puts the weapon away.
    public void DoAttack()
    {
        var keyboard = Keyboard.current;
        if (keyboard == null) return;
        if (keyboard.digit1Key.wasPressedThisFrame) SwitchWeaponTo(0);
        else if (keyboard.digit2Key.wasPressedThisFrame) SwitchWeaponTo(1);
        else if (keyboard.digit3Key.wasPressedThisFrame) SwitchWeaponTo(2);
        else if (keyboard.digit4Key.wasPressedThisFrame) SwitchWeaponTo(3);
        else if (keyboard.digit5Key.wasPressedThisFrame) SwitchWeaponTo(4);
    }
    public interface IWeaponHandler
    {
        void QuitWeapon();
    }


    IEnumerator Jump()
    {
        isJumping = true;
        anim.SetBool("isJumping", true);

        fallingSpeed = jumpForce;

        yield return new WaitForSeconds(0.8f); // 根据你的跳跃动画长度调整

        anim.SetBool("isJumping", false);
        isJumping = false;
    }

    IEnumerator Dash()
    {
        isDashing = true;
        anim.SetBool("isDashing", true);

        float timer = 0f;
        //Vector3 dashDirection = transform.forward;
        Vector3 inputDir = new Vector3(Input.GetAxis("Horizontal"), 0f, Input.GetAxis("Vertical"));
        Vector3 dashDirection = (cam.transform.TransformDirection(inputDir)).normalized;
        if (dashDirection == Vector3.zero) dashDirection = transform.forward; 

        while (timer < dashDuration)
        {
            CC.Move(dashDirection * dashSpeed * Time.deltaTime);
            timer += Time.deltaTime;
            yield return null;
        }

        anim.SetBool("isDashing", false);
        isDashing = false;
    }



    IEnumerator Roll()
    {
        isRolling = true;
        anim.SetBool("isRolling", true);

        Vector3 rollDirection = transform.forward;

        float timer = 0f;
        while (timer < rollDuration)
        {
            CC.Move(rollDirection * rollSpeed * Time.deltaTime);
            timer += Time.deltaTime;
            yield return null;
        }

        anim.SetBool("isRolling", false);
        isRolling = false;
    }

}
