using UnityEngine;
using UnityEngine.InputSystem;

public class LedgeCheck : MonoBehaviour
{
    public Vector3 rayOffset;
    public float rayLength = 10f;
    public LayerMask BarrierLayer;
    public PlayerController PlayerCon;
    private Animator anim;
    private CharacterController body;
    private bool airborne;
    private float peakHeight;

    private void Awake()
    {
        anim = GetComponent<Animator>();
        body = GetComponent<CharacterController>();
        if (PlayerCon == null) PlayerCon = GetComponent<PlayerController>();
    }

    private void OnEnable()
    {
        airborne = false;
        peakHeight = transform.position.y;
    }

    private void LateUpdate()
    {
        float height = transform.position.y;
        if (PlayerCon == null || PlayerController.ActionsLocked || PlayerCon.IsClimbing ||
            body == null || !body.enabled || anim == null || !anim.isActiveAndEnabled)
        {
            airborne = false;
            peakHeight = height;
            return;
        }

        bool grounded = body.isGrounded || PlayerCon.onSurface;
        var state = anim.GetCurrentAnimatorStateInfo(0);
        bool locomotion = state.IsTag("MovementTree") || state.IsName("NormalJump") || state.IsTag("FrontFlip");
        if (!airborne && locomotion && Keyboard.current?.spaceKey.wasPressedThisFrame == true &&
            anim.GetBool("isJumping") && Physics.Raycast(transform.TransformPoint(rayOffset), Vector3.down,
                out var hit, rayLength, BarrierLayer, QueryTriggerInteraction.Ignore) && height - hit.point.y > 1f)
            anim.CrossFadeInFixedTime("FrontFlip", 0.08f);

        if (!grounded)
        {
            airborne = true;
            peakHeight = Mathf.Max(peakHeight, height);
            return;
        }

        float drop = peakHeight - height;
        if (airborne && locomotion && drop >= 1f)
            anim.CrossFadeInFixedTime(drop >= 3f ? "HardLanding" : "SoftLanding", 0.1f);
        airborne = false;
        peakHeight = height;
    }
}
