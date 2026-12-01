using System;
using TMPro;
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
    public float maxEnergy = 100f;
    public float firstThresholdEnergy = 30f;
    public float SecondTresholdEnergy = 5f;
    public float currentEnergy = 100f;
    public float autoEnergyGain;
    public float normalEnergyGain = 5f;

    [Tooltip("Ates etme veya kosma (sprint) sonrasi enerji yenilenmesinin baslamasi icin bekleme suresi (sn)")]
    public float energyRegenDelay = 1.2f;

    public EnergyLevel currentEnergyLevel = EnergyLevel.Normal;

    public PlayerAbilityUnlocks sprint;

    [Header("UI Reference")]
    public TextMeshProUGUI energyText;
    public GameObject ENBar;

    [Header("Reference")]
    public PlayerMovement playerMovement;

    public event Action<float, float> OnEnergyChanged;

    private float regenDelayTimer = 0f;
    private float lastBroadcastEnergy = -1f;

    public bool HasEnoughEnergy(float cost)
    {
        return currentEnergy >= Mathf.Max(0f, cost);
    }

    private void Awake()
    {
        if (playerMovement == null) playerMovement = GetComponent<PlayerMovement>();
        maxEnergy = Mathf.Max(1f, maxEnergy);
        currentEnergy = Mathf.Clamp(currentEnergy, 0f, maxEnergy);
    }

    private void Start()
    {
        autoEnergyGain = normalEnergyGain;
        UpdateEnergyBarMaterial(maxEnergy > 0f ? (currentEnergy / maxEnergy) : 1f);
        UpdateEnergyUI();
        BroadcastEnergyIfChanged(true);
    }

    private void Update()
    {
        if (Time.timeScale <= 0f) return;
        EnergyManagement();
    }

    private void EnergyManagement()
    {
        EnergyChange();
        EnergyLevelTransition();

        if (playerMovement == null) return;

        switch (currentEnergyLevel)
        {
            case EnergyLevel.Normal:
                playerMovement.speedMultiplier = 1.0f;
                playerMovement.jumpMultiplier = 1.0f;
                autoEnergyGain = normalEnergyGain;
                break;

            case EnergyLevel.Low:
                playerMovement.speedMultiplier = 0.75f;
                playerMovement.jumpMultiplier = 0.85f;
                autoEnergyGain = normalEnergyGain * 0.75f;
                break;

            case EnergyLevel.Zero:
                // Softlock giderildi: 0 enerjide karakter kalici olarak donmaz ve regen bekleme suresi bitince toparlanir
                playerMovement.speedMultiplier = 0.65f;
                playerMovement.jumpMultiplier = 0.80f;
                autoEnergyGain = normalEnergyGain * 0.5f;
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
        bool isSprintingNow = playerMovement != null && playerMovement.isSprinting && sprint != null;

        if (isSprintingNow)
        {
            if (currentEnergy > 0f)
            {
                currentEnergy = Mathf.Clamp(currentEnergy - sprint.energyCost * Time.deltaTime, 0f, maxEnergy);
                regenDelayTimer = energyRegenDelay;
            }
        }
        else
        {
            if (regenDelayTimer > 0f)
            {
                regenDelayTimer -= Time.deltaTime;
            }
            else if (currentEnergy < maxEnergy && autoEnergyGain > 0f)
            {
                currentEnergy = Mathf.Clamp(currentEnergy + autoEnergyGain * Time.deltaTime, 0f, maxEnergy);
            }
        }

        UpdateEnergyUI();
        BroadcastEnergyIfChanged(false);
    }

    public void UpdateEnergyUI()
    {
        if (energyText != null)
        {
            energyText.text = $"Energy: {currentEnergy:F1} / {maxEnergy}";
        }

        float fillAmount = maxEnergy > 0f ? Mathf.Clamp01(currentEnergy / maxEnergy) : 0f;
        UpdateEnergyBarMaterial(fillAmount);
    }

    private void UpdateEnergyBarMaterial(float fillAmount)
    {
        if (ENBar == null) return;
        SkinnedMeshRenderer smr = ENBar.GetComponent<SkinnedMeshRenderer>();
        if (smr != null && smr.materials != null && smr.materials.Length > 1 && smr.materials[1] != null)
        {
            smr.materials[1].SetFloat("_Fill", Mathf.Clamp01(fillAmount));
        }
    }

    public void GunEnergyUsage(float energycost)
    {
        float cost = Mathf.Max(0f, energycost);
        currentEnergy = Mathf.Clamp(currentEnergy - cost, 0f, maxEnergy);
        regenDelayTimer = energyRegenDelay;
        EnergyLevelTransition();
        UpdateEnergyUI();
        BroadcastEnergyIfChanged(true);
    }

    public void RestoreEnergy(float amount)
    {
        if (amount <= 0f) return;
        currentEnergy = Mathf.Clamp(currentEnergy + amount, 0f, maxEnergy);
        EnergyLevelTransition();
        UpdateEnergyUI();
        BroadcastEnergyIfChanged(true);
    }

    private void BroadcastEnergyIfChanged(bool force)
    {
        if (force || Mathf.Abs(currentEnergy - lastBroadcastEnergy) > 0.01f)
        {
            lastBroadcastEnergy = currentEnergy;
            OnEnergyChanged?.Invoke(currentEnergy, maxEnergy);
        }
    }
}
