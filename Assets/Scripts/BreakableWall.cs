using UnityEngine;

public class BreakableWall : MonoBehaviour
{
    Rigidbody[] bodies;
    
    public void BreakWall()
    {
        bodies = new Rigidbody[transform.childCount];

        MeshRenderer meshRenderer = GetComponent<MeshRenderer>();
        meshRenderer.enabled = false;
        for (int i = 0; i < transform.childCount; i++)
        {
            transform.GetChild(i).gameObject.SetActive(true);
            if (transform.GetChild(i).TryGetComponent<Rigidbody>(out Rigidbody rb))
            {

                bodies[i] = rb;
                rb.isKinematic = false;
            }
        }
    }
}
