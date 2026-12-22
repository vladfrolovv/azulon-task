using System;
using AzulonTask.Items;
using UnityEngine;

namespace AzulonTask.World
{
    public sealed class PackingStageView : MonoBehaviour
    {
        [SerializeField] private Camera _camera;
        [SerializeField] private CargoBayView _cargoBay;
        [SerializeField, Tooltip("Centre of the ground area where the pile is spawned, at the current house.")]
        private Transform _pileCenter;
        [SerializeField, Min(0.5f)] private float _pileRadius = 2f;

        public event Action<ItemModel> HoverChanged;
        public event Action<ItemModel> ItemGrabbed;
        public event Action<ItemModel> ItemReleased;
        public event Action<string> PlacementRefused;

        public Camera Camera => _camera ? _camera : Camera.main;
        public CargoBayView CargoBay => _cargoBay;
        public Transform PileCenter => _pileCenter;
        public float PileRadius => _pileRadius;

        public void SetCargoBay(CargoBayView cargoBay) => _cargoBay = cargoBay;

        public void SetPileArea(Transform center, float radius)
        {
            _pileCenter = center;
            _pileRadius = radius;
        }

        public void RaiseHoverChanged(ItemModel item) => HoverChanged?.Invoke(item);
        public void RaiseItemGrabbed(ItemModel item) => ItemGrabbed?.Invoke(item);
        public void RaiseItemReleased(ItemModel item) => ItemReleased?.Invoke(item);
        public void RaisePlacementRefused(string reason) => PlacementRefused?.Invoke(reason);
    }
}
