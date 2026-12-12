using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Collider))]
public class TimelineTrigger : MonoBehaviour, IWorldInteraction
{
    [SerializeField] private TimelineCondition timelineCondition;
    [SerializeField] private Transform talkAnchor;
    [SerializeField] private Texture talkBubble;
    [SerializeField] private string speakerName;
    [Tooltip("Optional. Replaces the prompt, such as E  Open the seal. Left empty, the prompt is E  Talk to and the Speaker Name, " +
        "or E  Interact without one.")]
    [SerializeField] private string promptText;
    private Transform head;
    private Renderer body;
    private RawImage marker;
    private bool playerInRange;
    private Collider zone;
    private string prompt;

    public bool isChase;

    // The quest map marks NPCs where they stand, under the name their talk prompt uses.
    internal Transform TalkAnchor => talkAnchor;
    internal string SpeakerName => speakerName;

    private void OnEnable() => WorldInteraction.Register(this);
    private void OnDisable()
    {
        WorldInteraction.Unregister(this);
        playerInRange = false;
        if (marker != null) marker.gameObject.SetActive(false);
    }

    private void Start()
    {
        zone = GetComponent<Collider>();
        zone.isTrigger = true;
        if (timelineCondition == null) timelineCondition = GetComponent<TimelineCondition>();
        prompt = !string.IsNullOrEmpty(promptText) ? promptText
            : string.IsNullOrEmpty(speakerName) ? "E  Interact" : "E  Talk to " + speakerName;
        if (talkAnchor == null) return;
        var actor = talkAnchor.GetComponentInChildren<Animator>();
        if (actor != null && actor.isHuman) head = actor.GetBoneTransform(HumanBodyBones.Head);
        body = talkAnchor.GetComponentInChildren<SkinnedMeshRenderer>();
    }

    internal void UpdateTalkMarker(RectTransform canvas, PlayerController player, Camera camera)
    {
        if (talkAnchor == null || talkBubble == null) return;
        Vector3 position = talkAnchor.position + Vector3.up * 2.35f;
        if (head != null) position = head.position + Vector3.up * .52f;
        else if (body != null) position = new Vector3(body.bounds.center.x, body.bounds.max.y + .32f, body.bounds.center.z);
        bool visible = player != null && camera != null && talkAnchor.gameObject.activeInHierarchy &&
            (player.transform.position - position).sqrMagnitude <= 26f * 26f &&
            timelineCondition != null && timelineCondition.IsInteractionAvailable();
        Vector3 screen = visible ? camera.WorldToViewportPoint(position) : default;
        visible &= screen.z > 0 && screen.x > 0 && screen.x < 1 && screen.y > 0 && screen.y < 1;
        if (!visible)
        {
            if (marker != null) marker.gameObject.SetActive(false);
            return;
        }
        if (marker == null)
        {
            marker = new GameObject(speakerName + " talk bubble", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            marker.transform.SetParent(canvas, false);
            marker.raycastTarget = false;
            marker.texture = talkBubble;
            marker.uvRect = new Rect(0, 0, .5f, .5f); // Three-dot tile in the supplied 2x2 sheet.
            var shadow = marker.gameObject.AddComponent<Shadow>();
            shadow.effectDistance = new Vector2(1.5f, -2f);
            shadow.effectColor = new Color(.02f, .05f, .06f, .95f);
            marker.rectTransform.sizeDelta = new Vector2(40f, 40f);
        }
        marker.rectTransform.anchorMin = marker.rectTransform.anchorMax = new Vector2(screen.x, screen.y);
        marker.rectTransform.anchoredPosition = Vector2.zero;
        marker.gameObject.SetActive(true);
    }

    private void Update()
    {
        if (isChase && playerInRange && !PlayerController.ControlLocked &&
            WorldInteraction.StillInside(zone, PlayerController.instance) &&
            timelineCondition != null && timelineCondition.IsInteractionAvailable())
            timelineCondition.TryPlayTimeline(true);
    }

    public bool TryGetInteraction(PlayerController player, out Vector3 point, out string text)
    {
        point = talkAnchor != null ? talkAnchor.position : transform.position;
        text = prompt;
        return !isChase && playerInRange && WorldInteraction.StillInside(zone, player) &&
            timelineCondition != null && timelineCondition.IsInteractionAvailable();
    }

    public void Interact(PlayerController player) => TryPlayTimeline();
    private void TryPlayTimeline()
    {
        if (timelineCondition != null) timelineCondition.TryPlayTimeline();
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Player")) playerInRange = true;
    }

    private void OnTriggerExit(Collider other)
    {
        if (other.CompareTag("Player")) playerInRange = false;
    }

    private void OnDestroy()
    {
        if (marker != null) Destroy(marker.gameObject);
    }
}
