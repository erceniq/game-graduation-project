using TMPro;
using UnityEditor;
using UnityEngine;
public enum EnergyLevel
{
    Normal,
    Low,
    Zero,
}
public class PlayerEnergy : MonoBehaviour
{
    [Header("Energy")]
    public float maxEnergy;
    public float defaultEnergy=100f;
    public float firstThresholdEnergy;
    public float SecondTresholdEnergy;
    public float currentEnergy;
    public float autoEnergyGain;
    public float normalEnergyGain = 5f;

    public EnergyLevel currentEnergyLevel = EnergyLevel.Normal;



    

    [Header("UI Reference")]
    public TextMeshProUGUI energyText;
    public GameObject ENBar;




    PlayerMovement playerMovement;
    PlayerUpgrades playerUpgrades;
    PlayerCores playerCores;

    private void Start()
    {
        playerCores= GetComponent<PlayerCores>();
        playerUpgrades = GetComponent<PlayerUpgrades>();
        playerMovement = GetComponent<PlayerMovement>();
        autoEnergyGain= normalEnergyGain+playerCores.maxEnergyGain;
        ENBar.gameObject.GetComponent<SkinnedMeshRenderer>().materials[1].SetFloat("_Fill", 1.0f);
        maxEnergy = defaultEnergy + playerCores.maxEnergy;
        currentEnergy= maxEnergy;
    }



    private void Update()
    {
        EnergyManagement();
    }



    private void EnergyManagement()
    {
        EnergyChange();
        EnergyLevelTransition();
        switch (currentEnergyLevel)
        {
            case EnergyLevel.Normal:
                playerMovement.speedMultiplier = 1.0f;
                playerMovement.jumpMultiplier = 1.0f;
                autoEnergyGain = normalEnergyGain+playerCores.maxEnergyGain;
                break;
            case EnergyLevel.Low:
                playerMovement.speedMultiplier = 0.5f;
                playerMovement.jumpMultiplier = 0.7f;
                autoEnergyGain = autoEnergyGain / 2;
                break;
            case EnergyLevel.Zero:
                playerMovement.speedMultiplier = 0f;
                playerMovement.jumpMultiplier = 0f;
                autoEnergyGain = 0f;
                currentEnergy = 0;
                autoEnergyGain = 0;
                break;
        }
    }
    private void EnergyLevelTransition()
    {
        if (currentEnergy <= SecondTresholdEnergy)
        {
            if (currentEnergyLevel != EnergyLevel.Zero)
            {
                currentEnergyLevel = EnergyLevel.Zero;
            }
        }
        else if (currentEnergy <= firstThresholdEnergy)
        {
            if (currentEnergyLevel != EnergyLevel.Low)
            {
                currentEnergyLevel = EnergyLevel.Low;
            }
        }
        else
        {
            if (currentEnergyLevel != EnergyLevel.Normal)
            {
                currentEnergyLevel = EnergyLevel.Normal;
            }
        }
    }

    private void EnergyChange()
    {
        //autogain
        currentEnergy = currentEnergy + autoEnergyGain * Time.deltaTime;
        if (currentEnergy > maxEnergy) currentEnergy = maxEnergy;

        //sprint
        if (playerMovement.isSprinting)
        {
            if (currentEnergy <= 0) return;
            currentEnergy = currentEnergy - playerUpgrades.abilityList[1].energyCost*Time.deltaTime;
        }

        

        UpdateEnergyUI();
    }

    public void UpdateEnergyUI()
    {
        if (energyText != null)
        {
            energyText.text = $"Energy: {currentEnergy:F1} / {maxEnergy}";
            // Deðerin 0 ile 1 arasýnda olduðunu varsayarsak (örneðin 0.5f)
            if (ENBar != null)
            {
                float fillAmount = Mathf.InverseLerp(0, maxEnergy, currentEnergy);
                if (ENBar.GetComponent<SkinnedMeshRenderer>().materials[1] != null)
                {
                    ENBar.GetComponent<SkinnedMeshRenderer>().materials[1].SetFloat("_Fill", fillAmount);
                }
            }
        }
    }

    public void EnergyUsage(float energycost)
    {
        Debug.Log("real");
        currentEnergy  -= energycost;
        UpdateEnergyUI();
    }

    
}
