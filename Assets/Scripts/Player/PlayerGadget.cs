using UnityEngine;

public class PlayerGadget : MonoBehaviour
{
    private PlayerUpgrades playerUpgrades;
    private PlayerInputHandler InputHandler;

    [Header("Grenade Launcher")]
    public Transform grenadeLauncherTip;
    public GameObject grenadePrefab;
    public float grenadeLauncherFireRate=2f;
    public float grenadeLauncherTimer;
    public PlayerAbilityUnlocks grenadeLauncher;

    


    private void Start()
    {
        InputHandler= GetComponent<PlayerInputHandler>();
        playerUpgrades = GetComponent<PlayerUpgrades>();
    }

    private void Update()
    {
        GadgetUse();
    }


    private void GadgetUse()
    {
        if (InputHandler.gadgetRightUsed)
        {
            //deðiþecek
            
            

                LaunchGrenade();
            
            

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
        if (grenadeLauncherTimer > Time.time) return; 
        GameObject grenade = Instantiate(grenadePrefab, grenadeLauncherTip.position, Quaternion.identity);
        Grenade grenadeScript = grenade.GetComponent<Grenade>();
        grenadeScript.Shoot(grenadeLauncherTip.forward);
        grenadeLauncherTimer = Time.time +grenadeLauncherFireRate ;
    }
}
