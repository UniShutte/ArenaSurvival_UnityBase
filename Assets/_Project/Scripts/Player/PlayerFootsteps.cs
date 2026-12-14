using ArenaSurvival.Combat;
using UnityEngine;

namespace ArenaSurvival.Player
{
    /// <summary>
    /// Озвучивает шаги, прыжок и фактическое покрытие при приземлении.
    ///
    /// Используется скорость CharacterController, а не факт нажатия W:
    /// у стены кнопка нажата, но персонаж не шагает.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    [RequireComponent(typeof(PlayerMovement))]
    public sealed class PlayerFootsteps : MonoBehaviour
    {
        [Header("References")]
        [SerializeField]
        private AudioSource footstepSource;

        [SerializeField]
        private PlayerMovement playerMovement;

        [SerializeField]
        private AudioClip[] stepClips;
        [SerializeField] private AudioClip[] gravelSteps;
        [SerializeField] private AudioClip[] slabSteps;
        [SerializeField] private AudioClip[] soilLandings;
        [SerializeField] private AudioClip[] gravelLandings;
        [SerializeField] private AudioClip[] slabLandings;
        [SerializeField] private AudioClip jumpClip;

        [Header("Steps")]
        [SerializeField, Min(0.1f)]
        private float stepDistance = 1.6f;

        [SerializeField, Min(0f)]
        private float minimumSpeed = 0.1f;

        [SerializeField, Min(1f)]
        private float crouchDistanceMultiplier = 1.4f;

        [SerializeField, Range(0f, 1f)]
        private float crouchVolumeScale = 0.5f;

        private CharacterController characterController;
        private float travelled;
        private float sourceVolume;

        private void Awake()
        {
            characterController =
                GetComponent<CharacterController>();

            if (playerMovement == null)
                playerMovement = GetComponent<PlayerMovement>();

            if (footstepSource == null || !HasClips(stepClips))
            {
                Debug.LogError(
                    "PlayerFootsteps: назначьте AudioSource и клипы шагов.",
                    this);

                enabled = false;
                return;
            }

            sourceVolume = footstepSource.volume;
        }

        private void OnEnable()
        {
            playerMovement.Jumped += OnJumped;
            playerMovement.Landed += OnLanded;
        }

        private void OnDisable()
        {
            if (playerMovement == null) return;
            playerMovement.Jumped -= OnJumped;
            playerMovement.Landed -= OnLanded;
        }

        private void LateUpdate()
        {
            // Во время паузы или при выключенном движении шагов нет.
            if (Time.timeScale == 0f || !playerMovement.enabled)
            {
                travelled = 0f;
                return;
            }

            // Только горизонтальная составляющая: падение не является шагом.
            Vector3 planar = Vector3.ProjectOnPlane(characterController.velocity, Vector3.up);
            float speed = planar.magnitude;

            if (!characterController.isGrounded || speed < minimumSpeed)
            {
                travelled = 0f;
                return;
            }

            travelled += speed * Time.deltaTime;

            bool crouching = playerMovement.IsCrouching;
            float required = crouching ? stepDistance * crouchDistanceMultiplier : stepDistance;
            if (travelled < required) return;

            travelled -= required;
            if (!playerMovement.TryGetGroundContact(out RaycastHit hit)) return;
            Play(Choose(GetSteps(TerrainContactSurface.Resolve(hit.collider, hit.point))),
                crouching ? crouchVolumeScale : 1f);
        }

        private void OnJumped()
        {
            travelled = 0f;
            Play(jumpClip, 0.85f);
        }

        private void OnLanded(RaycastHit hit, float impactSpeed)
        {
            travelled = 0f;
            GroundSurface surface = TerrainContactSurface.Resolve(hit.collider, hit.point);
            AudioClip[] clips = surface switch
            {
                GroundSurface.Gravel => gravelLandings,
                GroundSurface.Slabs => slabLandings,
                _ => soilLandings
            };
            float strength = Mathf.Lerp(0.65f, 1f, Mathf.InverseLerp(3.6f, 9f, impactSpeed));
            Play(Choose(HasClips(clips) ? clips : GetSteps(surface)), strength);
        }

        private AudioClip[] GetSteps(GroundSurface surface)
        {
            if (surface == GroundSurface.Gravel && HasClips(gravelSteps)) return gravelSteps;
            if (surface == GroundSurface.Slabs && HasClips(slabSteps)) return slabSteps;
            return stepClips;
        }

        private static bool HasClips(AudioClip[] clips) => clips != null && clips.Length > 0;

        private AudioClip Choose(AudioClip[] clips)
        {
            int index = Random.Range(0, clips.Length);
            if (clips.Length > 1 && clips[index] == footstepSource.clip)
                index = (index + 1) % clips.Length;
            return clips[index];
        }

        private void Play(AudioClip clip, float volume)
        {
            if (clip == null) return;
            footstepSource.pitch = Random.Range(0.95f, 1.05f);
            footstepSource.clip = clip;
            footstepSource.volume = sourceVolume * volume;
            footstepSource.Play();
        }
    }
}
