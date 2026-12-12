using System;
using UnityEngine;
using UnityEngine.SceneManagement;

public class CheckPoint : MonoBehaviour
{
    public String cpName;

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        if(PlayerPrefs.HasKey(SceneManager.GetActiveScene().name + "_cp"))
        {
            if(PlayerPrefs.GetString(SceneManager.GetActiveScene().name + "_cp") == cpName)
            {
                var player = PlayerController.instance;
                if (player == null || player.gameObject.scene != gameObject.scene) return;
                player.Relocate(transform.position, transform.rotation);
                Debug.Log("Player starting at " + cpName);
            }
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag("Player")) return;
        string key = gameObject.scene.name + "_cp";
        if (PlayerPrefs.GetString(key) == cpName) return;
        PlayerPrefs.SetString(key, cpName);
        if (Level3QuestGuide.ForScene(gameObject.scene) != null && UIManager.instance != null)
            UIManager.instance.ShowNotification("Checkpoint reached", 1.6f);
        Debug.Log("Player hit " + cpName);
    }
}
