using UnityEngine;
using HUMAN.Core;
using HUMAN.Combat;

namespace HUMAN.Enemies.PhaseSplitter
{
    public class PhaseSplitBeam : MonoBehaviour
    {
        private PhaseSplitterBrain ownerSplitter;
        private Vector3 travelDirection;
        private float speed = 21f;
        private float damage = 12f;
        private float zLock = 0f;
        private bool isReflected = false;
        private bool isDespawning = false;
        private Renderer orbRenderer;
        private TrailRenderer trail;
        private MaterialPropertyBlock propBlock;

        private static Mesh sharedSphereMesh;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        public bool IsReflected => isReflected;
        public Vector3 TravelDirection => travelDirection;

        public static PhaseSplitBeam Spawn(Vector3 origin, Vector3 direction, PhaseSplitterBrain owner, float beamSpeed, float beamDamage, float zPlane)
        {
            GameObject go = new GameObject("PhaseSplitBeam");
            go.transform.position = new Vector3(origin.x, origin.y, zPlane);

            SphereCollider col = go.AddComponent<SphereCollider>();
            col.isTrigger = true;
            col.radius = 0.20f;

            Rigidbody rb = go.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.useGravity = false;

            PhaseSplitBeam beam = go.AddComponent<PhaseSplitBeam>();
            beam.Initialize(direction, owner, beamSpeed, beamDamage, zPlane);
            return beam;
        }

        private void Initialize(Vector3 direction, PhaseSplitterBrain owner, float beamSpeed, float beamDamage, float zPlane)
        {
            ownerSplitter = owner;
            speed = Mathf.Max(6f, beamSpeed);
            damage = Mathf.Max(1f, beamDamage);
            zLock = zPlane;
            propBlock = new MaterialPropertyBlock();

            direction.z = 0f;
            travelDirection = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector3.left;

            BuildVisuals();
            Destroy(gameObject, 3.8f);
        }

        private void BuildVisuals()
        {
            Color c = new Color(0.82f, 0.22f, 1.0f, 1f);

            GameObject orb = new GameObject("BeamCore");
            orb.transform.SetParent(transform, false);
            orb.transform.localScale = new Vector3(0.38f, 0.18f, 0.18f);

            MeshFilter mf = orb.AddComponent<MeshFilter>();
            mf.sharedMesh = GetSharedSphereMesh();

            MeshRenderer mr = orb.AddComponent<MeshRenderer>();
            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material mat = new Material(sh);
            mat.color = c;
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            orbRenderer = mr;

            trail = gameObject.AddComponent<TrailRenderer>();
            trail.time = 0.20f;
            trail.startWidth = 0.18f;
            trail.endWidth = 0.01f;
            trail.material = new Material(Shader.Find("Sprites/Default"));

            ApplyColor(c, 3.5f);
        }

        private void ApplyColor(Color c, float emission)
        {
            if (orbRenderer != null && propBlock != null)
            {
                orbRenderer.GetPropertyBlock(propBlock);
                propBlock.SetColor(BaseColorId, c);
                propBlock.SetColor(ColorId, c);
                propBlock.SetColor(EmissionColorId, c * emission);
                orbRenderer.SetPropertyBlock(propBlock);
            }
            if (trail != null)
            {
                trail.startColor = c;
                trail.endColor = new Color(c.r, c.g, c.b, 0f);
            }
        }

        private void FixedUpdate()
        {
            if (isDespawning) return;

            if (isReflected && ownerSplitter != null && ownerSplitter.IsAlive)
            {
                Vector3 toOwner = (ownerSplitter.transform.position + Vector3.up * 0.8f) - transform.position;
                toOwner.z = 0f;
                if (toOwner.sqrMagnitude > 0.001f)
                {
                    travelDirection = Vector3.Lerp(travelDirection, toOwner.normalized, Time.fixedDeltaTime * 12f).normalized;
                }
            }

            float stepDist = speed * Time.fixedDeltaTime;
            Vector3 pos = transform.position;
            RaycastHit[] hits = Physics.SphereCastAll(pos, 0.18f, travelDirection, stepDist + 0.04f, ~0, QueryTriggerInteraction.Collide);
            if (hits != null && hits.Length > 0)
            {
                System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
                for (int i = 0; i < hits.Length; i++)
                {
                    if (ProcessHit(hits[i].collider, hits[i].point != Vector3.zero ? hits[i].point : pos))
                    {
                        return;
                    }
                }
            }

            Vector3 nextPos = pos + travelDirection * stepDist;
            nextPos.z = zLock;
            transform.position = nextPos;
            transform.right = travelDirection;
        }

        private void OnTriggerEnter(Collider other)
        {
            if (isDespawning || other == null) return;
            ProcessHit(other, other.ClosestPoint(transform.position));
        }

        private bool ProcessHit(Collider col, Vector3 hitPoint)
        {
            if (isDespawning || col == null || col.transform.IsChildOf(transform)) return false;

            if (!isReflected)
            {
                if (ownerSplitter != null && col.transform.IsChildOf(ownerSplitter.transform)) return false;
                if (col.GetComponent<PhaseSplitOrb>() != null || col.GetComponent<PhaseSplitBeam>() != null) return false;

                if (col.transform.root != null && col.transform.root.CompareTag("Player"))
                {
                    IParryable parryable = col.GetComponent<IParryable>() ?? col.GetComponentInParent<IParryable>();
                    IDamageable damageable = col.GetComponent<IDamageable>() ?? col.GetComponentInParent<IDamageable>();

                    DamageData dmg = new DamageData
                    {
                        Amount = damage,
                        PoiseDamage = 12f,
                        HitPoint = hitPoint,
                        HitDirection = travelDirection,
                        Instigator = gameObject,
                        IsParryable = true,
                        OverrideKnockback = true,
                        KnockbackForce = 2.2f
                    };

                    if (parryable != null && parryable.TryParry(dmg))
                    {
                        ReflectBack(hitPoint);
                        return true;
                    }

                    if (damageable != null && damageable.IsAlive)
                    {
                        damageable.TakeDamage(dmg);
                    }

                    if (CombatFeedbackController.HasInstance)
                    {
                        CombatFeedbackController.Instance.SpawnImpactSparks(hitPoint, travelDirection);
                    }
                    Despawn();
                    return true;
                }

                if (!col.isTrigger)
                {
                    Despawn();
                    return true;
                }
            }
            else
            {
                if (col.transform.root != null && col.transform.root.CompareTag("Player")) return false;

                PhaseSplitterBrain hitSplitter = col.GetComponent<PhaseSplitterBrain>() ?? col.GetComponentInParent<PhaseSplitterBrain>();
                if (hitSplitter != null && hitSplitter.IsAlive)
                {
                    hitSplitter.HandleReflectedPhaseHit(hitPoint, travelDirection, damage * 2.2f);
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

        public void ReflectBack(Vector3 parryPoint)
        {
            isReflected = true;
            speed *= 1.65f;

            if (ownerSplitter != null && ownerSplitter.IsAlive)
            {
                Vector3 toOwner = (ownerSplitter.transform.position + Vector3.up * 0.8f) - parryPoint;
                toOwner.z = 0f;
                travelDirection = toOwner.sqrMagnitude > 0.001f ? toOwner.normalized : -travelDirection;
            }
            else
            {
                travelDirection = -travelDirection;
            }

            transform.position = new Vector3(parryPoint.x, parryPoint.y, zLock) + travelDirection * 0.3f;
            ApplyColor(new Color(1.0f, 0.72f, 0.25f, 1f), 5.0f);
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
            GameObject tmp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            MeshFilter mf = tmp.GetComponent<MeshFilter>();
            if (mf != null) sharedSphereMesh = mf.sharedMesh;
            tmp.SetActive(false);
            Destroy(tmp);
            return sharedSphereMesh;
        }
    }
}
