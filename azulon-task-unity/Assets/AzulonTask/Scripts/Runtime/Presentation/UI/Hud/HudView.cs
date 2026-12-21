using AzulonTask.Session;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AzulonTask.UI
{
    /// <summary>The always-on top bar: coins, house number, van level and catalogue progress.</summary>
    public sealed class HudView : MonoBehaviour
    {
        [SerializeField] private CountUpLabel _coins;
        [SerializeField] private RectTransform _coinsPill;
        [SerializeField] private RectTransform _coinIcon;
        [SerializeField] private TMP_Text _coinsDelta;
        [SerializeField] private TMP_Text _house;
        [SerializeField] private TMP_Text _van;
        [SerializeField] private TMP_Text _vanLevel;
        [SerializeField] private RectTransform _vanPill;
        [SerializeField] private TMP_Text _collection;
        [SerializeField] private FillBar _collectionBar;
        [SerializeField] private Button _catalogueButton;

        private UiContext _context;
        private bool _holdCoins;
        private Vector2 _deltaRest;

        public RectTransform CoinIcon => _coinIcon;

        public void Bind(UiContext context)
        {
            _context = context;
            var session = context.Session;
            _coins.Bind(context);
            _coins.SetInstant(session.Wallet.Coins);
            _deltaRest = _coinsDelta.rectTransform.anchoredPosition;
            _coinsDelta.alpha = 0f;

            session.Wallet.Changed += OnCoinsChanged;
            session.Collection.Discovered += _ => RefreshCollection(animate: true);
            session.PhaseChanged += OnPhaseChanged;
            session.CargoUpgraded += _ =>
            {
                RefreshVan();
                Juice.Pop(context.Animator, _vanPill, 0.3f, 0.5f);
            };
            _catalogueButton.onClick.RemoveAllListeners(); // Bind may run again (editor tools)
            _catalogueButton.onClick.AddListener(() =>
            {
                context.Sounds?.Click();
                context.Root.ToggleCatalogue();
            });

            RefreshHouse();
            RefreshVan();
            RefreshCollection(animate: false);
        }

        /// <summary>Keep showing the old amount until the receipt has counted the pay up (see <see cref="ReleaseCoins"/>).</summary>
        public void HoldCoins() => _holdCoins = true;

        public void ReleaseCoins()
        {
            if (!_holdCoins)
                return;
            _holdCoins = false;
            AnimateCoins(_coins.Value, _context.Session.Wallet.Coins);
        }

        private void OnCoinsChanged(int oldValue, int newValue)
        {
            if (_holdCoins)
                return;
            AnimateCoins(oldValue, newValue);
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
            RefreshHouse();
            if (phase == GamePhase.Arriving)
            {
                ReleaseCoins();
                Juice.Pop(_context.Animator, _house.rectTransform, 0.25f, 0.45f);
            }
        }

        private void RefreshHouse() => _house.text = $"House {_context.Session.HouseNumber}";

        private void RefreshVan()
        {
            var session = _context.Session;
            _van.text = session.CurrentCargoLevel.Name;
            _vanLevel.text = $"LV {session.CargoLevelIndex + 1}";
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
