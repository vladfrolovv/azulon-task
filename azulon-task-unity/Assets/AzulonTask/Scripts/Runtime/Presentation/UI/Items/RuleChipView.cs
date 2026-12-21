using AzulonTask.Items;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AzulonTask.UI
{
    /// <summary>One rule as a small chip: its icon and name. Fully data-driven.</summary>
    public sealed class RuleChipView : MonoBehaviour
    {
        [SerializeField] private Image _chip;
        [SerializeField] private Image _icon;
        [SerializeField] private TMP_Text _name;

        public void Show(ItemRule rule, UiTheme theme)
        {
            _chip.color = theme.Info;
            _name.text = rule.DisplayName;
            _icon.sprite = rule.Icon;
            _icon.gameObject.SetActive(rule.Icon != null);
        }
    }
}
