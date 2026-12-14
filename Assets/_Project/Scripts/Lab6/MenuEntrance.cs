using UnityEngine;

namespace ArenaSurvival.Lab6
{
    [DisallowMultipleComponent, RequireComponent(typeof(RectTransform), typeof(CanvasGroup))]
    public sealed class MenuEntrance : MonoBehaviour
    {
        [SerializeField] private bool missionResult;

        private RectTransform card;
        private CanvasGroup opacity;
        private Vector2 restingPosition;
        private Vector3 restingScale;
        private float startedAt;

        private void Awake()
        {
            card = (RectTransform)transform;
            opacity = GetComponent<CanvasGroup>();
            restingPosition = card.anchoredPosition;
            restingScale = card.localScale;
        }

        private void OnEnable()
        {
            startedAt = Time.unscaledTime;
            Draw(0f);
        }

        private void LateUpdate()
        {
            float duration = missionResult ? 0.64f : 0.19f;
            float progress = Mathf.Clamp01((Time.unscaledTime - startedAt) / duration);
            if (progress < 1f || opacity.alpha < 1f) Draw(progress);
        }

        private void Draw(float progress)
        {
            // В паузе и после завершения раунда игровое время остановлено.
            float eased = 1f - Mathf.Pow(1f - progress, missionResult ? 2.6f : 3.5f);
            float startScale = missionResult ? 0.38f : 0.985f;
            float offset = missionResult ? 92f : 14f;
            card.anchoredPosition = restingPosition + Vector2.up * (offset * (1f - eased));
            card.localScale = restingScale * Mathf.Lerp(startScale, 1f, eased);
            opacity.alpha = Mathf.Lerp(missionResult ? 0.28f : 0.65f, 1f, eased);
        }
    }
}
