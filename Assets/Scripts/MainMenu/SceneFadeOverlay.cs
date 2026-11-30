using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace HUMAN.UI
{
    /// <summary>
    /// Ekranın üstünde yer alan tam ekran siyah perdeyi yönetir.
    /// - Sahne açıldığında yumuşakça karararak açılır (Fade In: Alpha 1 -> 0, perdenin kalkması).
    /// - Açılma tamamlandığında raycastTarget ve blocksRaycasts kapatılır; menü butonları serbest kalır.
    /// - Sahne geçişi istendiğinde perde yumuşakça kararır (Fade Out: Alpha 0 -> 1).
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public class SceneFadeOverlay : MonoBehaviour
    {
        [Header("Fade Settings")]
        [Tooltip("Perdenin açılma (Fade In: 1 -> 0) süresi (saniye)")]
        [SerializeField] private float fadeInDuration = 0.6f;

        [Tooltip("Sahne başladığında otomatik olarak perdenin açılması")]
        [SerializeField] private bool autoFadeInOnStart = true;

        private CanvasGroup canvasGroup;
        private Image overlayImage;
        private Coroutine activeFadeRoutine;

        public CanvasGroup CanvasGroup => canvasGroup;
        public Image OverlayImage => overlayImage;

        private void Awake()
        {
            EnsureComponents();
            if (autoFadeInOnStart)
            {
                // Menü açılırken başlangıçta tam siyah perde
                if (canvasGroup != null)
                {
                    canvasGroup.alpha = 1f;
                    canvasGroup.blocksRaycasts = true;
                    canvasGroup.interactable = true;
                }
                if (overlayImage != null)
                {
                    overlayImage.raycastTarget = true;
                }
            }
        }

        private void Start()
        {
            if (autoFadeInOnStart)
            {
                StartFadeIn(fadeInDuration);
            }
        }

        public void EnsureComponents()
        {
            if (canvasGroup == null) canvasGroup = GetComponent<CanvasGroup>();
            if (overlayImage == null) overlayImage = GetComponent<Image>();
        }

        /// <summary>
        /// Siyah perdeyi açarak sahneyi görünür kılar (Alpha: 1 -> 0).
        /// </summary>
        public void StartFadeIn(float duration, Action onComplete = null)
        {
            EnsureComponents();
            if (activeFadeRoutine != null) StopCoroutine(activeFadeRoutine);

            activeFadeRoutine = StartCoroutine(FadeRoutine(1f, 0f, duration, () =>
            {
                if (canvasGroup != null)
                {
                    canvasGroup.alpha = 0f;
                    canvasGroup.blocksRaycasts = false;
                    canvasGroup.interactable = false;
                }
                if (overlayImage != null)
                {
                    overlayImage.raycastTarget = false;
                }
                onComplete?.Invoke();
            }));
        }

        /// <summary>
        /// Sahneyi karartır (Alpha: 0 -> 1).
        /// </summary>
        public void StartFadeOut(float duration, Action onComplete = null)
        {
            EnsureComponents();
            if (activeFadeRoutine != null) StopCoroutine(activeFadeRoutine);

            if (canvasGroup != null)
            {
                canvasGroup.blocksRaycasts = true;
                canvasGroup.interactable = true;
            }
            if (overlayImage != null)
            {
                overlayImage.raycastTarget = true;
            }

            float currentAlpha = canvasGroup != null ? canvasGroup.alpha : 0f;
            activeFadeRoutine = StartCoroutine(FadeRoutine(currentAlpha, 1f, duration, onComplete));
        }

        private IEnumerator FadeRoutine(float startAlpha, float targetAlpha, float duration, Action onComplete)
        {
            EnsureComponents();
            float elapsed = 0f;
            if (canvasGroup != null) canvasGroup.alpha = startAlpha;

            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                if (canvasGroup != null)
                {
                    canvasGroup.alpha = Mathf.Lerp(startAlpha, targetAlpha, t);
                }
                yield return null;
            }

            if (canvasGroup != null) canvasGroup.alpha = targetAlpha;
            onComplete?.Invoke();
        }
    }
}
