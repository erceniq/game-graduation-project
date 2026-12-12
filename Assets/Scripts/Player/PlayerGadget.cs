using UnityEngine;

public class PlayerGadget : MonoBehaviour
{
    private PlayerUpgrades playerUpgrades;
    private PlayerInputHandler inputHandler;
    private PlayerEnergy playerEnergy;





    public float gadgetFireRate = 2f;
    public float gadgetTimer;

    [Header("Grenade Launcher")]
    public Transform grenadeLauncherTip;
    public GameObject grenadePrefab;
    
    public PlayerAbilityUnlocks grenadeLauncher;


    bool gadgetUsed;

    private void Start()
    {
        inputHandler= GetComponent<PlayerInputHandler>();
        playerUpgrades = GetComponent<PlayerUpgrades>();
        playerEnergy = GetComponent<PlayerEnergy>();
    }

    private void Update()
    {
        if (inputHandler.gadgetRightUsed)
        {
            inputHandler.ConsumeGadgetRight();
            if (gadgetTimer <= Time.time)
            {
                gadgetUsed = true;
            }
            
        }
        GadgetUse();
    }


    private void GadgetUse()
    {
        
            
            if (gadgetUsed)
            {//deðiþecek
                playerEnergy.EnergyUsage(grenadeLauncher.energyCost); //sonrasýnda tek tek olmayan versiyonu yaz


                LaunchGrenade();
                gadgetUsed = false;
            }
            

        
    }

    
    public bool CanUseGrenadeLauncher()
    {
        return grenadeLauncher != null && grenadeLauncher.isUnlocked && 
            (playerUpgrades.shoulderRightUpgrade.abilityId == 9|| 
            playerUpgrades.shoulderLeftUpgrade.abilityId == 9);
    }



    public void LaunchGrenade()
    {
        if (gadgetTimer > Time.time) return; 
        GameObject grenade = Instantiate(grenadePrefab, grenadeLauncherTip.position, Quaternion.identity);
        Grenade grenadeScript = grenade.GetComponent<Grenade>();
        grenadeScript.Shoot(grenadeLauncherTip.forward);
        gadgetTimer = Time.time +gadgetFireRate ;
    }
}
