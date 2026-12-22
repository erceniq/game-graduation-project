using UnityEngine;

public class ElectricSwitch : MonoBehaviour
{
    public void LightSwitch()
    {
        Light light = GetComponentInChildren<Light>();
        if (light != null) light.color = Color.green;
    }


}
