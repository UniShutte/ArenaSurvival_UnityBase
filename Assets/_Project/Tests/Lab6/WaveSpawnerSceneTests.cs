using System.Collections;
using ArenaSurvival.Combat;
using ArenaSurvival.Enemies;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace ArenaSurvival.Lab6.Tests
{
    public sealed class WaveSpawnerSceneTests
    {
        [UnityTest]
        public IEnumerator Arena02StartsAndSpawnsFirstWave()
        {
            yield return SceneManager.LoadSceneAsync("Arena_02");

            GameSession session = Object.FindFirstObjectByType<GameSession>();
            WaveSpawner spawner = Object.FindFirstObjectByType<WaveSpawner>();
            Assert.That(session, Is.Not.Null);
            Assert.That(spawner, Is.Not.Null);
            Assert.That(spawner.IsConfigured, Is.True, "Спавнер должен ссылаться на активный префаб из Project и точки этой сцены.");

            float deadline = Time.realtimeSinceStartup + 15f;
            while (session.State == RoundState.Preparing && Time.realtimeSinceStartup < deadline)
                yield return null;

            Assert.That(session.State, Is.EqualTo(RoundState.Playing), "Игровая сессия не запустилась.");
            Assert.That(session.TotalWaves, Is.EqualTo(3));

            while (session.RemainingEnemies < 2 && session.State == RoundState.Playing &&
                   Time.realtimeSinceStartup < deadline)
                yield return null;

            Assert.That(session.CurrentWave, Is.EqualTo(1));
            Assert.That(session.RemainingEnemies, Is.EqualTo(2), "Два врага первой волны не появились на свободных точках.");
            Assert.That(Object.FindObjectsByType<EnemyAgent>(FindObjectsSortMode.None).Length, Is.EqualTo(2));
        }

        [UnityTearDown]
        public IEnumerator RestoreTime()
        {
            Time.timeScale = 1f;
            AudioListener.pause = false;
            yield return null;
        }
    }
}
