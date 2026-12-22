using UnityEngine;
using HUMAN.Core;
using HUMAN.Combat;

namespace HUMAN.Enemies.Grenadier
{
    public class GrenadierCapsule : MonoBehaviour
    {
        public enum CapsulePhase
        {
            Bouncing,
            VacuumPull,
            Detonated
        }

        public const float DefaultGravity = 19.6f;
        public const float DefaultCapsuleRadius = 0.22f;
        public const float DefaultBounceRestitution = 0.74f;
        public const float DefaultLinearDamping = 0f;
        public const float DefaultSettleDelay = 0.28f;

        private GameObject ownerRoot;
        private Vector3 velocity;
        private float gravity = DefaultGravity;
        private float zLock = 0f;
        private int bouncesRemaining = 2;
        private float bounceRestitution = DefaultBounceRestitution;
        private float linearDamping = DefaultLinearDamping;
        private float settleDelayAfterLastBounce = DefaultSettleDelay;
        private float settleTimer = 0f;
        private float vacuumDuration = 0.55f;
        private float vacuumTimer = 0f;
        private float pullRadius = 6.2f;
        private float pullStrength = 14.5f;
        private float explosionRadius = 3.8f;
        private float explosionDamage = 18f;
        private float capsuleRadius = DefaultCapsuleRadius;
        private float maxFlightTime = 6.0f;
        private float flightElapsed = 0f;
        private CapsulePhase phase = CapsulePhase.Bouncing;
        private int bounceCountActual = 0;
        private Vector3 firstBouncePointActual = Vector3.zero;
        private bool hasBounced = false;

        private Renderer orbRenderer;
        private LineRenderer vacuumRing;
        private Light capsuleLight;
        private MaterialPropertyBlock propBlock;

        private static Mesh sharedSphereMesh;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        public CapsulePhase CurrentPhase => phase;
        public int BouncesRemaining => bouncesRemaining;
        public int BounceCountActual => bounceCountActual;
        public bool HasBounced => hasBounced;
        public Vector3 FirstBouncePointActual => firstBouncePointActual;
        public float ExplosionRadius => explosionRadius;

        public static GrenadierCapsule Spawn(
            Vector3 origin,
            Vector3 initialVelocity,
            GameObject owner,
            float zPlane,
            int maxBounces,
            float vacuumTime,
            float radiusPull,
            float damageExplosion,
            float restitution = DefaultBounceRestitution,
            float damping = DefaultLinearDamping)
        {
            GameObject go = new GameObject("GrenadierCapsule");
            go.transform.position = new Vector3(origin.x, origin.y, zPlane);

            SphereCollider col = go.AddComponent<SphereCollider>();
            col.isTrigger = true;
            col.radius = DefaultCapsuleRadius;

            Rigidbody rb = go.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.useGravity = false;

            GrenadierCapsule cap = go.AddComponent<GrenadierCapsule>();
            cap.Initialize(initialVelocity, owner, zPlane, maxBounces, vacuumTime, radiusPull, damageExplosion, restitution, damping);
            return cap;
        }

        private void Initialize(
            Vector3 initialVelocity,
            GameObject owner,
            float zPlane,
            int maxBounces,
            float vacuumTime,
            float radiusPull,
            float damageExplosion,
            float restitution,
            float damping)
        {
            ownerRoot = owner;
            zLock = zPlane;
            velocity = new Vector3(initialVelocity.x, initialVelocity.y, 0f);
            bouncesRemaining = Mathf.Max(0, maxBounces);
            bounceRestitution = Mathf.Clamp(restitution, 0.45f, 0.92f);
            linearDamping = Mathf.Max(0f, damping);
            vacuumDuration = Mathf.Max(0.25f, vacuumTime);
            pullRadius = Mathf.Max(1.5f, radiusPull);
            explosionRadius = Mathf.Clamp(pullRadius * 0.65f, 3.0f, 4.2f);
            explosionDamage = Mathf.Max(1f, damageExplosion);
            propBlock = new MaterialPropertyBlock();

            BuildVisuals();
            Destroy(gameObject, maxFlightTime + vacuumDuration + 1.5f);
        }

        private void BuildVisuals()
        {
            Color baseCol = new Color(0.75f, 0.22f, 1.0f, 1f);

            GameObject orb = new GameObject("CapsuleCore");
            orb.transform.SetParent(transform, false);
            orb.transform.localScale = Vector3.one * 0.42f;

            MeshFilter mf = orb.AddComponent<MeshFilter>();
            mf.sharedMesh = GetSharedSphereMesh();

            MeshRenderer mr = orb.AddComponent<MeshRenderer>();
            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material mat = new Material(sh);
            mat.color = baseCol;
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            orbRenderer = mr;

            GameObject ringObj = new GameObject("VacuumRing");
            ringObj.transform.SetParent(transform, false);
            vacuumRing = ringObj.AddComponent<LineRenderer>();
            vacuumRing.useWorldSpace = false;
            vacuumRing.loop = true;
            vacuumRing.startWidth = 0.06f;
            vacuumRing.endWidth = 0.06f;
            vacuumRing.material = new Material(Shader.Find("Sprites/Default"));
            vacuumRing.startColor = new Color(0.72f, 0.32f, 1.0f, 0.9f);
            vacuumRing.endColor = new Color(0.32f, 0.85f, 1.0f, 0.9f);
            int segs = 32;
            vacuumRing.positionCount = segs;
            for (int i = 0; i < segs; i++)
            {
                float a = (i / (float)segs) * Mathf.PI * 2f;
                vacuumRing.SetPosition(i, new Vector3(Mathf.Cos(a) * pullRadius, Mathf.Sin(a) * pullRadius, 0f));
            }
            vacuumRing.enabled = false;

            capsuleLight = gameObject.AddComponent<Light>();
            capsuleLight.type = LightType.Point;
            capsuleLight.color = baseCol;
            capsuleLight.range = 4.0f;
            capsuleLight.intensity = 3.5f;

            ApplyGlow(baseCol, 2.5f);
        }

        private void ApplyGlow(Color c, float emission)
        {
            if (orbRenderer != null && propBlock != null)
            {
                orbRenderer.GetPropertyBlock(propBlock);
                propBlock.SetColor(BaseColorId, c);
                propBlock.SetColor(ColorId, c);
                propBlock.SetColor(EmissionColorId, c * emission);
                orbRenderer.SetPropertyBlock(propBlock);
            }
            if (capsuleLight != null) capsuleLight.color = c;
        }

        private void FixedUpdate()
        {
            if (phase == CapsulePhase.Detonated) return;

            float dt = Time.fixedDeltaTime;

            if (phase == CapsulePhase.Bouncing)
            {
                flightElapsed += dt;
                velocity.y -= gravity * dt;
                if (linearDamping > 0.0001f)
                {
                    velocity *= Mathf.Clamp01(1f - linearDamping * dt);
                }
                Vector3 step = velocity * dt;
                float dist = step.magnitude;

                if (CheckDirectPlayerTouch(transform.position, step, dist))
                {
                    Detonate();
                    return;
                }

                if (dist > 0.0001f)
                {
                    Vector3 dir = step / dist;
                    RaycastHit[] hits = Physics.SphereCastAll(transform.position, capsuleRadius, dir, dist + 0.03f, ~0, QueryTriggerInteraction.Ignore);
                    if (hits != null && hits.Length > 0)
                    {
                        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
                        for (int i = 0; i < hits.Length; i++)
                        {
                            Collider col = hits[i].collider;
                            if (IsIgnoredEnvironmentCollider(col)) continue;

                            Vector3 hitPt = hits[i].point != Vector3.zero ? hits[i].point : transform.position;
                            Vector3 norm = hits[i].normal.sqrMagnitude > 0.0001f ? hits[i].normal.normalized : Vector3.up;
                            norm.z = 0f;
                            if (norm.sqrMagnitude < 0.0001f) norm = Vector3.up;
                            norm.Normalize();

                            transform.position = new Vector3(hitPt.x + norm.x * (capsuleRadius + 0.02f), hitPt.y + norm.y * (capsuleRadius + 0.02f), zLock);

                            if (bouncesRemaining > 0)
                            {
                                bouncesRemaining--;
                                bounceCountActual++;
                                if (!hasBounced)
                                {
                                    hasBounced = true;
                                    firstBouncePointActual = hitPt;
                                }
                                velocity = Vector3.Reflect(velocity, norm) * bounceRestitution;
                                velocity.z = 0f;
                                if (velocity.magnitude < 3.0f && norm.y > 0.5f)
                                {
                                    velocity = new Vector3(Mathf.Sign(velocity.x) * 3.8f, 4.5f, 0f);
                                }
                                if (CombatFeedbackController.HasInstance)
                                {
                                    CombatFeedbackController.Instance.SpawnImpactSparks(hitPt, norm);
                                }
                                if (bouncesRemaining == 0)
                                {
                                    settleTimer = settleDelayAfterLastBounce;
                                }
                                return;
                            }
                            else
                            {
                                BeginVacuumPhase();
                                return;
                            }
                        }
                    }
                }

                Vector3 nextPos = transform.position + step;
                nextPos.z = zLock;
                transform.position = nextPos;

                if (bouncesRemaining == 0)
                {
                    settleTimer -= dt;
                    if (settleTimer <= 0f)
                    {
                        BeginVacuumPhase();
                        return;
                    }
                }

                if (flightElapsed >= maxFlightTime)
                {
                    BeginVacuumPhase();
                }
            }
            else if (phase == CapsulePhase.VacuumPull)
            {
                vacuumTimer -= dt;
                float progress = 1f - Mathf.Clamp01(vacuumTimer / vacuumDuration);

                ApplyVacuumPull(dt);
                UpdateVacuumVisuals(progress);

                if (vacuumTimer <= 0f)
                {
                    Detonate();
                }
            }
        }

        private bool CheckDirectPlayerTouch(Vector3 origin, Vector3 step, float dist)
        {
            Vector3 dir = dist > 0.0001f ? (step / dist) : Vector3.down;
            RaycastHit[] hits = Physics.SphereCastAll(origin, capsuleRadius + 0.14f, dir, dist + 0.05f, ~0, QueryTriggerInteraction.Collide);
            for (int i = 0; i < hits.Length; i++)
            {
                Collider col = hits[i].collider;
                if (col == null) continue;
                if (col.transform.root != null && col.transform.root.CompareTag("Player"))
                {
                    return true;
                }
            }
            return false;
        }

        private void OnTriggerEnter(Collider other)
        {
            if (phase == CapsulePhase.Bouncing && other != null && other.transform.root != null && other.transform.root.CompareTag("Player"))
            {
                Detonate();
            }
        }

        private void BeginVacuumPhase()
        {
            if (phase != CapsulePhase.Bouncing) return;
            phase = CapsulePhase.VacuumPull;
            vacuumTimer = vacuumDuration;
            velocity = Vector3.zero;
            if (vacuumRing != null) vacuumRing.enabled = true;
            ApplyGlow(new Color(0.45f, 0.85f, 1.0f, 1f), 4.0f);
        }

        private void ApplyVacuumPull(float dt)
        {
            GameObject player = GameObject.FindGameObjectWithTag("Player");
            if (player == null) return;

            Vector3 pCenter = player.transform.position + Vector3.up * 0.9f;
            Vector3 toCap = transform.position - pCenter;
            toCap.z = 0f;
            float dist = toCap.magnitude;
            if (dist > pullRadius || dist < 0.25f) return;

            float falloff = 1f - (dist / pullRadius) * 0.30f;
            Vector3 pullDelta = (toCap / dist) * (pullStrength * falloff * dt);
            pullDelta.z = 0f;

            CharacterController cc = player.GetComponent<CharacterController>();
            if (cc != null && cc.enabled)
            {
                cc.Move(pullDelta);
            }
            else
            {
                player.transform.position += pullDelta;
            }
        }

        private void UpdateVacuumVisuals(float progress)
        {
            if (vacuumRing != null)
            {
                float shrink = Mathf.Lerp(1.0f, 0.28f, progress);
                vacuumRing.transform.localScale = new Vector3(shrink, shrink, 1f);
                float w = Mathf.Lerp(0.05f, 0.14f, progress);
                vacuumRing.startWidth = w;
                vacuumRing.endWidth = w;
            }
            if (capsuleLight != null)
            {
                capsuleLight.intensity = Mathf.Lerp(3.5f, 9.0f, progress);
            }
            ApplyGlow(Color.Lerp(new Color(0.45f, 0.85f, 1.0f, 1f), new Color(1.0f, 0.25f, 0.55f, 1f), progress), Mathf.Lerp(3.0f, 6.0f, progress));
        }

        public void Detonate()
        {
            if (phase == CapsulePhase.Detonated) return;
            phase = CapsulePhase.Detonated;

            if (vacuumRing != null) vacuumRing.enabled = false;

            Vector3 center = new Vector3(transform.position.x, transform.position.y, zLock);
            Collider[] hits = Physics.OverlapSphere(center, explosionRadius, ~0, QueryTriggerInteraction.Collide);
            for (int i = 0; i < hits.Length; i++)
            {
                Collider col = hits[i];
                if (col == null) continue;
                if (col.transform.root == null || !col.transform.root.CompareTag("Player")) continue;

                IDamageable damageable = col.GetComponent<IDamageable>() ?? col.GetComponentInParent<IDamageable>();
                if (damageable != null && damageable.IsAlive)
                {
                    Vector3 push = col.transform.root.position - center;
                    push.z = 0f;
                    if (push.sqrMagnitude < 0.001f) push = Vector3.up;
                    push.Normalize();

                    DamageData dmg = new DamageData
                    {
                        Amount = explosionDamage,
                        PoiseDamage = 20f,
                        HitPoint = col.ClosestPoint(center),
                        HitDirection = push,
                        Instigator = ownerRoot != null ? ownerRoot : gameObject,
                        IsParryable = false,
                        OverrideKnockback = true,
                        KnockbackForce = 6.2f
                    };
                    damageable.TakeDamage(dmg);
                    break;
                }
            }

            SpawnBurstVFX(center);
            if (CombatFeedbackController.HasInstance)
            {
                CombatFeedbackController.Instance.TriggerPoiseBreakFeedback(center);
            }

            gameObject.SetActive(false);
            Destroy(gameObject);
        }

        private void SpawnBurstVFX(Vector3 center)
        {
            GameObject vfx = new GameObject("GrenadierBurstVFX");
            vfx.transform.position = center;

            ParticleSystem ps = vfx.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.duration = 0.45f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.22f, 0.45f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(5.0f, 11.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.36f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.85f, 0.35f, 1.0f, 1f),
                new Color(0.28f, 0.85f, 1.0f, 1f));
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var em = ps.emission;
            em.enabled = true;
            em.rateOverTime = 0f;
            em.SetBursts(new ParticleSystem.Burst[] { new ParticleSystem.Burst(0f, 32) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.3f;

            var psr = vfx.GetComponent<ParticleSystemRenderer>();
            if (psr != null)
            {
                Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
                psr.sharedMaterial = new Material(sh);
            }

            Light flash = vfx.AddComponent<Light>();
            flash.type = LightType.Point;
            flash.color = new Color(0.85f, 0.30f, 1.0f, 1f);
            flash.range = explosionRadius * 2.2f;
            flash.intensity = 12f;

            ps.Play();
            Destroy(vfx, 0.9f);
        }

        private bool IsIgnoredEnvironmentCollider(Collider col)
        {
            if (col == null || col.isTrigger) return true;
            if (col.transform.IsChildOf(transform)) return true;
            if (ownerRoot != null && col.transform.IsChildOf(ownerRoot.transform)) return true;
            if (col.transform.root != null && col.transform.root.CompareTag("Player")) return true;
            if (col.GetComponentInParent<IDamageable>() != null) return true;
            if (col.GetComponent<PlasmaBullet>() != null || col.GetComponentInParent<PlasmaBullet>() != null) return true;
            return false;
        }

        private static Mesh GetSharedSphereMesh()
        {
            if (sharedSphereMesh != null) return sharedSphereMesh;
            GameObject tmp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            MeshFilter mf = tmp.GetComponent<MeshFilter>();
            if (mf != null) sharedSphereMesh = mf.sharedMesh;
            tmp.SetActive(false);
            Destroy(tmp);
            return sharedSphereMesh;
        }
    }
}
