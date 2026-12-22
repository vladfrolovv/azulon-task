using AzulonTask.App;
using AzulonTask.Items;
using AzulonTask.Game;
using AzulonTask.World;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;

namespace AzulonTask.UI
{
    public sealed class GameUiController : MonoBehaviour
    {
        [SerializeField] private GameController _gameContext;
        [SerializeField] private PackingStageView _packingStage;
        [SerializeField] private UiTheme _theme;
        [SerializeField] private UiSoundsView _sounds;
        [SerializeField] private HudView _hud;
        [SerializeField] private PackingPanelView _packing;
        [SerializeField] private ItemCardView _itemCard;
        [SerializeField] private ToastView _toasts;
        [SerializeField] private ReceiptView _receipt;
        [SerializeField] private CatalogueView _catalogue;
        [SerializeField] private ConfettiView _confetti;

        private readonly UiAnimator _animator = new();
        private UiContext _context;
        private bool _deliveredThisVisit;
        private int _bestBeforeDelivery;

        public UiContext Context => _context;
        public UiAnimator Animator => _animator;
        public HudView Hud => _hud;
        public ToastView Toasts => _toasts;
        public ReceiptView Receipt => _receipt;
        public CatalogueView Catalogue => _catalogue;
        public ItemCardView ItemCard => _itemCard;
        public PackingPanelView Packing => _packing;

        public void SetSceneReferences(GameController gameContext, PackingStageView packingStage)
        {
            _gameContext = gameContext;
            _packingStage = packingStage;
        }

        private void Start()
        {
            EnsureEventSystem();
            if (_gameContext == null || _gameContext.Model == null)
            {
                Debug.LogError("GameUiController needs a GameController.", this);
                enabled = false;
                return;
            }

            Bind(_gameContext.Model, _gameContext.Config, _packingStage);
        }

        private void Update()
        {
            if (_context == null)
                return;
            HandleKeys();
            Tick(Time.unscaledDeltaTime);
        }

        public void Bind(GameModel model, GameConfig config, PackingStageView stage)
        {
            if (_context?.Stage != null)
            {
                _context.Stage.HoverChanged -= OnHoverChanged;
                _context.Stage.PlacementRefused -= OnPlacementRefused;
                _context.Stage.ItemGrabbed -= OnGrabbed;
                _context.Stage.ItemReleased -= OnReleased;
            }

            _context = new UiContext(model, config, stage, _theme, _sounds, _animator, this);
            _bestBeforeDelivery = model.BestDelivery;

            _hud.Bind(_context);
            _packing.Bind(_context);
            _itemCard.Bind(_context);
            _toasts.Bind(_context);
            _receipt.Bind(_context);
            _catalogue.Bind(_context);

            model.PhaseChanged += OnPhaseChanged;
            model.Delivered += _ =>
            {
                _deliveredThisVisit = true;
                _hud.HoldCoins();
                _itemCard.Hide();
            };
            model.Collection.Discovered += OnDiscovered;

            if (stage != null)
            {
                stage.HoverChanged += OnHoverChanged;
                stage.PlacementRefused += OnPlacementRefused;
                stage.ItemGrabbed += OnGrabbed;
                stage.ItemReleased += OnReleased;
            }

            OnPhaseChanged(model.Phase);
        }

        public void Tick(float deltaTime)
        {
            _toasts.Tick(deltaTime);
            _packing.Tick(deltaTime);
            _itemCard.Tick(deltaTime);
            _animator.Tick(deltaTime);
        }

        public void ToggleCatalogue() => _catalogue.Toggle();

        public void Celebrate(RectTransform source)
        {
            var local = (Vector2)_confetti.transform.InverseTransformPoint(source.TransformPoint(source.rect.center));
            var theme = _theme;
            _confetti.Burst(_context, local, new[] { theme.Accent, theme.Good, theme.Rare, theme.Epic, theme.Bad, theme.Perfect });
        }

        private void OnPhaseChanged(GamePhase phase)
        {
            _packing.SetVisible(phase == GamePhase.Packing);
            if (phase != GamePhase.Packing)
                _itemCard.Hide();

            var model = _context.Model;
            if (phase == GamePhase.Summary && _deliveredThisVisit && model.LastReceipt != null)
            {
                _receipt.Show(model.LastReceipt, _bestBeforeDelivery);
                _bestBeforeDelivery = model.BestDelivery;
                _deliveredThisVisit = false;
            }
            else if (phase != GamePhase.Summary)
            {
                _receipt.Hide();
            }
        }

        private void OnHoverChanged(ItemModel item)
        {
            if (_context.Model.Phase == GamePhase.Packing)
                _itemCard.Show(item);
            else
                _itemCard.Hide();
        }

        private void OnGrabbed(ItemModel item) => _itemCard.SetHeld(true);

        private void OnReleased(ItemModel item) => _itemCard.SetHeld(false);

        private void OnPlacementRefused(string reason) => _sounds?.Error();

        private void OnDiscovered(ItemModel item)
        {
            _toasts.Show("New item!", item.DisplayName, _theme.Epic, item.Icon);
        }

        private void HandleKeys()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null)
                return;
            if (keyboard.cKey.wasPressedThisFrame || keyboard.tabKey.wasPressedThisFrame)
            {
                _sounds?.Click();
                ToggleCatalogue();
            }
            else if (keyboard.escapeKey.wasPressedThisFrame && _catalogue.IsOpen)
            {
                _catalogue.Close();
            }
        }

        private static void EnsureEventSystem()
        {
            if (EventSystem.current != null || FindAnyObjectByType<EventSystem>() != null)
                return;
            var host = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            host.transform.SetAsLastSibling();
        }
    }
}
