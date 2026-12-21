using System;
using System.Collections.Generic;
using AzulonTask.App;
using AzulonTask.Cargo;
using AzulonTask.Feel;
using AzulonTask.Items;
using AzulonTask.Session;
using AzulonTask.World;
using UnityEngine;

namespace AzulonTask.Packing
{
    /// <summary>
    /// The packing view: keeps one 3D visual per item in step with the game (pile, hand, van, delivery) and runs the
    /// grab-and-drop interaction. Put one in the game scene and wire the context, the stage and the look; it builds
    /// its helpers (ghost, grid, dust, labels) in code.
    /// </summary>
    public sealed class PackingView : MonoBehaviour
    {
        [SerializeField] private GameContext _context;
        [SerializeField] private PackingStage _stage;
        [SerializeField] private PackingLook _look;
        [SerializeField, Tooltip("Off = no mouse/touch input (editor tools drive the hand instead).")]
        private bool _readInput = true;

        private readonly Dictionary<PileItem, PackingItem> _pile = new();
        private readonly Dictionary<PlacedItem, PackingItem> _cargo = new();
        private readonly List<PackingItem> _riding = new();
        private readonly List<PackingItem> _toDrop = new();
        private readonly PackingPointerInput _input = new();

        private GameSession _session;
        private PackingItem _transfer;
        private CargoGridVisual _grid;
        private PlacementLabel _label;
        private float _nextLostCheck;

        public GameSession Session => _session;
        public PackingStage Stage => _stage;
        public PackingLook Look => _look;
        public PackingHand Hand { get; private set; }
        public PileArea Pile { get; private set; }

        /// <summary>Every item visual on the pile and in the van.</summary>
        public IEnumerable<PackingItem> Items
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
            if (_session == null && _context != null && _context.Session != null)
                Bind(_context.Session, _stage, _look);
        }

        /// <summary>Connects the view to a session. Called from Start in play; editor tools call it directly.</summary>
        public void Bind(GameSession session, PackingStage stage, PackingLook look)
        {
            if (_session != null)
                Unbind();

            _session = session;
            _stage = stage;
            _look = look;
            BuildHelpers();

            _session.PhaseChanged += OnPhaseChanged;
            _session.PileItemAdded += OnPileItemAdded;
            _session.PileItemRemoved += OnPileItemRemoved;
            _session.PileReset += OnPileReset;
            _session.Cargo.ItemPlaced += OnItemPlaced;
            _session.Cargo.ItemRemoved += OnItemRemoved;
            _session.Cargo.Cleared += OnCargoCleared;

            // The first house may have started before this view existed: catch up with what is already there.
            foreach (var pileItem in _session.Pile)
                OnPileItemAdded(pileItem);
            foreach (var placed in _session.Cargo.Items)
                OnItemPlaced(placed);
        }

        /// <summary>
        /// Runs a game call that moves <paramref name="item"/> between the pile and the van. The events it raises
        /// re-bind this visual instead of destroying it and spawning a new one.
        /// </summary>
        public bool Transfer(PackingItem item, Func<bool> call)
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

        public PackingItem Find(PlacedItem placed) => placed != null && _cargo.TryGetValue(placed, out var item) ? item : null;
        public PackingItem Find(PileItem pileItem) => pileItem != null && _pile.TryGetValue(pileItem, out var item) ? item : null;

        /// <summary>Drops items that arrived on the pile since the last frame. Runs in Update; editor tools call it directly.</summary>
        public void DropPendingItems()
        {
            for (var i = 0; i < _toDrop.Count; i++)
            {
                if (_toDrop[i] != null)
                    Pile.DropIn(_toDrop[i], i, _toDrop.Count);
            }

            _toDrop.Clear();
        }

        /// <summary>Jumps every item animation and the grid fade to the end (editor snapshots).</summary>
        public void FinishAnimations()
        {
            foreach (var item in new List<PackingItem>(Items))
                item.FinishTweens();
            Hand?.SnapToTarget();
            SyncGrid(0f);
        }

        private void Update()
        {
            if (_session == null)
                return;

            DropPendingItems();
            var packing = _session.Phase == GamePhase.Packing;
            if (_readInput)
                _input.Tick(Hand, _stage.Camera, packing, Time.time);
            Hand.Tick(Time.deltaTime);
            _label.Tick(Time.time);

            if (Time.time >= _nextLostCheck)
            {
                _nextLostCheck = Time.time + 0.5f;
                ReturnLostItems();
            }
        }

        private void LateUpdate()
        {
            if (_session != null)
                SyncGrid(Time.deltaTime);
        }

        private void OnDestroy() => Unbind();

        private void BuildHelpers()
        {
            if (Hand != null)
                return;
            _label = new PlacementLabel(transform, _look.LabelBackdrop) { Camera = _stage.Camera };
            var ghost = new PlacementGhost(transform, _look);
            var marker = new GroundMarker(transform, _look);
            var dust = DustPuff.Create(transform, _look.Dust);
            _grid = new CargoGridVisual(transform, _look);
            Pile = new PileArea(_stage);
            Hand = new PackingHand(this, ghost, _label, marker, dust);
        }

        private void SyncGrid(float deltaTime)
        {
            var phase = _session.Phase;
            var visible = phase == GamePhase.Packing || phase == GamePhase.Arriving;
            _grid.Sync(_stage.CargoBay, _session.Cargo.Size, visible, deltaTime);
        }

        private void Unbind()
        {
            if (_session == null)
                return;
            _session.PhaseChanged -= OnPhaseChanged;
            _session.PileItemAdded -= OnPileItemAdded;
            _session.PileItemRemoved -= OnPileItemRemoved;
            _session.PileReset -= OnPileReset;
            _session.Cargo.ItemPlaced -= OnItemPlaced;
            _session.Cargo.ItemRemoved -= OnItemRemoved;
            _session.Cargo.Cleared -= OnCargoCleared;
            _session = null;
        }

        private void OnPhaseChanged(GamePhase phase)
        {
            if (phase != GamePhase.Packing)
                Hand.Cancel();
        }

        private void OnPileItemAdded(PileItem pileItem)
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
            // Wait a frame before dropping, so the world view can move the pile spot to the new house first.
            _toDrop.Add(item);
        }

        private void OnPileItemRemoved(PileItem pileItem)
        {
            if (_pile.Remove(pileItem, out var item) && item != _transfer)
                Despawn(item);
        }

        private void OnItemPlaced(PlacedItem placed)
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

        private void OnItemRemoved(PlacedItem placed)
        {
            if (_cargo.Remove(placed, out var item) && item != _transfer)
                Despawn(item);
        }

        private void OnCargoCleared()
        {
            // Delivery: the loaded items ride away with the van until the next house starts.
            Hand.Cancel();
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
            Hand.Cancel();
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
                    item.PlaceAtFootprint(Pile.Centre + Vector3.up * 2.5f, item.transform.rotation);
                    item.Launch(Vector3.zero, UnityEngine.Random.insideUnitSphere * 3f);
                }
            }
        }

        private PackingItem Spawn(ItemDefinition definition)
        {
            var cell = _stage.CargoBay != null ? _stage.CargoBay.CellSize : CargoBay.DefaultCellSize;
            return PackingItem.Create(definition, cell, _look, transform);
        }

        private void Despawn(PackingItem item)
        {
            if (item == null)
                return;
            if (Hand != null && Hand.Hovered == item)
                Hand.ClearHover();
            PackingItem.Dispose(item.gameObject);
        }
    }
}
