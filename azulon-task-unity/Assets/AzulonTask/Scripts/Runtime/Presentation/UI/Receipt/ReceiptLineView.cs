using AzulonTask.Economy;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AzulonTask.UI
{
    /// <summary>One receipt line: icon, name, rule notes, NEW badge, base value and the final pay.</summary>
    public sealed class ReceiptLineView : MonoBehaviour
    {
        [SerializeField] private Image _iconBackground;
        [SerializeField] private Image _icon;
        [SerializeField] private TMP_Text _name;
        [SerializeField] private TMP_Text _notes;
        [SerializeField] private GameObject _newBadge;
        [SerializeField] private TMP_Text _baseValue;
        [SerializeField] private TMP_Text _total;

        public void Fill(ReceiptLine line, UiTheme theme, float firstDeliveryBonus)
        {
            var item = line.Definition;
            _iconBackground.color = Color.Lerp(theme.RarityColor(item.Rarity), Color.white, 0.7f);
            _icon.sprite = item.Icon;
            _icon.enabled = item.Icon != null;
            _name.text = item.DisplayName;
            _notes.text = UiFormat.Notes(line, theme, firstDeliveryBonus);
            _notes.gameObject.SetActive(!string.IsNullOrEmpty(_notes.text));
            _newBadge.SetActive(line.IsFirstDelivery);

            var changed = line.Total != line.BaseValue;
            _baseValue.text = changed ? $"<s>{UiFormat.Coins(line.BaseValue)}</s>" : string.Empty;
            var color = line.Total > line.BaseValue ? theme.Good : line.Total < line.BaseValue ? theme.Bad : theme.Ink;
            _total.text = UiFormat.Colored(UiFormat.Coins(line.Total), color);
        }
    }
}
