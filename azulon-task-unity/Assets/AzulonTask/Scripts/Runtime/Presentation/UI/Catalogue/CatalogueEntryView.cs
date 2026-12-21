using System;
using AzulonTask.Items;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AzulonTask.UI
{
    /// <summary>One tile in the catalogue grid. Items not delivered yet keep their info but show the icon as a silhouette.</summary>
    public sealed class CatalogueEntryView : MonoBehaviour
    {
        [SerializeField] private Button _button;
        [SerializeField] private Image _frame;
        [SerializeField] private Image _band;
        [SerializeField] private Image _iconBackground;
        [SerializeField] private Image _icon;
        [SerializeField] private TMP_Text _name;
        [SerializeField] private TMP_Text _rarity;
        [SerializeField] private TMP_Text _value;
        [SerializeField] private TMP_Text _size;
        [SerializeField] private TMP_Text _rules;
        [SerializeField] private TMP_Text _delivered;

        private Action<CatalogueEntryView> _clicked;

        public ItemDefinition Item { get; private set; }

        public void Fill(ItemDefinition item, UiContext context, Action<CatalogueEntryView> clicked)
        {
            Item = item;
            _clicked = clicked;
            _button.onClick.RemoveAllListeners();
            _button.onClick.AddListener(() => _clicked?.Invoke(this));

            var theme = context.Theme;
            var rarity = theme.RarityColor(item.Rarity);
            var count = context.Session.Collection.DeliveredCount(item);
            var delivered = count > 0;

            _band.color = rarity;
            _iconBackground.color = delivered ? Color.Lerp(rarity, Color.white, 0.75f) : theme.PanelSoft;
            _icon.sprite = item.Icon;
            _icon.enabled = item.Icon != null;
            _icon.color = delivered ? Color.white : UiTheme.Silhouette;
            _name.text = item.DisplayName;
            _rarity.text = item.Rarity.ToString().ToUpperInvariant();
            _rarity.color = rarity;
            _value.text = UiFormat.Coins(item.Value);
            _size.text = UiFormat.Size(item.Size);
            _rules.text = item.Rules.Count > 0 ? UiFormat.RuleNames(item.Rules) : " ";
            _delivered.text = delivered
                ? UiFormat.Colored($"Delivered {UiFormat.Times(count)}", theme.Good)
                : UiFormat.Colored("Not delivered yet", theme.Muted);
        }

        public void SetSelected(bool selected, UiTheme theme)
        {
            _frame.color = selected ? Color.Lerp(theme.Accent, Color.white, 0.45f) : Color.white;
        }
    }
}
