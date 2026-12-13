using UnityEngine;

// Authored damage and contact shape for one hand or foot.
[RequireComponent(typeof(SphereCollider))]
public class FistDamage : MonoBehaviour
{
    public float damage;
    internal SphereCollider Shape { get; private set; }
    private void Awake() => Shape = GetComponent<SphereCollider>();
}
