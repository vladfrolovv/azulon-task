using System;
using System.Collections.Generic;
using UnityEngine;

namespace AzulonTask.Feel
{
    /// <summary>Easing curves for <see cref="Tween"/>.</summary>
    public static class Ease
    {
        public static float Linear(float t) => t;
        public static float OutCubic(float t) => 1f - Mathf.Pow(1f - t, 3f);
        public static float InCubic(float t) => t * t * t;
        public static float InOutCubic(float t) => t < 0.5f ? 4f * t * t * t : 1f - Mathf.Pow(-2f * t + 2f, 3f) / 2f;

        public static float OutBack(float t)
        {
            const float c1 = 1.70158f;
            const float c3 = c1 + 1f;
            return 1f + c3 * Mathf.Pow(t - 1f, 3f) + c1 * Mathf.Pow(t - 1f, 2f);
        }

        public static float OutElastic(float t)
        {
            const float c4 = 2f * Mathf.PI / 3f;
            return t <= 0f ? 0f : t >= 1f ? 1f : Mathf.Pow(2f, -10f * t) * Mathf.Sin((t * 10f - 0.75f) * c4) + 1f;
        }
    }

    /// <summary>
    /// A tiny tween runner (no third-party libraries). Drives a value from 0 to 1 over time and calls back every frame.
    /// <code>Tween.Run(0.3f, t => transform.localScale = Vector3.one * t, Ease.OutBack, owner: this);</code>
    /// A tween stops by itself when its owner is destroyed.
    /// </summary>
    public sealed class Tween
    {
        private static TweenRunner _runner;

        private readonly float _duration;
        private readonly Action<float> _step;
        private readonly Func<float, float> _ease;
        private readonly UnityEngine.Object _owner;
        private readonly bool _hasOwner;
        private readonly bool _unscaled;
        private float _elapsed;
        private float _delay;
        private Action _completed;

        private Tween(float duration, Action<float> step, Func<float, float> ease, UnityEngine.Object owner, bool unscaled)
        {
            _duration = Mathf.Max(0.0001f, duration);
            _step = step;
            _ease = ease ?? Ease.OutCubic;
            _owner = owner;
            _hasOwner = owner != null;
            _unscaled = unscaled;
        }

        public bool IsDone { get; private set; }

        public static Tween Run(float duration, Action<float> step, Func<float, float> ease = null, UnityEngine.Object owner = null, bool unscaledTime = false)
        {
            var tween = new Tween(duration, step, ease, owner, unscaledTime);
            Runner.Add(tween);
            return tween;
        }

        public Tween Delay(float seconds)
        {
            _delay = seconds;
            return this;
        }

        public Tween OnComplete(Action completed)
        {
            _completed += completed;
            return this;
        }

        /// <summary>Stops the tween. With <paramref name="complete"/>, jumps to the end first.</summary>
        public void Kill(bool complete = false)
        {
            if (IsDone)
                return;
            if (complete)
            {
                _step(1f);
                _completed?.Invoke();
            }

            IsDone = true;
        }

        private static TweenRunner Runner
        {
            get
            {
                if (_runner == null)
                {
                    var host = new GameObject("[Tweens]") { hideFlags = HideFlags.HideAndDontSave };
                    if (Application.isPlaying)
                        UnityEngine.Object.DontDestroyOnLoad(host);
                    _runner = host.AddComponent<TweenRunner>();
                }

                return _runner;
            }
        }

        internal bool Tick()
        {
            if (IsDone)
                return false;
            if (_hasOwner && _owner == null)
            {
                IsDone = true;
                return false;
            }

            var dt = _unscaled ? Time.unscaledDeltaTime : Time.deltaTime;
            if (_delay > 0f)
            {
                _delay -= dt;
                return true;
            }

            _elapsed += dt;
            var t = Mathf.Clamp01(_elapsed / _duration);
            _step(_ease(t));
            if (t < 1f)
                return true;

            IsDone = true;
            _completed?.Invoke();
            return false;
        }

        private sealed class TweenRunner : MonoBehaviour
        {
            private readonly List<Tween> _active = new();
            private readonly List<Tween> _added = new();

            public void Add(Tween tween) => _added.Add(tween);

            private void Update()
            {
                _active.AddRange(_added);
                _added.Clear();
                _active.RemoveAll(tween => !tween.Tick());
            }
        }
    }
}
