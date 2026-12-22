using UnityEngine;

namespace AzulonTask.Feel
{
    public static class Juice
    {
        public static Vector3 Squash(float t, float amount)
        {
            var wave = Mathf.Sin(t * Mathf.PI * 3f) * Mathf.Pow(1f - t, 2f) * amount;
            return new Vector3(1f + wave * 0.6f, 1f - wave, 1f + wave * 0.6f);
        }

        public static float Pop(float t, float amount)
        {
            return 1f + Mathf.Sin(t * Mathf.PI) * (1f - t) * amount * 2f;
        }

        public static float Shake(float t, float strength)
        {
            return Mathf.Sin(t * Mathf.PI * 7f) * (1f - t) * strength;
        }

        public static float Arc(float t, float height)
        {
            return 4f * height * t * (1f - t);
        }

        public static float Damp(float sharpness, float deltaTime)
        {
            return 1f - Mathf.Exp(-sharpness * deltaTime);
        }
    }
}
