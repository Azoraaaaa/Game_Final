using UnityEngine;

public class InputManager : MonoBehaviour
{
    public static InputManager Instance { get; private set; }

    public bool IsUIMode => PauseCanvas != null && PauseCanvas.activeSelf;
    public GameObject PauseCanvas { private get; set; }
    
    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }
        else
        {
            Destroy(gameObject);
            return;
        }

        // 默认设置为游戏模式
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    public void SetUIMode()
    {
        if (PauseCanvas == null || IsUIMode) return;
        PauseCanvas.SetActive(true);
        UIController.instance?.PanelChanged(PauseCanvas, true);
    }

    public void SetGameMode()
    {
        if (IsUIMode)
        {
            PauseCanvas.SetActive(false);
            UIController.instance?.PanelChanged(PauseCanvas, false);
        }
    }
}
