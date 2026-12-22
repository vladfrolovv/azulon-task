using AzulonTask.Cargo;
using AzulonTask.Feel;
using AzulonTask.Session;
using AzulonTask.World;
using UnityEngine;

namespace AzulonTask.Packing
{
    /// <summary>
    /// Grab, drag, turn and drop: the packing interaction, free of any input device so tools and tests can drive it.
    /// Every change to the game goes through <see cref="GameSession"/> (TryLoad, TryMove, TryUnload).
    /// </summary>
    public sealed class PackingHand
    {
        /// <summary>Ray march step through the cargo box, in cells.</summary>
        private const float MarchStep = 0.05f;

        private readonly PackingView _view;
        private readonly PackingLook _look;
        private readonly PlacementGhost _ghost;
        private readonly PlacementLabel _label;
        private readonly GroundMarker _marker;
        private readonly DustPuff _dust;

        private PackingItem _hovered;
        private PackingItem _held;
        private bool _fromVan;
        private bool _rotated;
        private CargoGrid _others;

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

        public PackingHand(PackingView view, PlacementGhost ghost, PlacementLabel label, GroundMarker marker, DustPuff dust)
        {
            _view = view;
            _look = view.Look;
            _ghost = ghost;
            _label = label;
            _marker = marker;
            _dust = dust;
        }

        public PackingItem Held => _held;
        public PackingItem Hovered => _hovered;
        public bool IsHolding => _held != null;

        /// <summary>The point (in cells) the pointer looks at inside the van, while an item is held over it.</summary>
        public Vector3 PointedCell => _pointCell;

        /// <summary>The landing preview of the held item, when it is over the van.</summary>
        public bool TryGetPreview(out PlacementResult preview)
        {
            preview = _preview;
            return _held != null && _overVan;
        }

        private GameSession Session => _view.Session;
        private PackingStage Stage => _view.Stage;
        private CargoBay Bay => _view.Stage.CargoBay;

        /// <summary>Moves the pointer: hovers when the hand is empty, drags when it holds something.</summary>
        public void Point(Ray ray)
        {
            if (_held != null)
                MoveTo(ray);
            else
                Hover(ray);
        }

        /// <summary>Highlights the item under the pointer.</summary>
        public void Hover(Ray ray)
        {
            // Test the drawn model, not the cell-sized collider, so hover follows the item really under the pointer.
            SetHovered(ItemPicker.Pick(ray, item => item.State is PackingItemState.Pile or PackingItemState.InVan));
        }

        public void ClearHover() => SetHovered(null);

        /// <summary>Tries to pick up the item under the pointer. An item with something on top shakes and says why.</summary>
        public bool Press(Ray ray)
        {
            Hover(ray);
            var item = _hovered;
            if (item == null)
                return false;

            if (item.State == PackingItemState.InVan)
            {
                var check = Session.Cargo.CanRemove(item.Placed);
                if (!check.IsAllowed)
                {
                    item.Shake();
                    foreach (var above in Session.Cargo.ItemsOnTop(item.Placed))
                        _view.Find(above)?.Shake(0.04f, 0.35f);
                    Refuse(check.Reason, TopOf(item));
                    return false;
                }
            }

            Grab(item, ray);
            return true;
        }

        public void Grab(PackingItem item, Ray ray)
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

        /// <summary>Drags the held item to where the pointer meets the carry plane and updates the landing preview.</summary>
        public void MoveTo(Ray ray)
        {
            if (_held == null)
                return;
            _ray = ray;
            if (CarryPlane().Raycast(ray, out var distance))
                _target = ray.GetPoint(distance);
            UpdatePreview();
        }

        /// <summary>Turns the held item 90 degrees.</summary>
        public void Rotate()
        {
            if (_held == null)
                return;
            _rotated = !_rotated;
            _held.Pop(0.05f, 0.2f);
            UpdatePreview();
        }

        /// <summary>Drops the held item: into the van, back to its spot, or onto the ground.</summary>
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

            if (_fromVan && !_view.Transfer(item, () => Session.TryUnload(item.Placed, out _)))
            {
                ReturnToSpot(item);
                return;
            }

            DropOutside(item, flingVelocity);
        }

        /// <summary>Puts a held item down at once (phase change, new house): back to its van spot or onto the ground.</summary>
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

        /// <summary>Call every frame: smooth follow, lean, ghost glide, ground shadow.</summary>
        public void Tick(float deltaTime)
        {
            _ghost.Tick(deltaTime);
            if (_held == null || deltaTime <= 0f)
                return;

            var bob = Vector3.up * (Mathf.Sin(Time.time * 3.2f) * 0.025f);
            // Over the van the item hangs over its landing cells, so it follows twice as tightly there.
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

        /// <summary>Puts the held item and the ghost straight on their targets (editor snapshots).</summary>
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

        /// <summary>Leans the held item as if it were moving with <paramref name="velocity"/> (editor snapshots).</summary>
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

        /// <summary>
        /// Where the held item's footprint centre goes. Over the van it snaps onto its landing cells and floats just
        /// above its landing level (not above the box top), so it sits right where the pointer is and where it will land;
        /// elsewhere it follows the pointer on the carry plane.
        /// </summary>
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

        /// <summary>
        /// The cell surface the pointer really looks at inside the van: the ray is walked down through the box and
        /// stops at the first floor or stack top it meets (in cell units). Picking the column from a plane above the box,
        /// as before, put the cells up to two cells away from the cursor under a tilted camera.
        /// </summary>
        private bool TryPointIntoVan(CargoBay bay, CargoGrid cargo, out Vector3 cell)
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

            // Missed every column: accept a point just past the floor's edge, like the old half-cell margin.
            var floor = origin + direction * end;
            cell = floor;
            return floor.x >= -0.5f && floor.z >= -0.5f && floor.x <= size.x + 0.5f && floor.z <= size.z + 0.5f;
        }

        /// <summary>Top of each column (cells above the floor that are taken, counting from the highest one).</summary>
        private static int[,] ColumnHeights(CargoGrid cargo)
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
            var size = CargoGrid.RotatedSize(_held.Definition.Size, _rotated);
            var cargo = _fromVan ? _others : Session.Cargo;
            _overVan = bay != null && TryPointIntoVan(bay, cargo, out _pointCell);
            if (_overVan)
            {
                // Centre the footprint on the cell under the pointer.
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
                : Session.PreviewLoad(_held.Definition, _column, _rotated);
            _ghost.Show(_held, bay, _preview, Session.Cargo.Size);
            _held.Glow(true, _preview.IsValid ? _look.Valid : _look.Invalid);
        }

        private void UpdateMarker()
        {
            if (_overVan || !Physics.Raycast(_centre + Vector3.up * 0.05f, Vector3.down, out var hit, 50f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                _marker.Hide();
                return;
            }

            var size = CargoGrid.RotatedSize(_held.Definition.Size, _rotated);
            var cell = Bay != null ? Bay.CellSize : CargoBay.DefaultCellSize;
            _marker.Show(hit.point, hit.normal, TargetRotation(), new Vector2(size.x, size.z) * cell, hit.distance);
        }

        private bool CommitToVan(PackingItem item)
        {
            var column = _column;
            var rotated = _rotated;
            return _fromVan
                ? _view.Transfer(item, () => Session.TryMove(item.Placed, column, rotated, out _))
                : _view.Transfer(item, () => Session.TryLoad(item.PileItem, column, rotated, out _));
        }

        private void LandInVan(PackingItem item)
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
                CameraNudge.On(Stage.Camera)?.Nudge(-bay.Origin.up, _look.NudgeStrength * (1f + item.Definition.CellCount * 0.08f));
            });
        }

        private void ReturnToSpot(PackingItem item)
        {
            var pose = Bay.ItemPose(item.Placed);
            item.Shake();
            item.FlyTo(pose, 0.22f, 0.1f, () => item.EnterVan(pose));
        }

        private void BounceToPile(PackingItem item)
        {
            item.EnterFlying();
            item.Shake(0.08f, 0.3f);
            item.After(0.28f, () => _view.Pile.ThrowTo(item));
        }

        private void DropOutside(PackingItem item, Vector3 velocity)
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

        private void SetHovered(PackingItem item)
        {
            if (item == _hovered)
                return;
            if (_hovered != null)
                _hovered.SetHovered(false, default, 0f);
            _hovered = item;
            if (item != null)
            {
                var blocked = item.State == PackingItemState.InVan && !Session.Cargo.CanRemove(item.Placed).IsAllowed;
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
            var height = Session.Cargo.Size.y * bay.CellSize + _look.CarryHeight;
            return new Plane(up, bay.Origin.position + up * height);
        }

        private Quaternion BaseRotation() => Bay != null ? Bay.Origin.rotation : Quaternion.identity;

        private Quaternion TargetRotation() => BaseRotation() * Quaternion.Euler(0f, _rotated ? 90f : 0f, 0f);

        /// <summary>Picks the turn (0 or 90 degrees) closest to how the item lies now, so grabbing doesn't spin it.</summary>
        private bool NearestQuarterTurn(Quaternion rotation)
        {
            var forward = Quaternion.Inverse(BaseRotation()) * rotation * Vector3.forward;
            var angle = Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
            return Mathf.Abs(Mathf.RoundToInt(angle / 90f)) % 2 == 1;
        }

        private Vector3 TopOf(PackingItem item) => TopOf(item, item.FootprintCentre);

        private Vector3 TopOf(PackingItem item, Vector3 footprintCentre)
        {
            var up = Bay != null ? Bay.Origin.up : Vector3.up;
            var cell = Bay != null ? Bay.CellSize : CargoBay.DefaultCellSize;
            return footprintCentre + up * (item.Definition.Size.y * cell + 0.25f);
        }

        /// <summary>
        /// A copy of the cargo without one item, for previewing moves inside the van.
        /// <see cref="GameSession.TryMove"/> lifts the item before it re-checks, so the preview must ignore it too.
        /// </summary>
        private CargoGrid CargoWithout(PlacedItem lifted)
        {
            var copy = new CargoGrid(Session.Cargo.Size);
            foreach (var placed in Session.Cargo.Items)
            {
                if (placed != lifted)
                    copy.Place(new PlacementResult(placed.Definition, placed.Origin, placed.Rotated, true, null));
            }

            return copy;
        }
    }
}
