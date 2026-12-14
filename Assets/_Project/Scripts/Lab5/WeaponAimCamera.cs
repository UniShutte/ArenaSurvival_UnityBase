// Тип Weapon лежит в сборке ArenaSurvival.Core — она указана в ссылках asmdef.
using ArenaSurvival.Combat;
// CinemachineVirtualCamera из пакета Cinemachine 2.10.
using Cinemachine;
using UnityEngine;

namespace ArenaSurvival.Lab5
{
    /// <summary>
    /// Переключает прицел через приоритеты камер. В учебной сцене с одной камерой
    /// сохраняет прежнее управление углом обзора. Поворот остаётся в PlayerLook.
    /// </summary>
    [DefaultExecutionOrder(300)] // Update выполняется после Weapon (порядок 200)
    public sealed class WeaponAimCamera : MonoBehaviour
    {
        [SerializeField] private float normalFov = 60; // обычный угол обзора
        [SerializeField] private float aimFov = 48;    // угол обзора в прицеливании
        [SerializeField] private CinemachineVirtualCamera hipCamera;
        [SerializeField] private CinemachineVirtualCamera adsCamera;
        private Weapon weapon;
        private CinemachineVirtualCamera legacyCamera;

        private const int HipPriority = 10;
        private const int AdsPriority = 20;

        private void Start()
        {
            weapon = GetComponent<Weapon>();
            if (weapon != null && hipCamera != null && adsCamera != null && hipCamera != adsCamera)
            {
                hipCamera.Priority = HipPriority;
                adsCamera.Priority = 0;
                return;
            }
            if (weapon != null && hipCamera == null && adsCamera == null)
            {
                legacyCamera = FindFirstObjectByType<CinemachineVirtualCamera>();
                if (legacyCamera != null) return;
            }
            Debug.LogError("WeaponAimCamera: назначьте оружие и две разные виртуальные камеры либо одну учебную камеру в сцене.", this);
            enabled = false;
        }

        private void Update()
        {
            bool aiming = Time.timeScale > 0f && weapon.isActiveAndEnabled && weapon.IsAiming;
            if (adsCamera != null)
            {
                int priority = aiming ? AdsPriority : 0;
                if (adsCamera.Priority != priority) adsCamera.Priority = priority;
                return;
            }

            float target = aiming ? aimFov : normalFov;
            legacyCamera.m_Lens.FieldOfView = Mathf.MoveTowards(legacyCamera.m_Lens.FieldOfView, target, 90 * Time.deltaTime);
        }

        private void OnDisable()
        {
            if (adsCamera != null) adsCamera.Priority = 0;
        }
    }
}
