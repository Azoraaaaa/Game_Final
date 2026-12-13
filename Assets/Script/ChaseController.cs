using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Playables;

// The intro and the rest of the chase have different Timeline bindings.
// No gameplay system may move the pursuer while a director owns its pose.
public sealed class ChaseController : MonoBehaviour
{
    public GameObject originalMonster;
    public GameObject monster;
    public AudioSource audioSource;
    public AudioClip bgmClip;
    [SerializeField] private TimelineCondition[] encounters;

    private static readonly int Running = Animator.StringToHash("isRunning");
    private static readonly int Fallen = Animator.StringToHash("Base Layer.Fallen");
    private readonly Queue<Vector3> path = new(64);
    private Animator animator;
    private int stage = -1;
    private bool following;
    private Vector3 lastStep;
    private const float KeepDistance = 6.5f;

    private void Awake()
    {
        animator = monster.GetComponent<Animator>();
        monster.SetActive(false);
    }

    private void OnEnable()
    {
        foreach (var gate in encounters)
        {
            var director = gate.timelineStates[0].timeline;
            director.played += BeginShot;
            director.stopped += EndShot;
        }
    }

    private void OnDisable()
    {
        foreach (var gate in encounters)
        {
            if (!gate) continue;
            var director = gate.timelineStates[0].timeline;
            if (!director) continue;
            director.played -= BeginShot;
            director.stopped -= EndShot;
        }
    }

    private void BeginShot(PlayableDirector director)
    {
        following = false;
        path.Clear();
        for (int i = 0; i < encounters.Length; ++i)
        {
            if (encounters[i].timelineStates[0].timeline != director) continue;
            stage = i;
            break;
        }
        // A player can jump past an earlier gate or enter from the other side.
        // Ensure the actor bound to this director is live before its first frame.
        for (int i = 0; i < stage; ++i) encounters[i].gameObject.SetActive(false);
        if (ChaseTrigger.instance) ChaseTrigger.instance.isTriggered = true;
        originalMonster.SetActive(stage == 0);
        monster.SetActive(stage > 0);
    }

    // The intro's signal swaps actors behind the camera. EndShot covers a
    // skipped end signal and never needs to move the player or the camera.
    public void timelineEnd()
    {
        originalMonster.SetActive(false);
        monster.SetActive(true);
    }

    private void EndShot(PlayableDirector director)
    {
        if (!isActiveAndEnabled || stage < 0 || !encounters[stage] ||
            encounters[stage].timelineStates[0].timeline != director || !monster) return;
        encounters[stage].gameObject.SetActive(false);
        if (stage == 0) timelineEnd();
        if (stage == encounters.Length - 1)
        {
            if (ChaseTrigger.instance) ChaseTrigger.instance.isTriggered = false;
            // The last shot ends on the death clip. Hold its last pose instead
            // of resuming the run or returning to the old navigation position.
            animator.Play(Fallen, 0, 1f);
            return;
        }
        lastStep = monster.transform.position;
        following = true;
    }

    private void LateUpdate()
    {
        if (!following || PlayerController.ActionsLocked || Time.deltaTime <= 0f) return;
        var player = PlayerController.instance;
        if (!player) return;

        // The jumping section has disconnected walkable islands. Follow the
        // actual ground track around its bends, omitting the peaks of jumps.
        var body = monster.transform;
        var feet = player.transform.position;
        if ((feet - lastStep).sqrMagnitude > 40f * 40f)
        {
            // Fast travel or a checkpoint respawn breaks continuity. The next
            // sequence can still bring its own actor on screen.
            following = false;
            monster.SetActive(false);
            return;
        }
        if (player.onSurface && (feet - lastStep).sqrMagnitude > 1f)
        {
            if (path.Count == 64) path.Dequeue();
            path.Enqueue(feet);
            lastStep = feet;
        }

        float gap = Vector3.Distance(feet, body.position);
        bool run = path.Count != 0 && gap > KeepDistance;
        animator.SetBool(Running, run);
        if (!run) return;

        var goal = path.Peek();
        var heading = Vector3.ProjectOnPlane(goal - body.position, Vector3.up);
        if (heading.sqrMagnitude > .001f)
            body.rotation = Quaternion.RotateTowards(body.rotation, Quaternion.LookRotation(heading), 220f * Time.deltaTime);
        float speed = Mathf.Lerp(3.5f, 6f, Mathf.InverseLerp(9f, 17f, gap));
        body.position = Vector3.MoveTowards(body.position, goal, Mathf.Min(gap - KeepDistance, speed * Time.deltaTime));
        if ((body.position - goal).sqrMagnitude < .04f) path.Dequeue();
    }

    public void PlayBgm()
    {
        audioSource.PlayOneShot(bgmClip);
    }
}
