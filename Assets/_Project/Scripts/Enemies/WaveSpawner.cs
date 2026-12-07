using UnityEngine;

namespace ArenaSurvival.Enemies
{
    /// <summary>Выбирает свободную точку и создаёт врага. Время появления задаёт сессия.</summary>
    public sealed class WaveSpawner : MonoBehaviour
    {
        [SerializeField] private EnemyAgent enemyPrefab;
        [SerializeField] private Transform[] spawnPoints;
        [SerializeField] private LayerMask blockingLayers;
        [SerializeField, Min(0.1f)] private float clearanceRadius = 0.55f;

        private int nextPoint;

        public bool IsConfigured
        {
            get
            {
                if (enemyPrefab == null || enemyPrefab.gameObject.scene.IsValid() ||
                    !enemyPrefab.gameObject.activeSelf || !enemyPrefab.enabled ||
                    spawnPoints == null || spawnPoints.Length == 0 || blockingLayers.value == 0)
                    return false;

                foreach (Transform point in spawnPoints)
                    if (point == null || point.gameObject.scene != gameObject.scene) return false;
                return true;
            }
        }

        /// <summary>Если все точки заняты, возвращает false и не расходует врага из плана.</summary>
        public bool TrySpawn(out EnemyAgent enemy)
        {
            enemy = null;
            if (!isActiveAndEnabled || !IsConfigured) return false;

            for (int offset = 0; offset < spawnPoints.Length; offset++)
            {
                int index = (nextPoint + offset) % spawnPoints.Length;
                Transform point = spawnPoints[index];
                if (Physics.CheckSphere(point.position, clearanceRadius, blockingLayers, QueryTriggerInteraction.Ignore))
                    continue;

                enemy = Instantiate(enemyPrefab, point.position, point.rotation);
                nextPoint = (index + 1) % spawnPoints.Length;
                return true;
            }
            return false;
        }

        private void OnDrawGizmosSelected()
        {
            if (spawnPoints == null) return;
            Gizmos.color = Color.cyan;
            foreach (Transform point in spawnPoints)
                if (point != null) Gizmos.DrawWireSphere(point.position, clearanceRadius);
        }
    }
}
