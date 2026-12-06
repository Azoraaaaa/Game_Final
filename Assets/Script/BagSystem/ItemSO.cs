using UnityEngine;

[CreateAssetMenu]
public class ItemSO : ScriptableObject
{
    public string itemName;
    public StatToChange statToChange;
    public int amountToChangeStat;
    public AttributeToChange attributeToChange;
    public float amountToChangeAttribute;

    public bool HasUseEffect => statToChange == StatToChange.BombThrow ||
                                (statToChange != StatToChange.none && amountToChangeStat > 0);

    public string UseDescription()
    {
        switch (statToChange)
        {
            case StatToChange.Health: return $"Restores up to {amountToChangeStat} HP.";
            case StatToChange.maxHealth1:
            case StatToChange.maxHealth2: return $"Raises maximum HP to {amountToChangeStat}.";
            case StatToChange.maxEnergy1:
            case StatToChange.maxEnergy2: return $"Adds {amountToChangeStat} maximum energy.";
            case StatToChange.SwordDamage: return $"Adds {amountToChangeStat} sword damage.";
            case StatToChange.BombThrow: return "Adds one bomb throw.";
            default: return "";
        }
    }

    public bool UseItem()
    {
        return TryUse(out _);
    }

    public bool TryUse(out string message)
    {
        message = "This item has no inventory use.";
        if (!HasUseEffect) return false;

        if (statToChange == StatToChange.SwordDamage)
        {
            if (SwordDamage.instance == null)
            {
                message = "The sword is unavailable.";
                return false;
            }
            SwordDamage.instance.damage += amountToChangeStat;
            message = $"Sword damage +{amountToChangeStat}.";
            return true;
        }
        if (statToChange == StatToChange.BombThrow)
        {
            if (BombTrigger.instance == null)
            {
                message = "Bomb throwing is unavailable.";
                return false;
            }
            BombTrigger.instance.val++;
            message = "Gained one bomb throw.";
            return true;
        }

        var health = PlayerHealthSystem.instance;
        if (health == null)
        {
            message = "Player health is unavailable.";
            return false;
        }
        switch (statToChange)
        {
            case StatToChange.Health:
                float recovered = health.AddHealth(amountToChangeStat);
                message = recovered > 0 ? $"Recovered {recovered:0.##} HP." : "Health is already full.";
                return recovered > 0;
            case StatToChange.maxHealth1:
            case StatToChange.maxHealth2:
                if (health.MaxHealth >= amountToChangeStat)
                {
                    message = $"Maximum HP is already {health.MaxHealth:0.##}.";
                    return false;
                }
                health.SetMaxHealth(amountToChangeStat);
                message = $"Maximum HP is now {health.MaxHealth:0.##}.";
                return true;
            case StatToChange.maxEnergy1:
            case StatToChange.maxEnergy2:
                health.SetMaxSkillPoints(health.MaxSkillPoints + amountToChangeStat);
                message = $"Maximum energy is now {health.MaxSkillPoints:0.##}.";
                return true;
            default: return false;
        }
    }

    // Keep the serialized enum values used by existing item assets.
    public enum StatToChange
    {
        none, Health, maxHealth1, maxEnergy1, maxHealth2, maxEnergy2, SwordDamage, BombThrow
    }

    public enum AttributeToChange
    {
        none, BombThrow
    }
}
