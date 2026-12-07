using ArenaSurvival.Combat;
using TMPro;
using UnityEngine;

namespace ArenaSurvival.Lab6
{
    /// <summary>Показывает состояние волны, не меняя ход раунда.</summary>
    [RequireComponent(typeof(TMP_Text))]
    public sealed class WaveStatusView : MonoBehaviour
    {
        [SerializeField] private GameSession session;
        private TMP_Text label;

        private void Awake()
        {
            label = GetComponent<TMP_Text>();
            if (session != null) return;
            Debug.LogError("WaveStatusView: назначьте GameSession этой арены из Hierarchy.", this);
            enabled = false;
        }

        private void OnEnable()
        {
            if (session == null) return;
            session.Changed += Refresh;
            Refresh();
        }

        private void OnDisable()
        {
            if (session != null) session.Changed -= Refresh;
        }

        private void Refresh()
        {
            if (session.State != RoundState.Playing || session.CurrentWave == 0)
            {
                label.text = "";
                return;
            }

            string wave = $"Волна {session.CurrentWave}/{session.TotalWaves}";
            label.text = session.IsBetweenWaves ? $"{wave}: подготовка" : $"{wave} | На арене: {session.RemainingEnemies}";
        }
    }
}
