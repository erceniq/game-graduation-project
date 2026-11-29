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

        Button[] legButonlari = legPanel.GetComponentsInChildren<Button>(true);
        foreach (Button btn in legButonlari)
        {
            btn.onClick.AddListener(() => LegPartsButtonClicked(btn));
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

            case "":
                legSlot.GetComponent<Image>().sprite = button.gameObject.GetComponent<Image>().sprite;
                upgrades.LegEquip(2);
                break;

        }
    }
}
