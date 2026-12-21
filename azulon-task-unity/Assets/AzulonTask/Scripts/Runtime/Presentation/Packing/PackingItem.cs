using System;
using System.Collections.Generic;
using AzulonTask.Cargo;
using AzulonTask.Feel;
using AzulonTask.Items;
using AzulonTask.Session;
using UnityEngine;

namespace AzulonTask.Packing
{
    /// <summary>
    /// The world visual of one item, from the pile to the van. Built in code around the item's prefab:
    /// <code>
    /// Item (this; pivot = bottom-left-back corner, like the prefab; Rigidbody)
    ///   Visual (bottom centre of the footprint; lift, lean, squash and shake move only this)
    ///     prefab instance (offset back to the corner)
    /// </code>
    /// It knows which game object it stands for (<see cref="PileItem"/> or <see cref="Placed"/>) but never changes game state.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PackingItem : MonoBehaviour
    {
        private readonly List<Tween> _tweens = new();
        private Rigidbody _rigidbody;
        private Collider[] _colliders;
        private Transform _visual;
        private Transform _model;
        private Vector3 _footprintCentre;
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static PhysicsMaterial _furniture;
        private PackingLook _look;
        private static readonly int WidthId = Shader.PropertyToID("_Width");
        private static Material _outlineMaterial;
        private GameObject _glow;
        private GameObject _outline;
        private MaterialPropertyBlock _glowColor;
        private MaterialPropertyBlock _outlineBlock;
        private bool _hovered;
        private bool _glowOn;
        private Color _glowTint;
        private bool _pickable;
        private float _appear = 1f;

        private float _lift;
        private float _liftTarget;
        private Vector3 _shake;
        private Quaternion _lean = Quaternion.identity;
        private Vector3 _squash = Vector3.one;
        private float _pop = 1f;

        public ItemDefinition Definition { get; private set; }
        public PileItem PileItem { get; private set; }
        public PlacedItem Placed { get; private set; }
        public PackingItemState State { get; private set; }
        public Rigidbody Rigidbody => _rigidbody;

        /// <summary>The unscaled model, for ghost copies.</summary>
        public Transform Model => _model;

        /// <summary>Bottom centre of the footprint in the item's own space.</summary>
        public Vector3 LocalFootprintCentre => _footprintCentre;

        /// <summary>Bottom centre of the footprint in the world.</summary>
        public Vector3 FootprintCentre => transform.TransformPoint(_footprintCentre);

        public static PackingItem Create(ItemDefinition definition, float cellSize, PackingLook look, Transform parent)
        {
            var root = new GameObject($"Item {definition.Id}");
            root.transform.SetParent(parent, false);
            var item = root.AddComponent<PackingItem>();
            item._look = look;
            item.Build(definition, cellSize);
            return item;
        }

        public void BindPile(PileItem pileItem)
        {
            PileItem = pileItem;
            Placed = null;
        }

        public void BindPlaced(PlacedItem placed)
        {
            Placed = placed;
            PileItem = null;
        }

        /// <summary>Puts the footprint's bottom centre at <paramref name="centre"/> with the given rotation.</summary>
        public void PlaceAtFootprint(Vector3 centre, Quaternion rotation)
        {
            transform.SetPositionAndRotation(centre - rotation * _footprintCentre, rotation);
        }

        public void EnterPile()
        {
            State = PackingItemState.Pile;
            SetPhysical(true);
        }

        /// <summary>
        /// Puts the item on the pile at rest: upright on the ground, no speed, asleep until something touches it.
        /// New piles use this instead of a drop, so nothing tumbles or pushes its neighbours apart.
        /// </summary>
        public void SettleAt(Vector3 footprintCentre, Quaternion rotation)
        {
            PlaceAtFootprint(footprintCentre, rotation);
            EnterPile();
            _rigidbody.position = transform.position;
            _rigidbody.rotation = transform.rotation;
            _rigidbody.linearVelocity = Vector3.zero;
            _rigidbody.angularVelocity = Vector3.zero;
            _rigidbody.Sleep();
            // Build the outline now, hidden, so the first Packing frame only switches it on.
            if (_outline == null && OutlineMaterial(_look) != null)
            {
                _outline = CreateCopy(OutlineMaterial(_look), "Outline");
                _outline.SetActive(false);
            }
        }

        /// <summary>Grows the model in from small after <paramref name="delay"/> seconds (a new pile popping in).</summary>
        public void Appear(float delay)
        {
            _appear = 0f;
            ApplyVisual();
            After(delay, () => Track(Tween.Run(0.32f, t =>
            {
                _appear = t;
                ApplyVisual();
            }, Ease.OutBack, this)));
        }

        public void EnterHeld()
        {
            State = PackingItemState.Held;
            SetPhysical(false);
            SetPickable(false);
            SetCollidersEnabled(false);
        }

        public void EnterFlying()
        {
            State = PackingItemState.Flying;
            SetPhysical(false);
            SetPickable(false);
            SetCollidersEnabled(false);
        }

        public void EnterVan(Pose pose)
        {
            State = PackingItemState.InVan;
            SetPhysical(false);
            SetPickable(false);
            SetCollidersEnabled(true);
            transform.SetPositionAndRotation(pose.position, pose.rotation);
            ResetVisual();
        }

        /// <summary>Delivered: rides away with the van.</summary>
        public void EnterRiding(Transform van)
        {
            FinishTweens();
            State = PackingItemState.Riding;
            SetPhysical(false);
            SetCollidersEnabled(false);
            transform.SetParent(van, true);
            ResetVisual();
            _pickable = false;
            _hovered = false;
            SetGlow(false, default);
        }

        /// <summary>Hands the item to physics with a starting velocity (throws, drops).</summary>
        public void Launch(Vector3 velocity, Vector3 spin)
        {
            EnterPile();
            _rigidbody.linearVelocity = velocity;
            _rigidbody.angularVelocity = spin;
        }

        /// <summary>
        /// Hover feedback: a bright glow and a lift. The body is never frozen here: a falling item under the pointer
        /// must keep falling (it used to hang in the air while hovered).
        /// </summary>
        public void SetHovered(bool hovered, Color color, float lift)
        {
            _hovered = hovered;
            SetGlow(hovered, color);
            _liftTarget = hovered ? lift : 0f;
            if (hovered)
                Pop(0.05f, 0.2f);
        }

        /// <summary>A faint steady glow that says "you can pick this up". Hover and hold glows draw over it.</summary>
        public void SetPickable(bool pickable)
        {
            if (_pickable == pickable)
                return;
            _pickable = pickable;
            RefreshGlow();
        }

        /// <summary>Tints the item with a glow (green or red while held over the van), or turns it off.</summary>
        public void Glow(bool on, Color color) => SetGlow(on, color);

        /// <summary>Leans the visual (set every frame by the hand while held).</summary>
        public void SetLean(Quaternion lean)
        {
            _lean = lean;
            ApplyVisual();
        }

        public void Shake(float strength = 0.07f, float duration = 0.4f)
        {
            Track(Tween.Run(duration, t =>
            {
                _shake = new Vector3(Juice.Shake(t, strength), 0f, 0f);
                ApplyVisual();
            }, Ease.Linear, this));
        }

        public void Squash(float amount, float duration = 0.45f)
        {
            Track(Tween.Run(duration, t =>
            {
                _squash = Juice.Squash(t, amount);
                ApplyVisual();
            }, Ease.Linear, this));
        }

        public void Pop(float amount = 0.08f, float duration = 0.25f)
        {
            Track(Tween.Run(duration, t =>
            {
                _pop = Juice.Pop(t, amount);
                ApplyVisual();
            }, Ease.Linear, this));
        }

        /// <summary>Flies the item from where it is to <paramref name="target"/> along a low hop, then calls <paramref name="landed"/>.</summary>
        public void FlyTo(Pose target, float duration, float hop, Action landed)
        {
            EnterFlying();
            var startPosition = transform.position;
            var startRotation = transform.rotation;
            var startLean = _lean;
            Track(Tween.Run(duration, t =>
            {
                var position = Vector3.LerpUnclamped(startPosition, target.position, t) + Vector3.up * Juice.Arc(t, hop);
                transform.SetPositionAndRotation(position, Quaternion.Slerp(startRotation, target.rotation, t));
                _lean = Quaternion.Slerp(startLean, Quaternion.identity, t);
                ApplyVisual();
            }, Ease.InCubic, this).OnComplete(() => landed?.Invoke()));
        }

        /// <summary>Calls <paramref name="action"/> after a pause, unless the item is gone. Finishes early with <see cref="FinishTweens"/>.</summary>
        public void After(float seconds, Action action)
        {
            Track(Tween.Run(seconds, _ => { }, Ease.Linear, this).OnComplete(action));
        }

        /// <summary>
        /// Throws the item along a high arc that ignores everything in the way (van walls, other items), then hands it to
        /// physics at the end with the arc's own speed, so it lands and tumbles naturally.
        /// </summary>
        public void ThrowArc(Vector3 target, float duration, float apex, Vector3 spin)
        {
            EnterFlying();
            var start = transform.position;
            var startRotation = transform.rotation;
            var end = target - (FootprintCentre - start);
            var top = Mathf.Max(start.y, end.y) + apex;
            var control = new Vector3((start.x + end.x) * 0.5f, 2f * top - (start.y + end.y) * 0.5f, (start.z + end.z) * 0.5f);
            var turn = Quaternion.Euler(spin * (duration * Mathf.Rad2Deg));
            Track(Tween.Run(duration, t =>
            {
                var a = Vector3.Lerp(start, control, t);
                var b = Vector3.Lerp(control, end, t);
                transform.SetPositionAndRotation(Vector3.Lerp(a, b, t), Quaternion.SlerpUnclamped(startRotation, turn * startRotation, t));
            }, Ease.Linear, this).OnComplete(() => Launch(2f * (end - control) / duration, spin)));
        }

        /// <summary>Jumps every running animation to its end. Used before re-parenting and by editor snapshots.</summary>
        public void FinishTweens()
        {
            // Completing one tween can start another (fly, then squash), so loop until none is left.
            for (var guard = 0; guard < 8 && _tweens.Count > 0; guard++)
            {
                var running = _tweens.ToArray();
                _tweens.Clear();
                foreach (var tween in running)
                    tween.Kill(complete: true);
            }

            _lift = _liftTarget;
            _appear = 1f;
            ApplyVisual();
        }

        private void Update()
        {
            if (Mathf.Approximately(_lift, _liftTarget))
                return;
            _lift = Mathf.Lerp(_lift, _liftTarget, Juice.Damp(18f, Time.deltaTime));
            if (Mathf.Abs(_lift - _liftTarget) < 0.001f)
                _lift = _liftTarget;
            ApplyVisual();
        }

        private void Build(ItemDefinition definition, float cellSize)
        {
            Definition = definition;
            var size = definition.Size;
            _footprintCentre = new Vector3(size.x, 0f, size.z) * (cellSize * 0.5f);

            _visual = new GameObject("Visual").transform;
            _visual.SetParent(transform, false);
            _visual.localPosition = _footprintCentre;

            _model = definition.Prefab ? Instantiate(definition.Prefab, _visual).transform : CreatePlaceholder(size, cellSize);
            _model.name = "Model";
            _model.SetLocalPositionAndRotation(-_footprintCentre, Quaternion.identity);

            // The prefab's own physics (if any) would fight ours.
            foreach (var body in _model.GetComponentsInChildren<Rigidbody>())
                Dispose(body);

            _colliders = GetComponentsInChildren<Collider>();
            if (_colliders.Length == 0)
                _colliders = new Collider[] { AddBoundsCollider() };
            foreach (var collider in _colliders)
                collider.sharedMaterial = FurnitureMaterial;

            _rigidbody = gameObject.AddComponent<Rigidbody>();
            _rigidbody.mass = 1f + definition.CellCount;
            _rigidbody.linearDamping = 0.05f;
            _rigidbody.angularDamping = 0.8f;
            _rigidbody.interpolation = RigidbodyInterpolation.None;
            _rigidbody.maxDepenetrationVelocity = 1.5f;
            _rigidbody.sleepThreshold = 0.02f;
            _rigidbody.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            SetPhysical(false);
        }

        /// <summary>Grippy and dead: furniture slides a little and barely bounces, so the pile stays a pile.</summary>
        private static PhysicsMaterial FurnitureMaterial => _furniture != null ? _furniture : _furniture = new PhysicsMaterial("Furniture")
        {
            dynamicFriction = 0.7f,
            staticFriction = 0.8f,
            bounciness = 0.05f,
            frictionCombine = PhysicsMaterialCombine.Maximum,
            bounceCombine = PhysicsMaterialCombine.Minimum,
        };

        private Transform CreatePlaceholder(Vector3Int size, float cellSize)
        {
            // An item without a prefab still works: a plain box that fills its cells.
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube).transform;
            var extent = (Vector3)size * cellSize;
            var holder = new GameObject("Placeholder").transform;
            holder.SetParent(_visual, false);
            box.SetParent(holder, false);
            box.localScale = extent * 0.92f;
            box.localPosition = extent * 0.5f;
            return holder;
        }

        private Collider AddBoundsCollider()
        {
            var bounds = new Bounds(_footprintCentre, Vector3.zero);
            var hasBounds = false;
            foreach (var renderer in GetComponentsInChildren<Renderer>())
            {
                var local = transform.InverseTransformPoint(renderer.bounds.center);
                var extents = transform.InverseTransformVector(renderer.bounds.extents);
                var part = new Bounds(local, new Vector3(Mathf.Abs(extents.x), Mathf.Abs(extents.y), Mathf.Abs(extents.z)) * 2f);
                if (hasBounds)
                    bounds.Encapsulate(part);
                else
                    bounds = part;
                hasBounds = true;
            }

            var box = gameObject.AddComponent<BoxCollider>();
            box.center = bounds.center;
            box.size = bounds.size;
            return box;
        }

        private void SetPhysical(bool dynamic)
        {
            if (dynamic)
                SetCollidersEnabled(true);
            _rigidbody.isKinematic = !dynamic;
            // Interpolation only while physics moves the item. On a kinematic body it keeps writing the old physics pose
            // back to the transform, so a held item lags the pointer and a riding item stays behind the moving van.
            _rigidbody.interpolation = dynamic ? RigidbodyInterpolation.Interpolate : RigidbodyInterpolation.None;
            if (dynamic)
                _rigidbody.WakeUp();
        }

        private void SetCollidersEnabled(bool enabled)
        {
            foreach (var collider in _colliders)
                collider.enabled = enabled;
        }

        private void SetGlow(bool on, Color color)
        {
            _glowOn = on;
            _glowTint = color;
            RefreshGlow();
        }

        /// <summary>
        /// Two layers: the rim (a soft fill, on hover and while held) and the outline (a crisp edge that marks what can be
        /// picked up: thin while idle, thick on hover). The outline is alpha-blended, so it reads on a bright sidewalk.
        /// </summary>
        private void RefreshGlow()
        {
            if (_glowOn && _look != null && _look.Rim != null)
            {
                _glow ??= CreateCopy(_look.Rim, "Glow");
                _glow.SetActive(true);
                Tint(_glow, _glowColor ??= new MaterialPropertyBlock(), _glowTint, -1f);
            }
            else if (_glow != null)
            {
                _glow.SetActive(false);
            }

            var outlineWidth = _look == null ? 0f : _hovered ? _look.HoverOutlineWidth : _pickable ? _look.PickableOutlineWidth : 0f;
            if (outlineWidth > 0f && OutlineMaterial(_look) != null)
            {
                _outline ??= CreateCopy(OutlineMaterial(_look), "Outline");
                _outline.SetActive(true);
                Tint(_outline, _outlineBlock ??= new MaterialPropertyBlock(), _hovered ? _glowTint : _look.Pickable, outlineWidth);
            }
            else if (_outline != null)
            {
                _outline.SetActive(false);
            }
        }

        private GameObject CreateCopy(Material material, string name)
        {
            var copy = MeshCopy.Create(_model, material, _model.parent, name);
            copy.transform.SetLocalPositionAndRotation(_model.localPosition, _model.localRotation);
            copy.transform.localScale = _model.localScale;
            return copy;
        }

        private static void Tint(GameObject copy, MaterialPropertyBlock block, Color color, float width)
        {
            block.SetColor(ColorId, color);
            if (width >= 0f)
                block.SetFloat(WidthId, width);
            foreach (var renderer in copy.GetComponentsInChildren<MeshRenderer>())
                renderer.SetPropertyBlock(block);
        }

        private static Material OutlineMaterial(PackingLook look)
        {
            if (_outlineMaterial == null && look != null && look.Outline != null)
                _outlineMaterial = new Material(look.Outline) { name = "Outline (runtime)" };
            return _outlineMaterial;
        }

        private void ResetVisual()
        {
            _lean = Quaternion.identity;
            _shake = Vector3.zero;
            _squash = Vector3.one;
            _pop = 1f;
            _lift = _liftTarget = 0f;
            ApplyVisual();
        }

        private void ApplyVisual()
        {
            // Lift along world up, so a tumbled pile item rises instead of sliding sideways.
            var lift = _lift == 0f ? Vector3.zero : transform.InverseTransformDirection(Vector3.up) * _lift;
            _visual.localPosition = _footprintCentre + lift + _shake;
            _visual.localRotation = _lean;
            _visual.localScale = _squash * (_pop * _appear);
        }

        /// <summary>Destroys an object in Play mode and in editor tools alike.</summary>
        public static void Dispose(UnityEngine.Object target)
        {
            if (target == null)
                return;
            if (Application.isPlaying)
                Destroy(target);
            else
                DestroyImmediate(target);
        }

        private void Track(Tween tween)
        {
            _tweens.RemoveAll(running => running.IsDone);
            _tweens.Add(tween);
        }
    }
}
