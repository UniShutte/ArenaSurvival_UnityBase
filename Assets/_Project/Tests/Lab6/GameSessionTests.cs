using System.Collections.Generic;
using System.Reflection;
using ArenaSurvival.Combat;
using ArenaSurvival.Enemies;
using NUnit.Framework;
using UnityEngine;

namespace ArenaSurvival.Lab6.Tests
{
    public sealed class GameSessionTests
    {
        [Test]
        public void SameEnemyCannotScoreTwice()
        {
            var root = new GameObject("Session Test");
            root.SetActive(false);
            var first = new GameObject("First Enemy");
            var second = new GameObject("Second Enemy");
            try
            {
                GameSession session = root.AddComponent<GameSession>();
                EnemyAgent a = first.AddComponent<EnemyAgent>();
                EnemyAgent b = second.AddComponent<EnemyAgent>();
                var enemies = (HashSet<EnemyAgent>)typeof(GameSession)
                    .GetField("remaining", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(session);
                enemies.Add(a);
                enemies.Add(b);
                typeof(GameSession).GetProperty("State").GetSetMethod(true)
                    .Invoke(session, new object[] { RoundState.Playing });
                MethodInfo handle = typeof(GameSession).GetMethod("OnEnemyDefeated",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                int notifications = 0;
                session.Changed += () => notifications++;
                handle.Invoke(session, new object[] { a });
                handle.Invoke(session, new object[] { a });
                Assert.That(session.Score, Is.EqualTo(100));
                Assert.That(session.RemainingEnemies, Is.EqualTo(1));
                Assert.That(notifications, Is.EqualTo(1));
            }
            finally
            {
                Object.DestroyImmediate(root);
                Object.DestroyImmediate(first);
                Object.DestroyImmediate(second);
            }
        }
    }
}
