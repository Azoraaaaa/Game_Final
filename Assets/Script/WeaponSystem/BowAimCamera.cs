using Unity.Cinemachine;
using UnityEngine;

// A temporary correction on the player's live FreeLook. Cinematics, the map
// and the serialized orbit/lens settings keep their normal camera state.
[DisallowMultipleComponent]
public sealed class BowAimCamera : CinemachineExtension
{
    private const float DegreesPerPixel = .105f;
    private const float Transition = .18f;
    private PlayerController player;
    private CinemachineOrbitalFollow orbit;
    private bool aiming;
    private float weight, pitch, yaw;
    private Vector2 entryView, entryOrbit;

    internal static BowAimCamera Find(PlayerController player)
    {
        if (!player.cam.TryGetComponent<CinemachineBrain>(out var brain) ||
            brain.ActiveVirtualCamera is not CinemachineCamera camera ||
            !camera.Follow || !camera.Follow.IsChildOf(player.transform) ||
            !camera.TryGetComponent<CinemachineOrbitalFollow>(out var orbit)) return null;

        if (!camera.TryGetComponent<BowAimCamera>(out var aim))
            aim = camera.gameObject.AddComponent<BowAimCamera>();
        aim.orbit = orbit;
        aim.player = player;
        return aim;
    }

    internal void Aim(Vector2 mouseDelta)
    {
        if (!orbit || !player) return;
        if (!aiming)
        {
            // A three-ring orbit stores a spline parameter, not the camera pitch.
            // Start from exactly the orientation visible on the preceding frame.
            var angles = player.cam.transform.eulerAngles;
            yaw = angles.y;
            pitch = Mathf.DeltaAngle(0f, angles.x);
            entryView = new Vector2(yaw, pitch);
            entryOrbit = new Vector2(orbit.HorizontalAxis.Value, orbit.VerticalAxis.Value);
        }
        aiming = true;
        // Input System pointer deltas already represent the whole frame.
        yaw = Mathf.DeltaAngle(0f, yaw + mouseDelta.x * DegreesPerPixel);
        pitch = Mathf.Clamp(pitch - mouseDelta.y * DegreesPerPixel, Mathf.Min(-55f, entryView.y),
            Mathf.Max(65f, entryView.y));
    }

    internal void End(bool immediate)
    {
        if (aiming && orbit)
        {
            // Return only the player's look delta. Repeated taps must not
            // progressively recenter or wind the orbit up to a limit.
            orbit.HorizontalAxis.Value = orbit.HorizontalAxis.ClampValue(entryOrbit.x + Mathf.DeltaAngle(entryView.x, yaw));
            orbit.VerticalAxis.Value = orbit.VerticalAxis.ClampValue(entryOrbit.y + pitch - entryView.y);
        }
        aiming = false;
        if (immediate) weight = 0f;
    }

    protected override void PostPipelineStageCallback(CinemachineVirtualCameraBase vcam,
        CinemachineCore.Stage stage, ref CameraState state, float deltaTime)
    {
        if (stage != CinemachineCore.Stage.Finalize || (!aiming && weight <= 0f)) return;
        if (!player || !player.isActiveAndEnabled || !orbit || !vcam.Follow ||
            !vcam.Follow.IsChildOf(player.transform) || PlayerController.ActionsLocked)
        {
            End(true);
            return;
        }

        weight = Mathf.MoveTowards(weight, aiming ? 1f : 0f, deltaTime < 0f ? 1f : deltaTime / Transition);
        if (weight <= 0f) return;
        float blend = Mathf.SmoothStep(0f, 1f, weight);
        var orientation = Quaternion.Euler(pitch, yaw, 0f);
        // Anchor to the capsule, so walking and drawing do not move the reticle with the head bone.
        var pivot = player.transform.position + Vector3.up * 1.50f;
        var shoulder = pivot + orientation * new Vector3(.63f, .12f, -2.05f);
        var offset = Vector3.Lerp(state.GetFinalPosition(), shoulder, blend) - pivot;
        if (Physics.SphereCast(pivot, .2f, offset.normalized, out var wall, offset.magnitude,
                player.surfaceLayer, QueryTriggerInteraction.Ignore))
            offset = offset.normalized * Mathf.Max(0f, wall.distance - .025f);

        state.PositionCorrection = pivot + offset - state.RawPosition;
        var rotation = aiming ? orientation : Quaternion.Slerp(state.GetCorrectedOrientation(), orientation, blend);
        state.OrientationCorrection = Quaternion.Inverse(state.RawOrientation) * rotation;
        state.Lens.FieldOfView = Mathf.Lerp(state.Lens.FieldOfView, 44f, blend);
    }
}
