using UnityEngine;
using UnityEngine.EventSystems;

public class RobotPreview : MonoBehaviour,IDragHandler
{
    [SerializeField] private Transform robotModel;
    [SerializeField] private float rotationSpeed= 0.4f;

    public void OnDrag(PointerEventData eventData)
    {
        float rotation = eventData.delta.x * rotationSpeed;
        robotModel.Rotate(Vector3.up, -rotation, Space.World);
    }



}
