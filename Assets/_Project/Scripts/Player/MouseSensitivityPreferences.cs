using UnityEngine;

namespace ArenaSurvival.Player
{
    /// <summary>Задаёт допустимый диапазон и ключ сохранения чувствительности обзора.</summary>
    public static class MouseSensitivityPreferences
    {
        private const string Key = "AS.Settings.LookMultiplier.v1";

        public const float Minimum = 0.5f;
        public const float Maximum = 2f;
        public const float Default = 1f;

        public static float Normalize(float value) => float.IsNaN(value) || float.IsInfinity(value)
            ? Default : Mathf.Clamp(value, Minimum, Maximum);

        public static float Read() => Normalize(PlayerPrefs.GetFloat(Key, Default));

        public static void Write(float value) => PlayerPrefs.SetFloat(Key, Normalize(value));
    }
}
