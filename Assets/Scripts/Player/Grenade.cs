using UnityEngine;

public class Grenade : MonoBehaviour
{
    bool exploded;
    public float grenadeSpeed = 100f;
    public float explosionRadius = 3f;
    public float damageMultiplier = 5f;
    public float explosionTimer = 2f;
    public float prefabDeathTimer = 2f;
    Rigidbody rb;


    private void Awake()
    {
        explosionTimer += Time.time;
        rb = GetComponent<Rigidbody>();
    }

    private void Update()
    {
        if (explosionTimer < Time.time)
        {
            Explosion();
        }
    }
    public void Shoot(Vector3 direction )
    {
        rb.AddForce(grenadeSpeed * direction, ForceMode.Impulse);
    }

    private void Explosion()
    {
        if(exploded)return;
        Collider[] hits = Physics.OverlapSphere(transform.position, explosionRadius);
        foreach (Collider hit in hits)
        {
            Debug.Log("bruh");
            float damage = Mathf.Round(Mathf.Clamp(explosionRadius - Vector3.Distance(transform.position, hit.ClosestPoint(transform.position)), 0f, 10f)*damageMultiplier);

            if (hit.TryGetComponent(out EnemyHealth enemyHealth)) 
            {
                enemyHealth.DamageEnemy(damage);
            } 

            if (hit.TryGetComponent(out BreakableWall breakableWall))
            {
                breakableWall.BreakWall();
            }

        }
        exploded = true;
    }
}
