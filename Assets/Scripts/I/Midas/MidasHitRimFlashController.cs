using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace HUMAN.Midas
{
    public class MidasHitRimFlashController : MonoBehaviour
    {
        [Header("Phase 1 - Instant Peak")]
        [SerializeField] private float peakDuration = 0.03f;
        [SerializeField, Range(0f, 1f)] private float peakFlashAmount = 0.92f;
        [SerializeField, Range(0f, 3f)] private float peakRimIntensity = 0.65f;

        [Header("Phase 2 - Fresnel Rim Fade")]
        [SerializeField] private float rimFadeDuration = 0.13f;
        [SerializeField, Range(0f, 4f)] private float rimPeakIntensity = 2.4f;
        [SerializeField, Range(1f, 6f)] private float rimPower = 2.8f;

        [Header("Colors")]
        [SerializeField] private Color flashColor = new Color(0.94f, 0.98f, 1.0f, 1.0f);
        [SerializeField] private Color rimColor = new Color(0.68f, 0.95f, 1.0f, 1.0f);

        [Header("Options")]
        [SerializeField] private bool useUnscaledTime = true;
        [SerializeField] private Renderer[] targetRenderers;

        private MaterialPropertyBlock propBlock;
        private Coroutine activeRoutine;
        private float currentFlashAmount;
        private float currentRimIntensity;
        private bool isFlashing;

        private static readonly int FlashColorId = Shader.PropertyToID("_FlashColor");
        private static readonly int FlashAmountId = Shader.PropertyToID("_FlashAmount");
        private static readonly int RimColorId = Shader.PropertyToID("_RimColor");
        private static readonly int RimPowerId = Shader.PropertyToID("_RimPower");
        private static readonly int RimIntensityId = Shader.PropertyToID("_RimIntensity");

        public float CurrentFlashAmount => currentFlashAmount;
        public float CurrentRimIntensity => currentRimIntensity;
        public bool IsFlashing => isFlashing;

        private void Awake()
        {
            EnsureInitialized();
            ResetVisuals();
        }

        private void OnDisable()
        {
            if (activeRoutine != null)
            {
                StopCoroutine(activeRoutine);
                activeRoutine = null;
            }
            isFlashing = false;
            ResetVisuals();
        }

        public void EnsureInitialized()
        {
            if (propBlock == null) propBlock = new MaterialPropertyBlock();
            if (targetRenderers == null || targetRenderers.Length == 0)
            {
                RefreshRenderers();
            }
        }

        public void RefreshRenderers()
        {
            Renderer[] all = GetComponentsInChildren<Renderer>(true);
            List<Renderer> list = new List<Renderer>(all.Length);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] is MeshRenderer || all[i] is SkinnedMeshRenderer)
                {
                    list.Add(all[i]);
                }
            }
            targetRenderers = list.ToArray();
        }

        [ContextMenu("Test Hybrid Hit-Flash + Rim")]
        public void TriggerHitFlash()
        {
            EnsureInitialized();
            if (!isActiveAndEnabled) return;

            if (activeRoutine != null)
            {
                StopCoroutine(activeRoutine);
                activeRoutine = null;
            }
            activeRoutine = StartCoroutine(HitRimRoutine());
        }

        public void ApplyImmediateState(float flashAmount, float rimIntensity)
        {
            EnsureInitialized();
            currentFlashAmount = Mathf.Clamp01(flashAmount);
            currentRimIntensity = Mathf.Max(0f, rimIntensity);

            if (targetRenderers == null) return;
            for (int i = 0; i < targetRenderers.Length; i++)
            {
                Renderer r = targetRenderers[i];
                if (r == null) continue;
                r.GetPropertyBlock(propBlock);
                propBlock.SetColor(FlashColorId, flashColor);
                propBlock.SetFloat(FlashAmountId, currentFlashAmount);
                propBlock.SetColor(RimColorId, rimColor);
                propBlock.SetFloat(RimPowerId, rimPower);
                propBlock.SetFloat(RimIntensityId, currentRimIntensity);
                r.SetPropertyBlock(propBlock);
            }
        }

        public void ResetVisuals()
        {
            EnsureInitialized();
            currentFlashAmount = 0f;
            currentRimIntensity = 0f;
            if (targetRenderers == null) return;
            for (int i = 0; i < targetRenderers.Length; i++)
            {
                Renderer r = targetRenderers[i];
                if (r == null) continue;
                r.SetPropertyBlock(null);
            }
        }

        private IEnumerator HitRimRoutine()
        {
            isFlashing = true;

            float p1Dur = Mathf.Max(0.01f, peakDuration);
            float elapsed = 0f;
            while (elapsed < p1Dur)
            {
                float t = Mathf.Clamp01(elapsed / p1Dur);
                float flash = Mathf.Lerp(peakFlashAmount, peakFlashAmount * 0.9f, t);
                float rim = Mathf.Lerp(peakRimIntensity, rimPeakIntensity * 0.65f, t);
                ApplyImmediateState(flash, rim);
                yield return null;
                elapsed += useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;
            }

            float p2Dur = Mathf.Max(0.02f, rimFadeDuration);
            elapsed = 0f;
            while (elapsed < p2Dur)
            {
                float t = Mathf.Clamp01(elapsed / p2Dur);
                float flashDrop = Mathf.Clamp01(1f - t * 3.2f);
                float flash = peakFlashAmount * flashDrop * flashDrop;
                float easeOut = 1f - Mathf.Pow(t, 1.85f);
                float rim = rimPeakIntensity * easeOut;
                ApplyImmediateState(flash, rim);
                yield return null;
                elapsed += useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;
            }

            ResetVisuals();
            isFlashing = false;
            activeRoutine = null;
        }
    }
}
