using AzulonTask.Economy;
using AzulonTask.Feel;
using AzulonTask.Session;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AzulonTask.UI
{
    /// <summary>
    /// The delivery receipt (phase Summary): lines appear one by one, the total counts up with ticks, the load grade
    /// lands as a banner (confetti on Perfect), then the upgrade offer and the Next house button.
    /// Click anywhere on the receipt to skip to the end.
    /// </summary>
    public sealed class ReceiptView : MonoBehaviour
    {
        [SerializeField] private RectTransform _root;
        [SerializeField] private CanvasGroup _group;
        [SerializeField] private RectTransform _panel;
        [SerializeField] private Button _skipArea;
        [SerializeField] private TMP_Text _title;
        [SerializeField] private TMP_Text _subtitle;
        [SerializeField] private ScrollRect _linesScroll;
        [SerializeField] private ReceiptLineView _lineTemplate;
        [SerializeField] private CountUpLabel _itemsTotal;
        [SerializeField] private GameObject _bonusRow;
        [SerializeField] private TMP_Text _bonusLabel;
        [SerializeField] private TMP_Text _bonusValue;
        [SerializeField] private CountUpLabel _total;
        [SerializeField] private RectTransform _totalBlock;
        [SerializeField] private RectTransform _gradeBanner;
        [SerializeField] private Image _gradeBannerImage;
        [SerializeField] private TMP_Text _gradeBannerText;
        [SerializeField] private TMP_Text _best;
        [SerializeField] private RectTransform _upgradeSlot;
        [SerializeField] private UpgradeCardView _upgrade;
        [SerializeField] private Button _nextButton;
        [SerializeField] private RectTransform _nextRect;
        [SerializeField, Min(0.05f)] private float _lineInterval = 0.32f;

        private const string SequenceKey = "receipt";
        private UiContext _context;
        private ViewPool<ReceiptLineView> _lines;
        private DeliveryReceipt _receipt;
        private int _previousBest;
        private bool _finished;
        private Vector2 _panelRest;

        public bool IsOpen { get; private set; }
        public bool IsFinished => _finished;

        public void Bind(UiContext context)
        {
            _context = context;
            _lines ??= new ViewPool<ReceiptLineView>(_lineTemplate);
            _itemsTotal.Bind(context);
            _total.Bind(context);
            _upgrade.Bind(context);
            _panelRest = _panel.anchoredPosition;
            _nextButton.onClick.RemoveAllListeners(); // Bind may run again (editor tools)
            _nextButton.onClick.AddListener(NextHouse);
            _skipArea.onClick.RemoveAllListeners(); // Bind may run again (editor tools)
            _skipArea.onClick.AddListener(SkipToEnd);
            _root.gameObject.SetActive(false);
        }

        /// <param name="previousBest">Best delivery before this one, to call out a new record.</param>
        public void Show(DeliveryReceipt receipt, int previousBest)
        {
            _receipt = receipt;
            _previousBest = previousBest;
            _finished = false;
            IsOpen = true;
            var theme = _context.Theme;
            var session = _context.Session;

            _root.gameObject.SetActive(true);
            _title.text = "Delivery complete!";
            _subtitle.text = $"House {session.HousesDelivered}  {UiFormat.Colored($"{receipt.Lines.Count} items  {UiFormat.Percent(receipt.FillRatio)} full", theme.Muted)}";
            _itemsTotal.SetInstant(0);
            _total.SetInstant(0);
            _bonusRow.SetActive(false);
            _gradeBanner.gameObject.SetActive(false);
            _best.gameObject.SetActive(false);
            _upgradeSlot.gameObject.SetActive(false);
            _nextRect.gameObject.SetActive(false);
            _skipArea.interactable = true;

            var lines = _lines.Show(receipt.Lines.Count);
            for (var i = 0; i < lines.Count; i++)
            {
                if (i < receipt.Lines.Count)
                    lines[i].gameObject.SetActive(false);
            }

            _group.alpha = 0f;
            Juice.Fade(_context.Animator, _group, 1f, 0.3f);
            Juice.SlideIn(_context.Animator, _panel, _panelRest, new Vector2(0f, -180f), 0.5f);
            Play();
        }

        public void Hide()
        {
            if (!IsOpen)
                return;
            IsOpen = false;
            _context.Animator.StopTag(SequenceKey);
            Juice.Fade(_context.Animator, _group, 0f, 0.25f).OnComplete(() =>
            {
                if (!IsOpen)
                    _root.gameObject.SetActive(false);
            });
        }

        /// <summary>Runs the whole reveal at once (click to skip).</summary>
        public void SkipToEnd()
        {
            if (!IsOpen || _finished)
                return;
            _context.Animator.StopTag(SequenceKey);
            var lines = _lines.Views;
            for (var i = 0; i < _receipt.Lines.Count; i++)
            {
                lines[i].Fill(_receipt.Lines[i], _context.Theme, _context.Payout.FirstDeliveryBonus);
                lines[i].gameObject.SetActive(true);
                lines[i].transform.localScale = Vector3.one;
            }

            _itemsTotal.SetInstant(_receipt.ItemsTotal);
            ShowBonus(celebrate: false);
            _total.SetInstant(_receipt.Total);
            Finish();
        }

        private void Play()
        {
            var animator = _context.Animator;
            var theme = _context.Theme;
            var receipt = _receipt;
            var time = 0.45f;
            var running = 0;

            for (var i = 0; i < receipt.Lines.Count; i++)
            {
                var index = i;
                running += receipt.Lines[i].Total;
                var runningTotal = running;
                animator.After(time, () => RevealLine(index, runningTotal), SequenceKey);
                time += _lineInterval;
            }

            time += 0.25f;
            animator.After(time, () => ShowBonus(celebrate: true), SequenceKey);
            time += receipt.Grade == LoadGrade.Normal ? 0.2f : 0.9f;

            var countDuration = Mathf.Clamp(receipt.Total / 250f, 0.8f, 2f);
            animator.After(time, () =>
            {
                _total.CountTo(receipt.Total, countDuration, 0f, () =>
                {
                    Juice.Pop(animator, _totalBlock, 0.25f, 0.5f);
                    _context.Sounds?.Pop(1.4f);
                    Finish();
                });
            }, SequenceKey);
        }

        private void RevealLine(int index, int runningTotal)
        {
            var view = _lines.Views[index];
            var line = _receipt.Lines[index];
            view.Fill(line, _context.Theme, _context.Payout.FirstDeliveryBonus);
            view.gameObject.SetActive(true);
            Juice.Appear(_context.Animator, view.transform, 0.3f);
            _context.Sounds?.Pop(0.9f + 0.06f * index);
            _itemsTotal.CountTo(runningTotal, _lineInterval * 0.9f);
            ScrollToBottom();
        }

        private void ShowBonus(bool celebrate)
        {
            var receipt = _receipt;
            var theme = _context.Theme;
            if (receipt.Grade == LoadGrade.Normal)
                return;

            var percent = receipt.Grade == LoadGrade.Perfect ? _context.Payout.PerfectLoadBonus : _context.Payout.TightLoadBonus;
            var color = theme.GradeColor(receipt.Grade);
            _bonusRow.SetActive(true);
            _bonusLabel.text = $"{UiFormat.GradeName(receipt.Grade)} +{UiFormat.Percent(percent)}";
            _bonusLabel.color = color;
            _bonusValue.text = UiFormat.Colored("+" + UiFormat.Coins(receipt.LoadBonus), color);

            _gradeBanner.gameObject.SetActive(true);
            _gradeBannerImage.color = color;
            _gradeBannerText.text = receipt.Grade == LoadGrade.Perfect ? "PERFECT LOAD!" : "TIGHT LOAD!";
            if (!celebrate)
            {
                _gradeBanner.localScale = Vector3.one;
                return;
            }

            // The banner is stamped on: it drops from large to its size with an overshoot.
            _gradeBanner.localScale = Vector3.one * 2.6f;
            _context.Animator.Play(0.4f, t => _gradeBanner.localScale = Vector3.one * Mathf.LerpUnclamped(2.6f, 1f, t), Ease.OutBack, key: (_gradeBanner, "scale"));
            _context.Sounds?.Success();
            if (receipt.Grade == LoadGrade.Perfect)
                _context.Animator.After(0.25f, () => _context.Root.Celebrate(_gradeBanner), SequenceKey);
        }

        private void Finish()
        {
            if (_finished)
                return;
            _finished = true;
            _skipArea.interactable = false;
            _context.Root.Hud.ReleaseCoins();

            var theme = _context.Theme;
            var isRecord = _receipt.Total > _previousBest && _receipt.Total > 0;
            _best.gameObject.SetActive(true);
            _best.text = isRecord
                ? UiFormat.Colored("New best delivery!", theme.Perfect)
                : $"Best delivery  {UiFormat.Coins(_context.Session.BestDelivery)}";
            Juice.Appear(_context.Animator, _best.transform, 0.35f);

            _upgrade.Refresh();
            _upgradeSlot.gameObject.SetActive(true);
            Juice.Appear(_context.Animator, _upgradeSlot, 0.4f, 0.2f);
            _nextRect.gameObject.SetActive(true);
            Juice.Appear(_context.Animator, _nextRect, 0.4f, 0.4f);
        }

        private void NextHouse()
        {
            var session = _context.Session;
            if (session.Phase != GamePhase.Summary)
                return;
            _context.Sounds?.Click();
            session.StartHouse();
        }

        private void ScrollToBottom()
        {
            Canvas.ForceUpdateCanvases();
            _linesScroll.verticalNormalizedPosition = 0f;
        }
    }
}
