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

    private Rigidbody rb;
    private GameObject ownerRoot;
    private float damageAmount = 20f;
    private float poiseDamageAmount = 15f;
    private float zLock = 0f;
    private bool hasDealtDamage = false;
    private Vector3 lastPosition;
    private bool hasShot = false;

    public bool HasDealtDamage => hasDealtDamage;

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

        transform.up = direction;

        if (rb != null)
        {
            rb.useGravity = false;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            rb.constraints = RigidbodyConstraints.FreezePositionZ | RigidbodyConstraints.FreezeRotation;
            rb.linearVelocity = direction * bulletSpeed;
        }

        hasShot = true;
        Destroy(gameObject, maxLifetime);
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

        if (rb != null && Mathf.Abs(rb.linearVelocity.z) > 0.0005f)
        {
            Vector3 vel = rb.linearVelocity;
            vel.z = 0f;
            rb.linearVelocity = vel;
        }

        // Anti-tunneling taramasi: Hizli merminin tek karede dusman Trigger/Hurtbox veya ince collider icinden atlamasini onler
        Vector3 step = currentPos - lastPosition;
        float dist = step.magnitude;
        if (dist > 0.01f)
        {
            RaycastHit[] hits = Physics.SphereCastAll(lastPosition, sweepRadius, step / dist, dist, ~0, QueryTriggerInteraction.Collide);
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

        if (collision.collider.CompareTag("Reflective"))
        {
            if (collision.contactCount > 0)
            {
                Vector3 normal = collision.GetContact(0).normal;
                normal.z = 0f;
                if (normal.sqrMagnitude < 0.0001f) normal = -transform.up;
                normal.Normalize();

                Vector3 reflectDirection = Vector3.Reflect(transform.up, normal);
                reflectDirection.z = 0f;
                reflectDirection.Normalize();

                transform.up = reflectDirection;
                if (rb != null)
                {
                    rb.linearVelocity = reflectDirection * bulletSpeed;
                }
            }
            return;
        }

        Vector3 hitPoint = collision.contactCount > 0 ? collision.GetContact(0).point : transform.position;
        TryDamageCollider(collision.collider, hitPoint);
        DespawnBullet();
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other == null) return;
        if (ownerRoot != null && other.transform.IsChildOf(ownerRoot.transform)) return;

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
