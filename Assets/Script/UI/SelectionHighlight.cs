using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Marks the button that Enter will press: its labels turn gold and bold while it is selected.
// With followPointer, moving the mouse onto the button selects it, so mouse and keys share one highlight.
[DisallowMultipleComponent]
public sealed class SelectionHighlight : MonoBehaviour, ISelectHandler, IDeselectHandler, IPointerEnterHandler
{
    private static readonly Color Gold = new Color(1f, 0.78f, 0.28f);

    private Selectable button;
    private bool followPointer;
    private TMP_Text[] labels;
    private Color[] colors;
    private FontStyles[] styles;
    private bool lit;

    internal static void Attach(Selectable button, bool followPointer, params TMP_Text[] labels)
    {
        if (button == null) return;
        if (!button.TryGetComponent<SelectionHighlight>(out var mark))
            mark = button.gameObject.AddComponent<SelectionHighlight>();
        mark.Setup(button, followPointer, labels);
    }

    private void Setup(Selectable target, bool pointer, TMP_Text[] targets)
    {
        SetLit(false);
        button = target;
        followPointer = pointer;
        labels = targets ?? new TMP_Text[0];
        colors = new Color[labels.Length];
        styles = new FontStyles[labels.Length];
        for (int i = 0; i < labels.Length; i++)
        {
            if (labels[i] == null) continue;
            colors[i] = labels[i].color;
            styles[i] = labels[i].fontStyle;
        }
        SetLit(IsSelected());
    }

    public void OnSelect(BaseEventData eventData) => SetLit(true);

    public void OnDeselect(BaseEventData eventData) => SetLit(false);

    public void OnPointerEnter(PointerEventData eventData)
    {
        var events = EventSystem.current;
        // Options that appear under a resting pointer keep the default highlight until the mouse moves.
        if (!followPointer || events == null || button == null || !button.IsInteractable() ||
            eventData == null || eventData.delta.sqrMagnitude <= 0f || events.currentSelectedGameObject == gameObject)
            return;
        events.SetSelectedGameObject(gameObject, eventData);
    }

    private void OnEnable() => SetLit(IsSelected());

    private bool IsSelected()
    {
        var events = EventSystem.current;
        return events != null && events.currentSelectedGameObject == gameObject;
    }

    private void SetLit(bool on)
    {
        if (labels == null || lit == on) return;
        lit = on;
        for (int i = 0; i < labels.Length; i++)
        {
            if (labels[i] == null) continue;
            labels[i].color = on ? Gold : colors[i];
            labels[i].fontStyle = on ? styles[i] | FontStyles.Bold : styles[i];
        }
    }
}
