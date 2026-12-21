using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AzulonTask.UI
{
    /// <summary>One toast: a coloured badge with an icon, a title and a line of detail.</summary>
    public sealed class Toast : MonoBehaviour
    {
        [SerializeField] private CanvasGroup _group;
        [SerializeField] private Image _badge;
        [SerializeField] private Image _icon;
        [SerializeField] private TMP_Text _title;
        [SerializeField] private TMP_Text _subtitle;

        public CanvasGroup Group => _group;

        public void Fill(string title, string subtitle, Color color, Sprite icon)
        {
            _badge.color = color;
            _icon.sprite = icon;
            _icon.enabled = icon != null;
            _icon.preserveAspect = true;
            _title.text = title;
            _title.color = color;
            _subtitle.text = subtitle;
            _subtitle.gameObject.SetActive(!string.IsNullOrEmpty(subtitle));
        }
    }
}
