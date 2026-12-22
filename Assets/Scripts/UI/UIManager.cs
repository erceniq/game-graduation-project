using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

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

    [SerializeField] private PlayerInputHandler inputHandler;
    private Stack<GameObject> openWindows = new Stack<GameObject>();

    public Camera UICamera;
    public PlayerMovement playerMovement;
    public Transform player;

    private Vector3 uiCamInitialLocalPos;
    private Quaternion uiCamInitialLocalRot;
    private void Start()
    {

        uiCamInitialLocalPos = UICamera.transform.localPosition;
        uiCamInitialLocalRot = UICamera.transform.localRotation;

        _currentGameState = GameState.Play;
        GameStateManager();
    }
    private void Awake()
    {
        Instance = this;
    }

    private void OnEnable()
    {
        Instance = this;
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
        if (panel.activeSelf) return;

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
            GameObject upmostWindow = openWindows.Pop();
            upmostWindow.SetActive(false);

            if (openWindows.Count == 0)
            {
                currentGameState = GameState.Play;
            }
        }
    }
    public void CloseWindow(GameObject panel)
    {
        if (panel == null || !panel.activeSelf) return;
        panel.SetActive(false);
        if (openWindows.Count > 0 && openWindows.Peek() == panel)
        {
            openWindows.Pop();
        }
        else if (openWindows.Contains(panel))
        {
            var temporaryList = new List<GameObject>(openWindows);
            temporaryList.Remove(panel);
            temporaryList.Reverse();
            openWindows = new Stack<GameObject>(temporaryList);
        }

        if (openWindows.Count == 0)
        {
            currentGameState = GameState.Play;
        }
    }

    void GameStateManager()
    {
        switch (_currentGameState)
        {
            case GameState.Play:

                UICamera.transform.SetParent(player);
                UICamera.transform.localPosition = uiCamInitialLocalPos;
                UICamera.transform.localRotation = uiCamInitialLocalRot;

                player.rotation = Quaternion.Euler(0f,90f,0f);

                playerMovement.UIPose(2);
                inputHandler.SetInputEnabled(true);
                //Cursor.visible = false;
                //Cursor.lockState = CursorLockMode.Locked;
                Time.timeScale = 1;


                break;
            case GameState.UI:
                
                playerMovement.UIPose(1);
                player.rotation = Quaternion.Euler(0f, 0f, 0f);
                UICamera.transform.SetParent(null);
                inputHandler.SetInputEnabled(false);
                Cursor.visible = true;
                Cursor.lockState = CursorLockMode.None;
                Time.timeScale = 0;
                break;

        }
    }
}

