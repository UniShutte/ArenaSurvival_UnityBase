using System;
using System.Collections;
using System.Collections.Generic;
using ArenaSurvival.Combat;
using ArenaSurvival.Enemies;
using ArenaSurvival.HealthSystem;
using ArenaSurvival.Player;
using Cinemachine;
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
        private const string LookPreference = "AS.Settings.LookMultiplier.v1";
        private const string Arena03Record = "AS.Progress.v1.Best.Assets/_Project/Scenes/Arena_03.unity";
        private readonly List<Action> restore = new();
        private Keyboard keyboard;
        private Mouse mouse;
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
            float look = PlayerPrefs.GetFloat(LookPreference);
            Remember(LookPreference, () => PlayerPrefs.SetFloat(LookPreference, look));
            int best = PlayerPrefs.GetInt(Arena03Record);
            Remember(Arena03Record, () => PlayerPrefs.SetInt(Arena03Record, best));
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
            if (mouse != null) InputSystem.RemoveDevice(mouse);
            mouse = null;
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
            yield return Click("SettingsButton");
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
            yield return Click("BackButton");
            yield return Click("SettingsButton");
            Assert.That(Active<Slider>("MasterSlider").value, Is.EqualTo(0.25f));
            Assert.That(PlayerPrefs.GetFloat("AS.MasterVolume"), Is.EqualTo(0.25f));
            yield return Click("BackButton");
            yield return EnterArena(0, "Arena_02");
            yield return Escape();
            yield return Click("PauseSettingsButton");
            Assert.That(Active<Slider>("MasterSlider").value, Is.EqualTo(0.25f));
        }

        [UnityTest]
        public IEnumerator BothArenasSupportPauseSettingsRestartAndReturn()
        {
            for (int i = 0; i < 2; i++)
            {
                string scene = i == 0 ? "Arena_02" : "Arena_03";
                yield return EnterArena(i, scene);
                var session = UnityEngine.Object.FindFirstObjectByType<GameSession>();
                var weapon = session.PlayerWeapon;
                Assert.That(Active<TMP_Text>("ReserveText").text,
                    Is.EqualTo(weapon.HasLimitedReserve ? $"{weapon.Reserve:D2} / {weapon.ReserveCapacity:D2}" : "Без лимита"));
                Assert.That(Active<TMP_Text>("WaveText").text, Does.StartWith(i == 0 ? "Волна " : "Режим: "));
                yield return Escape();
                Assert.That(Time.timeScale, Is.Zero);
                Assert.That(AudioListener.pause, Is.True);
                Assert.That(GameObject.Find("BattlefieldUi"), Is.Null);
                yield return Click("PauseSettingsButton");
                yield return Click("ApplyDisplayButton");
                yield return Click("RevertButton");
                yield return Click("BackButton");
                yield return Click("ResumeButton");
                yield return WaitFor(() => Time.timeScale > 0f, "Игра не продолжилась");
                Assert.That(AudioListener.pause, Is.False);
                if (i == 0) session.PlayerHealth.ApplyDamage(session.PlayerHealth.CurrentHealth);
                else
                {
                    foreach (var enemy in UnityEngine.Object.FindObjectsByType<EnemyAgent>(FindObjectsSortMode.None))
                    {
                        var health = enemy.GetComponent<Health>();
                        health.ApplyDamage(health.CurrentHealth);
                    }
                }
                yield return CheckResult(session, i == 1);
                if (i == 0)
                {
                    yield return Click("RestartButton");
                    yield return WaitFor(() => session == null && ArenaReady(scene), "Перезапуск не создал новый раунд");
                    if (GameObject.Find("PausePanel") == null) yield return Escape();
                    yield return WaitFor(() => GameObject.Find("PausePanel") != null,
                        "После перезапуска не открылась пауза");
                    yield return Click("PauseMainMenuButton");
                }
                else yield return Click("ResultMainMenuButton");
                yield return WaitFor(() => SceneManager.GetActiveScene().name == "MainMenu" && PanelReady(),
                    "Не удалось вернуться в главное меню");
                Assert.That(Time.timeScale, Is.EqualTo(1f));
                Assert.That(AudioListener.pause, Is.False);
            }
        }

        [UnityTest]
        public IEnumerator HudShowsEachSlotAndActualPosture()
        {
            yield return EnterArena(0, "Arena_02");
            var session = UnityEngine.Object.FindFirstObjectByType<GameSession>();
            var weapon = session.PlayerWeapon;
            var silhouettes = new HashSet<Sprite>();
            var cartridges = new HashSet<Sprite>();
            var supplies = new HashSet<Sprite>();
            TMP_FontAsset font = Active<TMP_Text>("WeaponName").font;
            Assert.That(font.name, Is.EqualTo("Terminal Cyrillic SDF"));

            foreach (Key key in new[] { Key.Digit1, Key.Digit2, Key.Digit3 })
            {
                yield return Press(key);
                Assert.That(weapon.CurrentIndex, Is.EqualTo((int)key - (int)Key.Digit1));
                Assert.That(Active<TMP_Text>("AmmoText").text, Is.EqualTo($"{weapon.Ammo:D2} / {weapon.CurrentData.magazineSize:D2}"));
                Assert.That(Active<TMP_Text>("ReserveText").text, Is.EqualTo($"{weapon.Reserve:D2} / {weapon.ReserveCapacity:D2}"));
                AssertDistinctIcon("WeaponSilhouette", silhouettes);
                AssertDistinctIcon("CartridgeIcon", cartridges);
                AssertDistinctIcon("SupplyBoxIcon", supplies);
                foreach (TMP_Text label in Active<RectTransform>("BattlefieldUi").GetComponentsInChildren<TMP_Text>())
                {
                    label.ForceMeshUpdate();
                    Assert.That(label.font, Is.SameAs(font), label.name);
                    Assert.That(label.isTextTruncated, Is.False,
                        $"{label.name}: «{label.text}», {label.rectTransform.rect.size}; нужно {label.GetPreferredValues(label.text)}");
                }
            }
            Assert.That(Active<TMP_Text>("PlayerHealthText").text,
                Is.EqualTo($"{session.PlayerHealth.CurrentHealth} / {session.PlayerHealth.MaximumHealth}"));
            Assert.That(Active<TMP_Text>("EnemiesText").text, Is.EqualTo($"Враги: {session.RemainingEnemies}"));

            var movement = weapon.GetComponent<PlayerMovement>();
            var controller = weapon.GetComponent<CharacterController>();
            float standingTop = controller.bounds.max.y;
            var posture = Active<TMP_Text>("PostureText");
            var icon = Active<Image>("PostureIcon");
            var standing = icon.sprite;
            Assert.That(standing, Is.Not.Null);
            Assert.That(posture.text, Is.EqualTo("СТОЯ"));
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.LeftCtrl));
            yield return WaitFor(() => movement.IsCrouching && posture.text == "ПРИСЕД", "HUD не показал присед");
            Assert.That(icon.sprite, Is.Not.Null.And.Not.SameAs(standing));

            var ceiling = new GameObject("Потолок для проверки приседа").AddComponent<BoxCollider>();
            ceiling.size = new Vector3(1f, 0.1f, 1f);
            Vector3 center = controller.bounds.center;
            ceiling.transform.position = new Vector3(center.x, (standingTop + controller.bounds.max.y) * 0.5f, center.z);
            Physics.SyncTransforms();
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
            yield return null;
            Assert.That(movement.IsCrouching, Is.True);
            Assert.That(posture.text, Is.EqualTo("ПРИСЕД"), "Отпущенная клавиша не означает, что боец смог встать.");
            UnityEngine.Object.Destroy(ceiling.gameObject);
            yield return WaitFor(() => !movement.IsCrouching && posture.text == "СТОЯ", "HUD не показал вставание");
            Assert.That(icon.sprite, Is.SameAs(standing));
        }

        [UnityTest]
        public IEnumerator AmmoBoxesKeepUnusedCartridgesAndOnlySoundOnTransfer()
        {
            yield return EnterArena(0, "Arena_02");
            var weapon = UnityEngine.Object.FindFirstObjectByType<GameSession>().PlayerWeapon;
            var source = weapon.transform.Find("AmmoPickupAudio").GetComponent<AudioSource>();
            Assert.That(source.outputAudioMixerGroup, Is.Not.Null);
            Assert.That(weapon.TryAddReserve(0, weapon.ReserveCapacity - weapon.Reserve), Is.Positive);
            Assert.That(weapon.TryAddReserve(1, 57), Is.EqualTo(57));
            source.Stop();
            var events = new List<(int, int)>();
            weapon.ReserveAdded += (slot, count) => events.Add((slot, count));
            var controller = weapon.GetComponent<CharacterController>();
            var pistol = Active<AmmoPickup>("Ammo_Pistol");
            MoveIntoCapsule(pistol, controller);
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            Assert.That(pistol.Remaining, Is.EqualTo(12));
            Assert.That(pistol.gameObject.activeSelf, Is.True);
            Assert.That(events, Is.Empty);
            Assert.That(source.isPlaying, Is.False);

            var rifle = Active<AmmoPickup>("Ammo_Rifle");
            Assert.That(weapon.CurrentIndex, Is.Zero, "В руках пистолет, пополняется винтовка.");
            MoveIntoCapsule(rifle, controller);
            yield return WaitFor(() => rifle.Remaining != 20, "Триггер не передал патроны от винтовки");
            Assert.That(rifle.Remaining, Is.EqualTo(17));
            Assert.That(rifle.gameObject.activeSelf, Is.True);
            Assert.That(events, Is.EqualTo(new[] { (1, 3) }));
            Assert.That(source.isPlaying, Is.True);
            yield return Press(Key.Digit2);
            Assert.That(weapon.Reserve, Is.EqualTo(weapon.ReserveCapacity));
            Assert.That(Active<TMP_Text>("ReserveText").text, Is.EqualTo("80 / 80"));

            var shotgun = Active<AmmoPickup>("Ammo_Shotgun ");
            MoveIntoCapsule(shotgun, controller);
            yield return WaitFor(() => !shotgun.gameObject.activeSelf, "Пустая коробка не исчезла");
            Assert.That(shotgun.Remaining, Is.Zero);
            Assert.That(events, Is.EqualTo(new[] { (1, 3), (2, 8) }));
        }

        private static void AssertDistinctIcon(string name, HashSet<Sprite> set)
        {
            var icon = Active<Image>(name);
            Assert.That(icon.isActiveAndEnabled && icon.sprite != null && set.Add(icon.sprite), Is.True, name);
        }

        private static void MoveIntoCapsule(AmmoPickup pickup, CharacterController controller)
        {
            var trigger = pickup.GetComponent<BoxCollider>();
            pickup.transform.position += controller.bounds.center - trigger.bounds.center;
            Physics.SyncTransforms();
            Assert.That(trigger.bounds.Intersects(controller.bounds), Is.True, pickup.name);
        }

        [UnityTest]
        public IEnumerator BothArenasBlendAdsOnTheExistingMainCamera()
        {
            mouse = InputSystem.AddDevice<Mouse>();
            for (int i = 0; i < 2; i++)
            {
                yield return EnterArena(i, i == 0 ? "Arena_02" : "Arena_03");
                var view = Camera.main;
                Assert.That(UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsSortMode.None), Is.EqualTo(new[] { view }));
                Assert.That(UnityEngine.Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None), Has.Length.EqualTo(1));
                var brain = view.GetComponent<CinemachineBrain>();
                var cameras = UnityEngine.Object.FindObjectsByType<CinemachineVirtualCamera>(FindObjectsSortMode.None);
                Assert.That(cameras, Has.Length.EqualTo(2));
                var hip = Active<CinemachineVirtualCamera>("VC_Hip");
                var ads = Active<CinemachineVirtualCamera>("VC_Aim");
                Assert.That(ads.Follow, Is.Not.Null.And.SameAs(hip.Follow));
                Assert.That(brain.m_DefaultBlend.m_Time, Is.EqualTo(0.18f).Within(0.001f));
                yield return WaitFor(() => brain.ActiveVirtualCamera?.VirtualCameraGameObject == hip.gameObject &&
                    Mathf.Abs(view.fieldOfView - 65f) < 0.05f,
                    "Обычная камера не заняла нужное положение");

                InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Right));
                yield return WaitFor(() => view.fieldOfView < 64.9f, "Удержание ПКМ не запустило переход");
                Assert.That(brain.IsBlending && view.fieldOfView > 42f, Is.True, "Угол не должен меняться скачком.");
                yield return WaitFor(() => brain.ActiveVirtualCamera?.VirtualCameraGameObject == ads.gameObject &&
                    !brain.IsBlending, "Камера ADS не стала активной");
                Assert.That(view.fieldOfView, Is.EqualTo(42f).Within(0.05f));
                Assert.That(Vector3.Distance(view.transform.position, ads.Follow.position), Is.LessThan(0.02f));
                InputSystem.QueueStateEvent(mouse, new MouseState());
                yield return WaitFor(() => brain.ActiveVirtualCamera?.VirtualCameraGameObject == hip.gameObject &&
                    !brain.IsBlending, "После отпускания ПКМ обычный вид не вернулся");
                Assert.That(view.fieldOfView, Is.EqualTo(65f).Within(0.05f));
                Assert.That(Camera.main, Is.SameAs(view));
                if (i == 0)
                {
                    yield return SceneManager.LoadSceneAsync("MainMenu");
                    yield return WaitFor(PanelReady, "Главное меню не подготовило настройки");
                }
            }
        }

        [UnityTest]
        public IEnumerator LookAndUiVolumeStayIndependent()
        {
            yield return Click("SettingsButton");
            Slider look = Active<Slider>("LookSlider");
            Slider uiVolume = Active<Slider>("UISlider");
            float nextLook = look.value < 1f ? 1.25f : 0.75f;
            uiVolume.SetValueWithoutNotify(1f);
            uiVolume.value = 0.32f;
            look.value = nextLook;

            Assert.That(MouseSensitivityPreferences.Read(), Is.EqualTo(nextLook).Within(0.0001f));
            Assert.That(AppSettings.Instance.GetVolume(5), Is.EqualTo(0.32f).Within(0.0001f),
                "Чувствительность мыши изменила громкость UI.");
            Assert.That(PlayerPrefs.GetFloat("AS.UIVolume"), Is.EqualTo(0.32f).Within(0.0001f));

            uiVolume.value = 0.46f;
            Assert.That(MouseSensitivityPreferences.Read(), Is.EqualTo(nextLook).Within(0.0001f),
                "Громкость UI изменила чувствительность мыши.");
            yield return Click("BackButton");
            yield return Click("SettingsButton");
            Assert.That(Active<Slider>("LookSlider").value, Is.EqualTo(nextLook).Within(0.0001f));
            Assert.That(Active<Slider>("UISlider").value, Is.EqualTo(0.46f).Within(0.0001f));
            yield return null;
        }

        [UnityTest]
        public IEnumerator KeyboardNavigatesMenusAndRestoresFocus()
        {
            AssertSelected("PlayButton");
            yield return Press(Key.DownArrow);
            AssertSelected("SettingsButton");
            yield return Press(Key.Enter);
            AssertSelected("QualityDropdown");

            yield return Press(Key.UpArrow);
            AssertSelected("BackButton");
            yield return Press(Key.Enter);
            AssertSelected("SettingsButton");
        }

        [UnityTest]
        public IEnumerator EscapeUnwindsOneModalAtATimeAndResultKeepsKeyboardFocus()
        {
            yield return EnterArena(0, "Arena_02");
            yield return Escape();
            AssertSelected("ResumeButton");
            yield return Press(Key.DownArrow);
            AssertSelected("PauseSettingsButton");
            yield return Press(Key.Enter);
            AssertSelected("QualityDropdown");
            yield return Press(Key.Enter);
            var dropdown = Active<TMP_Dropdown>("QualityDropdown");
            Assert.That(dropdown.IsExpanded, Is.True);
            yield return Escape();
            yield return WaitFor(() => !dropdown.IsExpanded, "Список качества не закрылся");
            Assert.That(dropdown.gameObject.activeInHierarchy, Is.True);
            AssertSelected("QualityDropdown");

            foreach (string name in new[] { "VSyncToggle", "ResolutionDropdown", "WindowModeDropdown", "ApplyDisplayButton" })
            {
                yield return Press(Key.DownArrow);
                AssertSelected(name);
            }
            yield return Press(Key.Enter);
            AssertSelected("RevertButton");
            yield return Press(Key.DownArrow);
            AssertSelected("ConfirmButton");
            yield return Escape();
            Assert.That(GameObject.Find("Confirmation"), Is.Null);
            AssertSelected("ResolutionDropdown");
            Assert.That(Time.timeScale, Is.Zero);

            yield return Escape();
            AssertSelected("ResumeButton");
            yield return Press(Key.Enter);
            yield return WaitFor(() => Time.timeScale == 1f, "Enter не возобновил раунд");
            var session = UnityEngine.Object.FindFirstObjectByType<GameSession>();
            session.PlayerHealth.ApplyDamage(session.PlayerHealth.CurrentHealth);
            yield return CheckResult(session, false);
            yield return Press(Key.DownArrow);
            AssertSelected("ResultMainMenuButton");
            yield return Press(Key.Enter);
            yield return WaitFor(() => SceneManager.GetActiveScene().name == "MainMenu" && PanelReady(),
                "Возврат из результата клавиатурой не сработал");
            AssertSelected("PlayButton");
        }

        private static void AssertSelected(string name) =>
            Assert.That(EventSystem.current.currentSelectedGameObject?.name, Is.EqualTo(name));

        private static IEnumerator CheckResult(GameSession session, bool won)
        {
            Assert.That(session.State, Is.EqualTo(won ? RoundState.Won : RoundState.Lost));
            var card = Active<RectTransform>("TerminalResult");
            Assert.That(card.localScale.x, Is.LessThan(0.65f), "Карточка должна начать появление издалека.");
            float frozenTime = Time.time;
            Assert.That(Time.timeScale, Is.Zero);
            AssertSelected("RestartButton");
            Assert.That(Active<TMP_Text>("TerminalResultScore").text, Is.EqualTo(session.Score.ToString()));
            var title = Active<TMP_Text>("ResultText");
            Assert.That(title.text, Is.EqualTo(won ? "Операция выполнена" : "Операция прервана"));
            yield return WaitFor(() => card.localScale.x > 0.999f, "Карточка не долетела при остановленном игровом времени");
            Assert.That(Time.time, Is.EqualTo(frozenTime));
            title.ForceMeshUpdate();
            Assert.That(title.isTextTruncated, Is.False);
        }

        private static IEnumerator EnterArena(int index, string name)
        {
            Active<TMP_Dropdown>("LevelDropdown").value = index;
            yield return Click("PlayButton");
            yield return WaitFor(() => ArenaReady(name), "Не загрузилась " + name);
            yield return null;
        }

        private static bool PanelReady() =>
            UnityEngine.Object.FindFirstObjectByType<SettingsPanel>() is SettingsPanel p && p.IsReady;

        private static bool ArenaReady(string name) => SceneManager.GetActiveScene().name == name &&
            PanelReady() && UnityEngine.Object.FindFirstObjectByType<GameSession>() is GameSession s &&
            s.State == RoundState.Playing;

        private IEnumerator Escape() => Press(Key.Escape);

        private IEnumerator Press(Key key)
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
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

        private static IEnumerator Click(string name)
        {
            // uGUI не включает графику только что показанной панели в raycast до отрисовки.
            yield return null;
            Button button = Active<Button>(name);
            Assert.That(button.IsInteractable(), Is.True, name);
            var pointer = AssertPointerHits<IPointerClickHandler>(button);
            ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerClickHandler);
            yield return null;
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
            Assert.That(hits, Is.Not.Empty, $"{control.name} в {pos}, экран {Screen.width} × {Screen.height}");
            Assert.That(ExecuteEvents.GetEventHandler<T>(hits[0].gameObject), Is.EqualTo(control.gameObject),
                "Другой элемент перехватывает указатель: " + control.name);
            return pointer;
        }
    }
}
