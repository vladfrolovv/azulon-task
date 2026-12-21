using System.Collections.Generic;
using UnityEngine;

namespace AzulonTask.UI
{
    /// <summary>
    /// Copies of a hidden template child, reused between refreshes. Lists (loaded items, receipt lines,
    /// catalogue entries) ask for N views and fill them; extra copies are hidden, not destroyed.
    /// </summary>
    public sealed class ViewPool<T> where T : Component
    {
        private readonly T _template;
        private readonly List<T> _views = new();

        public ViewPool(T template)
        {
            _template = template;
            _template.gameObject.SetActive(false);
        }

        public IReadOnlyList<T> Views => _views;

        /// <summary>Makes exactly <paramref name="count"/> views active, in order, and returns them.</summary>
        public IReadOnlyList<T> Show(int count)
        {
            while (_views.Count < count)
                _views.Add(Object.Instantiate(_template, _template.transform.parent));

            for (var i = 0; i < _views.Count; i++)
            {
                var active = i < count;
                _views[i].gameObject.SetActive(active);
                if (active)
                    _views[i].transform.SetSiblingIndex(_template.transform.GetSiblingIndex() + 1 + i);
            }

            return _views;
        }
    }
}
