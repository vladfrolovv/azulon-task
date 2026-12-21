using System;
using AzulonTask.Feel;
using TMPro;
using UnityEngine;

namespace AzulonTask.UI
{
    /// <summary>A number label that counts up or down to a new value, ticking and popping as it goes.</summary>
    public sealed class CountUpLabel : MonoBehaviour
    {
        [SerializeField] private TMP_Text _label;
        [SerializeField] private string _format = "{0}";
        [SerializeField, Tooltip("Play a tick sound for every change of the shown number.")]
        private bool _tickSound = true;

        private UiContext _context;
        private int _shown;

        public int Value { get; private set; }
        public TMP_Text Label => _label;

        public void Bind(UiContext context) => _context = context;

        public void SetInstant(int value)
        {
            _context?.Animator.Stop((this, "count"));
            Value = value;
            Show(value);
        }

        /// <summary>Counts from the shown number to <paramref name="target"/>. Calls <paramref name="done"/> when it lands.</summary>
        public UiAnim CountTo(int target, float duration = 0.6f, float delay = 0f, Action done = null)
        {
            Value = target;
            if (_context == null)
            {
                Show(target);
                done?.Invoke();
                return null;
            }

            var from = _shown;
            var anim = _context.Animator.Play(duration, t =>
            {
                var next = Mathf.RoundToInt(Mathf.Lerp(from, target, t));
                if (next == _shown)
                    return;
                Show(next);
                if (_tickSound)
                    _context.Sounds?.Tick(t);
            }, Ease.OutCubic, delay, (this, "count"));
            anim.OnComplete(() =>
            {
                Show(target);
                done?.Invoke();
            });
            return anim;
        }

        private void Show(int value)
        {
            _shown = value;
            if (_label != null)
                _label.text = string.Format(_format, UiFormat.Coins(value));
        }
    }
}
