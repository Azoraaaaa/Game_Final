using UnityEngine;

[RequireComponent(typeof(Rigidbody), typeof(SphereCollider))]
public class Bomb : MonoBehaviour
{
    public float bombTimer = 3f;
    public float giveDamage;
    public float radius = 10f;
    public GameObject explosionEffect;

    private Rigidbody body;
    private SphereCollider shape;
    private PlayerController owner;
    private float remaining;
    internal float Size => shape.radius * Mathf.Abs(transform.lossyScale.x);

    internal void Preview()
    {
        body = GetComponent<Rigidbody>();
        shape = GetComponent<SphereCollider>();
        shape.enabled = false;
        body.isKinematic = true;
        enabled = false;
    }

    internal void Launch(PlayerController player, Vector3 start, Vector3 speed)
    {
        owner = player;
        body.position = start;
        body.rotation = Quaternion.identity;
        shape.enabled = true;
        Physics.IgnoreCollision(shape, player.GetComponent<CharacterController>());
        body.isKinematic = false;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        body.linearVelocity = speed;
        if (player.Feedback)
        {
            var trail = player.Feedback.CreateTrail(transform, new Color(.88f, .48f, 1f), .18f, .23f);
            if (trail) trail.emitting = true;
        }
        remaining = Mathf.Max(.01f, bombTimer);
        enabled = true;
    }

    private void Update()
    {
        remaining -= Time.deltaTime;
        if (remaining <= 0f) Detonate();
    }

    // Creature hurtboxes can be solid or trigger-only. Environment contacts
    // still bounce and use the original timed effect.
    private void OnCollisionEnter(Collision collision) => TryImpact(collision.collider);
    private void OnTriggerEnter(Collider other) => TryImpact(other);

    private void TryImpact(Collider other)
    {
        if (enabled && owner && CombatQuery.Recipient(other) != null) Detonate();
    }

    private void Detonate()
    {
        enabled = false;
        Vector3 origin = transform.TransformPoint(shape.center);
        shape.enabled = false;
        if (explosionEffect)
            Destroy(Instantiate(explosionEffect, origin, Quaternion.identity), 5f);

        var hits = new AttackHits();
        foreach (var c in Physics.OverlapSphere(origin, radius, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide))
            hits.Hit(c, giveDamage, origin, owner, area: true);
        Destroy(gameObject);
    }
}
