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

        // Every part owns its own slab of space, so no two parts overlap and no two faces that look the same way share
        // a plane (that is what made the old box z-fight). Side walls run between the corner posts; the front wall and
        // the tailgate run between the side walls; the floor boards lie under the inner area only.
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
            // The rear wheels rise above the flatbed, so only a thin base is as wide as the box; below it a narrow
            // subframe between the wheels reaches down to the bed. A full-width block would swallow the tyre tops.
            var baseHeight = Mathf.Clamp(_baseHeight, 0.01f, Mathf.Max(0.01f, _floorThickness - boards));
            Place(_base, new Vector3(0f, -boards - baseHeight * 0.5f, midZ), new Vector3(w + 2f * t - 0.04f, baseHeight, outerDepth - 0.04f));
            var subframeTop = boards + baseHeight;
            var subframeHeight = Mathf.Max(0.01f, _floorThickness - subframeTop);
            Place(_subframe, new Vector3(0f, -subframeTop - subframeHeight * 0.5f, midZ), new Vector3(Mathf.Min(_subframeWidth, w), subframeHeight, outerDepth - 0.08f));

            // Side walls reach down past the boards to the base, and stop at the posts.
            var sideHeight = h + boards;
            Place(_wallLeft, new Vector3(-(w + t) * 0.5f, (h - boards) * 0.5f, innerMidZ), new Vector3(t, sideHeight, d));
            Place(_wallRight, new Vector3((w + t) * 0.5f, (h - boards) * 0.5f, innerMidZ), new Vector3(t, sideHeight, d));
            Place(_wallFront, new Vector3(0f, h * 0.5f, -t * 0.5f), new Vector3(w, h, t));

            // Hinged at the outer bottom edge: folded down, it lies just behind the floor and between the rear posts.
            if (_tailgateHinge)
                _tailgateHinge.localPosition = new Vector3(0f, 0f, -outerDepth);
            Place(_tailgate, new Vector3(0f, h * 0.5f, t * 0.5f), new Vector3(w, h, t));

            // Lid hinged at the outer front top edge with nothing in front of the hinge, so it never dips into the
            // front wall when it swings open. It overhangs the posts on the sides and at the back.
            if (_lidHinge)
                _lidHinge.localPosition = new Vector3(0f, h, 0f);
            const float lidThickness = 0.06f;
            const float lidLip = 0.02f;
            var lidHalfWidth = w * 0.5f + post + lidLip;
            var lidDepth = outerDepth + proud + lidLip;
            Place(_lid, new Vector3(0f, lidThickness * 0.5f, -lidDepth * 0.5f), new Vector3(lidHalfWidth * 2f, lidThickness, lidDepth));
            // The lining hangs just under the lid (touching it, never inside it) and fits inside the walls.
            const float lining = 0.012f;
            Place(_lidLining, new Vector3(0f, -lining * 0.5f, innerMidZ), new Vector3(w - 0.02f, lining, d - 0.02f));

            // Corner posts fill the corners outside the inner volume and stand a little proud of the walls.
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

            // Stripes lie on the side walls' outer faces, between the posts.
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
