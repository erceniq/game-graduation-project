using System;
using Unity.VisualScripting;
using UnityEngine;

public class Missile : MonoBehaviour
{
    public Transform target;
    public float speed = 5f;
    public float rotationSpeed = 30f;
    public float frequency = 1f;
    public float offsetMultiplier = 1f;
    public float timerSeconds;
    public float missileDamage = 10f;
    float timer=0f;
    ParticleSystem explosionEffect;
    Rigidbody rb;
    Collider colliderMissile;
    private void Start()
    {
        colliderMissile=GetComponentInChildren<Collider>();
        rb = GetComponent<Rigidbody>();
    }
    private void Update()
    {
        if (timer <= Time.time && timer > 0f)
        {
            DeleteRemains();
        }
    }

    private void DeleteRemains()
    {
        Destroy(gameObject);
    }

    private void FixedUpdate()
    {
        if (target == null) return;
        if (rb.isKinematic) return;

        
        Vector3 forward = rb.rotation * Vector3.forward;
        rb.linearVelocity = forward * speed;
        Vector3 direction = (target.position - rb.position).normalized;

        float randomOffset = Mathf.Sin(Time.time * frequency) * offsetMultiplier;
        Vector3 finalDirection = new Vector3(0f, randomOffset, 0f) + direction;

        if (finalDirection != Vector3.zero)
        {
            var rotation = Quaternion.LookRotation(finalDirection);
            Quaternion rotation2 = Quaternion.RotateTowards(rb.rotation, rotation, rotationSpeed * Time.fixedDeltaTime);
            Vector3 finalRotation = rotation2.eulerAngles;
            rb.MoveRotation(Quaternion.Euler(finalRotation ));
        }
        /*
        Vector3 forward = rb.rotation * Vector3.forward;
        rb.linearVelocity = forward * speed;
        Vector3 direction = (target.position - rb.position).normalized;
        float randomOffset = Mathf.Sin(Time.time * frequency) * offsetMultiplier;
        Vector3 finalDirection = new Vector3(direction.x, direction.y + randomOffset, 0f);

        if (finalDirection != Vector3.zero)
        {
            float angleX = Mathf.Atan2(-finalDirection.y, finalDirection.x) * Mathf.Rad2Deg;
            Quaternion rotation = Quaternion.Euler(0f, 90f, 0f) * Quaternion.AngleAxis(angleX, Vector3.right);
            Quaternion rotation2 = Quaternion.RotateTowards(rb.rotation, rotation, rotationSpeed * Time.fixedDeltaTime);
            rb.MoveRotation(rotation2);
        }
        */
    }

    private void OnCollisionEnter(Collision collision)
    {
        rb.isKinematic = true;
        TryGetComponent<EnemyHealth>(out EnemyHealth enemy);
        if (enemy != null) enemy.DamageEnemy(missileDamage);
        
        MeshRenderer meshRenderer = GetComponentInChildren<MeshRenderer>();
        meshRenderer.enabled = false;
        colliderMissile.enabled = false;
    }
}
