using UnityEngine;

namespace AzulonTask.World
{
    /// <summary>Keeps a fixed world offset from a moving target and looks at a point near it, with an optional slow sway.</summary>
    public sealed class FollowShot : CameraShot
    {
        private readonly Transform _target;
        private readonly Vector3 _offset;
        private readonly Vector3 _lookOffset;
        private readonly float _fieldOfView;
        private readonly float _swayDegrees;
        private readonly float _swayPeriod;

        public FollowShot(Transform target, Vector3 offset, Vector3 lookOffset, float fieldOfView, float swayDegrees = 0f, float swayPeriod = 20f)
        {
            _target = target;
            _offset = offset;
            _lookOffset = lookOffset;
            _fieldOfView = fieldOfView;
            _swayDegrees = swayDegrees;
            _swayPeriod = Mathf.Max(1f, swayPeriod);
        }

        public override CameraPose Evaluate(Camera camera, float time)
        {
            var anchor = _target ? _target.position : Vector3.zero;
            var sway = Quaternion.Euler(0f, Mathf.Sin(time * 2f * Mathf.PI / _swayPeriod) * _swayDegrees, 0f);
            return CameraPose.LookAt(anchor + sway * _offset, anchor + _lookOffset, _fieldOfView);
        }
    }
}
