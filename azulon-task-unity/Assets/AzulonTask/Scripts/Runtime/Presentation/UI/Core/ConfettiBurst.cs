using System.Collections.Generic;
using AzulonTask.Feel;
using UnityEngine;
using UnityEngine.UI;

namespace AzulonTask.UI
{
    /// <summary>A burst of UI confetti for big moments (perfect load, upgrade). Pieces are pooled children.</summary>
    public sealed class ConfettiBurst : MonoBehaviour
    {
        [SerializeField] private Image _pieceTemplate;
        [SerializeField, Min(1)] private int _pieces = 70;
        [SerializeField] private float _duration = 1.8f;
        [SerializeField] private float _gravity = -1500f;
        [SerializeField] private Vector2 _speed = new(600f, 1250f);

        private readonly List<Piece> _pool = new();

        private struct Piece
        {
            public RectTransform Rect;
            public Image Image;
            public Vector2 Velocity;
            public float Spin;
        }

        private void Awake()
        {
            // The template is only a source for copies; it must never show on its own.
            if (_pieceTemplate != null)
                _pieceTemplate.gameObject.SetActive(false);
        }

        /// <summary>Fires confetti from a point in this object's local space.</summary>
        public void Burst(UiContext context, Vector2 origin, Color[] palette, int seed = 0)
        {
            EnsurePool();
            var random = new System.Random(seed != 0 ? seed : Time.frameCount + 17);
            for (var i = 0; i < _pool.Count; i++)
            {
                var piece = _pool[i];
                var angle = Mathf.Lerp(30f, 150f, (float)random.NextDouble()) * Mathf.Deg2Rad;
                var speed = Mathf.Lerp(_speed.x, _speed.y, (float)random.NextDouble());
                piece.Velocity = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * speed;
                piece.Spin = Mathf.Lerp(-720f, 720f, (float)random.NextDouble());
                piece.Image.color = palette[random.Next(palette.Length)];
                piece.Rect.anchoredPosition = origin;
                piece.Rect.localScale = new Vector3(1f, Mathf.Lerp(0.5f, 1.4f, (float)random.NextDouble()), 1f);
                piece.Rect.gameObject.SetActive(true);
                _pool[i] = piece;
            }

            context.Animator.Play(_duration, t => Step(origin, t), Ease.Linear, key: (this, "burst"))
                .OnComplete(Hide);
        }

        private void Step(Vector2 origin, float t)
        {
            var time = t * _duration;
            var alpha = t < 0.7f ? 1f : 1f - (t - 0.7f) / 0.3f;
            foreach (var piece in _pool)
            {
                // Air drag keeps the burst wide instead of a thin fountain.
                var drag = 1f - Mathf.Exp(-2.2f * time);
                var position = origin + piece.Velocity * (drag / 2.2f) + 0.5f * _gravity * time * time * Vector2.up;
                piece.Rect.anchoredPosition = position;
                piece.Rect.localRotation = Quaternion.Euler(0f, 0f, piece.Spin * time);
                var color = piece.Image.color;
                color.a = alpha;
                piece.Image.color = color;
            }
        }

        private void Hide()
        {
            foreach (var piece in _pool)
                piece.Rect.gameObject.SetActive(false);
        }

        private void EnsurePool()
        {
            if (_pool.Count > 0 || _pieceTemplate == null)
                return;
            _pieceTemplate.gameObject.SetActive(false);
            for (var i = 0; i < _pieces; i++)
            {
                var image = Instantiate(_pieceTemplate, transform);
                image.raycastTarget = false;
                _pool.Add(new Piece { Rect = image.rectTransform, Image = image });
            }
        }
    }
}
