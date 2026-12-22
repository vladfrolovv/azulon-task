using System;
using System.Collections.Generic;
using AzulonTask.Cargo;
using AzulonTask.Feel;
using AzulonTask.Items;
using AzulonTask.Game;
using UnityEngine;

namespace AzulonTask.Packing
{
    [DisallowMultipleComponent]
    public sealed class PackingItemView : MonoBehaviour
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

        public ItemModel Definition { get; private set; }
        public PileItemModel PileItem { get; private set; }
        public PlacedItemModel Placed { get; private set; }
        public PackingItemState State { get; private set; }
        public Rigidbody Rigidbody => _rigidbody;

        public Transform Model => _model;

        public Vector3 LocalFootprintCentre => _footprintCentre;

        public Vector3 FootprintCentre => transform.TransformPoint(_footprintCentre);

        public static PackingItemView Create(ItemModel definition, float cellSize, PackingLook look, Transform parent)
        {
            var root = new GameObject($"Item {definition.Id}");
            root.transform.SetParent(parent, false);
            var item = root.AddComponent<PackingItemView>();
            item._look = look;
            item.Build(definition, cellSize);
            return item;
        }

        public void BindPile(PileItemModel pileItem)
        {
            PileItem = pileItem;
            Placed = null;
        }

        public void BindPlaced(PlacedItemModel placed)
        {
            Placed = placed;
            PileItem = null;
        }

        public void PlaceAtFootprint(Vector3 centre, Quaternion rotation)
        {
            transform.SetPositionAndRotation(centre - rotation * _footprintCentre, rotation);
        }

        public void EnterPile()
        {
            State = PackingItemState.Pile;
            SetPhysical(true);
        }

        public void SettleAt(Vector3 footprintCentre, Quaternion rotation)
        {
            PlaceAtFootprint(footprintCentre, rotation);
            EnterPile();
            _rigidbody.position = transform.position;
            _rigidbody.rotation = transform.rotation;
            _rigidbody.linearVelocity = Vector3.zero;
            _rigidbody.angularVelocity = Vector3.zero;
            _rigidbody.Sleep();
            if (_outline == null && OutlineMaterial(_look) != null)
            {
                _outline = CreateCopy(OutlineMaterial(_look), "Outline");
                _outline.SetActive(false);
            }
        }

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

        public void Launch(Vector3 velocity, Vector3 spin)
        {
            EnterPile();
            _rigidbody.linearVelocity = velocity;
            _rigidbody.angularVelocity = spin;
        }

        public void SetHovered(bool hovered, Color color, float lift)
        {
            _hovered = hovered;
            SetGlow(hovered, color);
            _liftTarget = hovered ? lift : 0f;
            if (hovered)
                Pop(0.05f, 0.2f);
        }

        public void SetPickable(bool pickable)
        {
            if (_pickable == pickable)
                return;
            _pickable = pickable;
            RefreshGlow();
        }

        public void Glow(bool on, Color color) => SetGlow(on, color);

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

        public void After(float seconds, Action action)
        {
            Track(Tween.Run(seconds, _ => { }, Ease.Linear, this).OnComplete(action));
        }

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

        public void FinishTweens()
        {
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

        private void Build(ItemModel definition, float cellSize)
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
            var lift = _lift == 0f ? Vector3.zero : transform.InverseTransformDirection(Vector3.up) * _lift;
            _visual.localPosition = _footprintCentre + lift + _shake;
            _visual.localRotation = _lean;
            _visual.localScale = _squash * (_pop * _appear);
        }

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
