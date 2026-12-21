using UnityEngine;
using UnityEngine.Rendering;

namespace AzulonTask.World
{
    /// <summary>
    /// Applies the world's sky, ambient light and fog to the scene's render settings, so the look travels with the
    /// world prefab instead of living in one scene's lighting window.
    /// </summary>
    [ExecuteAlways]
    public sealed class WorldAtmosphere : MonoBehaviour
    {
        [SerializeField] private Light _sun;
        [SerializeField] private Material _skybox;

        [Header("Ambient (three-colour gradient)")]
        [SerializeField] private Color _skyLight = new(0.6f, 0.64f, 0.76f);
        [SerializeField] private Color _horizonLight = new(0.74f, 0.66f, 0.58f);
        [SerializeField] private Color _groundLight = new(0.5f, 0.4f, 0.32f);

        [Header("Fog")]
        [SerializeField] private bool _fog = true;
        [SerializeField] private Color _fogColor = new(0.9f, 0.85f, 0.79f);
        [SerializeField] private float _fogStart = 35f;
        [SerializeField] private float _fogEnd = 140f;

        private void OnEnable() => Apply();

        private void OnValidate() => Apply();

        public void Apply()
        {
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = _skyLight;
            RenderSettings.ambientEquatorColor = _horizonLight;
            RenderSettings.ambientGroundColor = _groundLight;
            RenderSettings.fog = _fog;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = _fogColor;
            RenderSettings.fogStartDistance = _fogStart;
            RenderSettings.fogEndDistance = _fogEnd;
            if (_skybox)
                RenderSettings.skybox = _skybox;
            if (_sun)
                RenderSettings.sun = _sun;
        }
    }
}
