using System;
using System.Collections;
using ArenaSurvival.Combat;
using ArenaSurvival.Enemies;
using ArenaSurvival.HealthSystem;
using ArenaSurvival.Player;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ArenaSurvival.Lab6
{
    [Serializable]
    public sealed class HudWeaponIllustration
    {
        public WeaponData weapon;
        public string title;
        public Sprite silhouette;
        public Sprite cartridge;
        public Sprite supplyBox;
        public Color ammoColor = Color.white;
    }

    /// <summary>Reads combat state; never changes health, ammunition or the score.</summary>
    [DefaultExecutionOrder(400)]
    public sealed class CombatHud : MonoBehaviour
    {
        [SerializeField] private GameSession session;
        [SerializeField] private TMP_Text weaponName;
        [SerializeField] private TMP_Text ammoText;
        [SerializeField] private TMP_Text scoreText;
        [SerializeField] private Slider playerHealth;
        [SerializeField] private TMP_Text playerHealthText;
        [SerializeField] private GameObject battlefieldUi;
        [SerializeField] private TMP_Text reserveText, enemiesText, waveText;
        [SerializeField] private TMP_Text weaponSlotText, weaponStateText, postureText;
        [SerializeField] private Image weaponIcon, cartridgeIcon, supplyBoxIcon, postureIcon;
        [SerializeField] private Sprite standing, crouching;
        [SerializeField] private HudWeaponIllustration[] weaponArt;
        [SerializeField] private Image crosshair;
        [SerializeField] private GameObject hitMarker;
        [SerializeField] private GameObject resultPanel;
        [SerializeField] private TMP_Text resultText;
        [SerializeField] private TMP_Text resultScore;
        [SerializeField] private TMP_Text resultSummary;
        [SerializeField] private Button restartButton;
        private Weapon weapon;
        private PlayerMovement movement;
        private Health health;
        private Camera viewCamera;
        private int aimMask;
        private bool subscribed;
        private bool menuVisible;
        private bool? lastCrouching;
        private float markerUntil;

        private void Awake()
        {
            if (session == null || weaponName == null || ammoText == null || scoreText == null ||
                playerHealth == null || playerHealthText == null || crosshair == null ||
                hitMarker == null || resultPanel == null || resultText == null || restartButton == null)
            {
                Debug.LogError("CombatHud: assign all UI references and GameSession.", this);
                enabled = false;
                return;
            }
            aimMask = Physics.DefaultRaycastLayers & ~LayerMask.GetMask("Player", "Projectile", "UI");
            hitMarker.SetActive(false);
            resultPanel.SetActive(false);
        }

        private void OnEnable() { StartCoroutine(Bind()); }

        /// <summary>Also runs after re-enabling the HUD; Start alone would not run again.</summary>
        private IEnumerator Bind()
        {
            while (session.State == RoundState.Preparing) yield return null;
            weapon = session.PlayerWeapon;
            health = session.PlayerHealth;
            viewCamera = Camera.main;
            if (weapon == null || health == null || viewCamera == null)
            {
                Debug.LogError("CombatHud: session or Main Camera is not ready.", this);
                enabled = false;
                yield break;
            }
            weapon.Changed += RefreshWeapon;
            health.HealthChanged += RefreshHealth;
            session.Changed += RefreshSession;
            Projectile.HitConfirmed += OnHit;
            subscribed = true;
            movement = health.GetComponent<PlayerMovement>();
            lastCrouching = null;
            RefreshWeapon();
            RefreshHealth(health.CurrentHealth, health.MaximumHealth);
            RefreshSession();
            RefreshPosture();
        }

        private void OnDisable()
        {
            StopAllCoroutines();
            if (subscribed)
            {
                if (weapon != null) weapon.Changed -= RefreshWeapon;
                if (health != null) health.HealthChanged -= RefreshHealth;
                if (session != null) session.Changed -= RefreshSession;
                Projectile.HitConfirmed -= OnHit;
                subscribed = false;
            }
            markerUntil = 0f;
            if (hitMarker != null) hitMarker.SetActive(false);
        }

        private void RefreshWeapon()
        {
            weaponName.text = weapon.CurrentData.displayName;
            ammoText.text = $"{weapon.Ammo:D2} / {weapon.CurrentData.magazineSize:D2}";
            if (reserveText != null)
                reserveText.text = weapon.HasLimitedReserve ? $"{weapon.Reserve:D2} / {weapon.ReserveCapacity:D2}" : "Без лимита";
            if (weaponSlotText != null) weaponSlotText.text = $"СНАРЯЖЕНИЕ / {weapon.CurrentIndex + 1:D2}";
            if (weaponStateText != null)
                weaponStateText.text = weapon.IsReloading ? "Перезарядка" : weapon.Ammo == 0 ? "Магазин пуст" : "";

            if (weaponArt == null) return;
            foreach (var art in weaponArt)
            {
                if (art == null || art.weapon != weapon.CurrentData) continue;
                weaponName.text = art.title;
                SetIcon(weaponIcon, art.silhouette, Color.white);
                SetIcon(cartridgeIcon, art.cartridge, art.ammoColor);
                SetIcon(supplyBoxIcon, art.supplyBox, art.ammoColor);
                return;
            }
            SetIcon(weaponIcon, null, Color.white);
            SetIcon(cartridgeIcon, null, Color.white);
            SetIcon(supplyBoxIcon, null, Color.white);
        }

        private void RefreshPosture()
        {
            if (movement == null || lastCrouching == movement.IsCrouching) return;
            lastCrouching = movement.IsCrouching;
            if (postureText != null) postureText.text = movement.IsCrouching ? "ПРИСЕД" : "СТОЯ";
            SetIcon(postureIcon, movement.IsCrouching ? crouching : standing, Color.white);
        }

        private static void SetIcon(Image image, Sprite sprite, Color color)
        {
            if (image == null) return;
            image.sprite = sprite;
            image.color = color;
            image.enabled = sprite != null;
        }

        private void RefreshHealth(int current, int maximum)
        {
            playerHealth.maxValue = maximum;
            playerHealth.value = current;
            playerHealthText.text = $"{current} / {maximum}";
            if (playerHealth.fillRect != null && playerHealth.fillRect.TryGetComponent(out Graphic fill))
                fill.color = current * 3 <= maximum ? new Color32(229, 136, 111, 255) : new Color32(170, 204, 151, 255);
        }

        private void RefreshSession()
        {
            scoreText.text = enemiesText != null ? $"Счёт: {session.Score}" : $"Счёт: {session.Score}   Враги: {session.RemainingEnemies}";
            if (enemiesText != null) enemiesText.text = $"Враги: {session.RemainingEnemies}";
            if (waveText != null)
                waveText.text = session.TotalWaves == 0 ? "Режим: периметр" :
                    $"Волна {session.CurrentWave}/{session.TotalWaves}" + (session.IsBetweenWaves ? " / подготовка" : "");
            bool finished = session.State == RoundState.Won || session.State == RoundState.Lost;
            UpdateBattlefieldUi();
            if (!finished)
            {
                resultPanel.SetActive(false);
                return;
            }

            bool won = session.State == RoundState.Won;
            resultText.text = won ? "Операция выполнена" : "Операция прервана";
            resultText.color = won ? new Color32(255, 219, 148, 255) : new Color32(241, 173, 141, 255);
            if (resultScore != null) resultScore.text = session.Score.ToString();
            else resultText.text += $"\nОчки: {session.Score}";
            if (resultSummary != null)
                resultSummary.text = won ? "Периметр зачищен. Задание завершено." : "Боец выбыл. Можно повторить операцию.";

            if (resultPanel.activeSelf) return;
            resultPanel.transform.SetAsLastSibling();
            resultPanel.SetActive(true);
            restartButton.Select();
        }

        private void OnHit(Health damaged)
        {
            if (damaged != null && damaged.GetComponent<EnemyAgent>() != null)
                markerUntil = Time.unscaledTime + 0.1f;
        }

        public void SetMenuVisible(bool visible)
        {
            menuVisible = visible;
            markerUntil = 0f;
            UpdateBattlefieldUi();
        }

        private void UpdateBattlefieldUi()
        {
            if (battlefieldUi != null)
                battlefieldUi.SetActive(!menuVisible && session.State == RoundState.Playing);
        }

        private void LateUpdate()
        {
            if (!subscribed) return;
            RefreshPosture();
            bool aiming = !menuVisible && session.State == RoundState.Playing && Time.timeScale > 0f;
            crosshair.gameObject.SetActive(aiming);
            hitMarker.SetActive(!menuVisible && Time.unscaledTime < markerUntil);
            if (!aiming) return;
            Ray ray = viewCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f));
            bool liveEnemy = false;
            if (Physics.Raycast(ray, out RaycastHit hit, 500f, aimMask, QueryTriggerInteraction.Ignore))
            {
                EnemyAgent enemy = hit.collider.GetComponentInParent<EnemyAgent>();
                liveEnemy = enemy != null && enemy.GetComponent<Health>().CurrentHealth > 0;
            }
            crosshair.color = liveEnemy ? Color.red : Color.white;
        }
    }
}
