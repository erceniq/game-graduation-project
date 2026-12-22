using System.Collections.Generic;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.InputSystem;
using HUMAN.Core;
using HUMAN.Combat;

namespace HUMAN.FlyerSwarm
{
    public class MicroFlyerSwarmManager : MonoBehaviour
    {
        [Header("Swarm Size & Visuals")]
        [Range(1, 1000)]
        [SerializeField] private int swarmCount = 15;
        [SerializeField] private GameObject microFlyerPrefab;
        [SerializeField] private Material overrideInstancedMaterial;
        [SerializeField] private BoidsConfig boidsConfig = default;

        [Header("Patrol & Target Behavior")]
        [SerializeField] private bool orbitPlayerWhenNear = true;
        [SerializeField] private Transform targetTransform;
        [SerializeField] private float playerEngageRadius = 26.0f;
        [SerializeField] private Vector3 patrolCenterOffset = new Vector3(0f, 4.2f, 0f);
        [SerializeField] private float patrolWaveRadiusX = 5.5f;
        [SerializeField] private float patrolWaveSpeed = 0.55f;

        [Header("Damage & Hit Interaction")]
        [SerializeField] private bool enableProjectilePop = true;
        [SerializeField] private float projectileKillRadius = 0.95f;
        [SerializeField] private float hitscanPopRadius = 1.15f;
        [SerializeField] private float playerScatterRadius = 2.2f;
        [SerializeField] private bool enableRespawn = false;
        [SerializeField] private float respawnDelay = 6.0f;
        [SerializeField] private int hitProxyPoolCount = 8;

        [Header("Swarm Attack Behavior")]
        [SerializeField] private float attackDetectRadius = 26.0f;
        [SerializeField] private float attackIntervalMin = 1.2f;
        [SerializeField] private float attackIntervalMax = 1.8f;
        [SerializeField] private float closeEngulfRadius = 8.0f;
        [SerializeField] private float closeCooldownMultiplier = 0.5f;
        [SerializeField] private int swoopGroupMin = 4;
        [SerializeField] private int swoopGroupMax = 6;
        [SerializeField] private int closeSwoopGroupMin = 6;
        [SerializeField] private int closeSwoopGroupMax = 10;
        [SerializeField] private float swoopDuration = 1.25f;
        [SerializeField] private float swoopReturnDuration = 0.55f;
        [SerializeField] private float swoopContactRadius = 1.15f;
        [SerializeField] private float swoopDamage = 6f;
        [SerializeField] private float swoopKnockback = 1.5f;
        [SerializeField] private float swarmDamageCooldown = 0.30f;
        [SerializeField] private int microBoltsPerWaveMin = 4;
        [SerializeField] private int microBoltsPerWaveMax = 7;
        [SerializeField] private float microBoltSpeed = 19.5f;
        [SerializeField] private float microBoltDamage = 7f;

        private const int MaxBatchSize = 1023;
        private const int MaxRepulsors = 32;

        private NativeArray<float3> positionsA;
        private NativeArray<float3> positionsB;
        private NativeArray<float3> velocitiesA;
        private NativeArray<float3> velocitiesB;
        private NativeArray<byte> aliveFlags;
        private NativeArray<byte> droneRoles;
        private NativeArray<float> respawnTimers;
        private NativeArray<Matrix4x4> instanceMatrices;
        private NativeArray<float3> repulsorPoints;

        private Matrix4x4[] drawBatchBuffer;
        private Mesh combinedMesh;
        private Material instancedMaterial;
        private Vector3 anchorHomePosition;
        private int allocatedCount = 0;
        private int activeAliveCount = 0;
        private int poppedCount = 0;
        private int attackWavesTriggered = 0;
        private int swoopHitsLanded = 0;
        private int parriedSwoopCount = 0;
        private int lastWaveBoltsFired = 0;
        private int lastWaveSwoopCount = 0;
        private float lastAppliedWaveCooldown = 0f;
        private bool isCloseEngulfActive = false;
        private bool isAllocated = false;
        private bool useBufferA = true;
        private float lastJobMs = 0f;
        private float lastSparkTime = -1f;
        private float attackWaveTimer = 1.0f;
        private float swoopStateTimer = 0f;
        private float returnStateTimer = 0f;
        private float playerDamageCooldownTimer = 0f;
        private float hitscanSampleTimer = 0f;
        private Vector3 averageCenter;
        private float averageSpeed;

        private readonly List<int> activeSwoopIndices = new List<int>(12);
        private readonly List<int> activeReturnIndices = new List<int>(12);
        private readonly Dictionary<int, float3> trackedBulletLastPos = new Dictionary<int, float3>(16);
        private readonly List<int> staleBulletKeys = new List<int>(16);
        private readonly List<MicroFlyerHitProxy> hitProxies = new List<MicroFlyerHitProxy>(8);
        private readonly List<Transform> visualDrones = new List<Transform>(32);
        private PlayerGun cachedPlayerGun;
        private PlayerInputHandler cachedPlayerInput;

        public int TotalSwarmCount => allocatedCount;
        public int ActiveAliveCount => activeAliveCount;
        public int PoppedCount => poppedCount;
        public bool EnableRespawn => enableRespawn;
        public bool IsSwarmCleared => activeAliveCount <= 0 && !enableRespawn;
        public int ActiveSwoopCount => activeSwoopIndices.Count;
        public int AttackWavesTriggered => attackWavesTriggered;
        public int SwoopHitsLanded => swoopHitsLanded;
        public int ParriedSwoopCount => parriedSwoopCount;
        public int LastWaveBoltsFired => lastWaveBoltsFired;
        public int LastWaveSwoopCount => lastWaveSwoopCount;
        public float LastAppliedWaveCooldown => lastAppliedWaveCooldown;
        public bool IsCloseEngulfActive => isCloseEngulfActive;
        public float AttackDetectRadius => attackDetectRadius;
        public float CloseEngulfRadius => closeEngulfRadius;
        public float SwoopSpeedMultiplier => boidsConfig.swoopSpeedMultiplier;
        public float LastJobMs => lastJobMs;
        public Vector3 AverageSwarmCenter => averageCenter;
        public float AverageSpeed => averageSpeed;

        private void Reset()
        {
            boidsConfig = BoidsConfig.Default;
        }

        private void Awake()
        {
            if (boidsConfig.neighborRadius <= 0.01f)
            {
                boidsConfig = BoidsConfig.Default;
            }
            if (boidsConfig.swoopSpeedMultiplier < 2.0f)
            {
                boidsConfig.swoopSpeedMultiplier = 2.10f;
            }
            anchorHomePosition = transform.position;
            BuildInstancedMeshAndMaterial();
            AllocateSwarm(Mathf.Clamp(swarmCount, 1, 1000));
            BuildHitProxyPool();
            attackWaveTimer = UnityEngine.Random.Range(0.75f, 1.25f);
        }

        private void Start()
        {
            ResolveTarget();
        }

        private void OnDestroy()
        {
            DisposeNativeArrays();
            if (combinedMesh != null)
            {
                Destroy(combinedMesh);
                combinedMesh = null;
            }
        }

        private void ResolveTarget()
        {
            if (targetTransform != null) return;
            GameObject p = GameObject.FindGameObjectWithTag("Player");
            if (p != null)
            {
                targetTransform = p.transform;
                cachedPlayerGun = p.GetComponent<PlayerGun>() ?? p.GetComponentInChildren<PlayerGun>();
                cachedPlayerInput = p.GetComponent<PlayerInputHandler>();
            }
        }

        private void BuildHitProxyPool()
        {
            int enemyLayer = LayerMask.NameToLayer("Enemy");
            if (enemyLayer < 0) enemyLayer = 8;

            int poolSize = Mathf.Clamp(hitProxyPoolCount, 2, 16);
            for (int i = 0; i < poolSize; i++)
            {
                GameObject proxyObj = new GameObject("MicroFlyerHitProxy_" + i);
                proxyObj.transform.SetParent(transform, false);
                proxyObj.layer = enemyLayer;

                SphereCollider col = proxyObj.AddComponent<SphereCollider>();
                col.isTrigger = true;
                col.radius = 1.35f;

                MicroFlyerHitProxy proxy = proxyObj.AddComponent<MicroFlyerHitProxy>();
                proxy.Initialize(this, 2.2f);
                hitProxies.Add(proxy);
            }
        }

        private void BuildInstancedMeshAndMaterial()
        {
            if (microFlyerPrefab != null)
            {
                MeshFilter[] filters = microFlyerPrefab.GetComponentsInChildren<MeshFilter>(true);
                List<CombineInstance> combines = new List<CombineInstance>(filters.Length);
                Material foundMat = overrideInstancedMaterial;

                Matrix4x4 rootInv = microFlyerPrefab.transform.worldToLocalMatrix;
                for (int i = 0; i < filters.Length; i++)
                {
                    if (filters[i] == null || filters[i].sharedMesh == null) continue;
                    CombineInstance ci = new CombineInstance
                    {
                        mesh = filters[i].sharedMesh,
                        transform = rootInv * filters[i].transform.localToWorldMatrix
                    };
                    combines.Add(ci);

                    if (foundMat == null)
                    {
                        MeshRenderer mr = filters[i].GetComponent<MeshRenderer>();
                        if (mr != null && mr.sharedMaterial != null)
                        {
                            foundMat = mr.sharedMaterial;
                        }
                    }
                }

                if (combines.Count > 0)
                {
                    combinedMesh = new Mesh();
                    combinedMesh.name = "MicroFlyerCombinedMesh";
                    combinedMesh.CombineMeshes(combines.ToArray(), true, true);
                    combinedMesh.RecalculateBounds();
                    if (combinedMesh.vertexCount == 0)
                    {
                        Destroy(combinedMesh);
                        combinedMesh = combines[0].mesh;
                    }
                }

                if (foundMat != null)
                {
                    instancedMaterial = new Material(foundMat);
                    instancedMaterial.enableInstancing = true;
                }
            }

            if (combinedMesh == null)
            {
                GameObject temp = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                MeshFilter mf = temp.GetComponent<MeshFilter>();
                if (mf != null && mf.sharedMesh != null)
                {
                    combinedMesh = Instantiate(mf.sharedMesh);
                }
                temp.SetActive(false);
                Destroy(temp);
            }

            if (instancedMaterial == null)
            {
                Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                instancedMaterial = new Material(sh);
                instancedMaterial.color = new Color(0.25f, 0.72f, 0.95f, 1f);
                instancedMaterial.enableInstancing = true;
            }
        }

        private void AllocateSwarm(int count)
        {
            DisposeNativeArrays();

            allocatedCount = Mathf.Clamp(count, 1, 1000);
            positionsA = new NativeArray<float3>(allocatedCount, Allocator.Persistent);
            positionsB = new NativeArray<float3>(allocatedCount, Allocator.Persistent);
            velocitiesA = new NativeArray<float3>(allocatedCount, Allocator.Persistent);
            velocitiesB = new NativeArray<float3>(allocatedCount, Allocator.Persistent);
            aliveFlags = new NativeArray<byte>(allocatedCount, Allocator.Persistent);
            droneRoles = new NativeArray<byte>(allocatedCount, Allocator.Persistent);
            respawnTimers = new NativeArray<float>(allocatedCount, Allocator.Persistent);
            instanceMatrices = new NativeArray<Matrix4x4>(allocatedCount, Allocator.Persistent);
            repulsorPoints = new NativeArray<float3>(MaxRepulsors, Allocator.Persistent);
            drawBatchBuffer = new Matrix4x4[Mathf.Min(allocatedCount, MaxBatchSize)];

            activeSwoopIndices.Clear();
            activeReturnIndices.Clear();

            Vector3 spawnBase = anchorHomePosition + patrolCenterOffset;
            spawnBase.z = boidsConfig.zCenter;

            Unity.Mathematics.Random rng = new Unity.Mathematics.Random((uint)(Mathf.Abs(GetInstanceID()) + 1337));
            for (int i = 0; i < allocatedCount; i++)
            {
                float3 offset = new float3(
                    rng.NextFloat(-5.5f, 5.5f),
                    rng.NextFloat(-1.8f, 2.2f),
                    rng.NextFloat(-boidsConfig.zBandHalfWidth, boidsConfig.zBandHalfWidth)
                );
                float3 p = (float3)spawnBase + offset;
                if (p.y < boidsConfig.minAltitude) p.y = boidsConfig.minAltitude + 0.5f;

                float3 dir = math.normalizesafe(rng.NextFloat3Direction(), new float3(1f, 0f, 0f));
                float spd = rng.NextFloat(boidsConfig.minSpeed, boidsConfig.maxSpeed);

                positionsA[i] = p;
                positionsB[i] = p;
                velocitiesA[i] = dir * spd;
                velocitiesB[i] = dir * spd;
                aliveFlags[i] = 1;
                droneRoles[i] = 0;
                respawnTimers[i] = 0f;
                instanceMatrices[i] = Matrix4x4.TRS((Vector3)p, Quaternion.identity, Vector3.one * boidsConfig.droneScale);
            }

            activeAliveCount = allocatedCount;
            poppedCount = 0;
            averageCenter = spawnBase;
            BuildVisualPool();
            useBufferA = true;
            isAllocated = true;
        }

        private void DisposeNativeArrays()
        {
            if (!isAllocated) return;
            if (positionsA.IsCreated) positionsA.Dispose();
            if (positionsB.IsCreated) positionsB.Dispose();
            if (velocitiesA.IsCreated) velocitiesA.Dispose();
            if (velocitiesB.IsCreated) velocitiesB.Dispose();
            if (aliveFlags.IsCreated) aliveFlags.Dispose();
            if (droneRoles.IsCreated) droneRoles.Dispose();
            if (respawnTimers.IsCreated) respawnTimers.Dispose();
            if (instanceMatrices.IsCreated) instanceMatrices.Dispose();
            if (repulsorPoints.IsCreated) repulsorPoints.Dispose();
            isAllocated = false;
        }

        private void Update()
        {
            if (!isAllocated || Time.timeScale <= 0f) return;

            if (swarmCount != allocatedCount)
            {
                AllocateSwarm(swarmCount);
            }

            if (activeAliveCount <= 0 && !enableRespawn)
            {
                if (activeSwoopIndices.Count > 0) activeSwoopIndices.Clear();
                if (activeReturnIndices.Count > 0) activeReturnIndices.Clear();
                isCloseEngulfActive = false;
                lastJobMs = 0f;
                SetHitProxiesActive(false);
                return;
            }

            if (targetTransform == null) ResolveTarget();

            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (dt <= 0.00001f) return;

            if (playerDamageCooldownTimer > 0f) playerDamageCooldownTimer -= dt;
            if (hitscanSampleTimer > 0f) hitscanSampleTimer -= dt;

            NativeArray<float3> readPos = useBufferA ? positionsA : positionsB;
            NativeArray<float3> readVel = useBufferA ? velocitiesA : velocitiesB;
            NativeArray<float3> writePos = useBufferA ? positionsB : positionsA;
            NativeArray<float3> writeVel = useBufferA ? velocitiesB : velocitiesA;

            UpdateSwarmAttacks(readPos, dt);
            int repCount = GatherRepulsorsAndInteractions(readPos, dt);
            float3 targetPt = ComputeSwarmTargetPoint();
            float3 attackPt = targetTransform != null
                ? new float3(targetTransform.position.x, targetTransform.position.y + 0.95f, boidsConfig.zCenter)
                : targetPt;

            float startMs = Time.realtimeSinceStartup * 1000f;

            BoidsSimulationJob job = new BoidsSimulationJob
            {
                CurrentPositions = readPos,
                CurrentVelocities = readVel,
                AliveFlags = aliveFlags,
                DroneRoles = droneRoles,
                RepulsorPoints = repulsorPoints,
                RepulsorCount = repCount,
                TargetPoint = targetPt,
                AttackTargetPoint = attackPt,
                IsCloseEngulf = isCloseEngulfActive ? (byte)1 : (byte)0,
                DeltaTime = dt,
                ElapsedTime = Time.time,
                Config = boidsConfig,
                NextPositions = writePos,
                NextVelocities = writeVel,
                InstanceMatrices = instanceMatrices
            };

            JobHandle handle = job.Schedule(allocatedCount, 32);
            handle.Complete();

            lastJobMs = (Time.realtimeSinceStartup * 1000f) - startMs;
            useBufferA = !useBufferA;

            EvaluateSwoopContacts(writePos);
            UpdateStatsAndProxies(writePos, writeVel);
            RenderInstancedSwarm();
        }

        private void UpdateSwarmAttacks(NativeArray<float3> currentPositions, float dt)
        {
            if (activeSwoopIndices.Count > 0)
            {
                swoopStateTimer -= dt;
                if (swoopStateTimer <= 0f)
                {
                    TransitionSwoopToReturn();
                }
            }

            if (activeReturnIndices.Count > 0)
            {
                returnStateTimer -= dt;
                if (returnStateTimer <= 0f)
                {
                    for (int i = 0; i < activeReturnIndices.Count; i++)
                    {
                        int idx = activeReturnIndices[i];
                        if (idx >= 0 && idx < allocatedCount) droneRoles[idx] = 0;
                    }
                    activeReturnIndices.Clear();
                }
            }

            if (targetTransform == null || activeAliveCount <= 0)
            {
                isCloseEngulfActive = false;
                return;
            }

            float distToPlayer = Vector2.Distance(
                new Vector2(averageCenter.x, averageCenter.y),
                new Vector2(targetTransform.position.x, targetTransform.position.y));
            isCloseEngulfActive = distToPlayer <= closeEngulfRadius;

            if (distToPlayer > attackDetectRadius) return;

            if (isCloseEngulfActive)
            {
                float maxCloseCd = Mathf.Max(0.35f, attackIntervalMax * closeCooldownMultiplier);
                if (attackWaveTimer > maxCloseCd)
                {
                    attackWaveTimer = maxCloseCd;
                }
            }

            if (activeSwoopIndices.Count > 0) return;

            attackWaveTimer -= dt;
            if (attackWaveTimer <= 0f)
            {
                TriggerSwarmAttackWave(currentPositions);
            }
        }

        public int TriggerSwarmAttackWave()
        {
            if (!isAllocated) return 0;
            NativeArray<float3> readPos = useBufferA ? positionsA : positionsB;
            return TriggerSwarmAttackWave(readPos);
        }

        private int TriggerSwarmAttackWave(NativeArray<float3> currentPositions)
        {
            if (targetTransform == null || activeAliveCount <= 0) return 0;

            TransitionSwoopToReturn();

            float distToPlayer = Vector2.Distance(
                new Vector2(averageCenter.x, averageCenter.y),
                new Vector2(targetTransform.position.x, targetTransform.position.y));
            bool closeEngulf = distToPlayer <= closeEngulfRadius;
            isCloseEngulfActive = closeEngulf;

            int sMin = closeEngulf ? closeSwoopGroupMin : swoopGroupMin;
            int sMax = closeEngulf ? closeSwoopGroupMax : swoopGroupMax;
            int desiredSwoopers = Mathf.Clamp(UnityEngine.Random.Range(sMin, Mathf.Max(sMin, sMax) + 1), 1, activeAliveCount);
            int desiredBolts = Mathf.Clamp(UnityEngine.Random.Range(microBoltsPerWaveMin, Mathf.Max(microBoltsPerWaveMin, microBoltsPerWaveMax) + 1), 1, activeAliveCount);
            int candidateCount = Mathf.Max(desiredSwoopers, desiredBolts);

            float3 playerPt = new float3(targetTransform.position.x, targetTransform.position.y + 1.0f, boidsConfig.zCenter);

            List<int> candidates = new List<int>(candidateCount);
            List<float> candidateDists = new List<float>(candidateCount);

            for (int pass = 0; pass < 2 && candidates.Count < candidateCount; pass++)
            {
                for (int i = 0; i < allocatedCount; i++)
                {
                    if (aliveFlags[i] == 0) continue;
                    if (pass == 0 && droneRoles[i] != 0) continue;
                    if (pass == 1 && (droneRoles[i] == 0 || droneRoles[i] == 1)) continue;
                    if (candidates.Contains(i)) continue;

                    float dSq = math.lengthsq(currentPositions[i] - playerPt);
                    if (candidates.Count < candidateCount)
                    {
                        candidates.Add(i);
                        candidateDists.Add(dSq);
                    }
                    else if (pass == 0)
                    {
                        int worstIdx = 0;
                        float worstDist = candidateDists[0];
                        for (int k = 1; k < candidateDists.Count; k++)
                        {
                            if (candidateDists[k] > worstDist)
                            {
                                worstDist = candidateDists[k];
                                worstIdx = k;
                            }
                        }
                        if (dSq < worstDist)
                        {
                            candidates[worstIdx] = i;
                            candidateDists[worstIdx] = dSq;
                        }
                    }
                }
            }

            int swoopAssignCount = Mathf.Min(desiredSwoopers, candidates.Count);
            int boltsToFire = Mathf.Min(desiredBolts, candidates.Count);
            int boltsFired = 0;

            for (int i = 0; i < candidates.Count; i++)
            {
                int idx = candidates[i];
                Vector3 dPos = (Vector3)currentPositions[idx];

                if (i < swoopAssignCount)
                {
                    droneRoles[idx] = 1;
                    activeReturnIndices.Remove(idx);
                    activeSwoopIndices.Add(idx);

                    if (CombatFeedbackController.HasInstance && i < 2)
                    {
                        CombatFeedbackController.Instance.SpawnImpactSparks(dPos, Vector3.down);
                    }
                }

                if (i < boltsToFire)
                {
                    Vector3 aimTarget = targetTransform.position + Vector3.up * 0.9f;
                    aimTarget.z = boidsConfig.zCenter;
                    Vector3 dir = aimTarget - dPos;
                    dir.z = 0f;
                    if (dir.sqrMagnitude < 0.0001f) dir = Vector3.left;
                    dir.Normalize();

                    float spread = boltsToFire > 1
                        ? Mathf.Lerp(-6.5f, 6.5f, (float)i / (boltsToFire - 1))
                        : 0f;
                    dir = Quaternion.Euler(0f, 0f, spread) * dir;
                    dir.z = 0f;

                    MicroSwarmBolt.Spawn(dPos, dir, this, microBoltSpeed, microBoltDamage, boidsConfig.zCenter);
                    boltsFired++;
                }
            }

            lastWaveSwoopCount = activeSwoopIndices.Count;
            lastWaveBoltsFired = boltsFired;

            if (activeSwoopIndices.Count > 0 || boltsFired > 0)
            {
                swoopStateTimer = swoopDuration;
                attackWavesTriggered++;
                float baseCd = UnityEngine.Random.Range(attackIntervalMin, attackIntervalMax);
                float nextCd = closeEngulf ? (baseCd * closeCooldownMultiplier) : baseCd;
                attackWaveTimer = nextCd;
                lastAppliedWaveCooldown = nextCd;
            }

            return activeSwoopIndices.Count;
        }

        private void TransitionSwoopToReturn()
        {
            if (activeSwoopIndices.Count == 0) return;
            for (int i = 0; i < activeSwoopIndices.Count; i++)
            {
                int idx = activeSwoopIndices[i];
                if (idx >= 0 && idx < allocatedCount && aliveFlags[idx] != 0)
                {
                    droneRoles[idx] = 2;
                    if (!activeReturnIndices.Contains(idx)) activeReturnIndices.Add(idx);
                }
            }
            activeSwoopIndices.Clear();
            returnStateTimer = swoopReturnDuration;
        }

        private void EvaluateSwoopContacts(NativeArray<float3> latestPositions)
        {
            if (targetTransform == null || activeSwoopIndices.Count == 0) return;

            float3 playerCenter = new float3(targetTransform.position.x, targetTransform.position.y + 0.95f, boidsConfig.zCenter);
            float hitRadiusSq = swoopContactRadius * swoopContactRadius;

            for (int i = activeSwoopIndices.Count - 1; i >= 0; i--)
            {
                int idx = activeSwoopIndices[i];
                if (idx < 0 || idx >= allocatedCount || aliveFlags[idx] == 0)
                {
                    activeSwoopIndices.RemoveAt(i);
                    continue;
                }

                float3 dPos = latestPositions[idx];
                float dx = dPos.x - playerCenter.x;
                float dy = dPos.y - playerCenter.y;
                if ((dx * dx + dy * dy) > hitRadiusSq) continue;

                Vector3 hitPoint = new Vector3(dPos.x, dPos.y, boidsConfig.zCenter);
                Vector3 hitDir = new Vector3(playerCenter.x - dPos.x, 0f, 0f);
                if (hitDir.sqrMagnitude < 0.001f) hitDir = Vector3.left;
                hitDir.Normalize();

                DamageData dmg = new DamageData
                {
                    Amount = swoopDamage,
                    PoiseDamage = 5f,
                    HitPoint = hitPoint,
                    HitDirection = hitDir,
                    Instigator = gameObject,
                    IsParryable = true,
                    OverrideKnockback = true,
                    KnockbackForce = swoopKnockback
                };

                IParryable parryable = targetTransform.GetComponent<IParryable>() ?? targetTransform.GetComponentInChildren<IParryable>();
                if (parryable != null && parryable.TryParry(dmg))
                {
                    PopDroneAtIndex(idx, hitPoint);
                    InterruptSwoopByParry(hitPoint);
                    return;
                }

                if (playerDamageCooldownTimer <= 0f)
                {
                    playerDamageCooldownTimer = swarmDamageCooldown;
                    IDamageable damageable = targetTransform.GetComponent<IDamageable>() ?? targetTransform.GetComponentInChildren<IDamageable>();
                    if (damageable != null && damageable.IsAlive)
                    {
                        damageable.TakeDamage(dmg);
                    }
                    else
                    {
                        targetTransform.gameObject.SendMessage("TakeDamage", dmg, SendMessageOptions.DontRequireReceiver);
                    }

                    swoopHitsLanded++;
                    if (CombatFeedbackController.HasInstance)
                    {
                        CombatFeedbackController.Instance.SpawnImpactSparks(hitPoint, hitDir);
                    }
                }

                droneRoles[idx] = 2;
                activeSwoopIndices.RemoveAt(i);
                if (!activeReturnIndices.Contains(idx)) activeReturnIndices.Add(idx);
                returnStateTimer = swoopReturnDuration;
            }
        }

        public void InterruptSwoopByParry(Vector3 parryPoint)
        {
            parriedSwoopCount++;
            TransitionSwoopToReturn();
            PopDronesInRadius(parryPoint, 1.8f);
            if (CombatFeedbackController.HasInstance)
            {
                CombatFeedbackController.Instance.SpawnImpactSparks(parryPoint, Vector3.up);
            }
        }

        private float3 ComputeSwarmTargetPoint()
        {
            Vector3 center = anchorHomePosition + patrolCenterOffset;
            if (orbitPlayerWhenNear && targetTransform != null)
            {
                float distAnchor = Vector2.Distance(
                    new Vector2(anchorHomePosition.x, anchorHomePosition.y),
                    new Vector2(targetTransform.position.x, targetTransform.position.y));
                float distCenter = Vector2.Distance(
                    new Vector2(averageCenter.x, averageCenter.y),
                    new Vector2(targetTransform.position.x, targetTransform.position.y));
                if (Mathf.Min(distAnchor, distCenter) <= playerEngageRadius)
                {
                    float orbitY = isCloseEngulfActive ? 2.4f : 3.5f;
                    center = targetTransform.position + new Vector3(0f, orbitY, 0f);
                }
            }

            float speedMult = isCloseEngulfActive ? 1.6f : 1.0f;
            float radiusMult = isCloseEngulfActive ? 0.55f : 1.0f;
            float t = Time.time * patrolWaveSpeed * speedMult;
            float waveX = Mathf.Sin(t) * (patrolWaveRadiusX * radiusMult);
            float waveY = Mathf.Sin(t * 2.0f) * (isCloseEngulfActive ? 0.85f : 1.15f);

            return new float3(center.x + waveX, Mathf.Max(boidsConfig.minAltitude + 0.8f, center.y + waveY), boidsConfig.zCenter);
        }

        private int GatherRepulsorsAndInteractions(NativeArray<float3> currentPositions, float dt)
        {
            int repCount = 0;

            if (targetTransform != null && repCount < MaxRepulsors)
            {
                Vector3 pPos = targetTransform.position + Vector3.up * 1.0f;
                pPos.z = boidsConfig.zCenter;
                bool playerShooting = (cachedPlayerInput != null && cachedPlayerInput.gunShooting)
                    || (Mouse.current != null && Mouse.current.rightButton.isPressed);
                float effectiveRadius = playerShooting ? (playerScatterRadius * 1.55f) : playerScatterRadius;
                boidsConfig.scatterRadius = Mathf.Max(1.5f, effectiveRadius);
                repulsorPoints[repCount++] = (float3)pPos;

                if (enableProjectilePop && playerShooting && hitscanSampleTimer <= 0f && cachedPlayerGun != null && cachedPlayerGun.guns != null && cachedPlayerGun.guns.gunType != GunType.Plasma)
                {
                    float rate = Mathf.Max(1f, cachedPlayerGun.guns.gunFireRate);
                    hitscanSampleTimer = 1f / rate;
                    ProcessHitscanRayPop(currentPositions, cachedPlayerGun.guns.gunRange);
                }
            }

            PlasmaBullet[] bullets = FindObjectsByType<PlasmaBullet>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            float killSq = projectileKillRadius * projectileKillRadius;
            HashSet<int> activeBulletIds = new HashSet<int>();

            for (int b = 0; b < bullets.Length; b++)
            {
                PlasmaBullet bullet = bullets[b];
                if (bullet == null) continue;

                int bId = bullet.gameObject.GetInstanceID();
                activeBulletIds.Add(bId);

                float3 bPos = new float3(bullet.transform.position.x, bullet.transform.position.y, boidsConfig.zCenter);
                float3 prevPos = trackedBulletLastPos.TryGetValue(bId, out float3 stored) ? stored : bPos;
                trackedBulletLastPos[bId] = bPos;

                if (repCount < MaxRepulsors)
                {
                    repulsorPoints[repCount++] = bPos;
                }

                if (enableProjectilePop)
                {
                    bool hitAny = false;
                    for (int i = 0; i < allocatedCount; i++)
                    {
                        if (aliveFlags[i] == 0) continue;
                        float3 dPos = new float3(currentPositions[i].x, currentPositions[i].y, boidsConfig.zCenter);
                        if (PointToSegmentDistanceSq(dPos, prevPos, bPos) <= killSq)
                        {
                            PopDroneAtIndex(i, (Vector3)currentPositions[i]);
                            hitAny = true;
                        }
                    }

                    if (hitAny)
                    {
                        bullet.gameObject.SetActive(false);
                        Destroy(bullet.gameObject);
                    }
                }
            }

            staleBulletKeys.Clear();
            foreach (int k in trackedBulletLastPos.Keys)
            {
                if (!activeBulletIds.Contains(k)) staleBulletKeys.Add(k);
            }
            for (int i = 0; i < staleBulletKeys.Count; i++)
            {
                trackedBulletLastPos.Remove(staleBulletKeys[i]);
            }

            if (enableRespawn)
            {
                Vector3 respawnAnchor = (Vector3)ComputeSwarmTargetPoint();
                for (int i = 0; i < allocatedCount; i++)
                {
                    if (aliveFlags[i] != 0) continue;
                    float t = respawnTimers[i] - dt;
                    if (t <= 0f)
                    {
                        aliveFlags[i] = 1;
                        droneRoles[i] = 0;
                        respawnTimers[i] = 0f;
                        activeAliveCount++;
                        Vector3 edgeSpawn = respawnAnchor + new Vector3((i % 2 == 0 ? 1f : -1f) * 7.5f, 2.5f, 0f);
                        currentPositions[i] = (float3)edgeSpawn;
                    }
                    else
                    {
                        respawnTimers[i] = t;
                    }
                }
            }

            return repCount;
        }

        private void ProcessHitscanRayPop(NativeArray<float3> currentPositions, float range)
        {
            if (Camera.main == null || Mouse.current == null || targetTransform == null) return;

            Vector2 screenPos = Mouse.current.position.ReadValue();
            Ray camRay = Camera.main.ScreenPointToRay(new Vector3(screenPos.x, screenPos.y, 0f));
            Plane zPlane = new Plane(Vector3.forward, new Vector3(0f, 0f, boidsConfig.zCenter));
            if (!zPlane.Raycast(camRay, out float enter) || enter <= 0f) return;

            Vector3 cursorWorld = camRay.GetPoint(enter);
            float3 origin = new float3(targetTransform.position.x, targetTransform.position.y + 1.0f, boidsConfig.zCenter);
            float3 dir = math.normalizesafe(new float3(cursorWorld.x, cursorWorld.y, boidsConfig.zCenter) - origin, new float3(1f, 0f, 0f));
            float3 endPt = origin + dir * Mathf.Max(8f, range);
            float rSq = hitscanPopRadius * hitscanPopRadius;

            for (int i = 0; i < allocatedCount; i++)
            {
                if (aliveFlags[i] == 0) continue;
                float3 dPos = new float3(currentPositions[i].x, currentPositions[i].y, boidsConfig.zCenter);
                if (PointToSegmentDistanceSq(dPos, origin, endPt) <= rSq)
                {
                    PopDroneAtIndex(i, (Vector3)currentPositions[i]);
                }
            }
        }

        private static float PointToSegmentDistanceSq(float3 p, float3 a, float3 b)
        {
            float3 ab = b - a;
            float lenSq = math.lengthsq(ab);
            if (lenSq < 0.00001f) return math.lengthsq(p - a);
            float t = math.clamp(math.dot(p - a, ab) / lenSq, 0f, 1f);
            float3 closest = a + ab * t;
            return math.lengthsq(p - closest);
        }

        public int PopDronesInRadius(Vector3 worldPoint, float radius)
        {
            if (!isAllocated) return 0;
            NativeArray<float3> readPos = useBufferA ? positionsA : positionsB;
            float3 pt = new float3(worldPoint.x, worldPoint.y, boidsConfig.zCenter);
            float rSq = radius * radius;
            int hitCount = 0;

            for (int i = 0; i < allocatedCount; i++)
            {
                if (aliveFlags[i] == 0) continue;
                float3 dPos = new float3(readPos[i].x, readPos[i].y, boidsConfig.zCenter);
                if (math.lengthsq(dPos - pt) <= rSq)
                {
                    PopDroneAtIndex(i, (Vector3)readPos[i]);
                    hitCount++;
                }
            }

            return hitCount;
        }

        private void PopDroneAtIndex(int index, Vector3 worldPos)
        {
            if (aliveFlags[index] == 0) return;
            aliveFlags[index] = 0;
            droneRoles[index] = 0;
            respawnTimers[index] = enableRespawn ? respawnDelay : 0f;
            activeAliveCount = Mathf.Max(0, activeAliveCount - 1);
            poppedCount++;
            activeSwoopIndices.Remove(index);
            activeReturnIndices.Remove(index);

            if (activeAliveCount <= 0 && !enableRespawn)
            {
                activeSwoopIndices.Clear();
                activeReturnIndices.Clear();
                isCloseEngulfActive = false;
                SetHitProxiesActive(false);
            }

            if (CombatFeedbackController.HasInstance && (Time.time - lastSparkTime) >= 0.04f)
            {
                lastSparkTime = Time.time;
                CombatFeedbackController.Instance.SpawnImpactSparks(worldPos, Vector3.up);
            }
        }

        private void UpdateStatsAndProxies(NativeArray<float3> positions, NativeArray<float3> velocities)
        {
            float3 sumPos = float3.zero;
            float sumSpd = 0f;
            int alive = 0;
            int stride = Mathf.Max(1, allocatedCount / 64);

            for (int i = 0; i < allocatedCount; i += stride)
            {
                if (aliveFlags[i] == 0) continue;
                sumPos += positions[i];
                sumSpd += math.length(velocities[i]);
                alive++;
            }

            if (alive > 0)
            {
                averageCenter = (Vector3)(sumPos / alive);
                averageSpeed = sumSpd / alive;
            }

            int proxyCount = hitProxies.Count;
            if (proxyCount > 0 && allocatedCount > 0)
            {
                if (activeAliveCount <= 0)
                {
                    SetHitProxiesActive(false);
                    return;
                }

                int step = Mathf.Max(1, allocatedCount / proxyCount);
                for (int p = 0; p < proxyCount; p++)
                {
                    MicroFlyerHitProxy proxy = hitProxies[p];
                    if (proxy == null) continue;

                    int sampleIdx = (p * step) % allocatedCount;
                    int foundIdx = -1;
                    for (int probe = 0; probe < allocatedCount; probe++)
                    {
                        int candidate = (sampleIdx + probe) % allocatedCount;
                        if (aliveFlags[candidate] != 0)
                        {
                            foundIdx = candidate;
                            break;
                        }
                    }

                    if (foundIdx >= 0)
                    {
                        if (!proxy.gameObject.activeSelf) proxy.gameObject.SetActive(true);
                        float3 pos = positions[foundIdx];
                        proxy.transform.position = new Vector3(pos.x, pos.y, boidsConfig.zCenter);
                    }
                    else
                    {
                        if (proxy.gameObject.activeSelf) proxy.gameObject.SetActive(false);
                    }
                }
            }
        }

        private void SetHitProxiesActive(bool active)
        {
            for (int i = 0; i < hitProxies.Count; i++)
            {
                if (hitProxies[i] != null && hitProxies[i].gameObject.activeSelf != active)
                {
                    hitProxies[i].gameObject.SetActive(active);
                }
            }
        }

        private void BuildVisualPool()
        {
            DisposeVisualPool();
            if (allocatedCount > 64) return;

            for (int i = 0; i < allocatedCount; i++)
            {
                GameObject vis;
                if (microFlyerPrefab != null)
                {
                    vis = Instantiate(microFlyerPrefab, transform);
                    vis.name = "MicroFlyerVisual_" + i;
                    Collider[] cols = vis.GetComponentsInChildren<Collider>(true);
                    for (int c = 0; c < cols.Length; c++)
                    {
                        Destroy(cols[c]);
                    }
                    Rigidbody[] rbs = vis.GetComponentsInChildren<Rigidbody>(true);
                    for (int r = 0; r < rbs.Length; r++)
                    {
                        Destroy(rbs[r]);
                    }
                }
                else
                {
                    vis = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                    vis.name = "MicroFlyerVisual_" + i;
                    vis.transform.SetParent(transform, false);
                    Collider col = vis.GetComponent<Collider>();
                    if (col != null) Destroy(col);
                    MeshRenderer mr = vis.GetComponent<MeshRenderer>();
                    if (mr != null && instancedMaterial != null) mr.sharedMaterial = instancedMaterial;
                }
                vis.transform.localScale = Vector3.one * boidsConfig.droneScale;
                visualDrones.Add(vis.transform);
            }
        }

        private void DisposeVisualPool()
        {
            for (int i = 0; i < visualDrones.Count; i++)
            {
                if (visualDrones[i] != null)
                {
                    Destroy(visualDrones[i].gameObject);
                }
            }
            visualDrones.Clear();
        }

        private void RenderInstancedSwarm()
        {
            if (visualDrones.Count == allocatedCount && allocatedCount > 0)
            {
                for (int i = 0; i < allocatedCount; i++)
                {
                    Transform vt = visualDrones[i];
                    if (vt == null) continue;
                    bool alive = aliveFlags[i] != 0;
                    if (vt.gameObject.activeSelf != alive)
                    {
                        vt.gameObject.SetActive(alive);
                    }
                    if (!alive) continue;

                    Matrix4x4 m = instanceMatrices[i];
                    vt.position = new Vector3(m.m03, m.m13, m.m23);
                    vt.rotation = m.rotation;
                    vt.localScale = Vector3.one * boidsConfig.droneScale;
                }
                return;
            }

            if (combinedMesh == null || instancedMaterial == null) return;

            int offset = 0;
            while (offset < allocatedCount)
            {
                int batchCount = Mathf.Min(MaxBatchSize, allocatedCount - offset);
                NativeArray<Matrix4x4>.Copy(instanceMatrices, offset, drawBatchBuffer, 0, batchCount);
                Graphics.DrawMeshInstanced(combinedMesh, 0, instancedMaterial, drawBatchBuffer, batchCount, null, UnityEngine.Rendering.ShadowCastingMode.Off, false, 0);
                offset += batchCount;
            }
        }
    }
}
