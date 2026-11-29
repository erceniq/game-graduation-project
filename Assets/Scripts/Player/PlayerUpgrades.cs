using UnityEngine;

public class PlayerUpgrades : MonoBehaviour
{
    public PlayerAbilityUnlocks[] abilityList;
    public PlayerAbilityUnlocks legUpgrade;
    public PlayerAbilityUnlocks backUpgrade;
    public PlayerAbilityUnlocks shoulderLeftUpgrade;
    public PlayerAbilityUnlocks shoulderRightUpgrade;

    [SerializeField] private Transform playerModel;
    private void Awake()
    {
        if(legUpgrade==null) legUpgrade = abilityList[0];
        if (backUpgrade == null) backUpgrade = abilityList[4];
        if (shoulderLeftUpgrade == null) shoulderLeftUpgrade = abilityList[8];
        if (shoulderRightUpgrade == null) shoulderRightUpgrade = abilityList[8];
    }



    public void LegEquip(int index)
    {
        Transform previousPart = playerModel.Find(legUpgrade.abilityName.Trim());
        previousPart.gameObject.SetActive(false);



        legUpgrade = abilityList[index];
        Transform newPart = playerModel.Find(legUpgrade.abilityName.Trim());
        newPart.gameObject.SetActive(true);
    }

    
}
