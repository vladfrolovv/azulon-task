using System.Collections.Generic;
using System.Linq;
using AzulonTask.Items;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AzulonTask.UI
{
    /// <summary>
    /// The collection screen: every item in <c>GameSession.Catalogue</c> with its info, a progress bar of how many
    /// were delivered, and a detail panel for the selected item. Open with the HUD button, C or Tab.
    /// </summary>
    public sealed class CatalogueView : MonoBehaviour
    {
        [SerializeField] private RectTransform _root;
        [SerializeField] private CanvasGroup _group;
        [SerializeField] private RectTransform _panel;
        [SerializeField] private Button _closeButton;
        [SerializeField] private Button _backdropButton;
        [SerializeField] private FillBar _progressBar;
        [SerializeField] private TMP_Text _progressLabel;
        [SerializeField] private ScrollRect _scroll;
        [SerializeField] private CatalogueEntryView _entryTemplate;
        [SerializeField] private ItemDetailsView _details;
        [SerializeField] private RectTransform _detailsPanel;

        private UiContext _context;
        private ViewPool<CatalogueEntryView> _entries;
        private ItemDefinition _selected;

        public bool IsOpen { get; private set; }

        public void Bind(UiContext context)
        {
            _context = context;
            _entries ??= new ViewPool<CatalogueEntryView>(_entryTemplate);
            _closeButton.onClick.RemoveAllListeners(); // Bind may run again (editor tools)
            _closeButton.onClick.AddListener(() =>
            {
                context.Sounds?.Click();
                Close();
            });
            _backdropButton.onClick.RemoveAllListeners(); // Bind may run again (editor tools)
            _backdropButton.onClick.AddListener(Close);
            _root.gameObject.SetActive(false);
        }

        public void Toggle()
        {
            if (IsOpen)
                Close();
            else
                Open();
        }

        public void Open()
        {
            if (IsOpen)
                return;
            IsOpen = true;
            _root.gameObject.SetActive(true);
            Refresh();
            _scroll.verticalNormalizedPosition = 1f;
            _group.alpha = 0f;
            Juice.Fade(_context.Animator, _group, 1f, 0.2f);
            _panel.localScale = Vector3.one * 0.92f;
            _context.Animator.Play(0.3f, t => _panel.localScale = Vector3.one * Mathf.LerpUnclamped(0.92f, 1f, t), Feel.Ease.OutBack, key: (_panel, "scale"));
        }

        public void Close()
        {
            if (!IsOpen)
                return;
            IsOpen = false;
            Juice.Fade(_context.Animator, _group, 0f, 0.15f).OnComplete(() =>
            {
                if (!IsOpen)
                    _root.gameObject.SetActive(false);
            });
        }

        /// <summary>Selects an item and shows its details (also used by editor tools).</summary>
        public void Select(ItemDefinition item)
        {
            _selected = item;
            foreach (var entry in _entries.Views)
            {
                if (entry.gameObject.activeSelf)
                    entry.SetSelected(entry.Item == item, _context.Theme);
            }

            if (item == null)
                return;
            var delivered = _context.Session.Collection.IsDiscovered(item);
            _details.Show(item, _context, silhouette: !delivered);
            Juice.Pop(_context.Animator, _detailsPanel, 0.04f, 0.25f);
        }

        private void Refresh()
        {
            var session = _context.Session;
            var items = Sorted(session.Catalogue.Items);
            var found = session.Collection.DiscoveredCount;
            var total = items.Count;
            _progressBar.SetInstant(total == 0 ? 0f : (float)found / total);
            _progressLabel.text = $"{found} / {total} delivered";

            var views = _entries.Show(items.Count);
            for (var i = 0; i < items.Count; i++)
                views[i].Fill(items[i], _context, OnEntryClicked);

            Select(_selected != null && items.Contains(_selected) ? _selected : items.FirstOrDefault());
        }

        private void OnEntryClicked(CatalogueEntryView entry)
        {
            _context.Sounds?.Click();
            Select(entry.Item);
            Juice.Pop(_context.Animator, entry.transform, 0.06f, 0.25f);
        }

        /// <summary>Common to epic, then by value, so the collection reads like a ladder.</summary>
        private static List<ItemDefinition> Sorted(IReadOnlyList<ItemDefinition> items) => items
            .Where(item => item != null)
            .OrderBy(item => item.Rarity)
            .ThenBy(item => item.Value)
            .ThenBy(item => item.DisplayName)
            .ToList();
    }
}
