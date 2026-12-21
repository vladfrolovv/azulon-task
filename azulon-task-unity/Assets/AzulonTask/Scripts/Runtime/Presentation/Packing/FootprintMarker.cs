using AzulonTask.Cargo;
using AzulonTask.World;
using UnityEngine;
using UnityEngine.Rendering;

namespace AzulonTask.Packing
{
    /// <summary>
    /// Shows where a held item will land, so the grid reads at a glance:
    /// its cells lit at the landing level (on top of whatever is below), a bright outline there, a band around the
    /// inside walls at that level, and, when it lands on other items, a faint copy of the footprint on the floor with
    /// corner posts up to the landing level.
    /// </summary>
    public sealed class FootprintMarker
    {
        private readonly LineMesh _builder = new();
        private readonly MeshFilter _cells;
        private readonly MeshFilter _outline;
        private CargoBay _bay;
        private Vector3Int _origin = new(-1, -1, -1);
        private Vector3Int _size;
        private Vector3Int _cargo;
        private Color _color;

        public FootprintMarker(Transform parent, PackingLook look)
        {
            // Alpha-blended copies of the soft materials: additive light washes out on a bright van floor.
            _cells = LineMesh.CreateHost("Footprint Cells", parent, AlphaBlended(look.CellFill, "Footprint Cells"));
            _outline = LineMesh.CreateHost("Footprint Outline", parent, AlphaBlended(look.GridLine, "Footprint Outline"));
            Hide();
        }

        /// <summary>A runtime copy of a Soft material drawn with normal alpha blending.</summary>
        public static Material AlphaBlended(Material source, string name)
        {
            var material = new Material(source) { name = $"{name} (alpha)" };
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            return material;
        }

        public void Show(CargoBay bay, PlacementResult result, Vector3Int cargoSize, Color color)
        {
            SetActive(true);
            foreach (var host in new[] { _cells.transform, _outline.transform })
                host.SetPositionAndRotation(bay.Origin.position, bay.Origin.rotation);
            if (bay == _bay && result.Origin == _origin && result.Size == _size && cargoSize == _cargo && color == _color)
                return;

            _bay = bay;
            _origin = result.Origin;
            _size = result.Size;
            _cargo = cargoSize;
            _color = color;
            Rebuild(bay.CellSize);
        }

        public void Hide()
        {
            SetActive(false);
            _origin = new Vector3Int(-1, -1, -1);
        }

        private void SetActive(bool active)
        {
            _cells.gameObject.SetActive(active);
            _outline.gameObject.SetActive(active);
        }

        private void Rebuild(float c)
        {
            const float lift = 0.012f;
            var landing = _origin.y * c + lift;
            var fill = _color;
            fill.a = 0.5f;
            var inset = c * 0.06f;
            for (var x = _origin.x; x < _origin.x + _size.x; x++)
            for (var z = _origin.z; z < _origin.z + _size.z; z++)
            {
                var x0 = x * c + inset;
                var x1 = (x + 1) * c - inset;
                var z0 = z * c + inset;
                var z1 = (z + 1) * c - inset;
                _builder.Quad(new Vector3(x0, landing, z0), new Vector3(x1, landing, z0), new Vector3(x1, landing, z1), new Vector3(x0, landing, z1), fill);
            }

            _cells.sharedMesh = _builder.Build(_cells.sharedMesh);

            var min = new Vector3(_origin.x * c, 0f, _origin.z * c);
            var max = new Vector3((_origin.x + _size.x) * c, 0f, (_origin.z + _size.z) * c);
            var edge = _color;
            edge.a = 0.95f;
            Rectangle(min, max, landing, c * 0.08f, edge);

            // The level band: a line around the inside walls at the landing height says "this is the floor it lands on".
            var band = _color;
            band.a = 0.55f;
            var box = new Vector3(_cargo.x * c, 0f, _cargo.z * c);
            Rectangle(Vector3.zero, box, landing, c * 0.045f, band);

            if (_origin.y > 0)
            {
                var faint = _color;
                faint.a = 0.4f;
                Rectangle(min, max, lift, c * 0.045f, faint);
                var corners = new[] { new Vector3(min.x, 0f, min.z), new Vector3(max.x, 0f, min.z), new Vector3(max.x, 0f, max.z), new Vector3(min.x, 0f, max.z) };
                var centre = (min + max) * 0.5f;
                foreach (var corner in corners)
                {
                    var outward = corner - centre;
                    outward.y = 0f;
                    _builder.Line(corner, corner + Vector3.up * landing, outward.normalized, c * 0.045f, faint);
                }
            }

            _outline.sharedMesh = _builder.Build(_outline.sharedMesh);
        }

        private void Rectangle(Vector3 min, Vector3 max, float y, float width, Color color)
        {
            var a = new Vector3(min.x, y, min.z);
            var b = new Vector3(max.x, y, min.z);
            var d = new Vector3(max.x, y, max.z);
            var e = new Vector3(min.x, y, max.z);
            _builder.Line(a, b, Vector3.up, width, color);
            _builder.Line(b, d, Vector3.up, width, color);
            _builder.Line(d, e, Vector3.up, width, color);
            _builder.Line(e, a, Vector3.up, width, color);
        }
    }
}
