using System.Collections.Generic;
using ArenaSurvival.Enemies;
using UnityEngine;

namespace ArenaSurvival.Combat
{
    [CreateAssetMenu(menuName = "Arena Survival/Combat Impact Palette")]
    public sealed class CombatImpactPalette : ScriptableObject
    {
        [SerializeField] private AudioClip[] enemyClips;
        [SerializeField] private AudioClip[] hardSurfaceClips;
        [SerializeField] private ParticleSystem sparksPrefab;

        internal AudioClip PickClip(bool hard, AudioClip fallback)
        {
            var bank = hard ? hardSurfaceClips : enemyClips;
            if (bank == null || bank.Length == 0) return fallback;
            var choice = bank[Random.Range(0, bank.Length)];
            return choice != null ? choice : fallback;
        }

        internal void SpawnSparks(Vector3 point, Vector3 normal, Vector3 direction)
        {
            if (sparksPrefab == null) return;
            Vector3 reflected = Vector3.Reflect(direction, normal);
            Vector3 spread = Vector3.Slerp(normal, reflected, 0.4f).normalized;
            var sparks = Instantiate(sparksPrefab, point + normal * 0.035f, Quaternion.LookRotation(spread));
            sparks.Play(false);
            sparks.Emit(Random.Range(7, 13));
            Destroy(sparks.gameObject, 0.6f);
        }
    }

    /// <summary>Один экземпляр на выстрел, общий для всех его снарядов.</summary>
    public sealed class ShotFeedback
    {
        private readonly CombatImpactPalette palette;
        private readonly float kickSpeed;
        private HashSet<EnemyAgent> pushed;
        private bool enemyReported;
        private bool hardReported;

        internal ShotFeedback(CombatImpactPalette palette, float kickSpeed)
        {
            this.palette = palette;
            this.kickSpeed = kickSpeed;
        }

        internal bool TryReportContact(bool hard)
        {
            if (hard)
            {
                if (hardReported) return false;
                hardReported = true;
                return true;
            }
            if (enemyReported) return false;
            enemyReported = true;
            return true;
        }

        internal AudioClip PickClip(bool hard, AudioClip fallback) =>
            palette != null ? palette.PickClip(hard, fallback) : fallback;

        internal void SpawnSparks(Vector3 point, Vector3 normal, Vector3 direction)
        {
            if (palette != null) palette.SpawnSparks(point, normal, direction);
        }

        internal void TryPush(EnemyAgent enemy, Vector3 direction)
        {
            if (kickSpeed <= 0f || enemy == null || !enemy.isActiveAndEnabled) return;
            pushed ??= new HashSet<EnemyAgent>();
            if (pushed.Add(enemy)) enemy.QueueShotPush(direction, kickSpeed);
        }
    }
}
