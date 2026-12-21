using AzulonTask.World;
using UnityEngine;

namespace AzulonTask.Packing
{
    /// <summary>
    /// Thin glowing cell lines on the floor and the four walls of the cargo box. Brightest on the floor and
    /// fading up the walls, so the grid reads clearly without covering the items. Rebuilds when the van or its size changes.
    /// Built in the bay's local space (cell units times cell size) and moved to the bay's origin every frame.
    /// </summary>
    public sealed class CargoGridVisual
    {
        private const float FloorLift = 0.004f;
        private const float WallInset = 0.006f;

        private readonly PackingLook _look;
        private readonly LineMesh _builder = new();
        private readonly MeshFilter _host;
        private readonly MeshRenderer _renderer;
        private readonly Material _material;
        private CargoBay _bay;
        private Vector3Int _size;
        private float _alpha;

        public CargoGridVisual(Transform parent, PackingLook look)
        {
            _look = look;
            _material = new Material(look.GridLine) { name = "Cargo Grid (instance)" };
            _host = LineMesh.CreateHost("Cargo Grid", parent, _material);
            _renderer = _host.GetComponent<MeshRenderer>();
            _renderer.enabled = false;
        }

        /// <summary>Call every frame. Fades the grid in or out and rebuilds it when the van or the cargo size changed.</summary>
        public void Sync(CargoBay bay, Vector3Int size, bool visible, float deltaTime)
        {
            if (bay == null)
            {
                _renderer.enabled = false;
                _bay = null;
                return;
            }

            if (bay != _bay || size != _size)
                Rebuild(bay, size);
            // Follow the bay rather than live under it, so the world view may destroy or swap its van freely.
            _host.transform.SetPositionAndRotation(bay.Origin.position, bay.Origin.rotation);

            _alpha = deltaTime <= 0f ? (visible ? 1f : 0f) : Mathf.MoveTowards(_alpha, visible ? 1f : 0f, deltaTime * 2.5f);
            _renderer.enabled = _alpha > 0.01f;
            var color = _look.Grid;
            color.a *= _alpha;
            _material.color = color;
        }

        private void Rebuild(CargoBay bay, Vector3Int size)
        {
            _bay = bay;
            _size = size;

            var c = bay.CellSize;
            var width = size.x * c;
            var height = size.y * c;
            var depth = size.z * c;
            var thin = c * 0.035f;
            var thick = c * 0.07f;
            var bright = Color.white;

            // Floor.
            for (var x = 0; x <= size.x; x++)
            {
                var edge = x == 0 || x == size.x;
                _builder.Line(new Vector3(x * c, FloorLift, 0f), new Vector3(x * c, FloorLift, depth), Vector3.up, edge ? thick : thin, bright);
            }

            for (var z = 0; z <= size.z; z++)
            {
                var edge = z == 0 || z == size.z;
                _builder.Line(new Vector3(0f, FloorLift, z * c), new Vector3(width, FloorLift, z * c), Vector3.up, edge ? thick : thin, bright);
            }

            // Walls: lines fade as they climb, so the top of the box stays quiet.
            for (var y = 1; y <= size.y; y++)
            {
                var level = WallColor(y, size.y);
                var h = y * c;
                _builder.Line(new Vector3(WallInset, h, 0f), new Vector3(WallInset, h, depth), Vector3.right, thin, level);
                _builder.Line(new Vector3(width - WallInset, h, 0f), new Vector3(width - WallInset, h, depth), Vector3.right, thin, level);
                _builder.Line(new Vector3(0f, h, WallInset), new Vector3(width, h, WallInset), Vector3.forward, thin, level);
                _builder.Line(new Vector3(0f, h, depth - WallInset), new Vector3(width, h, depth - WallInset), Vector3.forward, thin, level);
            }

            for (var z = 0; z <= size.z; z++)
            {
                WallPost(new Vector3(WallInset, 0f, z * c), height, Vector3.right, thin, size.y);
                WallPost(new Vector3(width - WallInset, 0f, z * c), height, Vector3.right, thin, size.y);
            }

            for (var x = 0; x <= size.x; x++)
            {
                WallPost(new Vector3(x * c, 0f, WallInset), height, Vector3.forward, thin, size.y);
                WallPost(new Vector3(x * c, 0f, depth - WallInset), height, Vector3.forward, thin, size.y);
            }

            _host.sharedMesh = _builder.Build(_host.sharedMesh);
        }

        private void WallPost(Vector3 bottom, float height, Vector3 normal, float width, int levels)
        {
            // One segment per level so the fade follows the height.
            var step = height / levels;
            for (var y = 0; y < levels; y++)
            {
                var from = bottom + Vector3.up * (y * step);
                _builder.Line(from, from + Vector3.up * step, normal, width, WallColor(y + 1, levels));
            }
        }

        private static Color WallColor(int level, int levels)
        {
            var fade = Mathf.Lerp(0.75f, 0.25f, levels <= 1 ? 1f : (level - 1f) / (levels - 1f));
            return new Color(1f, 1f, 1f, fade);
        }
    }
}
