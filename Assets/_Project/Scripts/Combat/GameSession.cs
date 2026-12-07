using System;
using UnityEngine;
using System.Collections;
using ArenaSurvival.Player;
using ArenaSurvival.Enemies;
using System.Collections.Generic;
using ArenaSurvival.HealthSystem;

namespace ArenaSurvival.Combat
{
    public enum RoundState { Preparing, Playing, Won, Lost }

    /// <summary>Ведёт счёт, управляет волнами и определяет исход раунда.</summary>
    public sealed class GameSession : MonoBehaviour
    {
        [SerializeField] private WaveSpawner waveSpawner;
        [SerializeField] private int[] enemiesPerWave = { 2, 3, 4 };
        [SerializeField, Min(1)] private int maxAlive = 3;
        [SerializeField, Min(0.1f)] private float intermissionSeconds = 3f;
        [SerializeField, Min(0.1f)] private float spawnIntervalSeconds = 1f;
        [SerializeField] private float enemyFallThresholdY = -10f;

        private readonly HashSet<EnemyAgent> remaining = new();
        private readonly List<EnemyAgent> outOfBounds = new();
        private PlayerMovement movement;
        private PlayerLook look;
        private WeaponEffects effects;

        public RoundState State { get; private set; } = RoundState.Preparing;
        public int Score { get; private set; }
        public int RemainingEnemies => remaining.Count;
        public int CurrentWave { get; private set; }
        public int TotalWaves => waveSpawner != null && enemiesPerWave != null ? enemiesPerWave.Length : 0;
        public bool IsBetweenWaves { get; private set; }
        public Health PlayerHealth { get; private set; }
        public Weapon PlayerWeapon { get; private set; }
        public event Action Changed;

        private void Awake()
        {
            Time.timeScale = 1f;
            AudioListener.pause = false;
        }

        private IEnumerator Start()
        {
            yield return null;
            movement = FindFirstObjectByType<PlayerMovement>();
            if (movement == null || !movement.TryGetComponent(out Health health) ||
                !movement.TryGetComponent(out PlayerLook playerLook) ||
                !movement.TryGetComponent(out Weapon weapon))
            {
                FailSetup("На игроке нужны компоненты PlayerMovement, PlayerLook, Weapon и Health.");
                yield break;
            }

            PlayerHealth = health;
            PlayerWeapon = weapon;
            look = playerLook;
            effects = movement.GetComponent<WeaponEffects>();

            EnemyAgent[] placed = FindObjectsByType<EnemyAgent>(FindObjectsSortMode.None);
            if (waveSpawner != null)
            {
                if (placed.Length != 0 || !waveSpawner.isActiveAndEnabled || !waveSpawner.IsConfigured ||
                    TotalWaves == 0 || Array.Exists(enemiesPerWave, count => count < 1) ||
                    maxAlive < 1 || intermissionSeconds <= 0f || spawnIntervalSeconds <= 0f)
                {
                    FailSetup("Проверьте настройки волн и выключите прежние экземпляры врагов в сцене.");
                    yield break;
                }
            }
            else
            {
                // Без спавнера сохраняем правила арены из ЛР6.
                foreach (EnemyAgent enemy in placed)
                    if (enemy.GetComponent<Health>().CurrentHealth > 0) Track(enemy);

                if (remaining.Count == 0)
                {
                    FailSetup("Назначьте Wave Spawner или поместите на арену активный PF_Enemy.");
                    yield break;
                }
            }

            PlayerHealth.Died += OnPlayerDied;
            State = RoundState.Playing;
            Changed?.Invoke();
            if (PlayerHealth.CurrentHealth <= 0) Finish(RoundState.Lost);
            else if (waveSpawner != null) StartCoroutine(PlayWaves());
        }

        /// <summary>Отсчитывает игровое время и повторяет попытку, если все точки заняты.</summary>
        private IEnumerator PlayWaves()
        {
            var intermission = new WaitForSeconds(intermissionSeconds);
            var interval = new WaitForSeconds(spawnIntervalSeconds);
            var retry = new WaitForSeconds(0.25f);

            for (int wave = 0; wave < enemiesPerWave.Length; wave++)
            {
                CurrentWave = wave + 1;
                IsBetweenWaves = true;
                Changed?.Invoke();
                yield return intermission;
                IsBetweenWaves = false;
                Changed?.Invoke();

                for (int spawned = 0; spawned < enemiesPerWave[wave]; spawned++)
                {
                    EnemyAgent enemy;
                    while (Time.timeScale == 0f || remaining.Count >= maxAlive || !waveSpawner.TrySpawn(out enemy))
                    {
                        yield return retry;
                        RemoveOutOfBoundsEnemies();
                    }

                    Track(enemy);
                    Changed?.Invoke();
                    if (spawned + 1 < enemiesPerWave[wave]) yield return interval;
                }

                while (remaining.Count > 0 || Time.timeScale == 0f)
                {
                    yield return retry;
                    RemoveOutOfBoundsEnemies();
                }
            }
            Finish(RoundState.Won);
        }

        private void RemoveOutOfBoundsEnemies()
        {
            foreach (EnemyAgent enemy in remaining)
                if (enemy == null || enemy.transform.position.y < enemyFallThresholdY) outOfBounds.Add(enemy);

            if (outOfBounds.Count == 0) return;
            // Удаляем врагов после обхода: изменять множество в процессе перечисления нельзя.
            foreach (EnemyAgent enemy in outOfBounds)
            {
                remaining.Remove(enemy);
                if (enemy == null) continue;
                enemy.Defeated -= OnEnemyDefeated;
                Destroy(enemy.gameObject);
            }
            outOfBounds.Clear();
            Changed?.Invoke();
        }

        private void Track(EnemyAgent enemy)
        {
            if (remaining.Add(enemy)) enemy.Defeated += OnEnemyDefeated;
        }

        private void OnEnemyDefeated(EnemyAgent enemy)
        {
            if (State != RoundState.Playing || !remaining.Remove(enemy)) return;

            enemy.Defeated -= OnEnemyDefeated;
            Score += Mathf.Max(0, enemy.Reward);
            if (waveSpawner == null && remaining.Count == 0) Finish(RoundState.Won);
            else Changed?.Invoke();
        }

        private void OnPlayerDied() => Finish(RoundState.Lost);

        private void Finish(RoundState result)
        {
            if (State != RoundState.Playing) 
                return;

            State = result;
            IsBetweenWaves = false;

            StopAllCoroutines();

            PlayerWeapon.enabled = false;
            movement.enabled = false;
            look.enabled = false;

            if (effects != null) 
                effects.enabled = false;

            Time.timeScale = 0f;
            AudioListener.pause = false;

            Changed?.Invoke();
        }

        private void FailSetup(string reason)
        {
            Debug.LogError("GameSession: " + reason, this);
            enabled = false;
        }

        private void OnDisable()
        {
            StopAllCoroutines();
            if (PlayerHealth != null) PlayerHealth.Died -= OnPlayerDied;
            foreach (EnemyAgent enemy in remaining)
                if (enemy != null) enemy.Defeated -= OnEnemyDefeated;
            remaining.Clear();
        }
    }
}
