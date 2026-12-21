using UnityEngine;

public class PlayerUpgrades : MonoBehaviour
{
    PlayerAnimationSwitch animationSwitch;

    public PlayerAbilityUnlocks[] abilityList;
    public PlayerAbilityUnlocks legUpgrade;
    public PlayerAbilityUnlocks backUpgrade;
    public PlayerAbilityUnlocks shoulderLeftUpgrade;
    public PlayerAbilityUnlocks shoulderRightUpgrade;

    [SerializeField] private Transform playerModel;
    private void Awake()
    {
        animationSwitch = GetComponent<PlayerAnimationSwitch>();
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
        
        if(legUpgrade== abilityList[2]||legUpgrade == abilityList[3])
        {
            Transform newPart = playerModel.Find(abilityList[0].abilityName.Trim());
            newPart.gameObject.SetActive(true);
        }
        else
        {
            Transform newPart = playerModel.Find(legUpgrade.abilityName.Trim());
            newPart.gameObject.SetActive(true);
        }
            
        animationSwitch.EquipAnimations(abilityList[index]);
    }
    public void BackEquip(int index)
    {
        Transform previousPart = playerModel.Find(backUpgrade.abilityName.Trim());
        previousPart.gameObject.SetActive(false);


       // animationSwitch.EquipAnimations(abilityList[index]);
        backUpgrade = abilityList[index];
        Transform newPart = playerModel.Find(backUpgrade.abilityName.Trim());
        newPart.gameObject.SetActive(true);
    }

    public void ShoulderRightEquip(int index)
    {
        Transform previousPart = playerModel.Find(shoulderRightUpgrade.abilityName.Trim()+" Right");
        previousPart.gameObject.SetActive(false);
        shoulderRightUpgrade = abilityList[index];
        Transform newPart = playerModel.Find(shoulderRightUpgrade.abilityName.Trim()+" Right");
        newPart.gameObject.SetActive(true);
    }
    public void ShoulderLeftEquip(int index)
    {
        Transform previousPart = playerModel.Find(shoulderLeftUpgrade.abilityName.Trim()+" Left");
        previousPart.gameObject.SetActive(false);

        shoulderLeftUpgrade = abilityList[index];
        Transform newPart = playerModel.Find(shoulderLeftUpgrade.abilityName.Trim()+" Left");
        newPart.gameObject.SetActive(true);
    }

}
