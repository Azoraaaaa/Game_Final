using UnityEngine;
using UnityEngine.InputSystem;

// Contact windows are fractions of the authored motion. Playback speed, time scale
// and long frames must not let a timer advance independently of that motion.
public abstract class TimedAttack : PlayerAttack
{
    protected readonly struct Move
    {
        public readonly int State;
        public readonly float Open, Close, Recovery;

        public Move(string path, float open, float close, float recovery)
        {
            State = Animator.StringToHash("Base Layer." + path);
            Open = open;
            Close = close;
            Recovery = recovery;
        }
    }

    protected abstract Move[] Sequence { get; }
    protected int Index { get; private set; }
    protected float Progress { get; private set; }
    protected Move Current => Sequence[Index];
    internal override bool Busy => playing;
    protected virtual float TargetRange => 1.9f;
    private Vector3 heading, queuedHeading;
    internal override Vector3 Facing(Vector3 movement, Vector3 view) =>
        Progress < Current.Close ? heading : movement;

    // Use the contact window to plant the feet and ease back into locomotion.
    protected float Footwork(float approach, float planted)
    {
        if (!playing) return 1f;
        if (Progress < Current.Open)
            return Mathf.SmoothStep(approach, planted, Progress / Current.Open);
        return Mathf.SmoothStep(planted, 1f, Mathf.InverseLerp(Current.Close, Current.Recovery, Progress));
    }

    private bool playing;
    private bool queued;
    private float continueUntil = -1f;

    internal override bool CanEquip(PlayerController player)
    {
        if (!base.CanEquip(player)) return false;
        foreach (var move in Sequence)
            if (!anim.HasState(0, move.State)) return false;
        return true;
    }

    protected override void ReadInput(Mouse mouse)
    {
        if (mouse == null || !mouse.leftButton.wasPressedThisFrame) return;
        if (!playing) StartMove(Time.time <= continueUntil, ReadHeading());
        // Buffer one follow-up against the clip, not a wall clock. A long
        // frame crossing recovery must not expire an already accepted press.
        else if (!queued && Progress >= (Sequence.Length > 1 ? .1f : Current.Close))
        {
            queued = true;
            queuedHeading = ReadHeading();
        }
    }

    // A movement tap may last a single input frame. Keep its world heading
    // through wind-up, including a tap buffered during the previous attack.
    private Vector3 ReadHeading()
    {
        var view = Owner.ViewHeading;
        var move = PlayerController.ReadMovement();
        if (move.sqrMagnitude > .01f) return PlayerController.WorldDirection(move, view).normalized;

        // With no directional input prefer the camera. Preserve a close fight
        // already in front of the body if the camera is looking past it.
        var forward = Owner.transform.forward;
        if (Vector3.Dot(forward, view) > .999f || HasTarget(view)) return view;
        return HasTarget(forward) ? forward : view;
    }

    private bool HasTarget(Vector3 direction)
    {
        var from = Owner.transform.position + Vector3.up * 1.15f;
        if (!CombatQuery.Cast(Owner, new Ray(from, direction), TargetRange, .2f, out var hit, out var target)
            || target == null) return false;
        // At arm's length a grazing cast can touch the same creature at
        // nearly a right angle. Keep the heading that actually faces it.
        var delta = Vector3.ProjectOnPlane(hit.collider.bounds.center - from, Vector3.up);
        return delta.sqrMagnitude < .04f || Vector3.Dot(direction, delta.normalized) > .8f;
    }

    private void StartMove(bool chain, Vector3 direction)
    {
        heading = direction;
        Index = chain ? (Index + 1) % Sequence.Length : 0;
        playing = true;
        Progress = 0f;
        queued = false;
        Blend(Current.State, .075f);
        OnWindup();
    }

    protected override void EvaluatePose()
    {
        if (!playing) return;
        var pose = Pose();
        if (pose.fullPathHash != Current.State)
        {
            CancelAction();
            return;
        }

        float previous = Progress;
        Progress = pose.normalizedTime;
        // A frame may span the entire contact window.
        if (previous < Current.Close && Progress >= Current.Open)
            OnContact(previous, Progress);

        if (Progress < Current.Recovery) return;
        OnFinished();
        playing = false;
        continueUntil = Time.time + .48f;
        if (queued) StartMove(true, queuedHeading);
        else Blend(Stance, .12f);
    }

    protected override void CancelAction()
    {
        if (playing) OnFinished();
        playing = false;
        queued = false;
        continueUntil = -1f;
        Progress = 0f;
    }

    protected virtual void OnWindup() { }
    protected abstract void OnContact(float previous, float current);
    protected virtual void OnFinished() { }
}
