using UnityEngine;

public class Test : MonoBehaviour
{

    SphereCollider targetCollider;
    public Material targetMaterial;

    private static readonly int SphereCenterID = Shader.PropertyToID("_sphereCenter");
    private static readonly int SphereRadiusID = Shader.PropertyToID("_sphereRadius");

    private void Start()
    {
        targetCollider = GetComponent<SphereCollider>();
    }
    private void Update()
    {
        if (targetCollider == null || targetMaterial == null) return;

        Vector3 worldCenter = targetCollider.transform.TransformPoint(targetCollider.center);

 
        Vector3 lossyScale = targetCollider.transform.lossyScale;
        float maxScale = Mathf.Max(Mathf.Abs(lossyScale.x), Mathf.Abs(lossyScale.y), Mathf.Abs(lossyScale.z));
        float worldRadius = targetCollider.radius * maxScale;

        targetMaterial.SetVector(SphereCenterID, worldCenter);
        targetMaterial.SetFloat(SphereRadiusID, worldRadius);
    }
}
