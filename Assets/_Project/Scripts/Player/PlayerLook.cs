using UnityEngine;

namespace ArenaSurvival.Player
{
    /// <summary>Поворачивает игрока и CameraTarget. Клавишу Escape обрабатывает PauseMenu.</summary>
    [RequireComponent(typeof(PlayerInputReader))]
    public sealed class PlayerLook : MonoBehaviour
    {
        [Header("Ссылки")]
        [SerializeField] private Transform cameraTransform;
        [Header("Настройки обзора")]
        [SerializeField, Min(0f)] private float mouseSensitivity = 0.08f;
        [SerializeField, Range(0f, 89f)] private float verticalLookLimit = 85f;

        private PlayerInputReader inputReader;
        private float cameraPitch;
        private float lookMultiplier;
        private bool isCursorLocked;

        public bool IsCursorLocked => isCursorLocked;

        private void Awake()
        {
            inputReader = GetComponent<PlayerInputReader>();
            if (cameraTransform == null)
            {
                Camera childCamera = GetComponentInChildren<Camera>();
                if (childCamera != null) cameraTransform = childCamera.transform;
            }
            if (cameraTransform == null)
            {
                Debug.LogError("PlayerLook: назначьте CameraTarget игрока.", this);
                enabled = false;
                return;
            }
            LockCursor();
        }

        private void Update()
        {
            if (Time.timeScale <= 0f) return;
            if (!isCursorLocked && inputReader.WasPrimaryButtonPressed()) LockCursor();
            if (!isCursorLocked) return;

            Vector2 delta = inputReader.ReadLookDelta();
            float effectiveSensitivity = mouseSensitivity * lookMultiplier;
            transform.Rotate(Vector3.up * (delta.x * effectiveSensitivity), Space.Self);
            cameraPitch = Mathf.Clamp(cameraPitch - delta.y * effectiveSensitivity,
                -verticalLookLimit, verticalLookLimit);
            cameraTransform.localRotation = Quaternion.Euler(cameraPitch, 0f, 0f);
        }

        public void SetCursorLocked(bool locked)
        {
            if (locked) LockCursor();
            else UnlockCursor();
        }

        private void LockCursor()
        {
            // При продолжении PauseMenu блокирует курсор, и новые настройки применяются без перезагрузки.
            lookMultiplier = MouseSensitivityPreferences.Read();
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            isCursorLocked = true;
        }

        private void UnlockCursor()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            isCursorLocked = false;
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus) UnlockCursor();
        }

        private void OnDisable() => UnlockCursor();
    }
}
