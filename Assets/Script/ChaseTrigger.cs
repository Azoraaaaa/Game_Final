using UnityEngine;

// The cave travel point is optional. Walking through the tunnel must also
// start the chase, even when the player has never pressed E at the beacon.
public class ChaseTrigger : MonoBehaviour
{
    public static ChaseTrigger instance;
    public GameObject triggerArea;
    public bool isTriggered;

    private void Awake()
    {
        instance = this;
        triggerArea.SetActive(true);
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
    }
}
