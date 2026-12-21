using System;
using System.Collections.Generic;
using AzulonTask.Feel;

namespace AzulonTask.UI
{
    /// <summary>
    /// The UI's own animation clock. Works like <see cref="Tween"/> (and uses the same <see cref="Ease"/> curves),
    /// but the UI root ticks it with unscaled time, and editor tools can tick it by hand to capture any moment.
    /// </summary>
    public sealed class UiAnimator
    {
        private readonly List<UiAnim> _active = new();
        private readonly List<UiAnim> _added = new();

        /// <summary>
        /// Runs <paramref name="step"/> from 0 to 1. A new animation with the same <paramref name="key"/> stops the old one;
        /// a <paramref name="tag"/> only groups animations so <see cref="StopTag"/> can stop them together.
        /// </summary>
        public UiAnim Play(float duration, Action<float> step, Func<float, float> ease = null, float delay = 0f, object key = null, object tag = null)
        {
            if (key != null)
                Stop(key);

            var anim = new UiAnim(duration, step, ease ?? Ease.OutCubic, delay, key, tag);
            _added.Add(anim);
            return anim;
        }

        /// <summary>Calls <paramref name="action"/> after a delay.</summary>
        public UiAnim After(float delay, Action action, object tag = null) => Play(0f, null, Ease.Linear, delay, tag: tag).OnComplete(action);

        public void Stop(object key, bool complete = false) => Kill(anim => Equals(anim.Key, key), complete);

        public void StopTag(object tag, bool complete = false) => Kill(anim => Equals(anim.Tag, tag), complete);

        private void Kill(Predicate<UiAnim> match, bool complete)
        {
            foreach (var anim in _active)
            {
                if (match(anim))
                    anim.Kill(complete);
            }

            foreach (var anim in _added)
            {
                if (match(anim))
                    anim.Kill(complete);
            }
        }

        public void Tick(float deltaTime)
        {
            _active.AddRange(_added);
            _added.Clear();
            for (var i = 0; i < _active.Count; i++)
                _active[i].Tick(deltaTime);
            _active.RemoveAll(anim => anim.IsDone);
        }

        /// <summary>Jumps every running animation to its end (used by tests and screenshot tools).</summary>
        public void CompleteAll(int maxRounds = 50)
        {
            for (var round = 0; round < maxRounds && (_active.Count > 0 || _added.Count > 0); round++)
                Tick(1000f);
        }
    }

    /// <summary>One running UI animation.</summary>
    public sealed class UiAnim
    {
        private readonly float _duration;
        private readonly Action<float> _step;
        private readonly Func<float, float> _ease;
        private float _delay;
        private float _elapsed;
        private Action _completed;

        internal UiAnim(float duration, Action<float> step, Func<float, float> ease, float delay, object key, object tag)
        {
            Tag = tag;
            _duration = Math.Max(0f, duration);
            _step = step;
            _ease = ease;
            _delay = delay;
            Key = key;
        }

        public object Key { get; }
        public object Tag { get; }
        public bool IsDone { get; private set; }

        public UiAnim OnComplete(Action completed)
        {
            _completed += completed;
            return this;
        }

        public void Kill(bool complete = false)
        {
            if (IsDone)
                return;
            IsDone = true;
            if (!complete)
                return;
            _step?.Invoke(_ease(1f));
            _completed?.Invoke();
        }

        internal void Tick(float deltaTime)
        {
            if (IsDone)
                return;

            if (_delay > 0f)
            {
                _delay -= deltaTime;
                if (_delay > 0f)
                    return;
                deltaTime = -_delay;
                _delay = 0f;
            }

            _elapsed += deltaTime;
            var t = _duration <= 0f ? 1f : Math.Min(1f, _elapsed / _duration);
            _step?.Invoke(_ease(t));
            if (t < 1f)
                return;

            IsDone = true;
            _completed?.Invoke();
        }
    }
}
