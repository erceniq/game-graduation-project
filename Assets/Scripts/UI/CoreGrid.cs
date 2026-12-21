using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class CoreGrid : MonoBehaviour , IPointerMoveHandler, IPointerExitHandler
{
    [Header("Grid Settings")]
    [SerializeField] private int gridWidth = 10;

    [SerializeField] private int gridHeight = 6;

    [Header("References")]
    [SerializeField] private RectTransform gridVisual;
    [SerializeField] private RectTransform hoverHighlight;
    [SerializeField] private RectTransform CoreLayer;

    [SerializeField] private GameObject gridCellPrefab;

    [Header("Test")]
    [SerializeField] private Core testCorePrafab;


    [Header("Placement Preview")]
    [SerializeField] private Color validPlacementColor = new Color(0f, 1f, 0f, 0.3f);
    [SerializeField] private Color invalidPlacementColor = new Color(1f, 0f, 0f, 0.3f);

    private Image HoverHighlightImage;

    private RectTransform gridRect;
    private int hoveredCell_x = -1;
    private int hoveredCell_y = -1;

    private Core[,] coreBase;

    private void Awake()
    {
        gridRect = GetComponent<RectTransform>();
        coreBase = new Core[gridWidth, gridHeight];
        GenerateGrid();

        if (hoverHighlight != null)
        {
            HoverHighlightImage = hoverHighlight.GetComponent<Image>();
            hoverHighlight.gameObject.SetActive(false);
        }
    }

    private void Start()
    {
        if (testCorePrafab == null) return;
        Core testCore = Instantiate(testCorePrafab, CoreLayer);
        PlaceCore(testCore, 2, 2);
    }

    private void GenerateGrid()
    {
        if (gridVisual == null || gridCellPrefab == null) return;
        int totalCells = gridWidth * gridHeight;

        for (int i = 0; i < totalCells; i++)
        {
            Instantiate(gridCellPrefab, gridVisual, false);
        }
    }

    private void UpdateHoverHighlight(float cellWidth, float cellHeight)
    {
        if (hoverHighlight  == null) return;
        if(testCorePrafab == null)
        {
            hoverHighlight.gameObject.SetActive(false);
            return;
        }

        int coreWidth = testCorePrafab.Grid_Width;
        int coreHeight = testCorePrafab.Grid_Height;

        bool canPlace = CanPlaceCore(testCorePrafab, hoveredCell_x, hoveredCell_y);

        hoverHighlight.gameObject.SetActive(true);

        hoverHighlight.sizeDelta = new Vector2(cellWidth * coreWidth, cellHeight * coreHeight);
        hoverHighlight.anchoredPosition = new Vector2(hoveredCell_x * cellWidth, -hoveredCell_y * cellHeight);

        if (HoverHighlightImage  != null)
        {
            HoverHighlightImage.color = canPlace ? validPlacementColor : invalidPlacementColor;
        }
    }

    private void UpdateHoveredCell(PointerEventData eventData)
    {
        if (gridRect == null) return;
        
        bool point_Converted = RectTransformUtility.ScreenPointToLocalPointInRectangle(gridRect, eventData.position, eventData.enterEventCamera, out Vector2 localPoint);
        if (!point_Converted) return;

        if (!gridRect.rect.Contains(localPoint))
        {
            if(hoverHighlight != null)
            {
                hoverHighlight.gameObject.SetActive(false);
            }
            return;
        }
        float cellWidth = gridRect.rect.width / gridWidth;
        float cellHeight = gridRect.rect.height / gridHeight;

        hoveredCell_x = Mathf.FloorToInt((localPoint.x -gridRect.rect.xMin)  / cellWidth);
        hoveredCell_y = Mathf.FloorToInt((gridRect.rect.yMax - localPoint.y) / cellHeight);
        hoveredCell_x = Mathf.Clamp(hoveredCell_x, 0, gridWidth - 1);
        hoveredCell_y = Mathf.Clamp(hoveredCell_y, 0, gridHeight - 1);

        UpdateHoverHighlight(cellWidth, cellHeight);
    }

    private bool IsInsideGrid(int start_x, int start_y, int coreWidth, int coreHeight)
    {
        if(start_x < 0 || start_y < 0) return false;
        if(start_x + coreWidth > gridWidth) return false;
        if (start_y + coreHeight > gridHeight) return false;
        return true;
    }
    public bool CanPlaceCore(Core core, int start_x, int start_y)
    {
        if(core == null) return false;
        int core_Width = core.Grid_Width;
        int core_Height = core.Grid_Height;

        if(!IsInsideGrid(start_x, start_y, core_Width, core_Height)) return false;

        for (int x = 0; x < core_Width; x++)
        {
            for (int y = 0; y < core_Height; y++)
            {
                Core occupyingCore = coreBase[start_x, start_y];
                if (occupyingCore != null && occupyingCore != core) return false;
            }
        }
        return true;
    }

    public bool PlaceCore(Core core, int start_x, int start_y)
    {
        if(!CanPlaceCore(core, start_x, start_y)) return false;

        for (int x = 0; x < core.Grid_Width; x++)
        {
            for (int y = 0;y < core.Grid_Height; y++)
            {
                coreBase[start_x + x, start_y + y] = core;
            }
        }

        core.SetGridPosition(start_x, start_y);
        core.SetCoreGrid(this);
        PositionCore(core, start_x, start_y);
        return true;
    }

    private void PositionCore(Core core, int start_x, int start_y)
    {
        RectTransform coreRect = core.GetComponent<RectTransform>();
        if (coreRect == null) return;
        float cellWidth = gridRect.rect.width / gridWidth;
        float cellHeight  = gridRect.rect.height / gridHeight;

        coreRect.SetParent(CoreLayer, false);
        coreRect.anchorMin = new Vector2(0f, 1f);
        coreRect.anchorMax = new Vector2(0f, 1f);

        coreRect.pivot = new Vector2(0f, 1f);
        coreRect.sizeDelta = new Vector2(core.Grid_Width * cellWidth, core.Grid_Height * cellHeight);
        coreRect.anchoredPosition = new Vector2(start_x * cellWidth, -start_y * cellHeight);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        hoveredCell_x = -1;
        hoveredCell_y = -1;
        if(hoverHighlight != null)
        {
            hoverHighlight.gameObject.SetActive(false);
        }
    }

    public void OnPointerMove(PointerEventData eventData)
    {
        UpdateHoveredCell(eventData);
    }

    public void RemoveCore(Core core)
    {
        if (core == null) return;

        for (int x = 0; x < gridWidth; x++)
        {
            for (int y = 0; y < gridHeight; y++)
            {
                if (coreBase[x, y] == core) 
                {
                    coreBase[x, y] = null;
                }
            }
        }
    }

    public bool GetGridPosition(Vector2 screen_Position, Camera event_Camera, out int cell_X, out int cell_Y)
    {
        cell_X = -1;
        cell_Y = -1;
        if (gridRect == null) return false;
        bool point_Converted = RectTransformUtility.ScreenPointToLocalPointInRectangle(gridRect, screen_Position, event_Camera, out Vector2 localPoint);
        if (!point_Converted) return false;
        if (!gridRect.rect.Contains(localPoint)) return false;

        float cell_Width = gridRect.rect.width / gridWidth;
        float cell_Height= gridRect.rect.height / gridHeight;

        cell_X = Mathf.FloorToInt((localPoint.x - gridRect.rect.xMin) / cell_Width);
        cell_Y = Mathf.FloorToInt((gridRect.rect.yMax - localPoint.y) / cell_Height);
        return true;
    }

    public void ShowPlacementPreview(Core core, int cell_x,  int cell_y)
    {
        if (core  == null || hoverHighlight == null) return;
        float cell_Width = gridRect.rect.width / gridWidth;
        float cell_Height = gridRect.rect.height / gridHeight;
        bool can_place = CanPlaceCore(core, cell_x, cell_y);
        hoverHighlight.gameObject.SetActive(true);

        hoverHighlight.sizeDelta = new Vector2(core.Grid_Width * cell_Width, core.Grid_Height * cell_Height);
        hoverHighlight.anchoredPosition = new Vector2(cell_x * cell_Width, -cell_y * cell_Height);

        if (HoverHighlightImage != null)
        {
            HoverHighlightImage.color = can_place ? validPlacementColor : invalidPlacementColor;
        }
    }

    public void HidePlacementPreview()
    {
        if (HoverHighlightImage != null) { hoverHighlight.gameObject.SetActive(false); }
    }
}
