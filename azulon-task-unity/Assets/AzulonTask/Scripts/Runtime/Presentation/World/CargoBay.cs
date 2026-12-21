using AzulonTask.Cargo;
using UnityEngine;

namespace AzulonTask.World
{
    /// <summary>
    /// Maps the logical cargo grid onto the van in the world. Sits on the van; <see cref="Origin"/> marks the
    /// bottom-left-back corner of cell (0,0,0). Grid x runs along Origin.right, y along Origin.up, z along Origin.forward.
    /// </summary>
    public sealed class CargoBay : MonoBehaviour
    {
        /// <summary>Edge of one cargo cell in world units. Item prefabs are built for this size.</summary>
        public const float DefaultCellSize = 0.5f;

        [SerializeField] private Transform _origin;
        [SerializeField, Min(0.05f)] private float _cellSize = DefaultCellSize;

        public Transform Origin => _origin ? _origin : transform;
        public float CellSize => _cellSize;

        /// <summary>World position of a cell corner (cell coordinates may be fractional).</summary>
        public Vector3 CellToWorld(Vector3 cell) => Origin.TransformPoint(cell * _cellSize);

        /// <summary>World position and rotation for an item whose footprint starts at <paramref name="origin"/>.</summary>
        public Pose ItemPose(Vector3Int origin, Vector3Int rotatedSize, bool rotated)
        {
            // Item prefabs have their pivot at the bottom-left-back corner of the unrotated footprint.
            // A 90 degree turn around Y moves that corner, so shift by the rotated depth.
            var cornerCell = rotated ? origin + new Vector3Int(0, 0, rotatedSize.z) : origin;
            var rotation = Origin.rotation * Quaternion.Euler(0f, rotated ? 90f : 0f, 0f);
            return new Pose(CellToWorld(cornerCell), rotation);
        }

        public Pose ItemPose(PlacedItem item) => ItemPose(item.Origin, item.Size, item.Rotated);

        public Pose ItemPose(PlacementResult placement) => ItemPose(placement.Origin, placement.Size, placement.Rotated);

        /// <summary>
        /// Finds the column under a world point for an item of the given footprint, centring the item on the point.
        /// Returns false when the point is outside the cargo floor area.
        /// </summary>
        public bool TryGetColumn(Vector3 worldPoint, Vector3Int rotatedSize, Vector3Int cargoSize, out Vector2Int column)
        {
            var local = Origin.InverseTransformPoint(worldPoint) / _cellSize;
            column = new Vector2Int(
                Mathf.RoundToInt(local.x - rotatedSize.x * 0.5f),
                Mathf.RoundToInt(local.z - rotatedSize.z * 0.5f));
            var inside = local.x >= -0.5f && local.z >= -0.5f && local.x <= cargoSize.x + 0.5f && local.z <= cargoSize.z + 0.5f;
            column.x = Mathf.Clamp(column.x, 0, Mathf.Max(0, cargoSize.x - rotatedSize.x));
            column.y = Mathf.Clamp(column.y, 0, Mathf.Max(0, cargoSize.z - rotatedSize.z));
            return inside;
        }
    }
}
