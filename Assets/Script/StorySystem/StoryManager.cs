using UnityEngine;

public class StoryManager : MonoBehaviour
{
    public static StoryManager instance
    {
        get
        {
            GameObject root = DontDestroy.GetRunObject(DontDestroy.StoryManagerSlot);
            return root != null ? root.GetComponent<StoryManager>() : null;
        }
    }

    [Header("Paper")]
    public GameObject Paper1;
    public GameObject Paper2;
    public GameObject Paper3;
    public GameObject Paper4;
    public GameObject Paper5;

    [Header("UIButton")]
    public GameObject Button1;
    public GameObject Button2;
    public GameObject Button3;
    public GameObject Button4;
    public GameObject Button5;

    [Header("Collected pages")]
    [SerializeField] private bool isCollected1;
    [SerializeField] private bool isCollected2;
    [SerializeField] private bool isCollected3;
    [SerializeField] private bool isCollected4;
    [SerializeField] private bool isCollected5;

    [Header("Ending")]
    public GameObject goodEnding;
    public GameObject badEnding;

    private StoryCanvasView boundView;
    public GameObject StoryScreen => boundView != null ? boundView.gameObject : null;

    public void BindView(StoryCanvasView view)
    {
        if (this != instance || view == null || view.gameObject != DontDestroy.GetRunObject(DontDestroy.StoryCanvasSlot))
            return;

        if (boundView != view)
        {
            boundView = view;
            // Populate the existing Inspector references for a directly launched level too.
            Paper1 = view.Paper(1);
            Paper2 = view.Paper(2);
            Paper3 = view.Paper(3);
            Paper4 = view.Paper(4);
            Paper5 = view.Paper(5);
            Button1 = view.PageButton(1);
            Button2 = view.PageButton(2);
            Button3 = view.PageButton(3);
            Button4 = view.PageButton(4);
            Button5 = view.PageButton(5);
        }
        ClosePapers();
        CheckCollect();
    }

    public bool IsCollected(int page)
    {
        return page switch
        {
            1 => isCollected1,
            2 => isCollected2,
            3 => isCollected3,
            4 => isCollected4,
            5 => isCollected5,
            _ => false
        };
    }

    internal Sprite PageIcon(int page)
    {
        var button = boundView != null ? boundView.PageButton(page) : null;
        var image = button != null ? button.GetComponent<UnityEngine.UI.Image>() : null;
        return image != null ? image.sprite : null;
    }

    public bool CollectPage(int page)
    {
        if (this != instance || !isActiveAndEnabled || IsCollected(page))
            return false;

        switch (page)
        {
            case 1: isCollected1 = true; break;
            case 2: isCollected2 = true; break;
            case 3: isCollected3 = true; break;
            case 4: isCollected4 = true; break;
            case 5: isCollected5 = true; break;
            default: return false;
        }
        CheckCollect();
        return true;
    }

    public void ToggleStoryScreen()
    {
        if (this != instance || !isActiveAndEnabled || StoryScreen == null)
            return;

        bool opening = !StoryScreen.activeSelf;
        ClosePapers();
        CheckCollect();
        StoryScreen.SetActive(opening);
        UIController.instance?.PanelChanged(StoryScreen, opening);
    }

    public void CheckCollect()
    {
        if (boundView == null)
            return;

        Button1.SetActive(isCollected1);
        Button2.SetActive(isCollected2);
        Button3.SetActive(isCollected3);
        Button4.SetActive(isCollected4);
        Button5.SetActive(isCollected5);
    }

    internal void ShowPage(int page)
    {
        if (boundView == null || !isActiveAndEnabled || (page != 0 && !IsCollected(page)))
            return;

        Paper1.SetActive(page == 1);
        Paper2.SetActive(page == 2);
        Paper3.SetActive(page == 3);
        Paper4.SetActive(page == 4);
        Paper5.SetActive(page == 5);
    }

    public void ClosePapers() => ShowPage(0);

    // Level1 has existing serialized callbacks targeting these methods directly.
    public void OpenPaper1() => ShowPage(1);
    public void OpenPaper2() => ShowPage(2);
    public void OpenPaper3() => ShowPage(3);
    public void OpenPaper4() => ShowPage(4);
    public void OpenPaper5() => ShowPage(5);
    public void ClosePaper1() => ClosePapers();
    public void ClosePaper2() => ClosePapers();
    public void ClosePaper3() => ClosePapers();
    public void ClosePaper4() => ClosePapers();
    public void ClosePaper5() => ClosePapers();

    public void CheckEnd()
    {
        if(isCollected1 && isCollected2 && isCollected3 && isCollected4 && isCollected5)
        { 
            goodEnding.SetActive(true);
            Time.timeScale = 0f;
        }
        else
        {
            badEnding.SetActive(true);
            Time.timeScale = 0f;
        }
    }
}
