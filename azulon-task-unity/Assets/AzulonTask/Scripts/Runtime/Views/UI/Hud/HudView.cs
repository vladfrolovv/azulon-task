using AzulonTask.Game;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AzulonTask.UI
{
    public sealed class HudView : MonoBehaviour
    {
        [SerializeField] private CountUpLabelView _coins;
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
        [SerializeField] private FillBarView _collectionBar;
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
            var model = context.Model;
            _coins.Bind(context);
            _coins.SetInstant(model.Wallet.Coins);
            _deltaRest = _coinsDelta.rectTransform.anchoredPosition;
            _coinsDelta.alpha = 0f;
            _holdCoins = false;

            model.Wallet.Changed += OnCoinsChanged;
            model.Collection.Discovered += _ => RefreshCollection(animate: true);
            model.PhaseChanged += OnPhaseChanged;
            model.CargoUpgraded += _ =>
            {
                RefreshVan();
                Juice.Pop(context.Animator, _vanPill, 0.3f, 0.5f);
                RefreshUpgrade();
            };
            _catalogueButton.onClick.RemoveAllListeners();
            _catalogueButton.onClick.AddListener(() =>
            {
                context.Sounds?.Click();
                context.Root.ToggleCatalogue();
            });
            _upgradeButton.onClick.RemoveAllListeners();
            _upgradeButton.onClick.AddListener(BuyUpgrade);

            RefreshVan();
            RefreshCollection(animate: false);
            _upgradeShown = true;
            SetUpgradeVisible(false, instant: true);
            RefreshUpgrade();
        }

        public void HoldCoins() => _holdCoins = true;

        public void ReleaseCoins()
        {
            if (!_holdCoins)
                return;
            _holdCoins = false;
            AnimateCoins(_coins.Value, _context.Model.Wallet.Coins);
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
            var model = _context.Model;
            _van.text = model.CurrentCargoLevel.Name;
            _vanLevel.text = $"LV {model.CargoLevelIndex + 1}";
        }

        private void RefreshUpgrade()
        {
            var model = _context.Model;
            var canBuy = model.CanBuyUpgrade && !_holdCoins;
            if (canBuy)
                _upgradePrice.text = UiFormat.Coins(model.NextUpgrade.Price);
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
            var model = _context.Model;
            if (!model.TryBuyUpgrade())
            {
                _context.Sounds?.Error();
                Juice.Shake(_context.Animator, _upgradeRect, _upgradeRect.anchoredPosition);
                return;
            }

            _context.Sounds?.Success();
            _context.Root.Celebrate(_vanPill);
        }

        private void RefreshCollection(bool animate)
        {
            var model = _context.Model;
            var total = model.Catalogue.Items.Count;
            var found = model.Collection.DiscoveredCount;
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
