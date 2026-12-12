using UnityEngine;

public class CharacterNavigating : MonoBehaviour
{
    [Header("Character Info")]
    public float movingSpeed;
    public float turningSpeed = 300f;
    public float stopSpeed = 1f;

    [Header("Destination Var")]
    public Vector3 destination;
    public bool destinationReached; 


    // Update is called once per frame
    void Update()
    {
        Walk();
    }

    public void Walk()
    {
        if(transform.position != destination)
        {
            Vector3 destinationDirection = destination - transform.position;

            destinationDirection.y = 0f; //preventing character to float in the air
            float destinationDistance = destinationDirection.magnitude;

            if(destinationDistance >= stopSpeed)
            {
                //turning

                destinationReached = false;
                Quaternion targetRotation = Quaternion.LookRotation(destinationDirection);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRotation, turningSpeed * Time.deltaTime);

                // Leave room for the player's capsule, also while the villager turns at a waypoint.
                float step = movingSpeed * Time.deltaTime;
                var player = PlayerController.instance;
                if (player != null && player.gameObject.scene == gameObject.scene)
                {
                    var offset = player.transform.position - transform.position;
                    if (Mathf.Abs(offset.y) < 1.6f)
                    {
                        offset.y = 0f;
                        if (offset.sqrMagnitude < (0.8f + step) * (0.8f + step)
                            && Vector3.Dot(offset, transform.forward) > 0f) return;
                    }
                }
                transform.Translate(Vector3.forward * step);

                RaycastHit hit;
                if (Physics.Raycast(transform.position + Vector3.up, Vector3.down, out hit, 5f,
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                {
                    transform.position = new Vector3(transform.position.x, hit.point.y, transform.position.z);
                }
            }
            else
            {
                destinationReached = true;
            }

        }
    }

    public void LocateDestination(Vector3 destination)
    {
        this.destination = destination;
        destinationReached = false;
    }
}
