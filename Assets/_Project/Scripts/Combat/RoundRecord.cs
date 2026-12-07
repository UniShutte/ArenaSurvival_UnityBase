using UnityEngine;

namespace ArenaSurvival.Combat
{
    /// <summary>Записывает рекорд только при победе.</summary>
    [RequireComponent(typeof(GameSession))]
    public sealed class RoundRecord : MonoBehaviour
    {
        private GameSession session;

        private void Awake() => session = GetComponent<GameSession>();

        private void OnEnable()
        {
            session.Changed += RecordIfWon;
            RecordIfWon();
        }

        private void OnDisable() => session.Changed -= RecordIfWon;

        private void RecordIfWon()
        {
            if (session.State != RoundState.Won) return;
            if (ArenaProgress.TryRecordWin(gameObject.scene.path, session.Score))
                Debug.Log($"RoundRecord: новый рекорд {session.Score}", this);
        }
    }
}
