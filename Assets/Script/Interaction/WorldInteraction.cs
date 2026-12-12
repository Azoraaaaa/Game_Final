using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

public interface IWorldInteraction
{
    bool TryGetInteraction(PlayerController player, out Vector3 point, out string prompt);
    void Interact(PlayerController player);
}

// The same selected target supplies the visible instruction and receives the key edge.
public sealed class WorldInteraction : MonoBehaviour
{
    private static readonly HashSet<IWorldInteraction> candidates = new();
    // Enumerable pattern keeps the HashSet enumerator unboxed for map/guide
    // queries without exposing the mutable set to callers.
    internal readonly struct TargetView
    {
        public HashSet<IWorldInteraction>.Enumerator GetEnumerator() => candidates.GetEnumerator();
    }
    internal static TargetView RegisteredTargets => default;
    public IWorldInteraction CurrentTarget { get; private set; }
    public string CurrentPrompt { get; private set; }
    private RectTransform overlay;
    private TextMeshProUGUI label;
    private RectTransform promptBox;

    public static void Register(IWorldInteraction target) => candidates.Add(target);
    public static void Unregister(IWorldInteraction target) => candidates.Remove(target);

    // Relocate temporarily disables the CharacterController, so a trigger exit can be missed.
    internal static bool StillInside(Collider zone, Collider occupant) =>
        zone != null && zone.enabled && zone.isTrigger && occupant != null && occupant.enabled &&
        occupant.gameObject.activeInHierarchy && zone.bounds.Intersects(occupant.bounds);

    internal static bool StillInside(Collider zone, PlayerController player) =>
        player != null && player.TryGetComponent<CharacterController>(out var body) && StillInside(zone, body);

    private void Start()
    {
        var root = new GameObject("World interaction HUD", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        root.transform.SetParent(transform, false);
        overlay = (RectTransform)root.transform;
        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 8;
        var scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280, 720);
        scaler.matchWidthOrHeight = 0.5f;

        promptBox = (RectTransform)new GameObject("Action prompt", typeof(RectTransform), typeof(Image)).transform;
        promptBox.SetParent(overlay, false);
        promptBox.anchorMin = promptBox.anchorMax = new Vector2(.5f, .13f);
        var background = promptBox.GetComponent<Image>();
        background.color = new Color(.055f, .095f, .12f, .92f);
        background.raycastTarget = false;
        label = new GameObject("Action", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
        label.transform.SetParent(promptBox, false);
        label.rectTransform.anchorMin = Vector2.zero;
        label.rectTransform.anchorMax = Vector2.one;
        label.rectTransform.sizeDelta = Vector2.zero;
        label.fontSize = 21;
        label.alignment = TextAlignmentOptions.Center;
        label.raycastTarget = false;
        promptBox.gameObject.SetActive(false);
    }

    private void LateUpdate()
    {
        var player = PlayerController.instance;
        var camera = Camera.main;
        // Nothing is offered under an open big map: no prompt, no talk bubbles, and E does nothing until it closes.
        bool browsing = player != null && player.gameObject.scene == gameObject.scene &&
            SceneManager.GetActiveScene() == gameObject.scene && Time.timeScale > 0 && !PlayerController.ControlLocked &&
            !MapController.IsOpenIn(gameObject.scene);
        IWorldInteraction best = null;
        string text = null;
        float bestScore = float.PositiveInfinity;
        EntityId bestId = EntityId.None;
        foreach (var entry in candidates)
        {
            var component = (MonoBehaviour)entry;
            if (component == null || !component.isActiveAndEnabled || component.gameObject.scene != gameObject.scene) continue;
            if (entry is TimelineTrigger trigger) trigger.UpdateTalkMarker(overlay, browsing ? player : null, camera);
            if (!browsing || !entry.TryGetInteraction(player, out var point, out var hint)) continue;

            Vector3 offset = point - player.transform.position;
            Vector3 facing = camera != null ? camera.transform.forward : player.transform.forward;
            facing.y = 0f;
            var planar = new Vector3(offset.x, 0, offset.z);
            float score = offset.magnitude + 1.5f * (1f - Vector3.Dot(facing.normalized, planar.normalized));
            EntityId id = component.GetEntityId();
            if (score > bestScore || (score == bestScore && best != null && id >= bestId)) continue;
            best = entry;
            bestScore = score;
            bestId = id;
            text = hint;
        }
        bool samePrompt = best != null && ReferenceEquals(best, CurrentTarget) && text == CurrentPrompt;
        if (text != CurrentPrompt)
        {
            label.text = text;
            promptBox.gameObject.SetActive(best != null);
            if (best != null) promptBox.sizeDelta = new Vector2(label.preferredWidth + 32f, 36f);
        }
        CurrentTarget = best;
        CurrentPrompt = text;
        if (samePrompt && Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
            best.Interact(player);
    }

    private void OnDisable()
    {
        CurrentTarget = null;
        CurrentPrompt = null;
        if (promptBox != null) promptBox.gameObject.SetActive(false);
    }
}
