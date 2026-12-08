using UnityEngine;
using System.Collections;

public class Openning : MonoBehaviour
{
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        // The prologue card is Level1's opening: it holds the player and the HUD until it goes.
        if (TimelineManager.Instance != null) TimelineManager.Instance.BeginPrologue(this);
        StartCoroutine(DelayedDestroy());
    }

    private void OnDestroy()
    {
        var timelines = TimelineManager.Instance;
        if (timelines != null) timelines.EndPrologue(this);
    }

    // Update is called once per frame
    void Update()
    {
        
    }
    IEnumerator DelayedDestroy()
    {
        yield return new WaitForSeconds(8f);
        Destroy(gameObject);
    }
}
