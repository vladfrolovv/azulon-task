using AzulonTask.Feel;
using UnityEngine;

namespace AzulonTask.UI
{
    /// <summary>Small reusable UI effects: pop, appear, fade, slide. Each one replaces a running effect on the same target.</summary>
    public static class Juice
    {
        /// <summary>A quick scale bump that settles back to 1.</summary>
        public static UiAnim Pop(UiAnimator animator, Transform target, float amount = 0.18f, float duration = 0.35f)
        {
            return animator.Play(duration, t =>
            {
                var bump = Mathf.Sin(t * Mathf.PI) * amount * (1f - t * 0.5f);
                target.localScale = Vector3.one * (1f + bump);
            }, Ease.OutCubic, key: (target, "scale"));
        }

        /// <summary>Grows from nothing with a little overshoot.</summary>
        public static UiAnim Appear(UiAnimator animator, Transform target, float duration = 0.4f, float delay = 0f)
        {
            target.localScale = Vector3.zero;
            return animator.Play(duration, t => target.localScale = Vector3.one * t, Ease.OutBack, delay, (target, "scale"));
        }

        public static UiAnim Fade(UiAnimator animator, CanvasGroup group, float to, float duration = 0.25f, float delay = 0f)
        {
            var from = group.alpha;
            return animator.Play(duration, t => group.alpha = Mathf.Lerp(from, to, t), Ease.OutCubic, delay, (group, "alpha"));
        }

        /// <summary>Slides a panel in from an offset to its resting anchored position.</summary>
        public static UiAnim SlideIn(UiAnimator animator, RectTransform target, Vector2 rest, Vector2 offset, float duration = 0.35f, float delay = 0f)
        {
            target.anchoredPosition = rest + offset;
            return animator.Play(duration, t => target.anchoredPosition = rest + offset * (1f - t), Ease.OutBack, delay, (target, "move"));
        }

        /// <summary>A short side-to-side shake, for refusals.</summary>
        public static UiAnim Shake(UiAnimator animator, RectTransform target, Vector2 rest, float strength = 14f, float duration = 0.35f)
        {
            return animator.Play(duration, t =>
            {
                var offset = Mathf.Sin(t * Mathf.PI * 6f) * strength * (1f - t);
                target.anchoredPosition = rest + new Vector2(offset, 0f);
            }, Ease.Linear, key: (target, "move"));
        }
    }
}
