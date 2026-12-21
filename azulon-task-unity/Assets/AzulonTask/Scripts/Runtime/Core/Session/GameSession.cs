using System;
using System.Collections.Generic;
using AzulonTask.Cargo;
using AzulonTask.Economy;
using AzulonTask.Items;
using AzulonTask.Progress;
using UnityEngine;

namespace AzulonTask.Session
{
    /// <summary>
    /// The game's rules in one place: houses, the pile, the van, payment, the collection and upgrades.
    /// Views call its methods and listen to its events; it never touches scene objects.
    /// </summary>
    public sealed class GameSession
    {
        private readonly GameConfig _config;
        private readonly IProgressStorage _storage;
        private readonly ProgressData _progress;
        private readonly PileGenerator _pileGenerator;
        private readonly List<PileItem> _pile = new();
        private int _nextPileId;

        public GameSession(GameConfig config, IProgressStorage storage, int seed)
        {
            _config = config ? config : throw new ArgumentNullException(nameof(config));
            _storage = storage ?? new MemoryProgressStorage();
            _progress = _storage.Load() ?? new ProgressData();
            _progress.CargoLevel = Mathf.Clamp(_progress.CargoLevel, 0, config.VanUpgrades.MaxLevel);

            Wallet = new Wallet(_progress.Coins);
            Collection = new CollectionLog(_progress);
            Cargo = new CargoGrid(CurrentCargoLevel.Size);
            Payout = new PayoutCalculator(config.Payout, Collection.IsDiscovered);
            _pileGenerator = new PileGenerator(config.Catalogue, config.Pile, seed);

            Wallet.Changed += (_, coins) => _progress.Coins = coins;
        }

        public event Action<GamePhase> PhaseChanged;
        public event Action<PileItem> PileItemAdded;
        public event Action<PileItem> PileItemRemoved;
        public event Action PileReset;
        public event Action<DeliveryReceipt> Delivered;
        public event Action<int> CargoUpgraded;

        public GamePhase Phase { get; private set; } = GamePhase.Summary;
        public CargoGrid Cargo { get; }
        public Wallet Wallet { get; }
        public CollectionLog Collection { get; }
        public PayoutCalculator Payout { get; }
        public ItemCatalogue Catalogue => _config.Catalogue;
        public IReadOnlyList<PileItem> Pile => _pile;
        public DeliveryReceipt LastReceipt { get; private set; }

        /// <summary>1-based number of the house the van is at (or heading to).</summary>
        public int HouseNumber => _progress.HousesDelivered + 1;
        public int HousesDelivered => _progress.HousesDelivered;
        public int BestDelivery => _progress.BestDelivery;

        public int CargoLevelIndex => _progress.CargoLevel;
        public CargoLevel CurrentCargoLevel => _config.VanUpgrades.Get(_progress.CargoLevel);
        public bool HasNextUpgrade => _progress.CargoLevel < _config.VanUpgrades.MaxLevel;
        public CargoLevel NextUpgrade => _config.VanUpgrades.Get(_progress.CargoLevel + 1);

        /// <summary>What the van would pay if it left now. Recalculate after every change for live feedback.</summary>
        public DeliveryReceipt PreviewReceipt() => Payout.Calculate(Cargo);

        /// <summary>Starts the next house: a fresh pile, an empty van, the van on its way.</summary>
        public void StartHouse()
        {
            if (Cargo.Items.Count > 0)
                Cargo.Clear();

            _pile.Clear();
            PileReset?.Invoke();
            foreach (var definition in _pileGenerator.Generate(Cargo.Size, _progress.HousesDelivered))
                AddToPile(definition);

            SetPhase(GamePhase.Arriving);
        }

        /// <summary>Called by the world view when the van has parked and the roof is open.</summary>
        public void BeginPacking()
        {
            RequirePhase(GamePhase.Arriving);
            SetPhase(GamePhase.Packing);
        }

        public PlacementResult PreviewLoad(ItemDefinition item, Vector2Int column, bool rotated) => Cargo.Evaluate(item, column, rotated);

        /// <summary>Moves an item from the pile into the van, if it may land there.</summary>
        public bool TryLoad(PileItem item, Vector2Int column, bool rotated, out PlacedItem placed)
        {
            placed = null;
            if (Phase != GamePhase.Packing || !_pile.Contains(item))
                return false;

            var placement = Cargo.Evaluate(item.Definition, column, rotated);
            if (!placement.IsValid)
                return false;

            _pile.Remove(item);
            PileItemRemoved?.Invoke(item);
            placed = Cargo.Place(placement);
            return true;
        }

        /// <summary>Takes an item out of the van and puts it back on the pile.</summary>
        public bool TryUnload(PlacedItem placed, out PileItem returned)
        {
            returned = null;
            if (Phase != GamePhase.Packing || !Cargo.TryRemove(placed))
                return false;

            returned = AddToPile(placed.Definition);
            return true;
        }

        /// <summary>Moves an item inside the van. If the new spot is not allowed, the item stays where it was.</summary>
        public bool TryMove(PlacedItem placed, Vector2Int column, bool rotated, out PlacedItem moved)
        {
            moved = null;
            if (Phase != GamePhase.Packing || !Cargo.TryRemove(placed))
                return false;

            var placement = Cargo.Evaluate(placed.Definition, column, rotated);
            if (placement.IsValid)
            {
                moved = Cargo.Place(placement);
                return true;
            }

            var original = Cargo.Evaluate(placed.Definition, new Vector2Int(placed.Origin.x, placed.Origin.z), placed.Rotated);
            moved = Cargo.Place(original);
            return false;
        }

        /// <summary>Pays for the load, records new catalogue entries, saves, and sends the van off.</summary>
        public DeliveryReceipt Depart()
        {
            RequirePhase(GamePhase.Packing);

            var receipt = Payout.Calculate(Cargo);
            foreach (var line in receipt.Lines)
                Collection.RecordDelivery(line.Definition);

            Wallet.Add(receipt.Total);
            _progress.HousesDelivered++;
            _progress.BestDelivery = Mathf.Max(_progress.BestDelivery, receipt.Total);
            LastReceipt = receipt;
            Save();

            Cargo.Clear();
            Delivered?.Invoke(receipt);
            SetPhase(GamePhase.Departing);
            return receipt;
        }

        /// <summary>Called by the world view when the van has left. Opens the summary and the upgrade shop.</summary>
        public void CompleteDeparture()
        {
            RequirePhase(GamePhase.Departing);
            SetPhase(GamePhase.Summary);
        }

        public bool CanBuyUpgrade => Phase == GamePhase.Summary && HasNextUpgrade && Wallet.CanAfford(NextUpgrade.Price);

        public bool TryBuyUpgrade()
        {
            if (!CanBuyUpgrade || !Wallet.TrySpend(NextUpgrade.Price))
                return false;

            _progress.CargoLevel++;
            Cargo.Resize(CurrentCargoLevel.Size);
            Save();
            CargoUpgraded?.Invoke(_progress.CargoLevel);
            return true;
        }

        /// <summary>Wipes saved progress. The session must be recreated afterwards.</summary>
        public void ResetProgress() => _storage.Delete();

        private PileItem AddToPile(ItemDefinition definition)
        {
            var item = new PileItem(_nextPileId++, definition);
            _pile.Add(item);
            PileItemAdded?.Invoke(item);
            return item;
        }

        private void Save() => _storage.Save(_progress);

        private void SetPhase(GamePhase phase)
        {
            Phase = phase;
            PhaseChanged?.Invoke(phase);
        }

        private void RequirePhase(GamePhase expected)
        {
            if (Phase != expected)
                throw new InvalidOperationException($"Expected phase {expected}, but the game is in {Phase}");
        }
    }
}
