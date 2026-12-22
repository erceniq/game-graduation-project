using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using HUMAN.Combat;

namespace HUMAN.UI
{

    public class InGamePauseReturnManager : MonoBehaviour
    {
        [Header("Scene Settings")]
        [Tooltip("Donulecek ana menu sahnesinin adi")]
        [SerializeField] private string mainMenuSceneName = "MainMenu";

        [Header("UI Panels")]
        [SerializeField] private GameObject pauseMenuPanel;

        [Header("Buttons")]
        [SerializeField] private Button resumeButton;
        [SerializeField] private Button quitToMenuButton;

        private bool isPaused = false;
        private bool isTransitioning = false;

        public bool IsPaused => isPaused;
        public GameObject PauseMenuPanel => pauseMenuPanel;

        private void Awake()
        {

            Time.timeScale = 1f;
            Time.fixedDeltaTime = 0.02f;

            if (pauseMenuPanel != null) pauseMenuPanel.SetActive(false);
        }

        private void Start()
        {
            SetupButtonListeners();
        }

        public void SetupButtonListeners()
        {
            if (resumeButton != null)
            {
                resumeButton.onClick.RemoveListener(ResumeGame);
                resumeButton.onClick.AddListener(ResumeGame);
            }

            if (quitToMenuButton != null)
            {
                quitToMenuButton.onClick.RemoveListener(QuitToMainMenu);
                quitToMenuButton.onClick.AddListener(QuitToMainMenu);
            }
        }

        private void Update()
        {
            if (isTransitioning) return;

            if (CheckEscapeInput())
            {
                HandleEscapePressed();
            }
        }

        private bool CheckEscapeInput()
        {
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                return true;
            }

            if (UnityEngine.InputSystem.Keyboard.current != null &&
                UnityEngine.InputSystem.Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                return true;
            }

            return false;
        }

        public void HandleEscapePressed()
        {
            if (!isPaused && UIManager.Instance != null && UIManager.Instance.currentGameState == GameState.UI)
            {
                return;
            }

            if (isPaused)
            {
                ResumeGame();
            }
            else
            {
                PauseGame();
            }
        }

        public void PauseGame()
        {
            isPaused = true;
            Time.timeScale = 0f;

            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;

            if (pauseMenuPanel != null)
            {
                pauseMenuPanel.SetActive(true);
            }
        }

        public void ResumeGame()
        {
            isPaused = false;
            Time.timeScale = 1f;

            if (pauseMenuPanel != null)
            {
                pauseMenuPanel.SetActive(false);
            }
        }

        public void QuitToMainMenu()
        {
            if (isTransitioning) return;
            isTransitioning = true;

            Time.timeScale = 1f;
            Time.fixedDeltaTime = 0.02f;
            isPaused = false;

            if (CombatFeedbackController.HasInstance)
            {
                CombatFeedbackController.Instance.SetSlowMotionVisuals(null, false);
            }

            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;

#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                string targetPath = "Assets/Scenes/" + mainMenuSceneName + ".unity";
                UnityEditor.SceneManagement.EditorSceneManager.OpenScene(targetPath, UnityEditor.SceneManagement.OpenSceneMode.Single);
                isTransitioning = false;
                return;
            }
#endif

            SceneManager.LoadScene(mainMenuSceneName);
        }

        public void ReturnToMainMenu() => QuitToMainMenu();
    }
}
