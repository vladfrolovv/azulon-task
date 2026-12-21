using AzulonTask.Economy;
using AzulonTask.Feel;
using AzulonTask.Session;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AzulonTask.UI
{
    /// <summary>
    /// The short result moment after a delivery (phase Summary), drawn over the game: the total counts up, the load
    /// grade is stamped on (confetti on Perfect), a "New best!" line if it is a record, then the Next house button.
    /// </summary>
    public sealed class ReceiptView : MonoBehaviour
    {
        [SerializeField] private RectTransform _root;
        [SerializeField] private CanvasGroup _group;
        [SerializeField] private RectTransform _panel;
        [SerializeField] private TMP_Text _title;
        [SerializeField] private CountUpLabel _total;
        [SerializeField] private RectTransform _totalBlock;
        [SerializeField] private RectTransform _gradeBanner;
        [SerializeField] private Image _gradeBannerImage;
        [SerializeField] private TMP_Text _gradeBannerText;
        [SerializeField] private TMP_Text _best;
        [SerializeField] private Button _nextButton;
        [SerializeField] private RectTransform _nextRect;

        private const string SequenceKey = "receipt";
        private UiContext _context;
        private DeliveryReceipt _receipt;
        private int _previousBest;
        private bool _finished;
        private Vector2 _panelRest;
        private Vector2 _panelSize;
        private Vector2 _bestRest;

        /// <summary>How much shorter the card is when the load earned no grade banner.</summary>
        private const float NoBannerShrink = 66f;

        public bool IsOpen { get; private set; }
        public bool IsFinished => _finished;
        public RectTransform Panel => _panel;

        public void Bind(UiContext context)
        {
            _context = context;
            _total.Bind(context);
            _panelRest = _panel.anchoredPosition;
            _panelSize = _panel.sizeDelta;
            _bestRest = _best.rectTransform.anchoredPosition;
            _nextButton.onClick.RemoveAllListeners(); // Bind may run again (editor tools)
            _nextButton.onClick.AddListener(NextHouse);
            _root.gameObject.SetActive(false);
        }

        /// <param name="previousBest">Best delivery before this one, to call out a new record.</param>
        public void Show(DeliveryReceipt receipt, int previousBest)
        {
            _receipt = receipt;
            _previousBest = previousBest;
            _finished = false;
            IsOpen = true;

            _root.gameObject.SetActive(true);
            // No grade banner: close the gap so the card stays tight.
            var shrink = receipt.Grade == LoadGrade.Normal ? NoBannerShrink : 0f;
            _panel.sizeDelta = _panelSize - new Vector2(0f, shrink);
            _best.rectTransform.anchoredPosition = _bestRest + new Vector2(0f, shrink);
            _title.text = $"House {_context.Session.HousesDelivered} delivered";
            _total.SetInstant(0);
            _gradeBanner.gameObject.SetActive(false);
            _best.gameObject.SetActive(false);
            _nextRect.gameObject.SetActive(false);

            _group.alpha = 0f;
            Juice.Fade(_context.Animator, _group, 1f, 0.25f);
            Juice.SlideIn(_context.Animator, _panel, _panelRest, new Vector2(0f, 120f), 0.45f);
            Play();
        }

        public void Hide()
        {
            if (!IsOpen)
                return;
            IsOpen = false;
            _context.Animator.StopTag(SequenceKey);
            Juice.Fade(_context.Animator, _group, 0f, 0.2f).OnComplete(() =>
            {
                if (!IsOpen)
                    _root.gameObject.SetActive(false);
            });
        }

        /// <summary>Jumps to the end of the reveal (editor tools).</summary>
        public void SkipToEnd()
        {
            if (!IsOpen || _finished)
                return;
            _context.Animator.StopTag(SequenceKey);
            _total.SetInstant(_receipt.Total);
            ShowGrade(celebrate: false);
            Finish();
        }

        private void Play()
        {
            var animator = _context.Animator;
            var receipt = _receipt;
            var countDuration = Mathf.Clamp(receipt.Total / 300f, 0.6f, 1.4f);
            animator.After(0.35f, () =>
            {
                _total.CountTo(receipt.Total, countDuration, 0f, () =>
                {
                    Juice.Pop(animator, _totalBlock, 0.25f, 0.5f);
                    _context.Sounds?.Pop(1.4f);
                    ShowGrade(celebrate: true);
                    animator.After(receipt.Grade == LoadGrade.Normal ? 0.1f : 0.5f, Finish, SequenceKey);
                });
            }, SequenceKey);
        }

        private void ShowGrade(bool celebrate)
        {
            var receipt = _receipt;
            if (receipt.Grade == LoadGrade.Normal)
                return;

            var percent = receipt.Grade == LoadGrade.Perfect ? _context.Payout.PerfectLoadBonus : _context.Payout.TightLoadBonus;
            _gradeBanner.gameObject.SetActive(true);
            _gradeBannerImage.color = _context.Theme.GradeColor(receipt.Grade);
            _gradeBannerText.text = $"{(receipt.Grade == LoadGrade.Perfect ? "Perfect" : "Tight")} load +{UiFormat.Percent(percent)}";
            if (!celebrate)
            {
                _gradeBanner.localScale = Vector3.one;
                return;
            }

            // The banner is stamped on: it drops from large to its size with an overshoot.
            _gradeBanner.localScale = Vector3.one * 2.2f;
            _context.Animator.Play(0.35f, t => _gradeBanner.localScale = Vector3.one * Mathf.LerpUnclamped(2.2f, 1f, t), Ease.OutBack, key: (_gradeBanner, "scale"));
            _context.Sounds?.Success();
            if (receipt.Grade == LoadGrade.Perfect)
                _context.Animator.After(0.2f, () => _context.Root.Celebrate(_gradeBanner), SequenceKey);
        }

        private void Finish()
        {
            if (_finished)
                return;
            _finished = true;
            _context.Root.Hud.ReleaseCoins();

            if (_receipt.Total > _previousBest && _receipt.Total > 0)
            {
                _best.gameObject.SetActive(true);
                _best.text = "New best!";
                _best.color = _context.Theme.Perfect;
                Juice.Appear(_context.Animator, _best.transform, 0.3f);
            }

            _nextRect.gameObject.SetActive(true);
            Juice.Appear(_context.Animator, _nextRect, 0.35f, 0.1f);
        }

        private void NextHouse()
        {
            var session = _context.Session;
            if (session.Phase != GamePhase.Summary)
                return;
            _context.Sounds?.Click();
            session.StartHouse();
        }
    }
}
