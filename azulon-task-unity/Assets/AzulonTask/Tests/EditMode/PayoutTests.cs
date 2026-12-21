using AzulonTask.Cargo;
using AzulonTask.Economy;
using AzulonTask.Items;
using AzulonTask.Items.Rules;
using NUnit.Framework;
using UnityEngine;

namespace AzulonTask.Tests
{
    public sealed class PayoutTests
    {
        private static readonly PayoutSettings Settings = PayoutSettings.Create(tightThreshold: 0.75f, tightBonus: 0.1f, perfectBonus: 0.5f, firstDeliveryBonus: 1f);

        [Test]
        public void Delivery_pays_the_sum_of_item_values()
        {
            var grid = new CargoGrid(new Vector3Int(4, 1, 1));
            grid.Place(grid.Evaluate(ItemDefinition.Create("a", Vector3Int.one, 10), new Vector2Int(0, 0), false));
            grid.Place(grid.Evaluate(ItemDefinition.Create("b", Vector3Int.one, 25), new Vector2Int(1, 0), false));

            var receipt = new PayoutCalculator(Settings).Calculate(grid);

            Assert.AreEqual(35, receipt.Total);
            Assert.AreEqual(LoadGrade.Normal, receipt.Grade);
        }

        [Test]
        public void Perfect_load_adds_its_bonus()
        {
            var grid = new CargoGrid(new Vector3Int(1, 1, 1));
            grid.Place(grid.Evaluate(ItemDefinition.Create("a", Vector3Int.one, 100), Vector2Int.zero, false));

            var receipt = new PayoutCalculator(Settings).Calculate(grid);

            Assert.AreEqual(LoadGrade.Perfect, receipt.Grade);
            Assert.AreEqual(150, receipt.Total);
        }

        [Test]
        public void Crushed_fragile_item_pays_nothing()
        {
            var grid = new CargoGrid(new Vector3Int(1, 2, 1));
            var vase = ItemDefinition.Create("vase", Vector3Int.one, 100, Rarity.Rare, ScriptableObject.CreateInstance<FragileRule>());
            var placedVase = grid.Place(grid.Evaluate(vase, Vector2Int.zero, false));
            var calculator = new PayoutCalculator(PayoutSettings.Create(perfectBonus: 0f, tightBonus: 0f));

            Assert.Greater(calculator.CalculateLine(grid, placedVase).Total, 100);

            grid.Place(grid.Evaluate(ItemDefinition.Create("box", Vector3Int.one, 5), Vector2Int.zero, false));

            Assert.AreEqual(0, calculator.CalculateLine(grid, placedVase).Total);
        }

        [Test]
        public void Set_bonus_applies_only_when_the_whole_set_is_loaded()
        {
            var sofa = ItemDefinition.Create("sofa", Vector3Int.one, 100);
            var table = ItemDefinition.Create("table", Vector3Int.one, 50);
            var set = SetBonusRule.Create("Living room", 0.5f, sofa, table);
            var tv = ItemDefinition.Create("tv", Vector3Int.one, 100, Rarity.Common, set);
            set.SetMembers(new[] { sofa, table, tv });
            var grid = new CargoGrid(new Vector3Int(4, 1, 1));
            var calculator = new PayoutCalculator(PayoutSettings.Create(perfectBonus: 0f, tightBonus: 0f));
            var placedTv = grid.Place(grid.Evaluate(tv, new Vector2Int(0, 0), false));
            grid.Place(grid.Evaluate(sofa, new Vector2Int(1, 0), false));

            Assert.AreEqual(100, calculator.CalculateLine(grid, placedTv).Total);

            grid.Place(grid.Evaluate(table, new Vector2Int(2, 0), false));

            Assert.AreEqual(150, calculator.CalculateLine(grid, placedTv).Total);
        }

        [Test]
        public void Only_the_first_copy_of_a_new_item_earns_the_discovery_bonus()
        {
            var chair = ItemDefinition.Create("chair", Vector3Int.one, 10);
            var grid = new CargoGrid(new Vector3Int(2, 1, 1));
            grid.Place(grid.Evaluate(chair, new Vector2Int(0, 0), false));
            grid.Place(grid.Evaluate(chair, new Vector2Int(1, 0), false));
            var calculator = new PayoutCalculator(PayoutSettings.Create(perfectBonus: 0f, firstDeliveryBonus: 1f), isDiscovered: _ => false);

            var receipt = calculator.Calculate(grid);

            Assert.IsTrue(receipt.Lines[0].IsFirstDelivery);
            Assert.IsFalse(receipt.Lines[1].IsFirstDelivery);
            Assert.AreEqual(30, receipt.ItemsTotal);
        }
    }
}
