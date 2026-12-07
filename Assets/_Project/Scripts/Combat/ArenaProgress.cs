using UnityEngine;

namespace ArenaSurvival.Combat
{
    /// <summary>Хранит отдельный рекорд для каждой сцены, но не сохраняет текущий раунд.</summary>
    public static class ArenaProgress
    {
        private const string Prefix = "AS.Progress.v1.Best.";

        public static int BestScoreFor(string scenePath)
        {
            if (string.IsNullOrWhiteSpace(scenePath)) return 0;
            return Mathf.Max(0, PlayerPrefs.GetInt(Prefix + scenePath, 0));
        }

        public static bool TryRecordWin(string scenePath, int score)
        {
            if (string.IsNullOrWhiteSpace(scenePath) || score <= BestScoreFor(scenePath)) return false;
            PlayerPrefs.SetInt(Prefix + scenePath, score);
            PlayerPrefs.Save();
            return true;
        }
    }
}
