using UnityEngine;

namespace HUMAN.Enemies.Common
{
    public class EnemyPlayerPassThrough : MonoBehaviour
    {
        [SerializeField] private float refreshInterval = 1.5f;

        private GameObject cachedPlayer;
        private float refreshTimer;

        private void OnEnable()
        {
            ApplyPassThrough();
            refreshTimer = refreshInterval;
        }

        private void Start()
        {
            ApplyPassThrough();
        }

        private void Update()
        {
            refreshTimer -= Time.deltaTime;
            if (refreshTimer <= 0f || cachedPlayer == null || !cachedPlayer.activeInHierarchy)
            {
                refreshTimer = refreshInterval;
                ApplyPassThrough();
            }
        }

        public void ApplyPassThrough()
        {
            GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
            if (playerObj == null) return;
            cachedPlayer = playerObj;

            Collider[] playerCols = playerObj.GetComponentsInChildren<Collider>(true);
            Collider[] enemyCols = GetComponentsInChildren<Collider>(true);

            for (int i = 0; i < enemyCols.Length; i++)
            {
                Collider eCol = enemyCols[i];
                if (eCol == null || eCol.isTrigger) continue;

                for (int j = 0; j < playerCols.Length; j++)
                {
                    Collider pCol = playerCols[j];
                    if (pCol == null || pCol.isTrigger) continue;
                    if (eCol == pCol) continue;

                    Physics.IgnoreCollision(eCol, pCol, true);
                }
            }
        }
    }
}
