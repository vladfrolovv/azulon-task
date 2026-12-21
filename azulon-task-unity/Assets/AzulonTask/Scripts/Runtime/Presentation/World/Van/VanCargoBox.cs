using System;
using AzulonTask.Feel;
using UnityEngine;

namespace AzulonTask.World
{
    /// <summary>
    /// The cargo box on the van's flatbed: thin walls, a roof lid hinged at the front and a tailgate hinged at the
    /// bottom. Lays its parts out around an inner volume that matches the cargo grid, so the grid always fits exactly.
    /// The root sits on the bed at the front wall's outer face; the box grows backwards from there.
    /// </summary>
    public sealed class VanCargoBox : MonoBehaviour
    {
        [Header("Parts (built by the van prefab builder)")]
        [SerializeField] private Transform _origin;
        [SerializeField] private Transform _floor;
        [SerializeField, Tooltip("Dark base under the floor that fills the gap down to the flatbed.")]
        private Transform _base;
        [SerializeField] private Transform _wallLeft;
        [SerializeField] private Transform _wallRight;
        [SerializeField] private Transform _wallFront;
        [SerializeField] private Transform _tailgateHinge;
        [SerializeField] private Transform _tailgate;
        [SerializeField] private Transform _lidHinge;
        [SerializeField] private Transform _lid;
        [SerializeField, Tooltip("Light inner panel under the lid; it is what the camera sees when the lid stands open.")]
        private Transform _lidLining;
        [SerializeField] private Transform[] _posts = Array.Empty<Transform>();
        [SerializeField] private Transform[] _stripes = Array.Empty<Transform>();

        [Header("Shape")]
        [SerializeField, Min(0.01f)] private float _wallThickness = 0.06f;
        [SerializeField, Min(0.01f)] private float _floorThickness = 0.1f;
        [SerializeField, Min(0.01f)] private float _postSize = 0.1f;
        [SerializeField, Tooltip("Degrees the lid swings up when fully open.")]
        private float _lidOpenAngle = 108f;
        [SerializeField, Tooltip("Degrees the tailgate folds down when open. 0 keeps it shut.")]
        private float _tailgateOpenAngle;

        private Vector3 _innerSize = new(1.5f, 1f, 2f);
        private float _openness;
        private Tween _lidTween;
        private Tween _growTween;

        /// <summary>Inner size of the box in world units (x width, y height, z depth).</summary>
        public Vector3 InnerSize => _innerSize;

        /// <summary>0 = closed, 1 = open. Values past 1 overshoot.</summary>
        public float Openness => _openness;

        /// <summary>The bottom-left-back inner corner; the cargo grid starts here.</summary>
        public Transform Origin => _origin;

        /// <summary>Centre of the inner volume in world space.</summary>
        public Vector3 InnerCenter => _origin.TransformPoint(_innerSize * 0.5f);

        /// <summary>Snaps the box to a cargo size at once, stopping any grow animation.</summary>
        public void SetCells(Vector3Int cells, float cellSize)
        {
            _growTween?.Kill();
            SetInnerSize((Vector3)cells * cellSize);
        }

        public void SetInnerSize(Vector3 size)
        {
            _innerSize = Vector3.Max(size, Vector3.one * 0.1f);
            Layout();
        }

        public void SetOpenness(float openness)
        {
            _openness = openness;
            if (_lidHinge)
                _lidHinge.localRotation = Quaternion.Euler(openness * _lidOpenAngle, 0f, 0f);
            if (_tailgateHinge)
                _tailgateHinge.localRotation = Quaternion.Euler(-Mathf.Clamp01(openness) * _tailgateOpenAngle, 0f, 0f);
        }

        /// <summary>Swings the lid open with a little overshoot.</summary>
        public Tween Open(float duration)
        {
            var from = _openness;
            _lidTween?.Kill();
            _lidTween = Tween.Run(duration, t => SetOpenness(Mathf.LerpUnclamped(from, 1f, t)), Ease.OutBack, this);
            return _lidTween;
        }

        /// <summary>Drops the lid shut; it lands with a bounce.</summary>
        public Tween Close(float duration)
        {
            var from = _openness;
            _lidTween?.Kill();
            _lidTween = Tween.Run(duration, t => SetOpenness(Mathf.LerpUnclamped(from, 0f, t)), WorldEase.OutBounce, this);
            return _lidTween;
        }

        /// <summary>Grows (or shrinks) the box to a new inner size with a springy overshoot.</summary>
        public Tween GrowTo(Vector3 size, float duration)
        {
            var from = _innerSize;
            _growTween?.Kill();
            _growTween = Tween.Run(duration, t => SetInnerSize(Vector3.LerpUnclamped(from, size, t)), Ease.OutBack, this);
            return _growTween;
        }

        private void Layout()
        {
            var w = _innerSize.x;
            var h = _innerSize.y;
            var d = _innerSize.z;
            var t = _wallThickness;
            var outerDepth = d + 2f * t;
            var midZ = -outerDepth * 0.5f;

            if (_origin)
                _origin.localPosition = new Vector3(-w * 0.5f, 0f, -t - d);

            const float boards = 0.05f;
            Place(_floor, new Vector3(0f, -boards * 0.5f, midZ), new Vector3(w + 2f * t, boards, outerDepth));
            var baseHeight = Mathf.Max(0.01f, _floorThickness - boards);
            Place(_base, new Vector3(0f, -boards - baseHeight * 0.5f, midZ), new Vector3(w + 2f * t - 0.04f, baseHeight, outerDepth - 0.04f));
            Place(_wallLeft, new Vector3(-(w + t) * 0.5f, h * 0.5f, midZ), new Vector3(t, h, outerDepth));
            Place(_wallRight, new Vector3((w + t) * 0.5f, h * 0.5f, midZ), new Vector3(t, h, outerDepth));
            Place(_wallFront, new Vector3(0f, h * 0.5f, -t * 0.5f), new Vector3(w, h, t));

            if (_tailgateHinge)
                _tailgateHinge.localPosition = new Vector3(0f, 0f, -outerDepth);
            Place(_tailgate, new Vector3(0f, h * 0.5f, t * 0.5f), new Vector3(w, h, t));

            if (_lidHinge)
                _lidHinge.localPosition = new Vector3(0f, h, 0f);
            const float lidThickness = 0.06f;
            const float lidLip = 0.03f;
            Place(_lid, new Vector3(0f, lidThickness * 0.5f, midZ), new Vector3(w + 2f * (t + lidLip), lidThickness, outerDepth + 2f * lidLip));
            Place(_lidLining, new Vector3(0f, -0.005f, midZ), new Vector3(w - 0.02f, 0.02f, d - 0.02f));

            var postHeight = h + _floorThickness;
            var postX = (w + t) * 0.5f;
            var postZ = new[] { -t * 0.5f, -outerDepth + t * 0.5f };
            for (var i = 0; i < _posts.Length; i++)
            {
                var side = i % 2 == 0 ? -1f : 1f;
                var z = postZ[(i / 2) % 2];
                Place(_posts[i], new Vector3(side * postX, postHeight * 0.5f - _floorThickness, z), new Vector3(_postSize, postHeight, _postSize));
            }

            const float stripeHeight = 0.12f;
            for (var i = 0; i < _stripes.Length; i++)
            {
                var side = i % 2 == 0 ? -1f : 1f;
                Place(_stripes[i], new Vector3(side * (postX + t * 0.5f + 0.006f), h * 0.32f, midZ), new Vector3(0.012f, stripeHeight, outerDepth - _postSize));
            }

            SetOpenness(_openness);
        }

        private static void Place(Transform part, Vector3 localPosition, Vector3 localScale)
        {
            if (!part)
                return;
            part.localPosition = localPosition;
            part.localScale = localScale;
        }
    }
}
