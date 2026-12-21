using AzulonTask.Session;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AzulonTask.UI
{
    /// <summary>
    /// The slim top bar: coins, van name and level, a small upgrade button that shows only when the next van level is
    /// affordable (between houses), and the catalogue button with its progress.
    /// </summary>
    public sealed class HudView : MonoBehaviour
    {
        [SerializeField] private CountUpLabel _coins;
        [SerializeField] private RectTransform _coinsPill;
        [SerializeField] private RectTransform _coinIcon;
        [SerializeField] private TMP_Text _coinsDelta;
        [SerializeField] private TMP_Text _van;
        [SerializeField] private TMP_Text _vanLevel;
        [SerializeField] private RectTransform _vanPill;
        [SerializeField] private Button _upgradeButton;
        [SerializeField] private RectTransform _upgradeRect;
        [SerializeField] private TMP_Text _upgradePrice;
        [SerializeField] private TMP_Text _collection;
        [SerializeField] private FillBar _collectionBar;
        [SerializeField] private Button _catalogueButton;

        private UiContext _context;
        private bool _holdCoins;
        private bool _upgradeShown;
        private Vector2 _deltaRest;

        public RectTransform CoinIcon => _coinIcon;
        public bool UpgradeShown => _upgradeShown;

        public void Bind(UiContext context)
        {
            _context = context;
            var session = context.Session;
            _coins.Bind(context);
            _coins.SetInstant(session.Wallet.Coins);
            _deltaRest = _coinsDelta.rectTransform.anchoredPosition;
            _coinsDelta.alpha = 0f;
            _holdCoins = false;

            session.Wallet.Changed += OnCoinsChanged;
            session.Collection.Discovered += _ => RefreshCollection(animate: true);
            session.PhaseChanged += OnPhaseChanged;
            session.CargoUpgraded += _ =>
            {
                RefreshVan();
                Juice.Pop(context.Animator, _vanPill, 0.3f, 0.5f);
                RefreshUpgrade();
            };
            _catalogueButton.onClick.RemoveAllListeners(); // Bind may run again (editor tools)
            _catalogueButton.onClick.AddListener(() =>
            {
                context.Sounds?.Click();
                context.Root.ToggleCatalogue();
            });
            _upgradeButton.onClick.RemoveAllListeners();
            _upgradeButton.onClick.AddListener(BuyUpgrade);

            RefreshVan();
            RefreshCollection(animate: false);
            _upgradeShown = true; // force the first refresh to hide it without animation
            SetUpgradeVisible(false, instant: true);
            RefreshUpgrade();
        }

        /// <summary>Keep showing the old amount until the result has counted the pay up (see <see cref="ReleaseCoins"/>).</summary>
        public void HoldCoins() => _holdCoins = true;

        public void ReleaseCoins()
        {
            if (!_holdCoins)
                return;
            _holdCoins = false;
            AnimateCoins(_coins.Value, _context.Session.Wallet.Coins);
            RefreshUpgrade();
        }

        private void OnCoinsChanged(int oldValue, int newValue)
        {
            if (_holdCoins)
                return;
            AnimateCoins(oldValue, newValue);
            RefreshUpgrade();
        }

        private void AnimateCoins(int oldValue, int newValue)
        {
            var delta = newValue - oldValue;
            if (delta == 0)
                return;

            _coins.CountTo(newValue, Mathf.Clamp(Mathf.Abs(delta) / 300f, 0.4f, 1.2f));
            Juice.Pop(_context.Animator, _coinsPill, 0.14f, 0.45f);
            Juice.Pop(_context.Animator, _coinIcon, 0.45f, 0.5f);

            var theme = _context.Theme;
            _coinsDelta.text = delta > 0 ? $"+{UiFormat.Coins(delta)}" : $"-{UiFormat.Coins(-delta)}";
            _coinsDelta.color = delta > 0 ? theme.Good : theme.Bad;
            var rect = _coinsDelta.rectTransform;
            _context.Animator.Play(1.3f, t =>
            {
                rect.anchoredPosition = _deltaRest + new Vector2(0f, -40f * t);
                _coinsDelta.alpha = t < 0.15f ? t / 0.15f : t > 0.7f ? (1f - t) / 0.3f : 1f;
            }, Feel.Ease.OutCubic, key: (this, "delta"));
        }

        private void OnPhaseChanged(GamePhase phase)
        {
            if (phase == GamePhase.Arriving)
                ReleaseCoins();
            RefreshUpgrade();
        }

        private void RefreshVan()
        {
            var session = _context.Session;
            _van.text = session.CurrentCargoLevel.Name;
            _vanLevel.text = $"LV {session.CargoLevelIndex + 1}";
        }

        /// <summary>The upgrade button shows only when it can be bought, and not while the pay is still counting up.</summary>
        private void RefreshUpgrade()
        {
            var session = _context.Session;
            var canBuy = session.CanBuyUpgrade && !_holdCoins;
            if (canBuy)
                _upgradePrice.text = UiFormat.Coins(session.NextUpgrade.Price);
            SetUpgradeVisible(canBuy);
        }

        private void SetUpgradeVisible(bool visible, bool instant = false)
        {
            if (visible == _upgradeShown)
                return;
            _upgradeShown = visible;
            _upgradeButton.interactable = visible;
            _upgradeRect.gameObject.SetActive(visible);
            if (visible && !instant)
                Juice.Appear(_context.Animator, _upgradeRect, 0.35f);
        }

        private void BuyUpgrade()
        {
            var session = _context.Session;
            if (!session.TryBuyUpgrade())
            {
                _context.Sounds?.Error();
                Juice.Shake(_context.Animator, _upgradeRect, _upgradeRect.anchoredPosition);
                return;
            }

            // CargoUpgraded has refreshed the van pill and this button already.
            _context.Sounds?.Success();
            _context.Root.Celebrate(_vanPill);
        }

        private void RefreshCollection(bool animate)
        {
            var session = _context.Session;
            var total = session.Catalogue.Items.Count;
            var found = session.Collection.DiscoveredCount;
            _collection.text = $"{found}<size=70%><color=#{ColorUtility.ToHtmlStringRGB(_context.Theme.Muted)}> / {total}</color></size>";
            var ratio = total == 0 ? 0f : (float)found / total;
            if (animate)
            {
                _collectionBar.AnimateTo(_context.Animator, ratio);
                Juice.Pop(_context.Animator, _catalogueButton.transform, 0.2f, 0.45f);
            }
            else
            {
                _collectionBar.SetInstant(ratio);
            }
        }
    }
}
