using System.Collections.Generic;
using UnityEngine;

public class AreaZone : MonoBehaviour
{
    public string requiredTag = "PuzzleItem";
    public AreaManager areaManager;
    public Light spotLight;
    public Color activeColor = Color.red;
    [HideInInspector] public bool isCorrect;

    private readonly List<Collider> gems = new();
    private Color originalColor;
    private bool lightWasEnabled;

    // Picking a dropped gem back up destroys its collider without sending OnTriggerExit.
    internal bool HasGem => gems.Exists(gem => gem != null && gem.enabled && gem.gameObject.activeInHierarchy);

    private void Awake()
    {
        if (spotLight == null) return;
        originalColor = spotLight.color;
        lightWasEnabled = spotLight.enabled;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!isActiveAndEnabled || !other.CompareTag(requiredTag) || gems.Contains(other)) return;
        gems.Add(other);
        Refresh();
    }

    private void OnTriggerExit(Collider other)
    {
        if (gems.Remove(other)) Refresh();
    }

    private void FixedUpdate()
    {
        if (gems.Count > 0 && gems.RemoveAll(gem => gem == null || !gem.enabled || !gem.gameObject.activeInHierarchy) > 0)
            Refresh();
    }

    private void Refresh()
    {
        bool occupied = HasGem;
        if (isCorrect == occupied) return;
        isCorrect = occupied;
        if (spotLight != null)
        {
            spotLight.color = occupied ? activeColor : originalColor;
            spotLight.enabled = occupied || lightWasEnabled;
        }
        if (occupied && areaManager != null) areaManager.CheckAllZones();
    }
}
