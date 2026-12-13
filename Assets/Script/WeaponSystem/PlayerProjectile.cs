using System.Collections.Generic;
using UnityEngine;

// The tip follows the curve. Preview, sweep tests and the visible shaft use
// the same solution, so rendering frequency cannot change the launch angle.
internal readonly struct ProjectilePath
{
    public readonly Vector3 Tip;
    public readonly Vector3 Velocity;
    public readonly float Gravity;

    public ProjectilePath(Vector3 tip, Vector3 velocity, float gravity)
    {
        Tip = tip;
        Velocity = velocity;
        Gravity = gravity;
    }

    public Vector3 Point(float t) => Tip + Velocity * t + Vector3.down * (.5f * Gravity * t * t);
    public Vector3 Tangent(float t) => Velocity + Vector3.down * (Gravity * t);

    // Solve for the shorter positive flight time. The rationalized root
    // also works near vertical and when gravity is zero.
    internal static bool TryAim(Vector3 tip, Vector3 point, float speed, float gravity,
        float lifetime, out ProjectilePath path, out float time)
    {
        var offset = point - tip;
        float lengthSq = offset.sqrMagnitude;
        float a = speed * speed - gravity * offset.y;
        float det = a * a - gravity * gravity * lengthSq;
        path = default;
        time = 0f;
        if (a <= 0f || det < 0f || lengthSq < .0001f) return false;
        time = Mathf.Sqrt(2f * lengthSq / (a + Mathf.Sqrt(det)));
        if (time > lifetime) return false;
        Vector3 velocity = offset / time + Vector3.up * (.5f * gravity * time);
        path = new ProjectilePath(tip, velocity, gravity);
        return true;
    }

    // A chord of duration h deviates from the parabola by at most g*h*h/8.
    // Bound that error even on long frames or when inspecting the full arc.
    internal int Segments(float duration, float radius)
    {
        if (Gravity <= 0f) return 1;
        return Mathf.Max(1, Mathf.CeilToInt(duration * Mathf.Sqrt(Gravity / (4f * radius))));
    }

    internal bool Cast(PlayerController owner, float from, float to, float radius,
        out RaycastHit hit, out IDamageable target, out float contactTime)
    {
        int count = Segments(to - from, radius);
        float t = from;
        Vector3 start = Point(t);
        for (int i = 1; i <= count; i++)
        {
            float next = Mathf.Lerp(from, to, (float)i / count);
            Vector3 end = Point(next);
            var delta = end - start;
            float length = delta.magnitude;
            if (CombatQuery.Cast(owner, new Ray(start, delta), length, radius, out hit, out target))
            {
                contactTime = Mathf.Lerp(t, next, hit.distance / length);
                return true;
            }
            t = next;
            start = end;
        }
        hit = default;
        target = null;
        contactTime = to;
        return false;
    }
}

public sealed class PlayerProjectile : MonoBehaviour
{
    [Min(0f)] public float damage = 50f;
    [Min(.01f)] public float radius = .04f;
    [Min(.1f)] public float lifetime = 3f;
    [Min(0f)] public float tipOffset;
    [Min(0f)] public float gravity;
    public Color trailColor = Color.white;
    [Min(0f)] public float trailWidth = .04f;

    private PlayerController owner;
    private Stack<PlayerProjectile> pool;
    private TrailRenderer trail;
    private ProjectilePath flight;
    private float elapsed, hitDamage;
    private bool flying;

    internal static PlayerProjectile Rent(PlayerProjectile prefab, PlayerController player,
        Stack<PlayerProjectile> inactive)
    {
        PlayerProjectile shot = null;
        while (inactive.Count > 0 && !shot) shot = inactive.Pop();
        if (!shot)
        {
            shot = Instantiate(prefab);
            shot.pool = inactive;
            if (player.Feedback)
                shot.trail = player.Feedback.CreateTrail(shot.transform, shot.trailColor, shot.trailWidth, shot.gravity > 0f ? .22f : .13f);
        }
        shot.owner = player;
        shot.gameObject.SetActive(true);
        shot.enabled = false;
        return shot;
    }

    internal void Fly(Vector3 origin, Vector3 direction, float speed)
    {
        var forward = direction.normalized;
        Fly(new ProjectilePath(origin + forward * tipOffset, forward * speed, gravity), 1f);
    }

    internal void Fly(ProjectilePath path, float strength)
    {
        flight = path;
        hitDamage = damage * strength;
        elapsed = 0f;
        enabled = flying = true;
        Pose(path.Tip, path.Velocity);

        // The drawn tip may already extend through a wall near the player.
        Vector3 from = owner.transform.position + Vector3.up * 1.35f;
        var overlapping = CombatQuery.AtLaunch(owner, from, radius);
        if (overlapping != null)
        {
            Impact(overlapping, from);
            return;
        }
        Vector3 span = path.Tip - from;
        if (CombatQuery.Cast(owner, new Ray(from, span), span.magnitude, radius, out var hit, out var target))
        {
            Contact(hit, target, path.Velocity);
            return;
        }
        if (trail)
        {
            trail.Clear();
            trail.emitting = true;
        }
    }

    private void Update()
    {
        if (!owner || !owner.isActiveAndEnabled)
        {
            Recycle();
            return;
        }
        if (Time.deltaTime <= 0f) return;
        if (!flying)
        {
            elapsed += Time.deltaTime;
            if (elapsed >= 1.25f) Recycle();
            return;
        }

        float end = Mathf.Min(elapsed + Time.deltaTime, lifetime);
        if (flight.Cast(owner, elapsed, end, radius, out var hit, out var target, out float at))
        {
            Contact(hit, target, flight.Tangent(at));
            return;
        }
        elapsed = end;
        Pose(flight.Point(end), flight.Tangent(end));
        if (end >= lifetime) Recycle();
    }

    private void Pose(Vector3 tip, Vector3 tangent)
    {
        var facing = tangent.sqrMagnitude > .0001f ? Quaternion.LookRotation(tangent) : transform.rotation;
        transform.SetPositionAndRotation(tip - facing * Vector3.forward * tipOffset, facing);
    }

    private void Contact(RaycastHit hit, IDamageable target, Vector3 tangent)
    {
        Pose(hit.point, tangent);
        if (trail) trail.emitting = false;
        if (target != null)
        {
            Impact(target, hit.point);
            return;
        }
        if (owner.Feedback) owner.Feedback.Burst(hit.point, trailColor, 5);
        if (tipOffset > 0 && !hit.rigidbody)
        {
            flying = false;
            elapsed = 0f;
        }
        else Recycle();
    }

    private void Impact(IDamageable target, Vector3 point)
    {
        target.TakeDamage(hitDamage);
        if (owner) owner.ConfirmHit(point);
        Recycle();
    }

    internal void Recycle()
    {
        if (!gameObject.activeSelf) return;
        enabled = flying = false;
        if (trail)
        {
            trail.emitting = false;
            trail.Clear();
        }
        gameObject.SetActive(false);
        owner = null;
        pool.Push(this);
    }
}
