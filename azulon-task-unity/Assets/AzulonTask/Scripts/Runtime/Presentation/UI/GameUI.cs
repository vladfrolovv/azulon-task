using AzulonTask.App;
using AzulonTask.Items;
using AzulonTask.Session;
using AzulonTask.World;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;

namespace AzulonTask.UI
{
    /// <summary>
    /// The root of the game's UI. Needs only a <see cref="GameContext"/> and a <see cref="PackingStage"/>.
    /// Hands every view the same <see cref="UiContext"/>, shows the right screens for each phase,
    /// ticks the UI animations, and handles the catalogue keys (C, Tab, Esc).
    /// </summary>
    public sealed class GameUI : MonoBehaviour
    {
        [SerializeField] private GameContext _gameContext;
        [SerializeField] private PackingStage _packingStage;
        [SerializeField] private UiTheme _theme;
        [SerializeField] private UiSounds _sounds;
        [SerializeField] private HudView _hud;
        [SerializeField] private PackingPanelView _packing;
        [SerializeField] private ItemCardView _itemCard;
        [SerializeField] private ToastView _toasts;
        [SerializeField] private ReceiptView _receipt;
        [SerializeField] private CatalogueView _catalogue;
        [SerializeField] private ConfettiBurst _confetti;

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

        /// <summary>Scene references, for builders and for scenes that place the prefab at runtime.</summary>
        public void SetSceneReferences(GameContext gameContext, PackingStage packingStage)
        {
            _gameContext = gameContext;
            _packingStage = packingStage;
        }

        private void Start()
        {
            EnsureEventSystem();
            if (_gameContext == null || _gameContext.Session == null)
            {
                Debug.LogError("GameUI needs a GameContext with a session.", this);
                enabled = false;
                return;
            }

            Bind(_gameContext.Session, _gameContext.Config, _packingStage);
        }

        private void Update()
        {
            if (_context == null)
                return;
            HandleKeys();
            Tick(Time.unscaledDeltaTime);
        }

        /// <summary>Connects every view to a session. Start calls it; editor tools call it directly (no Play mode).</summary>
        public void Bind(GameSession session, GameConfig config, PackingStage stage)
        {
            if (_context?.Stage != null)
            {
                _context.Stage.HoverChanged -= OnHoverChanged;
                _context.Stage.PlacementRefused -= OnPlacementRefused;
                _context.Stage.ItemGrabbed -= OnGrabbed;
                _context.Stage.ItemReleased -= OnReleased;
            }

            _context = new UiContext(session, config, stage, _theme, _sounds, _animator, this);
            _bestBeforeDelivery = session.BestDelivery;

            _hud.Bind(_context);
            _packing.Bind(_context);
            _itemCard.Bind(_context);
            _toasts.Bind(_context);
            _receipt.Bind(_context);
            _catalogue.Bind(_context);

            session.PhaseChanged += OnPhaseChanged;
            session.Delivered += _ =>
            {
                _deliveredThisVisit = true;
                _hud.HoldCoins();
                _itemCard.Hide();
            };
            session.Collection.Discovered += OnDiscovered;

            if (stage != null)
            {
                stage.HoverChanged += OnHoverChanged;
                stage.PlacementRefused += OnPlacementRefused;
                stage.ItemGrabbed += OnGrabbed;
                stage.ItemReleased += OnReleased;
            }

            // The session may already be past its first PhaseChanged (GameContext starts the house first).
            OnPhaseChanged(session.Phase);
        }

        /// <summary>Advances every UI animation. Editor tools call it with a chosen step to capture a moment.</summary>
        public void Tick(float deltaTime)
        {
            _toasts.Tick(deltaTime);
            _packing.Tick(deltaTime);
            _itemCard.Tick(deltaTime);
            _animator.Tick(deltaTime);
        }

        public void ToggleCatalogue() => _catalogue.Toggle();

        /// <summary>Confetti from the centre of <paramref name="source"/>, for big moments.</summary>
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

            var session = _context.Session;
            if (phase == GamePhase.Summary && _deliveredThisVisit && session.LastReceipt != null)
            {
                _receipt.Show(session.LastReceipt, _bestBeforeDelivery);
                _bestBeforeDelivery = session.BestDelivery;
                _deliveredThisVisit = false;
            }
            else if (phase != GamePhase.Summary)
            {
                _receipt.Hide();
            }
        }

        private void OnHoverChanged(ItemDefinition item)
        {
            if (_context.Session.Phase == GamePhase.Packing)
                _itemCard.Show(item);
            else
                _itemCard.Hide();
        }

        private void OnGrabbed(ItemDefinition item) => _itemCard.SetHeld(true);

        private void OnReleased(ItemDefinition item) => _itemCard.SetHeld(false);

        // The packing view shows why a spot is refused, next to the item; the UI only adds the sound.
        private void OnPlacementRefused(string reason) => _sounds?.Error();

        private void OnDiscovered(ItemDefinition item)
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
