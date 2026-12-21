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
        private GameObject _glow;
        private MaterialPropertyBlock _glowColor;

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

        public void EnterHeld()
        {
            State = PackingItemState.Held;
            SetPhysical(false);
            SetCollidersEnabled(false);
        }

        public void EnterFlying()
        {
            State = PackingItemState.Flying;
            SetPhysical(false);
            SetCollidersEnabled(false);
        }

        public void EnterVan(Pose pose)
        {
            State = PackingItemState.InVan;
            SetPhysical(false);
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
            SetGlow(false, default);
        }

        /// <summary>Hands the item to physics with a starting velocity (throws, drops).</summary>
        public void Launch(Vector3 velocity, Vector3 spin)
        {
            EnterPile();
            _rigidbody.linearVelocity = velocity;
            _rigidbody.angularVelocity = spin;
        }

        /// <summary>Hover feedback: a glow and a small lift. Pile items hold still while hovered.</summary>
        public void SetHovered(bool hovered, Color color, float lift)
        {
            SetGlow(hovered, color);
            _liftTarget = hovered ? lift : 0f;
            if (State == PackingItemState.Pile)
                _rigidbody.isKinematic = hovered;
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
            _rigidbody.interpolation = RigidbodyInterpolation.Interpolate;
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
            if (on && _glow == null)
            {
                var material = _look ? _look.Rim : null;
                if (material == null)
                    return;
                _glow = MeshCopy.Create(_model, material, _model.parent, "Glow");
                _glow.transform.SetLocalPositionAndRotation(_model.localPosition, _model.localRotation);
                _glow.transform.localScale = _model.localScale;
                _glowColor = new MaterialPropertyBlock();
            }

            if (_glow == null)
                return;
            _glow.SetActive(on);
            if (!on)
                return;
            _glowColor.SetColor(ColorId, color);
            foreach (var renderer in _glow.GetComponentsInChildren<MeshRenderer>())
                renderer.SetPropertyBlock(_glowColor);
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
            _visual.localScale = _squash * _pop;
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
