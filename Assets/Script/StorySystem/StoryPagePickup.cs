using UnityEngine;

public abstract class StoryPagePickup : WorldPickup
{
    protected abstract int Page { get; }
    internal int PageNumber => Page;
    internal bool CanCollect => isActiveAndEnabled && Available;
    protected override string PickupName => $"Story page {Page}";
    protected override bool Available => StoryManager.instance != null && !StoryManager.instance.IsCollected(Page);

    protected override void Collect()
    {
        var story = StoryManager.instance;
        if (story == null || !story.CollectPage(Page)) return;
        UIController.instance?.PlayPickupSound();
        var ui = UIManager.instance;
        ui?.ShowFirstPickup("Journal page", story.PageIcon(Page), PickupName, "Open your journal with U to read this page.");
        ui?.ShowPickupResult($"Journal updated: page {Page}.");
        Destroy(gameObject);
    }
}
