using AzulonTask.Feel;
using TMPro;
using UnityEngine;

namespace AzulonTask.Packing
{
    /// <summary>
    /// A short text on a solid pill over the van ("Too heavy to stack"), always facing the camera.
    /// It keeps the same size on screen at any distance and never leaves the screen.
    /// Without TextMesh Pro's essential resources it stays silent instead of breaking the interaction.
    /// </summary>
    public sealed class PlacementLabel
    {
        // Sizes are fractions of the screen height.
        private const float LetterSize = 0.031f;
        private const float PaddingX = 0.026f;
        private const float PaddingY = 0.012f;
        private const float ScreenMargin = 0.02f;
        /// <summary>The pill's fade at its edge, as a part of its radius: about one pixel, so it looks sharp but not jagged.</summary>
        private const float EdgeSoftness = 0.05f;

        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int SoftnessId = Shader.PropertyToID("_Softness");
        private static readonly int ZTestModeId = Shader.PropertyToID("unity_GUIZTestMode");
        private readonly GameObject _root;
        private readonly Transform _body;
        private readonly TextMeshPro _text;
        private readonly Billboard _billboard;
        private readonly LineMesh _builder = new();
        private readonly MeshFilter _pill;
        private readonly MeshRenderer _pillRenderer;
        private readonly MaterialPropertyBlock _pillLook = new();
        private Vector2 _size;
        private float _hideAt = float.PositiveInfinity;
        private string _shown;

        public PlacementLabel(Transform parent, Material backdrop)
        {
            _root = new GameObject("Placement Label");
            _root.transform.SetParent(parent, false);
            if (Resources.Load<TMP_Settings>("TMP Settings") == null || TMP_Settings.defaultFontAsset == null)
            {
                _root.SetActive(false);
                Debug.LogWarning("Packing labels are off: import TMP Essential Resources (Window > TextMeshPro).");
                return;
            }

            _billboard = _root.AddComponent<Billboard>();
            _body = new GameObject("Body").transform;
            _body.SetParent(_root.transform, false);
            _pill = LineMesh.CreateHost("Pill", _body, backdrop);
            _pillRenderer = _pill.GetComponent<MeshRenderer>();
            _text = new GameObject("Text").AddComponent<TextMeshPro>();
            _text.transform.SetParent(_body, false);
            _text.font = TMP_Settings.defaultFontAsset;
            _text.alignment = TextAlignmentOptions.Center;
            _text.fontSize = LetterSize * 10f; // a world-space font size of 10 is one unit
            _text.fontStyle = FontStyles.Bold;
            _text.textWrappingMode = TextWrappingModes.NoWrap;
            _text.color = Color.white;
            _root.SetActive(false);
        }

        public Camera Camera
        {
            set
            {
                if (_billboard != null)
                    _billboard.Camera = value;
            }
        }

        /// <summary>The font of the text; TextMesh Pro's default font when not set.</summary>
        public TMP_FontAsset Font
        {
            set
            {
                if (_text != null && value != null)
                    _text.font = value;
            }
        }

        /// <summary>Shows the text until <see cref="Hide"/>.</summary>
        public void Show(string text, Vector3 position, Color color)
        {
            if (_text == null)
                return;
            Display(text, position, color);
            _hideAt = float.PositiveInfinity;
        }

        /// <summary>Shows the text for a moment.</summary>
        public void Flash(string text, Vector3 position, Color color, float now, float seconds = 1.4f)
        {
            if (_text == null)
                return;
            _shown = null;
            Display(text, position, color);
            _hideAt = now + seconds;
        }

        public void Hide()
        {
            _root.SetActive(false);
            _shown = null;
        }

        public void Tick(float now)
        {
            if (now >= _hideAt)
            {
                Hide();
                _hideAt = float.PositiveInfinity;
            }
        }

        private void Display(string text, Vector3 position, Color color)
        {
            if (_shown == text && _root.activeSelf)
            {
                Place(position);
                return;
            }

            _shown = text;
            _root.SetActive(true);
            _text.text = text;
            // Draw over the furniture, after the pill: the reason must never hide behind a sofa.
            _text.fontMaterial.SetFloat(ZTestModeId, (float)UnityEngine.Rendering.CompareFunction.Always);
            _text.fontMaterial.renderQueue = 3110;

            _size = _text.GetPreferredValues(text) + 2f * new Vector2(PaddingX, PaddingY);
            _builder.Pill(_size.x, _size.y, Color.white);
            _pill.sharedMesh = _builder.Build(_pill.sharedMesh);
            _pillLook.SetColor(ColorId, color);
            _pillLook.SetFloat(SoftnessId, EdgeSoftness);
            _pillRenderer.SetPropertyBlock(_pillLook);
            Place(position);
            _billboard.Face();
            Tween.Run(0.25f, t => _body.localScale = Vector3.one * Mathf.LerpUnclamped(0.6f, 1f, t), Ease.OutBack, _root);
        }

        /// <summary>Puts the label at the position, or as close to it as the screen edges allow.</summary>
        private void Place(Vector3 position)
        {
            _root.transform.position = position;
            var camera = _billboard.Camera;
            if (camera == null)
                return;

            var point = camera.WorldToViewportPoint(position);
            var screenHeight = Vector3.Distance(camera.ViewportToWorldPoint(new Vector3(0f, 0f, point.z)), camera.ViewportToWorldPoint(new Vector3(0f, 1f, point.z)));
            // On a narrow screen a long text shrinks to fit.
            var scale = Mathf.Min(1f, (camera.aspect - 2f * ScreenMargin) / _size.x);
            var half = (_size * 0.5f * scale + Vector2.one * ScreenMargin) / new Vector2(camera.aspect, 1f);
            point.x = Mathf.Clamp(point.x, half.x, 1f - half.x);
            point.y = Mathf.Clamp(point.y, half.y, 1f - half.y);
            _root.transform.position = camera.ViewportToWorldPoint(point);
            _root.transform.localScale = Vector3.one * (screenHeight * scale);
        }
    }
}
