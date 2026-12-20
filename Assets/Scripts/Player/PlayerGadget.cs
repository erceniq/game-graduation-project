using UnityEngine;

public class PlayerGadget : MonoBehaviour
{
    CharacterController characterController;
    
    private PlayerUpgrades playerUpgrades;
    private PlayerInputHandler inputHandler;
    private PlayerEnergy playerEnergy;

    PlayerAbilityUnlocks leftShoulder;
    PlayerAbilityUnlocks rightShoulder;





    float gadgetTimer;
    float gadgetTimer2;

    [Header("Grenade Launcher")]
    public Transform grenadeLauncherTip;
    public GameObject grenadePrefab;
    
    PlayerAbilityUnlocks grenadeLauncher;

    [Header("Missile Launcher")]
    PlayerAbilityUnlocks missileLauncher;
    public Transform missileLauncherTip;
    public GameObject missilePrefab;
    public float missileRadius=5f;
    Transform missileTarget;



    [Header("Electric Shock")]
    PlayerAbilityUnlocks electricShock;
    public GameObject shockPrefab;


    bool gadgetRightUsed;
    bool gadgetLeftUsed;
    bool gadgetBackUsed;
    private void Start()
    {
        characterController = GetComponent<CharacterController>();
        inputHandler= GetComponent<PlayerInputHandler>();
        playerUpgrades = GetComponent<PlayerUpgrades>();
        playerEnergy = GetComponent<PlayerEnergy>();

        missileLauncher = playerUpgrades.abilityList[10];
        grenadeLauncher = playerUpgrades.abilityList[9];
    }

    private void Update()
    {
        if (inputHandler.gadgetRightUsed)
        {
            if (rightShoulder != missileLauncher) { inputHandler.ConsumeGadgetRight(); }
            if (gadgetTimer <= Time.time)
            {
                gadgetRightUsed = true;
            }
            
        }

        if (inputHandler.gadgetLeftUsed)
        {
            if (leftShoulder != missileLauncher) { inputHandler.ConsumeGadgetLeft(); }
            if (gadgetTimer2 <= Time.time)
            {
                gadgetLeftUsed = true;
            }
        }
        GadgetUse();
    }


    private void GadgetUse()
    {
        if (gadgetRightUsed)
        {
            UseGadgetRight();
            gadgetRightUsed = false;
        }
        if (gadgetLeftUsed) 
        {
            UseGadgetLeft();
            gadgetLeftUsed = false;
        }
    }

    
    public void UseGadgetRight()
    {

        switch (playerUpgrades.shoulderRightUpgrade.abilityId) 
        {
            case 8:
                return;
            case 9:
                if (!CanUseGrenadeLauncher()) break;
                playerEnergy.EnergyUsage(playerUpgrades.shoulderRightUpgrade.energyCost);
                LaunchGrenade();
                break;
            case 10:
                if (!CanUseMissileLauncher()) break;
                playerEnergy.EnergyUsage(playerUpgrades.shoulderRightUpgrade.energyCost);
                LaunchMissile();
                break;
        }
            


    }

    public void UseGadgetLeft()
    {

        switch (playerUpgrades.shoulderLeftUpgrade.abilityId)
        {
            case 8:
                return;
            case 9:
                if (!CanUseGrenadeLauncher()) break;
                playerEnergy.EnergyUsage(playerUpgrades.shoulderLeftUpgrade.energyCost);
                LaunchGrenade();
                break;
            case 10:
                if (!CanUseMissileLauncher()) break;

                LaunchMissile();
                break;
        }



    }


    public bool CanUseGrenadeLauncher()
    {

        if(playerUpgrades.shoulderRightUpgrade.abilityId == 9) { rightShoulder = grenadeLauncher; }
        else if (playerUpgrades.shoulderLeftUpgrade.abilityId == 9) { leftShoulder = grenadeLauncher; }

        return grenadeLauncher != null && grenadeLauncher.isUnlocked && 
            (playerUpgrades.shoulderRightUpgrade.abilityId == 9|| 
            playerUpgrades.shoulderLeftUpgrade.abilityId == 9);
 
    }



    public void LaunchGrenade()
    {
        if (rightShoulder == grenadeLauncher)
        {
            if (gadgetTimer > Time.time) return;
        }
        else
        {
            if (gadgetTimer2 > Time.time) return;
        }
        GameObject grenade = Instantiate(grenadePrefab, grenadeLauncherTip.position, Quaternion.identity);
        Grenade grenadeScript = grenade.GetComponent<Grenade>();
        grenadeScript.Shoot(grenadeLauncherTip.forward);
        if (rightShoulder == grenadeLauncher)
        {
            gadgetTimer = Time.time + grenadeLauncher.abilityCoolDown;
        }
        else
        {
            gadgetTimer2 = Time.time + grenadeLauncher.abilityCoolDown;
        }
    }

    public bool CanUseMissileLauncher()
    {
        if (playerUpgrades.shoulderRightUpgrade.abilityId == 10) { rightShoulder = missileLauncher; }
        else if (playerUpgrades.shoulderLeftUpgrade.abilityId == 10) { leftShoulder = missileLauncher; }

        return missileLauncher != null && missileLauncher.isUnlocked &&
            (playerUpgrades.shoulderRightUpgrade.abilityId == 10 ||
            playerUpgrades.shoulderLeftUpgrade.abilityId == 10);
    }

    public void LaunchMissile()
    {

        if (rightShoulder == missileLauncher)
        {
            if (gadgetTimer > Time.time) return;
        }
        else
        {
            if (gadgetTimer2 > Time.time) return;
        }

        Vector3 castPos = transform.TransformPoint(characterController.center);

        Collider[] hits = Physics.OverlapSphere(transform.position, missileRadius);
        float currentClosestTarget = missileRadius;
        Collider chosenTarget = null;
        foreach (Collider hit in hits)
        {
            
            if (!hit.TryGetComponent(out EnemyHealth enemyHealth)) continue;

            float closestTarget = Vector3.Distance(castPos, hit.ClosestPoint(transform.position));
            if (closestTarget < currentClosestTarget)
            {
                chosenTarget = hit;
                currentClosestTarget = closestTarget;
            }
            
        }
        if (chosenTarget!=null)
        {
            missileTarget = chosenTarget.transform;
        }
        else
        {
            return;
        }

        playerEnergy.EnergyUsage(playerUpgrades.shoulderLeftUpgrade.energyCost);
        GameObject missile = Instantiate(missilePrefab, missileLauncherTip.position, missileLauncherTip.rotation);
        Missile missileScript = missile.GetComponent<Missile>();
        if (missileScript != null)
        {
            missileScript.target = missileTarget;
        }
        if (rightShoulder == missileLauncher)
        {
            gadgetTimer = Time.time + missileLauncher.abilityCoolDown;
        }
        else
        {
            gadgetTimer2 = Time.time + missileLauncher.abilityCoolDown;
        }
    }
}
