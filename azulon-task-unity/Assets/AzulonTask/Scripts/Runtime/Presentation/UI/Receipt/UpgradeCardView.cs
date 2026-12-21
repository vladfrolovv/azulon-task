using AzulonTask.Session;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AzulonTask.UI
{
    /// <summary>The van upgrade offer between houses: next level, its size and price, and the Buy button (or why it is locked).</summary>
    public sealed class UpgradeCardView : MonoBehaviour
    {
        [SerializeField] private RectTransform _card;
        [SerializeField] private GameObject _offer;
        [SerializeField] private GameObject _maxed;
        [SerializeField] private TMP_Text _levels;
        [SerializeField] private TMP_Text _nextName;
        [SerializeField] private TMP_Text _size;
        [SerializeField] private FillBar _capacityNow;
        [SerializeField] private TMP_Text _price;
        [SerializeField] private Button _buyButton;
        [SerializeField] private Image _buyImage;
        [SerializeField] private TMP_Text _buyLabel;
        [SerializeField] private TMP_Text _reason;
        [SerializeField] private RectTransform _stamp;

        private UiContext _context;

        public RectTransform Card => _card;

        public void Bind(UiContext context)
        {
            _context = context;
            _buyButton.onClick.RemoveAllListeners(); // Bind may run again (editor tools)
            _buyButton.onClick.AddListener(Buy);
            _stamp.gameObject.SetActive(false);
        }

        public void Refresh()
        {
            var session = _context.Session;
            var theme = _context.Theme;
            _offer.SetActive(session.HasNextUpgrade);
            _maxed.SetActive(!session.HasNextUpgrade);
            if (!session.HasNextUpgrade)
                return;

            var current = session.CurrentCargoLevel;
            var next = session.NextUpgrade;
            var nowCells = Volume(current.Size);
            var nextCells = Volume(next.Size);
            _levels.text = $"LV {session.CargoLevelIndex + 1}  >  LV {session.CargoLevelIndex + 2}";
            _nextName.text = next.Name;
            _size.text = $"{UiFormat.Size(current.Size)}  >  {UiFormat.Colored(UiFormat.Size(next.Size), theme.Good)}\n" +
                         $"<size=80%>{UiFormat.Colored($"{nowCells} > {nextCells} cells (+{nextCells - nowCells})", theme.Muted)}</size>";
            _capacityNow.SetInstant(nextCells == 0 ? 0f : (float)nowCells / nextCells);
            _price.text = UiFormat.Coins(next.Price);

            var affordable = session.Wallet.CanAfford(next.Price);
            var canBuy = session.CanBuyUpgrade;
            _buyButton.interactable = canBuy;
            _buyImage.color = canBuy ? theme.Good : theme.PanelSoft;
            _buyLabel.color = canBuy ? Color.white : theme.Muted;
            _buyLabel.text = canBuy ? "Buy upgrade" : "Locked";
            _reason.text = affordable
                ? UiFormat.Colored("A bigger van carries more per trip", theme.Muted)
                : UiFormat.Colored($"Need {UiFormat.Coins(next.Price - session.Wallet.Coins)} more coins", theme.Bad);
        }

        private void Buy()
        {
            var session = _context.Session;
            if (session.Phase != GamePhase.Summary || !session.TryBuyUpgrade())
            {
                _context.Sounds?.Error();
                Juice.Shake(_context.Animator, (RectTransform)_buyButton.transform, ((RectTransform)_buyButton.transform).anchoredPosition);
                return;
            }

            // The card shows the old level until Refresh below; block a second buy meanwhile.
            _buyButton.interactable = false;
            _context.Sounds?.Success();
            Juice.Pop(_context.Animator, _card, 0.12f, 0.5f);
            _context.Root.Celebrate(_card);

            _stamp.gameObject.SetActive(true);
            _stamp.localRotation = Quaternion.Euler(0f, 0f, -12f);
            _stamp.localScale = Vector3.one * 2.5f;
            _context.Animator.Play(0.35f, t => _stamp.localScale = Vector3.one * Mathf.LerpUnclamped(2.5f, 1f, t), Feel.Ease.OutBack, key: (_stamp, "scale"));
            _context.Animator.After(1.4f, () =>
            {
                _stamp.gameObject.SetActive(false);
                Refresh();
                Juice.Appear(_context.Animator, _card, 0.35f);
            }, (this, "after-buy"));
        }

        private static int Volume(Vector3Int size) => size.x * size.y * size.z;
    }
}
