using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

public class SaveStation : MonoBehaviour, IInteractable
{
    public PlayerEnergy playerEnergy;
    [SerializeField] PlayerMovement playerMovement;
    [SerializeField] PlayerInputHandler inputHandler;
    [SerializeField] GameObject UIPanel;
    public bool onsaveui = false;
    public void Interact()
    {
        EnergyFill();
        Save();
    }

    private void Save()
    {
        Vector3 checkPoint = transform.position;
        SaveData data = new SaveData
        {
            sceneName = SceneManager.GetActiveScene().name,
            checkpointPosition = checkPoint,
            energy = playerEnergy.maxEnergy,

            
        };

        SaveSystem.Save(data);
        UIManager.Instance.OpenWindow(UIPanel);
        onsaveui = true;
    }

    private void EnergyFill()
    {
        playerEnergy.currentEnergy = playerEnergy.maxEnergy;
    }

    
}
