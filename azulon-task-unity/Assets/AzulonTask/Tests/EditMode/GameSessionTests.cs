using AzulonTask.Items;
using AzulonTask.Progress;
using AzulonTask.Session;
using NUnit.Framework;
using UnityEngine;

namespace AzulonTask.Tests
{
    public sealed class GameSessionTests
    {
        private static GameConfig Config()
        {
            var catalogue = ItemCatalogue.Create(
                ItemDefinition.Create("chair", new Vector3Int(1, 1, 1), 10),
                ItemDefinition.Create("sofa", new Vector3Int(2, 1, 1), 40),
                ItemDefinition.Create("piano", new Vector3Int(9, 9, 9), 999));
            var upgrades = VanUpgradeTrack.Create(
                new CargoLevel("Small", new Vector3Int(2, 1, 2), 0),
                new CargoLevel("Big", new Vector3Int(3, 2, 3), 10));
            return GameConfig.Create(catalogue, upgrades);
        }

        private static GameSession StartedSession(IProgressStorage storage = null)
        {
            var session = new GameSession(Config(), storage ?? new MemoryProgressStorage(), seed: 7);
            session.StartHouse();
            session.BeginPacking();
            return session;
        }

        [Test]
        public void Pile_holds_more_than_the_van_and_skips_items_that_never_fit()
        {
            var session = StartedSession();
            var pileCells = 0;
            foreach (var item in session.Pile)
            {
                Assert.AreNotEqual("piano", item.Definition.Id);
                pileCells += item.Definition.CellCount;
            }

            Assert.Greater(pileCells, session.Cargo.TotalCells);
        }

        [Test]
        public void Loading_moves_an_item_from_the_pile_to_the_van_and_back()
        {
            var session = StartedSession();
            var item = session.Pile[0];
            var pileSize = session.Pile.Count;

            Assert.IsTrue(session.TryLoad(item, Vector2Int.zero, false, out var placed));
            Assert.AreEqual(pileSize - 1, session.Pile.Count);
            Assert.AreEqual(1, session.Cargo.Items.Count);

            Assert.IsTrue(session.TryUnload(placed, out _));
            Assert.AreEqual(pileSize, session.Pile.Count);
            Assert.AreEqual(0, session.Cargo.Items.Count);
        }

        [Test]
        public void Delivery_pays_records_the_collection_and_saves()
        {
            var storage = new MemoryProgressStorage();
            var session = StartedSession(storage);
            session.TryLoad(session.Pile[0], Vector2Int.zero, false, out _);

            var receipt = session.Depart();

            Assert.Greater(receipt.Total, 0);
            Assert.AreEqual(receipt.Total, session.Wallet.Coins);
            Assert.AreEqual(1, session.Collection.DiscoveredCount);
            Assert.AreEqual(0, session.Cargo.Items.Count);
            Assert.AreEqual(GamePhase.Departing, session.Phase);
            Assert.AreEqual(receipt.Total, storage.Load().Coins);
            Assert.AreEqual(1, storage.Load().HousesDelivered);
        }

        [Test]
        public void Upgrade_is_bought_between_houses_and_grows_the_van()
        {
            var session = StartedSession(new MemoryProgressStorage());
            session.TryLoad(session.Pile[0], Vector2Int.zero, false, out _);
            session.Depart();
            session.CompleteDeparture();

            Assert.IsTrue(session.TryBuyUpgrade());
            Assert.AreEqual(new Vector3Int(3, 2, 3), session.Cargo.Size);
            Assert.IsFalse(session.HasNextUpgrade);
        }

        [Test]
        public void Items_cannot_be_loaded_before_the_van_is_parked()
        {
            var session = new GameSession(Config(), new MemoryProgressStorage(), seed: 1);
            session.StartHouse();

            Assert.IsFalse(session.TryLoad(session.Pile[0], Vector2Int.zero, false, out _));
        }
    }
}
