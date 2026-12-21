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


    public Sprite Core_Image => CoreImage;
    public int Core_Width => CoreWidth;
    public int Core_Height => CoreHeight;
}
