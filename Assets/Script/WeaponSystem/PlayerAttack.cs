using UnityEngine;
using UnityEngine.InputSystem;

// Slot objects live outside the player hierarchy. Only PlayerController dispatches input.
public abstract class PlayerAttack : MonoBehaviour
{
    public Animator anim;
    internal static readonly int Locomotion = Animator.StringToHash("Base Layer.MovementTree");
    protected PlayerController Owner { get; private set; }
    protected virtual int Stance => Locomotion;
    protected virtual GameObject Prop => null;
    internal virtual float MovementScale => 1f;
    internal virtual Vector3 Facing(Vector3 movement, Vector3 view) => movement;
    internal virtual bool Busy => false;
    internal virtual bool CanEquip(PlayerController player) =>
        anim != null && anim.gameObject == player.gameObject && anim.HasState(0, Stance);

    bool suspended;
    internal void Equip(PlayerController player)
    {
        Owner = player;
        suspended = true;
        OnEquipped();
    }

    internal void Tick(Mouse mouse)
    {
        if (suspended)
        {
            suspended = false;
            if (Prop) Prop.SetActive(true);
            Blend(Stance, .13f);
        }
        ReadInput(mouse);
    }

    protected void LateUpdate()
    {
        if (suspended || !Owner) return;
        if (Owner.CanAttack) EvaluatePose();
        else Suspend();
    }

    internal void Suspend(bool returnToMovement = true)
    {
        if (suspended || !Owner) return;
        suspended = true;
        CancelAction();
        if (Prop) Prop.SetActive(false);
        if (returnToMovement && anim && anim.isActiveAndEnabled) Blend(Locomotion, .09f);
    }

    internal void Unequip()
    {
        if (!Owner) return;
        Suspend();
        OnUnequipped();
        Owner = null;
    }

    protected void OnDisable() => Unequip();
    protected virtual void OnEquipped() { }
    protected virtual void OnUnequipped() { }
    protected abstract void ReadInput(Mouse mouse);
    protected abstract void EvaluatePose();
    protected abstract void CancelAction();

    protected void Blend(int state, float seconds)
    {
        anim.CrossFadeInFixedTime(state, seconds, 0, 0f);
    }

    // During a crossfade the incoming clip already has a pose and its own time.
    protected AnimatorStateInfo Pose(int layer = 0) => anim.IsInTransition(layer)
        ? anim.GetNextAnimatorStateInfo(layer) : anim.GetCurrentAnimatorStateInfo(layer);
}
