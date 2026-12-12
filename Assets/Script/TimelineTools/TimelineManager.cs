using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.SceneManagement;
using UnityEngine.Timeline;
using Unity.Cinemachine;

public class TimelineManager : MonoBehaviour
{
    public static TimelineManager Instance { get; private set; }

    [Tooltip("Level openings that start by themselves (Play On Awake). While one plays, the player and the HUD wait for its end.")]
    [SerializeField] private TimelineAsset[] openingTimelines;

    private bool isInDialogue = false;
    private PlayableDirector currentTimeline;
    private PlayableDirector directorToFinishOnDialogueExit;
    private PlayableDirector controlledDirector;
    // The Level1 departure, or a level exit that plays the same way without the boat.
    private bool isDeparture;
    private DialogueManager lessonDialogue;
    public bool IsPlayingLesson => controlledDirector != null && !isDeparture;
    public bool IsPlayingDeparture => controlledDirector != null && isDeparture;

    // The departure carries the player on the boat's deck. If it stops early, they are put back as they were.
    private PlayerController passenger;
    private Transform deck;
    private Transform passengerParent;
    private Vector3 passengerPosition;
    private Quaternion passengerRotation;
    private bool passengerRootMotion;
    private bool passengerController;
    private DirectorWrapMode departureWrap;
    // The departure has finished and asked for the next level. Until that level replaces this one, nothing else runs.
    private bool leavingLevel;
    // What the player is told when the next level does not load. The departure and a level exit each set their own.
    private string stalledText = "The voyage could not continue. Try the boat again.";
    private PlayableDirector opening;
    private Object prologue;
    // The departure sails the boat along its local -Z, so the player faces that way, towards the bow.
    private static readonly Quaternion FacingBow = Quaternion.Euler(0f, 180f, 0f);
    private const double EndTolerance = 0.01;

    // A cinematic is the prologue card, a level opening, a chase, the boss intro, or the departure or a level exit until the next level replaces this one.
    // It holds the player, closes the menus and the map, and leaves only the Esc hint on screen.
    public bool IsPlayingCinematic => IsPlayingDeparture || leavingLevel || opening != null || prologue != null;
    internal bool IsLeavingLevel => leavingLevel;
    // The Timeline this manager started last is playing, a conversation's included, also before its dialogue box
    // opens. The big map waits for it.
    internal bool IsPlayingTimeline => currentTimeline != null && currentTimeline.state == PlayState.Playing;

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

    private void OnEnable()
    {
        if (Instance == this) SceneManager.sceneLoaded += OnSceneLoaded;
    }

    // Play Mode can start in a level whose opening is already playing.
    private void Start()
    {
        if (Instance == this) TakeOverOpening(SceneManager.GetActiveScene());
    }

    public void Play(PlayableDirector timeline) => TryPlay(timeline, false);

    internal bool TryPlay(PlayableDirector timeline, bool chase)
    {
        if (timeline == null)
        {
            Debug.LogWarning("Attempted to play a null timeline!");
            return false;
        }
        if (IsPlayingCinematic || !timeline.isActiveAndEnabled || timeline.playableAsset == null) return false;
        if (chase && (IsPlayingLesson || isInDialogue || IsPlayingTimeline)) return false;
        if (IsPlayingLesson) StopControlledPlayback();
        if (chase)
        {
            if (!PlaySceneCinematic(timeline)) return false;
            currentTimeline = timeline;
            return true;
        }
        currentTimeline = timeline;
        timeline.Play();
        return timeline.playableGraph.IsValid() && (timeline.state == PlayState.Playing || isInDialogue);
    }

    public bool CanPlayLesson(PlayableDirector director, out string reason)
    {
        return CanPlayCinematic(director, "lesson", out reason);
    }

    // Sequence names the cinematic in what the player is told: departure, lesson or ending. Only a lesson needs a conversation.
    private bool CanPlayCinematic(PlayableDirector director, string sequence, out string reason)
    {
        bool lesson = sequence == "lesson";
        reason = $"The {sequence} timeline is unavailable.";
        if (!isActiveAndEnabled || director == null || !director.isActiveAndEnabled ||
            director.gameObject.scene != UnityEngine.SceneManagement.SceneManager.GetActiveScene() ||
            !(director.playableAsset is TimelineAsset asset) || asset.duration <= 0)
            return false;
        if (controlledDirector != null || IsPlayingCinematic || isInDialogue ||
            (currentTimeline != null && currentTimeline.state == PlayState.Playing))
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
        if (!hasCamera || (lesson && !hasDialogue))
        {
            reason = lesson ? "The lesson needs a camera and a dialogue track." : $"The {sequence} camera shot is unavailable.";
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
        if (!CanPlayCinematic(director, "departure", out reason)) return false;
        var player = PlayerController.instance;
        var standPoint = FindDeck(director);
        if (player == null || player.gameObject.scene != director.gameObject.scene || standPoint == null)
        {
            reason = "The boat is not ready to board. Try the boat again.";
            return false;
        }
        ClearScreen();
        Board(player, standPoint);
        // The departure holds its last frame, with the player aboard, until the next level replaces this one.
        departureWrap = director.extrapolationMode;
        director.extrapolationMode = DirectorWrapMode.Hold;
        stalledText = "The voyage could not continue. Try the boat again.";
        if (BeginControlledPlayback(director, true)) return true;
        reason = "The departure could not start. Your fare is paid. Try the boat again.";
        return false;
    }

    // A level exit, such as the altar at the end of Level2. It plays like the departure, holding the player and the HUD,
    // but nobody boards. With a stand point the player is first put there, out of the shot's way; without one they stay
    // where they stand. Either way they wait there until the next level, loaded once at the last frame, replaces this one.
    internal bool TryPlayLevelExit(PlayableDirector director, Transform standPoint, out string reason)
    {
        reason = "The way on is not ready. Try again.";
        var game = GameManager.Instance;
        if (director == null || game == null || game.IsLoadingScene || game.IsParked(director.gameObject.scene)) return false;
        if (!CanPlayCinematic(director, "ending", out reason)) return false;
        if (standPoint != null && !PlaceForExit(director, standPoint))
        {
            reason = "The way on is not ready. Try again.";
            return false;
        }
        ClearScreen();
        departureWrap = director.extrapolationMode;
        director.extrapolationMode = DirectorWrapMode.Hold;
        stalledText = "The way on could not open. Try the seal again.";
        if (BeginControlledPlayback(director, true)) return true;
        reason = "The ending could not start. Try again.";
        return false;
    }

    // Puts the player on the exit's stand point, facing its heading, with any jump, dash or roll stopped. Nothing needs
    // undoing: if the ending then fails to start or to load the next level, the player gets control back right there.
    // Refused aboard a boat, which carries the player, and while the CharacterController is off, as it is all through a
    // climb, whose own moves would undo this one.
    private static bool PlaceForExit(PlayableDirector director, Transform standPoint)
    {
        var player = PlayerController.instance;
        if (player == null || player.gameObject.scene != director.gameObject.scene || player.IsAboard ||
            player.GetComponentInParent<Boat>(true) != null ||
            !player.TryGetComponent<CharacterController>(out var controller) || !controller.enabled) return false;
        player.HaltMoves();
        player.Relocate(standPoint.position, Quaternion.Euler(0f, standPoint.eulerAngles.y, 0f));
        return true;
    }

    // The boat is what the departure's Animation track moves. Its stand point is the player's place on deck.
    private static Transform FindDeck(PlayableDirector director)
    {
        foreach (var track in ((TimelineAsset)director.playableAsset).GetOutputTracks())
            if (track is AnimationTrack && director.GetGenericBinding(track) is Animator animator &&
                animator.TryGetComponent<Boat>(out var boat) && boat.StandPoint != null)
                return boat.StandPoint;
        return null;
    }

    private void Board(PlayerController player, Transform standPoint)
    {
        var body = player.transform;
        passenger = player;
        deck = standPoint;
        passengerParent = body.parent;
        body.GetPositionAndRotation(out passengerPosition, out passengerRotation);
        var animator = player.GetComponent<Animator>();
        passengerRootMotion = animator != null && animator.applyRootMotion;
        passengerController = player.TryGetComponent<CharacterController>(out var controller) && controller.enabled;
        player.HaltMoves();
        // Root motion would walk the idle pose across the deck. The stand point alone places the body.
        if (animator != null) animator.applyRootMotion = false;
        if (controller != null) controller.enabled = false;
        body.SetParent(standPoint, false);
        PinPassenger();
    }

    // Keeps the player on the stand point, facing the bow, with the CharacterController off.
    private void PinPassenger()
    {
        var body = passenger.transform;
        if (body.parent != deck) body.SetParent(deck, false);
        body.SetLocalPositionAndRotation(Vector3.zero, FacingBow);
        if (passenger.TryGetComponent<CharacterController>(out var controller) && controller.enabled) controller.enabled = false;
    }

    // An unfinished departure puts the player back where they boarded, in control again.
    // A level parked by Return to Home stays dormant, its player too.
    private void Disembark()
    {
        var player = passenger;
        passenger = null;
        deck = null;
        // A director can stop during scene destruction. Detaching then can leave the old
        // player in an unloaded scene, still applying fall damage to the new player.
        if (leavingLevel || player == null)
        {
            passengerParent = null;
            return;
        }
        var body = player.transform;
        var controller = player.GetComponent<CharacterController>();
        if (controller != null) controller.enabled = false;
        body.SetParent(passengerParent ? passengerParent : null, false);
        body.SetPositionAndRotation(passengerPosition, passengerRotation);
        if (player.TryGetComponent<Animator>(out var animator)) animator.applyRootMotion = passengerRootMotion;
        if (controller != null) controller.enabled = passengerController;
        passengerParent = null;
        var game = GameManager.Instance;
        if (game != null && game.IsParked(player.gameObject.scene)) player.gameObject.SetActive(false);
    }

    // At its last frame the departure, or a level exit, asks once for the next level, which unloads this one and its player.
    private void UpdateDeparture()
    {
        if (passenger != null && deck != null) PinPassenger();
        var director = controlledDirector;
        if (leavingLevel || director.time < director.duration - EndTolerance || UIController.MenuOpen || Time.timeScale <= 0f)
            return;
        leavingLevel = true;
        var game = GameManager.Instance;
        if (game != null) game.LoadNextScene();
        if (game != null && game.IsLoadingScene) return;
        // Nothing is loading. Rather than leave the player held, give control back, and the departure's passenger at the dock.
        leavingLevel = false;
        StopControlledPlayback();
        if (UIManager.instance != null) UIManager.instance.ShowNotification(stalledText, 4f);
    }

    // A level opening plays by itself (Play On Awake). It holds the player and the HUD until it ends.
    private void TakeOverOpening(Scene scene)
    {
        if (opening != null || openingTimelines == null) return;
        foreach (var director in FindObjectsByType<PlayableDirector>(FindObjectsInactive.Exclude))
        {
            if (director.gameObject.scene != scene || !director.isActiveAndEnabled || HasHalted(director) ||
                !(director.playableAsset is TimelineAsset asset) || System.Array.IndexOf(openingTimelines, asset) < 0) continue;
            opening = director;
            ClearScreen();
            return;
        }
    }

    internal void PlayBossIntro(PlayableDirector director) => PlaySceneCinematic(director);

    // Chases and the altar intro hold the same input and HUD lock as a level opening.
    private bool PlaySceneCinematic(PlayableDirector director)
    {
        opening = director;
        if (PlayerController.instance != null) PlayerController.instance.HaltMoves();
        ClearScreen();
        director.Play();
        if (director.playableGraph.IsValid() && director.state == PlayState.Playing) return true;
        if (opening == director) opening = null;
        return false;
    }

    // The prologue card opens Level1. It holds the player and the HUD until it is destroyed.
    internal void BeginPrologue(Object card)
    {
        if (!isActiveAndEnabled || card == null) return;
        prologue = card;
        ClearScreen();
    }

    internal void EndPrologue(Object card)
    {
        if (ReferenceEquals(prologue, card)) prologue = null;
    }

    // A cinematic starts: menus close the way Esc closes them, top first, and the big map closes too.
    private static void ClearScreen()
    {
        if (UIController.instance != null) UIController.instance.CloseAllPanels();
        foreach (var map in FindObjectsByType<MapController>(FindObjectsInactive.Exclude)) map.CloseMap();
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        // The level that was left took its directors, prologue card and player with it. Forget them without touching them.
        if (!ReferenceEquals(controlledDirector, null) && controlledDirector == null) ReleaseControlledPlayback();
        if (opening == null) opening = null;
        if (prologue == null) prologue = null;
        leavingLevel = false;
        TakeOverOpening(scene);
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
        if (isDeparture && controlledDirector != null) controlledDirector.extrapolationMode = departureWrap;
        if (isDeparture) Disembark();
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
             (isDeparture && HasHalted(controlledDirector))))
            StopControlledPlayback();
        else if (IsPlayingDeparture) UpdateDeparture();
        // A level opening ends by itself, and the player and the HUD come back with it.
        if (!ReferenceEquals(opening, null) && (opening == null || !opening.isActiveAndEnabled || HasHalted(opening)))
            opening = null;
    }

    // A director that is not playing has ended or been stopped. The editor's own pause or step is neither,
    // though while the editor is paused a playing director reads as not playing.
    private static bool HasHalted(PlayableDirector director)
    {
#if UNITY_EDITOR
        if (UnityEditor.EditorApplication.isPaused) return false;
#endif
        return director.state != PlayState.Playing;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        StopControlledPlayback();
        leavingLevel = false;
        opening = null;
        prologue = null;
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
