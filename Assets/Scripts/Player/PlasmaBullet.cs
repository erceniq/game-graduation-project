using UnityEngine;

public class PlasmaBullet : MonoBehaviour
{
    public float bulletSpeed;
    Rigidbody rb;

    public void Shoot(Vector3 direction)
    {
        rb = GetComponent<Rigidbody>();
        transform.up = direction;
        rb.linearVelocity = direction * bulletSpeed;
    }

    private void OnCollisionEnter(Collision collision)
    {
        int hitLayer = collision.collider.gameObject.layer;

        if (collision.collider.CompareTag("Reflective"))
        {
            if (collision.contactCount > 0)
            {
                Vector3 normal = collision.GetContact(0).normal;
                Vector3 reflectDirection = Vector3.Reflect(transform.up, normal).normalized;
                transform.up = reflectDirection;
                rb.linearVelocity = reflectDirection * bulletSpeed;
            }  
        }
        else 
        {
            Destroy(gameObject);
        }
    }
}
