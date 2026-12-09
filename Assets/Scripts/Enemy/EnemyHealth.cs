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
        Debug.Log(enemyHP);
    }
   
    public void DamageEnemy(float damage)
    {
        enemyHP-=damage;
    }
}
