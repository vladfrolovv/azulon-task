using AzulonTask.Feel;
using UnityEngine;

namespace AzulonTask.World
{
    /// <summary>
    /// Moves the one game camera between shots with a smooth blend. A shot is evaluated every frame, so the camera
    /// keeps following moving targets during and after the blend.
    /// </summary>
    [DefaultExecutionOrder(100)]
    public sealed class CameraRig : MonoBehaviour
    {
        [SerializeField] private Camera _camera;

        private CameraShot _shot;
        private CameraPose _from;
        private float _blendDuration;
        private float _blendElapsed;
        private float _time;

        public Camera Camera => _camera;
        public CameraShot Shot => _shot;
        public bool IsBlending => _blendElapsed < _blendDuration;

        /// <summary>Starts a blend from wherever the camera is now to the new shot.</summary>
        public void Show(CameraShot shot, float blendSeconds)
        {
            _from = new CameraPose(_camera.transform.position, _camera.transform.rotation, _camera.fieldOfView);
            _shot = shot;
            _blendDuration = Mathf.Max(0f, blendSeconds);
            _blendElapsed = 0f;
            if (_blendDuration <= 0f)
                Apply(shot.Evaluate(_camera, _time));
        }

        private void LateUpdate()
        {
            if (_shot == null || !_camera)
                return;

            _time += Time.deltaTime;
            var target = _shot.Evaluate(_camera, _time);
            if (_blendElapsed < _blendDuration)
            {
                _blendElapsed += Time.deltaTime;
                var t = Ease.InOutCubic(Mathf.Clamp01(_blendElapsed / _blendDuration));
                target = new CameraPose(
                    Vector3.Lerp(_from.Position, target.Position, t),
                    Quaternion.Slerp(_from.Rotation, target.Rotation, t),
                    Mathf.Lerp(_from.FieldOfView, target.FieldOfView, t));
            }

            Apply(target);
        }

        private void Apply(CameraPose pose)
        {
            _camera.transform.SetPositionAndRotation(pose.Position, pose.Rotation);
            _camera.fieldOfView = pose.FieldOfView;
        }
    }
}
