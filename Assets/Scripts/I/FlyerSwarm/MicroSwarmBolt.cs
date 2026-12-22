using UnityEngine;
using HUMAN.Core;
using HUMAN.Combat;

namespace HUMAN.FlyerSwarm
{
    public class MicroSwarmBolt : MonoBehaviour
    {
        private MicroFlyerSwarmManager ownerSwarm;
        private Vector3 travelDirection;
        private float speed = 15.5f;
        private float damage = 6f;
        private float zLock = 0f;
        private float lifetime = 3.2f;
        private bool isReflected = false;
        private bool isDespawning = false;
        private Renderer orbRenderer;
        private TrailRenderer trail;
        private MaterialPropertyBlock propBlock;

        private static Mesh sharedMesh;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        public bool IsReflected => isReflected;

        public static MicroSwarmBolt Spawn(Vector3 origin, Vector3 direction, MicroFlyerSwarmManager swarm, float boltSpeed, float boltDamage, float zPlane)
        {
            GameObject go = new GameObject("MicroSwarmBolt");
            go.transform.position = new Vector3(origin.x, origin.y, zPlane);

            SphereCollider col = go.AddComponent<SphereCollider>();
            col.isTrigger = true;
            col.radius = 0.16f;

            Rigidbody rb = go.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.useGravity = false;

            MicroSwarmBolt bolt = go.AddComponent<MicroSwarmBolt>();
            bolt.Initialize(direction, swarm, boltSpeed, boltDamage, zPlane);
            return bolt;
        }

        private void Initialize(Vector3 direction, MicroFlyerSwarmManager swarm, float boltSpeed, float boltDamage, float zPlane)
        {
            ownerSwarm = swarm;
            speed = Mathf.Max(5f, boltSpeed);
            damage = Mathf.Max(1f, boltDamage);
            zLock = zPlane;
            propBlock = new MaterialPropertyBlock();

            direction.z = 0f;
            travelDirection = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector3.left;

            BuildVisuals();
            Destroy(gameObject, lifetime);
        }

        private void BuildVisuals()
        {
            Color c = new Color(1.0f, 0.36f, 0.12f, 1f);

            GameObject orb = new GameObject("BoltMesh");
            orb.transform.SetParent(transform, false);
            orb.transform.localScale = Vector3.one * 0.22f;

            MeshFilter mf = orb.AddComponent<MeshFilter>();
            mf.sharedMesh = GetSharedMesh();

            MeshRenderer mr = orb.AddComponent<MeshRenderer>();
            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material mat = new Material(sh);
            mat.color = c;
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            orbRenderer = mr;

            trail = gameObject.AddComponent<TrailRenderer>();
            trail.time = 0.16f;
            trail.startWidth = 0.14f;
            trail.endWidth = 0.01f;
            trail.material = new Material(Shader.Find("Sprites/Default"));

            ApplyColor(c, 3.2f);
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

            float stepDist = speed * Time.fixedDeltaTime;
            Vector3 pos = transform.position;
            RaycastHit[] hits = Physics.SphereCastAll(pos, 0.16f, travelDirection, stepDist + 0.04f, ~0, QueryTriggerInteraction.Collide);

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

            if (isReflected && ownerSwarm != null)
            {
                int popped = ownerSwarm.PopDronesInRadius(nextPos, 1.35f);
                if (popped > 0)
                {
                    Despawn();
                }
            }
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
                if (col.GetComponent<MicroFlyerHitProxy>() != null) return false;

                if (col.transform.root != null && col.transform.root.CompareTag("Player"))
                {
                    IParryable parryable = col.GetComponent<IParryable>() ?? col.GetComponentInParent<IParryable>();
                    IDamageable damageable = col.GetComponent<IDamageable>() ?? col.GetComponentInParent<IDamageable>();

                    DamageData dmg = new DamageData
                    {
                        Amount = damage,
                        PoiseDamage = 5f,
                        HitPoint = hitPoint,
                        HitDirection = travelDirection,
                        Instigator = gameObject,
                        IsParryable = true,
                        OverrideKnockback = true,
                        KnockbackForce = 1.4f
                    };

                    if (parryable != null && parryable.TryParry(dmg))
                    {
                        ReflectBackToSwarm(hitPoint);
                        return true;
                    }

                    if (damageable != null && damageable.IsAlive)
                    {
                        damageable.TakeDamage(dmg);
                    }
                    else
                    {
                        col.transform.root.gameObject.SendMessage("TakeDamage", dmg, SendMessageOptions.DontRequireReceiver);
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
                if (!col.isTrigger)
                {
                    Despawn();
                    return true;
                }
            }

            return false;
        }

        private void ReflectBackToSwarm(Vector3 parryPoint)
        {
            isReflected = true;
            speed *= 1.65f;

            if (ownerSwarm != null)
            {
                Vector3 toSwarm = ownerSwarm.AverageSwarmCenter - parryPoint;
                toSwarm.z = 0f;
                travelDirection = toSwarm.sqrMagnitude > 0.001f ? toSwarm.normalized : -travelDirection;
                ownerSwarm.InterruptSwoopByParry(parryPoint);
            }
            else
            {
                travelDirection = -travelDirection;
            }

            transform.position = new Vector3(parryPoint.x, parryPoint.y, zLock) + travelDirection * 0.3f;
            ApplyColor(new Color(1.0f, 0.88f, 0.15f, 1f), 4.5f);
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

        private static Mesh GetSharedMesh()
        {
            if (sharedMesh != null) return sharedMesh;
            GameObject tmp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            MeshFilter mf = tmp.GetComponent<MeshFilter>();
            if (mf != null) sharedMesh = mf.sharedMesh;
            tmp.SetActive(false);
            Destroy(tmp);
            return sharedMesh;
        }
    }
}
