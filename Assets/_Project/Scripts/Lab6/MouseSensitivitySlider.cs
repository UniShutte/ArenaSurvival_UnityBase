using ArenaSurvival.Player;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ArenaSurvival.Lab6
{
    /// <summary>Меняет множитель чувствительности. SettingsPanel.Close сохраняет настройки на диск.</summary>
    [RequireComponent(typeof(Slider))]
    public sealed class MouseSensitivitySlider : MonoBehaviour
    {
        [SerializeField] private TMP_Text valueLabel;
        private Slider slider;

        private void Awake()
        {
            slider = GetComponent<Slider>();

            if (valueLabel != null) 
                return;

            Debug.LogError("MouseSensitivitySlider: назначьте текст текущего значения в Value Label.", this);
            enabled = false;
        }

        private void OnEnable()
        {
            if (valueLabel == null) 
                return;

            slider.wholeNumbers = false;
            slider.minValue = MouseSensitivityPreferences.Minimum;
            slider.maxValue = MouseSensitivityPreferences.Maximum;

            slider.SetValueWithoutNotify(MouseSensitivityPreferences.Read());
            ShowValue(slider.value);
            slider.onValueChanged.AddListener(OnSliderChanged);
        }

        private void OnDisable() => slider.onValueChanged.RemoveListener(OnSliderChanged);

        private void OnSliderChanged(float value)
        {
            MouseSensitivityPreferences.Write(value);
            ShowValue(value);
        }

        private void ShowValue(float value) => valueLabel.text = $"{value:F2} x";
    }
}
