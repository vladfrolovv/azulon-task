using AzulonTask.Feel;
using UnityEngine;
using UnityEngine.UI;

namespace AzulonTask.UI
{
    /// <summary>A horizontal bar whose fill is a stretched child, so rounded sprites keep their corners.</summary>
    public sealed class FillBar : MonoBehaviour
    {
        [SerializeField] private RectTransform _fill;
        [SerializeField] private Image _fillImage;
        [SerializeField, Range(0f, 0.2f), Tooltip("Smallest visible fill when the value is above zero.")]
        private float _minVisible = 0.04f;

        private float _ratio;

        public float Ratio => _ratio;

        public void SetInstant(float ratio)
        {
            _ratio = Mathf.Clamp01(ratio);
            Apply(_ratio);
        }

        public void AnimateTo(UiAnimator animator, float ratio, float duration = 0.45f)
        {
            var from = _ratio;
            _ratio = Mathf.Clamp01(ratio);
            animator.Play(duration, t => Apply(Mathf.Lerp(from, _ratio, t)), Ease.OutBack, key: (this, "fill"));
        }

        public void SetColor(Color color)
        {
            if (_fillImage != null)
                _fillImage.color = color;
        }

        /// <summary>Puts a marker child at a ratio along the bar.</summary>
        public static void PlaceMarker(RectTransform marker, float ratio)
        {
            marker.anchorMin = new Vector2(ratio, marker.anchorMin.y);
            marker.anchorMax = new Vector2(ratio, marker.anchorMax.y);
            marker.anchoredPosition = new Vector2(0f, marker.anchoredPosition.y);
        }

        private void Apply(float ratio)
        {
            if (_fill == null)
                return;
            var shown = ratio <= 0f ? 0f : Mathf.Max(ratio, _minVisible);
            _fill.anchorMin = Vector2.zero;
            _fill.anchorMax = new Vector2(Mathf.Clamp(shown, 0f, 1.03f), 1f);
            _fill.gameObject.SetActive(shown > 0f);
        }
    }
}
