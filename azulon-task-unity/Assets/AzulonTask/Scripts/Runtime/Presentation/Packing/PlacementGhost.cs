using AzulonTask.Cargo;
using AzulonTask.Feel;
using AzulonTask.World;
using UnityEngine;

namespace AzulonTask.Packing
{
    /// <summary>
    /// The landing preview while an item is held over the van: a see-through copy of the item at its landing pose
    /// (green when allowed, red when not) and its lit footprint.
    /// </summary>
    public sealed class PlacementGhost
    {
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int RimColorId = Shader.PropertyToID("_RimColor");

        private readonly PackingLook _look;
        private readonly Transform _root;
        private readonly Material _material;
        private readonly FootprintMarker _footprint;
        private PackingItem _source;
        private GameObject _copy;
        private Pose _target;
        private Vector3Int _origin;
        private bool _rotated;
        private bool _visible;
        private float _pop;

        public PlacementGhost(Transform parent, PackingLook look)
        {
            _look = look;
            _root = new GameObject("Placement Ghost").transform;
            _root.SetParent(parent, false);
            _material = new Material(look.Ghost) { name = "Ghost (instance)" };
            _footprint = new FootprintMarker(parent, look);
            _root.gameObject.SetActive(false);
        }

        public bool IsVisible => _visible;

        public void Show(PackingItem item, CargoBay bay, PlacementResult result)
        {
            if (item != _source)
                Rebuild(item);

            var pose = bay.ItemPose(result);
            var moved = result.Origin != _origin || result.Rotated != _rotated;
            if (!_visible)
                Place(pose);
            else if (moved)
                _pop = 1f;

            _target = pose;
            _origin = result.Origin;
            _rotated = result.Rotated;
            _visible = true;
            _root.gameObject.SetActive(true);

            var color = result.IsValid ? _look.Valid : _look.Invalid;
            var fill = color;
            fill.a = 0.28f;
            _material.SetColor(ColorId, fill);
            _material.SetColor(RimColorId, color);
            _footprint.Show(bay, result, color);
        }

        public void Hide()
        {
            if (!_visible)
                return;
            _visible = false;
            _root.gameObject.SetActive(false);
            _footprint.Hide();
        }

        /// <summary>Glides the ghost to its target and plays the small "snap" pop when it changed cells.</summary>
        public void Tick(float deltaTime)
        {
            if (!_visible)
                return;
            var blend = Juice.Damp(30f, deltaTime);
            _root.SetPositionAndRotation(
                Vector3.Lerp(_root.position, _target.position, blend),
                Quaternion.Slerp(_root.rotation, _target.rotation, blend));
            _pop = Mathf.MoveTowards(_pop, 0f, deltaTime * 6f);
            _root.localScale = Vector3.one * (1f + Mathf.Sin(_pop * Mathf.PI) * 0.04f);
        }

        /// <summary>Jumps straight to the target (editor snapshots).</summary>
        public void Snap()
        {
            if (_visible)
                Place(_target);
        }

        private void Place(Pose pose)
        {
            _root.SetPositionAndRotation(pose.position, pose.rotation);
            _root.localScale = Vector3.one;
            _pop = 0f;
        }

        private void Rebuild(PackingItem item)
        {
            if (_copy != null)
                PackingItem.Dispose(_copy);
            _source = item;
            // The model sits at the item's pivot with no offset, so the copy goes at the root's origin.
            _copy = MeshCopy.Create(item.Model, _material, _root, "Ghost Model");
            _copy.transform.localScale = item.Model.localScale;
        }
    }
}
