using AzulonTask.Cargo;
using AzulonTask.World;
using UnityEngine;

namespace AzulonTask.Packing
{
    /// <summary>
    /// Shows where a held item will land: its cells lit on the van floor, an outline at the landing height,
    /// and corner posts between the two when it lands on top of other items.
    /// </summary>
    public sealed class FootprintMarker
    {
        private readonly LineMesh _builder = new();
        private readonly MeshFilter _cells;
        private readonly MeshFilter _outline;
        private CargoBay _bay;
        private Vector3Int _origin = new(-1, -1, -1);
        private Vector3Int _size;
        private Color _color;

        public FootprintMarker(Transform parent, PackingLook look)
        {
            _cells = LineMesh.CreateHost("Footprint Cells", parent, look.CellFill);
            _outline = LineMesh.CreateHost("Footprint Outline", parent, look.GridLine);
            Hide();
        }

        public void Show(CargoBay bay, PlacementResult result, Color color)
        {
            SetActive(true);
            if (bay == _bay && result.Origin == _origin && result.Size == _size && color == _color)
                return;

            foreach (var host in new[] { _cells.transform, _outline.transform })
                host.SetPositionAndRotation(bay.Origin.position, bay.Origin.rotation);
            _bay = bay;

            _origin = result.Origin;
            _size = result.Size;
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
            var fill = _color;
            fill.a = 0.32f;
            var inset = c * 0.07f;
            const float floor = 0.008f;
            for (var x = _origin.x; x < _origin.x + _size.x; x++)
            for (var z = _origin.z; z < _origin.z + _size.z; z++)
            {
                var x0 = x * c + inset;
                var x1 = (x + 1) * c - inset;
                var z0 = z * c + inset;
                var z1 = (z + 1) * c - inset;
                _builder.Quad(new Vector3(x0, floor, z0), new Vector3(x1, floor, z0), new Vector3(x1, floor, z1), new Vector3(x0, floor, z1), fill);
            }

            _cells.sharedMesh = _builder.Build(_cells.sharedMesh);

            var min = new Vector3(_origin.x * c, 0f, _origin.z * c);
            var max = new Vector3((_origin.x + _size.x) * c, 0f, (_origin.z + _size.z) * c);
            var landing = _origin.y * c + floor * 2f;
            var edge = _color;
            Rectangle(min, max, landing, c * 0.09f, edge);

            if (_origin.y > 0)
            {
                var faint = _color;
                faint.a = 0.5f;
                Rectangle(min, max, floor * 2f, c * 0.05f, faint);
                var corners = new[] { new Vector3(min.x, 0f, min.z), new Vector3(max.x, 0f, min.z), new Vector3(max.x, 0f, max.z), new Vector3(min.x, 0f, max.z) };
                var centre = (min + max) * 0.5f;
                foreach (var corner in corners)
                {
                    var outward = corner - centre;
                    outward.y = 0f;
                    _builder.Line(corner, corner + Vector3.up * landing, outward.normalized, c * 0.05f, faint);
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
