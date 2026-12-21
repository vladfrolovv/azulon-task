using UnityEngine;

namespace AzulonTask.World
{
    /// <summary>
    /// A damped spring that follows a target value. Low damping gives a bouncy, lively follow.
    /// Frequency is in oscillations per second; damping 1 means no overshoot.
    /// </summary>
    public struct Spring
    {
        public float Value;
        public float Velocity;

        public Spring(float value)
        {
            Value = value;
            Velocity = 0f;
        }

        public void Step(float target, float dt, float frequency, float damping)
        {
            if (dt <= 0f)
                return;

            var omega = 2f * Mathf.PI * frequency;
            // Semi-implicit Euler in small steps stays stable at low frame rates.
            var steps = Mathf.CeilToInt(dt / 0.01f);
            var h = dt / steps;
            for (var i = 0; i < steps; i++)
            {
                var acceleration = omega * omega * (target - Value) - 2f * damping * omega * Velocity;
                Velocity += acceleration * h;
                Value += Velocity * h;
            }
        }

        public void Kick(float velocity) => Velocity += velocity;

        public bool IsResting(float target, float epsilon = 0.0005f) =>
            Mathf.Abs(Value - target) < epsilon && Mathf.Abs(Velocity) < epsilon * 10f;
    }
}
