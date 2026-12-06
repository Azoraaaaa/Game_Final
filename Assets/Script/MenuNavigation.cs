using UnityEngine;

public class MenuNavigation : MonoBehaviour
{
    [SerializeField] private GameObject pauseCanvas;

    private void Start()
    {
        if (pauseCanvas != null && InputManager.Instance != null)
            InputManager.Instance.PauseCanvas = pauseCanvas;
    }

    public void StartNewGame()
    {
        GameManager.Instance.StartNewGame();
    }

    public void ReturnToHome()
    {
        GameManager.Instance.ReturnToHome();
    }

    public void CloseMenu()
    {
        InputManager.Instance.SetGameMode();
    }

    public void QuitGame()
    {
        GameManager.Instance.QuitGame();
    }
}
