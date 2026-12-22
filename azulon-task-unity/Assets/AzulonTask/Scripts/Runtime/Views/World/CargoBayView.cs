using AzulonTask.Cargo;
using UnityEngine;

namespace AzulonTask.World
{
    public sealed class CargoBayView : MonoBehaviour
    {
        public const float DefaultCellSize = 0.5f;

        [SerializeField] private Transform _origin;
        [SerializeField, Min(0.05f)] private float _cellSize = DefaultCellSize;

        public Transform Origin => _origin ? _origin : transform;
        public float CellSize => _cellSize;

        public Vector3 CellToWorld(Vector3 cell) => Origin.TransformPoint(cell * _cellSize);

        public Pose ItemPose(Vector3Int origin, Vector3Int rotatedSize, bool rotated)
        {
            var cornerCell = rotated ? origin + new Vector3Int(0, 0, rotatedSize.z) : origin;
            var rotation = Origin.rotation * Quaternion.Euler(0f, rotated ? 90f : 0f, 0f);
            return new Pose(CellToWorld(cornerCell), rotation);
        }

        public Pose ItemPose(PlacedItemModel item) => ItemPose(item.Origin, item.Size, item.Rotated);

        public Pose ItemPose(PlacementResult placement) => ItemPose(placement.Origin, placement.Size, placement.Rotated);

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
