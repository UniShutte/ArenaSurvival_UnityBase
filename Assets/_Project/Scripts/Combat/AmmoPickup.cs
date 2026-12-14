using UnityEngine;

namespace ArenaSurvival.Combat
{
    /// <summary>При касании передаёт патроны в заданный слот оружия игрока.</summary>
    [RequireComponent(typeof(BoxCollider), typeof(Rigidbody))]
    public sealed class AmmoPickup : MonoBehaviour
    {
        [SerializeField, Range(0, 2)] private int weaponSlot;
        [SerializeField, Min(1)] private int cartridges = 12;

        private int remaining;

        public int Remaining => remaining;

        private void Awake()
        {
            remaining = cartridges;
            Rigidbody body = GetComponent<Rigidbody>();

            if (GetComponent<BoxCollider>().isTrigger 
                && body.isKinematic 
                && !body.useGravity 
                && remaining > 0) 
                return;

            Debug.LogError("AmmoPickup: включите Is Trigger у коллайдера, Is Kinematic у Rigidbody и выключите Use Gravity.", this);
            enabled = false;
        }

        private void OnTriggerEnter(Collider other) => TryCollect(other);
        private void OnTriggerStay(Collider other) => TryCollect(other);

        private void TryCollect(Collider other)
        {
            if (!isActiveAndEnabled || remaining <= 0 || !(other is CharacterController) ||
                !other.TryGetComponent(out Weapon weapon)) return;

            int added = weapon.TryAddReserve(weaponSlot, remaining);
            if (added == 0) return;

            remaining -= added;
            if (remaining == 0) gameObject.SetActive(false);
        }
    }
}
