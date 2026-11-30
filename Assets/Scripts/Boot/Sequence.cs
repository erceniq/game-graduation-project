using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

public class Sequence : MonoBehaviour
{
    [SerializeField] private CanvasGroup teamLogo;
    [SerializeField] private CanvasGroup autoSave;
    [SerializeField] private CanvasGroup fadeOverlay;
    [SerializeField] private float fadeDuration = 0.6f;
    [SerializeField] private string nextScene = "MainMenu";
    [SerializeField] private bool allowSkip = true;

    private float timeElapsed = 0f;
    private float teamLogoFadeInStart = 1f;
    private float teamLogoFadeOutStart = 4f;
    private float autoSaveFadeInStart = 6f;
    private float autoSaveFadeOutStart = 11f;
    private float nextSceneStart = 12f;
    private bool isLoading = false;

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        Time.timeScale = 1f;
        if (teamLogo != null) teamLogo.alpha = 0;
        if (autoSave != null) autoSave.alpha = 0;
        if (fadeOverlay != null)
        {
            fadeOverlay.alpha = 0f;
            fadeOverlay.blocksRaycasts = false;
        }
    }

    // Update is called once per frame
    void Update()
    {
        if (isLoading) return;

        // İsteğe bağlı olarak herhangi bir tuşla veya tıklamayla Boot ekranını atlama (Skip) desteği
        if (allowSkip && CheckSkipInput())
        {
            LoadNextScene();
            return;
        }

        timeElapsed += Time.deltaTime;

        if (timeElapsed >= teamLogoFadeInStart && timeElapsed < teamLogoFadeOutStart)
        {
            if (teamLogo != null) teamLogo.alpha += 0.5f * Time.deltaTime;
        }
        else if (timeElapsed >= teamLogoFadeOutStart && timeElapsed < autoSaveFadeInStart)
        {
            if (teamLogo != null) teamLogo.alpha -= 1f * Time.deltaTime;
        }
        else if (timeElapsed >= autoSaveFadeInStart && timeElapsed < autoSaveFadeOutStart)
        {
            if (teamLogo != null) teamLogo.alpha = 0;
            if (autoSave != null) autoSave.alpha += 0.5f * Time.deltaTime;
        }
        else if (timeElapsed >= autoSaveFadeOutStart && timeElapsed < nextSceneStart)
        {
            if (autoSave != null) autoSave.alpha -= 1f * Time.deltaTime;
        }
        else if (timeElapsed >= nextSceneStart)
        {
            LoadNextScene();
        }
    }

    private bool CheckSkipInput()
    {
        if (Input.anyKeyDown) return true;

        if (UnityEngine.InputSystem.Keyboard.current != null)
        {
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame)
                return true;
        }

        if (UnityEngine.InputSystem.Mouse.current != null && UnityEngine.InputSystem.Mouse.current.leftButton.wasPressedThisFrame)
        {
            return true;
        }

        return false;
    }

    private void LoadNextScene()
    {
        if (isLoading) return;
        StartCoroutine(FadeOutAndLoad());
    }

    private IEnumerator FadeOutAndLoad()
    {
        isLoading = true;

        if (fadeOverlay != null)
        {
            fadeOverlay.gameObject.SetActive(true);
            fadeOverlay.blocksRaycasts = true;

            float elapsed = 0f;
            float startAlpha = fadeOverlay.alpha;

            while (elapsed < fadeDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                fadeOverlay.alpha = Mathf.Lerp(startAlpha, 1f, elapsed / fadeDuration);
                yield return null;
            }

            fadeOverlay.alpha = 1f;
        }

        Time.timeScale = 1f;
        SceneManager.LoadScene(nextScene);
    }
}
