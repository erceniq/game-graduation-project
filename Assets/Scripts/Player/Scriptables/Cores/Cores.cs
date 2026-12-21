using UnityEngine;

[CreateAssetMenu(fileName = "Cores", menuName = "Scriptable Objects/Cores")]
public class Cores : ScriptableObject
{
    public string coreName;
    public string description;
    public float energyGain;
    public float energyIncrease;
    public float damageIncrease;

}
