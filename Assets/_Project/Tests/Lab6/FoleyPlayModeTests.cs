using System;
using System.Collections;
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

namespace ArenaSurvival.Lab6.Tests
{
    public sealed class FoleyPlayModeTests
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private const string Arena03Record = "AS.Progress.v1.Best.Assets/_Project/Scenes/Arena_03.unity";
        private float previousDelta;
        private UnityEngine.Random.State previousRandom;
        private Keyboard keyboard;
        private bool hadBest;
        private int previousBest;

        [SetUp]
        public void Setup()
        {
            previousDelta = Time.captureDeltaTime;
            previousRandom = UnityEngine.Random.state;
            Time.captureDeltaTime = 1f / 60f;
            hadBest = PlayerPrefs.HasKey(Arena03Record);
            previousBest = PlayerPrefs.GetInt(Arena03Record);
            Time.timeScale = 1f;
            AudioListener.pause = false;
        }

        [TearDown]
        public void Cleanup()
        {
            if (keyboard != null) InputSystem.RemoveDevice(keyboard);
            Time.captureDeltaTime = previousDelta;
            UnityEngine.Random.state = previousRandom;
            Time.timeScale = 1f;
            AudioListener.pause = false;
            if (hadBest) PlayerPrefs.SetInt(Arena03Record, previousBest);
            else PlayerPrefs.DeleteKey(Arena03Record);
            PlayerPrefs.Save();
        }

        [UnityTest]
        public IEnumerator StepsAndLandingsUseThreePaintedMaterialsOnArenaTerrain()
        {
            yield return Load("Arena_02");
            keyboard = InputSystem.AddDevice<Keyboard>();
            PlayerMovement movement = Object.FindFirstObjectByType<PlayerMovement>();
            movement.GetComponent<PlayerLook>().enabled = false;
            var source = Field<AudioSource>(movement.GetComponent<PlayerFootsteps>(), "footstepSource");
            Assert.That(source.outputAudioMixerGroup.name, Is.EqualTo("Footsteps"));
            Assert.That(source.spatialBlend, Is.Zero);
            var surface = Object.FindFirstObjectByType<TerrainContactSurface>();
            var terrain = surface.GetComponent<Terrain>();
            int jumps = 0, lands = 0;
            GroundSurface touchdown = default;
            movement.Jumped += () => jumps++;
            movement.Landed += (hit, speed) =>
            {
                Assert.That(speed, Is.GreaterThan(3.6f));
                Assert.That(hit.collider, Is.EqualTo(terrain.GetComponent<TerrainCollider>()));
                touchdown = TerrainContactSurface.Resolve(hit.collider, hit.point);
                lands++;
            };

            var categories = new[]
            {
                (GroundSurface.Soil, "grass_light", "grass_heavy"),
                (GroundSurface.Gravel, "Gravel_Step", "Gravel_Land"),
                (GroundSurface.Slabs, "concrete_light", "concrete_heavy")
            };
            foreach (var (material, step, land) in categories)
            {
                (Vector3 point, Vector3 forward) = FindWalkway(terrain, surface, material);
                Place(movement, point, forward);
                source.Stop();
                source.clip = null;
                int oldJumps = jumps, oldLands = lands;
                yield return Until(() => movement.TryGetGroundContact(out _), "Игрок не встал на " + material);
                Assert.That(lands, Is.EqualTo(oldLands), "Телепортация не должна звучать как падение.");
                Keys(Key.W);
                yield return Until(() => IsClip(source, step), "Не прозвучал шаг: " + material);
                Keys();
                yield return null;
                Keys(Key.Space);
                yield return Until(() => jumps == oldJumps + 1, "Прыжок не выполнен на " + material);
                Assert.That(IsClip(source, "Gear_Jump"), Is.True);
                yield return null;
                Keys();
                yield return null;
                Keys(Key.Space);
                yield return null;
                Keys();
                yield return Until(() => lands == oldLands + 1, "Не поймано приземление: " + material);
                Assert.That(jumps, Is.EqualTo(oldJumps + 1), "Нажатие в полёте не должно повторять звук прыжка.");
                Assert.That(touchdown, Is.EqualTo(material));
                Assert.That(IsClip(source, land), Is.True, $"Ожидалось {land}, получено {source.clip?.name}");
            }

            source.Stop();
            Keys(Key.LeftCtrl, Key.Space);
            yield return new WaitForSeconds(0.2f);
            Assert.That(movement.IsCrouching, Is.True);
            Assert.That(jumps, Is.EqualTo(3));
            Assert.That(source.isPlaying, Is.False, "Запрещённый прыжок в приседе должен быть бесшумным.");
        }

        [UnityTest]
        public IEnumerator LandingUsesDestinationEvenAfterJumpingFromDifferentSurface()
        {
            yield return Load("Arena_02");
            keyboard = InputSystem.AddDevice<Keyboard>();
            PlayerMovement player = Object.FindFirstObjectByType<PlayerMovement>();
            player.GetComponent<PlayerLook>().enabled = false;
            Vector3 start = new Vector3(0f, 170f, 0f);
            GameObject soil = Platform(start + new Vector3(0f, -0.5f, 0.5f), new Vector3(4f, 1f, 4f));
            GameObject slab = Platform(start + new Vector3(0f, -0.5f, 6.7f), new Vector3(4f, 1f, 8f));
            slab.AddComponent<StoneSurface>();
            try
            {
                Place(player, start, Vector3.forward);
                var source = Field<AudioSource>(player.GetComponent<PlayerFootsteps>(), "footstepSource");
                yield return Until(() => player.TryGetGroundContact(out _), "Игрок не на старте.");
                Assert.That(player.TryGetGroundContact(out RaycastHit departure), Is.True);
                Assert.That(departure.collider.gameObject, Is.EqualTo(soil));
                Keys(Key.W);
                yield return Until(() => player.CurrentHorizontalSpeed >= 4.7f, "Не удалось разогнаться.");
                Keys(Key.W, Key.Space);
                yield return Until(() => IsClip(source, "Gear_Jump"), "Не прозвучал прыжок.");
                Keys();
                yield return Until(() => IsClip(source, "concrete_heavy"), "Прыжок с почвы на плиту должен звучать как плита.");
                Assert.That(player.TryGetGroundContact(out RaycastHit arrival), Is.True);
                Assert.That(arrival.collider.gameObject, Is.EqualTo(slab));
            }
            finally
            {
                Object.Destroy(soil);
                Object.Destroy(slab);
            }
        }

        [UnityTest]
        public IEnumerator WaveSpawnAndPhysicalRollingUseSpatialSources()
        {
            yield return Load("Arena_02");
            EnemyAudioFeedback feedback = null;
            yield return Until(() =>
            {
                feedback = Object.FindFirstObjectByType<EnemyAudioFeedback>();
                return feedback != null && Cue(Field<AudioClip>(feedback, "spawnClip")) != null;
            }, "Появление врага первой волны не запустило звук.");
            var wake = Cue(Field<AudioClip>(feedback, "spawnClip"));
            Assert.That(wake.outputAudioMixerGroup.name, Is.EqualTo("Impacts"));
            Assert.That(wake.spatialBlend, Is.EqualTo(1f));
            Assert.That(Vector3.Distance(wake.transform.position, feedback.transform.position), Is.LessThan(0.5f));

            var roll = Field<AudioSource>(feedback, "rollingSource");
            Rigidbody body = feedback.GetComponent<Rigidbody>();
            Assert.That(roll.transform.IsChildOf(feedback.transform), Is.True);
            Assert.That(roll.outputAudioMixerGroup.name, Is.EqualTo("Ambience"));
            Assert.That(roll.clip.channels, Is.EqualTo(1));
            Assert.That(roll.spatialBlend, Is.EqualTo(1f));
            Assert.That(roll.rolloffMode, Is.EqualTo(AudioRolloffMode.Linear));
            Assert.That(roll.maxDistance, Is.GreaterThan(8f));
            Assert.That(roll.loop, Is.True);
            yield return Until(() => roll.isPlaying && roll.volume > 0.03f, "Движение Rigidbody не запустило петлю.");

            feedback.GetComponent<EnemyAgent>().enabled = false;
            body.linearVelocity = Vector3.zero;
            body.isKinematic = true;
            yield return Until(() => !roll.isPlaying, "Петля не остановилась у неподвижного врага.");
            Assert.That(roll.volume, Is.Zero);
        }

        [UnityTest]
        public IEnumerator VictoryDoesNotTruncateLastEnemyBreakOrLeaveItsEmitterBehind()
        {
            Time.captureDeltaTime = 0f; // Звук измеряем по реальному времени, не в режиме записи кадров.
            yield return Load("Arena_03");
            var session = Object.FindFirstObjectByType<GameSession>();
            var enemies = Object.FindObjectsByType<EnemyAgent>(FindObjectsSortMode.None);
            Assert.That(enemies, Has.Length.GreaterThan(0));
            Assert.That(enemies.All(enemy => enemy.GetComponent<EnemyAudioFeedback>() != null), Is.True);
            foreach (var enemy in enemies.Take(enemies.Length - 1))
                enemy.GetComponent<Health>().ApplyDamage(int.MaxValue);

            var last = enemies[^1];
            var feedback = last.GetComponent<EnemyAudioFeedback>();
            AudioClip clip = Field<AudioClip>(feedback, "destroyedClip");
            Vector3 position = last.transform.position;
            var before = Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None).Where(a => a.clip == clip).ToArray();
            last.GetComponent<Health>().ApplyDamage(int.MaxValue);
            var shot = Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None)
                .Single(a => a.clip == clip && !before.Contains(a));
            Assert.That(!last.gameObject.activeSelf, Is.True);
            Assert.That(session.State, Is.EqualTo(RoundState.Won));
            Assert.That(Time.timeScale, Is.Zero);
            Assert.That(shot.isPlaying, Is.True);
            Assert.That(shot.spatialBlend, Is.EqualTo(1f));
            Assert.That(shot.transform.parent, Is.Null);
            Assert.That(Vector3.Distance(position, shot.transform.position), Is.LessThan(0.06f));
            AudioListener.pause = true;
            yield return new WaitForSecondsRealtime(0.12f);
            Assert.That(shot != null, Is.True, "Пауза слушателя не должна удалять ожидающий источник.");
            AudioListener.pause = false;
            yield return Until(() => shot == null, "Одноразовый источник остался на экране результата.");
            Assert.That(Time.timeScale, Is.Zero);
        }

        private static IEnumerator Load(string scene)
        {
            yield return SceneManager.LoadSceneAsync(scene);
            yield return Until(() => Object.FindFirstObjectByType<GameSession>()?.State == RoundState.Playing,
                "Не готов раунд в " + scene);
        }

        private static (Vector3, Vector3) FindWalkway(Terrain terrain, TerrainContactSurface surface, GroundSurface desired)
        {
            var data = terrain.terrainData;
            Vector3 origin = terrain.transform.position;
            Vector3[] directions = { Vector3.forward, Vector3.right, Vector3.back, Vector3.left };
            for (float z = data.size.z * 0.27f; z < data.size.z * 0.78f; z += 1.2f)
            for (float x = data.size.x * 0.27f; x < data.size.x * 0.78f; x += 1.2f)
            {
                if (data.GetSteepness(x / data.size.x, z / data.size.z) > 20f) continue;
                Vector3 start = origin + new Vector3(x, 0f, z);
                start.y = origin.y + terrain.SampleHeight(start);
                if (surface.Sample(start) != desired) continue;

                foreach (Vector3 direction in directions)
                {
                    bool fits = true;
                    for (float d = 0f; d <= 3.3f && fits; d += 0.3f)
                    {
                        Vector3 point = start + direction * d;
                        fits = Physics.Raycast(point + Vector3.up * 3f, Vector3.down, out RaycastHit hit, 5f,
                            Physics.DefaultRaycastLayers & ~LayerMask.GetMask("Player", "Projectile", "UI", "Damageable"),
                            QueryTriggerInteraction.Ignore) &&
                            hit.collider.gameObject == terrain.gameObject && hit.normal.y > 0.94f &&
                            surface.Sample(hit.point) == desired;
                    }
                    if (fits) return (start, direction);
                }
            }
            throw new InvalidOperationException("Нет ровной дорожки с покрытием " + desired);
        }

        private static GameObject Platform(Vector3 position, Vector3 scale)
        {
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.transform.position = position;
            cube.transform.localScale = scale;
            return cube;
        }

        private static void Place(PlayerMovement player, Vector3 foot, Vector3 forward)
        {
            var controller = player.GetComponent<CharacterController>();
            controller.enabled = false;
            player.ResetVelocity();
            player.transform.SetPositionAndRotation(foot + Vector3.up * (controller.height * 0.5f - controller.center.y + 0.08f),
                Quaternion.LookRotation(forward));
            controller.enabled = true;
            Physics.SyncTransforms();
        }

        private void Keys(params Key[] keys) => InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys));
        private static T Field<T>(object target, string name) => (T)target.GetType().GetField(name, Private).GetValue(target);
        private static AudioSource Cue(AudioClip clip) => Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None)
            .FirstOrDefault(a => a.clip == clip && a.isPlaying);
        private static bool IsClip(AudioSource source, string prefix) => source.isPlaying && source.clip != null &&
            source.clip.name.StartsWith(prefix, StringComparison.Ordinal);

        private static IEnumerator Until(Func<bool> predicate, string failure)
        {
            float deadline = Time.realtimeSinceStartup + 7f;
            while (!predicate() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(predicate(), Is.True, failure);
        }
    }
}
