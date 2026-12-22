using UnityEngine;
using HUMAN.Core;
using HUMAN.Combat;

namespace HUMAN.Enemies.PhaseSplitter
{
    public class PhaseSplitOrb : MonoBehaviour
    {
        public enum OrbPhase
        {
            Flying,
            SplitTelegraph,
            Reflected,
            Done
        }

        private PhaseSplitterBrain ownerSplitter;
        private Vector3 travelDirection;
        private float speed = 11.5f;
        private float beamSpeed = 21f;
        private float beamDamage = 12f;
        private float splitAngleDegrees = 32f;
        private float splitDelay = 0.48f;
        private float telegraphDuration = 0.22f;
        private float zLock = 0f;
        private float flightTimer = 0f;
        private float telegraphTimer = 0f;
        private OrbPhase phase = OrbPhase.Flying;

        private Renderer orbRenderer;
        private LineRenderer previewLineA;
        private LineRenderer previewLineB;
        private MaterialPropertyBlock propBlock;

        private static Mesh sharedSphereMesh;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        public OrbPhase CurrentPhase => phase;

        public static PhaseSplitOrb Spawn(
            Vector3 origin,
            Vector3 direction,
            PhaseSplitterBrain owner,
            float orbSpeed,
            float splitBeamSpeed,
            float splitBeamDamage,
            float splitAngle,
            float zPlane)
        {
            GameObject go = new GameObject("PhaseSplitOrb");
            go.transform.position = new Vector3(origin.x, origin.y, zPlane);

            SphereCollider col = go.AddComponent<SphereCollider>();
            col.isTrigger = true;
            col.radius = 0.28f;

            Rigidbody rb = go.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.useGravity = false;

            PhaseSplitOrb orb = go.AddComponent<PhaseSplitOrb>();
            orb.Initialize(direction, owner, orbSpeed, splitBeamSpeed, splitBeamDamage, splitAngle, zPlane);
            return orb;
        }

        private void Initialize(Vector3 direction, PhaseSplitterBrain owner, float orbSpeed, float splitBeamSpeed, float splitBeamDamage, float splitAngle, float zPlane)
        {
            ownerSplitter = owner;
            speed = Mathf.Max(5f, orbSpeed);
            beamSpeed = Mathf.Max(8f, splitBeamSpeed);
            beamDamage = Mathf.Max(1f, splitBeamDamage);
            splitAngleDegrees = Mathf.Clamp(splitAngle, 12f, 65f);
            zLock = zPlane;
            propBlock = new MaterialPropertyBlock();

            direction.z = 0f;
            travelDirection = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector3.left;

            BuildVisuals();
            Destroy(gameObject, 4.0f);
        }

        private void BuildVisuals()
        {
            Color c = new Color(0.76f, 0.20f, 1.0f, 1f);

            GameObject core = new GameObject("OrbMesh");
            core.transform.SetParent(transform, false);
            core.transform.localScale = Vector3.one * 0.44f;

            MeshFilter mf = core.AddComponent<MeshFilter>();
            mf.sharedMesh = GetSharedSphereMesh();

            MeshRenderer mr = core.AddComponent<MeshRenderer>();
            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material mat = new Material(sh);
            mat.color = c;
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            orbRenderer = mr;

            previewLineA = CreatePreviewLine("SplitPreviewA");
            previewLineB = CreatePreviewLine("SplitPreviewB");
            ApplyColor(c, 3.0f);
        }

        private LineRenderer CreatePreviewLine(string lineName)
        {
            GameObject go = new GameObject(lineName);
            go.transform.SetParent(transform, false);
            LineRenderer lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.positionCount = 2;
            lr.startWidth = 0.05f;
            lr.endWidth = 0.02f;
            lr.material = new Material(Shader.Find("Sprites/Default"));
            lr.startColor = new Color(0.95f, 0.45f, 1.0f, 0.9f);
            lr.endColor = new Color(0.95f, 0.45f, 1.0f, 0.1f);
            lr.enabled = false;
            return lr;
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
        }

        private void FixedUpdate()
        {
            if (phase == OrbPhase.Done) return;

            float dt = Time.fixedDeltaTime;

            if (phase == OrbPhase.Flying)
            {
                flightTimer += dt;
                float stepDist = speed * dt;
                Vector3 pos = transform.position;

                RaycastHit[] hits = Physics.SphereCastAll(pos, 0.24f, travelDirection, stepDist + 0.04f, ~0, QueryTriggerInteraction.Collide);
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

                bool nearPlayerX = false;
                if (ownerSplitter != null && ownerSplitter.Target != null)
                {
                    float dx = Mathf.Abs(ownerSplitter.Target.position.x - nextPos.x);
                    if (dx <= 2.6f && flightTimer >= 0.16f) nearPlayerX = true;
                }

                if (flightTimer >= splitDelay || nearPlayerX)
                {
                    BeginSplitTelegraph();
                }
            }
            else if (phase == OrbPhase.SplitTelegraph)
            {
                telegraphTimer -= dt;
                float prog = 1f - Mathf.Clamp01(telegraphTimer / telegraphDuration);
                float pulse = 1.0f + prog * 0.45f;
                transform.localScale = Vector3.one * pulse;
                ApplyColor(Color.Lerp(new Color(0.76f, 0.20f, 1.0f, 1f), Color.white, prog * 0.6f), 3.0f + prog * 3.0f);

                if (telegraphTimer <= 0f)
                {
                    TriggerSplit();
                }
            }
            else if (phase == OrbPhase.Reflected)
            {
                if (ownerSplitter != null && ownerSplitter.IsAlive)
                {
                    Vector3 toOwner = (ownerSplitter.transform.position + Vector3.up * 0.8f) - transform.position;
                    toOwner.z = 0f;
                    if (toOwner.sqrMagnitude > 0.001f)
                    {
                        travelDirection = Vector3.Lerp(travelDirection, toOwner.normalized, dt * 12f).normalized;
                    }
                }

                float stepDist = speed * dt;
                Vector3 pos = transform.position;
                RaycastHit[] hits = Physics.SphereCastAll(pos, 0.24f, travelDirection, stepDist + 0.04f, ~0, QueryTriggerInteraction.Collide);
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
            }
        }

        public void BeginSplitTelegraph()
        {
            if (phase != OrbPhase.Flying) return;
            phase = OrbPhase.SplitTelegraph;
            telegraphTimer = telegraphDuration;

            Vector3 dirA = Quaternion.Euler(0f, 0f, splitAngleDegrees) * travelDirection;
            Vector3 dirB = Quaternion.Euler(0f, 0f, -splitAngleDegrees) * travelDirection;
            dirA.z = 0f;
            dirB.z = 0f;

            if (previewLineA != null)
            {
                previewLineA.enabled = true;
                previewLineA.SetPosition(0, Vector3.zero);
                previewLineA.SetPosition(1, dirA.normalized * 2.4f);
            }
            if (previewLineB != null)
            {
                previewLineB.enabled = true;
                previewLineB.SetPosition(0, Vector3.zero);
                previewLineB.SetPosition(1, dirB.normalized * 2.4f);
            }
        }

        public void TriggerSplit()
        {
            if (phase == OrbPhase.Done) return;
            phase = OrbPhase.Done;

            Vector3 dirA = (Quaternion.Euler(0f, 0f, splitAngleDegrees) * travelDirection).normalized;
            Vector3 dirB = (Quaternion.Euler(0f, 0f, -splitAngleDegrees) * travelDirection).normalized;
            dirA.z = 0f;
            dirB.z = 0f;

            PhaseSplitBeam.Spawn(transform.position, dirA, ownerSplitter, beamSpeed, beamDamage, zLock);
            PhaseSplitBeam.Spawn(transform.position, dirB, ownerSplitter, beamSpeed, beamDamage, zLock);

            if (CombatFeedbackController.HasInstance)
            {
                CombatFeedbackController.Instance.SpawnImpactSparks(transform.position, Vector3.up);
            }

            gameObject.SetActive(false);
            Destroy(gameObject);
        }

        private void OnTriggerEnter(Collider other)
        {
            if (phase == OrbPhase.Done || other == null) return;
            ProcessHit(other, other.ClosestPoint(transform.position));
        }

        private bool ProcessHit(Collider col, Vector3 hitPoint)
        {
            if (phase == OrbPhase.Done || col == null || col.transform.IsChildOf(transform)) return false;

            if (phase != OrbPhase.Reflected)
            {
                if (ownerSplitter != null && col.transform.IsChildOf(ownerSplitter.transform)) return false;

                if (col.transform.root != null && col.transform.root.CompareTag("Player"))
                {
                    IParryable parryable = col.GetComponent<IParryable>() ?? col.GetComponentInParent<IParryable>();
                    IDamageable damageable = col.GetComponent<IDamageable>() ?? col.GetComponentInParent<IDamageable>();

                    DamageData dmg = new DamageData
                    {
                        Amount = beamDamage * 1.15f,
                        PoiseDamage = 14f,
                        HitPoint = hitPoint,
                        HitDirection = travelDirection,
                        Instigator = gameObject,
                        IsParryable = true,
                        OverrideKnockback = true,
                        KnockbackForce = 2.4f
                    };

                    if (parryable != null && parryable.TryParry(dmg))
                    {
                        phase = OrbPhase.Reflected;
                        speed *= 1.65f;
                        if (previewLineA != null) previewLineA.enabled = false;
                        if (previewLineB != null) previewLineB.enabled = false;
                        if (ownerSplitter != null)
                        {
                            Vector3 toOwner = (ownerSplitter.transform.position + Vector3.up * 0.8f) - hitPoint;
                            toOwner.z = 0f;
                            travelDirection = toOwner.sqrMagnitude > 0.001f ? toOwner.normalized : -travelDirection;
                        }
                        else
                        {
                            travelDirection = -travelDirection;
                        }
                        ApplyColor(new Color(1.0f, 0.75f, 0.25f, 1f), 5.0f);
                        return true;
                    }

                    if (damageable != null && damageable.IsAlive) damageable.TakeDamage(dmg);
                    Despawn();
                    return true;
                }

                if (!col.isTrigger)
                {
                    TriggerSplit();
                    return true;
                }
            }
            else
            {
                if (col.transform.root != null && col.transform.root.CompareTag("Player")) return false;
                PhaseSplitterBrain hitSplitter = col.GetComponent<PhaseSplitterBrain>() ?? col.GetComponentInParent<PhaseSplitterBrain>();
                if (hitSplitter != null && hitSplitter.IsAlive)
                {
                    hitSplitter.HandleReflectedPhaseHit(hitPoint, travelDirection, beamDamage * 2.2f);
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

        private void Despawn()
        {
            phase = OrbPhase.Done;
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
