using UnityEngine;

namespace HUMAN.Enemies.Common
{
    public enum EnemyRigPose
    {
        Idle,
        Move,
        Rush,
        Telegraph,
        Staggered
    }

    public class EnemyProceduralRig : MonoBehaviour
    {
        [SerializeField] private Transform visualRoot;
        [SerializeField] private Transform legLeft;
        [SerializeField] private Transform legRight;
        [SerializeField] private Transform accentTransform;
        [SerializeField] private Renderer[] flashRenderers;
        [SerializeField] private bool isHovering = false;
        [SerializeField] private float spinSpeed = 0f;

        private Rigidbody rb;
        private UnpushableKinematicMotor25D kinematicMotor;
        private bool hasHumanoidAnimator = false;
        private EnemyRigPose currentPose = EnemyRigPose.Idle;
        private float hitFlashTimer = 0f;
        private float recoilAmount = 0f;
        private float telegraphIntensity = 0f;
        private float walkCycle = 0f;
        private Vector3 baseVisualLocalPos;
        private Vector3 baseVisualLocalScale = Vector3.one;
        private bool cachedBase = false;
        private MaterialPropertyBlock flashBlock;

        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        public void Configure(Transform visRoot, Transform lLeg, Transform rLeg, Transform accent, Renderer[] renderers, bool hover, float accentSpinSpeed)
        {
            visualRoot = visRoot;
            legLeft = lLeg;
            legRight = rLeg;
            accentTransform = accent;
            flashRenderers = renderers;
            isHovering = hover;
            spinSpeed = accentSpinSpeed;
            EnsureInitialized();
        }

        public void EnsureInitialized()
        {
            if (rb == null) rb = GetComponent<Rigidbody>();
            if (kinematicMotor == null) kinematicMotor = GetComponent<UnpushableKinematicMotor25D>();
            if (visualRoot == null) visualRoot = transform.Find("Visuals");
            if (visualRoot != null && !cachedBase)
            {
                baseVisualLocalPos = visualRoot.localPosition;
                baseVisualLocalScale = visualRoot.localScale;
                cachedBase = true;
            }
            Animator anim = GetComponentInChildren<Animator>(true);
            hasHumanoidAnimator = anim != null && anim.avatar != null && anim.avatar.isHuman;
            if (flashBlock == null) flashBlock = new MaterialPropertyBlock();
            if (flashRenderers == null || flashRenderers.Length == 0)
            {
                flashRenderers = GetComponentsInChildren<MeshRenderer>(true);
            }
        }

        private void Awake()
        {
            EnsureInitialized();
        }

        public void SetPose(EnemyRigPose pose, float telegraph01 = 0f)
        {
            currentPose = pose;
            telegraphIntensity = Mathf.Clamp01(telegraph01);
        }

        public void TriggerHitFlash()
        {
            recoilAmount = Mathf.Max(recoilAmount, 0.22f);
            HUMAN.Midas.MidasHitRimFlashController midasFlash = GetComponent<HUMAN.Midas.MidasHitRimFlashController>();
            if (midasFlash != null)
            {
                midasFlash.TriggerHitFlash();
                return;
            }
            hitFlashTimer = 0.11f;
        }

        public void TriggerRecoil(float strength = 0.35f)
        {
            recoilAmount = Mathf.Max(recoilAmount, Mathf.Clamp(strength, 0.1f, 0.8f));
        }

        private void LateUpdate()
        {
            if (visualRoot == null) return;
            if (!cachedBase) EnsureInitialized();

            float dt = Time.deltaTime;
            float t = Time.time;
            float speedX = kinematicMotor != null ? Mathf.Abs(kinematicMotor.CurrentVelocityX) : (rb != null && !rb.isKinematic ? Mathf.Abs(rb.linearVelocity.x) : 0f);

            recoilAmount = Mathf.MoveTowards(recoilAmount, 0f, dt * 3.8f);

            Vector3 targetPos = baseVisualLocalPos;
            Vector3 targetEuler = Vector3.zero;
            Vector3 targetScale = baseVisualLocalScale;

            if (hasHumanoidAnimator)
            {
                switch (currentPose)
                {
                    case EnemyRigPose.Telegraph:
                        float hShudder = Mathf.Sin(t * 42f) * 0.012f * telegraphIntensity;
                        targetPos.z -= 0.06f * telegraphIntensity;
                        targetPos.x += hShudder;
                        break;

                    case EnemyRigPose.Staggered:
                        targetEuler.z = Mathf.Cos(t * 24f) * 8f;
                        targetPos.x += Mathf.Sin(t * 30f) * 0.025f;
                        break;
                }

                if (recoilAmount > 0.001f)
                {
                    targetPos.z -= recoilAmount * 0.16f;
                }

                visualRoot.localPosition = Vector3.Lerp(visualRoot.localPosition, targetPos, dt * 16f);
                visualRoot.localRotation = Quaternion.Slerp(visualRoot.localRotation, Quaternion.Euler(targetEuler), dt * 16f);
                visualRoot.localScale = baseVisualLocalScale;

                if (accentTransform != null && Mathf.Abs(spinSpeed) > 0.1f)
                {
                    float mult = currentPose == EnemyRigPose.Telegraph ? 2.8f : 1.0f;
                    accentTransform.Rotate(0f, spinSpeed * mult * dt, 0f, Space.Self);
                }

                UpdateHitFlash(dt);
                return;
            }

            switch (currentPose)
            {
                case EnemyRigPose.Idle:
                    if (isHovering)
                    {
                        targetPos.y += Mathf.Sin(t * 3.8f) * 0.08f;
                        targetEuler.z = Mathf.Sin(t * 2.2f) * 4.5f;
                    }
                    else
                    {
                        float breathe = 1f + Mathf.Sin(t * 3.2f) * 0.025f;
                        targetScale = new Vector3(baseVisualLocalScale.x, baseVisualLocalScale.y * breathe, baseVisualLocalScale.z);
                    }
                    break;

                case EnemyRigPose.Move:
                case EnemyRigPose.Rush:
                    float cycleSpeed = currentPose == EnemyRigPose.Rush ? 18f : 10f;
                    walkCycle += dt * Mathf.Max(3f, speedX * 2.2f + cycleSpeed * 0.3f);
                    float strideAmp = currentPose == EnemyRigPose.Rush ? 34f : 20f;
                    targetPos.y += Mathf.Abs(Mathf.Sin(walkCycle)) * (currentPose == EnemyRigPose.Rush ? 0.12f : 0.06f);
                    targetEuler.x = currentPose == EnemyRigPose.Rush ? 16f : 7f;
                    targetEuler.z = Mathf.Sin(walkCycle) * (currentPose == EnemyRigPose.Rush ? 7f : 3.5f);
                    if (legLeft != null) legLeft.localRotation = Quaternion.Euler(Mathf.Sin(walkCycle) * strideAmp, 0f, 0f);
                    if (legRight != null) legRight.localRotation = Quaternion.Euler(-Mathf.Sin(walkCycle) * strideAmp, 0f, 0f);
                    break;

                case EnemyRigPose.Telegraph:
                    float shudder = Mathf.Sin(t * 52f) * 0.03f * telegraphIntensity;
                    targetPos.z -= 0.14f * telegraphIntensity;
                    targetPos.x += shudder;
                    targetEuler.x = -12f * telegraphIntensity;
                    float squash = 1f + 0.06f * telegraphIntensity;
                    targetScale = new Vector3(baseVisualLocalScale.x * squash, baseVisualLocalScale.y * (1f - 0.04f * telegraphIntensity), baseVisualLocalScale.z * squash);
                    break;

                case EnemyRigPose.Staggered:
                    targetEuler.x = Mathf.Sin(t * 26f) * 16f;
                    targetEuler.z = Mathf.Cos(t * 32f) * 20f;
                    targetPos.x += Mathf.Sin(t * 40f) * 0.05f;
                    break;
            }

            if (currentPose != EnemyRigPose.Move && currentPose != EnemyRigPose.Rush)
            {
                if (legLeft != null) legLeft.localRotation = Quaternion.Slerp(legLeft.localRotation, Quaternion.identity, dt * 12f);
                if (legRight != null) legRight.localRotation = Quaternion.Slerp(legRight.localRotation, Quaternion.identity, dt * 12f);
            }

            if (recoilAmount > 0.001f)
            {
                targetPos.z -= recoilAmount * 0.35f;
                targetEuler.x -= recoilAmount * 22f;
            }

            visualRoot.localPosition = Vector3.Lerp(visualRoot.localPosition, targetPos, dt * 16f);
            visualRoot.localRotation = Quaternion.Slerp(visualRoot.localRotation, Quaternion.Euler(targetEuler), dt * 16f);
            visualRoot.localScale = Vector3.Lerp(visualRoot.localScale, targetScale, dt * 14f);

            if (accentTransform != null && Mathf.Abs(spinSpeed) > 0.1f)
            {
                float mult = currentPose == EnemyRigPose.Telegraph ? 2.8f : 1.0f;
                accentTransform.Rotate(0f, spinSpeed * mult * dt, 0f, Space.Self);
            }

            UpdateHitFlash(dt);
        }

        private void UpdateHitFlash(float dt)
        {
            if (hitFlashTimer <= 0f) return;
            hitFlashTimer = Mathf.Max(0f, hitFlashTimer - dt);
            if (flashRenderers == null || flashBlock == null) return;

            bool flashing = hitFlashTimer > 0f;
            Color emCol = flashing ? new Color(1.0f, 0.85f, 0.75f, 1f) * 3.2f : Color.black;

            for (int i = 0; i < flashRenderers.Length; i++)
            {
                Renderer r = flashRenderers[i];
                if (r == null) continue;
                r.GetPropertyBlock(flashBlock);
                flashBlock.SetColor(EmissionColorId, emCol);
                r.SetPropertyBlock(flashBlock);
            }
        }

        public static void SpawnDeathBurst(Vector3 center, Color primaryColor, Color secondaryColor)
        {
            GameObject vfx = new GameObject("EnemyDeathBurstVFX");
            vfx.transform.position = center;

            ParticleSystem ps = vfx.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.duration = 0.45f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.22f, 0.48f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(3.5f, 9.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.10f, 0.28f);
            main.startColor = new ParticleSystem.MinMaxGradient(primaryColor, secondaryColor);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = 0.5f;

            var em = ps.emission;
            em.enabled = true;
            em.rateOverTime = 0f;
            em.SetBursts(new ParticleSystem.Burst[] { new ParticleSystem.Burst(0f, 28) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.35f;

            var psr = vfx.GetComponent<ParticleSystemRenderer>();
            if (psr != null)
            {
                Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
                psr.sharedMaterial = new Material(sh);
                psr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            Light flash = vfx.AddComponent<Light>();
            flash.type = LightType.Point;
            flash.color = primaryColor;
            flash.range = 4.5f;
            flash.intensity = 9.0f;

            ps.Play();
            Destroy(vfx, 0.9f);
        }
    }
}
