using System;
using System.Collections.Generic;
using AzulonTask.Items;
using UnityEngine;

namespace AzulonTask.Cargo
{
    public sealed class CargoModel
    {
        private readonly List<PlacedItemModel> _items = new();
        private PlacedItemModel[,,] _cells;

        public CargoModel(Vector3Int size)
        {
            Resize(size);
        }

        public event Action<PlacedItemModel> ItemPlaced;
        public event Action<PlacedItemModel> ItemRemoved;
        public event Action Changed;

        public event Action Cleared;

        public Vector3Int Size { get; private set; }
        public IReadOnlyList<PlacedItemModel> Items => _items;
        public int TotalCells => Size.x * Size.y * Size.z;
        public int UsedCells { get; private set; }
        public float FillRatio => TotalCells == 0 ? 0f : (float)UsedCells / TotalCells;
        public bool IsFull => UsedCells == TotalCells;

        public static Vector3Int RotatedSize(Vector3Int size, bool rotated)
        {
            return rotated ? new Vector3Int(size.z, size.y, size.x) : size;
        }

        public PlacementResult Evaluate(ItemModel item, Vector2Int column, bool rotated)
        {
            if (item == null)
                throw new ArgumentNullException(nameof(item));

            var size = RotatedSize(item.Size, rotated);
            if (column.x < 0 || column.y < 0 || column.x + size.x > Size.x || column.y + size.z > Size.z)
                return new PlacementResult(item, new Vector3Int(column.x, 0, column.y), rotated, false, "Doesn't fit inside the van");

            var landingHeight = LandingHeight(column, size);
            var origin = new Vector3Int(column.x, landingHeight, column.y);

            if (landingHeight + size.y > Size.y)
                return new PlacementResult(item, origin, rotated, false, "Too tall to fit here");

            var query = new PlacementQuery(this, item, origin, size);
            foreach (var rule in item.Rules)
            {
                var check = rule.CheckPlacement(query);
                if (!check.IsAllowed)
                    return new PlacementResult(item, origin, rotated, false, check.Reason);
            }

            return new PlacementResult(item, origin, rotated, true, null);
        }

        public PlacedItemModel Place(PlacementResult placement)
        {
            if (!placement.IsValid)
                throw new InvalidOperationException($"Cannot place {placement.Item.Id}: {placement.Reason}");

            var placed = new PlacedItemModel(placement.Item, placement.Origin, placement.Rotated);
            foreach (var cell in placed.Cells.allPositionsWithin)
                _cells[cell.x, cell.y, cell.z] = placed;

            _items.Add(placed);
            UsedCells += placed.Definition.CellCount;
            ItemPlaced?.Invoke(placed);
            Changed?.Invoke();
            return placed;
        }

        public PlacementCheck CanRemove(PlacedItemModel item)
        {
            if (!_items.Contains(item))
                return PlacementCheck.Refuse("Not in the van");

            return HasItemsOnTop(item)
                ? PlacementCheck.Refuse("Something is on top of it")
                : PlacementCheck.Allowed;
        }

        public bool TryRemove(PlacedItemModel item)
        {
            if (!CanRemove(item).IsAllowed)
                return false;

            foreach (var cell in item.Cells.allPositionsWithin)
                _cells[cell.x, cell.y, cell.z] = null;

            _items.Remove(item);
            UsedCells -= item.Definition.CellCount;
            ItemRemoved?.Invoke(item);
            Changed?.Invoke();
            return true;
        }

        public PlacedItemModel GetAt(Vector3Int cell)
        {
            return IsInside(cell) ? _cells[cell.x, cell.y, cell.z] : null;
        }

        public bool Contains(ItemModel definition) => _items.Exists(item => item.Definition == definition);

        public bool HasItemsOnTop(PlacedItemModel item) => ItemsOnTop(item).Count > 0;

        public List<PlacedItemModel> ItemsOnTop(PlacedItemModel item)
        {
            var result = new List<PlacedItemModel>();
            if (item.Top >= Size.y)
                return result;

            for (var x = item.Origin.x; x < item.Origin.x + item.Size.x; x++)
            for (var z = item.Origin.z; z < item.Origin.z + item.Size.z; z++)
            {
                var above = _cells[x, item.Top, z];
                if (above != null && above != item && !result.Contains(above))
                    result.Add(above);
            }

            return result;
        }

        public void Clear()
        {
            _items.Clear();
            _cells = new PlacedItemModel[Size.x, Size.y, Size.z];
            UsedCells = 0;
            Cleared?.Invoke();
            Changed?.Invoke();
        }

        public void Resize(Vector3Int size)
        {
            if (size.x < 1 || size.y < 1 || size.z < 1)
                throw new ArgumentOutOfRangeException(nameof(size), size, "Cargo size must be at least one cell in each direction");
            if (_items.Count > 0)
                throw new InvalidOperationException("Empty the van before resizing it");

            Size = size;
            _cells = new PlacedItemModel[size.x, size.y, size.z];
            UsedCells = 0;
            Changed?.Invoke();
        }

        private bool IsInside(Vector3Int cell)
        {
            return cell.x >= 0 && cell.y >= 0 && cell.z >= 0 && cell.x < Size.x && cell.y < Size.y && cell.z < Size.z;
        }

        private int LandingHeight(Vector2Int column, Vector3Int size)
        {
            var height = 0;
            for (var x = column.x; x < column.x + size.x; x++)
            for (var z = column.y; z < column.y + size.z; z++)
                height = Mathf.Max(height, ColumnHeight(x, z));
            return height;
        }

        private int ColumnHeight(int x, int z)
        {
            for (var y = Size.y - 1; y >= 0; y--)
            {
                if (_cells[x, y, z] != null)
                    return y + 1;
            }

            return 0;
        }
    }
}
