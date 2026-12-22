using UnityEngine;
using HUMAN.Core;
using HUMAN.Combat;
using HUMAN.Enemy;
using HUMAN.FlyerSwarm;

namespace HUMAN.Flyer
{
    public class FlyerPlasmaBolt : MonoBehaviour
    {
        private FlyerBrain ownerFlyer;
        private Vector3 travelDirection;
        private float speed = 16f;
        private float damage = 14f;
        private float poiseDamage = 12f;
        private float zLock = 0f;
        private float maxLifetime = 4.5f;
        private float reflectedSpeedMultiplier = 1.75f;
        private bool spawnHazardOnGround = false;
        private float hazardDuration = 3.5f;
        private float hazardRadius = 1.6f;
        private float hazardTickDamage = 6f;
        private GameObject hazardVfxPrefab;
        private bool isReflectedByPlayer = false;
        private bool isDespawning = false;
        private Renderer orbRenderer;
        private TrailRenderer trail;
        private Light boltLight;
        private MaterialPropertyBlock propBlock;

        private static Mesh sharedSphereMesh;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        public bool IsReflectedByPlayer => isReflectedByPlayer;
        public Vector3 TravelDirection => travelDirection;

        public static FlyerPlasmaBolt Spawn(
            Vector3 origin,
            Vector3 direction,
            FlyerBrain owner,
            float boltSpeed,
            float boltDamage,
            float boltPoise,
            bool isHazardShot,
            float hDuration,
            float hRadius,
            float hTickDamage,
            GameObject hVfxPrefab = null)
        {
            GameObject go = new GameObject(isHazardShot ? "FlyerHazardBolt" : "FlyerPlasmaBolt");
            float z = owner != null ? owner.ZPositionLock : origin.z;
            go.transform.position = new Vector3(origin.x, origin.y, z);

            SphereCollider col = go.AddComponent<SphereCollider>();
            col.isTrigger = true;
            col.radius = 0.24f;

            Rigidbody rb = go.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.useGravity = false;

            FlyerPlasmaBolt bolt = go.AddComponent<FlyerPlasmaBolt>();
            bolt.Initialize(direction, owner, z, boltSpeed, boltDamage, boltPoise, isHazardShot, hDuration, hRadius, hTickDamage, hVfxPrefab);
            return bolt;
        }

        private void Initialize(
            Vector3 direction,
            FlyerBrain owner,
            float zPlane,
            float boltSpeed,
            float boltDamage,
            float boltPoise,
            bool isHazardShot,
            float hDuration,
            float hRadius,
            float hTickDamage,
            GameObject hVfxPrefab)
        {
            ownerFlyer = owner;
            zLock = zPlane;
            speed = Mathf.Max(4f, boltSpeed);
            damage = Mathf.Max(1f, boltDamage);
            poiseDamage = Mathf.Max(1f, boltPoise);
            spawnHazardOnGround = isHazardShot;
            hazardDuration = hDuration;
            hazardRadius = hRadius;
            hazardTickDamage = hTickDamage;
            hazardVfxPrefab = hVfxPrefab;
            propBlock = new MaterialPropertyBlock();

            direction.z = 0f;
            travelDirection = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector3.left;

            BuildVisuals();
            Destroy(gameObject, maxLifetime);
        }

        private void BuildVisuals()
        {
            Color baseColor = spawnHazardOnGround
                ? new Color(1.0f, 0.35f, 0.05f, 1f)
                : new Color(0.18f, 0.85f, 1.0f, 1f);

            GameObject orb = new GameObject("OrbMesh");
            orb.transform.SetParent(transform, false);
            orb.transform.localScale = Vector3.one * (spawnHazardOnGround ? 0.44f : 0.34f);

            MeshFilter mf = orb.AddComponent<MeshFilter>();
            mf.sharedMesh = GetSharedSphereMesh();

            MeshRenderer mr = orb.AddComponent<MeshRenderer>();
            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material mat = new Material(shader);
            mat.color = baseColor;
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            orbRenderer = mr;

            ApplyVisualColor(baseColor, 3.0f);

            trail = gameObject.AddComponent<TrailRenderer>();
            trail.time = 0.22f;
            trail.startWidth = spawnHazardOnGround ? 0.32f : 0.22f;
            trail.endWidth = 0.02f;
            trail.material = new Material(Shader.Find("Sprites/Default"));
            trail.startColor = baseColor;
            trail.endColor = new Color(baseColor.r, baseColor.g, baseColor.b, 0f);

            boltLight = gameObject.AddComponent<Light>();
            boltLight.type = LightType.Point;
            boltLight.color = baseColor;
            boltLight.range = 3.2f;
            boltLight.intensity = 3.5f;
        }

        private void ApplyVisualColor(Color c, float emissionMult)
        {
            if (orbRenderer != null && propBlock != null)
            {
                orbRenderer.GetPropertyBlock(propBlock);
                propBlock.SetColor(BaseColorId, c);
                propBlock.SetColor(ColorId, c);
                propBlock.SetColor(EmissionColorId, c * emissionMult);
                orbRenderer.SetPropertyBlock(propBlock);
            }
            if (trail != null)
            {
                trail.startColor = c;
                trail.endColor = new Color(c.r, c.g, c.b, 0f);
            }
            if (boltLight != null)
            {
                boltLight.color = c;
            }
        }

        private void FixedUpdate()
        {
            if (isDespawning) return;

            if (isReflectedByPlayer && ownerFlyer != null && ownerFlyer.IsAlive)
            {
                Vector3 toOwner = ownerFlyer.transform.position - transform.position;
                toOwner.z = 0f;
                if (toOwner.sqrMagnitude > 0.001f)
                {
                    travelDirection = Vector3.Lerp(travelDirection, toOwner.normalized, Time.fixedDeltaTime * 10f).normalized;
                }
            }

            float stepDist = speed * Time.fixedDeltaTime;
            Vector3 currentPos = transform.position;
            RaycastHit[] hits = Physics.SphereCastAll(currentPos, 0.22f, travelDirection, stepDist + 0.05f, ~0, QueryTriggerInteraction.Collide);

            if (hits != null && hits.Length > 0)
            {
                System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
                for (int i = 0; i < hits.Length; i++)
                {
                    bool hasExactHit = hits[i].distance > 0f && hits[i].normal.sqrMagnitude > 0.0001f;
                    Vector3 pt = hasExactHit ? hits[i].point : currentPos;
                    Vector3 norm = hasExactHit ? hits[i].normal : -travelDirection;
                    if (ProcessHitCollider(hits[i].collider, pt, norm, hasExactHit))
                    {
                        return;
                    }
                }
            }

            Vector3 nextPos = currentPos + travelDirection * stepDist;
            nextPos.z = zLock;
            transform.position = nextPos;
        }

        private void OnTriggerEnter(Collider other)
        {
            if (isDespawning || other == null) return;
            ProcessHitCollider(other, other.ClosestPoint(transform.position), -travelDirection, false);
        }

        private bool ProcessHitCollider(Collider col, Vector3 hitPoint, Vector3 hitNormal, bool hasExactSurfaceNormal)
        {
            if (isDespawning || col == null) return false;
            if (col.transform.IsChildOf(transform)) return false;

            if (!isReflectedByPlayer)
            {
                if (ownerFlyer != null && col.transform.IsChildOf(ownerFlyer.transform)) return false;
                if (col.GetComponentInParent<FlyerBrain>() != null) return false;
                if (col.GetComponent<FlyerPlasmaBolt>() != null || col.GetComponentInParent<FlyerPlasmaBolt>() != null) return false;
                if (col.GetComponent<PlasmaBullet>() != null || col.GetComponentInParent<PlasmaBullet>() != null) return false;
                if (col.GetComponent<MicroSwarmBolt>() != null || col.GetComponentInParent<MicroSwarmBolt>() != null) return false;
                if (col.GetComponent<MicroFlyerHitProxy>() != null) return false;
                if (col.GetComponent<FlyerHazardZone>() != null || col.GetComponentInParent<FlyerHazardZone>() != null) return false;

                bool isPlayerCollider = col.transform.root != null && col.transform.root.CompareTag("Player");
                if (isPlayerCollider)
                {
                    IParryable parryable = col.GetComponent<IParryable>() ?? col.GetComponentInParent<IParryable>();
                    IDamageable damageable = col.GetComponent<IDamageable>() ?? col.GetComponentInParent<IDamageable>();

                    DamageData dmg = new DamageData
                    {
                        Amount = damage,
                        PoiseDamage = poiseDamage,
                        HitPoint = hitPoint,
                        HitDirection = travelDirection,
                        Instigator = gameObject,
                        IsParryable = true,
                        OverrideKnockback = true,
                        KnockbackForce = 2.4f
                    };

                    if (parryable != null && parryable.TryParry(dmg))
                    {
                        ReflectBackToOwner(hitPoint);
                        return true;
                    }

                    if (damageable != null && damageable.IsAlive)
                    {
                        damageable.TakeDamage(dmg);
                    }

                    if (spawnHazardOnGround)
                    {
                        TrySpawnHazardProjectedDown(hitPoint);
                    }

                    if (CombatFeedbackController.HasInstance)
                    {
                        CombatFeedbackController.Instance.SpawnImpactSparks(hitPoint, travelDirection);
                    }
                    Despawn();
                    return true;
                }

                if (col.GetComponent<EnemyBrain>() != null || col.GetComponentInParent<EnemyBrain>() != null)
                {
                    return false;
                }

                if (!col.isTrigger && !IsExcludedFromHazardSurface(col))
                {
                    if (spawnHazardOnGround)
                    {
                        if (hasExactSurfaceNormal && hitNormal.y > 0.35f)
                        {
                            Vector3 surfacePt = new Vector3(hitPoint.x, hitPoint.y, zLock);
                            FlyerHazardZone.Spawn(surfacePt, hitNormal, zLock, ownerFlyer != null ? ownerFlyer.gameObject : null, hazardDuration, hazardRadius, hazardTickDamage, 0.5f, hazardVfxPrefab);
                        }
                        else
                        {
                            Vector3 offsetDir = hasExactSurfaceNormal ? hitNormal : -travelDirection;
                            Vector3 dropOrigin = hitPoint + offsetDir * 0.25f;
                            TrySpawnHazardProjectedDown(dropOrigin);
                        }
                    }
                    if (CombatFeedbackController.HasInstance)
                    {
                        CombatFeedbackController.Instance.SpawnImpactSparks(hitPoint, hitNormal);
                    }
                    Despawn();
                    return true;
                }
            }
            else
            {
                if (col.transform.root != null && col.transform.root.CompareTag("Player")) return false;

                FlyerBrain hitFlyer = col.GetComponent<FlyerBrain>() ?? col.GetComponentInParent<FlyerBrain>();
                if (hitFlyer != null && hitFlyer.IsAlive)
                {
                    hitFlyer.HandleParryReflectedImpact(hitPoint, travelDirection, damage * 2.2f);
                    Despawn();
                    return true;
                }

                if (!col.isTrigger)
                {
                    Despawn();
                    return true;
                }
            }

            return false;
        }

        private bool TrySpawnHazardProjectedDown(Vector3 originPoint)
        {
            if (TryFindWalkableGroundBelow(originPoint, 12f, zLock, out Vector3 groundPoint, out Vector3 groundNormal))
            {
                FlyerHazardZone.Spawn(
                    groundPoint,
                    groundNormal,
                    zLock,
                    ownerFlyer != null ? ownerFlyer.gameObject : null,
                    hazardDuration,
                    hazardRadius,
                    hazardTickDamage,
                    0.5f,
                    hazardVfxPrefab);
                return true;
            }
            return false;
        }

        public static bool TryFindWalkableGroundBelow(Vector3 fromPoint, float maxDistance, float zPlane, out Vector3 groundPoint, out Vector3 groundNormal)
        {
            groundPoint = Vector3.zero;
            groundNormal = Vector3.up;

            Vector3 rayStart = new Vector3(fromPoint.x, fromPoint.y + 0.25f, zPlane);
            RaycastHit[] hits = Physics.RaycastAll(rayStart, Vector3.down, maxDistance + 0.25f, ~0, QueryTriggerInteraction.Ignore);
            if (hits == null || hits.Length == 0) return false;

            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            for (int i = 0; i < hits.Length; i++)
            {
                Collider col = hits[i].collider;
                if (IsExcludedFromHazardSurface(col)) continue;
                if (hits[i].normal.y <= 0.35f) continue;

                groundPoint = new Vector3(hits[i].point.x, hits[i].point.y, zPlane);
                groundNormal = hits[i].normal.normalized;
                return true;
            }

            return false;
        }

        public static bool IsExcludedFromHazardSurface(Collider col)
        {
            if (col == null || col.isTrigger) return true;
            if (col.transform.root != null && col.transform.root.CompareTag("Player")) return true;
            if (col.GetComponent<CharacterController>() != null || col.GetComponentInParent<CharacterController>() != null) return true;
            if (col.GetComponent<IDamageable>() != null || col.GetComponentInParent<IDamageable>() != null) return true;
            if (col.GetComponent<FlyerBrain>() != null || col.GetComponentInParent<FlyerBrain>() != null) return true;
            if (col.GetComponent<EnemyBrain>() != null || col.GetComponentInParent<EnemyBrain>() != null) return true;
            if (col.GetComponent<FlyerPlasmaBolt>() != null || col.GetComponentInParent<FlyerPlasmaBolt>() != null) return true;
            if (col.GetComponent<PlasmaBullet>() != null || col.GetComponentInParent<PlasmaBullet>() != null) return true;
            if (col.GetComponent<MicroSwarmBolt>() != null || col.GetComponentInParent<MicroSwarmBolt>() != null) return true;
            if (col.GetComponent<MicroFlyerHitProxy>() != null) return true;
            if (col.GetComponent<FlyerHazardZone>() != null || col.GetComponentInParent<FlyerHazardZone>() != null) return true;

            int layer = col.gameObject.layer;
            string layerName = LayerMask.LayerToName(layer);
            if (layerName == "Player" || layerName == "Enemy" || layerName == "Ignore Raycast") return true;

            return false;
        }

        public void ReflectBackToOwner(Vector3 parryPoint)
        {
            isReflectedByPlayer = true;
            spawnHazardOnGround = false;
            speed *= reflectedSpeedMultiplier;

            if (ownerFlyer != null && ownerFlyer.IsAlive)
            {
                Vector3 toOwner = ownerFlyer.transform.position - parryPoint;
                toOwner.z = 0f;
                travelDirection = toOwner.sqrMagnitude > 0.001f ? toOwner.normalized : -travelDirection;
            }
            else
            {
                travelDirection = -travelDirection;
            }

            transform.position = new Vector3(parryPoint.x, parryPoint.y, zLock) + travelDirection * 0.35f;
            ApplyVisualColor(new Color(1.0f, 0.86f, 0.15f, 1f), 4.5f);
        }

        private void Despawn()
        {
            if (isDespawning) return;
            isDespawning = true;
            Collider[] cols = GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < cols.Length; i++)
            {
                if (cols[i] != null) cols[i].enabled = false;
            }
            gameObject.SetActive(false);
            Destroy(gameObject);
        }

        private static Mesh GetSharedSphereMesh()
        {
            if (sharedSphereMesh != null) return sharedSphereMesh;

            GameObject temp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            MeshFilter mf = temp.GetComponent<MeshFilter>();
            if (mf != null) sharedSphereMesh = mf.sharedMesh;
            temp.SetActive(false);
            Destroy(temp);
            return sharedSphereMesh;
        }
    }
}
