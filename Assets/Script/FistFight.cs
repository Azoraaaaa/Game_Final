using UnityEngine;

public class FistFight : MeleeAttack
{
    private const string Path = "FistFightState.";
    private static readonly int Ready = Animator.StringToHash("Base Layer." + Path + "FistFightTree");
    private static readonly Move[] Chain =
    {
        new Move(Path + "Jab1", .25f, .60f, .74f),
        new Move(Path + "JabRightHandCombo1", .16f, .73f, .82f),
        new Move(Path + "LeftFrontKick", .22f, .62f, .80f),
        new Move(Path + "JabRightHandFrontKickCombo", .08f, .77f, .84f),
        new Move(Path + "2KicksCombo2Forward", .10f, .73f, .82f)
    };
    private FistDamage left, right, leftFoot, rightFoot;
    protected override int Stance => Ready;
    protected override Move[] Sequence => Chain;
    internal override float MovementScale => Footwork(.48f, 0f);

    internal override bool CanEquip(PlayerController player)
    {
        if (!base.CanEquip(player) || !anim.isHuman) return false;
        left = anim.GetBoneTransform(HumanBodyBones.LeftHand)?.GetComponent<FistDamage>();
        right = anim.GetBoneTransform(HumanBodyBones.RightHand)?.GetComponent<FistDamage>();
        leftFoot = anim.GetBoneTransform(HumanBodyBones.LeftFoot)?.GetComponent<FistDamage>();
        rightFoot = anim.GetBoneTransform(HumanBodyBones.RightFoot)?.GetComponent<FistDamage>();
        return left && right && leftFoot && rightFoot;
    }

    protected override void OnContact(float previous, float current)
    {
        void Strike(FistDamage limb) => TestShape(limb.Shape, limb.damage);

        switch (Index)
        {
            case 0: Strike(left); break;
            case 1:
                if (previous <= .42f) Strike(left);
                if (current >= .44f) Strike(right);
                break;
            case 2: Strike(leftFoot); break;
            case 3:
                if (previous <= .27f) Strike(left);
                if (current >= .26f && previous < .48f) Strike(right);
                if (current >= .48f) Strike(rightFoot);
                break;
            case 4:
                if (previous <= .36f) Strike(leftFoot);
                if (current >= .42f) Strike(rightFoot);
                break;
        }
    }
}
