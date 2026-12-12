using UnityEngine;

// Items and journal pages share the same reach and visual cue, including dropped items.
public abstract class WorldPickup : MonoBehaviour, IWorldInteraction
{
    private const float Reach = 2.4f;
    private Collider pickupCollider;
    private SpriteRenderer glint;
    private static Sprite glintSprite;
    protected abstract bool Available { get; }
    protected abstract string PickupName { get; }
    protected abstract void Collect();

    protected virtual void OnEnable()
    {
        pickupCollider = GetComponent<Collider>();
        WorldInteraction.Register(this);
    }

    protected virtual void OnDisable()
    {
        WorldInteraction.Unregister(this);
        if (glint != null) glint.enabled = false;
    }

    public bool TryGetInteraction(PlayerController player, out Vector3 point, out string prompt)
    {
        point = transform.position;
        prompt = null;
        if (!Available || player == null || player.gameObject.scene != gameObject.scene ||
            pickupCollider == null || !pickupCollider.enabled) return false;
        Vector3 origin = player.transform.position + Vector3.up * 0.8f;
        var bounds = pickupCollider.bounds;
        if (bounds.SqrDistance(origin) > Reach * Reach) return false;
        // Keep the item's actual direction for aiming, even when the player is inside its trigger.
        point = bounds.center;
        // Small pickups can rest on uneven ground. Aim just above them, but never reach through a wall.
        var aim = point + Vector3.up * Mathf.Min(bounds.extents.y, 0.2f);
        if (Physics.Linecast(origin, aim, out var hit, player.surfaceLayer, QueryTriggerInteraction.Ignore) &&
            !hit.transform.IsChildOf(transform)) return false;
        prompt = "E  Pick up " + PickupName;
        return true;
    }

    public void Interact(PlayerController player)
    {
        if (isActiveAndEnabled && TryGetInteraction(player, out _, out _)) Collect();
    }

    protected virtual void LateUpdate()
    {
        var player = PlayerController.instance;
        bool visible = false;
        if (player != null && player.cam != null && pickupCollider != null && pickupCollider.enabled &&
            gameObject.scene == player.gameObject.scene && Available)
        {
            var bounds = pickupCollider.bounds;
            var point = new Vector3(bounds.center.x, bounds.max.y + 0.32f, bounds.center.z);
            float distance = (point - player.transform.position).sqrMagnitude;
            float phase = Mathf.Repeat(Time.time + (GetEntityId().GetHashCode() & 15) * 0.11f, 2.35f);
            visible = distance <= 28f * 28f && phase < 0.85f;
            if (visible)
            {
                if (glint == null)
                {
                    glint = new GameObject("Pickup glint").AddComponent<SpriteRenderer>();
                    glint.transform.SetParent(transform, false);
                    glint.sprite = GetGlintSprite();
                }
                var t = glint.transform;
                t.SetPositionAndRotation(point, player.cam.transform.rotation);
                t.localScale = Vector3.one;
                var scale = t.lossyScale;
                float size = Mathf.Lerp(0.38f, 0.68f, Mathf.Sin(phase / 0.85f * Mathf.PI));
                t.localScale = new Vector3(size / Mathf.Max(Mathf.Abs(scale.x), 0.001f),
                    size / Mathf.Max(Mathf.Abs(scale.y), 0.001f), 1f);
                glint.color = new Color(1f, 1f, 1f, Mathf.Clamp01(Mathf.Sin(phase / 0.85f * Mathf.PI) * 2f));
            }
        }
        if (glint != null) glint.enabled = visible;
    }

    // A dark rim keeps the warm four-point star legible against sunlit grass.
    private static Sprite GetGlintSprite()
    {
        if (glintSprite != null) return glintSprite;
        const int side = 48;
        var texture = new Texture2D(side, side, TextureFormat.RGBA32, false);
        texture.wrapMode = TextureWrapMode.Clamp;
        var pixels = new Color32[side * side];
        for (int y = 0; y < side; y++)
        for (int x = 0; x < side; x++)
        {
            float dx = Mathf.Abs((x + 0.5f) / side * 2f - 1f);
            float dy = Mathf.Abs((y + 0.5f) / side * 2f - 1f);
            float edge = Mathf.Sqrt(dx) + Mathf.Sqrt(dy);
            if (edge < 1.08f)
                pixels[y * side + x] = edge > 0.92f ? new Color32(103, 66, 25, 215)
                    : edge > 0.72f ? new Color32(255, 204, 85, 255) : new Color32(255, 255, 229, 255);
        }
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        glintSprite = Sprite.Create(texture, new Rect(0, 0, side, side), Vector2.one * 0.5f,
            side, 0, SpriteMeshType.FullRect);
        return glintSprite;
    }
}
