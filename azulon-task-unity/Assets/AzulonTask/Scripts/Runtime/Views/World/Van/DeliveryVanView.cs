using System;
using AzulonTask.Feel;
using UnityEngine;

namespace AzulonTask.World
{
    public sealed class DeliveryVanView : MonoBehaviour
    {
        [SerializeField, Tooltip("Pivot of everything above the wheels; leans and squashes. At rest it has scale 1.")]
        private Transform _body;
        [SerializeField] private Transform[] _wheels = Array.Empty<Transform>();
        [SerializeField, Min(0.05f)] private float _wheelRadius = 0.375f;
        [SerializeField] private VanCargoBoxView _cargoBox;
        [SerializeField] private CargoBayView _cargoBay;
        [SerializeField] private ParticleSystem _exhaust;

        [Header("Body feel")]
        [SerializeField, Tooltip("Degrees of lean per m/s² of acceleration (nose dips when braking).")]
        private float _leanPerAcceleration = 0.9f;
        [SerializeField] private float _maxLean = 5f;
        [SerializeField, Tooltip("Vertical squash per m/s² of braking.")]
        private float _squashPerBraking = 0.012f;
        [SerializeField, Tooltip("Vertical stretch per m/s² of speeding up.")]
        private float _stretchPerAcceleration = 0.006f;
        [SerializeField] private float _maxSquash = 0.08f;
        [SerializeField, Tooltip("Oscillations per second of the body spring.")]
        private float _springFrequency = 1.7f;
        [SerializeField, Range(0.05f, 1f)] private float _springDamping = 0.3f;
        [SerializeField, Tooltip("Engine rumble height while driving, in metres at full speed.")]
        private float _rumble = 0.012f;

        [Header("Exhaust")]
        [SerializeField] private float _idlePuffsPerSecond = 2.5f;
        [SerializeField] private float _puffsPerSpeed = 2.5f;

        private Spring _lean;
        private Spring _squash = new(1f);
        private Vector3 _lastPosition;
        private float _acceleration;
        private float _wheelAngle;
        private float _rumblePhase;

        public VanCargoBoxView CargoBox => _cargoBox;
        public CargoBayView CargoBay => _cargoBay;

        public float Speed { get; private set; }

        public bool IsResting => Mathf.Abs(Speed) < 0.01f && _lean.IsResting(0f) && _squash.IsResting(1f);

        private void OnEnable()
        {
            _lastPosition = transform.position;
        }

        public Tween DriveTo(Vector3 target, float duration, Func<float, float> ease)
        {
            var start = transform.position;
            return Tween.Run(duration, t => transform.position = Vector3.LerpUnclamped(start, target, t), ease, this);
        }

        public void Teleport(Vector3 position)
        {
            transform.position = position;
            _lastPosition = position;
            Speed = 0f;
            SettleNow();
        }

        public void Pop(float strength = 0.6f) => _squash.Kick(-strength);

        public void SettleNow()
        {
            _lean = new Spring(0f);
            _squash = new Spring(1f);
            _acceleration = 0f;
            ApplyBody(0f);
        }

        private void LateUpdate()
        {
            var dt = Time.deltaTime;
            if (dt <= 0f)
                return;

            var moved = transform.position - _lastPosition;
            _lastPosition = transform.position;
            var speed = Vector3.Dot(moved, transform.forward) / dt;
            var rawAcceleration = (speed - Speed) / dt;
            _acceleration = Mathf.Lerp(_acceleration, rawAcceleration, 1f - Mathf.Exp(-dt * 10f));
            Speed = speed;

            var lean = Mathf.Clamp(-_acceleration * _leanPerAcceleration, -_maxLean, _maxLean);
            var squash = _acceleration < 0f ? _acceleration * _squashPerBraking : _acceleration * _stretchPerAcceleration;
            _lean.Step(lean, dt, _springFrequency, _springDamping);
            _squash.Step(1f + Mathf.Clamp(squash, -_maxSquash, _maxSquash), dt, _springFrequency * 1.3f, _springDamping);

            if (_lean.IsResting(0f) && _squash.IsResting(1f) && Mathf.Abs(Speed) < 0.001f)
                SettleNow();

            _rumblePhase += dt * 23f;
            ApplyBody(Mathf.Clamp01(Mathf.Abs(Speed) / 6f));
            SpinWheels(moved.magnitude * Mathf.Sign(speed));
            UpdateExhaust();
        }

        private void ApplyBody(float rumbleAmount)
        {
            if (!_body)
                return;

            var scaleY = _squash.Value;
            var scaleXZ = 1f / Mathf.Sqrt(Mathf.Max(0.5f, scaleY));
            var rumble = Mathf.Sin(_rumblePhase) * Mathf.Sin(_rumblePhase * 0.37f) * _rumble * rumbleAmount;
            _body.localRotation = Quaternion.Euler(_lean.Value, 0f, 0f);
            _body.localScale = new Vector3(scaleXZ, scaleY, scaleXZ);
            _body.localPosition = new Vector3(0f, rumble, 0f);
        }

        private void SpinWheels(float distance)
        {
            _wheelAngle = Mathf.Repeat(_wheelAngle + distance / _wheelRadius * Mathf.Rad2Deg, 360f);
            foreach (var wheel in _wheels)
            {
                if (wheel)
                    wheel.localRotation = Quaternion.Euler(_wheelAngle, 0f, 0f);
            }
        }

        private void UpdateExhaust()
        {
            if (!_exhaust)
                return;
            var emission = _exhaust.emission;
            emission.rateOverTime = _idlePuffsPerSecond + Mathf.Abs(Speed) * _puffsPerSpeed;
        }
    }
}
