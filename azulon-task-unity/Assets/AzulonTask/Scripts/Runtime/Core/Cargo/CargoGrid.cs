using System;
using System.Collections.Generic;
using AzulonTask.Items;
using UnityEngine;

namespace AzulonTask.Cargo
{
    /// <summary>
    /// The van's cargo space: a 3D grid of cells (x = width, y = height, z = depth).
    /// Items drop like in a real van: the player picks a column and the item falls until it rests on the floor or on other items.
    /// Pure logic with no scene objects, so it can be tested and reused by any view.
    /// </summary>
    public sealed class CargoGrid
    {
        private readonly List<PlacedItem> _items = new();
        private PlacedItem[,,] _cells;

        public CargoGrid(Vector3Int size)
        {
            Resize(size);
        }

        public event Action<PlacedItem> ItemPlaced;
        public event Action<PlacedItem> ItemRemoved;
        public event Action Changed;

        /// <summary>Raised when the whole van is emptied at once (delivery), instead of one ItemRemoved per item.</summary>
        public event Action Cleared;

        public Vector3Int Size { get; private set; }
        public IReadOnlyList<PlacedItem> Items => _items;
        public int TotalCells => Size.x * Size.y * Size.z;
        public int UsedCells { get; private set; }
        public float FillRatio => TotalCells == 0 ? 0f : (float)UsedCells / TotalCells;
        public bool IsFull => UsedCells == TotalCells;

        public static Vector3Int RotatedSize(Vector3Int size, bool rotated)
        {
            return rotated ? new Vector3Int(size.z, size.y, size.x) : size;
        }

        /// <summary>Works out where the item would land if dropped over the given column, and whether it may stay there.</summary>
        public PlacementResult Evaluate(ItemDefinition item, Vector2Int column, bool rotated)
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

        /// <summary>Places the item where <see cref="Evaluate"/> said it would land.</summary>
        public PlacedItem Place(PlacementResult placement)
        {
            if (!placement.IsValid)
                throw new InvalidOperationException($"Cannot place {placement.Item.Id}: {placement.Reason}");

            var placed = new PlacedItem(placement.Item, placement.Origin, placement.Rotated);
            foreach (var cell in placed.Cells.allPositionsWithin)
                _cells[cell.x, cell.y, cell.z] = placed;

            _items.Add(placed);
            UsedCells += placed.Definition.CellCount;
            ItemPlaced?.Invoke(placed);
            Changed?.Invoke();
            return placed;
        }

        /// <summary>An item can leave the van only when nothing rests on top of it.</summary>
        public PlacementCheck CanRemove(PlacedItem item)
        {
            if (!_items.Contains(item))
                return PlacementCheck.Refuse("Not in the van");

            return HasItemsOnTop(item)
                ? PlacementCheck.Refuse("Something is on top of it")
                : PlacementCheck.Allowed;
        }

        public bool TryRemove(PlacedItem item)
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

        public PlacedItem GetAt(Vector3Int cell)
        {
            return IsInside(cell) ? _cells[cell.x, cell.y, cell.z] : null;
        }

        public bool Contains(ItemDefinition definition) => _items.Exists(item => item.Definition == definition);

        public bool HasItemsOnTop(PlacedItem item) => ItemsOnTop(item).Count > 0;

        /// <summary>Items that rest directly on top of the given one.</summary>
        public List<PlacedItem> ItemsOnTop(PlacedItem item)
        {
            var result = new List<PlacedItem>();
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

        /// <summary>Empties the van after a delivery. Raises <see cref="Cleared"/>, not <see cref="ItemRemoved"/>.</summary>
        public void Clear()
        {
            _items.Clear();
            _cells = new PlacedItem[Size.x, Size.y, Size.z];
            UsedCells = 0;
            Cleared?.Invoke();
            Changed?.Invoke();
        }

        /// <summary>Changes the cargo size (van upgrade). Only allowed while the van is empty.</summary>
        public void Resize(Vector3Int size)
        {
            if (size.x < 1 || size.y < 1 || size.z < 1)
                throw new ArgumentOutOfRangeException(nameof(size), size, "Cargo size must be at least one cell in each direction");
            if (_items.Count > 0)
                throw new InvalidOperationException("Empty the van before resizing it");

            Size = size;
            _cells = new PlacedItem[size.x, size.y, size.z];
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
