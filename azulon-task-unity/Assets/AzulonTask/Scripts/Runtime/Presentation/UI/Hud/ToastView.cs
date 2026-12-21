using System.Collections.Generic;
using UnityEngine;

namespace AzulonTask.UI
{
    /// <summary>Short messages at the top of the screen: refusals, discoveries, upgrades. Several in a row are staggered.</summary>
    public sealed class ToastView : MonoBehaviour
    {
        [SerializeField] private Toast _template;
        [SerializeField, Min(0.5f)] private float _lifetime = 2.4f;
        [SerializeField, Min(0f)] private float _stagger = 0.35f;
        [SerializeField, Min(1)] private int _maxVisible = 4;

        private readonly List<Toast> _live = new();
        private UiContext _context;
        private float _queueFreeAt;
        private float _clock;

        public void Bind(UiContext context)
        {
            _context = context;
            _template.gameObject.SetActive(false);
        }

        /// <summary>Advances the queue clock; called by the UI root every frame.</summary>
        public void Tick(float deltaTime) => _clock += deltaTime;

        public void Show(string title, string subtitle, Color color, Sprite icon, bool error = false)
        {
            var delay = Mathf.Max(0f, _queueFreeAt - _clock);
            _queueFreeAt = _clock + delay + _stagger;
            _context.Animator.After(delay, () => Spawn(title, subtitle, color, icon, error));
        }

        private void Spawn(string title, string subtitle, Color color, Sprite icon, bool error)
        {
            _live.RemoveAll(live => live == null);
            while (_live.Count >= _maxVisible)
            {
                UiObjects.Destroy(_live[0].gameObject);
                _live.RemoveAt(0);
            }

            var toast = Instantiate(_template, _template.transform.parent);
            _live.Add(toast);
            toast.gameObject.SetActive(true);
            toast.Fill(title, subtitle, color, icon);
            var rect = (RectTransform)toast.transform;
            var group = toast.Group;
            group.alpha = 0f;

            if (error)
                _context.Sounds?.Error();
            else
                _context.Sounds?.Pop(1.2f);

            Juice.Fade(_context.Animator, group, 1f, 0.15f);
            Juice.Appear(_context.Animator, rect, 0.35f);
            _context.Animator.After(_lifetime, () =>
            {
                if (toast == null)
                    return;
                Juice.Fade(_context.Animator, group, 0f, 0.4f).OnComplete(() =>
                {
                    _live.Remove(toast);
                    UiObjects.Destroy(toast.gameObject);
                });
            });
        }
    }
}
