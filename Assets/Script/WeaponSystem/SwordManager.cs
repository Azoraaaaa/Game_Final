using UnityEngine;

public class SwordManager : MeleeAttack
{
    public PlayerController playerCon;
    public GameObject sword;

    private const string Path = "SwordAttackState.";
    private static readonly int Ready = Animator.StringToHash("Base Layer." + Path + "SwordAttackTree");
    private static readonly Move[] Chain =
    {
        new Move(Path + "SingleAttackA", .18f, .65f, .77f),
        new Move(Path + "SingleAttackB", .26f, .60f, .75f),
        new Move(Path + "SingleAttackC", .25f, .70f, .83f),
        new Move(Path + "TwoHitCombo", .08f, .61f, .80f),
        new Move(Path + "ThreeHitCombo", .08f, .72f, .86f)
    };
    private BoxCollider shape;
    private SwordDamage blade;
    private TrailRenderer arc;
    private Pose previousGrip;
    protected override int Stance => Ready;
    protected override GameObject Prop => sword;
    protected override Move[] Sequence => Chain;
    internal override float MovementScale => Footwork(0f, 0f);

    internal override bool CanEquip(PlayerController player) =>
        base.CanEquip(player) && playerCon == player && sword != null &&
        sword.TryGetComponent(out blade) && sword.TryGetComponent(out shape);

    protected override void OnEquipped()
    {
        if (arc || !Owner.Feedback) return;
        var tip = new GameObject("Blade trail").transform;
        tip.SetParent(shape.transform, false);
        // In this model the +Y end sits in the right hand.
        tip.localPosition = shape.center - Vector3.up * (shape.size.y * .47f);
        arc = Owner.Feedback.CreateTrail(tip, new Color(1f, .8f, .48f, .8f), .17f, .11f);
    }

    private Pose Grip => new(shape.transform.TransformPoint(shape.center + Vector3.up * (.5f * shape.size.y)),
        shape.transform.rotation);

    protected override void OnWindup()
    {
        base.OnWindup();
        previousGrip = Grip;
    }

    protected override void EvaluatePose()
    {
        base.EvaluatePose();
        if (Busy) previousGrip = Grip;
    }

    protected override void OnContact(float previous, float current)
    {
        if (!shape || !shape.gameObject.activeInHierarchy) return;
        if (arc && !arc.emitting)
        {
            arc.Clear();
            arc.emitting = true;
        }
        // Interpolate around the grip, not the box centre. The centre can
        // take a shortcut behind the target on a fast, wide swing.
        var grip = Grip;
        Vector3 half = Vector3.Scale(shape.size, shape.transform.lossyScale) * .5f;
        half.Set(Mathf.Abs(half.x), Mathf.Abs(half.y), Mathf.Abs(half.z));
        float start = Mathf.InverseLerp(previous, current, Current.Open);
        float stop = Mathf.InverseLerp(previous, current, Current.Close);
        float travel = Vector3.Distance(previousGrip.position, grip.position) +
            Quaternion.Angle(previousGrip.rotation, grip.rotation) * Mathf.Deg2Rad * (2f * half.y);
        int samples = Mathf.Clamp(Mathf.CeilToInt(travel * (stop - start) / .16f), 1, 24);
        for (int i = previous < Current.Open ? 0 : 1; i <= samples; i++)
        {
            float t = Mathf.Lerp(start, stop, (float)i / samples);
            var pivot = Vector3.Lerp(previousGrip.position, grip.position, t);
            var turn = Quaternion.Slerp(previousGrip.rotation, grip.rotation, t);
            TestBox(pivot - turn * Vector3.up * half.y, half, turn, blade.damage);
        }
        if (arc && current >= Current.Close) arc.emitting = false;
    }

    protected override void OnFinished()
    {
        if (arc) arc.emitting = false;
    }
}
