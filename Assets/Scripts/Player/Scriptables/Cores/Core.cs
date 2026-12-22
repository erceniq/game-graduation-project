using System.Diagnostics;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Debug = UnityEngine.Debug;

public class Core : MonoBehaviour, IDragHandler, IBeginDragHandler, IEndDragHandler
{
    [Header("Core")]
    [SerializeField] private CoresBaseData coreData;

    [Header("Referances")]
    [SerializeField] private Image coreImage;

    [Header("Matrix")]
    [SerializeField] private CoreGrid coreGrid;

    [Header("Player Cores")]
    [SerializeField] private PlayerCores playerCores;

    [SerializeField] private float energy_Increase;
    [SerializeField] private float energy_Gain;
    [SerializeField] private float damage_Increase;

    private RectTransform coreRect;
    private RectTransform coreLayer;

    private int previousGrid_x;
    private int previousGrid_y;

    private int hoveredGrid_x = -1;
    private int hoveredGrid_y = -1;


    private int grid_x;
    private int grid_y;

    private Vector2 drag_Pointer_Offset;

    private int grabbedCell_X;
    private int grabbedCell_Y;

    private int GridX => grid_x;
    private int GridY => grid_y;

    public CoresBaseData Core_Data => coreData;
    public int Grid_Width => coreData != null ? coreData.Core_Width : 1;
    public int Grid_Height => coreData != null ? coreData.Core_Height : 1;
    public float energyIncrease => energy_Increase;
    public float energyGain => energy_Gain;
    public float damageIncrease => damage_Increase;

    private void Awake()
    {
        coreRect = GetComponent<RectTransform>();
        playerCores = FindFirstObjectByType<PlayerCores>();

        

    }

    public void Initialize(CoresBaseData data)
    {
        coreData = data;
        UpdateVisual();
        energy_Increase = coreData.energyIncrease;
        energy_Gain = coreData.energyGain;
        damage_Increase = coreData.damageIncrease;
    }

    private void UpdateVisual()
    {
        if(coreData == null || coreImage == null) return;
        coreImage.sprite = coreData.Core_Image;
        coreImage.preserveAspect = true;
    }

    public void SetGridPosition(int x, int y)
    {
        grid_x = x;
        grid_y = y;
    }

    public void SetCoreGrid(CoreGrid grid)
    {
        coreGrid = grid;

    }

    public void OnDrag(PointerEventData eventData)
    {
        if (coreGrid == null || coreRect == null) return;
        RectTransform coreParent = coreRect.parent as RectTransform;
        if (coreParent == null) return;

        bool point_converted = RectTransformUtility.ScreenPointToLocalPointInRectangle(coreParent, eventData.position, eventData.pressEventCamera, out Vector2 pointer_Local_Position);
        if (point_converted)
        {
            coreRect.anchoredPosition = pointer_Local_Position - drag_Pointer_Offset;
            //coreRect.anchoredPosition = new Vector2(pointer_Local_Position.x, pointer_Local_Position.y);
        }

        bool overGrid = coreGrid.GetGridPosition(eventData.position, eventData.pressEventCamera, out int pointer_Cell_X, out int pointer_Cell_Y);
        if (overGrid)
        {
            hoveredGrid_x = pointer_Cell_X - grabbedCell_X;
            hoveredGrid_y = pointer_Cell_Y - grabbedCell_Y;
            coreGrid.ShowPlacementPreview(this, hoveredGrid_x, hoveredGrid_y);
        }
        else
        {
            hoveredGrid_x = -1;
            hoveredGrid_y = -1;
            coreGrid.EndCoreDrag();
        }
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        if (coreGrid == null || coreRect == null) return;
        previousGrid_x = grid_x;
        previousGrid_y = grid_y;
        RectTransform coreParent = coreRect.parent as RectTransform;

        if (coreParent != null)
        {
            bool point_converted = RectTransformUtility.ScreenPointToLocalPointInRectangle(coreParent, eventData.position, eventData.pressEventCamera, out Vector2 pointer_Local_Position);
            if (point_converted)
            {
                drag_Pointer_Offset = pointer_Local_Position - coreRect.anchoredPosition;
            }
        }

        bool core_Point_Converted = RectTransformUtility.ScreenPointToLocalPointInRectangle(coreRect, eventData.position, eventData.pressEventCamera, out Vector2 core_Local_Point);
        if (core_Point_Converted)
        {
            float cell_Width = coreRect.rect.width / Grid_Width;
            float cell_Height = coreRect.rect.height / Grid_Height;
            grabbedCell_X = Mathf.FloorToInt((core_Local_Point.x - coreRect.rect.xMin) / cell_Width);
            grabbedCell_Y = Mathf.FloorToInt((coreRect.rect.yMax - core_Local_Point.y) / cell_Height);
            grabbedCell_X = Mathf.Clamp(grabbedCell_X, 0, Grid_Width -1);
            grabbedCell_Y = Mathf.Clamp(grabbedCell_Y, 0, Grid_Height -1); ;
        }
        coreGrid.BeginCoreDrag(this);
        coreGrid.RemoveCore(this);

        transform.SetAsLastSibling();
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        if (coreGrid == null) return;
        bool placed = false;
        bool overGrid = coreGrid.GetGridPosition(eventData.position, eventData.pressEventCamera, out int pointer_Cell_X, out int pointer_Cell_Y);
        if (overGrid)
        {
            int targetCell_x = pointer_Cell_X - grabbedCell_X;
            int targetCell_y = pointer_Cell_Y - grabbedCell_Y;
            placed = coreGrid.PlaceCore(this, targetCell_x, targetCell_y);
            IsCoreActive(this, targetCell_x, placed);
        }

        if (!placed)
        {
            coreGrid.PlaceCore(this, previousGrid_x, previousGrid_y);
            IsCoreActive(this, previousGrid_x, placed);
        }

        coreGrid.EndCoreDrag();
        hoveredGrid_x = -1;
        hoveredGrid_y = -1;
    }

    public void IsCoreActive(Core core, int placed_x, bool placed)
    {
        if (placed && placed_x >= 5)
        {
            if (playerCores == null) return;
            if (!playerCores.coreList.Contains(this))
            {
                playerCores.coreList.Add(this);
                switch (coreData.Core_Name)
                {
                    case "Damage Core":

                        playerCores.DamageCoreCount++;
                        break;
                    case "EN Container Core":

                        playerCores.enCoreCount++;
                        break;
                    case "EN Refill Core":

                        playerCores.enGainCoreCount++;
                        break;
                }
            }

            playerCores.StatCalculation();

        }
        else if (!placed && placed_x >= 5)
        {
            if (playerCores == null) return;
            if (!playerCores.coreList.Contains(this))
            {
                playerCores.coreList.Add(this);
                switch (coreData.Core_Name)
                {
                    case "Damage Core":

                        playerCores.DamageCoreCount++;
                        break;
                    case "EN Container Core":

                        playerCores.enCoreCount++;
                        break;
                    case "EN Refill Core":

                        playerCores.enGainCoreCount++;
                        break;
                }
            }

            playerCores.StatCalculation();

        }
        else
        {
            if (playerCores == null) return;
            if (playerCores.coreList.Contains(this))
            {
                switch (coreData.Core_Name)
                {
                    case "Damage Core":

                        playerCores.DamageCoreCount--;
                        break;
                    case "EN Container Core":

                        playerCores.enCoreCount--;
                        break;
                    case "EN Refill Core":

                        playerCores.enGainCoreCount--;
                        break;
                }
            }
            playerCores.coreList.Remove(this);
            playerCores.StatCalculation();

        }
    }
}
