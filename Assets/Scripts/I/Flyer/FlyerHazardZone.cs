using UnityEngine;
using HUMAN.Core;
using HUMAN.Combat;

namespace HUMAN.Flyer
{
    public class FlyerHazardZone : MonoBehaviour
    {
        private float duration = 3.5f;
        private float fadeOutDuration = 0.55f;
        private float radius = 1.6f;
        private float tickInterval = 0.5f;
        private float tickDamage = 6f;
        private float damageHeight = 0.90f;
        private float zLock = 0f;
        private Vector3 surfaceNormal = Vector3.up;
        private float elapsed = 0f;
        private float tickTimer = 0f;
        private bool isExtinguishing = false;
        private float baseLightIntensity = 5.2f;
        private float baseRingScale = 3.2f;
        private GameObject ownerRoot;
        private ParticleSystem flameCoreSystem;
        private ParticleSystem embersSystem;
        private Transform groundBaseTransform;
        private Renderer groundBaseRenderer;
        private Light fireLight;
        private MaterialPropertyBlock propBlock;

        private static GameObject defaultVfxPrefab;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        public Vector3 SurfaceNormal => surfaceNormal;
        public float Radius => radius;
        public float ZLock => zLock;
        public ParticleSystem FlameCoreSystem => flameCoreSystem;
        public ParticleSystem EmbersSystem => embersSystem;
        public Renderer GroundBaseRenderer => groundBaseRenderer;
        public Light FireLight => fireLight;

        public bool HasValidVfxMaterials
        {
            get
            {
                Renderer[] renderers = GetComponentsInChildren<Renderer>(true);
                if (renderers == null || renderers.Length == 0) return false;
                for (int i = 0; i < renderers.Length; i++)
                {
                    Material m = renderers[i] != null ? renderers[i].sharedMaterial : null;
                    if (m == null || m.shader == null) return false;
                    if (m.shader.name == "Hidden/InternalErrorShader") return false;
                }
                return true;
            }
        }

        public static void SetDefaultVfxPrefab(GameObject prefab)
        {
            if (prefab != null)
            {
                defaultVfxPrefab = prefab;
            }
        }

        public static FlyerHazardZone Spawn(
            Vector3 surfacePoint,
            Vector3 normal,
            float zPlane,
            GameObject owner,
            float zoneDuration,
            float zoneRadius,
            float damagePerTick,
            float interval,
            GameObject vfxPrefab = null)
        {
            Vector3 cleanNormal = normal.sqrMagnitude > 0.0001f ? normal.normalized : Vector3.up;
            Vector3 spawnPos = surfacePoint + cleanNormal * 0.03f;
            spawnPos.z = zPlane;

            GameObject go = new GameObject("FlyerHazardZone");
            go.transform.position = spawnPos;
            go.transform.rotation = Quaternion.FromToRotation(Vector3.up, cleanNormal);

            FlyerHazardZone zone = go.AddComponent<FlyerHazardZone>();
            zone.Initialize(cleanNormal, zPlane, owner, zoneDuration, zoneRadius, damagePerTick, interval, vfxPrefab);
            return zone;
        }

        public static FlyerHazardZone Spawn(Vector3 position, GameObject owner, float zoneDuration, float zoneRadius, float damagePerTick, float interval)
        {
            return Spawn(position, Vector3.up, position.z, owner, zoneDuration, zoneRadius, damagePerTick, interval, null);
        }

        private void Initialize(
            Vector3 normal,
            float zPlane,
            GameObject owner,
            float zoneDuration,
            float zoneRadius,
            float damagePerTick,
            float interval,
            GameObject vfxPrefab)
        {
            surfaceNormal = normal;
            zLock = zPlane;
            ownerRoot = owner;
            duration = Mathf.Max(0.5f, zoneDuration);
            radius = Mathf.Max(0.5f, zoneRadius);
            tickDamage = Mathf.Max(1f, damagePerTick);
            tickInterval = Mathf.Max(0.15f, interval);
            baseRingScale = radius * 2.15f;
            propBlock = new MaterialPropertyBlock();

            BuildVisuals(ResolveVfxPrefab(vfxPrefab));
            Destroy(gameObject, duration + fadeOutDuration + 0.25f);
        }

        private static GameObject ResolveVfxPrefab(GameObject explicitPrefab)
        {
            if (explicitPrefab != null) return explicitPrefab;
            if (defaultVfxPrefab != null) return defaultVfxPrefab;
#if UNITY_EDITOR
            defaultVfxPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/FlyerFireHazardVFX.prefab");
            return defaultVfxPrefab;
#else
            return null;
#endif
        }

        private void BuildVisuals(GameObject vfxPrefab)
        {
            if (vfxPrefab != null)
            {
                GameObject vfxInstance = Instantiate(vfxPrefab, transform, false);
                vfxInstance.name = "FlyerFireHazardVFX";
                vfxInstance.transform.localPosition = Vector3.zero;
                vfxInstance.transform.localRotation = Quaternion.identity;
                vfxInstance.transform.localScale = Vector3.one;

                Transform flameT = vfxInstance.transform.Find("FlameCore");
                if (flameT != null)
                {
                    flameCoreSystem = flameT.GetComponent<ParticleSystem>();
                    if (flameCoreSystem != null)
                    {
                        var shape = flameCoreSystem.shape;
                        shape.radius = radius * 0.72f;
                        var em = flameCoreSystem.emission;
                        em.rateOverTime = Mathf.Lerp(42f, 72f, Mathf.Clamp01((radius - 1.0f) / 1.5f));
                        flameCoreSystem.Play();
                    }
                }

                Transform embersT = vfxInstance.transform.Find("Embers");
                if (embersT != null)
                {
                    embersSystem = embersT.GetComponent<ParticleSystem>();
                    if (embersSystem != null)
                    {
                        var shape = embersSystem.shape;
                        shape.radius = radius * 0.75f;
                        embersSystem.Play();
                    }
                }

                groundBaseTransform = vfxInstance.transform.Find("GroundFireBase");
                if (groundBaseTransform != null)
                {
                    groundBaseTransform.localScale = new Vector3(baseRingScale, baseRingScale, 1f);
                    groundBaseRenderer = groundBaseTransform.GetComponent<Renderer>();
                }

                Transform lightT = vfxInstance.transform.Find("FirePointLight");
                if (lightT != null)
                {
                    fireLight = lightT.GetComponent<Light>();
                    if (fireLight != null)
                    {
                        fireLight.range = radius * 3.1f;
                        baseLightIntensity = fireLight.intensity;
                    }
                }
            }
            else
            {
                BuildFallbackVisuals();
            }
        }

        private void BuildFallbackVisuals()
        {
            Shader urpPart = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
            Material fallbackMat = new Material(urpPart);
            fallbackMat.color = new Color(1.0f, 0.45f, 0.08f, 0.9f);

            GameObject flameObj = new GameObject("FlameCore");
            flameObj.transform.SetParent(transform, false);
            flameObj.transform.localPosition = new Vector3(0f, 0.02f, 0f);
            flameObj.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);

            flameCoreSystem = flameObj.AddComponent<ParticleSystem>();
            flameCoreSystem.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = flameCoreSystem.main;
            main.playOnAwake = false;
            main.duration = duration;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.65f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.4f, 2.8f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.45f, 0.85f);
            main.startColor = new Color(1.0f, 0.55f, 0.10f, 0.95f);

            var shape = flameCoreSystem.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = radius * 0.72f;

            ParticleSystemRenderer psr = flameObj.GetComponent<ParticleSystemRenderer>();
            if (psr != null)
            {
                psr.sharedMaterial = fallbackMat;
                psr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            flameCoreSystem.Play();

            GameObject lightObj = new GameObject("FirePointLight");
            lightObj.transform.SetParent(transform, false);
            lightObj.transform.localPosition = new Vector3(0f, 0.65f, -0.30f);
            fireLight = lightObj.AddComponent<Light>();
            fireLight.type = LightType.Point;
            fireLight.color = new Color(1.0f, 0.42f, 0.08f, 1f);
            fireLight.range = radius * 3.1f;
            fireLight.intensity = baseLightIntensity;
        }

        private void Update()
        {
            Vector3 p = transform.position;
            if (Mathf.Abs(p.z - zLock) > 0.0005f)
            {
                p.z = zLock;
                transform.position = p;
            }

            elapsed += Time.deltaTime;
            float fade01 = elapsed <= duration
                ? 1f
                : Mathf.Clamp01(1f - ((elapsed - duration) / Mathf.Max(0.05f, fadeOutDuration)));

            float pulse = 1.0f + 0.06f * Mathf.Sin(Time.time * 9.5f);
            float flicker = 0.82f + 0.13f * Mathf.Sin(Time.time * 21.0f) + 0.07f * Mathf.Sin(Time.time * 37.0f + 1.1f);

            if (groundBaseTransform != null)
            {
                float s = baseRingScale * pulse * Mathf.Lerp(0.75f, 1.0f, fade01);
                groundBaseTransform.localScale = new Vector3(s, s, 1f);
            }

            if (groundBaseRenderer != null && propBlock != null)
            {
                Color c = new Color(1.0f, 0.82f, 0.55f, fade01 * Mathf.Clamp01(flicker));
                groundBaseRenderer.GetPropertyBlock(propBlock);
                propBlock.SetColor(BaseColorId, c);
                propBlock.SetColor(ColorId, c);
                groundBaseRenderer.SetPropertyBlock(propBlock);
            }

            if (fireLight != null)
            {
                fireLight.intensity = baseLightIntensity * fade01 * flicker;
            }

            if (!isExtinguishing)
            {
                tickTimer -= Time.deltaTime;
                if (tickTimer <= 0f)
                {
                    tickTimer = tickInterval;
                    ApplyZoneTickDamage();
                }

                if (elapsed >= duration)
                {
                    isExtinguishing = true;
                    if (flameCoreSystem != null) flameCoreSystem.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                    if (embersSystem != null) embersSystem.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                }
            }
            else if (elapsed >= duration + fadeOutDuration)
            {
                gameObject.SetActive(false);
                Destroy(gameObject);
            }
        }

        private void ApplyZoneTickDamage()
        {
            Vector3 boxCenter = transform.position + transform.up * (damageHeight * 0.5f);
            Vector3 halfExtents = new Vector3(radius, damageHeight * 0.5f, Mathf.Max(0.85f, radius * 0.55f));
            Collider[] hits = Physics.OverlapBox(boxCenter, halfExtents, transform.rotation, ~0, QueryTriggerInteraction.Collide);

            for (int i = 0; i < hits.Length; i++)
            {
                Collider col = hits[i];
                if (col == null) continue;
                if (ownerRoot != null && col.transform.IsChildOf(ownerRoot.transform)) continue;
                if (col.transform.root == null || !col.transform.root.CompareTag("Player")) continue;

                IDamageable damageable = col.GetComponent<IDamageable>() ?? col.GetComponentInParent<IDamageable>();
                if (damageable != null && damageable.IsAlive)
                {
                    DamageData dmg = new DamageData
                    {
                        Amount = tickDamage,
                        PoiseDamage = 4f,
                        HitPoint = col.ClosestPoint(boxCenter),
                        HitDirection = surfaceNormal,
                        Instigator = ownerRoot,
                        IsParryable = false,
                        OverrideKnockback = true,
                        KnockbackForce = 0.4f
                    };
                    damageable.TakeDamage(dmg);
                    if (CombatFeedbackController.HasInstance)
                    {
                        CombatFeedbackController.Instance.SpawnImpactSparks(dmg.HitPoint, surfaceNormal);
                    }
                    return;
                }
            }
        }
    }
}
