using AzulonTask.Cargo;
using AzulonTask.Items;
using AzulonTask.Items.Rules;
using NUnit.Framework;
using UnityEngine;

namespace AzulonTask.Tests
{
    public sealed class CargoGridTests
    {
        private static ItemDefinition Box(int x = 1, int y = 1, int z = 1, int value = 10, params ItemRule[] rules)
            => ItemDefinition.Create($"box{x}{y}{z}", new Vector3Int(x, y, z), value, Rarity.Common, rules);

        [Test]
        public void Item_drops_to_the_floor_of_an_empty_van()
        {
            var grid = new CargoGrid(new Vector3Int(3, 3, 3));

            var result = grid.Evaluate(Box(), new Vector2Int(1, 1), rotated: false);

            Assert.IsTrue(result.IsValid);
            Assert.AreEqual(new Vector3Int(1, 0, 1), result.Origin);
        }

        [Test]
        public void Item_lands_on_top_of_the_highest_item_under_its_footprint()
        {
            var grid = new CargoGrid(new Vector3Int(3, 3, 3));
            grid.Place(grid.Evaluate(Box(1, 2, 1), new Vector2Int(0, 0), false));

            var result = grid.Evaluate(Box(2, 1, 1), new Vector2Int(0, 0), false);

            Assert.IsTrue(result.IsValid);
            Assert.AreEqual(2, result.Origin.y);
        }

        [Test]
        public void Item_outside_the_van_is_refused_with_a_reason()
        {
            var grid = new CargoGrid(new Vector3Int(2, 2, 2));

            var result = grid.Evaluate(Box(2), new Vector2Int(1, 0), false);

            Assert.IsFalse(result.IsValid);
            Assert.IsNotEmpty(result.Reason);
        }

        [Test]
        public void Item_that_would_stick_out_of_the_roof_is_refused()
        {
            var grid = new CargoGrid(new Vector3Int(2, 2, 2));
            grid.Place(grid.Evaluate(Box(1, 1, 1), Vector2Int.zero, false));

            Assert.IsFalse(grid.Evaluate(Box(1, 2, 1), Vector2Int.zero, false).IsValid);
        }

        [Test]
        public void Rotation_swaps_width_and_depth()
        {
            var grid = new CargoGrid(new Vector3Int(1, 1, 3));
            var longItem = Box(3, 1, 1);

            Assert.IsFalse(grid.Evaluate(longItem, Vector2Int.zero, rotated: false).IsValid);
            var rotated = grid.Evaluate(longItem, Vector2Int.zero, rotated: true);
            Assert.IsTrue(rotated.IsValid);
            Assert.AreEqual(new Vector3Int(1, 1, 3), rotated.Size);
        }

        [Test]
        public void Fill_ratio_counts_used_cells()
        {
            var grid = new CargoGrid(new Vector3Int(2, 1, 2));
            grid.Place(grid.Evaluate(Box(2, 1, 1), Vector2Int.zero, false));

            Assert.AreEqual(0.5f, grid.FillRatio, 0.0001f);
            Assert.IsFalse(grid.IsFull);
        }

        [Test]
        public void Item_under_another_item_cannot_be_removed()
        {
            var grid = new CargoGrid(new Vector3Int(2, 2, 2));
            var bottom = grid.Place(grid.Evaluate(Box(), Vector2Int.zero, false));
            var top = grid.Place(grid.Evaluate(Box(), Vector2Int.zero, false));

            Assert.IsFalse(grid.TryRemove(bottom));
            Assert.IsTrue(grid.TryRemove(top));
            Assert.IsTrue(grid.TryRemove(bottom));
            Assert.AreEqual(0, grid.UsedCells);
        }

        [Test]
        public void Heavy_item_must_stand_on_the_floor()
        {
            var grid = new CargoGrid(new Vector3Int(2, 2, 2));
            var heavy = Box(1, 1, 1, 10, ScriptableObject.CreateInstance<HeavyRule>());
            grid.Place(grid.Evaluate(Box(), Vector2Int.zero, false));

            Assert.IsFalse(grid.Evaluate(heavy, Vector2Int.zero, false).IsValid);
            Assert.IsTrue(grid.Evaluate(heavy, new Vector2Int(1, 1), false).IsValid);
        }

        [Test]
        public void Clear_empties_the_van_and_raises_cleared()
        {
            var grid = new CargoGrid(new Vector3Int(2, 2, 2));
            grid.Place(grid.Evaluate(Box(), Vector2Int.zero, false));
            var cleared = false;
            grid.Cleared += () => cleared = true;

            grid.Clear();

            Assert.IsTrue(cleared);
            Assert.AreEqual(0, grid.Items.Count);
            Assert.IsNull(grid.GetAt(Vector3Int.zero));
        }
    }
}
