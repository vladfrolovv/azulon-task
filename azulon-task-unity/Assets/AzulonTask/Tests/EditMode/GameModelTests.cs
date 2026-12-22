using AzulonTask.Items;
using AzulonTask.Progress;
using AzulonTask.Game;
using NUnit.Framework;
using UnityEngine;

namespace AzulonTask.Tests
{
    public sealed class GameModelTests
    {
        private static GameConfig Config()
        {
            var catalogue = CatalogueModel.Create(
                ItemModel.Create("chair", new Vector3Int(1, 1, 1), 10),
                ItemModel.Create("sofa", new Vector3Int(2, 1, 1), 40),
                ItemModel.Create("piano", new Vector3Int(9, 9, 9), 999));
            var upgrades = VanUpgradeModel.Create(
                new CargoLevel("Small", new Vector3Int(2, 1, 2), 0),
                new CargoLevel("Big", new Vector3Int(3, 2, 3), 10));
            return GameConfig.Create(catalogue, upgrades);
        }

        private static GameModel StartedSession(IProgressStorage storage = null)
        {
            var model = new GameModel(Config(), storage ?? new MemoryProgressStorage(), seed: 7);
            model.StartHouse();
            model.BeginPacking();
            return model;
        }

        [Test]
        public void Pile_holds_more_than_the_van_and_skips_items_that_never_fit()
        {
            var model = StartedSession();
            var pileCells = 0;
            foreach (var item in model.Pile)
            {
                Assert.AreNotEqual("piano", item.Definition.Id);
                pileCells += item.Definition.CellCount;
            }

            Assert.Greater(pileCells, model.Cargo.TotalCells);
        }

        [Test]
        public void Loading_moves_an_item_from_the_pile_to_the_van_and_back()
        {
            var model = StartedSession();
            var item = model.Pile[0];
            var pileSize = model.Pile.Count;

            Assert.IsTrue(model.TryLoad(item, Vector2Int.zero, false, out var placed));
            Assert.AreEqual(pileSize - 1, model.Pile.Count);
            Assert.AreEqual(1, model.Cargo.Items.Count);

            Assert.IsTrue(model.TryUnload(placed, out _));
            Assert.AreEqual(pileSize, model.Pile.Count);
            Assert.AreEqual(0, model.Cargo.Items.Count);
        }

        [Test]
        public void Delivery_pays_records_the_collection_and_saves()
        {
            var storage = new MemoryProgressStorage();
            var model = StartedSession(storage);
            model.TryLoad(model.Pile[0], Vector2Int.zero, false, out _);

            var receipt = model.Depart();

            Assert.Greater(receipt.Total, 0);
            Assert.AreEqual(receipt.Total, model.Wallet.Coins);
            Assert.AreEqual(1, model.Collection.DiscoveredCount);
            Assert.AreEqual(0, model.Cargo.Items.Count);
            Assert.AreEqual(GamePhase.Departing, model.Phase);
            Assert.AreEqual(receipt.Total, storage.Load().Coins);
            Assert.AreEqual(1, storage.Load().HousesDelivered);
        }

        [Test]
        public void Upgrade_is_bought_between_houses_and_grows_the_van()
        {
            var model = StartedSession(new MemoryProgressStorage());
            model.TryLoad(model.Pile[0], Vector2Int.zero, false, out _);
            model.Depart();
            model.CompleteDeparture();

            Assert.IsTrue(model.TryBuyUpgrade());
            Assert.AreEqual(new Vector3Int(3, 2, 3), model.Cargo.Size);
            Assert.IsFalse(model.HasNextUpgrade);
        }

        [Test]
        public void Items_cannot_be_loaded_before_the_van_is_parked()
        {
            var model = new GameModel(Config(), new MemoryProgressStorage(), seed: 1);
            model.StartHouse();

            Assert.IsFalse(model.TryLoad(model.Pile[0], Vector2Int.zero, false, out _));
        }
    }
}
