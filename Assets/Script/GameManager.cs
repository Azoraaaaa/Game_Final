using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using System.Collections.Generic;

public enum TrainingSkill { Fist = 0, Sword = 1 }

public class GameManager : MonoBehaviour
{
    [Header("UI引用")]
    [SerializeField] private GameObject gameOverPanel;
    [SerializeField] private GameObject victoryPanel;
    [SerializeField] private Text bossHealthText;
    [SerializeField] private Slider bossHealthBar;

    [Header("游戏设置")]
    [SerializeField] private BossController bossController;
    [SerializeField] private PlayerHealthSystem playerHealth;

    private const string HomePath = "Assets/Scenes/Home.unity";
    private const string FirstLevelPath = "Assets/Scenes/Level1.unity";
    private AsyncOperation sceneLoad;
    private Scene parkedGameplayScene;
    private bool CanRequestLoad => this == Instance && sceneLoad == null;
    // A load or unload this manager started is still under way.
    internal bool IsLoadingScene => sceneLoad != null;
    // Return to Home keeps this level dormant until PLAY unloads it.
    internal bool IsParked(Scene scene) => parkedGameplayScene.IsValid() && scene == parkedGameplayScene;

    // 单例模式
    public static GameManager Instance { get; private set; }

    // 公共属性
    public GameObject player;
    public bool isNearTeleporter = false;
    public HashSet<string> discoveredLocations = new HashSet<string>();

    // 私有变量
    private bool isGameOver = false;
    private bool isVictory = false;
    private bool learnedFist;
    private bool learnedSword;

    void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            // Direct entry to a later level uses its original melee loadout for debugging.
            string entryScene = gameObject.scene.path;
            learnedFist = learnedSword = entryScene == "Assets/Scenes/Level2.unity" ||
                                         entryScene == "Assets/Scenes/Level3.unity";
            SceneManager.sceneLoaded += BindGameplayScene;
            DontDestroyOnLoad(gameObject);
        }
        else
        {
            Destroy(gameObject);
        }
    }

    private void OnDestroy()
    {
        if (Instance != this) return;
        SceneManager.sceneLoaded -= BindGameplayScene;
        Instance = null;
    }

    private void BindGameplayScene(Scene scene, LoadSceneMode mode)
    {
        var current = PlayerController.instance;
        player = current != null && current.gameObject.scene == scene ? current.gameObject : null;
        playerHealth = player != null ? PlayerHealthSystem.instance : null;
        if (player != null) isNearTeleporter = false;

        var localUI = UIManager.instance;
        if (localUI != null && localUI.gameObject.scene == scene)
            localUI.BindRunUI();

        if (player != null)
        {
            ApplyTraining(current, TrainingSkill.Fist);
            ApplyTraining(current, TrainingSkill.Sword);
            if (WeaponManager.instance != null)
                WeaponManager.instance.changeWeaponUI(current.currentWeapon);
        }
    }

    public bool HasLearned(TrainingSkill skill)
    {
        return skill == TrainingSkill.Fist ? learnedFist : skill == TrainingSkill.Sword && learnedSword;
    }

    public bool CanGrantTraining(TrainingSkill skill)
    {
        var current = PlayerController.instance;
        return current != null && current.gameObject == player && current.gameObject.scene == SceneManager.GetActiveScene() &&
               current.HasTrainingWeapon(skill) && WeaponManager.instance != null &&
               WeaponManager.instance.GetTrainingIcon(skill) != null;
    }

    // Called on the main thread after the delivery has validated inventory and reward targets.
    public void GrantTraining(TrainingSkill skill)
    {
        if (skill == TrainingSkill.Fist) learnedFist = true;
        else if (skill == TrainingSkill.Sword) learnedSword = true;
        else return;
        ApplyTraining(PlayerController.instance, skill);
    }

    private void ApplyTraining(PlayerController current, TrainingSkill skill)
    {
        bool learned = HasLearned(skill);
        current.SetTrainingWeaponUnlocked(skill, learned);
        var hud = WeaponManager.instance;
        var icon = hud != null ? hud.GetTrainingIcon(skill) : null;
        if (icon != null) icon.SetActive(learned);
    }

    void Start()
    {
        InitializeGame();
        if (SceneManager.GetActiveScene().path == HomePath)
            SetHomeMenuInput();
    }

    void Update()
    {
        if (parkedGameplayScene.IsValid())
            return;

        UpdateBossHealthUI();
        CheckGameState();
    }

    private void InitializeGame()
    {
        isGameOver = false;
        isVictory = false;

        if (gameOverPanel != null) gameOverPanel.SetActive(false);
        if (victoryPanel != null) victoryPanel.SetActive(false);

        if (bossController == null)
            bossController = FindFirstObjectByType<BossController>();

        UpdateBossHealthUI();
    }

    private void UpdateBossHealthUI()
    {
        if (bossController != null && bossHealthBar != null)
        {
            float currentHP = bossController.CurrentHP;
            float maxHP = bossController.MaxHP;

            bossHealthBar.value = currentHP / maxHP;

            if (bossHealthText != null)
                bossHealthText.text = $"Boss HP: {currentHP:F0}/{maxHP:F0}";
        }
    }

    private void CheckGameState()
    {
        if (playerHealth != null && playerHealth.IsDead && !isGameOver)
        {
            GameOver();
        }

        if (bossController != null && !isVictory && bossController.IsDead)
        {
            Victory();
        }
    }

    public void GameOver()
    {
        if (isGameOver) return;

        isGameOver = true;

        if (gameOverPanel != null)
            gameOverPanel.SetActive(true);

        Time.timeScale = 0f;
        // AudioManager.Instance.PlaySound("game_over");
    }

    public void Victory()
    {
        if (isVictory) return;

        isVictory = true;

        if (victoryPanel != null)
            victoryPanel.SetActive(true);

        Time.timeScale = 0f;

        // AudioManager.Instance.PlaySound("victory");

        // 延迟3秒加载下一关
        Invoke("LoadNextScene", 3f);
    }

    public void LoadNextScene()
    {
        if (!CanRequestLoad)
            return;

        int currentBuildIndex = SceneManager.GetActiveScene().buildIndex;
        if (currentBuildIndex < 0 || currentBuildIndex >= SceneManager.sceneCountInBuildSettings - 1)
            return;

        LoadGameplayScene(currentBuildIndex + 1);
    }

    public void ReturnToHome()
    {
        Scene gameplay = SceneManager.GetActiveScene();
        int homeIndex = SceneUtility.GetBuildIndexByScenePath(HomePath);
        if (!CanRequestLoad || homeIndex < 0 || gameplay.path == HomePath || parkedGameplayScene.IsValid())
            return;

        sceneLoad = SceneManager.LoadSceneAsync(homeIndex, LoadSceneMode.Additive);
        if (sceneLoad == null)
            return;

        CancelInvoke(nameof(LoadNextScene));
        parkedGameplayScene = gameplay;
        // Home keeps this run dormant until PLAY. Its scene then unloads all run owners together.
        DontDestroy.MoveRunObjectsToScene(gameplay);
        ParkPersistentOwner(PlayerHealthSystem.instance, gameplay);
        ParkPersistentOwner(InputManager.Instance, gameplay);
        ParkPersistentOwner(TimelineManager.Instance, gameplay);
        ParkPersistentOwner(NotificationCanvas.instance, gameplay);
        foreach (GameObject root in gameplay.GetRootGameObjects())
            root.SetActive(false);

        SetHomeMenuInput();
        sceneLoad.completed += _ =>
        {
            SceneManager.SetActiveScene(SceneManager.GetSceneByPath(HomePath));
            SetHomeMenuInput();
            sceneLoad = null;
        };
    }

    private void ParkPersistentOwner(Component owner, Scene gameplay)
    {
        if (owner != null && owner.transform.parent == null && owner.gameObject.scene == gameObject.scene)
            SceneManager.MoveGameObjectToScene(owner.gameObject, gameplay);
    }

    private static void SetHomeMenuInput()
    {
        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    public void StartNewGame()
    {
        int firstLevel = SceneUtility.GetBuildIndexByScenePath(FirstLevelPath);
        if (!CanRequestLoad || SceneManager.GetActiveScene().path != HomePath || firstLevel < 0)
            return;

        if (parkedGameplayScene.IsValid())
        {
            sceneLoad = SceneManager.UnloadSceneAsync(parkedGameplayScene);
            if (sceneLoad != null)
                sceneLoad.completed += _ => LoadFreshLevel(firstLevel);
            return;
        }

        LoadFreshLevel(firstLevel);
    }

    private void LoadFreshLevel(int firstLevel)
    {
        parkedGameplayScene = default;
        CancelInvoke(nameof(LoadNextScene));
        isGameOver = false;
        isVictory = false;
        isNearTeleporter = false;
        learnedFist = learnedSword = false;
        discoveredLocations.Clear();
        PlayerPrefs.DeleteKey("Level1_cp");
        PlayerPrefs.DeleteKey("Level2_cp");
        PlayerPrefs.DeleteKey("Level3_cp");
        PlayerPrefs.DeleteKey("coinNum");
        PlayerPrefs.Save();
        LoadGameplayScene(firstLevel);
    }

    private void LoadGameplayScene(int buildIndex)
    {
        Time.timeScale = 1f;
        sceneLoad = SceneManager.LoadSceneAsync(buildIndex, LoadSceneMode.Single);
        if (sceneLoad != null)
            sceneLoad.completed += _ => sceneLoad = null;
    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    internal void LoadDebugScene(int buildIndex)
    {
        if (CanRequestLoad && !parkedGameplayScene.IsValid() &&
            buildIndex >= 0 && buildIndex < SceneManager.sceneCountInBuildSettings)
            LoadGameplayScene(buildIndex);
    }

    // Dev key F8 in Level2. Only the two learned flags, the two melee weapons' unlock state and their HUD
    // slots change; the bag, quests and coins are left alone, so pressing it again gives the same result.
    internal bool ReadyLevel2MeleeForTest()
    {
        var current = PlayerController.instance;
        if (!CanRequestLoad || parkedGameplayScene.IsValid() || current == null ||
            current.gameObject.scene.path != "Assets/Scenes/Level2.unity" ||
            !CanGrantTraining(TrainingSkill.Fist) || !CanGrantTraining(TrainingSkill.Sword)) return false;
        GrantTraining(TrainingSkill.Fist);
        GrantTraining(TrainingSkill.Sword);
        WeaponManager.instance.changeWeaponUI(current.currentWeapon);
        if (UIManager.instance != null) UIManager.instance.ShowNotification("[Dev] Fist and sword ready", 2f);
        return true;
    }
#endif

    public void RestartGame()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }

    public void QuitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    public void ResumeGame()
    {
        Time.timeScale = 1f;
        if (gameOverPanel != null) gameOverPanel.SetActive(false);
        if (victoryPanel != null) victoryPanel.SetActive(false);
    }

    public bool IsGameOver()
    {
        return isGameOver;
    }

    public bool IsVictory()
    {
        return isVictory;
    }
}
