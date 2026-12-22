using UnityEngine;

namespace AzulonTask.Feel
{
    public sealed class BillboardView : MonoBehaviour
    {
        [SerializeField] private Camera _camera;

        public Camera Camera
        {
            get => _camera ? _camera : Camera.main;
            set => _camera = value;
        }

        public void Face()
        {
            var camera = Camera;
            if (camera != null)
                transform.rotation = camera.transform.rotation;
        }

        private void LateUpdate() => Face();
    }
}
