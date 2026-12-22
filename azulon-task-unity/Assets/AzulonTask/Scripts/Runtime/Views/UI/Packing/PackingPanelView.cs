using AzulonTask.Economy;
using AzulonTask.Game;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AzulonTask.UI
{
    public sealed class PackingPanelView : MonoBehaviour
    {
        [SerializeField] private RectTransform _panel;
        [SerializeField] private CanvasGroup _group;
        [SerializeField] private CountUpLabelView _pay;
        [SerializeField] private RectTransform _payBlock;
        [SerializeField] private FillBarView _fillBar;
        [SerializeField] private RectTransform _tightMarker;
        [SerializeField] private RectTransform _perfectMarker;
        [SerializeField] private TMP_Text _grade;
        [SerializeField] private TMP_Text _fillPercent;
        [SerializeField] private Button _deliverButton;
        [SerializeField] private RectTransform _deliverRect;
        [SerializeField] private TMP_Text _deliverLabel;
        [SerializeField] private GameObject _deliverIcon;
        [SerializeField] private Vector2 _slideFrom = new(0f, -360f);

        private UiContext _context;
        private Vector2 _rest;
        private LoadGrade _currentGrade;
        private int _lastCount;
        private float _time;
        private bool _shown;
        private bool _dirty;

        public RectTransform Panel => _panel;

        public void Bind(UiContext context)
        {
            _context = context;
            _rest = _panel.anchoredPosition;
            _pay.Bind(context);

            FillBarView.PlaceMarker(_tightMarker, context.Payout.TightLoadThreshold);
            FillBarView.PlaceMarker(_perfectMarker, 1f);

            context.Model.Cargo.Changed += () => _dirty = true;
            _deliverButton.onClick.RemoveAllListeners();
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
                _panel.anchoredPosition = _rest;
                return;
            }

            Juice.Fade(_context.Animator, _group, visible ? 1f : 0f, 0.25f);
            if (visible)
                Juice.SlideIn(_context.Animator, _panel, _rest, _slideFrom, 0.4f);
        }

        public void Tick(float deltaTime)
        {
            _time += deltaTime;
            if (_dirty && _context.Model.Phase == GamePhase.Packing)
                Refresh(animate: true);
            _dirty = false;
            if (!_shown || !_deliverButton.interactable)
                return;
            var strength = _currentGrade == LoadGrade.Perfect ? 0.07f : _currentGrade == LoadGrade.Tight ? 0.045f : 0f;
            _deliverRect.localScale = Vector3.one * (1f + strength * (0.5f + 0.5f * Mathf.Sin(_time * 7f)));
        }

        private void Deliver()
        {
            var model = _context.Model;
            if (model.Phase != GamePhase.Packing || model.Cargo.Items.Count == 0)
                return;
            _context.Sounds?.Click();
            _context.Root.Hud.HoldCoins();
            model.Depart();
        }

        private string GradeText(LoadGrade grade)
        {
            var payout = _context.Payout;
            return grade switch
            {
                LoadGrade.Perfect => $"Perfect +{UiFormat.Percent(payout.PerfectLoadBonus)}",
                LoadGrade.Tight => $"Tight +{UiFormat.Percent(payout.TightLoadBonus)}",
                _ => $"Fill {UiFormat.Percent(payout.TightLoadThreshold)} for +{UiFormat.Percent(payout.TightLoadBonus)}",
            };
        }

        private void Refresh(bool animate)
        {
            var model = _context.Model;
            var theme = _context.Theme;
            var receipt = model.PreviewReceipt();
            var cargo = model.Cargo;

            if (animate)
                _pay.CountTo(receipt.Total, 0.45f);
            else
                _pay.SetInstant(receipt.Total);

            if (animate)
                _fillBar.AnimateTo(_context.Animator, receipt.FillRatio);
            else
                _fillBar.SetInstant(receipt.FillRatio);
            _fillBar.SetColor(receipt.Grade == LoadGrade.Normal ? theme.Info : theme.GradeColor(receipt.Grade));
            _fillPercent.text = UiFormat.Percent(receipt.FillRatio);

            var gradeChanged = receipt.Grade != _currentGrade;
            var gradeRose = receipt.Grade > _currentGrade;
            _currentGrade = receipt.Grade;
            _grade.text = GradeText(receipt.Grade);
            _grade.color = receipt.Grade == LoadGrade.Normal ? theme.Muted : theme.GradeColor(receipt.Grade);

            var count = cargo.Items.Count;
            var canDeliver = count > 0;
            _deliverButton.interactable = canDeliver;
            _deliverButton.image.color = canDeliver ? theme.Accent : theme.PanelSoft;
            _deliverLabel.color = canDeliver ? theme.Ink : theme.Muted;
            _deliverIcon.SetActive(canDeliver);
            if (!canDeliver)
                _deliverRect.localScale = Vector3.one;

            if (!animate)
            {
                _lastCount = count;
                return;
            }

            if (count > _lastCount)
                _context.Sounds?.Pop(1f + 0.05f * count);
            _lastCount = count;
            Juice.Pop(_context.Animator, _payBlock, 0.08f, 0.3f);
            if (gradeChanged)
            {
                Juice.Pop(_context.Animator, _grade.transform, gradeRose ? 0.35f : 0.12f, 0.5f);
                if (gradeRose)
                {
                    _context.Sounds?.Success();
                    if (receipt.Grade == LoadGrade.Perfect)
                        _context.Root.Celebrate(_grade.rectTransform);
                }
            }
        }
    }
}
