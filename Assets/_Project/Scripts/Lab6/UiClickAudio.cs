using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ArenaSurvival.Lab6
{
    /// <summary>A scene-owned UI source that remains audible while the listener is paused.</summary>
    [RequireComponent(typeof(AudioSource))]
    public sealed class UiClickAudio : MonoBehaviour
    {
        [SerializeField] private AudioClip click;
        [SerializeField] private AudioClip tick;
        [SerializeField] private AudioClip pauseOn;
        [SerializeField] private AudioClip pauseOff;
        [SerializeField] private Transform[] menuRoots;
        private readonly List<Action> releaseBindings = new();
        private AudioSource source;
        private GameObject selection;
        private float nextTick;

        private void Awake()
        {
            source = GetComponent<AudioSource>();
            source.ignoreListenerPause = true;
            if (click == null)
            {
                Debug.LogError("UiClickAudio: assign Click.", this);
                enabled = false;
            }
        }

        private void OnEnable()
        {
            if (menuRoots == null) return;
            foreach (var root in menuRoots)
            {
                if (root == null) continue;
                foreach (var button in root.GetComponentsInChildren<Button>(true))
                {
                    if (HasClickBinding(button)) continue;
                    button.onClick.AddListener(PlayClick);
                    releaseBindings.Add(() => { if (button != null) button.onClick.RemoveListener(PlayClick); });
                }
                foreach (var slider in root.GetComponentsInChildren<Slider>(true))
                {
                    slider.onValueChanged.AddListener(OnSliderChanged);
                    releaseBindings.Add(() => { if (slider != null) slider.onValueChanged.RemoveListener(OnSliderChanged); });
                }
                foreach (var toggle in root.GetComponentsInChildren<Toggle>(true))
                {
                    toggle.onValueChanged.AddListener(OnToggleChanged);
                    releaseBindings.Add(() => { if (toggle != null) toggle.onValueChanged.RemoveListener(OnToggleChanged); });
                }
                foreach (var dropdown in root.GetComponentsInChildren<TMP_Dropdown>(true))
                {
                    dropdown.onValueChanged.AddListener(OnDropdownChanged);
                    releaseBindings.Add(() => { if (dropdown != null) dropdown.onValueChanged.RemoveListener(OnDropdownChanged); });
                }
            }
        }

        private void OnDisable()
        {
            foreach (var release in releaseBindings) release();
            releaseBindings.Clear();
            selection = null;
        }

        private void LateUpdate()
        {
            var current = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            if (current == selection) return;
            selection = current;
            if (current == null || menuRoots == null ||
                !current.TryGetComponent(out Selectable control) || !control.IsInteractable()) return;
            foreach (var root in menuRoots)
                if (root != null && current.transform.IsChildOf(root))
                {
                    PlayTick();
                    return;
                }
        }

        private bool HasClickBinding(Button button)
        {
            for (int i = 0; i < button.onClick.GetPersistentEventCount(); i++)
                if (button.onClick.GetPersistentMethodName(i) == nameof(PlayClick) &&
                    button.onClick.GetPersistentTarget(i) == this &&
                    button.onClick.GetPersistentListenerState(i) != UnityEngine.Events.UnityEventCallState.Off)
                    return true;
            return false;
        }

        private void OnSliderChanged(float _) => PlayTick();
        private void OnToggleChanged(bool _) => PlayTick();
        private void OnDropdownChanged(int _) => PlayTick();

        private void PlayTick()
        {
            // Удержание стрелки и перетаскивание ползунка не должны нагромождать звуки.
            if (Time.unscaledTime < nextTick || tick == null) return;
            nextTick = Time.unscaledTime + 0.12f;
            Play(tick, 0.65f);
        }

        public void PlayClick()
        {
            nextTick = Time.unscaledTime + 0.12f;
            Play(click, 0.8f);
        }

        public void PlayPause(bool paused)
        {
            nextTick = Time.unscaledTime + 0.16f;
            Play(paused ? pauseOn : pauseOff, 0.8f);
        }

        private void Play(AudioClip clip, float level)
        {
            if (isActiveAndEnabled && clip != null) source.PlayOneShot(clip, level);
        }
    }
}
