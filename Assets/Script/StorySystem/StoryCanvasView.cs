using UnityEngine;

public class StoryCanvasView : MonoBehaviour
{
    [SerializeField] private GameObject[] papers = new GameObject[5];
    [SerializeField] private GameObject[] pageButtons = new GameObject[5];

    internal GameObject Paper(int page) => papers[page - 1];
    internal GameObject PageButton(int page) => pageButtons[page - 1];

    private void ShowPage(int page)
    {
        var story = StoryManager.instance;
        if (story != null && story.StoryScreen == gameObject)
            story.ShowPage(page);
    }

    public void OpenPaper1() => ShowPage(1);
    public void OpenPaper2() => ShowPage(2);
    public void OpenPaper3() => ShowPage(3);
    public void OpenPaper4() => ShowPage(4);
    public void OpenPaper5() => ShowPage(5);
    public void ClosePaper1() => ShowPage(0);
    public void ClosePaper2() => ShowPage(0);
    public void ClosePaper3() => ShowPage(0);
    public void ClosePaper4() => ShowPage(0);
    public void ClosePaper5() => ShowPage(0);
}
