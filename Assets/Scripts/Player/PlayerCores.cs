using System.Collections.Generic;
using UnityEngine;

public class PlayerCores : MonoBehaviour
{
    public List<Cores> coreList;
    public float maxEnergy;
    public float maxDamage;
    public float maxEnergyGain;
    void Start()
    {
        StatCalculation();
        coreList = new List<Cores>();
    }

    // Update is called once per frame
    void Update()
    {
        
    }

    void StatCalculation()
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
    }
}
