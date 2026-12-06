public class LocationTrigger1 : LocationTrigger
{
    public new static LocationTrigger1 instance;
    protected override void Awake() => instance = this;
    protected override void OnActivated()
    {
        if (ChaseTrigger.instance != null) ChaseTrigger.instance.isTriggered = true;
    }
}
