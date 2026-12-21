using AzulonTask.Items;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AzulonTask.UI
{
    /// <summary>One item rule: a coloured chip with its name, and its description next to it. Fully data-driven.</summary>
    public sealed class RuleRowView : MonoBehaviour
    {
        [SerializeField] private Image _chip;
        [SerializeField] private Image _icon;
        [SerializeField] private TMP_Text _name;
        [SerializeField] private TMP_Text _description;

        public void Show(ItemRule rule, UiTheme theme)
        {
            _name.text = rule.DisplayName;
            _chip.color = theme.Info;
            if (_icon != null)
            {
                _icon.sprite = rule.Icon;
                _icon.gameObject.SetActive(rule.Icon != null);
            }

            if (_description != null)
            {
                _description.text = rule.Description;
                _description.gameObject.SetActive(!string.IsNullOrEmpty(rule.Description));
            }
        }
    }
}
