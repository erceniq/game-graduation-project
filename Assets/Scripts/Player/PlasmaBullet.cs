using System;
using UnityEngine;
using HUMAN.Core;
using HUMAN.Combat;
using HUMAN.Enemy;

public class PlasmaBullet : MonoBehaviour
{
    public float bulletSpeed = 30f;
    public float maxLifetime = 5f;
    public float sweepRadius = 0.30f;
    public int maxBounces = 5;

    private Rigidbody rb;
    private GameObject ownerRoot;
    private float damageAmount = 20f;
    private float poiseDamageAmount = 15f;
    private float zLock = 0f;
    private bool hasDealtDamage = false;
    private Vector3 lastPosition;
    private Vector3 travelDirection = Vector3.right;
    private bool hasShot = false;
    private int bounceCount = 0;
    private float lastBounceTime = -10f;
    private Collider lastBounceCollider;
    private int reflectiveLayerIndex = -1;

    public bool HasDealtDamage => hasDealtDamage;
    public int BounceCount => bounceCount;
    public Vector3 TravelDirection => travelDirection;

    public void Shoot(Vector3 direction)
    {
        Shoot(direction, null, damageAmount, poiseDamageAmount);
    }

    public void Shoot(Vector3 direction, GameObject owner, float damage, float poiseDamage)
    {
        rb = GetComponent<Rigidbody>();
        ownerRoot = owner;
        damageAmount = Mathf.Max(1f, damage);
        poiseDamageAmount = Mathf.Max(0f, poiseDamage);
        hasDealtDamage = false;
        bounceCount = 0;
        lastBounceTime = -10f;
        lastBounceCollider = null;
        reflectiveLayerIndex = LayerMask.NameToLayer("Reflective");

        // 2.5D duzlem hizalamasi (Z = 0 / dusmanlarla ayni duzlem)
        zLock = owner != null ? owner.transform.position.z : 0f;
        Vector3 startPos = transform.position;
        startPos.z = zLock;
        transform.position = startPos;
        lastPosition = startPos;

        // Hiz vektorunun Z bilesenini sifirla
        direction.z = 0f;
        if (direction.sqrMagnitude < 0.0001f)
        {
            direction = (owner != null && owner.transform.forward.x < 0f) ? Vector3.left : Vector3.right;
        }
        direction.Normalize();
        travelDirection = direction;

        // Oyuncunun kendi collider ve hurtbox'larini yoksay
        if (ownerRoot != null)
        {
            Collider[] bulletCols = GetComponentsInChildren<Collider>(true);
            Collider[] ownerCols = ownerRoot.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < bulletCols.Length; i++)
            {
                if (bulletCols[i] == null) continue;
                for (int j = 0; j < ownerCols.Length; j++)
                {
                    if (ownerCols[j] == null) continue;
                    Physics.IgnoreCollision(bulletCols[i], ownerCols[j], true);
                }
            }
        }

        transform.up = travelDirection;

        if (rb != null)
        {
            rb.useGravity = false;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            rb.constraints = RigidbodyConstraints.FreezePositionZ | RigidbodyConstraints.FreezeRotation;
            rb.linearVelocity = travelDirection * bulletSpeed;
        }

        hasShot = true;
        Destroy(gameObject, maxLifetime);
    }

    private bool IsReflective(Collider col)
    {
        if (col == null) return false;
        if (reflectiveLayerIndex < 0)
        {
            reflectiveLayerIndex = LayerMask.NameToLayer("Reflective");
        }

        if (col.CompareTag("Reflective")) return true;
        if (reflectiveLayerIndex >= 0 && col.gameObject.layer == reflectiveLayerIndex) return true;

        Transform parent = col.transform.parent;
        if (parent != null)
        {
            if (parent.CompareTag("Reflective")) return true;
            if (reflectiveLayerIndex >= 0 && parent.gameObject.layer == reflectiveLayerIndex) return true;
        }

        return false;
    }

    private bool TryReflect(Collider col, Vector3 hitPoint, Vector3 surfaceNormal)
    {
        if (col == lastBounceCollider && (Time.time - lastBounceTime) < 0.06f)
        {
            return true;
        }

        surfaceNormal.z = 0f;
        if (surfaceNormal.sqrMagnitude < 0.0001f)
        {
            return true;
        }
        surfaceNormal.Normalize();

        // Mermi yuzeyden zaten uzaklasiyorsa tekrar yansitma (duvar icinde ping-pong hatasini onler)
        if (Vector3.Dot(travelDirection, surfaceNormal) >= -0.001f)
        {
            return true;
        }

        if (bounceCount >= maxBounces)
        {
            DespawnBullet();
            return false;
        }

        Vector3 reflectDirection = Vector3.Reflect(travelDirection, surfaceNormal);
        reflectDirection.z = 0f;
        if (reflectDirection.sqrMagnitude < 0.0001f)
        {
            reflectDirection = -travelDirection;
        }
        reflectDirection.Normalize();

        bounceCount++;
        lastBounceTime = Time.time;
        lastBounceCollider = col;
        travelDirection = reflectDirection;
        transform.up = reflectDirection;

        // Mermi collider yaricapindan (0.12m) guvenli mesafe kadar disari cikar
        Vector3 safePos = new Vector3(hitPoint.x, hitPoint.y, zLock) + surfaceNormal * 0.22f;
        transform.position = safePos;
        lastPosition = safePos;

        if (rb != null)
        {
            rb.linearVelocity = reflectDirection * bulletSpeed;
        }

        return true;
    }

    private void FixedUpdate()
    {
        if (!hasShot || hasDealtDamage) return;

        // Z-ekseni pozisyon ve hiz kilit garantisi
        Vector3 currentPos = transform.position;
        if (Mathf.Abs(currentPos.z - zLock) > 0.0005f)
        {
            currentPos.z = zLock;
            transform.position = currentPos;
        }

        if (rb != null)
        {
            Vector3 vel = rb.linearVelocity;
            if (Mathf.Abs(vel.z) > 0.0005f || vel.sqrMagnitude < (bulletSpeed * bulletSpeed * 0.25f))
            {
                rb.linearVelocity = travelDirection * bulletSpeed;
            }
        }

        Vector3 step = currentPos - lastPosition;
        float dist = step.magnitude;
        if (dist > 0.01f)
        {
            Vector3 castDir = step / dist;

            // 1. Ince yansitici duvarlar icin kesin merkez Raycast (SphereCast geri sekme hatasi olmadan)
            RaycastHit[] rayHits = Physics.RaycastAll(lastPosition, castDir, dist + 0.14f, ~0, QueryTriggerInteraction.Collide);
            if (rayHits != null && rayHits.Length > 0)
            {
                Array.Sort(rayHits, (a, b) => a.distance.CompareTo(b.distance));
                for (int i = 0; i < rayHits.Length; i++)
                {
                    Collider col = rayHits[i].collider;
                    if (col == null) continue;
                    if (col.transform.IsChildOf(transform)) continue;
                    if (ownerRoot != null && col.transform.IsChildOf(ownerRoot.transform)) continue;

                    if (IsReflective(col))
                    {
                        TryReflect(col, rayHits[i].point, rayHits[i].normal);
                        return;
                    }
                    break;
                }
            }

            // 2. Anti-tunneling taramasi: Hizli merminin tek karede dusman Trigger/Hurtbox icinden atlamasini onler
            RaycastHit[] hits = Physics.SphereCastAll(lastPosition, sweepRadius, castDir, dist, ~0, QueryTriggerInteraction.Collide);
            if (hits != null && hits.Length > 0)
            {
                Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
                for (int i = 0; i < hits.Length; i++)
                {
                    Collider col = hits[i].collider;
                    if (col == null) continue;
                    if (col.transform.IsChildOf(transform)) continue;
                    if (ownerRoot != null && col.transform.IsChildOf(ownerRoot.transform)) continue;

                    IDamageable damageable = col.GetComponent<IDamageable>() ?? col.GetComponentInParent<IDamageable>();
                    if (damageable != null && damageable.IsAlive)
                    {
                        TryDamageCollider(col, hits[i].point != Vector3.zero ? hits[i].point : currentPos);
                        DespawnBullet();
                        return;
                    }
                }
            }
        }

        lastPosition = currentPos;
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (collision == null || collision.collider == null) return;
        if (ownerRoot != null && collision.collider.transform.IsChildOf(ownerRoot.transform)) return;

        if (IsReflective(collision.collider))
        {
            Vector3 hitPoint = collision.contactCount > 0 ? collision.GetContact(0).point : transform.position;
            Vector3 normal = collision.contactCount > 0 ? collision.GetContact(0).normal : -travelDirection;
            TryReflect(collision.collider, hitPoint, normal);
            return;
        }

        Vector3 impactPoint = collision.contactCount > 0 ? collision.GetContact(0).point : transform.position;
        TryDamageCollider(collision.collider, impactPoint);
        DespawnBullet();
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other == null) return;
        if (ownerRoot != null && other.transform.IsChildOf(ownerRoot.transform)) return;

        if (IsReflective(other))
        {
            Vector3 closest = other.ClosestPoint(transform.position);
            Vector3 normal = transform.position - closest;
            if (normal.sqrMagnitude < 0.0001f)
            {
                if (Physics.Raycast(lastPosition, travelDirection, out RaycastHit rayHit, 2f, ~0, QueryTriggerInteraction.Collide) && rayHit.collider == other)
                {
                    closest = rayHit.point;
                    normal = rayHit.normal;
                }
                else
                {
                    normal = -travelDirection;
                }
            }
            TryReflect(other, closest, normal);
            return;
        }

        IDamageable damageable = other.GetComponent<IDamageable>() ?? other.GetComponentInParent<IDamageable>();
        if (damageable != null && damageable.IsAlive)
        {
            TryDamageCollider(other, other.ClosestPoint(transform.position));
            DespawnBullet();
        }
    }

    private void DespawnBullet()
    {
        Collider[] cols = GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < cols.Length; i++)
        {
            if (cols[i] != null) cols[i].enabled = false;
        }
        if (rb != null) rb.linearVelocity = Vector3.zero;
        gameObject.SetActive(false);
        Destroy(gameObject);
    }

    private void TryDamageCollider(Collider hitCollider, Vector3 hitPoint)
    {
        if (hasDealtDamage || hitCollider == null) return;

        IDamageable damageable = hitCollider.GetComponent<IDamageable>() ?? hitCollider.GetComponentInParent<IDamageable>();
        if (damageable == null || !damageable.IsAlive) return;

        hasDealtDamage = true;

        Vector3 hitDir = transform.up;
        hitDir.z = 0f;
        if (hitDir.sqrMagnitude < 0.0001f) hitDir = Vector3.right;
        hitDir.Normalize();

        DamageData dmg = new DamageData
        {
            Amount = damageAmount,
            PoiseDamage = poiseDamageAmount,
            HitPoint = hitPoint,
            HitDirection = hitDir,
            Instigator = ownerRoot != null ? ownerRoot : gameObject,
            IsParryable = false
        };

        EnemyBrain enemyBrain = hitCollider.GetComponentInParent<EnemyBrain>();
        bool enemyParrying = enemyBrain != null && enemyBrain.IsParryStanceActive;

        damageable.TakeDamage(dmg);

        if (!(damageable is Hurtbox))
        {
            IPoiseDamageable poiseTarget = hitCollider.GetComponent<IPoiseDamageable>() ?? hitCollider.GetComponentInParent<IPoiseDamageable>();
            if (poiseTarget != null) poiseTarget.TakePoiseDamage(poiseDamageAmount);
        }

        if (!enemyParrying && CombatFeedbackController.HasInstance)
        {
            CombatFeedbackController.Instance.TriggerEnemyHitFeedback(hitCollider.transform.root.gameObject, hitPoint, hitDir);
        }
    }
}
