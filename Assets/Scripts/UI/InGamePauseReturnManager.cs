using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using HUMAN.Combat;

namespace HUMAN.UI
{
    /// <summary>
    /// Oynanabilir sahne (HudScene) icerisindeki Pause Menusu yoneticisi.
    /// ESC tusuna basildiginda oyunu durdurur (Time.timeScale = 0f), imleci serbest birakir.
    /// Resume ve Quit to Main Menu akislarini yonetir.
    /// Ana menuye donuste tum yavaslatmalari ve zaman olceklerini normale dondurur.
    /// </summary>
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
            // Oynanabilir sahne acildiginda zaman akisinin normal oldugundan emin ol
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
            // Eger Save UI gibi bir oyun ici UIManager penceresi aciksa once onu kapatmasina izin ver
            if (!isPaused && UIManager.Instance != null && UIManager.Instance.HasOpenWindows)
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

        /// <summary>
        /// Oyunu duraklatir ve Pause Menusunu gosterir.
        /// </summary>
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

        /// <summary>
        /// Oyunu devam ettirir ve Pause Menusunu gizler.
        /// </summary>
        public void ResumeGame()
        {
            isPaused = false;
            Time.timeScale = 1f;

            if (pauseMenuPanel != null)
            {
                pauseMenuPanel.SetActive(false);
            }
        }

        /// <summary>
        /// Zaman olcegini ve efektleri temizleyerek ana menuye doner.
        /// </summary>
        public void QuitToMainMenu()
        {
            if (isTransitioning) return;
            isTransitioning = true;

            // 1. Zaman olcegini normallestir
            Time.timeScale = 1f;
            Time.fixedDeltaTime = 0.02f;
            isPaused = false;

            // 2. Slow-motion gorsel efektlerini temizle
            if (CombatFeedbackController.HasInstance)
            {
                CombatFeedbackController.Instance.SetSlowMotionVisuals(null, false);
            }

            // 3. Imleci serbest birak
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

            // 4. Ana menuyu yukle
            SceneManager.LoadScene(mainMenuSceneName);
        }

        // Geriye donuk uyumluluk icin alias
        public void ReturnToMainMenu() => QuitToMainMenu();
    }
}
