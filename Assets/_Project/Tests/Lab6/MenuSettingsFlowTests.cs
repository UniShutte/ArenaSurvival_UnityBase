using System;
using System.Collections;
using System.Collections.Generic;
using ArenaSurvival.Combat;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace ArenaSurvival.Lab6.Tests
{
    public sealed class MenuSettingsFlowTests
    {
        private readonly List<Action> restore = new();
        private Keyboard keyboard;
        private int oldQuality, oldVSync;

        [UnitySetUp]
        public IEnumerator OpenMenu()
        {
            oldQuality = QualitySettings.GetQualityLevel();
            oldVSync = QualitySettings.vSyncCount;
            foreach (string channel in AppSettings.VolumeParameters)
            {
                string key = "AS." + channel;
                float previous = PlayerPrefs.GetFloat(key);
                Remember(key, () => PlayerPrefs.SetFloat(key, previous));
            }
            string quality = PlayerPrefs.GetString("AS.Quality");
            int vsync = PlayerPrefs.GetInt("AS.VSync");
            Remember("AS.Quality", () => PlayerPrefs.SetString("AS.Quality", quality));
            Remember("AS.VSync", () => PlayerPrefs.SetInt("AS.VSync", vsync));
            keyboard = InputSystem.AddDevice<Keyboard>();
            yield return SceneManager.LoadSceneAsync("MainMenu");
            yield return WaitFor(PanelReady, "Главное меню не подготовило настройки");
            var mixer = UnityEngine.Object.FindFirstObjectByType<UiClickAudio>()
                .GetComponent<AudioSource>().outputAudioMixerGroup.audioMixer;
            foreach (string channel in AppSettings.VolumeParameters)
                if (mixer.GetFloat(channel, out float db))
                    restore.Add(() => mixer.SetFloat(channel, db));
        }

        private void Remember(string key, Action write)
        {
            if (PlayerPrefs.HasKey(key)) restore.Add(write);
            else restore.Add(() => PlayerPrefs.DeleteKey(key));
        }

        [UnityTearDown]
        public IEnumerator RestoreSettings()
        {
            if (keyboard != null) InputSystem.RemoveDevice(keyboard);
            if (AppSettings.Instance != null)
                UnityEngine.Object.Destroy(AppSettings.Instance.gameObject);
            yield return null;
            foreach (Action action in restore) action();
            restore.Clear();
            PlayerPrefs.Save();
            QualitySettings.SetQualityLevel(oldQuality);
            QualitySettings.vSyncCount = oldVSync;
            Time.timeScale = 1f;
            AudioListener.pause = false;
        }

        [UnityTest]
        public IEnumerator ControlsPassActualValuesToMixerAndPreferences()
        {
            Click("SettingsButton");
            Canvas.ForceUpdateCanvases();
            var mixer = UnityEngine.Object.FindFirstObjectByType<UiClickAudio>()
                .GetComponent<AudioSource>().outputAudioMixerGroup.audioMixer;
            for (int i = 0; i < AppSettings.VolumeParameters.Length; i++)
            {
                string parameter = AppSettings.VolumeParameters[i];
                string channel = parameter.Substring(0, parameter.Length - "Volume".Length);
                var slider = Active<Slider>(channel + "Slider");
                AssertPointerHits<IPointerDownHandler>(slider);
                float expected = (25 + 5 * i) / 100f;
                slider.SetValueWithoutNotify(1f);
                slider.value = expected;
                Assert.That(AppSettings.Instance.GetVolume(i), Is.EqualTo(expected).Within(0.0001f), parameter);
                Assert.That(Active<TMP_Text>(channel + "Value").text, Is.EqualTo((25 + 5 * i) + "%"));
                Assert.That(mixer.GetFloat(parameter, out float db), Is.True, parameter);
                Assert.That(db, Is.EqualTo(AppSettings.VolumeToDecibels(expected)).Within(0.01f), parameter);
            }
            var quality = Active<TMP_Dropdown>("QualityDropdown");
            quality.SetValueWithoutNotify(0);
            quality.value = quality.options.Count - 1;
            Assert.That(QualitySettings.GetQualityLevel(), Is.EqualTo(quality.value));
            var vsync = Active<Toggle>("VSyncToggle");
            vsync.SetIsOnWithoutNotify(false);
            vsync.isOn = true;
            Assert.That(QualitySettings.vSyncCount, Is.EqualTo(1));
            Click("BackButton");
            Click("SettingsButton");
            Assert.That(Active<Slider>("MasterSlider").value, Is.EqualTo(0.25f));
            Assert.That(PlayerPrefs.GetFloat("AS.MasterVolume"), Is.EqualTo(0.25f));
            Click("BackButton");
            yield return EnterArena(0, "Arena_02");
            yield return Escape();
            Click("PauseSettingsButton");
            Assert.That(Active<Slider>("MasterSlider").value, Is.EqualTo(0.25f));
        }

        [UnityTest]
        public IEnumerator BothArenasSupportPauseSettingsRestartAndReturn()
        {
            for (int i = 0; i < 2; i++)
            {
                string scene = i == 0 ? "Arena_02" : "Arena_03";
                yield return EnterArena(i, scene);
                yield return Escape();
                Assert.That(Time.timeScale, Is.Zero);
                Assert.That(AudioListener.pause, Is.True);
                Click("PauseSettingsButton");
                Click("ApplyDisplayButton");
                Click("RevertButton");
                Click("BackButton");
                Click("ResumeButton");
                yield return WaitFor(() => Time.timeScale > 0f, "Игра не продолжилась");
                Assert.That(AudioListener.pause, Is.False);
                var session = UnityEngine.Object.FindFirstObjectByType<GameSession>();
                session.PlayerHealth.ApplyDamage(session.PlayerHealth.CurrentHealth);
                if (i == 0)
                {
                    Click("RestartButton");
                    yield return WaitFor(() => session == null && ArenaReady(scene), "Перезапуск не создал новый раунд");
                    yield return Escape();
                    Click("PauseMainMenuButton");
                }
                else Click("ResultMainMenuButton");
                yield return WaitFor(() => SceneManager.GetActiveScene().name == "MainMenu" && PanelReady(),
                    "Не удалось вернуться в главное меню");
                Assert.That(Time.timeScale, Is.EqualTo(1f));
                Assert.That(AudioListener.pause, Is.False);
            }
        }

        private static IEnumerator EnterArena(int index, string name)
        {
            Active<TMP_Dropdown>("LevelDropdown").value = index;
            Click("PlayButton");
            yield return WaitFor(() => ArenaReady(name), "Не загрузилась " + name);
            yield return null;
        }

        private static bool PanelReady() =>
            UnityEngine.Object.FindFirstObjectByType<SettingsPanel>() is SettingsPanel p && p.IsReady;

        private static bool ArenaReady(string name) => SceneManager.GetActiveScene().name == name &&
            PanelReady() && UnityEngine.Object.FindFirstObjectByType<GameSession>() is GameSession s &&
            s.State == RoundState.Playing;

        private IEnumerator Escape()
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Escape));
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
        }

        private static IEnumerator WaitFor(Func<bool> ready, string message)
        {
            float deadline = Time.realtimeSinceStartup + 20f;
            while (!ready() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(ready(), Is.True, message);
        }

        private static T Active<T>(string name) where T : Component
        {
            var go = GameObject.Find(name);
            Assert.That(go, Is.Not.Null, "Не виден объект " + name);
            var component = go.GetComponent<T>();
            Assert.That(component, Is.Not.Null, name);
            return component;
        }

        private static void Click(string name)
        {
            Button button = Active<Button>(name);
            Assert.That(button.IsInteractable(), Is.True, name);
            var pointer = AssertPointerHits<IPointerClickHandler>(button);
            ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerClickHandler);
        }

        private static PointerEventData AssertPointerHits<T>(Selectable control) where T : IEventSystemHandler
        {
            Canvas.ForceUpdateCanvases();
            var rect = (RectTransform)control.transform;
            var pos = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center));
            Assert.That(new Rect(0, 0, Screen.width, Screen.height).Contains(pos), Is.True, control.name);
            var pointer = new PointerEventData(EventSystem.current) { position = pos };
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(pointer, hits);
            Assert.That(hits, Is.Not.Empty, control.name);
            Assert.That(ExecuteEvents.GetEventHandler<T>(hits[0].gameObject), Is.EqualTo(control.gameObject),
                "Другой элемент перехватывает указатель: " + control.name);
            return pointer;
        }
    }
}
