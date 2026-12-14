using System;
using ArenaSurvival.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ArenaSurvival.Combat
{
    /// <summary>Ссылки и состояние одного слота оружия у конкретного игрока.</summary>
    [Serializable]
    public sealed class WeaponSlot
    {
        public WeaponData data;
        public ProjectilePool pool;
        public GameObject view;
        public Transform muzzle;
        [Min(0)] public int startingReserve = 36;
        [Min(0)] public int reserveCapacity = 90;
        [NonSerialized] public int ammo;
        [NonSerialized] public float nextShotTime;
        [NonSerialized] public AmmoReserve reserve;
    }

    /// <summary>Управляет стрельбой и перезарядкой. Резерв расходуется только после завершения перезарядки.</summary>
    [DefaultExecutionOrder(200)]
    public sealed class Weapon : MonoBehaviour
    {
        [SerializeField] private WeaponSlot[] slots;
        [SerializeField] private PlayerLook playerLook;
        [SerializeField] private Camera aimCamera;
        [SerializeField, Min(1)] private float maximumAimDistance = 500;
        [SerializeField] private bool useLimitedReserve;
        [SerializeField] private CombatImpactPalette impactPalette;

        private int current;
        private int aimMask;
        private float reloadEnd;
        private bool selectionApplied;
        private bool initialized;

        public bool IsReloading { get; private set; }
        public bool IsAiming { get; private set; }
        public int CurrentIndex => current;
        public int Ammo => slots[current].ammo;
        public WeaponData CurrentData => slots[current].data;
        public bool HasLimitedReserve => useLimitedReserve;
        public int Reserve => initialized && useLimitedReserve ? slots[current].reserve.Count : 0;
        public int ReserveCapacity => initialized && useLimitedReserve ? slots[current].reserve.Capacity : 0;

        public event Action Changed;
        public event Action<int> Fired;
        public event Action<int> DryFired;
        public event Action<int> ReloadStarted;
        public event Action<int, int> ReserveAdded;

        private void Start()
        {
            if (playerLook == null) playerLook = GetComponent<PlayerLook>();
            if (aimCamera == null) aimCamera = Camera.main;

            if (slots == null || slots.Length != 3 || playerLook == null || aimCamera == null)
            { Debug.LogError("Назначьте три слота оружия, Player Look и камеру прицеливания.", this); enabled = false; return; }

            foreach (WeaponSlot slot in slots)
            {
                if (slot == null || slot.data == null || slot.pool == null || slot.view == null || slot.muzzle == null
                    || slot.data.roundsPerMinute <= 0 || slot.data.magazineSize < 1 || slot.data.pellets < 1)
                { Debug.LogError("В слоте оружия не заполнены обязательные ссылки.", this); enabled = false; return; }

                slot.ammo = slot.data.magazineSize;
                if (useLimitedReserve) slot.reserve = new AmmoReserve(slot.startingReserve, slot.reserveCapacity);
            }

            aimMask = Physics.DefaultRaycastLayers & ~LayerMask.GetMask("Player", "Projectile", "UI");
            initialized = true;
            Select(0);
        }

        /// <summary>Пополняет резерв указанного слота и возвращает число принятых патронов.</summary>
        public int TryAddReserve(int slotIndex, int amount)
        {
            if (!initialized || !isActiveAndEnabled || !useLimitedReserve || Time.timeScale <= 0f ||
                slotIndex < 0 || slotIndex >= slots.Length) return 0;

            int added = slots[slotIndex].reserve.Add(amount);
            if (added > 0)
            {
                Changed?.Invoke();
                ReserveAdded?.Invoke(slotIndex, added);
            }
            return added;
        }

        private void Update()
        {
            if (Time.timeScale == 0 || !playerLook.IsCursorLocked) return;

            Keyboard keyboard = Keyboard.current;
            if (keyboard != null)
            {
                if (keyboard.digit1Key.wasPressedThisFrame) Select(0);
                else if (keyboard.digit2Key.wasPressedThisFrame) Select(1);
                else if (keyboard.digit3Key.wasPressedThisFrame) Select(2);
            }

            if (IsReloading && Time.time >= reloadEnd)
            {
                WeaponSlot slot = slots[current];
                int missing = CurrentData.magazineSize - slot.ammo;
                slot.ammo += useLimitedReserve ? slot.reserve.Take(missing) : missing;
                IsReloading = false;
                Changed?.Invoke();
            }

            if (keyboard != null && keyboard.rKey.wasPressedThisFrame) BeginReload();
            IsAiming = !IsReloading && Mouse.current != null && Mouse.current.rightButton.isPressed;
        }

        private void LateUpdate()
        {
            if (Time.timeScale == 0 || !playerLook.IsCursorLocked || IsReloading) return;
            Mouse mouse = Mouse.current;
            if (mouse == null) return;

            bool pressed = mouse.leftButton.wasPressedThisFrame;
            if (Ammo == 0)
            {
                // Пустой магазин щёлкает на новое нажатие, даже у автоматического оружия.
                if (pressed) DryFired?.Invoke(current);
                return;
            }
            bool requested = CurrentData.automatic ? mouse.leftButton.isPressed : pressed;
            if (requested && Time.time >= slots[current].nextShotTime) Fire();
        }

        private void Select(int index)
        {
            if (selectionApplied && index == current) return;
            selectionApplied = true;
            IsReloading = false;
            IsAiming = false;
            current = index;

            for (int i = 0; i < slots.Length; i++) slots[i].view.SetActive(i == current);
            Changed?.Invoke();
        }

        private void BeginReload()
        {
            if (IsReloading || Ammo == CurrentData.magazineSize || (useLimitedReserve && Reserve == 0)) return;

            IsReloading = true;
            IsAiming = false;
            reloadEnd = Time.time + CurrentData.reloadSeconds;
            ReloadStarted?.Invoke(current);
            Changed?.Invoke();
        }

        private void Fire()
        {
            WeaponSlot slot = slots[current];
            WeaponData data = slot.data;
            Ray ray = aimCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f));
            Vector3 point = Physics.Raycast(ray, out RaycastHit hit, maximumAimDistance,
                aimMask, QueryTriggerInteraction.Ignore) ? hit.point : ray.GetPoint(maximumAimDistance);
            Vector3 direction = point - slot.muzzle.position;

            if (Vector3.Dot(direction, ray.direction) <= 0 || Physics.Linecast(aimCamera.transform.position,
                slot.muzzle.position, aimMask, QueryTriggerInteraction.Ignore)) return;

            Quaternion basis = Quaternion.LookRotation(direction);
            slot.ammo--;
            slot.nextShotTime = Time.time + 60f / data.roundsPerMinute;
            var feedback = new ShotFeedback(impactPalette, data.enemyKickSpeed);
            for (int i = 0; i < data.pellets; i++)
            {
                Vector2 spread = UnityEngine.Random.insideUnitCircle * Mathf.Tan(data.spreadDegrees * Mathf.Deg2Rad);
                Vector3 flight = (basis * new Vector3(spread.x, spread.y, 1)).normalized;
                slot.pool.Spawn(slot.muzzle.position, Quaternion.LookRotation(flight),
                    flight * data.projectileSpeed, data.damage, feedback);
            }

            Fired?.Invoke(current);
            Changed?.Invoke();
        }

        private void OnDisable()
        {
            IsReloading = false;
            IsAiming = false;
        }
    }
}
