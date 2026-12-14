using ArenaSurvival.Combat;
using UnityEngine;

namespace ArenaSurvival.Enemies
{
    [RequireComponent(typeof(EnemyAgent), typeof(Rigidbody))]
    public sealed class EnemyAudioFeedback : MonoBehaviour
    {
        [SerializeField] private AudioSource rollingSource;
        [SerializeField] private AudioSource cuePrefab;
        [SerializeField] private AudioClip spawnClip;
        [SerializeField] private AudioClip destroyedClip;

        private EnemyAgent agent;
        private Rigidbody body;
        private float rollingVolume;

        private void Awake()
        {
            agent = GetComponent<EnemyAgent>();
            body = GetComponent<Rigidbody>();
            if (rollingSource != null) rollingVolume = rollingSource.volume;
        }

        private void OnEnable() => agent.Defeated += PlayDestroyed;

        private void Start() => SpatialOneShot.Play(cuePrefab, spawnClip, body.position, 0.8f);

        private void Update()
        {
            if (rollingSource == null || AudioListener.pause) return;
            if (Time.timeScale <= 0f)
            {
                rollingSource.Stop();
                rollingSource.volume = 0f;
                return;
            }

            Vector3 velocity = body.linearVelocity;
            float speed = new Vector2(velocity.x, velocity.z).magnitude;
            float motion = Mathf.InverseLerp(0.3f, 3f, speed);
            float target = rollingVolume * Mathf.Sqrt(motion);
            rollingSource.volume = Mathf.MoveTowards(rollingSource.volume, target,
                6f * rollingVolume * Time.deltaTime);

            if (target > 0f)
            {
                rollingSource.pitch = Mathf.Lerp(0.88f, 1.12f, motion);
                if (!rollingSource.isPlaying) rollingSource.Play();
            }
            else if (rollingSource.isPlaying && rollingSource.volume <= 0f) rollingSource.Stop();
        }

        private void PlayDestroyed(EnemyAgent enemy) =>
            SpatialOneShot.Play(cuePrefab, destroyedClip, body.position);

        private void OnDisable()
        {
            agent.Defeated -= PlayDestroyed;
            if (rollingSource == null) return;
            rollingSource.Stop();
            rollingSource.volume = 0f;
        }
    }
}
