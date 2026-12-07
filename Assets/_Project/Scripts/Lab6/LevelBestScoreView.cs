using ArenaSurvival.Combat;
using TMPro;
using UnityEngine;

namespace ArenaSurvival.Lab6
{
    /// <summary>Показывает рекорд уровня, выбранного в меню.</summary>
    [RequireComponent(typeof(TMP_Text))]
    public sealed class LevelBestScoreView : MonoBehaviour
    {
        [SerializeField] private LevelCatalog catalog;
        [SerializeField] private TMP_Dropdown levels;
        private TMP_Text label;

        private void Awake()
        {
            label = GetComponent<TMP_Text>();
            if (catalog != null && levels != null) return;
            Debug.LogError("LevelBestScoreView: назначьте каталог уровней и выпадающий список.", this);
            enabled = false;
        }

        private void OnEnable()
        {
            if (levels == null) return;
            levels.onValueChanged.AddListener(Refresh);
            Refresh(levels.value);
        }

        private void Start() => Refresh(levels.value);

        private void OnDisable()
        {
            if (levels != null) levels.onValueChanged.RemoveListener(Refresh);
        }

        private void Refresh(int index)
        {
            if (catalog == null || catalog.levels == null || index < 0 ||
                index >= catalog.levels.Length || catalog.levels[index] == null)
            {
                label.text = "";
                return;
            }

            int score = ArenaProgress.BestScoreFor(catalog.levels[index].scenePath);
            label.text = score > 0 ? $"Рекорд: {score}" : "Рекорд: -";
        }
    }
}
