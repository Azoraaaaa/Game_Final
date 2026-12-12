using UnityEngine;

// The approach volume only supplies the hint. The rock and its collider remain together.
public class BarrierTrigger1 : MonoBehaviour
{
    public bool PlayerInside { get; private set; }

    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Player")) PlayerInside = true;
    }

    private void OnTriggerExit(Collider other)
    {
        if (other.CompareTag("Player")) PlayerInside = false;
    }

    private void OnDisable() => PlayerInside = false;
}
