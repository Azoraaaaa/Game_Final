using UnityEngine;

public class BombThrow : TimedAttack
{
    [Min(1f)] public float throwForce = 10f;
    public Transform bombArea;
    public GameObject bombPrefab;

    private static readonly Move[] Throw = { new Move("Throw", .34f, .36f, .76f) };
    private Bomb held;
    private Bomb prefab;
    private Transform hand;
    protected override Move[] Sequence => Throw;
    protected override float TargetRange => 7f;
    internal override float MovementScale => Footwork(.55f, .12f);

    internal override bool CanEquip(PlayerController player) =>
        base.CanEquip(player) && bombArea && bombArea.IsChildOf(player.transform)
        && bombPrefab && bombPrefab.TryGetComponent(out prefab) && prefab.TryGetComponent<Rigidbody>(out _)
        && prefab.TryGetComponent<SphereCollider>(out _) && throwForce > 0;

    protected override void OnWindup()
    {
        hand = anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.RightHand) : null;
        if (!hand) hand = bombArea;
        held = Instantiate(prefab, hand.position, hand.rotation);
        held.Preview();
    }

    protected override void OnContact(float previous, float current)
    {
        if (!held || !bombArea) return;
        var origin = Owner.transform.position + Vector3.up * 1.35f;
        var offset = hand.position - origin;
        var start = CombatQuery.Cast(Owner, new Ray(origin, offset), offset.magnitude, held.Size,
            out var contact, out _) ? origin + offset.normalized * Mathf.Max(0f, contact.distance - .03f) : hand.position;
        held.Launch(Owner, start, bombArea.forward * throwForce);
        held = null;
    }

    protected override void OnFinished()
    {
        if (held) Destroy(held.gameObject);
        held = null;
    }

    protected override void EvaluatePose()
    {
        base.EvaluatePose();
        if (held && hand) held.transform.SetPositionAndRotation(hand.position, hand.rotation);
    }
}
