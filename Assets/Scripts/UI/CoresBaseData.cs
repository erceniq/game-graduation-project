using UnityEngine;

[CreateAssetMenu(fileName = "New Core Base", menuName = "Cores/Core Base")]
public class CoresBaseData : ScriptableObject
{

    [Header("Core")]
    [SerializeField] private string CoreName;

    [SerializeField] private Sprite CoreImage;

    [Header("Grid Size")]
    [SerializeField, Min(1)] private int CoreWidth = 1;
    [SerializeField, Min(1)] private int CoreHeight = 1;

    [Header("Core Stats")]
    [SerializeField] private float energy_Increase;
    [SerializeField] private float energy_Gain;
    [SerializeField] private float damage_Increase;

    public Sprite Core_Image => CoreImage;
    public int Core_Width => CoreWidth;
    public int Core_Height => CoreHeight;
    public string Core_Name => CoreName;

    public float energyIncrease => energy_Increase;
    public float energyGain => energy_Gain;
    public float damageIncrease => damage_Increase;

}
