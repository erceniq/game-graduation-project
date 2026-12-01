using UnityEngine;
using UnityEngine.SceneManagement;

namespace HUMAN.UI
{
    /// <summary>
    /// Ana Menüden oynanabilir sahnelere (özellikle HudScene) temiz geçişi yöneten script.
    /// Geçiş esnasında Time.timeScale, fixedDeltaTime ve imleç durumlarını sıfırlayarak
    /// olası yavaşlatma (slow-motion) çakışmalarını tamamen önler.
    /// </summary>
    public class MenuSceneLoader : MonoBehaviour
    {
        [Header("Target Scene")]
        [Tooltip("Play butonuna basıldığında yüklenecek ana oynanabilir sahne")]
        [SerializeField] private string gameSceneName = "Prototype1Level Real";

        [Tooltip("Geçiş sırasında Time.timeScale ve fixedDeltaTime otomatik olarak 1'e eşitlensin mi?")]
        [SerializeField] private bool resetTimeScale = true;

        [Header("Fade Transition")]
        [Tooltip("Menü perdesi (opsiyonel)")]
        [SerializeField] private SceneFadeOverlay fadeOverlay;

        [Tooltip("Çıkış kararma süresi")]
        [SerializeField] private float fadeDuration = 0.5f;

        private bool isLoading = false;

        private void Awake()
        {
            // Menüye dönüldüğünde her zaman normal zaman akışına dön
            if (resetTimeScale)
            {
                Time.timeScale = 1f;
                Time.fixedDeltaTime = 0.02f;
            }

            if (fadeOverlay == null)
            {
                fadeOverlay = GetComponentInChildren<SceneFadeOverlay>();
            }
        }

        /// <summary>
        /// Oynanabilir ana sahneyi (gg) yükler.
        /// </summary>
        public void LoadGameScene() => LoadHudScene();

        /// <summary>
        /// Oynanabilir ana sahneyi yükler (geriye dönük buton bağlantılarıyla uyumlu).
        /// </summary>
        public void LoadHudScene()
        {
            if (isLoading) return;
            isLoading = true;

            if (resetTimeScale)
            {
                Time.timeScale = 1f;
                Time.fixedDeltaTime = 0.02f;
            }

            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;

#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                string targetPath = "Assets/Scenes/" + gameSceneName + ".unity";
                UnityEditor.SceneManagement.EditorSceneManager.OpenScene(targetPath, UnityEditor.SceneManagement.OpenSceneMode.Single);
                isLoading = false;
                return;
            }
#endif

            if (fadeOverlay != null)
            {
                fadeOverlay.StartFadeOut(fadeDuration, () =>
                {
                    SceneManager.LoadScene(gameSceneName);
                });
            }
            else
            {
                SceneManager.LoadScene(gameSceneName);
            }
        }

        /// <summary>
        /// İstenen özel bir sahneyi yükler.
        /// </summary>
        public void LoadScene(string sceneName)
        {
            if (isLoading || string.IsNullOrEmpty(sceneName)) return;
            isLoading = true;

            if (resetTimeScale)
            {
                Time.timeScale = 1f;
                Time.fixedDeltaTime = 0.02f;
            }

#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                string targetPath = "Assets/Scenes/" + sceneName + ".unity";
                UnityEditor.SceneManagement.EditorSceneManager.OpenScene(targetPath, UnityEditor.SceneManagement.OpenSceneMode.Single);
                isLoading = false;
                return;
            }
#endif

            SceneManager.LoadScene(sceneName);
        }
    }
}
