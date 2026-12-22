using System.Collections;
using UnityEngine;

namespace HUMAN.VFX
{
    public class RealisticExplosionVFXController : MonoBehaviour
    {
        [Header("Particle Layers")]
        [SerializeField] private ParticleSystem coreFlashPS;
        [SerializeField] private ParticleSystem fireballPS;
        [SerializeField] private ParticleSystem smokePS;
        [SerializeField] private ParticleSystem shockwavePS;
        [SerializeField] private ParticleSystem groundDustPS;
        [SerializeField] private ParticleSystem sparksPS;
        [SerializeField] private ParticleSystem debrisPS;

        [Header("Dynamic Light")]
        [SerializeField] private Light explosionLight;
        [SerializeField] private float lightPeakIntensity = 11.5f;
        [SerializeField] private float lightPeakRange = 7.5f;
        [SerializeField] private float lightRampUpDuration = 0.035f;
        [SerializeField] private float lightFadeDuration = 0.48f;

        [Header("Ground Detection & Scorch")]
        [SerializeField] private float groundCheckDistance = 2.2f;
        [SerializeField] private Transform groundScorchTransform;
        [SerializeField] private Renderer groundScorchRenderer;
        [SerializeField] private float scorchHoldDuration = 1.4f;
        [SerializeField] private float scorchFadeDuration = 1.1f;

        [Header("Scale & Lifetime")]
        [SerializeField] private float baseScale = 1.0f;
        [SerializeField] private float playerTriggeredScaleMultiplier = 1.22f;
        [SerializeField] private float totalLifetime = 2.8f;

        private static int activeLightCount;
        private bool lightSlotClaimed;
        private bool hasGroundContact;
        private MaterialPropertyBlock scorchBlock;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        public bool HasGroundContact => hasGroundContact;
        public float BaseScale => baseScale;
        public float PlayerTriggeredScaleMultiplier => playerTriggeredScaleMultiplier;
        public float TotalLifetime => totalLifetime;

        public void ConfigureReferences(
            ParticleSystem flash,
            ParticleSystem fireball,
            ParticleSystem smoke,
            ParticleSystem shockwave,
            ParticleSystem dust,
            ParticleSystem sparks,
            ParticleSystem debris,
            Light lightRef,
            Transform scorchTf,
            Renderer scorchRend)
        {
            coreFlashPS = flash;
            fireballPS = fireball;
            smokePS = smoke;
            shockwavePS = shockwave;
            groundDustPS = dust;
            sparksPS = sparks;
            debrisPS = debris;
            explosionLight = lightRef;
            groundScorchTransform = scorchTf;
            groundScorchRenderer = scorchRend;
        }

        public void PlayExplosion(bool isPlayerTriggered)
        {
            Vector3 p = transform.position;
            p.z = 0f;
            transform.position = p;

            float scale = baseScale * (isPlayerTriggered ? playerTriggeredScaleMultiplier : 1f);
            transform.localScale = Vector3.one * scale;

            hasGroundContact = CheckGround(out Vector3 groundPoint, out Vector3 groundNormal);

            PlayPS(coreFlashPS);
            PlayPS(fireballPS);
            PlayPS(smokePS);
            PlayPS(shockwavePS);
            PlayPS(sparksPS);
            PlayPS(debrisPS);

            if (groundDustPS != null)
            {
                if (hasGroundContact)
                {
                    groundDustPS.transform.position = groundPoint + groundNormal * 0.06f;
                    groundDustPS.transform.rotation = Quaternion.FromToRotation(Vector3.up, groundNormal);
                    PlayPS(groundDustPS);
                }
                else
                {
                    groundDustPS.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                }
            }

            if (groundScorchTransform != null)
            {
                if (hasGroundContact)
                {
                    groundScorchTransform.gameObject.SetActive(true);
                    groundScorchTransform.position = groundPoint + groundNormal * 0.025f;
                    groundScorchTransform.rotation = Quaternion.FromToRotation(Vector3.up, groundNormal) * Quaternion.Euler(90f, 0f, 0f);
                    StartCoroutine(FadeScorchRoutine());
                }
                else
                {
                    groundScorchTransform.gameObject.SetActive(false);
                }
            }

            if (explosionLight != null)
            {
                StartCoroutine(AnimateLightRoutine(isPlayerTriggered));
            }

            Destroy(gameObject, Mathf.Max(2.2f, totalLifetime));
        }

        private void OnDestroy()
        {
            ReleaseLightSlot();
        }

        private void ReleaseLightSlot()
        {
            if (lightSlotClaimed)
            {
                lightSlotClaimed = false;
                activeLightCount = Mathf.Max(0, activeLightCount - 1);
            }
        }

        private bool CheckGround(out Vector3 hitPoint, out Vector3 hitNormal)
        {
            hitPoint = transform.position;
            hitNormal = Vector3.up;
            Vector3 origin = new Vector3(transform.position.x, transform.position.y + 0.25f, 0f);
            RaycastHit[] hits = Physics.RaycastAll(origin, Vector3.down, groundCheckDistance + 0.25f, ~0, QueryTriggerInteraction.Ignore);
            float bestDist = float.MaxValue;
            bool found = false;

            for (int i = 0; i < hits.Length; i++)
            {
                Collider col = hits[i].collider;
                if (col == null) continue;
                GameObject rootObj = col.transform.root != null ? col.transform.root.gameObject : col.gameObject;
                if (rootObj.CompareTag("Player")) continue;
                if (col.GetComponentInParent<HUMAN.Core.IDamageable>() != null) continue;
                if (hits[i].normal.y < 0.45f) continue;

                if (hits[i].distance < bestDist)
                {
                    bestDist = hits[i].distance;
                    hitPoint = new Vector3(hits[i].point.x, hits[i].point.y, 0f);
                    hitNormal = hits[i].normal;
                    found = true;
                }
            }
            return found;
        }

        private void PlayPS(ParticleSystem ps)
        {
            if (ps == null) return;
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ps.Play();
        }

        private IEnumerator AnimateLightRoutine(bool isPlayerTriggered)
        {
            activeLightCount++;
            lightSlotClaimed = true;
            float overlapDamp = 1f / Mathf.Sqrt(Mathf.Max(1, activeLightCount));
            float peak = lightPeakIntensity * (isPlayerTriggered ? 1.12f : 1.0f) * overlapDamp;

            explosionLight.enabled = true;
            explosionLight.shadows = LightShadows.None;
            explosionLight.range = lightPeakRange * (isPlayerTriggered ? 1.15f : 1.0f);
            explosionLight.color = new Color(1.0f, 0.56f, 0.16f, 1f);

            float ramp = Mathf.Max(0.01f, lightRampUpDuration);
            float elapsed = 0f;
            while (elapsed < ramp)
            {
                float t = Mathf.Clamp01(elapsed / ramp);
                explosionLight.intensity = Mathf.Lerp(0f, peak, t);
                yield return null;
                elapsed += Time.deltaTime;
            }

            float fade = Mathf.Max(0.05f, lightFadeDuration);
            elapsed = 0f;
            while (elapsed < fade)
            {
                float t = Mathf.Clamp01(elapsed / fade);
                float ease = (1f - t) * (1f - t);
                explosionLight.intensity = peak * ease;
                explosionLight.color = Color.Lerp(new Color(1.0f, 0.56f, 0.16f, 1f), new Color(0.85f, 0.22f, 0.04f, 1f), t);
                yield return null;
                elapsed += Time.deltaTime;
            }

            explosionLight.intensity = 0f;
            explosionLight.enabled = false;
            ReleaseLightSlot();
        }

        private IEnumerator FadeScorchRoutine()
        {
            if (groundScorchRenderer == null) yield break;
            if (scorchBlock == null) scorchBlock = new MaterialPropertyBlock();

            float hold = Mathf.Max(0.1f, scorchHoldDuration);
            yield return new WaitForSeconds(hold);

            float fade = Mathf.Max(0.1f, scorchFadeDuration);
            float elapsed = 0f;
            while (elapsed < fade)
            {
                float t = Mathf.Clamp01(elapsed / fade);
                Color c = new Color(0.06f, 0.05f, 0.05f, Mathf.Lerp(0.75f, 0f, t));
                groundScorchRenderer.GetPropertyBlock(scorchBlock);
                scorchBlock.SetColor(BaseColorId, c);
                scorchBlock.SetColor(ColorId, c);
                groundScorchRenderer.SetPropertyBlock(scorchBlock);
                yield return null;
                elapsed += Time.deltaTime;
            }

            if (groundScorchTransform != null)
            {
                groundScorchTransform.gameObject.SetActive(false);
            }
        }
    }
}
