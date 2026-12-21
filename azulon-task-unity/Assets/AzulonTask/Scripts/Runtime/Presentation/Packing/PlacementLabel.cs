using AzulonTask.Feel;
using TMPro;
using UnityEngine;

namespace AzulonTask.Packing
{
    /// <summary>
    /// A short world-space text over the van ("Too heavy to stack"), always facing the camera.
    /// Without TextMesh Pro's essential resources it stays silent instead of breaking the interaction.
    /// </summary>
    public sealed class PlacementLabel
    {
        private readonly GameObject _root;
        private readonly TextMeshPro _text;
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int ZTestModeId = Shader.PropertyToID("unity_GUIZTestMode");
        private readonly Billboard _billboard;
        private readonly Transform _backdrop;
        private readonly MeshRenderer _backdropRenderer;
        private readonly MaterialPropertyBlock _backdropColor = new();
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
            // A soft dark pill behind the text keeps it readable over any background.
            var pill = new LineMesh();
            pill.Quad(new Vector3(-0.5f, -0.5f, 0.005f), new Vector3(0.5f, -0.5f, 0.005f), new Vector3(0.5f, 0.5f, 0.005f), new Vector3(-0.5f, 0.5f, 0.005f), Color.white);
            var host = LineMesh.CreateHost("Backdrop", _root.transform, backdrop);
            host.sharedMesh = pill.Build(null);
            _backdrop = host.transform;
            _backdropRenderer = host.GetComponent<MeshRenderer>();
            _text = _root.AddComponent<TextMeshPro>();
            _text.font = TMP_Settings.defaultFontAsset;
            _text.alignment = TextAlignmentOptions.Center;
            _text.fontSize = 0.8f;
            _text.fontStyle = FontStyles.Bold;
            _text.textWrappingMode = TextWrappingModes.NoWrap;
            _text.rectTransform.sizeDelta = new Vector2(8f, 1f);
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
            _root.transform.position = position;
            if (_shown == text && _root.activeSelf)
                return;

            _shown = text;
            _text.text = text;
            _text.color = Color.white;
            if (_text.font != null)
            {
                // Draw over the furniture, after the backdrop: the reason must never hide behind a sofa.
                _text.fontMaterial.SetFloat(ZTestModeId, (float)UnityEngine.Rendering.CompareFunction.Always);
                _text.fontMaterial.renderQueue = 3110;
                // Outline needs the font material, which TMP assigns lazily, so set it here rather than at build time.
                _text.outlineWidth = 0.3f;
                _text.outlineColor = Color.Lerp(color, Color.black, 0.55f);
            }

            // An ellipse behind the text: wide and tall enough that its soft edge clears the letters.
            var size = _text.GetPreferredValues(text);
            _backdrop.localScale = new Vector3(size.x * 1.25f + 0.25f, size.y * 2.2f + 0.08f, 1f);
            _backdropColor.SetColor(ColorId, Color.Lerp(color, Color.black, 0.45f) * new Color(1f, 1f, 1f, 0.9f));
            _backdropRenderer.SetPropertyBlock(_backdropColor);
            _root.SetActive(true);
            _billboard.Face();
            var label = _root.transform;
            Tween.Run(0.25f, t => label.localScale = Vector3.one * Mathf.LerpUnclamped(0.6f, 1f, t), Ease.OutBack, _root);
        }
    }
}
