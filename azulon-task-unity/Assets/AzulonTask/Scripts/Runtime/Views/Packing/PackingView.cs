using System;
using System.Collections.Generic;
using AzulonTask.App;
using AzulonTask.Cargo;
using AzulonTask.Feel;
using AzulonTask.Items;
using AzulonTask.Game;
using AzulonTask.World;
using UnityEngine;

namespace AzulonTask.Packing
{
    public sealed class PackingView : MonoBehaviour
    {
        [SerializeField] private GameController _context;
        [SerializeField] private PackingStageView _stage;
        [SerializeField] private PackingLook _look;
        [SerializeField, Tooltip("Off = no mouse/touch input (editor tools drive the hand instead).")]
        private bool _readInput = true;

        private readonly Dictionary<PileItemModel, PackingItemView> _pile = new();
        private readonly Dictionary<PlacedItemModel, PackingItemView> _cargo = new();
        private readonly List<PackingItemView> _riding = new();
        private readonly List<PackingItemView> _toDrop = new();
        private readonly PackingInputController _input = new();

        private GameModel _model;
        private PackingItemView _transfer;
        private CargoGridView _grid;
        private PlacementLabelView _label;
        private float _nextLostCheck;

        public GameModel Model => _model;
        public PackingStageView Stage => _stage;
        public PackingLook Look => _look;
        public PackingController Controller { get; private set; }
        public PileAreaView Pile { get; private set; }

        public bool ReadInput
        {
            get => _readInput;
            set => _readInput = value;
        }

        public IEnumerable<PackingItemView> Items
        {
            get
            {
                foreach (var item in _pile.Values)
                    yield return item;
                foreach (var item in _cargo.Values)
                    yield return item;
            }
        }

        private void Start()
        {
            if (_model == null && _context != null && _context.Model != null)
                Bind(_context.Model, _stage, _look);
        }

        public void Bind(GameModel model, PackingStageView stage, PackingLook look)
        {
            if (_model != null)
                Unbind();

            _model = model;
            _stage = stage;
            _look = look;
            BuildHelpers();

            _model.PhaseChanged += OnPhaseChanged;
            _model.PileItemAdded += OnPileItemAdded;
            _model.PileItemRemoved += OnPileItemRemoved;
            _model.PileReset += OnPileReset;
            _model.Cargo.ItemPlaced += OnItemPlaced;
            _model.Cargo.ItemRemoved += OnItemRemoved;
            _model.Cargo.Cleared += OnCargoCleared;

            foreach (var pileItem in _model.Pile)
                OnPileItemAdded(pileItem);
            foreach (var placed in _model.Cargo.Items)
                OnItemPlaced(placed);
        }

        public bool Transfer(PackingItemView item, Func<bool> call)
        {
            _transfer = item;
            try
            {
                return call();
            }
            finally
            {
                _transfer = null;
            }
        }

        public PackingItemView Find(PlacedItemModel placed) => placed != null && _cargo.TryGetValue(placed, out var item) ? item : null;
        public PackingItemView Find(PileItemModel pileItem) => pileItem != null && _pile.TryGetValue(pileItem, out var item) ? item : null;

        public void DropPendingItems()
        {
            if (_toDrop.Count == 0)
                return;
            var settled = new List<PackingItemView>();
            foreach (var item in _pile.Values)
            {
                if (!_toDrop.Contains(item))
                    settled.Add(item);
            }

            foreach (var item in _toDrop)
            {
                if (item != null)
                    item.gameObject.SetActive(true);
            }

            Pile.AvoidExisting(settled, CellSize);
            Pile.Settle(_toDrop, CellSize);
            _toDrop.Clear();
        }

        public void FinishAnimations()
        {
            foreach (var item in new List<PackingItemView>(Items))
                item.FinishTweens();
            Controller?.SnapToTarget();
            SyncGrid(0f);
        }

        private void Update()
        {
            if (_model == null)
                return;

            DropPendingItems();
            var packing = _model.Phase == GamePhase.Packing;
            if (_readInput)
                _input.Tick(Controller, _stage.Camera, packing, Time.time);
            Controller.Tick(Time.deltaTime);
            _label.Tick(Time.time);
            foreach (var item in _pile.Values)
                item.SetPickable(packing && item.State == PackingItemState.Pile && item != Controller.Held);

            if (Time.time >= _nextLostCheck)
            {
                _nextLostCheck = Time.time + 0.5f;
                ReturnLostItems();
            }
        }

        private void LateUpdate()
        {
            if (_model != null)
                SyncGrid(Time.deltaTime);
        }

        private void OnDestroy() => Unbind();

        private void BuildHelpers()
        {
            if (Controller != null)
                return;
            _label = new PlacementLabelView(transform, _look.LabelBackdrop) { Camera = _stage.Camera, Font = _look.LabelFont };
            var ghost = new PlacementGhostView(transform, _look);
            var marker = new GroundMarkerView(transform, _look);
            var dust = DustPuffView.Create(transform, _look.Dust);
            _grid = new CargoGridView(transform, _look);
            Pile = new PileAreaView(_stage);
            Controller = new PackingController(this, ghost, _label, marker, dust);
        }

        private void SyncGrid(float deltaTime)
        {
            var phase = _model.Phase;
            var visible = phase == GamePhase.Packing;
            _grid.Sync(_stage.CargoBay, _model.Cargo, visible, deltaTime);
        }

        private void Unbind()
        {
            if (_model == null)
                return;
            _model.PhaseChanged -= OnPhaseChanged;
            _model.PileItemAdded -= OnPileItemAdded;
            _model.PileItemRemoved -= OnPileItemRemoved;
            _model.PileReset -= OnPileReset;
            _model.Cargo.ItemPlaced -= OnItemPlaced;
            _model.Cargo.ItemRemoved -= OnItemRemoved;
            _model.Cargo.Cleared -= OnCargoCleared;
            _model = null;
        }

        private void OnPhaseChanged(GamePhase phase)
        {
            if (phase != GamePhase.Packing)
                Controller.Cancel();
        }

        private void OnPileItemAdded(PileItemModel pileItem)
        {
            if (_transfer != null)
            {
                _transfer.BindPile(pileItem);
                _pile[pileItem] = _transfer;
                return;
            }

            var item = Spawn(pileItem.Definition);
            item.BindPile(pileItem);
            _pile[pileItem] = item;
            item.gameObject.SetActive(false);
            _toDrop.Add(item);
        }

        private void OnPileItemRemoved(PileItemModel pileItem)
        {
            if (_pile.Remove(pileItem, out var item) && item != _transfer)
                Despawn(item);
        }

        private void OnItemPlaced(PlacedItemModel placed)
        {
            if (_transfer != null)
            {
                _transfer.BindPlaced(placed);
                _cargo[placed] = _transfer;
                return;
            }

            var item = Spawn(placed.Definition);
            item.BindPlaced(placed);
            _cargo[placed] = item;
            if (_stage.CargoBay != null)
                item.EnterVan(_stage.CargoBay.ItemPose(placed));
        }

        private void OnItemRemoved(PlacedItemModel placed)
        {
            if (_cargo.Remove(placed, out var item) && item != _transfer)
                Despawn(item);
        }

        private void OnCargoCleared()
        {
            Controller.Cancel();
            var van = _stage.CargoBay != null ? _stage.CargoBay.transform : transform;
            foreach (var item in _cargo.Values)
            {
                item.EnterRiding(van);
                _riding.Add(item);
            }

            _cargo.Clear();
        }

        private void OnPileReset()
        {
            Controller.Cancel();
            foreach (var item in _pile.Values)
                Despawn(item);
            foreach (var item in _riding)
                Despawn(item);
            _pile.Clear();
            _riding.Clear();
            _toDrop.Clear();
        }

        private void ReturnLostItems()
        {
            foreach (var item in _pile.Values)
            {
                if (item.State == PackingItemState.Pile && Pile.IsLost(item))
                {
                    Pile.SettleOne(item, _pile.Values, CellSize);
                    return;
                }
            }
        }

        private float CellSize => _stage.CargoBay != null ? _stage.CargoBay.CellSize : CargoBayView.DefaultCellSize;

        private PackingItemView Spawn(ItemModel definition) => PackingItemView.Create(definition, CellSize, _look, transform);

        private void Despawn(PackingItemView item)
        {
            if (item == null)
                return;
            if (Controller != null && Controller.Hovered == item)
                Controller.ClearHover();
            PackingItemView.Dispose(item.gameObject);
        }
    }
}
