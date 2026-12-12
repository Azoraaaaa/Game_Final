using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Boss血条UI控制器（简化版）- 实时显示Boss血量
/// </summary>
public class BossHealthBarSimple : MonoBehaviour
{
    [Header("UI组件")]
    [SerializeField] private Slider healthSlider;
    [SerializeField] private TextMeshProUGUI healthText;
    [SerializeField] private TextMeshProUGUI phaseText;
    [SerializeField] private Image fillImage;
    
    [Header("Boss引用")]
    [SerializeField] private BossController bossController;
    
    [Header("颜色设置")]
    [SerializeField] private Color fullHealthColor = Color.green;
    [SerializeField] private Color lowHealthColor = Color.red;
    [SerializeField] private Color phase1Color = Color.green;
    [SerializeField] private Color phase2Color = Color.yellow;
    [SerializeField] private Color phase3Color = Color.red;
    
    private void OnEnable()
    {
        SetBossController(bossController != null ? bossController : FindFirstObjectByType<BossController>());
    }

    private void OnDisable()
    {
        if (bossController != null) bossController.HealthChanged -= UpdateHealthBar;
    }

    public void SetBossController(BossController boss)
    {
        if (bossController != null) bossController.HealthChanged -= UpdateHealthBar;
        bossController = boss;
        if (!isActiveAndEnabled || bossController == null) return;
        bossController.HealthChanged += UpdateHealthBar;
        if (healthSlider != null)
        {
            healthSlider.minValue = 0f;
            healthSlider.maxValue = 1f;
        }
        UpdateHealthBar();
    }
    
    private void UpdateHealthBar()
    {
        if (bossController == null) return;
        
        // 计算血量百分比
        float healthPercentage = bossController.CurrentHP / bossController.MaxHP;
        
        // 更新血条
        if (healthSlider != null)
        {
            healthSlider.value = healthPercentage;
        }
        
        // 更新血量文本
        if (healthText != null)
        {
            healthText.text = $"HP: {bossController.CurrentHP:F0}/{bossController.MaxHP:F0}";
        }
        
        // 更新血条颜色
        UpdateHealthBarColor(healthPercentage);
        
        UpdatePhaseText(bossController.CurrentPhase);
        if (bossController.IsDead) gameObject.SetActive(false);
    }
    
    private void UpdateHealthBarColor(float healthPercentage)
    {
        if (fillImage == null) return;
        
        // 根据血量百分比插值颜色
        Color targetColor = Color.Lerp(lowHealthColor, fullHealthColor, healthPercentage);
        fillImage.color = targetColor;
    }
    
    private void UpdatePhaseText(int phase)
    {
        if (phaseText == null) return;
        
        switch (phase)
        {
            case 1:
                phaseText.text = "Phase1";
                phaseText.color = phase1Color;
                break;
            case 2:
                phaseText.text = "Phase2";
                phaseText.color = phase2Color;
                break;
            case 3:
                phaseText.text = "Phase3";
                phaseText.color = phase3Color;
                break;
        }
    }
}
