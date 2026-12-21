using UnityEngine;

namespace AzulonTask.Packing
{
    /// <summary>A soft round shadow on the ground under a held item: shows where it would fall.</summary>
    public sealed class GroundMarker
    {
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        private readonly LineMesh _builder = new();
        private readonly MeshFilter _host;
        private readonly MeshRenderer _renderer;
        private readonly MaterialPropertyBlock _block = new();

        public GroundMarker(Transform parent, PackingLook look)
        {
            _host = LineMesh.CreateHost("Ground Marker", parent, look.Shadow);
            _renderer = _host.GetComponent<MeshRenderer>();
            _builder.Quad(new Vector3(-0.5f, 0f, -0.5f), new Vector3(0.5f, 0f, -0.5f), new Vector3(0.5f, 0f, 0.5f), new Vector3(-0.5f, 0f, 0.5f), Color.white);
            _host.sharedMesh = _builder.Build(null);
            Hide();
        }

        /// <summary>Places the shadow; it grows softer and fainter the higher the item floats.</summary>
        public void Show(Vector3 point, Vector3 normal, Quaternion rotation, Vector2 footprint, float height)
        {
            _host.gameObject.SetActive(true);
            var spread = 1.15f + height * 0.12f;
            var transform = _host.transform;
            transform.SetPositionAndRotation(point + normal * 0.01f, Quaternion.FromToRotation(Vector3.up, normal) * rotation);
            transform.localScale = new Vector3(footprint.x * spread, 1f, footprint.y * spread);
            _block.SetColor(ColorId, new Color(0f, 0f, 0f, Mathf.Lerp(0.55f, 0.22f, height / 3f)));
            _renderer.SetPropertyBlock(_block);
        }

        public void Hide() => _host.gameObject.SetActive(false);
    }
}
