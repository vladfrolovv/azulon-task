using System;
using AzulonTask.Feel;
using UnityEngine;

namespace AzulonTask.World
{
    public sealed class VanCargoBoxView : MonoBehaviour
    {
        [Header("Parts (built by the van prefab builder)")]
        [SerializeField] private Transform _origin;
        [SerializeField] private Transform _floor;
        [SerializeField, Tooltip("Thin dark base right under the floor boards, as wide as the box.")]
        private Transform _base;
        [SerializeField, Tooltip("Narrow dark beam under the base, between the rear wheels, down to the flatbed.")]
        private Transform _subframe;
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
        [SerializeField, Min(0.01f), Tooltip("Height of the wide base under the boards. Keep its bottom above the wheel tops.")]
        private float _baseHeight = 0.06f;
        [SerializeField, Min(0.01f), Tooltip("Width of the subframe. Keep it narrower than the gap between the rear wheels.")]
        private float _subframeWidth = 0.86f;
        [SerializeField, Tooltip("Degrees the lid swings up when fully open.")]
        private float _lidOpenAngle = 108f;
        [SerializeField, Tooltip("Degrees the tailgate folds down when open. 0 keeps it shut.")]
        private float _tailgateOpenAngle;

        private Vector3 _innerSize = new(1.5f, 1f, 2f);
        private float _openness;
        private Tween _lidTween;
        private Tween _growTween;

        public Vector3 InnerSize => _innerSize;

        public float Openness => _openness;

        public Transform Origin => _origin;

        public Vector3 InnerCenter => _origin.TransformPoint(_innerSize * 0.5f);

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

        public Tween Open(float duration)
        {
            var from = _openness;
            _lidTween?.Kill();
            _lidTween = Tween.Run(duration, t => SetOpenness(Mathf.LerpUnclamped(from, 1f, t)), Ease.OutBack, this);
            return _lidTween;
        }

        public Tween Close(float duration)
        {
            var from = _openness;
            _lidTween?.Kill();
            _lidTween = Tween.Run(duration, t => SetOpenness(Mathf.LerpUnclamped(from, 0f, t)), WorldEase.OutBounce, this);
            return _lidTween;
        }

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
            var post = Mathf.Max(_postSize, t + 0.01f);
            var proud = post - t;
            var outerDepth = d + 2f * t;
            var midZ = -outerDepth * 0.5f;
            var innerMidZ = -t - d * 0.5f;

            if (_origin)
                _origin.localPosition = new Vector3(-w * 0.5f, 0f, -t - d);

            const float boards = 0.05f;
            Place(_floor, new Vector3(0f, -boards * 0.5f, midZ), new Vector3(w, boards, outerDepth));
            var baseHeight = Mathf.Clamp(_baseHeight, 0.01f, Mathf.Max(0.01f, _floorThickness - boards));
            Place(_base, new Vector3(0f, -boards - baseHeight * 0.5f, midZ), new Vector3(w + 2f * t - 0.04f, baseHeight, outerDepth - 0.04f));
            var subframeTop = boards + baseHeight;
            var subframeHeight = Mathf.Max(0.01f, _floorThickness - subframeTop);
            Place(_subframe, new Vector3(0f, -subframeTop - subframeHeight * 0.5f, midZ), new Vector3(Mathf.Min(_subframeWidth, w), subframeHeight, outerDepth - 0.08f));

            var sideHeight = h + boards;
            Place(_wallLeft, new Vector3(-(w + t) * 0.5f, (h - boards) * 0.5f, innerMidZ), new Vector3(t, sideHeight, d));
            Place(_wallRight, new Vector3((w + t) * 0.5f, (h - boards) * 0.5f, innerMidZ), new Vector3(t, sideHeight, d));
            Place(_wallFront, new Vector3(0f, h * 0.5f, -t * 0.5f), new Vector3(w, h, t));

            if (_tailgateHinge)
                _tailgateHinge.localPosition = new Vector3(0f, 0f, -outerDepth);
            Place(_tailgate, new Vector3(0f, h * 0.5f, t * 0.5f), new Vector3(w, h, t));

            if (_lidHinge)
                _lidHinge.localPosition = new Vector3(0f, h, 0f);
            const float lidThickness = 0.06f;
            const float lidLip = 0.02f;
            var lidHalfWidth = w * 0.5f + post + lidLip;
            var lidDepth = outerDepth + proud + lidLip;
            Place(_lid, new Vector3(0f, lidThickness * 0.5f, -lidDepth * 0.5f), new Vector3(lidHalfWidth * 2f, lidThickness, lidDepth));
            const float lining = 0.012f;
            Place(_lidLining, new Vector3(0f, -lining * 0.5f, innerMidZ), new Vector3(w - 0.02f, lining, d - 0.02f));

            var postHeight = h + _floorThickness;
            var postX = w * 0.5f + post * 0.5f;
            var frontZ = -t * 0.5f;
            var rearDepth = t + proud;
            var rearZ = -outerDepth - proud + rearDepth * 0.5f;
            for (var i = 0; i < _posts.Length; i++)
            {
                var side = i % 2 == 0 ? -1f : 1f;
                var front = (i / 2) % 2 == 0;
                Place(_posts[i], new Vector3(side * postX, postHeight * 0.5f - _floorThickness, front ? frontZ : rearZ),
                    new Vector3(post, postHeight, front ? t : rearDepth));
            }

            const float stripeHeight = 0.12f;
            const float stripeThickness = 0.012f;
            for (var i = 0; i < _stripes.Length; i++)
            {
                var side = i % 2 == 0 ? -1f : 1f;
                Place(_stripes[i], new Vector3(side * (w * 0.5f + t + stripeThickness * 0.5f), h * 0.32f, innerMidZ),
                    new Vector3(stripeThickness, stripeHeight, d));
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
