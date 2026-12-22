using AzulonTask.Cargo;
using AzulonTask.Feel;
using AzulonTask.Game;
using AzulonTask.World;
using UnityEngine;

namespace AzulonTask.Packing
{
    public sealed class PackingController
    {
        private const float MarchStep = 0.05f;

        private readonly PackingView _view;
        private readonly PackingLook _look;
        private readonly PlacementGhostView _ghost;
        private readonly PlacementLabelView _label;
        private readonly GroundMarkerView _marker;
        private readonly DustPuffView _dust;

        private PackingItemView _hovered;
        private PackingItemView _held;
        private bool _fromVan;
        private bool _rotated;
        private CargoModel _others;

        private Vector3 _target;
        private Ray _ray;
        private Vector3 _pointCell;
        private Vector3 _centre;
        private Vector3 _velocity;
        private Quaternion _yaw;
        private Quaternion _lean = Quaternion.identity;

        private bool _overVan;
        private Vector2Int _column;
        private PlacementResult _preview;

        public PackingController(PackingView view, PlacementGhostView ghost, PlacementLabelView label, GroundMarkerView marker, DustPuffView dust)
        {
            _view = view;
            _look = view.Look;
            _ghost = ghost;
            _label = label;
            _marker = marker;
            _dust = dust;
        }

        public PackingItemView Held => _held;
        public PackingItemView Hovered => _hovered;
        public bool IsHolding => _held != null;

        public Vector3 PointedCell => _pointCell;

        public bool TryGetPreview(out PlacementResult preview)
        {
            preview = _preview;
            return _held != null && _overVan;
        }

        private GameModel Model => _view.Model;
        private PackingStageView Stage => _view.Stage;
        private CargoBayView Bay => _view.Stage.CargoBay;

        public void Point(Ray ray)
        {
            if (_held != null)
                MoveTo(ray);
            else
                Hover(ray);
        }

        public void Hover(Ray ray)
        {
            SetHovered(ItemPicker.Pick(ray, item => item.State is PackingItemState.Pile or PackingItemState.InVan));
        }

        public void ClearHover() => SetHovered(null);

        public bool Press(Ray ray)
        {
            Hover(ray);
            var item = _hovered;
            if (item == null)
                return false;

            if (item.State == PackingItemState.InVan)
            {
                var check = Model.Cargo.CanRemove(item.Placed);
                if (!check.IsAllowed)
                {
                    item.Shake();
                    foreach (var above in Model.Cargo.ItemsOnTop(item.Placed))
                        _view.Find(above)?.Shake(0.04f, 0.35f);
                    Refuse(check.Reason, TopOf(item));
                    return false;
                }
            }

            Grab(item, ray);
            return true;
        }

        public void Grab(PackingItemView item, Ray ray)
        {
            SetHovered(null);
            _held = item;
            _fromVan = item.State == PackingItemState.InVan;
            _others = _fromVan ? CargoWithout(item.Placed) : null;
            _rotated = _fromVan ? item.Placed.Rotated : NearestQuarterTurn(item.transform.rotation);
            _centre = item.FootprintCentre;
            _target = _centre;
            _velocity = Vector3.zero;
            _yaw = item.transform.rotation;
            _lean = Quaternion.identity;

            item.EnterHeld();
            item.Pop();
            Stage.RaiseItemGrabbed(item.Definition);
            Stage.RaiseHoverChanged(item.Definition);
            MoveTo(ray);
        }

        public void MoveTo(Ray ray)
        {
            if (_held == null)
                return;
            _ray = ray;
            if (CarryPlane().Raycast(ray, out var distance))
                _target = ray.GetPoint(distance);
            UpdatePreview();
        }

        public void Rotate()
        {
            if (_held == null)
                return;
            _rotated = !_rotated;
            _held.Pop(0.05f, 0.2f);
            UpdatePreview();
        }

        public void Release()
        {
            var item = _held;
            if (item == null)
                return;

            var overVan = _overVan;
            var preview = _preview;
            var flingVelocity = _velocity;
            EndHold();

            if (overVan)
            {
                if (preview.IsValid && CommitToVan(item))
                {
                    LandInVan(item);
                    return;
                }

                Refuse(preview.IsValid ? "Can't go there" : preview.Reason, TopOf(item));
                if (_fromVan)
                    ReturnToSpot(item);
                else
                    BounceToPile(item);
                return;
            }

            if (_fromVan && !_view.Transfer(item, () => Model.TryUnload(item.Placed, out _)))
            {
                ReturnToSpot(item);
                return;
            }

            DropOutside(item, flingVelocity);
        }

        public void Cancel()
        {
            SetHovered(null);
            var item = _held;
            if (item == null)
                return;
            EndHold();
            if (_fromVan && Bay != null)
                item.EnterVan(Bay.ItemPose(item.Placed));
            else
                item.Launch(Vector3.zero, Vector3.zero);
        }

        public void Tick(float deltaTime)
        {
            _ghost.Tick(deltaTime);
            if (_held == null || deltaTime <= 0f)
                return;

            var bob = Vector3.up * (Mathf.Sin(Time.time * 3.2f) * 0.025f);
            var followTime = _overVan ? _look.FollowTime * 0.5f : _look.FollowTime;
            _centre = Vector3.SmoothDamp(_centre, HoldPoint() + bob, ref _velocity, followTime, Mathf.Infinity, deltaTime);
            _yaw = Quaternion.Slerp(_yaw, TargetRotation(), Juice.Damp(16f, deltaTime));

            var flat = Vector3.ProjectOnPlane(_velocity, Vector3.up);
            var leanWorld = flat.sqrMagnitude > 1e-4f
                ? Quaternion.AngleAxis(Mathf.Min(flat.magnitude * _look.TiltPerSpeed, _look.MaxTilt), Vector3.Cross(Vector3.up, flat).normalized)
                : Quaternion.identity;
            _lean = Quaternion.Slerp(_lean, Quaternion.Inverse(_yaw) * leanWorld * _yaw, Juice.Damp(12f, deltaTime));

            Pose();
        }

        public void SnapToTarget()
        {
            if (_held == null)
                return;
            _centre = HoldPoint();
            _yaw = TargetRotation();
            _velocity = Vector3.zero;
            Pose();
            _ghost.Snap();
        }

        public void SimulateSway(Vector3 velocity)
        {
            if (_held == null)
                return;
            var flat = Vector3.ProjectOnPlane(velocity, Vector3.up);
            var leanWorld = Quaternion.AngleAxis(Mathf.Min(flat.magnitude * _look.TiltPerSpeed, _look.MaxTilt), Vector3.Cross(Vector3.up, flat).normalized);
            _lean = Quaternion.Inverse(_yaw) * leanWorld * _yaw;
            Pose();
        }

        private void Pose()
        {
            _held.PlaceAtFootprint(_centre, _yaw);
            _held.SetLean(_lean);
            UpdateMarker();
            UpdateLabel();
        }

        private Vector3 HoldPoint()
        {
            if (!_overVan)
                return _target;
            var bay = Bay;
            var size = _preview.Size;
            var level = Mathf.Max(0, _preview.Origin.y);
            var centre = new Vector3(_column.x + size.x * 0.5f, level + _look.HangHeight / bay.CellSize, _column.y + size.z * 0.5f);
            return bay.CellToWorld(centre);
        }

        private bool TryPointIntoVan(CargoBayView bay, CargoModel cargo, out Vector3 cell)
        {
            cell = default;
            var size = cargo.Size;
            var origin = bay.Origin.InverseTransformPoint(_ray.origin) / bay.CellSize;
            var direction = bay.Origin.InverseTransformVector(_ray.direction) / bay.CellSize;
            if (direction.y >= -1e-4f)
                return false;

            var heights = ColumnHeights(cargo);
            var start = Mathf.Max(0f, (size.y + 0.01f - origin.y) / direction.y);
            var end = (0f - origin.y) / direction.y;
            var step = MarchStep / direction.magnitude;
            for (var t = start; t <= end + step; t += step)
            {
                var p = origin + direction * Mathf.Min(t, end);
                var x = Mathf.FloorToInt(p.x);
                var z = Mathf.FloorToInt(p.z);
                if (x < 0 || z < 0 || x >= size.x || z >= size.z)
                    continue;
                if (p.y <= heights[x, z])
                {
                    cell = new Vector3(p.x, heights[x, z], p.z);
                    return true;
                }
            }

            var floor = origin + direction * end;
            cell = floor;
            return floor.x >= -0.5f && floor.z >= -0.5f && floor.x <= size.x + 0.5f && floor.z <= size.z + 0.5f;
        }

        private static int[,] ColumnHeights(CargoModel cargo)
        {
            var size = cargo.Size;
            var heights = new int[size.x, size.z];
            for (var x = 0; x < size.x; x++)
            for (var z = 0; z < size.z; z++)
            for (var y = size.y - 1; y >= 0; y--)
            {
                if (cargo.GetAt(new Vector3Int(x, y, z)) != null)
                {
                    heights[x, z] = y + 1;
                    break;
                }
            }

            return heights;
        }

        private void UpdateLabel()
        {
            if (_overVan && !_preview.IsValid)
                _label.Show(_preview.Reason, TopOf(_held, _centre), _look.Refusal);
            else if (_overVan)
                _label.Hide();
        }

        private void UpdatePreview()
        {
            var bay = Bay;
            var size = CargoModel.RotatedSize(_held.Definition.Size, _rotated);
            var cargo = _fromVan ? _others : Model.Cargo;
            _overVan = bay != null && TryPointIntoVan(bay, cargo, out _pointCell);
            if (_overVan)
            {
                var cargoSize = cargo.Size;
                _column = new Vector2Int(
                    Mathf.Clamp(Mathf.RoundToInt(_pointCell.x - size.x * 0.5f), 0, Mathf.Max(0, cargoSize.x - size.x)),
                    Mathf.Clamp(Mathf.RoundToInt(_pointCell.z - size.z * 0.5f), 0, Mathf.Max(0, cargoSize.z - size.z)));
            }

            if (!_overVan)
            {
                _ghost.Hide();
                _held.Glow(false, default);
                _label.Hide();
                return;
            }

            _preview = _fromVan
                ? _others.Evaluate(_held.Definition, _column, _rotated)
                : Model.PreviewLoad(_held.Definition, _column, _rotated);
            _ghost.Show(_held, bay, _preview, Model.Cargo.Size);
            _held.Glow(true, _preview.IsValid ? _look.Valid : _look.Invalid);
        }

        private void UpdateMarker()
        {
            if (_overVan || !Physics.Raycast(_centre + Vector3.up * 0.05f, Vector3.down, out var hit, 50f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                _marker.Hide();
                return;
            }

            var size = CargoModel.RotatedSize(_held.Definition.Size, _rotated);
            var cell = Bay != null ? Bay.CellSize : CargoBayView.DefaultCellSize;
            _marker.Show(hit.point, hit.normal, TargetRotation(), new Vector2(size.x, size.z) * cell, hit.distance);
        }

        private bool CommitToVan(PackingItemView item)
        {
            var column = _column;
            var rotated = _rotated;
            return _fromVan
                ? _view.Transfer(item, () => Model.TryMove(item.Placed, column, rotated, out _))
                : _view.Transfer(item, () => Model.TryLoad(item.PileItem, column, rotated, out _));
        }

        private void LandInVan(PackingItemView item)
        {
            var bay = Bay;
            var pose = bay.ItemPose(item.Placed);
            var size = item.Placed.Size;
            item.FlyTo(pose, _look.FlyTime, 0.12f, () =>
            {
                item.EnterVan(pose);
                item.Squash(_look.SquashAmount);
                var bottom = pose.position + pose.rotation * item.LocalFootprintCentre;
                _dust.Play(bottom, bay.Origin.up, new Vector2(size.x, size.z) * (bay.CellSize * 0.5f));
                CameraNudgeView.On(Stage.Camera)?.Nudge(-bay.Origin.up, _look.NudgeStrength * (1f + item.Definition.CellCount * 0.08f));
            });
        }

        private void ReturnToSpot(PackingItemView item)
        {
            var pose = Bay.ItemPose(item.Placed);
            item.Shake();
            item.FlyTo(pose, 0.22f, 0.1f, () => item.EnterVan(pose));
        }

        private void BounceToPile(PackingItemView item)
        {
            item.EnterFlying();
            item.Shake(0.08f, 0.3f);
            item.After(0.28f, () => _view.Pile.ThrowTo(item));
        }

        private void DropOutside(PackingItemView item, Vector3 velocity)
        {
            if (_view.Pile.IsNear(item.FootprintCentre, 2.2f))
                item.Launch(Vector3.ClampMagnitude(velocity * 0.8f, 5f), Random.insideUnitSphere * 2f);
            else
                _view.Pile.ThrowTo(item);
        }

        private void Refuse(string reason, Vector3 at)
        {
            Stage.RaisePlacementRefused(reason);
            _label.Flash(reason, at, _look.Refusal, Time.time);
        }

        private void EndHold()
        {
            var item = _held;
            _held = null;
            _overVan = false;
            _ghost.Hide();
            _marker.Hide();
            _label.Hide();
            item.Glow(false, default);
            item.SetLean(Quaternion.identity);
            Stage.RaiseItemReleased(item.Definition);
            Stage.RaiseHoverChanged(null);
        }

        private void SetHovered(PackingItemView item)
        {
            if (item == _hovered)
                return;
            if (_hovered != null)
                _hovered.SetHovered(false, default, 0f);
            _hovered = item;
            if (item != null)
            {
                var blocked = item.State == PackingItemState.InVan && !Model.Cargo.CanRemove(item.Placed).IsAllowed;
                item.SetHovered(true, blocked ? _look.Blocked : _look.Hover, blocked ? _look.HoverLift * 0.3f : _look.HoverLift);
            }

            if (_held == null)
                Stage.RaiseHoverChanged(item != null ? item.Definition : null);
        }

        private Plane CarryPlane()
        {
            var bay = Bay;
            if (bay == null)
                return new Plane(Vector3.up, _view.Pile.Centre + Vector3.up * (1f + _look.CarryHeight));
            var up = bay.Origin.up;
            var height = Model.Cargo.Size.y * bay.CellSize + _look.CarryHeight;
            return new Plane(up, bay.Origin.position + up * height);
        }

        private Quaternion BaseRotation() => Bay != null ? Bay.Origin.rotation : Quaternion.identity;

        private Quaternion TargetRotation() => BaseRotation() * Quaternion.Euler(0f, _rotated ? 90f : 0f, 0f);

        private bool NearestQuarterTurn(Quaternion rotation)
        {
            var forward = Quaternion.Inverse(BaseRotation()) * rotation * Vector3.forward;
            var angle = Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
            return Mathf.Abs(Mathf.RoundToInt(angle / 90f)) % 2 == 1;
        }

        private Vector3 TopOf(PackingItemView item) => TopOf(item, item.FootprintCentre);

        private Vector3 TopOf(PackingItemView item, Vector3 footprintCentre)
        {
            var up = Bay != null ? Bay.Origin.up : Vector3.up;
            var cell = Bay != null ? Bay.CellSize : CargoBayView.DefaultCellSize;
            return footprintCentre + up * (item.Definition.Size.y * cell + 0.25f);
        }

        private CargoModel CargoWithout(PlacedItemModel lifted)
        {
            var copy = new CargoModel(Model.Cargo.Size);
            foreach (var placed in Model.Cargo.Items)
            {
                if (placed != lifted)
                    copy.Place(new PlacementResult(placed.Definition, placed.Origin, placed.Rotated, true, null));
            }

            return copy;
        }
    }
}
