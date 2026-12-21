using AzulonTask.Items;
using UnityEngine;

namespace AzulonTask.UI
{
    /// <summary>The card that slides in while the player points at or holds an item (<c>PackingStage.HoverChanged</c>).</summary>
    public sealed class ItemCardView : MonoBehaviour
    {
        [SerializeField] private RectTransform _panel;
        [SerializeField] private CanvasGroup _group;
        [SerializeField] private ItemDetailsView _details;
        [SerializeField] private Vector2 _slideFrom = new(-60f, 0f);

        private UiContext _context;
        private Vector2 _rest;
        private ItemDefinition _shown;

        public ItemDefinition Shown => _shown;

        public void Bind(UiContext context)
        {
            _context = context;
            _rest = _panel.anchoredPosition;
            _group.alpha = 0f;
            _group.blocksRaycasts = false;
            _panel.gameObject.SetActive(false);
        }

        public void Show(ItemDefinition item)
        {
            if (item == null)
            {
                Hide();
                return;
            }

            var wasHidden = _shown == null;
            _shown = item;
            _details.Show(item, _context);
            _panel.gameObject.SetActive(true);
            Juice.Fade(_context.Animator, _group, 1f, 0.15f);
            if (wasHidden)
                Juice.SlideIn(_context.Animator, _panel, _rest, _slideFrom, 0.3f);
            else
                Juice.Pop(_context.Animator, _panel, 0.04f, 0.2f);
        }

        public void Hide()
        {
            if (_shown == null)
                return;
            _shown = null;
            Juice.Fade(_context.Animator, _group, 0f, 0.15f).OnComplete(() =>
            {
                if (_shown == null)
                    _panel.gameObject.SetActive(false);
            });
        }
    }
}
