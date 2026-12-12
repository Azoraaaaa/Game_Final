using UnityEngine;

public class MiniMapController : MonoBehaviour
{
    public static MiniMapController Instance { get; private set; }

    public Transform player;
    [Tooltip("Minimum world height of the camera over low areas.")]
    public float height = 70f;
    private const float MinimumClearance = 20f;

    [Tooltip("The orthographic size of the MiniMap camera. This defines the zoom level.")]
    public float miniMapSize = 25f;
    
    private Camera miniMapCamera;

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
        }
        else
        {
            Instance = this;
        }
        miniMapCamera = GetComponent<Camera>();
    }

    void Start()
    {
        if(miniMapCamera != null)
        {
            miniMapCamera.orthographicSize = miniMapSize;
        }
    }

    private void LateUpdate()
    {
        if (player == null)
        {
            return;
        }

        Vector3 newPosition = player.position;
        // Level2's camp sits above the sea cave. Stay below the roof when sailing,
        // then lift the camera with the player as the trail climbs past world Y=70.
        newPosition.y = Mathf.Max(height, newPosition.y + MinimumClearance);
        transform.position = newPosition;

        transform.rotation = Quaternion.Euler(90f, player.eulerAngles.y, 0f);
    }
}
