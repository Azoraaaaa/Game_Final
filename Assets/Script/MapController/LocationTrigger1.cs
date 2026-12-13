public class LocationTrigger1 : LocationTrigger
{
    public new static LocationTrigger1 instance;
    protected override void Awake() => instance = this;
    protected override void OnActivated()
    {
        // Discovering the beacon on a return trip must not restart the chase hints.
        var chase = ChaseTrigger.instance;
        if (chase && chase.triggerArea && chase.triggerArea.activeSelf) chase.isTriggered = true;
    }
}
