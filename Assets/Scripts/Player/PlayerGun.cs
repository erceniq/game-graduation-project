using System;
using System.Collections;
using TMPro;
using Unity.Mathematics;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using HUMAN.Core;
using HUMAN.Combat;
using HUMAN.Enemy;

public class PlayerGun : MonoBehaviour
{
    [Header("Essentials")]
    PlayerInputHandler inputHandler;
    PlayerEnergy playerEnergy;
    public LayerMask enemyLayer;

    [Header("Arm Movement")]
    public Transform shoulderPivot;
    public Transform elbowPivot;

    [Header("Gun Stuff")]
    public GameObject bulletPrefab;
    [SerializeField] Transform gunTip;
    public Guns guns;
    float currentfireRate;
    float fireTimer;
    bool triggerReleased;
    float currentGunPenaltyTime;
    public bool isSlowed;

    [Header("Demo")]
    public Guns[] gunsList;
    private float lastShotTime;

    [Header("Effects")]
    AudioSource audioSource;
    public TrailRenderer bulletTrailPrefab;
    public float trailSpeed = 150f;

    public TextMeshPro damageText;
    public float textMultiplier = 1f;

    private void Start()
    {
        audioSource = GetComponent<AudioSource>();
        inputHandler = GetComponent<PlayerInputHandler>();
        playerEnergy = GetComponent<PlayerEnergy>();
        currentfireRate = guns != null && guns.gunFireRate > 0f ? guns.gunFireRate : 1f;
        fireTimer = 0f;
        currentGunPenaltyTime = 0f;
    }

    private void Update()
    {
        if (Time.timeScale <= 0f) return;
        if (UIManager.Instance != null && UIManager.Instance.currentGameState == GameState.UI) return;

        GunShoot();

        //demo
        GunSwitch();

        //timer
        if (Time.time >= currentGunPenaltyTime)
        {
            isSlowed = false;
        }
        else
        {
            isSlowed = true;
        }
    }

    private void LateUpdate()
    {
        if (Time.timeScale <= 0f) return;
        Aim();
    }

    private bool TryGetMouseWorldOnPlane(float zPlane, out Vector3 worldPoint)
    {
        worldPoint = Vector3.zero;
        if (Camera.main == null || Mouse.current == null) return false;

        Vector2 screenPos = Mouse.current.position.ReadValue();
        Ray ray = Camera.main.ScreenPointToRay(new Vector3(screenPos.x, screenPos.y, 0f));
        Plane aimPlane = new Plane(Vector3.forward, new Vector3(0f, 0f, zPlane));
        if (aimPlane.Raycast(ray, out float enter) && enter > 0f)
        {
            worldPoint = ray.GetPoint(enter);
            worldPoint.z = zPlane;
            return true;
        }

        return false;
    }

    private void Aim()
    {
        if (UIManager.Instance != null && UIManager.Instance.currentGameState == GameState.UI) return;
        if (Camera.main == null || Mouse.current == null || shoulderPivot == null || elbowPivot == null) return;

        if (!TryGetMouseWorldOnPlane(shoulderPivot.position.z, out Vector3 mouseWorldPosition)) return;

        Vector3 direction = mouseWorldPosition - shoulderPivot.position;
        direction.z = 0f;
        if (direction.sqrMagnitude < 0.0001f) return;

        float radian = Mathf.Atan2(direction.y, direction.x);
        float angle = radian * Mathf.Rad2Deg;

        // Quaternion cift-ortu (double-cover) kaynakli yanlis yon hatasini onlemek icin transform.forward.x kullan
        bool facingRight = transform.forward.x >= 0f;

        float shoulderBendingMultiplier = Mathf.Pow(Mathf.Sin(radian), 2);
        float elbowBendingMultiplier = Mathf.Pow(Mathf.Cos(radian), 2);

        Quaternion targetRot;
        if (facingRight)
        {
            targetRot = angle > 90f || angle < -90f
                ? Quaternion.LookRotation(direction.normalized, Vector3.up)
                : Quaternion.LookRotation(direction.normalized, Vector3.down);
        }
        else
        {
            targetRot = angle > 90f || angle < -90f
                ? Quaternion.LookRotation(direction.normalized, Vector3.down)
                : Quaternion.LookRotation(direction.normalized, Vector3.up);
        }

        shoulderPivot.rotation = targetRot * Quaternion.Euler(90f * shoulderBendingMultiplier, 0f, 0f);
        elbowPivot.localRotation = Quaternion.Euler(90f * elbowBendingMultiplier, 0f, 0f);
    }

    private void GunShoot()
    {
        if (inputHandler == null || guns == null) return;

        if (!inputHandler.gunShooting)
        {
            triggerReleased = true;
        }

        if (guns.gunType == GunType.Automatic)
        {
            if (inputHandler.gunShooting)
            {
                GunCheck();
            }
        }
        else
        {
            if (inputHandler.gunShooting && triggerReleased)
            {
                GunCheck();
                triggerReleased = false;
            }
        }
    }

    private void GetAlignedFireOriginAndDirection(out Vector3 fireOrigin, out Vector3 baseDirection)
    {
        float zPlane = transform.position.z;

        // GunTip'in X/Y konumunu koru, Z koordinatini dusmanlarla ayni 2.5D duzleme (Z = 0) hizala
        fireOrigin = gunTip != null ? gunTip.position : (transform.position + Vector3.up * 0.5f);
        fireOrigin.z = zPlane;

        // LateUpdate gecikmesi veya kol bukulmesi nedeniyle merminin arkaya gitmesini onlemek icin
        // dogrudan Z=zPlane uzerindeki imlec hedefine yonlen
        if (TryGetMouseWorldOnPlane(zPlane, out Vector3 cursorWorld))
        {
            Vector3 toCursor = cursorWorld - fireOrigin;
            toCursor.z = 0f;
            if (toCursor.sqrMagnitude > 0.04f)
            {
                baseDirection = toCursor.normalized;
                return;
            }

            if (shoulderPivot != null)
            {
                Vector3 shoulderPos = shoulderPivot.position;
                shoulderPos.z = zPlane;
                Vector3 fromShoulder = cursorWorld - shoulderPos;
                fromShoulder.z = 0f;
                if (fromShoulder.sqrMagnitude > 0.01f)
                {
                    baseDirection = fromShoulder.normalized;
                    return;
                }
            }
        }

        // Fallback (imlec yoksa): karakterin baktigi yone dogru Z = 0 duzleminde ates et
        baseDirection = new Vector3(transform.forward.x >= 0f ? 1f : -1f, 0f, 0f);
    }

    private bool RaycastIgnoringOwner(Vector3 origin, Vector3 direction, float range, out RaycastHit bestHit)
    {
        RaycastHit[] hits = Physics.RaycastAll(origin, direction, range, ~0, QueryTriggerInteraction.Collide);
        Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

        bool hasSolidHit = false;
        RaycastHit solidHit = default;
        float maxEnemyDist = range;

        for (int i = 0; i < hits.Length; i++)
        {
            Collider col = hits[i].collider;
            if (col == null) continue;

            // Oyuncunun kendi collider / hurtbox parcalarini yoksay
            if (col.transform.IsChildOf(transform)) continue;

            IDamageable dmgCheck = col.GetComponent<IDamageable>() ?? col.GetComponentInParent<IDamageable>();
            if (col.isTrigger && dmgCheck == null) continue;

            if (dmgCheck != null)
            {
                bestHit = hits[i];
                return true;
            }

            if (!hasSolidHit)
            {
                hasSolidHit = true;
                solidHit = hits[i];
                maxEnemyDist = hits[i].distance;
                break;
            }
        }

        // 2.5D bas/omuz kenari ve hafif Z-ofset isabet toleransi: duvara carpmadan onceki mesafede SphereCast ile IDamageable tara
        RaycastHit[] sphereHits = Physics.SphereCastAll(origin, 0.18f, direction, maxEnemyDist, ~0, QueryTriggerInteraction.Collide);
        if (sphereHits != null && sphereHits.Length > 0)
        {
            Array.Sort(sphereHits, (a, b) => a.distance.CompareTo(b.distance));
            for (int i = 0; i < sphereHits.Length; i++)
            {
                Collider col = sphereHits[i].collider;
                if (col == null || col.transform.IsChildOf(transform)) continue;

                IDamageable dmgCheck = col.GetComponent<IDamageable>() ?? col.GetComponentInParent<IDamageable>();
                if (dmgCheck != null && dmgCheck.IsAlive)
                {
                    bestHit = sphereHits[i];
                    if (bestHit.point == Vector3.zero)
                    {
                        bestHit.point = origin + direction * sphereHits[i].distance;
                    }
                    return true;
                }
            }
        }

        if (hasSolidHit)
        {
            bestHit = solidHit;
            return true;
        }

        bestHit = default;
        return false;
    }

    private void ApplyHitscanDamage(Collider hitCollider, Vector3 hitPoint, Vector3 hitDirection, float damageAmount)
    {
        if (hitCollider == null) return;

        IDamageable damageable = hitCollider.GetComponent<IDamageable>() ?? hitCollider.GetComponentInParent<IDamageable>();
        if (damageable == null || !damageable.IsAlive) return;

        float poiseDmg = damageAmount * 0.6f;
        DamageData dmg = new DamageData
        {
            Amount = damageAmount,
            PoiseDamage = poiseDmg,
            HitPoint = hitPoint,
            HitDirection = hitDirection,
            Instigator = gameObject,
            IsParryable = false
        };

        EnemyBrain enemyBrain = hitCollider.GetComponentInParent<EnemyBrain>();
        bool enemyParrying = enemyBrain != null && enemyBrain.IsParryStanceActive;

        damageable.TakeDamage(dmg);

        if (!(damageable is Hurtbox))
        {
            IPoiseDamageable poiseTarget = hitCollider.GetComponent<IPoiseDamageable>() ?? hitCollider.GetComponentInParent<IPoiseDamageable>();
            if (poiseTarget != null) poiseTarget.TakePoiseDamage(poiseDmg);
        }

        if (!enemyParrying && CombatFeedbackController.HasInstance)
        {
            CombatFeedbackController.Instance.TriggerEnemyHitFeedback(hitCollider.transform.root.gameObject, hitPoint, hitDirection);
        }
    }

    private void GunCheck()
    {
        if (inputHandler.gunShooting && Time.time >= fireTimer)
        {
            if (playerEnergy != null && !playerEnergy.HasEnoughEnergy(guns.gunEnergyDrain))
            {
                return;
            }

            lastShotTime = Time.time;

            if (playerEnergy != null) playerEnergy.GunEnergyUsage(guns.gunEnergyDrain);
            if (audioSource != null && guns.gunSound != null) audioSource.PlayOneShot(guns.gunSound);

            currentGunPenaltyTime = Time.time + guns.gunMovementPenaltyTimer;

            GetAlignedFireOriginAndDirection(out Vector3 fireOrigin, out Vector3 baseDirection);

            switch (guns.gunType)
            {
                case GunType.Automatic:
                {
                    float randomRangeY = UnityEngine.Random.Range(-guns.gunSpread, guns.gunSpread);
                    Vector3 direction = baseDirection + new Vector3(0f, randomRangeY, 0f);
                    direction.z = 0f;
                    direction.Normalize();

                    if (RaycastIgnoringOwner(fireOrigin, direction, guns.gunRange, out RaycastHit hit))
                    {
                        float hitDistance = Vector3.Distance(fireOrigin, hit.point);
                        float gunDamageFinal = Mathf.Max(1f, Mathf.RoundToInt(guns.gunDamage - (guns.gunDamage * ((0f + hitDistance) / (guns.gunRange * 2f)))));

                        ApplyHitscanDamage(hit.collider, hit.point, direction, gunDamageFinal);

                        if (damageText != null)
                        {
                            TextMeshPro damageTextEffect = Instantiate(damageText, hit.point + Vector3.up * 0.3f, Quaternion.identity);
                            float fontSize = Mathf.Clamp(gunDamageFinal * 3f, 4f, 20f);
                            damageTextEffect.fontSize = fontSize * textMultiplier;
                            damageTextEffect.text = gunDamageFinal.ToString();
                        }

                        if (bulletTrailPrefab != null)
                        {
                            TrailRenderer trail = Instantiate(bulletTrailPrefab, fireOrigin, Quaternion.identity);
                            StartCoroutine(SpawnTrail(trail, hit.point));
                        }

                        if (guns.gunParticle != null)
                        {
                            Renderer hitRenderer = hit.collider.GetComponent<Renderer>();
                            ParticleSystem spawnedParticle = Instantiate(guns.gunParticle, hit.point, Quaternion.LookRotation(-direction));
                            ParticleSystemRenderer psRenderer = spawnedParticle.GetComponent<ParticleSystemRenderer>();
                            if (psRenderer != null && hitRenderer != null)
                            {
                                psRenderer.sharedMaterial = hitRenderer.sharedMaterial;
                            }
                            Destroy(spawnedParticle.gameObject, 2f);
                        }
                    }
                    else
                    {
                        Vector3 endPoint = fireOrigin + direction * guns.gunRange;
                        endPoint.z = transform.position.z;
                        if (bulletTrailPrefab != null)
                        {
                            TrailRenderer trail = Instantiate(bulletTrailPrefab, fireOrigin, Quaternion.identity);
                            StartCoroutine(SpawnTrail(trail, endPoint));
                        }
                    }
                    break;
                }

                case GunType.Shotgun:
                {
                    for (int i = 0; i < guns.gunProjectileNumber; i++)
                    {
                        float randomRangeY2 = UnityEngine.Random.Range(-guns.gunSpread, guns.gunSpread);
                        Vector3 direction2 = baseDirection + new Vector3(0f, randomRangeY2, 0f);
                        direction2.z = 0f;
                        direction2.Normalize();

                        if (RaycastIgnoringOwner(fireOrigin, direction2, guns.gunRange, out RaycastHit hit2))
                        {
                            float hitDistance = Vector3.Distance(fireOrigin, hit2.point);
                            float gunDamageFinal = Mathf.Max(1f, Mathf.RoundToInt(guns.gunDamage - (guns.gunDamage * ((0f + hitDistance) / guns.gunRange))));

                            ApplyHitscanDamage(hit2.collider, hit2.point, direction2, gunDamageFinal);

                            if (damageText != null)
                            {
                                TextMeshPro damageTextEffect = Instantiate(damageText, hit2.point + Vector3.up * 0.3f, Quaternion.identity);
                                float fontSize = Mathf.Clamp(gunDamageFinal * 3f, 4f, 20f);
                                damageTextEffect.fontSize = fontSize * textMultiplier;
                                damageTextEffect.text = gunDamageFinal.ToString();
                            }

                            if (bulletTrailPrefab != null)
                            {
                                TrailRenderer trail = Instantiate(bulletTrailPrefab, fireOrigin, Quaternion.identity);
                                StartCoroutine(SpawnTrail(trail, hit2.point));
                            }

                            if (guns.gunParticle != null)
                            {
                                Renderer hitRenderer2 = hit2.collider.GetComponent<Renderer>();
                                ParticleSystem spawnedParticle2 = Instantiate(guns.gunParticle, hit2.point, Quaternion.LookRotation(-direction2));
                                ParticleSystemRenderer psRenderer2 = spawnedParticle2.GetComponent<ParticleSystemRenderer>();
                                if (psRenderer2 != null && hitRenderer2 != null)
                                {
                                    psRenderer2.sharedMaterial = hitRenderer2.sharedMaterial;
                                }
                                Destroy(spawnedParticle2.gameObject, 2f);
                            }
                        }
                        else
                        {
                            Vector3 endPoint = fireOrigin + direction2 * guns.gunRange;
                            endPoint.z = transform.position.z;
                            if (bulletTrailPrefab != null)
                            {
                                TrailRenderer trail = Instantiate(bulletTrailPrefab, fireOrigin, Quaternion.identity);
                                StartCoroutine(SpawnTrail(trail, endPoint));
                            }
                        }
                    }
                    break;
                }

                case GunType.Plasma:
                {
                    if (bulletPrefab != null)
                    {
                        GameObject bullet = Instantiate(bulletPrefab, fireOrigin, Quaternion.identity);
                        PlasmaBullet plasmaBullet = bullet.GetComponent<PlasmaBullet>();
                        if (plasmaBullet != null)
                        {
                            float plasmaDmg = Mathf.Max(guns.gunDamage, 15f);
                            plasmaBullet.Shoot(baseDirection, gameObject, plasmaDmg, plasmaDmg * 0.6f);
                        }
                    }
                    break;
                }
            }

            fireTimer = Time.time + (1f / currentfireRate);
        }
    }

    private IEnumerator SpawnTrail(TrailRenderer trail, Vector3 targetPoint)
    {
        if (trail == null) yield break;

        while (trail != null && Vector3.Distance(trail.transform.position, targetPoint) > 0.01f)
        {
            trail.transform.position = Vector3.MoveTowards(
                trail.transform.position,
                targetPoint,
                trailSpeed * Time.deltaTime
            );
            yield return null;
        }

        if (trail != null)
        {
            trail.transform.position = targetPoint;
            Destroy(trail.gameObject, Mathf.Max(0.15f, trail.time + 0.05f));
        }
    }

    private void GunSwitch()
    {
        if (gunsList == null || gunsList.Length == 0 || inputHandler == null) return;

        if (inputHandler.pressed1 && gunsList.Length > 0)
        {
            guns = gunsList[0];
            inputHandler.gunShooting = false;
            currentfireRate = guns.gunFireRate;
            fireTimer = Mathf.Max(fireTimer, Time.time + 0.1f);
        }
        else if (inputHandler.pressed2 && gunsList.Length > 1)
        {
            guns = gunsList[1];
            inputHandler.gunShooting = false;
            currentfireRate = guns.gunFireRate;
            fireTimer = Mathf.Max(fireTimer, Time.time + 0.1f);
        }
        else if (inputHandler.pressed3 && gunsList.Length > 2)
        {
            guns = gunsList[2];
            inputHandler.gunShooting = false;
            currentfireRate = guns.gunFireRate;
            fireTimer = Mathf.Max(fireTimer, Time.time + 0.1f);
        }
        else if (inputHandler.pressed4 && gunsList.Length > 3)
        {
            guns = gunsList[3];
            inputHandler.gunShooting = false;
            currentfireRate = guns.gunFireRate;
            fireTimer = Mathf.Max(fireTimer, Time.time + 0.1f);
        }
    }
}
