using ArenaSurvival.Combat;
using TMPro;
using UnityEngine;

namespace ArenaSurvival.Lab6
{
    /// <summary>После появления игрока подписывается на его оружие и показывает резерв выбранного слота.</summary>
    [RequireComponent(typeof(TMP_Text))]
    public sealed class AmmoReserveView : MonoBehaviour
    {
        [SerializeField] private GameSession session;
        private TMP_Text label;
        private Weapon weapon;

        private void Awake()
        {
            label = GetComponent<TMP_Text>();
            if (session != null) return;
            Debug.LogError("AmmoReserveView: назначьте GameSession этой арены из Hierarchy.", this);
            enabled = false;
        }

        private void OnEnable()
        {
            if (session == null) return;
            session.Changed += BindWeapon;
            BindWeapon();
        }

        private void OnDisable()
        {
            if (session != null) session.Changed -= BindWeapon;
            if (weapon != null) weapon.Changed -= Refresh;
            weapon = null;
        }

        private void BindWeapon()
        {
            if (weapon != session.PlayerWeapon)
            {
                if (weapon != null) weapon.Changed -= Refresh;
                weapon = session.PlayerWeapon;
                if (weapon != null) weapon.Changed += Refresh;
            }
            Refresh();
        }

        private void Refresh()
        {
            label.text = weapon != null && weapon.HasLimitedReserve ? $"Запас: {weapon.Reserve}" : "";
        }
    }
}
