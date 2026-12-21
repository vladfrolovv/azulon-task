using UnityEngine;

namespace AzulonTask.Feel
{
    /// <summary>
    /// Adds a small, quickly fading jolt to a camera (a landing thump). It removes its own offset every frame,
    /// so it can sit on a camera that another script moves.
    /// </summary>
    [DefaultExecutionOrder(10000)]
    public sealed class CameraNudge : MonoBehaviour
    {
        [SerializeField, Min(1f)] private float _stiffness = 180f;
        [SerializeField, Range(0f, 1f)] private float _damping = 0.18f;

        private Vector3 _offset;
        private Vector3 _velocity;
        private Vector3 _applied;

        /// <summary>Kicks the camera along <paramref name="direction"/> (world space) by <paramref name="strength"/> units per second.</summary>
        public void Nudge(Vector3 direction, float strength)
        {
            _velocity += direction.normalized * strength;
        }

        public static CameraNudge On(Camera camera)
        {
            if (camera == null)
                return null;
            return camera.TryGetComponent<CameraNudge>(out var nudge) ? nudge : camera.gameObject.AddComponent<CameraNudge>();
        }

        private void Update()
        {
            // Take back last frame's offset before anyone else moves the camera.
            transform.position -= _applied;
            _applied = Vector3.zero;
        }

        private void LateUpdate()
        {
            var dt = Mathf.Min(Time.deltaTime, 1f / 30f);
            // A damped spring pulls the offset back to zero.
            _velocity += -_offset * (_stiffness * dt);
            _velocity *= Mathf.Pow(_damping, dt * 10f);
            _offset += _velocity * dt;
            if (_offset.sqrMagnitude < 1e-8f && _velocity.sqrMagnitude < 1e-6f)
            {
                _offset = Vector3.zero;
                _velocity = Vector3.zero;
                return;
            }

            _applied = _offset;
            transform.position += _applied;
        }

        private void OnDisable()
        {
            transform.position -= _applied;
            _applied = Vector3.zero;
        }
    }
}
