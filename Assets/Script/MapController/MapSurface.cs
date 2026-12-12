using UnityEngine;
using UnityEngine.EventSystems;

// One hit surface for the whole chart. A drag never activates a symbol or places a pin.
// Use local pointer coordinates even on scaled Canvas or non-native Game view resolutions.
[RequireComponent(typeof(RectTransform))]
public sealed class MapSurface : MonoBehaviour, IScrollHandler, IDragHandler, IBeginDragHandler,
    IPointerClickHandler, IPointerMoveHandler, IPointerExitHandler
{
    internal WorldMapView Owner { get; set; }

    private Vector2 Local(PointerEventData e, Vector2 screen)
    {
        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            (RectTransform)transform, screen, e.pressEventCamera, out var point);
        return point;
    }

    public void OnBeginDrag(PointerEventData e) => e.eligibleForClick = false;
    public void OnDrag(PointerEventData e)
    {
        if (e.button == PointerEventData.InputButton.Left)
            Owner.Drag(Local(e, e.position) - Local(e, e.position - e.delta));
    }

    public void OnScroll(PointerEventData e)
    {
        if (e.scrollDelta.y != 0) Owner.Wheel(Local(e, e.position), e.scrollDelta.y);
    }

    public void OnPointerClick(PointerEventData e)
    {
        if (e.dragging || e.button == PointerEventData.InputButton.Middle) return;
        Owner.Click(Local(e, e.position), e.button == PointerEventData.InputButton.Right);
    }

    public void OnPointerMove(PointerEventData e) => Owner.Hover(Local(e, e.position));
    public void OnPointerExit(PointerEventData e) => Owner.Hover(null);
}
