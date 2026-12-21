using System;
using AzulonTask.Items;
using UnityEngine;

namespace AzulonTask.World
{
    /// <summary>
    /// The meeting point of the three views. The world view keeps the fields current (which van, which pile spot,
    /// which camera); the packing view reads them and raises the interaction events; the UI listens to those events.
    /// One per scene.
    /// </summary>
    public sealed class PackingStage : MonoBehaviour
    {
        [SerializeField] private Camera _camera;
        [SerializeField] private CargoBay _cargoBay;
        [SerializeField, Tooltip("Centre of the ground area where the pile is spawned, at the current house.")]
        private Transform _pileCenter;
        [SerializeField, Min(0.5f)] private float _pileRadius = 2f;

        /// <summary>The item under the pointer or in hand; null when there is none.</summary>
        public event Action<ItemDefinition> HoverChanged;
        public event Action<ItemDefinition> ItemGrabbed;
        public event Action<ItemDefinition> ItemReleased;
        /// <summary>The player tried to drop an item where it may not go; the text says why.</summary>
        public event Action<string> PlacementRefused;

        public Camera Camera => _camera ? _camera : Camera.main;
        public CargoBay CargoBay => _cargoBay;
        public Transform PileCenter => _pileCenter;
        public float PileRadius => _pileRadius;

        public void SetCargoBay(CargoBay cargoBay) => _cargoBay = cargoBay;

        public void SetPileArea(Transform center, float radius)
        {
            _pileCenter = center;
            _pileRadius = radius;
        }

        public void RaiseHoverChanged(ItemDefinition item) => HoverChanged?.Invoke(item);
        public void RaiseItemGrabbed(ItemDefinition item) => ItemGrabbed?.Invoke(item);
        public void RaiseItemReleased(ItemDefinition item) => ItemReleased?.Invoke(item);
        public void RaisePlacementRefused(string reason) => PlacementRefused?.Invoke(reason);
    }
}
