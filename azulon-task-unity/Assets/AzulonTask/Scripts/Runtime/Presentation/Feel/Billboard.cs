using UnityEngine;

namespace AzulonTask.Feel
{
    /// <summary>Keeps an object facing the camera (for world-space labels).</summary>
    public sealed class Billboard : MonoBehaviour
    {
        [SerializeField] private Camera _camera;

        public Camera Camera
        {
            get => _camera ? _camera : Camera.main;
            set => _camera = value;
        }

        /// <summary>Turns to match the camera's rotation, so text reads level on screen instead of slanting with perspective.</summary>
        public void Face()
        {
            var camera = Camera;
            if (camera != null)
                transform.rotation = camera.transform.rotation;
        }

        private void LateUpdate() => Face();
    }
}
