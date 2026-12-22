using UnityEngine;

public class ButtonPanelSwitch : MonoBehaviour
{
    [SerializeField] GameObject OpenPanel, ClosePanel, ClosePanel2, ClosePanel3;
    [SerializeField] UIManager uiManager;
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    public void onButtonClick()
    {
        if (OpenPanel != null) UIManager.Instance.OpenWindow(OpenPanel);
        if (ClosePanel != null) UIManager.Instance.CloseWindow(ClosePanel);
        if (ClosePanel2 != null ) UIManager.Instance.CloseWindow(ClosePanel2);
        if (ClosePanel3 != null) UIManager.Instance.CloseWindow(ClosePanel3);
        if (uiManager != null) UIManager.Instance.CloseUpmostWindow();
    }
}
