using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// While a cinematic plays in this level, the HUD steps aside and only the Esc hint stays on screen.
// The hint hides while the pause menu is open and once the finished departure loads the next level.
public sealed class CinematicOverlay : MonoBehaviour
{
    // The level's HUD canvases under "All Canvas": minimap and bars, the quest bar, and the notices.
    private static readonly string[] HudCanvasNames = { "MainUICanvas", "Quest Canvas", "NotificationCanvas" };
    private readonly List<(Canvas canvas, bool enabled)> hiddenHud = new List<(Canvas canvas, bool enabled)>();
    private bool hudHidden;
    private GameObject hint;

    private void Start()
    {
        // Built like the interaction prompt (WorldInteraction), on a canvas above the HUD and the prologue card.
        var root = new GameObject("Cinematic HUD", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        root.transform.SetParent(transform, false);
        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 20;
        var scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280, 720);
        scaler.matchWidthOrHeight = 0.5f;

        var box = (RectTransform)new GameObject("Esc hint", typeof(RectTransform), typeof(Image)).transform;
        box.SetParent(root.transform, false);
        box.anchorMin = box.anchorMax = box.pivot = new Vector2(1f, 0f);
        box.anchoredPosition = new Vector2(-24f, 24f);
        var background = box.GetComponent<Image>();
        background.color = new Color(.055f, .095f, .12f, .92f);
        background.raycastTarget = false;
        var label = new GameObject("Action", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
        label.transform.SetParent(box, false);
        label.rectTransform.anchorMin = Vector2.zero;
        label.rectTransform.anchorMax = Vector2.one;
        label.rectTransform.sizeDelta = Vector2.zero;
        label.fontSize = 21;
        label.alignment = TextAlignmentOptions.Center;
        label.raycastTarget = false;
        label.text = "Esc  Pause";
        box.sizeDelta = new Vector2(label.preferredWidth + 32f, 36f);
        hint = box.gameObject;
        hint.SetActive(false);
    }

    private void LateUpdate()
    {
        var timelines = TimelineManager.Instance;
        bool playing = timelines != null && timelines.IsPlayingCinematic && SceneManager.GetActiveScene() == gameObject.scene;
        SetHudHidden(playing);
        if (hint != null)
            hint.SetActive(playing && !timelines.IsLeavingLevel && !UIController.MenuOpen && Time.timeScale > 0f);
    }

    private void OnDisable()
    {
        SetHudHidden(false);
        if (hint != null) hint.SetActive(false);
    }

    // Canvas.enabled hides a canvas without stopping its scripts. Each one gets back the state it had.
    private void SetHudHidden(bool hide)
    {
        if (hide == hudHidden) return;
        hudHidden = hide;
        if (!hide)
        {
            foreach (var (canvas, enabled) in hiddenHud)
                if (canvas != null) canvas.enabled = enabled;
            hiddenHud.Clear();
            return;
        }
        foreach (var root in gameObject.scene.GetRootGameObjects())
            foreach (var canvas in root.GetComponentsInChildren<Canvas>(true))
                if (System.Array.IndexOf(HudCanvasNames, canvas.name) >= 0) Hide(canvas);
        // The weapon bar is a run object that goes from level to level with the player.
        var run = UIController.instance;
        if (run != null && run.weaponCanvasPrefab != null && run.weaponCanvasPrefab.TryGetComponent<DontDestroy>(out var slot))
        {
            var weapons = DontDestroy.GetRunObject(slot.objectIndex);
            if (weapons != null && weapons.TryGetComponent<Canvas>(out var weaponCanvas)) Hide(weaponCanvas);
        }
    }

    private void Hide(Canvas canvas)
    {
        hiddenHud.Add((canvas, canvas.enabled));
        canvas.enabled = false;
    }
}
