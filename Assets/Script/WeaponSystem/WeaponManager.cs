using System.Collections.Generic;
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
