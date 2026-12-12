using UnityEngine;
using UnityEngine.UI;

public class SlotChangeUI : MonoBehaviour
{
    

    [Header("Panels")]
    [SerializeField] private GameObject legPanel;
    [SerializeField] private GameObject backPanel;




    [SerializeField] private GameObject legSlot;
    [SerializeField] private GameObject backSlot;
    [SerializeField] private GameObject ShoulderSlot;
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
    }


    private void SlotButtonClicked(Button button)
    {
        switch (button.gameObject.name)
        {
            case "Leg Slot":

                UIManager.Instance.OpenWindow(legPanel);
                break;

            case "Back Slot":

                UIManager.Instance.OpenWindow(backPanel);

                break;

            case "Shoulder Right":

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

            case "":

                break;

        }
    }
}
