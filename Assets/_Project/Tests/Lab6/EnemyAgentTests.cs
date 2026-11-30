using System.Reflection;
using ArenaSurvival.Enemies;
using ArenaSurvival.HealthSystem;
using NUnit.Framework;
using UnityEngine;

namespace ArenaSurvival.Lab6.Tests
{
    public sealed class EnemyAgentTests
    {
        private GameObject instance;

        [SetUp]
        public void SetUp()
        {
            instance = new GameObject("Test Enemy");
            instance.transform.position = new Vector3(1000f, 1000f, 1000f);
            instance.AddComponent<EnemyAgent>();
            instance.GetComponent<Rigidbody>().useGravity = false;
        }

        [TearDown]
        public void TearDown() { Object.DestroyImmediate(instance); }

        [Test]
        public void AggroUsesTwoThresholds()
        {
            EnemyAgent enemy = instance.GetComponent<EnemyAgent>();
            MethodInfo update = typeof(EnemyAgent).GetMethod("UpdateAggro",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(update, Is.Not.Null);
            float[] distances = { 8.1f, 8f, 8.1f, 16f, 16.1f };
            bool[] expected = { false, true, true, true, false };
            for (int i = 0; i < distances.Length; i++)
            {
                update.Invoke(enemy, new object[] { distances[i] });
                Assert.That(enemy.IsChasing, Is.EqualTo(expected[i]), "Distance " + distances[i]);
            }
        }

        [Test]
        public void ContactRequiresTheShellAndHonoursCooldown()
        {
            var player = new GameObject("Player");
            try
            {
                player.SetActive(false);
                var movement = player.AddComponent<ArenaSurvival.Player.PlayerMovement>();
                var target = new GameObject("CameraTarget").transform;
                target.SetParent(player.transform, false);
                typeof(ArenaSurvival.Player.PlayerMovement).GetField("cameraTarget",
                    BindingFlags.Instance | BindingFlags.NonPublic).SetValue(movement, target);
                movement.enabled = false;
                var capsule = player.GetComponent<CharacterController>();
                capsule.center = Vector3.zero;
                capsule.radius = 0.5f;
                capsule.height = 2f;
                var health = player.AddComponent<Health>();
                player.SetActive(true);
                int start = health.CurrentHealth;
                var enemy = instance.GetComponent<EnemyAgent>();
                var stay = typeof(EnemyAgent).GetMethod("OnTriggerStay",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                player.transform.position = instance.transform.position + Vector3.right * 1.12f;
                stay.Invoke(enemy, new object[] { capsule });
                Assert.That(health.CurrentHealth, Is.EqualTo(start), "Внешний сенсор не наносит урон.");
                player.transform.position = instance.transform.position + Vector3.right;
                stay.Invoke(enemy, new object[] { capsule });
                stay.Invoke(enemy, new object[] { capsule });
                Assert.That(health.CurrentHealth, Is.EqualTo(start - 10), "До истечения интервала проходит только один удар.");
            }
            finally { Object.DestroyImmediate(player); }
        }

        [Test]
        public void DefeatIsPublishedOnce()
        {
            EnemyAgent enemy = instance.GetComponent<EnemyAgent>();
            Health health = instance.GetComponent<Health>();
            int notifications = 0;
            enemy.Defeated += defeated => { Assert.That(defeated, Is.SameAs(enemy)); notifications++; };
            health.ApplyDamage(100);
            health.ApplyDamage(100);
            Assert.That(health.CurrentHealth, Is.Zero);
            Assert.That(notifications, Is.EqualTo(1));
            Assert.That(instance.activeSelf, Is.False);
        }
    }
}
