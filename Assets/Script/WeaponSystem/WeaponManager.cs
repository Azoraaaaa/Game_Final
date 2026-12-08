using System.Collections.Generic;
using TMPro;
using UnityEngine;

public class WeaponManager : MonoBehaviour
{
    public static WeaponManager instance;

    [Header("UI - unselected")]
    public List<GameObject> unselectedUI = new List<GameObject>();

    [Header("UI - selected")]
    public List<GameObject> selectedUI = new List<GameObject>();

    private void Awake()
    {
        instance = this;
        LabelSlots();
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
            // The default font material has no OUTLINE_ON keyword, so the outline only draws with this preset of the same atlas.
            var outline = Resources.Load<Material>("Fonts & Materials/LiberationSans SDF - Outline");
            if (outline != null && text.font != null && outline.mainTexture == text.font.atlasTexture)
                text.fontSharedMaterial = outline;
            text.text = (i + 1).ToString();
            text.fontSize = 56f;
            text.fontStyle = FontStyles.Bold;
            text.alignment = TextAlignmentOptions.Center;
            text.raycastTarget = false;
            text.outlineWidth = 0.35f;
            text.outlineColor = Color.black;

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

    void Start()
    {
        /*
        for (int i = 0; i < unselectedUI.Count; i++)
        {
            unselectedUI[i].SetActive(false);
        }
        
        for (int i = 0; i < selectedUI.Count; i++)
        {
            selectedUI[i].SetActive(false);
        }
        */
    }

    public void changeWeaponUI(int weaponIndex)
    {
        for (int i = 0; i < selectedUI.Count; i++)
        {
            bool isActive = (i == weaponIndex);

            if (weaponIndex == -1)
            {
                if (selectedUI[i] != null)
                    selectedUI[i].SetActive(isActive);

                if (unselectedUI[i] != null)
                    unselectedUI[i].SetActive(!isActive);
            }

            if (selectedUI[i] != null)
                selectedUI[i].SetActive(isActive);  // 橙色框：仅当前激活的显示

            if (unselectedUI[i] != null)
                unselectedUI[i].SetActive(!isActive); // 灰色框：其余激活过的显示
        }
    }
}
