using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;
using Unity.Cinemachine;

public class TimelineManager : MonoBehaviour
{
    public static TimelineManager Instance { get; private set; }

    private bool isInDialogue = false;
    private PlayableDirector currentTimeline;
    private PlayableDirector directorToFinishOnDialogueExit;
    private PlayableDirector controlledDirector;
    private bool isDeparture;
    private DialogueManager lessonDialogue;
    public bool IsPlayingLesson => controlledDirector != null && !isDeparture;
    public bool IsPlayingDeparture => controlledDirector != null && isDeparture;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }
        else
        {
            Destroy(gameObject);
        }
    }

    public void Play(PlayableDirector timeline)
    {
        if (timeline != null)
        {
            if (IsPlayingDeparture) return;
            if (IsPlayingLesson) StopControlledPlayback();
            currentTimeline = timeline;
            timeline.Play();
        }
        else
        {
            Debug.LogWarning("Attempted to play a null timeline!");
        }
    }

    public bool CanPlayLesson(PlayableDirector director, out string reason)
    {
        return CanPlayCinematic(director, false, out reason);
    }

    private bool CanPlayCinematic(PlayableDirector director, bool departure, out string reason)
    {
        string sequence = departure ? "departure" : "lesson";
        reason = $"The {sequence} timeline is unavailable.";
        if (!isActiveAndEnabled || director == null || !director.isActiveAndEnabled ||
            director.gameObject.scene != UnityEngine.SceneManagement.SceneManager.GetActiveScene() ||
            !(director.playableAsset is TimelineAsset asset) || asset.duration <= 0)
            return false;
        if (controlledDirector != null || isInDialogue || (currentTimeline != null && currentTimeline.state == PlayState.Playing))
        {
            reason = "Finish the current conversation or cutscene first.";
            return false;
        }

        bool hasCamera = false;
        bool hasDialogue = false;
        foreach (var track in asset.GetOutputTracks())
        {
            var binding = director.GetGenericBinding(track);
            if (track.mutedInHierarchy || binding == null)
            {
                reason = $"The {sequence} track '{track.name}' is unavailable.";
                return false;
            }
            if (track is CinemachineTrack)
            {
                var brain = binding as CinemachineBrain;
                if (brain == null || !brain.isActiveAndEnabled)
                {
                    reason = $"The {sequence} camera is unavailable.";
                    return false;
                }
                foreach (var clip in track.GetClips())
                {
                    if (!(clip.asset is CinemachineShot shot) || shot.VirtualCamera.Resolve(director) == null)
                    {
                        reason = $"A camera shot for the {sequence} is missing.";
                        return false;
                    }
                    hasCamera = true;
                }
            }
            if (track is DialogueTrack)
            {
                if (binding != DialogueManager.Instance)
                {
                    reason = "The lesson dialogue is unavailable.";
                    return false;
                }
                foreach (var clip in track.GetClips())
                {
                    if (!(clip.asset is DialogueClip line) || line.startingNode == null || !line.startingNode.IsValid())
                    {
                        reason = "A conversation for the lesson is missing.";
                        return false;
                    }
                    hasDialogue = true;
                }
            }
        }
        if (!hasCamera || (!departure && !hasDialogue))
        {
            reason = departure ? "The departure camera shot is unavailable." : "The lesson needs a camera and a dialogue track.";
            return false;
        }
        reason = null;
        return true;
    }

    public bool PlayLesson(PlayableDirector director)
    {
        if (!CanPlayLesson(director, out _)) return false;
        return BeginControlledPlayback(director, false);
    }

    public bool TryPlayDeparture(PlayableDirector director, out string reason)
    {
        reason = "Your current voyage is unavailable. Try the boat again.";
        var run = UIController.instance;
        if (run == null || !run.CanDepartLevel1(out reason)) return false;
        if (!CanPlayCinematic(director, true, out reason)) return false;
        if (BeginControlledPlayback(director, true)) return true;
        reason = "The departure could not start. Your fare is paid. Try the boat again.";
        return false;
    }

    public void InterruptDeparture()
    {
        if (IsPlayingDeparture) StopControlledPlayback();
    }

    private bool BeginControlledPlayback(PlayableDirector director, bool departure)
    {
        controlledDirector = currentTimeline = director;
        isDeparture = departure;
        lessonDialogue = departure ? null : DialogueManager.Instance;
        director.stopped += OnControlledStopped;
        try
        {
            director.time = 0;
            director.Play();
            if (director.playableGraph.IsValid() && (director.state == PlayState.Playing || isInDialogue))
                return true;
        }
        catch (System.Exception error)
        {
            Debug.LogException(error, director);
        }
        StopControlledPlayback();
        return false;
    }

    private void OnControlledStopped(PlayableDirector director)
    {
        if (director == controlledDirector) ReleaseControlledPlayback();
    }

    private void StopControlledPlayback()
    {
        var director = controlledDirector;
        ReleaseControlledPlayback();
        // Destroying the Timeline graph releases its Cinemachine camera override.
        if (director != null && director.playableGraph.IsValid()) director.Stop();
    }

    private void ReleaseControlledPlayback()
    {
        if (ReferenceEquals(controlledDirector, null)) return;
        if (controlledDirector != null) controlledDirector.stopped -= OnControlledStopped;
        controlledDirector = null;
        isDeparture = false;
        currentTimeline = null;
        directorToFinishOnDialogueExit = null;
        isInDialogue = false;
        if (lessonDialogue != null) lessonDialogue.CancelTimelineDialogue();
        lessonDialogue = null;
    }

    private void LateUpdate()
    {
        if (!ReferenceEquals(controlledDirector, null) &&
            (controlledDirector == null || !controlledDirector.isActiveAndEnabled || !controlledDirector.playableGraph.IsValid() ||
             (isDeparture && controlledDirector.state != PlayState.Playing)))
            StopControlledPlayback();
    }

    private void OnDisable()
    {
        StopControlledPlayback();
    }

    public void StartDialogue() => PauseForDialogue(false);

    internal void PauseForDialogue(bool finishTimelineOnExit)
    {
        isInDialogue = true;
        directorToFinishOnDialogueExit = finishTimelineOnExit ? currentTimeline : null;
        if (currentTimeline != null)
        {
            currentTimeline.Pause();
        }
    }

    public void EndDialogue()
    {
        isInDialogue = false;
        var finished = directorToFinishOnDialogueExit;
        directorToFinishOnDialogueExit = null;
        if (finished != null && finished == currentTimeline)
        {
            currentTimeline = null;
            finished.Stop();
        }
        else if (currentTimeline != null) currentTimeline.Resume();
    }

    public bool IsInDialogue()
    {
        return isInDialogue;
    }
}
