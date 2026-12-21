using AzulonTask.Items;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AzulonTask.UI
{
    /// <summary>
    /// Everything about one item: icon, name, rarity, description, value, size, rules and how often it was delivered.
    /// Used by the hover card and by the catalogue's detail panel.
    /// </summary>
    public sealed class ItemDetailsView : MonoBehaviour
    {
        [SerializeField] private Image _iconBackground;
        [SerializeField] private Image _icon;
        [SerializeField] private TMP_Text _name;
        [SerializeField] private Image _rarityChip;
        [SerializeField] private TMP_Text _rarity;
        [SerializeField] private GameObject _newBadge;
        [SerializeField] private TMP_Text _description;
        [SerializeField] private TMP_Text _value;
        [SerializeField] private TMP_Text _size;
        [SerializeField] private RuleRowView _ruleTemplate;
        [SerializeField] private GameObject _rulesHeader;
        [SerializeField] private TMP_Text _delivered;

        private ViewPool<RuleRowView> _rules;

        /// <param name="silhouette">Show the icon as a dark shape (catalogue entries not delivered yet).</param>
        public void Show(ItemDefinition item, UiContext context, bool silhouette = false)
        {
            var theme = context.Theme;
            var rarityColor = theme.RarityColor(item.Rarity);
            var deliveredCount = context.Session.Collection.DeliveredCount(item);
            var discovered = deliveredCount > 0;

            _icon.sprite = item.Icon;
            _icon.enabled = item.Icon != null;
            _icon.color = silhouette ? UiTheme.Silhouette : Color.white;
            _iconBackground.color = Color.Lerp(rarityColor, Color.white, 0.72f);
            _name.text = item.DisplayName;
            _rarity.text = item.Rarity.ToString().ToUpperInvariant();
            _rarityChip.color = rarityColor;
            _newBadge.SetActive(!discovered);
            _description.text = string.IsNullOrEmpty(item.Description) ? "No description yet." : item.Description;
            _value.text = UiFormat.Coins(item.Value);
            _size.text = $"{UiFormat.Size(item.Size)}  <size=75%>{UiFormat.Colored(UiFormat.Cells(item.CellCount), theme.Muted)}</size>";
            _delivered.text = discovered
                ? $"Delivered {UiFormat.Colored(UiFormat.Times(deliveredCount), theme.Good)}"
                : UiFormat.Colored("Not delivered yet", theme.Muted);

            _rules ??= new ViewPool<RuleRowView>(_ruleTemplate);
            var rows = _rules.Show(item.Rules.Count);
            for (var i = 0; i < item.Rules.Count; i++)
                rows[i].Show(item.Rules[i], theme);
            if (_rulesHeader != null)
                _rulesHeader.SetActive(item.Rules.Count > 0);
        }
    }
}
