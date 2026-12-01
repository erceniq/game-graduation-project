using System.Collections.Generic;
using UnityEngine;

public enum GameState
{
    Play,
    UI,
}

public class UIManager : MonoBehaviour
{
    [SerializeField] private GameState _currentGameState;
    public GameState currentGameState
    {
        get { return _currentGameState; }
        set
        {
            if (_currentGameState == value) return;
            _currentGameState = value;
            GameStateManager();
        }
    }

    public static UIManager Instance { get; private set; }
    public bool HasOpenWindows => openWindows.Count > 0;

    [SerializeField] private PlayerInputHandler inputHandler;
    private readonly Stack<GameObject> openWindows = new Stack<GameObject>();

    public Camera UICamera;
    public PlayerMovement playerMovement;
    public Transform player;

    private Vector3 uiCamInitialLocalPos;
    private Quaternion uiCamInitialLocalRot;

    private void Awake()
    {
        Instance = this;
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    private void Start()
    {
        if (UICamera != null)
        {
            uiCamInitialLocalPos = UICamera.transform.localPosition;
            uiCamInitialLocalRot = UICamera.transform.localRotation;
        }

        _currentGameState = GameState.Play;
        GameStateManager();
    }

    private void OnEnable()
    {
        if (inputHandler != null)
        {
            inputHandler.OnExitUIPressed += CloseUpmostWindow;
        }
    }

    private void OnDisable()
    {
        if (inputHandler != null)
        {
            inputHandler.OnExitUIPressed -= CloseUpmostWindow;
        }
    }

    public void OpenWindow(GameObject panel)
    {
        if (panel == null || panel.activeSelf) return;

        panel.SetActive(true);
        openWindows.Push(panel);

        if (openWindows.Count == 1)
        {
            currentGameState = GameState.UI;
        }
    }

    public void CloseUpmostWindow()
    {
        if (openWindows.Count > 0)
        {
            GameObject sonPencere = openWindows.Pop();
            if (sonPencere != null) sonPencere.SetActive(false);

            if (openWindows.Count == 0)
            {
                currentGameState = GameState.Play;
            }
        }
    }

    private void GameStateManager()
    {
        switch (_currentGameState)
        {
            case GameState.Play:
                if (UICamera != null && player != null)
                {
                    UICamera.transform.SetParent(player);
                    UICamera.transform.localPosition = uiCamInitialLocalPos;
                    UICamera.transform.localRotation = uiCamInitialLocalRot;
                }

                if (player != null) player.rotation = Quaternion.Euler(0f, 90f, 0f);
                if (playerMovement != null) playerMovement.UIPose(2);
                if (inputHandler != null) inputHandler.SetInputEnabled(true);
                Time.timeScale = 1f;
                break;

            case GameState.UI:
                if (playerMovement != null) playerMovement.UIPose(1);
                if (player != null) player.rotation = Quaternion.Euler(0f, 0f, 0f);
                if (UICamera != null) UICamera.transform.SetParent(null);
                if (inputHandler != null) inputHandler.SetInputEnabled(false);
                Cursor.visible = true;
                Cursor.lockState = CursorLockMode.None;
                Time.timeScale = 0f;
                break;
        }
    }
}
