using UnityEngine;

public class EnemyHealth : MonoBehaviour
{
    public float enemyHP = 100f;
    void Start()
    {
        
    }

    // Update is called once per frame
    void Update()
    {

    }
   
    public void DamageEnemy(float damage)
    {
        enemyHP-=damage;
    }
}
