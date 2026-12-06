using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class MenuAudioManager : MonoBehaviour
{
    public AudioSource audioSource;
    public AudioClip buttonClip;

    public static MenuAudioManager instance;
    private void Awake()
    {
        if (instance == null || !instance.isActiveAndEnabled)
        {
            instance = this;
        }
        else
            Destroy(gameObject);
    }

    // Start is called before the first frame update
    void Start()
    {

    }
    public void PlayButton()
    {
        audioSource.PlayOneShot(buttonClip);
    }

}
