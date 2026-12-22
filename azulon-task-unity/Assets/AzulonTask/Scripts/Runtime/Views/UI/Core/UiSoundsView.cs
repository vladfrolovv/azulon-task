using UnityEngine;

namespace AzulonTask.UI
{
    [RequireComponent(typeof(AudioSource))]
    public sealed class UiSoundsView : MonoBehaviour
    {
        [SerializeField] private AudioSource _source;
        [SerializeField] private AudioClip _click;
        [SerializeField] private AudioClip _tick;
        [SerializeField] private AudioClip _pop;
        [SerializeField] private AudioClip _success;
        [SerializeField] private AudioClip _error;
        [SerializeField, Range(0f, 1f)] private float _volume = 0.7f;
        [SerializeField, Min(0f), Tooltip("Ticks closer together than this are skipped, so a fast count-up does not buzz.")]
        private float _minTickGap = 0.045f;

        private float _lastTickTime = -1f;

        public void Click() => Play(_click, 1f);
        public void Pop(float pitch = 1f) => Play(_pop, pitch);
        public void Success() => Play(_success, 1f);
        public void Error() => Play(_error, 0.9f);

        public void Tick(float progress = 0f)
        {
            var now = Time.unscaledTime;
            if (now - _lastTickTime < _minTickGap)
                return;
            _lastTickTime = now;
            Play(_tick, 0.9f + 0.5f * Mathf.Clamp01(progress), 0.5f);
        }

        private void Play(AudioClip clip, float pitch, float volumeScale = 1f)
        {
            if (clip == null || _source == null || !Application.isPlaying)
                return;
            _source.pitch = pitch;
            _source.PlayOneShot(clip, _volume * volumeScale);
        }
    }
}
