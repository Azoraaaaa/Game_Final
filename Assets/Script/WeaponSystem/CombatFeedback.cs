using UnityEngine;
using UnityEngine.Rendering;

// One small world-space emitter and audio source per player. All projectile
// and blade trails share an existing URP particle material.
[DisallowMultipleComponent]
public sealed class CombatFeedback : MonoBehaviour
{
    [SerializeField] private Material stroke;
    [SerializeField] private AudioClip hit, release, spell;
    private ParticleSystem sparks;
    private AudioSource source;
    private float lastHit = -1f;

    private void Awake()
    {
        var node = new GameObject("Combat effects");
        node.transform.SetParent(transform, false);
        source = node.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = .25f;
        source.minDistance = 4f;

        if (!stroke) return;
        sparks = node.AddComponent<ParticleSystem>();
        sparks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = sparks.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 80;
        main.startLifetime = new ParticleSystem.MinMaxCurve(.12f, .29f);
        main.startSize = new ParticleSystem.MinMaxCurve(.065f, .17f);
        main.gravityModifier = .35f;
        var emission = sparks.emission;
        emission.enabled = false;
        var shape = sparks.shape;
        shape.enabled = false;
        var size = sparks.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0, 1, 1, 0));
        var renderer = node.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = stroke;
        renderer.renderMode = ParticleSystemRenderMode.Stretch;
        renderer.lengthScale = 1.45f;
        renderer.velocityScale = .025f;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        sparks.Play();
    }

    internal TrailRenderer CreateTrail(Transform anchor, Color tint, float width, float duration)
    {
        if (!stroke) return null;
        var trail = anchor.gameObject.AddComponent<TrailRenderer>();
        trail.emitting = false;
        trail.sharedMaterial = stroke;
        trail.minVertexDistance = .035f;
        trail.startWidth = width;
        trail.endWidth = width * .08f;
        trail.time = duration;
        trail.startColor = tint;
        tint.a = 0f;
        trail.endColor = tint;
        trail.shadowCastingMode = ShadowCastingMode.Off;
        trail.receiveShadows = false;
        return trail;
    }

    internal void Burst(Vector3 at, Color tint, int count)
    {
        if (!sparks) return;
        var particle = new ParticleSystem.EmitParams { position = at, startColor = tint };
        // Evenly cover a sphere without consuming the gameplay random stream.
        for (int i = 0; i < count; ++i)
        {
            float y = 1f - 2f * (i + .5f) / count;
            float radius = Mathf.Sqrt(1f - y * y);
            float angle = i * 2.399963f;
            particle.velocity = new Vector3(radius * Mathf.Cos(angle), y + .2f, radius * Mathf.Sin(angle)) * 2.4f;
            sparks.Emit(particle, 1);
        }
    }

    internal void Impact(Vector3 at)
    {
        Burst(at, new Color(1f, .74f, .32f), 12);
        if (hit && Time.time - lastHit > .075f) source.PlayOneShot(hit, .32f);
        lastHit = Time.time;
    }

    internal void Release()
    {
        if (release) source.PlayOneShot(release, .42f);
    }

    internal void Cast(Vector3 at)
    {
        Burst(at, new Color(.25f, .86f, 1f), 9);
        if (spell) source.PlayOneShot(spell, .32f);
    }
}
