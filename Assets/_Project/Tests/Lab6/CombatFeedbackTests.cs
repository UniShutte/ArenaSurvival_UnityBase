using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using ArenaSurvival.Combat;
using ArenaSurvival.Enemies;
using ArenaSurvival.HealthSystem;
using ArenaSurvival.Player;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace ArenaSurvival.Lab6.Tests
{
    public sealed class CombatFeedbackTests
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private Weapon weapon;
        private WeaponSlot[] slots;
        private EnemyAgent enemy;
        private Rigidbody enemyBody;
        private PlayerMovement movement;
        private Mouse mouse;
        private readonly List<GameObject> created = new();
        private float previousDelta;
        private Random.State previousRandom;

        [UnitySetUp]
        public IEnumerator Setup()
        {
            previousRandom = Random.state;
            previousDelta = Time.captureDeltaTime;
            Time.captureDeltaTime = 1f / 60f;
            Time.timeScale = 1f;
            AudioListener.pause = false;
            yield return SceneManager.LoadSceneAsync("Arena_02");
            yield return Until(() => Object.FindFirstObjectByType<GameSession>()?.State == RoundState.Playing,
                "Раунд не стартовал");
            weapon = Object.FindFirstObjectByType<GameSession>().PlayerWeapon;
            slots = Field<WeaponSlot[]>(weapon, "slots");
            movement = weapon.GetComponent<PlayerMovement>();
            movement.enabled = false;
            weapon.GetComponent<CharacterController>().enabled = false;
            weapon.transform.SetPositionAndRotation(new Vector3(0, 220, 0), Quaternion.identity);
            yield return null;
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            if (mouse != null) InputSystem.RemoveDevice(mouse);
            mouse = null;
            foreach (var go in created) if (go != null) Object.Destroy(go);
            created.Clear();
            Time.captureDeltaTime = previousDelta;
            Random.state = previousRandom;
            yield return null;
        }

        [UnityTest]
        public IEnumerator EmptyAutomaticWeaponClicksOncePerNewPress()
        {
            Select(1);
            slots[1].ammo = 0;
            mouse = InputSystem.AddDevice<Mouse>();
            int dry = 0, fired = 0;
            weapon.DryFired += slot => { Assert.That(slot, Is.EqualTo(1)); dry++; };
            weapon.Fired += _ => fired++;
            var fx = weapon.GetComponent<WeaponEffects>();
            var clip = Field<AudioClip>(fx, "dryFireClip");
            var source = Field<WeaponEffectSlot[]>(fx, "effects")[1].audio;
            Assert.That(clip, Is.Not.Null);
            Assert.That(source.outputAudioMixerGroup.name, Is.EqualTo("Weapons"));

            MouseButtonState(true);
            yield return Until(() => dry == 1, "Пустой магазин не щёлкнул");
            Assert.That(source.isPlaying, Is.True);
            yield return new WaitForSeconds(0.4f);
            Assert.That(dry, Is.EqualTo(1), "Удержание ЛКМ не является новым нажатием.");
            MouseButtonState(false);
            yield return null;
            yield return null;
            MouseButtonState(true);
            yield return Until(() => dry == 2, "Второе нажатие не запустило щелчок");
            Assert.That(fired, Is.Zero);
            Assert.That(slots[1].pool.ActiveCount, Is.Zero);
        }

        [UnityTest]
        public IEnumerator SplitVolleyDealsPelletDamageButOnlySoundsOncePerContactKind()
        {
            Select(2);
            Random.InitState(426);
            var palette = Field<CombatImpactPalette>(weapon, "impactPalette");
            var targetClips = Field<AudioClip[]>(palette, "enemyClips");
            var hardClips = Field<AudioClip[]>(palette, "hardSurfaceClips");
            AssertBank(targetClips);
            AssertBank(hardClips);
            var heardTargets = new HashSet<AudioClip>();
            var heardHard = new HashSet<AudioClip>();
            Transform view = Camera.main.transform;
            float distance = 8f;
            float z = view.position.z + distance;

            for (int shot = 0; shot < 5; shot++)
            {
                Fire();
                var bullets = Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None)
                    .Select(projectile =>
                    {
                        var body = projectile.GetComponent<Rigidbody>();
                        return body.position + body.linearVelocity * ((z - body.position.z) / body.linearVelocity.z);
                    }).OrderBy(point => point.x).ToArray();
                Assert.That(bullets, Has.Length.EqualTo(8));
                // Граница между половинами конуса: несколько реальных снарядов встречают каждый тип.
                float split = (bullets[2].x + bullets[5].x) * 0.5f;
                var left = Cube(new Vector3(split - 1.5f, view.position.y, z), new Vector3(3f, 3f, 0.06f));
                var right = Cube(new Vector3(split + 1.5f, view.position.y, z), new Vector3(3f, 3f, 0.06f));
                var health = left.AddComponent<Health>();
                right.AddComponent<StoneSurface>();
                int confirmed = 0;
                void OnHit(Health hit) { if (hit == health) confirmed++; }
                Projectile.HitConfirmed += OnHit;
                try
                {
                    Physics.SyncTransforms();
                    yield return Until(() => slots[2].pool.ActiveCount == 0, "Не все снаряды дошли до двух щитов");
                    Assert.That(confirmed, Is.InRange(3, 5));
                    Assert.That(health.CurrentHealth, Is.EqualTo(health.MaximumHealth - confirmed * slots[2].data.damage));
                    var flesh = Sources(targetClips).Single();
                    var stone = Sources(hardClips).Single();
                    Assert.That(flesh.outputAudioMixerGroup.name, Is.EqualTo("Impacts"));
                    Assert.That(stone.outputAudioMixerGroup.name, Is.EqualTo("Impacts"));
                    Assert.That(flesh.spatialBlend, Is.EqualTo(1f));
                    Assert.That(stone.spatialBlend, Is.EqualTo(1f));
                    heardTargets.Add(flesh.clip);
                    heardHard.Add(stone.clip);
                    var sparks = Object.FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None)
                        .Single(s => s.name.StartsWith("PF_ImpactSparks", StringComparison.Ordinal));
                    Assert.That(sparks.particleCount, Is.InRange(7, 12));
                    Assert.That(sparks.GetComponent<ParticleSystemRenderer>().sharedMaterial.name, Is.EqualTo("M_ImpactSpark"));
                    foreach (var go in new[] { left, right, flesh.gameObject, stone.gameObject, sparks.gameObject })
                        Object.Destroy(go);
                }
                finally { Projectile.HitConfirmed -= OnHit; }
                yield return null;
            }
            Assert.That(heardTargets.Count, Is.GreaterThan(1));
            Assert.That(heardHard.Count, Is.GreaterThan(1));
        }

        [UnityTest]
        public IEnumerator SurvivingShotgunTargetMovesTwoToFourMetersWithFloorContact()
        {
            yield return SetupShotTarget(false);
            var health = enemy.GetComponent<Health>();
            float max = 0f, peakY = enemyBody.position.y;
            Fire();
            yield return Until(() => health.CurrentHealth < 100, "Дробь не попала в противника");
            Vector3 start = enemyBody.position;
            float until = Time.fixedTime + 0.72f;
            while (Time.fixedTime < until)
            {
                yield return new WaitForFixedUpdate();
                max = Mathf.Max(max, enemyBody.position.z - start.z);
                peakY = Mathf.Max(peakY, enemyBody.position.y);
            }
            Assert.That(health.CurrentHealth, Is.EqualTo(100 - slots[2].data.pellets * slots[2].data.damage));
            Assert.That(max, Is.InRange(2f, 4f), $"Максимум перемещения: {max:F2} м.");
            Assert.That(peakY - start.y, Is.GreaterThan(0.1f), "Враг должен оторваться от пола после залпа.");
            Assert.That(enemyBody.position.y, Is.EqualTo(start.y).Within(0.08f), "После подскока враг остался на полу.");
        }

        [UnityTest]
        public IEnumerator ShotgunPushDoesNotTunnelThroughWall()
        {
            yield return SetupShotTarget(true);
            var health = enemy.GetComponent<Health>();
            float start = enemyBody.position.z;
            float max = start;
            Fire();
            yield return Until(() => health.CurrentHealth < 100, "Враг не получил урон перед стеной");
            var until = Time.fixedTime + 0.73f;
            while (Time.fixedTime < until)
            {
                yield return new WaitForFixedUpdate();
                max = Mathf.Max(max, enemyBody.position.z);
            }
            Assert.That(max - start, Is.InRange(0.45f, 1.15f), "Шар должен удариться корпусом о тонкую стену, не пройти сквозь.");
            Assert.That(health.CurrentHealth, Is.GreaterThan(0));
        }

        private IEnumerator SetupShotTarget(bool addWall)
        {
            Select(2);
            weapon.GetComponent<PlayerLook>().enabled = false;
            yield return Until(() => Object.FindFirstObjectByType<EnemyAgent>() != null, "Первая волна не создана");
            enemy = Object.FindFirstObjectByType<EnemyAgent>();
            enemyBody = enemy.GetComponent<Rigidbody>();
            Vector3 center = Camera.main.transform.position + Vector3.forward * 3.5f;
            Cube(center - Vector3.up * 0.75f + Vector3.forward * 3f, new Vector3(6f, 0.5f, 12f));
            if (addWall)
                Cube(center + Vector3.forward * 1.48f + Vector3.up * 0.55f, new Vector3(4f, 2.6f, 0.08f));
            enemyBody.position = center;
            enemyBody.linearVelocity = Vector3.zero;
            enemyBody.angularVelocity = Vector3.zero;
            Physics.SyncTransforms();
        }

        private static AudioSource[] Sources(AudioClip[] bank) =>
            Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None).Where(source => bank.Contains(source.clip)).ToArray();

        private static void AssertBank(AudioClip[] bank)
        {
            Assert.That(bank.Distinct().Count(), Is.EqualTo(5));
            Assert.That(bank.All(clip => clip != null && clip.channels == 1), Is.True);
        }

        private GameObject Cube(Vector3 position, Vector3 size)
        {
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.transform.position = position;
            cube.transform.localScale = size;
            created.Add(cube);
            return cube;
        }

        private void MouseButtonState(bool held) => InputSystem.QueueStateEvent(mouse,
            held ? new MouseState().WithButton(MouseButton.Left) : new MouseState());

        private void Select(int index) => typeof(Weapon).GetMethod("Select", Private).Invoke(weapon, new object[] { index });
        private void Fire() => typeof(Weapon).GetMethod("Fire", Private).Invoke(weapon, null);
        private static T Field<T>(object instance, string name) => (T)instance.GetType().GetField(name, Private).GetValue(instance);

        private static IEnumerator Until(Func<bool> condition, string message)
        {
            float deadline = Time.realtimeSinceStartup + 7f;
            while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(condition(), Is.True, message);
        }
    }
}
