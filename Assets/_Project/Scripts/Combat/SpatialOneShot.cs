using UnityEngine;

namespace ArenaSurvival.Combat
{
    /// <summary>Источник не зависит от жизни цели и от масштаба игрового времени.</summary>
    internal sealed class SpatialOneShot : MonoBehaviour
    {
        private AudioSource source;
        private double lastTick;
        private double remaining;

        internal static void Play(AudioSource template, AudioClip clip, Vector3 point, float volume = 1f)
        {
            if (template == null || clip == null) return;
            AudioSource audio = Instantiate(template, point, Quaternion.identity);
            audio.clip = clip;
            audio.volume *= volume;
            var lifetime = audio.gameObject.AddComponent<SpatialOneShot>();
            lifetime.source = audio;
            lifetime.lastTick = Time.realtimeSinceStartupAsDouble;
            lifetime.remaining = clip.length / Mathf.Max(0.1f, Mathf.Abs(audio.pitch)) + 1.0;
            audio.Play();
        }

        private void Update()
        {
            double now = Time.realtimeSinceStartupAsDouble;
            double elapsed = now - lastTick;
            lastTick = now;
            // Unity сообщает isPlaying == false и при паузе слушателя.
            if (AudioListener.pause && !source.ignoreListenerPause) return;
            remaining -= elapsed;
            // Если устройство пропало, движок может оставить isPlaying включённым.
            if (!source.isPlaying || remaining <= 0.0) Destroy(gameObject);
        }
    }
}
