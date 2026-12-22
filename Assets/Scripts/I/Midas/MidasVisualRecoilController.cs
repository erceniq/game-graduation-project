using System.Collections;
using UnityEngine;

namespace HUMAN.Midas
{
    public class MidasVisualRecoilController : MonoBehaviour
    {
        [Header("Target Visual Hierarchy")]
        [SerializeField] private Transform targetVisual;

        [Header("Phase 1 - Recoil Kick")]
        [SerializeField] private float recoilKickDuration = 0.032f;
        [SerializeField] private float recoilDistance = 0.06f;

        [Header("Phase 2 - Micro-Jitter & Settle")]
        [SerializeField] private float settleDuration = 0.105f;
        [SerializeField] private float jitterAmplitude = 0.018f;
        [SerializeField] private float jitterFrequency = 48f;

        [Header("Constraints & Tuning")]
        [SerializeField] private float maxOffset = 0.085f;
        [SerializeField, Range(0f, 0.35f)] private float verticalFactor = 0.12f;
        [SerializeField] private bool useUnscaledTime = true;

        private Vector3 baseLocalPos;
        private bool hasCachedBase;
        private Coroutine activeRoutine;
        private Vector3 currentWorldOffset;
        private bool isRecoiling;

        public bool IsRecoiling => isRecoiling;
        public Vector3 CurrentWorldOffset => currentWorldOffset;
        public Vector3 BaseLocalPosition => baseLocalPos;
        public Transform TargetVisual => targetVisual;

        private void Awake()
        {
            EnsureInitialized();
        }

        private void OnDisable()
        {
            if (activeRoutine != null)
            {
                StopCoroutine(activeRoutine);
                activeRoutine = null;
            }
            isRecoiling = false;
            RestoreBasePosition();
        }

        public void EnsureInitialized()
        {
            if (targetVisual == null)
            {
                Transform vr = transform.Find("VisualRoot");
                if (vr != null)
                {
                    Transform pivot = vr.Find("VisualRecoilPivot");
                    targetVisual = pivot != null ? pivot : vr;
                }
                else
                {
                    targetVisual = transform.Find("EnemyModel");
                }
            }

            if (targetVisual != null && !hasCachedBase)
            {
                baseLocalPos = targetVisual.localPosition;
                hasCachedBase = true;
            }
        }

        public void SetTargetVisual(Transform visualTransform)
        {
            targetVisual = visualTransform;
            if (targetVisual != null)
            {
                baseLocalPos = targetVisual.localPosition;
                hasCachedBase = true;
            }
        }

        public void TriggerRecoil(Vector3 hitDirectionWorld)
        {
            EnsureInitialized();
            if (targetVisual == null || !isActiveAndEnabled) return;

            Vector3 dir = new Vector3(hitDirectionWorld.x, hitDirectionWorld.y * verticalFactor, 0f);
            dir.y = Mathf.Clamp(dir.y, -0.15f, 0.15f);
            if (dir.sqrMagnitude < 0.0001f)
            {
                dir = Vector3.right;
            }
            else
            {
                dir.Normalize();
            }

            if (activeRoutine != null)
            {
                StopCoroutine(activeRoutine);
                activeRoutine = null;
            }
            activeRoutine = StartCoroutine(RecoilJitterRoutine(dir));
        }

        public void TriggerRecoilFromPoint(Vector3 sourceWorldPos)
        {
            Vector3 dir = transform.position - sourceWorldPos;
            dir.z = 0f;
            TriggerRecoil(dir);
        }

        public void TriggerHitReaction(Vector3 hitDirectionWorld)
        {
            TriggerRecoil(hitDirectionWorld);
            MidasHitRimFlashController flash = GetComponent<MidasHitRimFlashController>();
            if (flash != null)
            {
                flash.TriggerHitFlash();
            }
        }

        [ContextMenu("Test Hit From Left (+X Recoil)")]
        public void TestHitFromLeft()
        {
            TriggerHitReaction(Vector3.right);
        }

        [ContextMenu("Test Hit From Right (-X Recoil)")]
        public void TestHitFromRight()
        {
            TriggerHitReaction(Vector3.left);
        }

        public void RestoreBasePosition()
        {
            currentWorldOffset = Vector3.zero;
            if (targetVisual != null && hasCachedBase)
            {
                targetVisual.localPosition = baseLocalPos;
            }
        }

        private void ApplyWorldOffset(Vector3 worldOffset)
        {
            worldOffset.z = 0f;
            if (worldOffset.magnitude > maxOffset)
            {
                worldOffset = worldOffset.normalized * maxOffset;
            }
            currentWorldOffset = worldOffset;

            if (targetVisual == null) return;
            Transform parent = targetVisual.parent;
            Vector3 localOffset = parent != null ? parent.InverseTransformVector(worldOffset) : worldOffset;
            targetVisual.localPosition = baseLocalPos + localOffset;
        }

        private IEnumerator RecoilJitterRoutine(Vector3 dirWorld)
        {
            isRecoiling = true;
            Vector3 perpWorld = new Vector3(-dirWorld.y, dirWorld.x, 0f);
            float kickDist = Mathf.Min(recoilDistance, maxOffset);

            float p1Dur = Mathf.Max(0.01f, recoilKickDuration);
            float elapsed = 0f;
            while (elapsed < p1Dur)
            {
                float t = Mathf.Clamp01(elapsed / p1Dur);
                float easeOut = 1f - (1f - t) * (1f - t);
                ApplyWorldOffset(dirWorld * (kickDist * easeOut));
                yield return null;
                elapsed += useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;
            }

            float p2Dur = Mathf.Max(0.02f, settleDuration);
            elapsed = 0f;
            float phaseSeed = Random.Range(0f, 6.283f);
            while (elapsed < p2Dur)
            {
                float t = Mathf.Clamp01(elapsed / p2Dur);
                float settleEase = 1f - Mathf.Pow(t, 1.75f);
                float decay = (1f - t) * (1f - t);
                float oscA = Mathf.Sin(elapsed * jitterFrequency * 6.283185f + phaseSeed);
                float oscB = Mathf.Cos(elapsed * jitterFrequency * 1.37f * 6.283185f + phaseSeed);

                Vector3 baseReturn = dirWorld * (kickDist * settleEase);
                Vector3 jitter = (dirWorld * oscA + perpWorld * (oscB * 0.45f)) * (jitterAmplitude * decay);
                ApplyWorldOffset(baseReturn + jitter);

                yield return null;
                elapsed += useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;
            }

            RestoreBasePosition();
            isRecoiling = false;
            activeRoutine = null;
        }
    }
}
