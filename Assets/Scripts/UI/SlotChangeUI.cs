using UnityEngine;
using UnityEngine.UI;

public class SlotChangeUI : MonoBehaviour
{
    

    [Header("Panels")]
    [SerializeField] private GameObject legPanel;
    [SerializeField] private GameObject backPanel;
    [SerializeField] private GameObject shoulderRightPanel;
    [SerializeField] private GameObject shoulderLeftPanel;


    [SerializeField] private GameObject legSlot;
    [SerializeField] private GameObject backSlot;
    [SerializeField] private GameObject shoulderRightSlot;
    [SerializeField] private GameObject shoulderLeftSlot;
    PlayerUpgrades upgrades;

    private void Awake()
    {
        upgrades = GetComponentInParent<PlayerUpgrades>();
        Button[] buttons = GetComponentsInChildren<Button>(true);
        foreach (Button button in buttons)
        {
            button.onClick.AddListener(()  => SlotButtonClicked(button));
        }

        Button[] legButtons = legPanel.GetComponentsInChildren<Button>(true);
        foreach (Button btn in legButtons)
        {
            btn.onClick.AddListener(() => LegPartsButtonClicked(btn));
        }

        Button[] backButtons = backPanel.GetComponentsInChildren<Button>(true);
        foreach (Button btn in backButtons)
        {
            btn.onClick.AddListener(() => BackPartsButtonClicked(btn));
        }
        
        Button[] shoulderRightButtons = shoulderRightPanel.GetComponentsInChildren<Button>(true);
        foreach (Button btn in shoulderRightButtons)
        {
            btn.onClick.AddListener(() => ShoulderRightPartsButtonClicked(btn));
       
        }
        
        Button[] shoulderLeftButtons = shoulderLeftPanel.GetComponentsInChildren<Button>(true);
        foreach (Button btn in shoulderLeftButtons)
        {
            btn.onClick.AddListener(() => ShoulderLeftPartsButtonClicked(btn));
        }
    }


    private void SlotButtonClicked(Button button)
    {
        switch (button.gameObject.name)
        {
            case "Leg Slot":

                UIManager.Instance.OpenWindow(legPanel);
                UIManager.Instance.CloseWindow(backPanel);
                UIManager.Instance.CloseWindow(shoulderRightPanel);
                UIManager.Instance.CloseWindow(shoulderLeftPanel);

                break;

            case "Back Slot":

                UIManager.Instance.OpenWindow(backPanel);
                UIManager.Instance.CloseWindow(legPanel);
                UIManager.Instance.CloseWindow(shoulderRightPanel);
                UIManager.Instance.CloseWindow(shoulderLeftPanel);
                break;

            case "Shoulder Right Slot":
                UIManager.Instance.OpenWindow(shoulderRightPanel);
                UIManager.Instance.CloseWindow(backPanel);
                UIManager.Instance.CloseWindow(legPanel);
                UIManager.Instance.CloseWindow(shoulderLeftPanel);
                break;

            case "Shoulder Left Slot":
                UIManager.Instance.OpenWindow(shoulderLeftPanel);
                UIManager.Instance.CloseWindow(backPanel);
                UIManager.Instance.CloseWindow(shoulderRightPanel);
                UIManager.Instance.CloseWindow(legPanel);
                break;

        }
    }

    private void LegPartsButtonClicked(Button button)
    {
        switch (button.gameObject.name)
        {
            case "Default":
                
                legSlot.GetComponent<Image>().sprite =  button.gameObject.GetComponent<Image>().sprite ;

                upgrades.LegEquip(0);
                break;

            case "Wheels":
                legSlot.GetComponent<Image>().sprite = button.gameObject.GetComponent<Image>().sprite;
                upgrades.LegEquip(1);

                break;

            case "Flash Step":
                legSlot.GetComponent<Image>().sprite = button.gameObject.GetComponent<Image>().sprite;
                upgrades.LegEquip(2);
                break;
            case "Grasshopper":
                legSlot.GetComponent<Image>().sprite = button.gameObject.GetComponent<Image>().sprite;
                upgrades.LegEquip(3);
                break;

        }
    }
    private void BackPartsButtonClicked(Button button)
    {
        switch (button.gameObject.name)
        {
            case "Default":

                backSlot.GetComponent<Image>().sprite = button.gameObject.GetComponent<Image>().sprite;

                upgrades.BackEquip(4);
                break;

            case "Broken Wings":

                backSlot.GetComponent<Image>().sprite = button.gameObject.GetComponent<Image>().sprite;

                upgrades.BackEquip(5);
                break;

            case "Electric Shock":
                backSlot.GetComponent<Image>().sprite = button.gameObject.GetComponent<Image>().sprite;

                upgrades.BackEquip(6);
                break;
            case "Sonar":
                backSlot.GetComponent<Image>().sprite = button.gameObject.GetComponent<Image>().sprite;

                upgrades.BackEquip(7);
                break;

        }

    }
    private void ShoulderRightPartsButtonClicked(Button button)
    {
        switch (button.gameObject.name)
        {
            case "Default":

                for (int i = 0; i < 5; i++)
                {
                    Transform child = shoulderLeftPanel.transform.GetChild(i);
                    if (child != null && child.gameObject.activeSelf == false)
                    {
                        child.gameObject.SetActive(true);
                    }
                    Transform child2 = shoulderRightPanel.transform.GetChild(i);
                    if (child2 != null && child2.gameObject.activeSelf == false)
                    {
                        child2.gameObject.SetActive(true);
                    }
                }


                shoulderRightSlot.GetComponent<Image>().sprite = button.gameObject.GetComponent<Image>().sprite;

                upgrades.ShoulderRightEquip(8);
                break;

            case "Grenade Launcher":
                Transform grenadeLauncherButton = shoulderLeftPanel.transform.Find("Grenade Launcher");
                grenadeLauncherButton.gameObject.SetActive(false);


                shoulderRightSlot.GetComponent<Image>().sprite = button.gameObject.GetComponent<Image>().sprite;
                
                upgrades.ShoulderRightEquip(9);
                break;

            case "Missile Launcher":

                Transform missileLauncherButton = shoulderLeftPanel.transform.Find("Missile Launcher");
                 missileLauncherButton.gameObject.SetActive(false);
                shoulderRightSlot.GetComponent<Image>().sprite = button.gameObject.GetComponent<Image>().sprite;

                upgrades.ShoulderRightEquip(10);
                break;

            case "Energy Shield":

                Transform energyShieldButton = shoulderLeftPanel.transform.Find("Energy Shield");
                energyShieldButton.gameObject.SetActive(false);


                shoulderRightSlot.GetComponent<Image>().sprite = button.gameObject.GetComponent<Image>().sprite;

                upgrades.ShoulderRightEquip(11);
                break;

            case "Physical Shield":
                Transform physicalShieldButton = shoulderLeftPanel.transform.Find("Physical Shield");
                physicalShieldButton.gameObject.SetActive(false);
                shoulderRightSlot.GetComponent<Image>().sprite = button.gameObject.GetComponent<Image>().sprite;

                upgrades.ShoulderRightEquip(12);
                break;

            

        }
    }

    private void ShoulderLeftPartsButtonClicked(Button button)
    {
        switch (button.gameObject.name)
        {
            case "Default":
                for (int i = 0; i < 5; i++)
                {
                    Transform child = shoulderLeftPanel.transform.GetChild(i);
                    if (child != null && child.gameObject.activeSelf == false)
                    {
                        child.gameObject.SetActive(true);
                    }
                    Transform child2 = shoulderRightPanel.transform.GetChild(i);
                    if (child2 != null && child2.gameObject.activeSelf == false)
                    {
                        child2.gameObject.SetActive(true);
                    }
                }
                shoulderLeftSlot.GetComponent<Image>().sprite = button.gameObject.GetComponent<Image>().sprite;

                upgrades.ShoulderLeftEquip(8);
                break;

            case "Grenade Launcher":
                Transform grenadeLauncherButton = shoulderRightPanel.transform.Find("Grenade Launcher");
                grenadeLauncherButton.gameObject.SetActive(false);
                shoulderLeftSlot.GetComponent<Image>().sprite = button.gameObject.GetComponent<Image>().sprite;

                upgrades.ShoulderLeftEquip(9);
                break;

            case "Missile Launcher":
                Transform missileLauncherButton = shoulderRightPanel.transform.Find("Missile Launcher");
                missileLauncherButton.gameObject.SetActive(false);
                shoulderLeftSlot.GetComponent<Image>().sprite = button.gameObject.GetComponent<Image>().sprite;

                upgrades.ShoulderLeftEquip(10);
                break;

            case "Energy Shield":
                Transform energyShieldButton = shoulderRightPanel.transform.Find("Energy Shield");
                energyShieldButton.gameObject.SetActive(false);
                shoulderLeftSlot.GetComponent<Image>().sprite = button.gameObject.GetComponent<Image>().sprite;

                upgrades.ShoulderLeftEquip(11);
                break;

            case "Physical Shield":
                Transform physicalShieldButton = shoulderRightPanel.transform.Find("Physical Shield");
                physicalShieldButton.gameObject.SetActive(false);
                shoulderLeftSlot.GetComponent<Image>().sprite = button.gameObject.GetComponent<Image>().sprite;

                upgrades.ShoulderLeftEquip(12);
                break;

            

        }
    }
}
