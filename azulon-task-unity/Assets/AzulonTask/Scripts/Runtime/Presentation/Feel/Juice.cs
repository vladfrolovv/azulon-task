using UnityEngine;

namespace AzulonTask.Feel
{
    /// <summary>
    /// Shapes for short "juice" animations. Each takes the tween's progress (0..1) and returns an offset,
    /// so callers can combine several effects on one transform without them fighting.
    /// </summary>
    public static class Juice
    {
        /// <summary>Landing squash: flattens first, then wobbles back to 1. Returns a scale.</summary>
        public static Vector3 Squash(float t, float amount)
        {
            var wave = Mathf.Sin(t * Mathf.PI * 3f) * Mathf.Pow(1f - t, 2f) * amount;
            return new Vector3(1f + wave * 0.6f, 1f - wave, 1f + wave * 0.6f);
        }

        /// <summary>A quick swell and settle, for picking something up. Returns a scale factor.</summary>
        public static float Pop(float t, float amount)
        {
            return 1f + Mathf.Sin(t * Mathf.PI) * (1f - t) * amount * 2f;
        }

        /// <summary>"No" shake: fast side-to-side that dies out. Returns a sideways offset.</summary>
        public static float Shake(float t, float strength)
        {
            return Mathf.Sin(t * Mathf.PI * 7f) * (1f - t) * strength;
        }

        /// <summary>Height of a hop along a straight flight (0 at both ends, <paramref name="height"/> in the middle).</summary>
        public static float Arc(float t, float height)
        {
            return 4f * height * t * (1f - t);
        }

        /// <summary>Frame-rate independent smoothing factor for <c>Lerp(a, b, factor)</c>.</summary>
        public static float Damp(float sharpness, float deltaTime)
        {
            return 1f - Mathf.Exp(-sharpness * deltaTime);
        }
    }
}
