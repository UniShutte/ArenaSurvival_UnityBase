using UnityEngine;

namespace ArenaSurvival.Player
{
    /// <summary>
    /// Проигрывает шаги по фактическому перемещению персонажа.
    ///
    /// Используется скорость CharacterController, а не факт нажатия W:
    /// у стены кнопка нажата, но персонаж не шагает.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class PlayerFootsteps : MonoBehaviour
    {
        [Header("References")]
        [SerializeField]
        private AudioSource footstepSource;

        [SerializeField]
        private PlayerMovement playerMovement;

        [SerializeField]
        private AudioClip[] stepClips;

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

        private void Awake()
        {
            characterController =
                GetComponent<CharacterController>();

            if (playerMovement == null)
                playerMovement = GetComponent<PlayerMovement>();

            if (footstepSource == null || stepClips == null || stepClips.Length == 0)
            {
                Debug.LogError(
                    "PlayerFootsteps: назначьте AudioSource и клипы шагов.",
                    this);

                enabled = false;
            }
        }

        private void Update()
        {
            // Во время паузы или при выключенном движении шагов нет.
            if (Time.timeScale == 0f ||
                (playerMovement != null && !playerMovement.enabled))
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

            bool crouching = playerMovement != null && playerMovement.IsCrouching;
            float required = crouching ? stepDistance * crouchDistanceMultiplier : stepDistance;
            if (travelled < required) return;

            travelled = 0f;
            // pitch меняется у отдельного источника шагов,
            // а не у источника выстрелов.
            footstepSource.pitch = Random.Range(0.95f, 1.05f);
            footstepSource.PlayOneShot(
                stepClips[Random.Range(0, stepClips.Length)],
                crouching ? crouchVolumeScale : 1f);
        }
    }
}
