using System.Collections.Generic;
using UnityEngine;

public class UIManager : MonoBehaviour
{
    public static UIManager Instance { get; private set; }

    [SerializeField] private PlayerInputHandler inputHandler;
    private Stack<GameObject> openWindows = new Stack<GameObject>();

    private void Awake()
    {
        Instance = this;
    }

    private void OnEnable()
    {
        inputHandler.OnExitUIPressed += CloseUpmostWindow;
    }

    private void OnDisable()
    {
        inputHandler.OnExitUIPressed -= CloseUpmostWindow;
    }
    public void OpenWindow(GameObject panel)
    {
        if (panel.activeSelf) return;

        panel.SetActive(true);
        openWindows.Push(panel);

        if (openWindows.Count == 1)
        {
            inputHandler.SetInputEnabled(false);
            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;
        }
    }
    public void CloseUpmostWindow()
    {
        if (openWindows.Count > 0)
        {
            GameObject sonPencere = openWindows.Pop();
            sonPencere.SetActive(false);

            if (openWindows.Count == 0)
            {
                inputHandler.SetInputEnabled(true);
                Cursor.visible = false;
                Cursor.lockState = CursorLockMode.Locked;
            }
        }
    }
}

