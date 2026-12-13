using UnityEngine;

// The humanoid clips only animate the hands. The existing skinned bow also
// has two accessory bones: the grip and the centre vertices of the string.
[DisallowMultipleComponent]
public sealed class BowRig : MonoBehaviour
{
    [SerializeField] private Transform grip;
    [SerializeField] private Transform stringJoint;
    private Quaternion restRotation, drawnRotation;
    private Vector3 restPosition;

    internal bool IsBound => grip && stringJoint && stringJoint.parent == grip;

    private void Awake()
    {
        if (!IsBound) return;
        drawnRotation = restRotation = grip.localRotation;
        restPosition = stringJoint.localPosition;
    }

    internal Vector3 Shaft(Vector3 fingers, Quaternion aim)
    {
        var besideGrip = grip.position + aim * new Vector3(.036f, .024f, 0f);
        return (besideGrip - fingers).normalized;
    }

    internal Vector3 Draw(Vector3 fingers, Quaternion aim, float weight)
    {
        // In this asset the grip points along local X and its top is local -Z.
        var up = aim * Vector3.up;
        var right = aim * Vector3.right;
        var aligned = Quaternion.LookRotation(-up, -right);
        grip.rotation = Quaternion.Slerp(grip.parent.rotation * restRotation, aligned, .84f * weight);
        drawnRotation = grip.localRotation;
        stringJoint.localPosition = Vector3.Lerp(restPosition, grip.InverseTransformPoint(fingers), weight);
        return Vector3.Slerp(aim * Vector3.forward, Shaft(fingers, aim), weight).normalized;
    }

    internal void Release(float settle)
    {
        stringJoint.localPosition = restPosition;
        grip.localRotation = Quaternion.Slerp(drawnRotation, restRotation, settle);
    }

    private void OnDisable()
    {
        if (IsBound) Release(1f);
    }
}
