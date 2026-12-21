using AzulonTask.Economy;
using AzulonTask.Session;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AzulonTask.UI
{
    /// <summary>
    /// The side panel while packing: live pay preview, fill bar with the Tight and Perfect marks, load grade,
    /// the list of loaded items with their current pay, and the Deliver button.
    /// </summary>
    public sealed class PackingPanelView : MonoBehaviour
    {
        [SerializeField] private RectTransform _panel;
        [SerializeField] private CanvasGroup _group;
        [SerializeField] private CountUpLabel _pay;
        [SerializeField] private RectTransform _payBlock;
        [SerializeField] private TMP_Text _payBreakdown;
        [SerializeField] private FillBar _fillBar;
        [SerializeField] private RectTransform _tightMarker;
        [SerializeField] private TMP_Text _tightCaption;
        [SerializeField] private RectTransform _perfectMarker;
        [SerializeField] private TMP_Text _perfectCaption;
        [SerializeField] private Image _gradeChip;
        [SerializeField] private TMP_Text _grade;
        [SerializeField] private TMP_Text _fillPercent;
        [SerializeField] private TMP_Text _itemsLoaded;
        [SerializeField] private LoadedItemRow _rowTemplate;
        [SerializeField] private GameObject _emptyHint;
        [SerializeField] private Button _deliverButton;
        [SerializeField] private RectTransform _deliverRect;
        [SerializeField] private TMP_Text _deliverLabel;
        [SerializeField] private GameObject _deliverIcon;
        [SerializeField] private CanvasGroup _hint;
        [SerializeField] private Vector2 _slideFrom = new(520f, 0f);

        private UiContext _context;
        private ViewPool<LoadedItemRow> _rows;
        private Vector2 _rest;
        private LoadGrade _currentGrade;
        private int _lastCount;
        private float _time;
        private bool _shown;
        private bool _dirty;

        public void Bind(UiContext context)
        {
            _context = context;
            _rest = _panel.anchoredPosition;
            _rows ??= new ViewPool<LoadedItemRow>(_rowTemplate);
            _pay.Bind(context);

            var payout = context.Payout;
            FillBar.PlaceMarker(_tightMarker, payout.TightLoadThreshold);
            FillBar.PlaceMarker(_perfectMarker, 1f);
            _tightCaption.text = $"Tight +{UiFormat.Percent(payout.TightLoadBonus)}";
            _perfectCaption.text = $"Perfect +{UiFormat.Percent(payout.PerfectLoadBonus)}";

            // Several changes can come in one frame (a move is a remove plus a place), so refresh once per frame.
            context.Session.Cargo.Changed += () => _dirty = true;
            _deliverButton.onClick.RemoveAllListeners(); // Bind may run again (editor tools)
            _deliverButton.onClick.AddListener(Deliver);
            SetVisible(false, instant: true);
        }

        public void SetVisible(bool visible, bool instant = false)
        {
            if (visible)
                Refresh(animate: false);
            if (visible == _shown && !instant)
                return;
            _shown = visible;
            _group.blocksRaycasts = visible;
            _group.interactable = visible;

            if (instant)
            {
                _group.alpha = visible ? 1f : 0f;
                _hint.alpha = _group.alpha;
                _panel.anchoredPosition = _rest;
                return;
            }

            Juice.Fade(_context.Animator, _group, visible ? 1f : 0f, 0.25f);
            Juice.Fade(_context.Animator, _hint, visible ? 1f : 0f, 0.4f, visible ? 0.3f : 0f);
            if (visible)
                Juice.SlideIn(_context.Animator, _panel, _rest, _slideFrom, 0.45f);
        }

        /// <summary>Applies cargo changes and pulses the Deliver button when the load earns a bonus. Called every frame by the UI root.</summary>
        public void Tick(float deltaTime)
        {
            _time += deltaTime;
            if (_dirty && _context.Session.Phase == GamePhase.Packing)
                Refresh(animate: true);
            _dirty = false;
            if (!_shown || !_deliverButton.interactable)
                return;
            var strength = _currentGrade == LoadGrade.Perfect ? 0.07f : _currentGrade == LoadGrade.Tight ? 0.045f : 0f;
            _deliverRect.localScale = Vector3.one * (1f + strength * (0.5f + 0.5f * Mathf.Sin(_time * 7f)));
        }

        private void Deliver()
        {
            var session = _context.Session;
            if (session.Phase != GamePhase.Packing || session.Cargo.Items.Count == 0)
                return;
            _context.Sounds?.Click();
            // Hold before Depart: the session adds the pay to the wallet before it raises Delivered.
            _context.Root.Hud.HoldCoins();
            session.Depart();
        }

        /// <summary>What the pay is made of, or what to aim for next.</summary>
        private string BreakdownText(DeliveryReceipt receipt, int itemCount, UiTheme theme)
        {
            var payout = _context.Payout;
            if (itemCount == 0)
                return UiFormat.Colored("Load items to earn coins", theme.Muted);
            if (receipt.Grade == LoadGrade.Normal)
                return UiFormat.Colored($"Fill {UiFormat.Percent(payout.TightLoadThreshold)} of the van for +{UiFormat.Percent(payout.TightLoadBonus)}", theme.Muted);

            var bonus = UiFormat.Colored($"+{UiFormat.Coins(receipt.LoadBonus)} load bonus", theme.GradeColor(receipt.Grade));
            var next = receipt.Grade == LoadGrade.Tight
                ? UiFormat.Colored($"  \u00B7  fill every cell for +{UiFormat.Percent(payout.PerfectLoadBonus)}", theme.Muted)
                : string.Empty;
            return $"{UiFormat.Coins(receipt.ItemsTotal)} {bonus}{next}";
        }

        private void Refresh(bool animate)
        {
            var session = _context.Session;
            var theme = _context.Theme;
            var receipt = session.PreviewReceipt();
            var cargo = session.Cargo;

            if (animate)
                _pay.CountTo(receipt.Total, 0.45f);
            else
                _pay.SetInstant(receipt.Total);
            _payBreakdown.text = BreakdownText(receipt, cargo.Items.Count, theme);

            if (animate)
                _fillBar.AnimateTo(_context.Animator, receipt.FillRatio);
            else
                _fillBar.SetInstant(receipt.FillRatio);
            _fillBar.SetColor(receipt.Grade == LoadGrade.Normal ? theme.Info : theme.GradeColor(receipt.Grade));
            _fillPercent.text = UiFormat.Percent(receipt.FillRatio);
            _itemsLoaded.text = $"{cargo.Items.Count} items  {UiFormat.Colored($"{cargo.UsedCells} / {cargo.TotalCells} cells", theme.Muted)}";

            var gradeChanged = receipt.Grade != _currentGrade;
            var gradeRose = receipt.Grade > _currentGrade;
            _currentGrade = receipt.Grade;
            _grade.text = receipt.Grade == LoadGrade.Normal
                ? $"{UiFormat.GradeName(receipt.Grade)}"
                : $"{UiFormat.GradeName(receipt.Grade)}  +{UiFormat.Percent(receipt.Grade == LoadGrade.Perfect ? _context.Payout.PerfectLoadBonus : _context.Payout.TightLoadBonus)}";
            _gradeChip.color = receipt.Grade == LoadGrade.Normal ? theme.PanelSoft : theme.GradeColor(receipt.Grade);
            _grade.color = receipt.Grade == LoadGrade.Normal ? theme.Muted : Color.white;

            var lines = receipt.Lines;
            var rows = _rows.Show(lines.Count);
            for (var i = 0; i < lines.Count; i++)
                rows[i].Fill(lines[i], theme, _context.Payout.FirstDeliveryBonus);
            _emptyHint.SetActive(lines.Count == 0);

            var canDeliver = cargo.Items.Count > 0;
            _deliverButton.interactable = canDeliver;
            _deliverButton.image.color = canDeliver ? theme.Accent : theme.PanelSoft;
            _deliverLabel.color = canDeliver ? theme.Ink : theme.Muted;
            _deliverLabel.text = canDeliver ? "Deliver" : "Van is empty";
            _deliverIcon.SetActive(canDeliver);
            if (!canDeliver)
                _deliverRect.localScale = Vector3.one;

            if (!animate)
            {
                _lastCount = lines.Count;
                return;
            }

            if (lines.Count > _lastCount)
            {
                Juice.Pop(_context.Animator, rows[lines.Count - 1].transform, 0.12f, 0.35f);
                _context.Sounds?.Pop(1f + 0.05f * lines.Count);
            }

            _lastCount = lines.Count;
            Juice.Pop(_context.Animator, _payBlock, 0.08f, 0.3f);
            if (gradeChanged)
            {
                Juice.Pop(_context.Animator, _gradeChip.transform, gradeRose ? 0.35f : 0.12f, 0.5f);
                if (gradeRose)
                {
                    _context.Sounds?.Success();
                    if (receipt.Grade == LoadGrade.Perfect)
                        _context.Root.Celebrate(_gradeChip.rectTransform);
                }
            }
        }
    }
}
