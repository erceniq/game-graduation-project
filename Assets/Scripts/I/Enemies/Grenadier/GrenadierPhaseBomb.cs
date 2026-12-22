using UnityEngine;
using HUMAN.Core;
using HUMAN.Combat;

namespace HUMAN.Enemies.Grenadier
{
    public class GrenadierPhaseBomb : MonoBehaviour
    {
        public const float DefaultGravity = 16.5f;
        public const float DefaultRadius = 0.22f;

        [SerializeField] private float gravity = DefaultGravity;
        [SerializeField] private float bombRadius = DefaultRadius;
        [SerializeField] private float explosionRadius = 3.1f;
        [SerializeField] private float explosionDamage = 16f;
        [SerializeField] private float fuseTime = 1.65f;
        [SerializeField] private bool stopOnVerticalWalls = true;
        [SerializeField] private Renderer coreRenderer;
        [SerializeField] private TrailRenderer phaseTrail;
        [SerializeField] private Light phaseLight;

        private GameObject ownerRoot;
        private Vector3 velocity;
        private Vector3 targetPoint;
        private float zLock = 0f;
        private float elapsed = 0f;
        private float activeFuseTime = 1.65f;
        private bool detonated = false;
        private bool passedApex = false;
        private int platformsPhasedCount = 0;
        private Collider lastPhasedPlatform;
        private MaterialPropertyBlock propBlock;

        private static Mesh sharedSphereMesh;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        public bool IsDetonated => detonated;
        public int PlatformsPhasedCount => platformsPhasedCount;

        public static GrenadierPhaseBomb Spawn(
            GrenadierPhaseBomb prefab,
            Vector3 origin,
            Vector3 initialVelocity,
            Vector3 intendedTarget,
            GameObject owner,
            float zPlane,
            float customFuseTime,
            float damage,
            float radiusExplosion)
        {
            GrenadierPhaseBomb bomb;
            if (prefab != null)
            {
                bomb = Instantiate(prefab, new Vector3(origin.x, origin.y, zPlane), Quaternion.identity);
            }
            else
            {
                GameObject go = new GameObject("GrenadierPhaseBomb");
                go.transform.position = new Vector3(origin.x, origin.y, zPlane);
                SphereCollider col = go.AddComponent<SphereCollider>();
                col.isTrigger = true;
                col.radius = DefaultRadius;
                Rigidbody rb = go.AddComponent<Rigidbody>();
                rb.isKinematic = true;
                rb.useGravity = false;
                bomb = go.AddComponent<GrenadierPhaseBomb>();
            }
            bomb.Initialize(initialVelocity, intendedTarget, owner, zPlane, customFuseTime, damage, radiusExplosion);
            return bomb;
        }

        public void Initialize(
            Vector3 initialVelocity,
            Vector3 intendedTarget,
            GameObject owner,
            float zPlane,
            float customFuseTime,
            float damage,
            float radiusExplosion)
        {
            ownerRoot = owner;
            zLock = zPlane;
            velocity = new Vector3(initialVelocity.x, initialVelocity.y, 0f);
            targetPoint = new Vector3(intendedTarget.x, intendedTarget.y, zPlane);
            activeFuseTime = Mathf.Clamp(customFuseTime, 0.55f, 2.40f);
            explosionDamage = Mathf.Max(1f, damage);
            explosionRadius = Mathf.Clamp(radiusExplosion, 2.0f, 4.2f);
            elapsed = 0f;
            detonated = false;
            passedApex = velocity.y <= 0f;
            platformsPhasedCount = 0;
            lastPhasedPlatform = null;
            propBlock = new MaterialPropertyBlock();

            EnsureVisuals();
            Destroy(gameObject, activeFuseTime + 1.2f);
        }

        private void EnsureVisuals()
        {
            Color cyanCore = new Color(0.12f, 0.92f, 1.0f, 1f);
            if (coreRenderer == null)
            {
                coreRenderer = GetComponentInChildren<Renderer>(true);
            }
            if (coreRenderer == null)
            {
                GameObject orb = new GameObject("PhaseCore");
                orb.transform.SetParent(transform, false);
                orb.transform.localScale = Vector3.one * 0.40f;
                orb.AddComponent<MeshFilter>().sharedMesh = GetSharedSphereMesh();
                MeshRenderer mr = orb.AddComponent<MeshRenderer>();
                Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Sprites/Default");
                Material mat = new Material(sh);
                mat.color = cyanCore;
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                coreRenderer = mr;
            }
            if (phaseTrail == null)
            {
                phaseTrail = GetComponent<TrailRenderer>();
                if (phaseTrail == null)
                {
                    phaseTrail = gameObject.AddComponent<TrailRenderer>();
                    phaseTrail.time = 0.28f;
                    phaseTrail.startWidth = 0.24f;
                    phaseTrail.endWidth = 0.02f;
                    phaseTrail.material = new Material(Shader.Find("Sprites/Default"));
                    phaseTrail.startColor = new Color(0.25f, 0.96f, 1.0f, 0.92f);
                    phaseTrail.endColor = new Color(0.08f, 0.65f, 1.0f, 0.0f);
                    phaseTrail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            }
            if (phaseLight == null)
            {
                phaseLight = GetComponent<Light>();
                if (phaseLight == null)
                {
                    phaseLight = gameObject.AddComponent<Light>();
                    phaseLight.type = LightType.Point;
                    phaseLight.color = cyanCore;
                    phaseLight.range = 4.2f;
                    phaseLight.intensity = 3.8f;
                }
            }
            ApplyGlow(cyanCore, 2.8f);
        }

        private void ApplyGlow(Color c, float emission)
        {
            if (coreRenderer != null && propBlock != null)
            {
                coreRenderer.GetPropertyBlock(propBlock);
                propBlock.SetColor(BaseColorId, c);
                propBlock.SetColor(ColorId, c);
                propBlock.SetColor(EmissionColorId, c * emission);
                coreRenderer.SetPropertyBlock(propBlock);
            }
            if (phaseLight != null) phaseLight.color = c;
        }

        private void FixedUpdate()
        {
            if (detonated) return;

            float dt = Time.fixedDeltaTime;
            elapsed += dt;
            velocity.y -= gravity * dt;
            if (velocity.y <= 0f) passedApex = true;

            Vector3 step = velocity * dt;
            float dist = step.magnitude;

            if (CheckPlayerTouch(transform.position, step, dist))
            {
                Detonate();
                return;
            }

            if (dist > 0.0001f)
            {
                Vector3 dir = step / dist;
                RaycastHit[] hits = Physics.SphereCastAll(transform.position, bombRadius, dir, dist + 0.03f, ~0, QueryTriggerInteraction.Ignore);
                if (hits != null && hits.Length > 0)
                {
                    System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
                    for (int i = 0; i < hits.Length; i++)
                    {
                        Collider col = hits[i].collider;
                        if (IsIgnoredCollider(col)) continue;

                        Vector3 n = hits[i].normal;
                        n.z = 0f;
                        if (n.sqrMagnitude > 0.0001f) n.Normalize();

                        if (IsOuterBoundaryWall(col, n))
                        {
                            transform.position = new Vector3(hits[i].point.x + n.x * bombRadius, hits[i].point.y + n.y * bombRadius, zLock);
                            Detonate();
                            return;
                        }

                        if (col != lastPhasedPlatform)
                        {
                            lastPhasedPlatform = col;
                            platformsPhasedCount++;
                        }
                    }
                }
            }

            Vector3 nextPos = transform.position + step;
            nextPos.z = zLock;
            transform.position = nextPos;

            float fuseProgress = Mathf.Clamp01(elapsed / Mathf.Max(0.1f, activeFuseTime));
            float pulse = 2.6f + Mathf.Sin(elapsed * 26f) * 1.1f + fuseProgress * 2.5f;
            ApplyGlow(Color.Lerp(new Color(0.12f, 0.92f, 1.0f, 1f), new Color(0.75f, 1.0f, 1.0f, 1f), fuseProgress * 0.65f), pulse);

            if (elapsed >= activeFuseTime)
            {
                Detonate();
                return;
            }

            if (passedApex && elapsed >= 0.25f)
            {
                float distToTarget = Vector2.Distance(transform.position, targetPoint);
                if (distToTarget <= 0.95f)
                {
                    Detonate();
                }
            }
        }

        private bool IsOuterBoundaryWall(Collider col, Vector3 normalXY)
        {
            if (!stopOnVerticalWalls || col == null) return false;
            bool isVerticalHit = Mathf.Abs(normalXY.x) > 0.72f && Mathf.Abs(normalXY.y) < 0.45f;
            if (!isVerticalHit) return false;
            Bounds b = col.bounds;
            return b.size.y >= 3.0f && b.size.y > b.size.x * 1.4f;
        }

        private bool CheckPlayerTouch(Vector3 origin, Vector3 step, float dist)
        {
            Vector3 dir = dist > 0.0001f ? (step / dist) : Vector3.down;
            RaycastHit[] hits = Physics.SphereCastAll(origin, bombRadius + 0.16f, dir, dist + 0.05f, ~0, QueryTriggerInteraction.Collide);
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
            if (detonated || other == null) return;
            if (other.transform.root != null && other.transform.root.CompareTag("Player"))
            {
                Detonate();
            }
        }

        public void Detonate()
        {
            if (detonated) return;
            detonated = true;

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
                        PoiseDamage = 18f,
                        HitPoint = col.ClosestPoint(center),
                        HitDirection = push,
                        Instigator = ownerRoot != null ? ownerRoot : gameObject,
                        IsParryable = false,
                        OverrideKnockback = true,
                        KnockbackForce = 5.4f
                    };
                    damageable.TakeDamage(dmg);
                    break;
                }
            }

            SpawnPhaseBurstVFX(center);
            if (CombatFeedbackController.HasInstance)
            {
                CombatFeedbackController.Instance.TriggerPoiseBreakFeedback(center);
            }

            gameObject.SetActive(false);
            Destroy(gameObject);
        }

        private void SpawnPhaseBurstVFX(Vector3 center)
        {
            GameObject vfx = new GameObject("GrenadierPhaseBurstVFX");
            vfx.transform.position = center;

            ParticleSystem ps = vfx.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.duration = 0.42f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.20f, 0.42f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(4.5f, 10.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.32f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.15f, 0.95f, 1.0f, 1f),
                new Color(0.75f, 1.0f, 1.0f, 1f));
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var em = ps.emission;
            em.enabled = true;
            em.rateOverTime = 0f;
            em.SetBursts(new ParticleSystem.Burst[] { new ParticleSystem.Burst(0f, 28) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.28f;

            var psr = vfx.GetComponent<ParticleSystemRenderer>();
            if (psr != null)
            {
                Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
                psr.sharedMaterial = new Material(sh);
            }

            Light flash = vfx.AddComponent<Light>();
            flash.type = LightType.Point;
            flash.color = new Color(0.15f, 0.95f, 1.0f, 1f);
            flash.range = explosionRadius * 2.1f;
            flash.intensity = 10f;

            ps.Play();
            Destroy(vfx, 0.85f);
        }

        private bool IsIgnoredCollider(Collider col)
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
