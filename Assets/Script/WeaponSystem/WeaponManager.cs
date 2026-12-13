using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class WeaponManager : MonoBehaviour
{
    public static WeaponManager instance;

    [Header("UI - unselected")]
    public List<GameObject> unselectedUI = new List<GameObject>();

    [Header("UI - selected")]
    public List<GameObject> selectedUI = new List<GameObject>();

    private CombatReticle reticle;
    private const string BowControls = "<color=#FFDA91>RMB</color>  Aim      <color=#FFDA91>LMB</color>  Hold & release";
    private const string ChargingControls = "Release <color=#FFDA91>LMB</color> to fire or <color=#FFDA91>RMB</color> to cancel";
    private GameObject bowPanel;
    private TextMeshProUGUI bowHint;

    private void Awake()
    {
        instance = this;
        LabelSlots();
        var cross = new GameObject("Aim", typeof(RectTransform), typeof(CombatReticle));
        cross.layer = gameObject.layer;
        reticle = cross.GetComponent<CombatReticle>();
        reticle.rectTransform.SetParent(transform, false);
        reticle.rectTransform.sizeDelta = new Vector2(220, 220);
        reticle.raycastTarget = false;

        // Keep the controls legible over bright water and altar effects.
        bowPanel = new GameObject("Bow controls", typeof(RectTransform), typeof(Image));
        bowPanel.layer = gameObject.layer;
        var background = bowPanel.GetComponent<Image>();
        background.color = new Color32(16, 15, 24, 190);
        background.raycastTarget = false;
        var rect = background.rectTransform;
        rect.SetParent(transform, false);
        rect.anchorMin = rect.anchorMax = Vector2.right;
        rect.anchoredPosition = new Vector2(-545f, 435f);
        rect.sizeDelta = new Vector2(930f, 78f);
        var hint = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
        hint.layer = gameObject.layer;
        bowHint = hint.GetComponent<TextMeshProUGUI>();
        bowHint.rectTransform.SetParent(rect, false);
        bowHint.rectTransform.anchorMin = Vector2.zero;
        bowHint.rectTransform.anchorMax = Vector2.one;
        bowHint.rectTransform.sizeDelta = Vector2.zero;
        bowHint.font = TMP_Settings.defaultFontAsset;
        bowHint.fontSize = 46f;
        bowHint.fontStyle = FontStyles.Bold;
        bowHint.alignment = TextAlignmentOptions.Center;
        bowHint.raycastTarget = false;
        bowHint.text = BowControls;
        SetOutline(bowHint);
        bowPanel.SetActive(false);
    }

    // Shows the top-row key (1-5) above each slot. The label is a child of the slot, so it shows and hides with it.
    private void LabelSlots()
    {
        for (int i = 0; i < unselectedUI.Count; i++)
        {
            var slot = unselectedUI[i] != null ? unselectedUI[i].transform.parent as RectTransform : null;
            if (slot == null || slot.Find("KeyLabel") != null) continue;

            // Built at the root, where it is active, so TMP initialises before it moves under a slot that may be hidden.
            var label = new GameObject("KeyLabel", typeof(RectTransform)).GetComponent<RectTransform>();
            var text = label.gameObject.AddComponent<TextMeshProUGUI>();
            text.font = TMP_Settings.defaultFontAsset;
            SetOutline(text);
            text.text = (i + 1).ToString();
            text.fontSize = 56f;
            text.fontStyle = FontStyles.Bold;
            text.alignment = TextAlignmentOptions.Center;
            text.raycastTarget = false;

            label.gameObject.layer = slot.gameObject.layer;
            label.SetParent(slot, false);
            label.anchorMin = label.anchorMax = new Vector2(0.5f, 1f);
            label.pivot = new Vector2(0.5f, 0f);
            label.anchoredPosition = new Vector2(0f, 8f);
            label.sizeDelta = new Vector2(120f, 72f);
        }
    }

    internal GameObject GetTrainingIcon(TrainingSkill skill)
    {
        if (skill == TrainingSkill.Fist && TryGetComponent<FistTrigger>(out var fist)) return fist.FistUI;
        if (skill == TrainingSkill.Sword && TryGetComponent<SwordTrigger>(out var sword)) return sword.SwordUI;
        return null;
    }

    private static void SetOutline(TextMeshProUGUI text)
    {
        var outline = Resources.Load<Material>("Fonts & Materials/LiberationSans SDF - Outline");
        if (outline != null && text.font != null && outline.mainTexture == text.font.atlasTexture)
            text.fontSharedMaterial = outline;
        text.outlineWidth = .35f;
        text.outlineColor = Color.black;
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    internal void SetAim(bool visible, float charge, bool onTarget, bool blocked, bool canCancel = false,
        Vector2? viewport = null)
    {
        if (reticle)
        {
            if (visible)
            {
                Vector2 anchor = viewport ?? new Vector2(.5f, .5f);
                anchor.x = Mathf.Clamp(anchor.x, .05f, .95f);
                anchor.y = Mathf.Clamp(anchor.y, .08f, .92f);
                var rect = reticle.rectTransform;
                if (rect.anchorMin != anchor) rect.anchorMin = rect.anchorMax = anchor;
            }
            reticle.SetAim(visible, charge, onTarget, blocked);
        }
        if (bowHint) bowHint.text = canCancel ? ChargingControls : BowControls;
    }

    internal void ConfirmHit()
    {
        if (reticle && !PlayerController.ActionsLocked) reticle.ConfirmHit();
    }

    public void changeWeaponUI(int weaponIndex)
    {
        var player = PlayerController.instance;
        for (int i = 0; i < unselectedUI.Count; i++)
        {
            bool available = player && i < player.allWeapons.Count && player.allWeapons[i] &&
                player.allWeapons[i].isUnlocked;
            bool selected = available && i == weaponIndex;
            if (unselectedUI[i])
            {
                unselectedUI[i].transform.parent.gameObject.SetActive(available);
                unselectedUI[i].SetActive(!selected);
            }
            if (i < selectedUI.Count && selectedUI[i]) selectedUI[i].SetActive(selected);
        }
        if (bowPanel) bowPanel.SetActive(weaponIndex == 2);
        if (reticle) reticle.ResetFeedback();
    }
}
