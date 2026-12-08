using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Marks the player on the big map: where the character stands and which way the character faces.
// Turning only the camera leaves it alone. The map is a drawing rather than a top-down render, so landmarks
// pin it to the level: each landmark is a location ID whose map icon and discovery point share that ID.
// The marker follows the affine fit through them (exact for three landmarks).
[RequireComponent(typeof(RectTransform))]
public sealed class MapPlayerMarker : MonoBehaviour
{
    [Tooltip("Location IDs that pair a map icon with the discovery point of the same ID. Level 1: spawn, Chief, dock.")]
    [SerializeField] private string[] landmarks = { "Home", "Chief", "Spot1" };
    [SerializeField] private Graphic arrow;

    private RectTransform marker;
    private RectTransform layer;
    // A point on the map, in the parent's space: origin + east * world x + north * world z.
    private Vector2 origin, east, north;
    private bool calibrated;
    // The fit has been tried since the map opened. A map that cannot be fitted is tried once per opening, not every frame.
    private bool tried;

    private void Awake()
    {
        marker = (RectTransform)transform;
        layer = marker.parent as RectTransform;
        if (arrow == null) arrow = GetComponent<Graphic>();
    }

    // The map opens with the marker already in place, and keeps it in step every frame while it is open.
    private void OnEnable()
    {
        tried = true;
        calibrated = Calibrate();
        Place();
    }

    private void OnDisable() => tried = false;

    private void LateUpdate() => Place();

    // Where a world position falls on the map, in the parent's space, by the same fit as the arrow.
    // Quest markers may ask before this marker has been enabled for the current opening.
    internal bool TryProject(Vector3 world, out Vector2 local)
    {
        if (!calibrated && !tried)
        {
            tried = true;
            calibrated = Calibrate();
        }
        local = calibrated ? origin + east * world.x + north * world.z : default;
        return calibrated;
    }

    private void Place()
    {
        var player = PlayerController.instance;
        bool show = calibrated && player != null && player.gameObject.scene == gameObject.scene;
        if (arrow != null) arrow.enabled = show;
        if (!show) return;
        var body = player.transform;
        Vector3 at = body.position;
        Vector2 spot = origin + east * at.x + north * at.z;
        marker.localPosition = new Vector3(spot.x, spot.y, 0f);
        Vector3 facing = body.forward;
        Vector2 heading = east * facing.x + north * facing.z;
        if (heading.sqrMagnitude > 1e-8f)
            marker.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(heading.y, heading.x) * Mathf.Rad2Deg - 90f);
    }

    private bool Calibrate()
    {
        if (layer == null) layer = transform.parent as RectTransform;
        if (layer == null || landmarks == null) return false;
        var canvas = GetComponentInParent<Canvas>(true);
        if (canvas == null) return false;
        var icons = canvas.rootCanvas.GetComponentsInChildren<MapLocation>(true);
        var points = FindObjectsByType<LocationTrigger>(FindObjectsInactive.Include);
        var world = new List<Vector2>(landmarks.Length);
        var map = new List<Vector2>(landmarks.Length);
        foreach (string id in landmarks)
        {
            MapLocation icon = null;
            foreach (var candidate in icons)
                if (candidate.locationID == id) { icon = candidate; break; }
            LocationTrigger point = null;
            foreach (var candidate in points)
                if (candidate.locationID == id && candidate.gameObject.scene == gameObject.scene) { point = candidate; break; }
            if (icon == null || point == null)
            {
                Debug.LogWarning($"Map marker: landmark '{id}' needs a map icon and a discovery point with that ID.", this);
                return false;
            }
            Vector3 p = point.transform.position;
            world.Add(new Vector2(p.x, p.z));
            map.Add(layer.InverseTransformPoint(IconCenter(icon)));
        }
        return Fit(world, map);
    }

    // The middle of what the map draws for a location, which is not always where its pivot sits.
    private static Vector3 IconCenter(MapLocation icon)
    {
        var shown = icon.discoveredVisual != null ? icon.discoveredVisual.transform as RectTransform : null;
        var rect = shown != null ? shown : icon.transform as RectTransform;
        return rect != null ? rect.TransformPoint(rect.rect.center) : icon.transform.position;
    }

    // Least-squares affine fit from world (x, z) to map points. Three landmarks fit exactly.
    private bool Fit(List<Vector2> world, List<Vector2> map)
    {
        int n = world.Count;
        if (n < 3) return false;
        double wx = 0, wz = 0, mu = 0, mv = 0;
        for (int i = 0; i < n; i++) { wx += world[i].x; wz += world[i].y; mu += map[i].x; mv += map[i].y; }
        wx /= n; wz /= n; mu /= n; mv /= n;
        double sxx = 0, sxz = 0, szz = 0, sux = 0, suz = 0, svx = 0, svz = 0;
        for (int i = 0; i < n; i++)
        {
            double x = world[i].x - wx, z = world[i].y - wz, u = map[i].x - mu, v = map[i].y - mv;
            sxx += x * x; sxz += x * z; szz += z * z;
            sux += u * x; suz += u * z; svx += v * x; svz += v * z;
        }
        double det = sxx * szz - sxz * sxz;
        // Landmarks in a line cannot tell the two directions apart.
        if (det <= 1e-6 * (sxx + szz) * (sxx + szz)) return false;
        double a = (sux * szz - suz * sxz) / det, b = (suz * sxx - sux * sxz) / det;
        double c = (svx * szz - svz * sxz) / det, d = (svz * sxx - svx * sxz) / det;
        east = new Vector2((float)a, (float)c);
        north = new Vector2((float)b, (float)d);
        origin = new Vector2((float)(mu - a * wx - b * wz), (float)(mv - c * wx - d * wz));
        return true;
    }
}
