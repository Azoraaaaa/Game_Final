using UnityEngine;

[RequireComponent(typeof(BoxCollider))]
public class SwordDamage : MonoBehaviour
{
    public static SwordDamage instance;
    public float damage;

    private void Awake() => instance = this;
    private void OnDestroy()
    {
        if (instance == this) instance = null;
    }
}
