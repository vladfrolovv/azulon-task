using AzulonTask.Economy;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AzulonTask.UI
{
    /// <summary>One loaded item in the packing panel: icon, name, rule notes and what it pays right now.</summary>
    public sealed class LoadedItemRow : MonoBehaviour
    {
        [SerializeField] private Image _rarityStrip;
        [SerializeField] private Image _iconBackground;
        [SerializeField] private Image _icon;
        [SerializeField] private TMP_Text _name;
        [SerializeField] private TMP_Text _notes;
        [SerializeField] private TMP_Text _pay;

        public void Fill(ReceiptLine line, UiTheme theme, float firstDeliveryBonus)
        {
            var item = line.Definition;
            var rarity = theme.RarityColor(item.Rarity);
            _rarityStrip.color = rarity;
            _iconBackground.color = Color.Lerp(rarity, Color.white, 0.75f);
            _icon.sprite = item.Icon;
            _icon.enabled = item.Icon != null;
            _name.text = item.DisplayName;
            var notes = UiFormat.Notes(line, theme, firstDeliveryBonus);
            _notes.text = string.IsNullOrEmpty(notes) ? UiFormat.Colored(UiFormat.Cells(item.CellCount), theme.Muted) : notes;

            var payColor = line.Total > line.BaseValue ? theme.Good : line.Total < line.BaseValue ? theme.Bad : theme.Ink;
            _pay.text = UiFormat.Colored(UiFormat.Coins(line.Total), payColor);
        }
    }
}
