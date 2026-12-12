using UnityEngine;
using UnityEngine.InputSystem;

public class BowManager : MonoBehaviour, PlayerController.IWeaponHandler
{
    public GameObject arrowPrefab;
    public GameObject bow;
    public Transform firePoint;
    public Animator anim;

    public float shootForce;
    public float minChargeTime;

    private bool isAiming = false;
    private float holdStartTime;
    private float originalSpeed;
    private PlayerController aimingPlayer;
    private GameObject currentArrow;

    private void OnEnable()
    {
        bow.SetActive(true);
        anim.SetBool("BowAttackActive", true);
    }

    private void Update()
    {
        if (PlayerController.ActionsLocked)
        {
            EndAim();
            return;
        }
        if (!isAiming && PlayerController.WeaponAttackPressed())
        {
            StartAiming();
        }

        if (isAiming && Mouse.current != null && Mouse.current.leftButton.wasReleasedThisFrame)
        {
            ReleaseArrow();
        }
    }

    void StartAiming()
    {
        aimingPlayer = PlayerController.instance;
        originalSpeed = aimingPlayer.movementSpeed;
        aimingPlayer.movementSpeed = originalSpeed * 0.3f;

        currentArrow = Instantiate(arrowPrefab, firePoint.position, firePoint.rotation);
        if (currentArrow.TryGetComponent<Collider>(out var arrowCollider)) arrowCollider.enabled = false;
        currentArrow.transform.SetParent(firePoint);
        Rigidbody rb = currentArrow.GetComponent<Rigidbody>();
        if (rb != null)
        {
            rb.isKinematic = true; // ��������Ӱ�죬��ֹ��ǰ����
        }

        isAiming = true;
        holdStartTime = Time.time;
        anim.SetBool("IsAiming", true);
    }

    void ReleaseArrow()
    {
        float heldTime = Time.time - holdStartTime;

        if (heldTime >= minChargeTime && currentArrow != null)
        {
            anim.SetTrigger("Shoot");

            // �����
            currentArrow.transform.SetParent(null);
            if (currentArrow.TryGetComponent<Collider>(out var arrowCollider)) arrowCollider.enabled = true;
            Rigidbody rb = currentArrow.GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.isKinematic = false;
                rb.linearVelocity = firePoint.forward * shootForce;
            }

            currentArrow = null;
            Debug.Log("Shoot!!");
        }
        else
        {
            Debug.Log("Charge too short, no arrow released.");
        }
        EndAim();
    }

    private void EndAim()
    {
        if (!isAiming) return;
        isAiming = false;
        if (aimingPlayer != null) aimingPlayer.movementSpeed = originalSpeed;
        aimingPlayer = null;
        if (anim != null) anim.SetBool("IsAiming", false);
        if (currentArrow != null) Destroy(currentArrow);
        currentArrow = null;
    }

    private void OnDisable()
    {
        EndAim();
    }

    public void QuitWeapon()
    {
        EndAim();
        anim.SetBool("BowAttackActive", false);
        bow.SetActive(false);
    }
}
