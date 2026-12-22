using UnityEngine;

public class Shock : MonoBehaviour
{
    private SphereCollider sphereCollider;
    private ParticleSystem ps;
    private ParticleSystem.MainModule psMain;

    [SerializeField] private float radiusMin = 1f;
    [SerializeField] private float radiusMax = 4f;
    [SerializeField] private float scaleMultiplier = 1f;
    private float currentRadius;

    private const float MinLifetime = 0.03f;
    private const float MaxLifetime = 0.57f;
    bool maxScaleReached;
    

    private void Awake()
    {
        sphereCollider = GetComponent<SphereCollider>();
        ps = GetComponent<ParticleSystem>();
        psMain = ps.main;

        currentRadius = radiusMin;
        sphereCollider.radius = currentRadius;
        psMain.startLifetime = MinLifetime;
    }

    void FixedUpdate()
    {
        if (maxScaleReached) return;
        if (sphereCollider.radius >= radiusMax)
        {
            maxScaleReached = true;
            Destroy(this.gameObject, 1f);
            return;
        }
        

        currentRadius += Time.fixedDeltaTime * scaleMultiplier;
        float clampedRadius = Mathf.Min(currentRadius, radiusMax);

        sphereCollider.radius = clampedRadius;

        float progress = Mathf.InverseLerp(radiusMin, radiusMax, clampedRadius);
        psMain.startLifetime = Mathf.Lerp(MinLifetime, MaxLifetime, progress);
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.TryGetComponent<EnemyHealth>(out EnemyHealth enemyHealth))
        {
            radiusMax = 0f;
            Debug.Log("bra");
            Destroy(this.gameObject, 1f);
        }

        if (other.TryGetComponent<ElectricSwitch>(out ElectricSwitch electricSwitch))
        {
            radiusMax = 0f;
            electricSwitch.LightSwitch();
            Destroy(this.gameObject, 1f);
        }
    }
}
