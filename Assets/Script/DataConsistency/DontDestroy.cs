using UnityEngine;
using UnityEngine.SceneManagement;

public class DontDestroy : MonoBehaviour
{
    public const int InventorySlot = 0;
    public const int StoryManagerSlot = 1;
    public const int StoryCanvasSlot = 2;
    private static readonly GameObject[] persistentObjects = new GameObject[8];
    public int objectIndex;

    public static GameObject GetRunObject(int index) => persistentObjects[index];

    public static GameObject GetOrCreateRunObject(GameObject prefab)
    {
        var owner = GetRunObject(prefab.GetComponent<DontDestroy>().objectIndex);
        return owner != null ? owner : Instantiate(prefab);
    }

    // The registered inventory, story, weapon HUD and UI roots belong to one run.
    public static void MoveRunObjectsToScene(Scene scene)
    {
        foreach (GameObject root in persistentObjects)
        {
            if (root != null && root.transform.parent == null && root.scene != scene)
                SceneManager.MoveGameObjectToScene(root, scene);
        }
    }

    private void Awake()
    {
        if (persistentObjects[objectIndex] == null)
        {
            persistentObjects[objectIndex] = gameObject;
            DontDestroyOnLoad(gameObject);
        }
        else if (persistentObjects[objectIndex] != gameObject)
        {
            Destroy(gameObject);
        }
    }

    private void OnDestroy()
    {
        if (persistentObjects[objectIndex] == gameObject)
            persistentObjects[objectIndex] = null;
    }
}
