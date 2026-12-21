using UnityEngine;

namespace AzulonTask.World
{
    /// <summary>Extra easing curves the world view needs on top of <see cref="AzulonTask.Feel.Ease"/>.</summary>
    public static class WorldEase
    {
        /// <summary>Lands like a dropped lid: falls in, then two small bounces.</summary>
        public static float OutBounce(float t)
        {
            const float n1 = 7.5625f;
            const float d1 = 2.75f;
            if (t < 1f / d1)
                return n1 * t * t;
            if (t < 2f / d1)
                return n1 * (t -= 1.5f / d1) * t + 0.75f;
            if (t < 2.5f / d1)
                return n1 * (t -= 2.25f / d1) * t + 0.9375f;
            return n1 * (t -= 2.625f / d1) * t + 0.984375f;
        }

        /// <summary>A soft overshoot, gentler than OutBack.</summary>
        public static float OutBackSoft(float t)
        {
            const float c1 = 1.1f;
            const float c3 = c1 + 1f;
            return 1f + c3 * Mathf.Pow(t - 1f, 3f) + c1 * Mathf.Pow(t - 1f, 2f);
        }

        /// <summary>Smooth start and a firm stop, like a driver braking at the end.</summary>
        public static float DriveInOut(float t) => t < 0.5f ? 2f * t * t : 1f - Mathf.Pow(-2f * t + 2f, 2f) / 2f;
    }
}
