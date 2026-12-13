using System.Collections.Generic;
using UnityEngine;

public class MagicAttack : TimedAttack
{
    [Min(1f)] public float throwForce = 10f;
    public Transform magicArea;
    public GameObject magicPrefab;
    public GameObject book;

    private static readonly Move[] Cast = { new Move("MagicAttack.Attack", .34f, .36f, .83f) };
    private static readonly int Ready = Animator.StringToHash("Base Layer.MagicAttack.MoveTree");
    private readonly Stack<PlayerProjectile> inactive = new();
    private PlayerProjectile prefab;
    private Transform palm;
    protected override Move[] Sequence => Cast;
    protected override float TargetRange => Mathf.Min(10f, throwForce * prefab.lifetime);
    protected override int Stance => Ready;
    internal override float MovementScale => Footwork(.42f, .1f);

    internal override bool CanEquip(PlayerController player) =>
        base.CanEquip(player) && book && magicArea && magicArea.IsChildOf(player.transform)
        && magicPrefab && magicPrefab.TryGetComponent(out prefab) && throwForce > 0;

    protected override GameObject Prop => book;

    protected override void OnEquipped()
    {
        palm = anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.LeftHand) : null;
    }

    protected override void OnContact(float previous, float current)
    {
        if (previous >= Current.Open || !magicArea || !prefab) return;
        // The casting hand extends at 34% of atk_4_End. Use its animated
        // position and the root's forward marker, not the wrist's rotation.
        var origin = palm ? palm.position : magicArea.position;
        var shot = PlayerProjectile.Rent(prefab, Owner, inactive);
        shot.Fly(origin, CastDirection(origin), throwForce);
        if (Owner.Feedback) Owner.Feedback.Cast(origin);
    }

    // The casting hand is offset to the left. If a body is directly in the
    // player's path, converge once on release. The orb never steers in flight.
    private Vector3 CastDirection(Vector3 origin)
    {
        Vector3 forward = magicArea.forward;
        Vector3 centre = Owner.transform.position;
        centre.y = origin.y;
        if (CombatQuery.Cast(Owner, new Ray(centre, forward), TargetRange, .22f, out var hit, out var target)
            && target != null)
        {
            Vector3 direction = (hit.collider.bounds.center - origin).normalized;
            if (Vector3.Dot(direction, forward) > .86f) return direction;
        }
        return forward;
    }
}
