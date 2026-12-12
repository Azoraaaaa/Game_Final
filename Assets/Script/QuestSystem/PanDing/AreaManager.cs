using UnityEngine;
using UnityEngine.Playables;

public class AreaManager : MonoBehaviour
{
    public AreaZone[] zones;
    public PlayableDirector bossUnlockTimeline;
    public GameObject bossCanvas;
    private bool unlocked;
    internal bool IsUnlocked => unlocked;

    private void Awake()
    {
        if (bossCanvas != null) bossCanvas.SetActive(false);
    }

    public void CheckAllZones()
    {
        if (unlocked || bossUnlockTimeline == null || !bossUnlockTimeline.isActiveAndEnabled ||
            bossUnlockTimeline.playableAsset == null || zones == null || zones.Length == 0) return;
        foreach (var zone in zones)
            if (zone == null || !zone.HasGem) return;

        unlocked = true;
        bossUnlockTimeline.stopped += OnIntroStopped;
        if (TimelineManager.Instance != null) TimelineManager.Instance.PlayBossIntro(bossUnlockTimeline);
        else bossUnlockTimeline.Play();
    }

    private void OnIntroStopped(PlayableDirector director)
    {
        director.stopped -= OnIntroStopped;
        if (isActiveAndEnabled && bossCanvas != null) bossCanvas.SetActive(true);
    }

    private void OnDisable()
    {
        if (bossUnlockTimeline != null) bossUnlockTimeline.stopped -= OnIntroStopped;
    }
}
