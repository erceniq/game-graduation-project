using UnityEngine;

public class PlayerUpgrades : MonoBehaviour
{
    private PlayerAnimationSwitch animationSwitch;

    public PlayerAbilityUnlocks[] abilityList;
    public PlayerAbilityUnlocks legUpgrade;
    public PlayerAbilityUnlocks backUpgrade;
    public PlayerAbilityUnlocks shoulderLeftUpgrade;
    public PlayerAbilityUnlocks shoulderRightUpgrade;

    [SerializeField] private Transform playerModel;

    private void Awake()
    {
        animationSwitch = GetComponent<PlayerAnimationSwitch>();
        if (abilityList == null || abilityList.Length == 0) return;

        if (legUpgrade == null && abilityList.Length > 0) legUpgrade = abilityList[0];
        if (backUpgrade == null && abilityList.Length > 4) backUpgrade = abilityList[4];
        if (shoulderLeftUpgrade == null && abilityList.Length > 8) shoulderLeftUpgrade = abilityList[8];
        if (shoulderRightUpgrade == null && abilityList.Length > 8) shoulderRightUpgrade = abilityList[8];
    }

    public void LegEquip(int index)
    {
        if (abilityList == null || index < 0 || index >= abilityList.Length || abilityList[index] == null) return;

        if (playerModel != null && legUpgrade != null)
        {
            Transform previousPart = playerModel.Find(legUpgrade.abilityName.Trim());
            if (previousPart != null) previousPart.gameObject.SetActive(false);
        }

        if (animationSwitch != null) animationSwitch.EquipAnimations(abilityList[index]);
        legUpgrade = abilityList[index];

        if (playerModel != null)
        {
            Transform newPart = playerModel.Find(legUpgrade.abilityName.Trim());
            if (newPart != null) newPart.gameObject.SetActive(true);
        }
    }

    public void BackEquip(int index)
    {
        if (abilityList == null || index < 0 || index >= abilityList.Length || abilityList[index] == null) return;

        if (playerModel != null && backUpgrade != null)
        {
            Transform previousPart = playerModel.Find(backUpgrade.abilityName.Trim());
            if (previousPart != null) previousPart.gameObject.SetActive(false);
        }

        if (animationSwitch != null) animationSwitch.EquipAnimations(abilityList[index]);
        backUpgrade = abilityList[index];

        if (playerModel != null)
        {
            Transform newPart = playerModel.Find(backUpgrade.abilityName.Trim());
            if (newPart != null) newPart.gameObject.SetActive(true);
        }
    }
}
