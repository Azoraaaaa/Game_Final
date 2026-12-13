using UnityEngine;

public abstract class MeleeAttack : TimedAttack
{
    private readonly AttackHits hits = new();
    private Collider[] contacts = new Collider[16];

    protected override void OnWindup() => hits.Clear();

    // Sample after the Animator and foot IK. A limb can already overlap a
    // target when its contact window opens, so a trigger enter is insufficient.
    protected void TestShape(SphereCollider shape, float damage)
    {
        if (!shape || !shape.gameObject.activeInHierarchy) return;
        var t = shape.transform;
        Vector3 scale = t.lossyScale;
        float radius = shape.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Max(Mathf.Abs(scale.y), Mathf.Abs(scale.z)));
        Vector3 center = t.TransformPoint(shape.center);
        int count;
        while ((count = Physics.OverlapSphereNonAlloc(center, radius, contacts, Physics.DefaultRaycastLayers,
                   QueryTriggerInteraction.Collide)) == contacts.Length)
            System.Array.Resize(ref contacts, contacts.Length * 2);
        Resolve(count, damage);
    }

    protected void TestBox(Vector3 center, Vector3 halfSize, Quaternion orientation, float damage)
    {
        int count;
        while ((count = Physics.OverlapBoxNonAlloc(center, halfSize, contacts, orientation,
                   Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide)) == contacts.Length)
            System.Array.Resize(ref contacts, contacts.Length * 2);
        Resolve(count, damage);
    }

    private void Resolve(int count, float damage)
    {
        Vector3 origin = Owner.transform.position + Vector3.up * 1.1f;
        for (int i = 0; i < count; i++)
            if (!contacts[i].transform.IsChildOf(Owner.transform))
                hits.Hit(contacts[i], damage, origin, Owner);
    }
}
