using UnityEngine;

[CreateAssetMenu(fileName = "NewAbility", menuName = "AbilityData")]
public class PlayerAbilityUnlocks : ScriptableObject
{
    public string abilityName;
    public string description;
    public float energyCost ;
    public Sprite abilityIcon;
    public int abilityId;




    [Header("Status")]
    public bool isEquipped = false;
    public bool isUnlocked = false;
}
