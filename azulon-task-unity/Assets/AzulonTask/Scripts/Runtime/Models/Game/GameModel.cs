using System;
using System.Collections.Generic;
using AzulonTask.Cargo;
using AzulonTask.Economy;
using AzulonTask.Items;
using AzulonTask.Progress;
using UnityEngine;

namespace AzulonTask.Game
{
    public sealed class GameModel
    {
        private readonly GameConfig _config;
        private readonly IProgressStorage _storage;
        private readonly ProgressModel _progress;
        private readonly PileGenerator _pileGenerator;
        private readonly List<PileItemModel> _pile = new();
        private int _nextPileId;

        public GameModel(GameConfig config, IProgressStorage storage, int seed)
        {
            _config = config ? config : throw new ArgumentNullException(nameof(config));
            _storage = storage ?? new MemoryProgressStorage();
            _progress = _storage.Load() ?? new ProgressModel();
            _progress.CargoLevel = Mathf.Clamp(_progress.CargoLevel, 0, config.VanUpgrades.MaxLevel);

            Wallet = new WalletModel(_progress.Coins);
            Collection = new CollectionModel(_progress);
            Cargo = new CargoModel(CurrentCargoLevel.Size);
            Payout = new PayoutCalculator(config.Payout, Collection.IsDiscovered);
            _pileGenerator = new PileGenerator(config.Catalogue, config.Pile, seed);

            Wallet.Changed += (_, coins) => _progress.Coins = coins;
        }

        public event Action<GamePhase> PhaseChanged;
        public event Action<PileItemModel> PileItemAdded;
        public event Action<PileItemModel> PileItemRemoved;
        public event Action PileReset;
        public event Action<ReceiptModel> Delivered;
        public event Action<int> CargoUpgraded;

        public GamePhase Phase { get; private set; } = GamePhase.Summary;
        public CargoModel Cargo { get; }
        public WalletModel Wallet { get; }
        public CollectionModel Collection { get; }
        public PayoutCalculator Payout { get; }
        public CatalogueModel Catalogue => _config.Catalogue;
        public IReadOnlyList<PileItemModel> Pile => _pile;
        public ReceiptModel LastReceipt { get; private set; }

        public int HouseNumber => _progress.HousesDelivered + 1;
        public int HousesDelivered => _progress.HousesDelivered;
        public int BestDelivery => _progress.BestDelivery;

        public int CargoLevelIndex => _progress.CargoLevel;
        public CargoLevel CurrentCargoLevel => _config.VanUpgrades.Get(_progress.CargoLevel);
        public bool HasNextUpgrade => _progress.CargoLevel < _config.VanUpgrades.MaxLevel;
        public CargoLevel NextUpgrade => _config.VanUpgrades.Get(_progress.CargoLevel + 1);

        public ReceiptModel PreviewReceipt() => Payout.Calculate(Cargo);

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

        public void BeginPacking()
        {
            RequirePhase(GamePhase.Arriving);
            SetPhase(GamePhase.Packing);
        }

        public PlacementResult PreviewLoad(ItemModel item, Vector2Int column, bool rotated) => Cargo.Evaluate(item, column, rotated);

        public bool TryLoad(PileItemModel item, Vector2Int column, bool rotated, out PlacedItemModel placed)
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

        public bool TryUnload(PlacedItemModel placed, out PileItemModel returned)
        {
            returned = null;
            if (Phase != GamePhase.Packing || !Cargo.TryRemove(placed))
                return false;

            returned = AddToPile(placed.Definition);
            return true;
        }

        public bool TryMove(PlacedItemModel placed, Vector2Int column, bool rotated, out PlacedItemModel moved)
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

        public ReceiptModel Depart()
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

        public void ResetProgress() => _storage.Delete();

        private PileItemModel AddToPile(ItemModel definition)
        {
            var item = new PileItemModel(_nextPileId++, definition);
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
