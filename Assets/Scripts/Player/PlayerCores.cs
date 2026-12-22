using System.Collections.Generic;
using TMPro;
using Unity.VisualScripting;
using UnityEngine;

public class PlayerCores : MonoBehaviour
{
    //public List<CoresBaseData> coreList;
    public List<Core> coreList;
    public float maxEnergy;
    public float maxDamage;
    public float maxEnergyGain;

    public int enCoreCount = 0;
    public int enGainCoreCount = 0;
    public int DamageCoreCount = 0;


    [Header("Core Text")]
    public TextMeshProUGUI ENText, EnRefillText, DamageText;
    public TextMeshProUGUI ENCoreText, EnCoreRefillText, DamageCoreText;
    void Start()
    {
        //coreList = new List<CoresBaseData>();
        coreList = new List<Core>();
    }

 

    public void StatCalculation()
    {
        maxDamage = 0;
        maxEnergyGain = 0;
        maxEnergy = 0;

        for (int i = 0; i < coreList.Count; i++)
        {
            if (coreList[i] == null) continue;
            maxEnergy +=coreList[i].energyIncrease;
            maxEnergyGain += coreList[i].energyGain;
            maxDamage += coreList[i].damageIncrease;

            
        }
        ENText.text = "Max EN: 100" + " + <color=green>" + maxEnergy.ToString()+ "</color>";
        EnRefillText.text = "EN Refill Rate: 5/s" + " + <color=green>" + maxEnergyGain.ToString() + "</color>";
        DamageText.text = "Damage Increase: +%<color=green>" + (maxDamage * 100).ToString() + "</color>";

        ENCoreText.text = "EN Container Core x" + enCoreCount.ToString();
        EnCoreRefillText.text = "EN Refill Core x" + enGainCoreCount.ToString();
        DamageCoreText.text = "Damage Increase Core x" + DamageCoreCount.ToString();

    }
}
