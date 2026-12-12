using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

[DefaultExecutionOrder(-10)]
public class ParkourController : MonoBehaviour
{
    public BarrierChecker barrierChecker;
    public Animator anim;
    public List<NewParkourSystem> newParkourActions;
    private PlayerController player;
    private CharacterController body;
    private bool performing;

    private void Awake()
    {
        player = GetComponent<PlayerController>();
        body = GetComponent<CharacterController>();
    }

    private void Update()
    {
        if (performing || player == null || !player.CanStartParkour || body == null || !body.enabled ||
            (!body.isGrounded && !player.onSurface) || Keyboard.current?.spaceKey.wasPressedThisFrame != true ||
            anim == null || !anim.isActiveAndEnabled || barrierChecker == null || newParkourActions == null) return;

        var barrier = barrierChecker.CheckBarrier(body);
        if (!barrier.HeightHitFound) return;
        foreach (var action in newParkourActions)
        {
            if (action == null || !action.CheckBarrierHeight(barrier, transform)) continue;
            int state = Animator.StringToHash(anim.GetLayerName(0) + "." + action.animationName);
            if (!anim.HasState(0, state)) continue;
            StartCoroutine(PerformParkourAction(action, state, barrier.hitInfo.normal));
            break;
        }
    }

    private IEnumerator PerformParkourAction(NewParkourSystem action, int state, Vector3 wallNormal)
    {
        performing = true;
        var target = action.comparePosition;
        var rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(-wallNormal, Vector3.up));
        player.SetControl(false);
        anim.SetFloat("Speed", 0.8f);
        anim.CrossFadeInFixedTime(state, 0.08f, 0, 0f);
        float elapsed = 0f;
        bool entered = false;
        bool matched = false;

        while (CanContinue())
        {
            var current = anim.GetCurrentAnimatorStateInfo(0);
            if (current.fullPathHash == state)
            {
                entered = true;
                if (current.normalizedTime >= 1f || (anim.IsInTransition(0) && anim.GetNextAnimatorStateInfo(0).fullPathHash != state))
                    break;
                if (action.allowTargetMatching && !matched && !anim.IsInTransition(0) && !anim.isMatchingTarget &&
                    current.normalizedTime < action.compareEndTime)
                {
                    anim.MatchTarget(target, transform.rotation, action.compareBodyPart,
                        new MatchTargetWeightMask(Vector3.one, 0f), action.compareStartTime, action.compareEndTime);
                    matched = true;
                }
            }
            else if (entered || elapsed > 0.5f) break;

            if (action.lookAtBarrier)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, rotation, player.rotSpeed * Time.deltaTime);
            elapsed += Time.deltaTime;
            yield return null;
        }

        float remaining = entered ? action.parkourActionDelay : 0f;
        while (remaining > 0f && CanContinue())
        {
            remaining -= Time.deltaTime;
            yield return null;
        }
        FinishAction();
    }

    private bool CanContinue() => player != null && player.isActiveAndEnabled && player.IsClimbing &&
        !PlayerController.ControlLocked && !player.IsAboard && body != null && body.enabled &&
        anim != null && anim.isActiveAndEnabled;

    private void OnDisable()
    {
        StopAllCoroutines();
        FinishAction();
    }

    private void FinishAction()
    {
        if (!performing) return;
        performing = false;
        if (player != null && player.IsClimbing) player.SetControl(true);
    }
}
