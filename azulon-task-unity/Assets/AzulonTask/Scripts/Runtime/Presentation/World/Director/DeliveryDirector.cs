using System.Collections.Generic;
using AzulonTask.App;
using AzulonTask.Feel;
using AzulonTask.Session;
using UnityEngine;

namespace AzulonTask.World
{
    /// <summary>
    /// Plays the world side of each phase: drives the van to the next house, opens the roof and frames the packing
    /// view (then <see cref="GameSession.BeginPacking"/>), closes the roof and drives off (then
    /// <see cref="GameSession.CompleteDeparture"/>), and shows a calm overview for the summary.
    /// Keeps <see cref="PackingStage"/> pointed at the van and at the current house's pile area.
    /// </summary>
    [DefaultExecutionOrder(-500)]
    public sealed class DeliveryDirector : MonoBehaviour
    {
        [SerializeField] private GameContext _context;
        [SerializeField] private PackingStage _stage;
        [SerializeField] private DeliveryVan _van;
        [SerializeField] private StreetGenerator _street;
        [SerializeField] private CameraRig _cameraRig;

        [Header("Timing (seconds)")]
        [SerializeField, Tooltip("Average speed between houses, m/s.")]
        private float _driveSpeed = 4.5f;
        [SerializeField] private float _settleDelay = 0.3f;
        [SerializeField] private float _lidOpenTime = 0.8f;
        [SerializeField] private float _lidCloseTime = 0.7f;
        [SerializeField] private float _toPackingBlend = 1.3f;
        [SerializeField] private float _toChaseBlend = 1.1f;
        [SerializeField] private float _toOverviewBlend = 1.8f;
        [SerializeField] private float _growTime = 0.9f;

        [Header("Chase shot (driving)")]
        [SerializeField] private Vector3 _chaseOffset = new(-7.5f, 4.8f, 3.2f);
        [SerializeField] private Vector3 _chaseLook = new(3f, 0.6f, -1.2f);
        [SerializeField] private float _chaseFieldOfView = 45f;

        [Header("Packing shot")]
        [SerializeField, Tooltip("Heading of the camera; 90 looks down the street (+X).")]
        private float _packingYaw = 122f;
        [SerializeField] private float _packingPitch = 50f;
        [SerializeField] private float _packingFieldOfView = 38f;
        [SerializeField] private Vector2 _packingMargin = new(0.1f, 0.12f);
        [SerializeField] private Vector2 _packingScreenShift = new(0f, -0.05f);

        [Header("Overview shot (summary)")]
        [SerializeField] private Vector3 _overviewOffset = new(8.5f, 4.6f, 4.2f);
        [SerializeField] private Vector3 _overviewLook = new(-1f, 1.1f, 1.2f);
        [SerializeField] private float _overviewFieldOfView = 40f;
        [SerializeField] private float _overviewSwayDegrees = 5f;
        [SerializeField] private float _overviewSwayPeriod = 24f;

        private readonly List<Tween> _step = new();
        private readonly List<Vector3> _framePoints = new();
        private GameSession _session;
        private int _stopIndex = -1;
        private StreetStop _stop;

        public int StopIndex => _stopIndex;

        private void Awake()
        {
            if (!_context)
                _context = FindAnyObjectByType<GameContext>();
            if (!_stage)
                _stage = FindAnyObjectByType<PackingStage>();
            _session = _context ? _context.Session : null;
            if (_session == null)
            {
                Debug.LogError("DeliveryDirector needs a GameContext with a session.", this);
                enabled = false;
                return;
            }

            _van.CargoBox.SetCells(_session.Cargo.Size, _van.CargoBay.CellSize);
            _van.CargoBox.SetOpenness(0f);
            _street.KeepAround(0);
            _van.Teleport(_street.WaitPosition(-1));
            _stage.SetCargoBay(_van.CargoBay);
            // Until the first house starts, point the pile area at the first stop.
            var first = _street.GetStop(0);
            _stage.SetPileArea(first.PileCenter, first.PileRadius);
            _cameraRig.Show(ChaseShot(), 0f);

            _session.PileReset += OnPileReset;
            _session.PhaseChanged += OnPhaseChanged;
            _session.CargoUpgraded += OnCargoUpgraded;
        }

        private void OnDestroy()
        {
            if (_session == null)
                return;
            _session.PileReset -= OnPileReset;
            _session.PhaseChanged -= OnPhaseChanged;
            _session.CargoUpgraded -= OnCargoUpgraded;
        }

        private void OnPileReset()
        {
            // The pile for the next house is made before the van drives there, so the pile area moves first.
            SetStop(_stopIndex + 1);
        }

        private void SetStop(int index)
        {
            if (index == _stopIndex)
                return;
            _stopIndex = index;
            _stop = _street.GetStop(index);
            _stage.SetPileArea(_stop.PileCenter, _stop.PileRadius);
        }

        private void OnPhaseChanged(GamePhase phase)
        {
            KillStep();
            switch (phase)
            {
                case GamePhase.Arriving:
                    PlayArrival();
                    break;
                case GamePhase.Departing:
                    PlayDeparture();
                    break;
                case GamePhase.Summary:
                    _cameraRig.Show(OverviewShot(), _toOverviewBlend);
                    break;
            }
        }

        private void PlayArrival()
        {
            _street.KeepAround(_stopIndex);
            _cameraRig.Show(ChaseShot(), _toChaseBlend);
            var target = _stop.ParkPosition;
            var duration = DriveTime(Vector3.Distance(_van.transform.position, target));
            Add(_van.DriveTo(target, duration, WorldEase.DriveInOut)
                .OnComplete(() => Wait(_settleDelay, OpenForPacking)));
        }

        private void OpenForPacking()
        {
            Add(_van.CargoBox.Open(_lidOpenTime));
            _cameraRig.Show(PackingShot(), _toPackingBlend);
            Wait(Mathf.Max(_lidOpenTime, _toPackingBlend), () =>
            {
                _van.SettleNow();
                _van.CargoBox.SetCells(_session.Cargo.Size, _van.CargoBay.CellSize);
                if (_session.Phase == GamePhase.Arriving)
                    _session.BeginPacking();
            });
        }

        private void PlayDeparture()
        {
            Add(_van.CargoBox.Close(_lidCloseTime));
            _cameraRig.Show(ChaseShot(), _toChaseBlend);
            Wait(_lidCloseTime * 0.8f, () =>
            {
                var target = _street.WaitPosition(_stopIndex);
                var duration = DriveTime(Vector3.Distance(_van.transform.position, target));
                Add(_van.DriveTo(target, duration, WorldEase.DriveInOut).OnComplete(() =>
                {
                    if (_session.Phase == GamePhase.Departing)
                        _session.CompleteDeparture();
                }));
            });
        }

        private void OnCargoUpgraded(int level)
        {
            // The box owns this tween: a phase change must not cut it short. Packing snaps the size anyway.
            _van.CargoBox.GrowTo((Vector3)_session.Cargo.Size * _van.CargoBay.CellSize, _growTime);
            _van.Pop();
        }

        private float DriveTime(float distance) => Mathf.Max(1.2f, distance / Mathf.Max(0.5f, _driveSpeed));

        private CameraShot ChaseShot() => new FollowShot(_van.transform, _chaseOffset, _chaseLook, _chaseFieldOfView);

        private CameraShot OverviewShot() =>
            new FollowShot(_van.transform, _overviewOffset, _overviewLook, _overviewFieldOfView, _overviewSwayDegrees, _overviewSwayPeriod);

        private CameraShot PackingShot() =>
            new FramingShot(PackingPoints, _packingYaw, _packingPitch, _packingFieldOfView, _packingMargin, _packingScreenShift);

        /// <summary>The open box's corners and a ring around the pile: everything the player drags between.</summary>
        private IReadOnlyList<Vector3> PackingPoints()
        {
            _framePoints.Clear();
            var box = _van.CargoBox;
            var size = box.InnerSize;
            for (var i = 0; i < 8; i++)
                _framePoints.Add(box.Origin.TransformPoint(Vector3.Scale(size, new Vector3(i & 1, (i >> 1) & 1, (i >> 2) & 1))));

            if (_stop.PileCenter)
            {
                var center = _stop.PileCenter.position;
                for (var i = 0; i < 8; i++)
                {
                    var angle = i * Mathf.PI / 4f;
                    var ring = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * _stop.PileRadius;
                    _framePoints.Add(center + ring);
                    _framePoints.Add(center + ring * 0.6f + Vector3.up * 0.8f);
                }
            }

            return _framePoints;
        }

        private void Wait(float seconds, System.Action then) => Add(Tween.Run(seconds, _ => { }, Ease.Linear, this).OnComplete(then));

        private Tween Add(Tween tween)
        {
            _step.Add(tween);
            return tween;
        }

        private void KillStep()
        {
            foreach (var tween in _step)
                tween.Kill();
            _step.Clear();
        }
    }
}
